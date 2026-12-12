using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CafeManagement.Core.Utils;

/// <summary>
/// Cấu hình tài khoản ngân hàng dùng để tạo mã VietQR động qua img.vietqr.io.
/// </summary>
public sealed class VietQrSettings
{
    public string BankId { get; set; } = "ICB";
    public string? BankBin { get; set; }
    public string BankName { get; set; } = "VietinBank";
    public string AccountNumber { get; set; } = "0000 0000 0000";
    public string AccountHolder { get; set; } = "CHUOI CAFE SAO MOI";
    public string Template { get; set; } = "compact2";
    public string DescriptionPrefix { get; set; } = "TT";
}

/// <summary>
/// Tiện ích đọc cấu hình và dựng yêu cầu/URL ảnh VietQR chuẩn NAPAS 247.
/// </summary>
public static partial class VietQrHelper
{
    private static readonly HashSet<string> ValidTemplates = new(StringComparer.OrdinalIgnoreCase)
    {
        "compact2",
        "compact",
        "qr_only",
        "print"
    };

    private static readonly Dictionary<string, int> BankBins = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TCB"] = 970407,
        ["TECHCOMBANK"] = 970407,
        ["VCB"] = 970436,
        ["VIETCOMBANK"] = 970436,
        ["ICB"] = 970415,
        ["VIETINBANK"] = 970415,
        ["BIDV"] = 970418,
        ["MB"] = 970422,
        ["MBBANK"] = 970422,
        ["ACB"] = 970416,
        ["TPB"] = 970423,
        ["TPBANK"] = 970423,
        ["VPB"] = 970432,
        ["VPBANK"] = 970432,
        ["STB"] = 970403,
        ["SACOMBANK"] = 970403,
        ["VBA"] = 970405,
        ["AGRIBANK"] = 970405,
        ["VIB"] = 970441,
        ["OCB"] = 970448,
        ["SHB"] = 970443,
        ["HDB"] = 970437,
        ["HDBANK"] = 970437,
        ["MSB"] = 970426,
        ["EIB"] = 970431,
        ["EXIMBANK"] = 970431,
        ["LPB"] = 970449,
        ["LPBANK"] = 970449,
        ["SEAB"] = 970440,
        ["SEABANK"] = 970440,
        ["SCB"] = 970429,
        ["NAB"] = 970428,
        ["ABB"] = 970425,
        ["BAB"] = 970409,
        ["BVB"] = 970454,
        ["TIMO"] = 970454,
        ["CAKE"] = 546034,
        ["UBANK"] = 546035,
        ["KLB"] = 970452,
        ["NCB"] = 970419,
        ["PGB"] = 970430,
        ["PVCB"] = 970412,
        ["SGB"] = 970400,
        ["VAB"] = 970427,
        ["VBB"] = 970433,
        ["SHBVN"] = 970424,
        ["WVN"] = 970457,
        ["HSBC"] = 458761,
        ["CIMB"] = 422589
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [GeneratedRegex("[^A-Za-z0-9 _-]")]
    private static partial Regex UnsafeTransferCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    /// <summary>
    /// Loại bỏ khoảng trắng, dấu gạch ngang và tab khỏi số tài khoản để ghép vào URL.
    /// </summary>
    public static string NormalizeAccountNumber(string? accountNumber)
    {
        if (string.IsNullOrWhiteSpace(accountNumber))
            return string.Empty;

        return accountNumber
            .Replace(" ", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal)
            .Replace("\t", string.Empty, StringComparison.Ordinal)
            .Trim();
    }

    /// <summary>
    /// Chuyển chuỗi tiếng Việt có dấu sang không dấu an toàn cho hệ thống ngân hàng.
    /// </summary>
    public static string RemoveDiacritics(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var normalized = text
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>
    /// Tạo nội dung chuyển khoản chuẩn không dấu, giữ ký tự an toàn và giới hạn tối đa 50 ký tự.
    /// </summary>
    public static string BuildTransferContent(string? descriptionPrefix, string? orderNumber)
    {
        var parts = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(descriptionPrefix))
            parts.Add(descriptionPrefix.Trim());
        if (!string.IsNullOrWhiteSpace(orderNumber))
            parts.Add(orderNumber.Trim());

        if (parts.Count == 0)
            return string.Empty;

        var combined = RemoveDiacritics(string.Join(' ', parts));
        var sanitized = UnsafeTransferCharsRegex().Replace(combined, string.Empty);
        var collapsed = MultiSpaceRegex().Replace(sanitized, " ").Trim();

        return collapsed.Length <= 50 ? collapsed : collapsed[..50].TrimEnd();
    }

    /// <summary>
    /// Tra cứu mã BIN ngân hàng chuẩn NAPAS (6 chữ số) từ BankBin hoặc BankId.
    /// </summary>
    public static bool TryResolveBankBin(VietQrSettings settings, out int bin)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (TryParseSixDigitBin(settings.BankBin, out bin))
            return true;

        var bankId = settings.BankId?.Trim() ?? string.Empty;
        if (TryParseSixDigitBin(bankId, out bin))
            return true;

        if (!string.IsNullOrWhiteSpace(bankId) && BankBins.TryGetValue(bankId, out bin))
            return true;

        bin = 0;
        return false;
    }

    private static bool TryParseSixDigitBin(string? raw, out int bin)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var trimmed = raw.Trim();
            if (trimmed.Length == 6 && int.TryParse(trimmed, out bin) && bin > 0)
                return true;
        }

        bin = 0;
        return false;
    }

    private static string ResolveTemplate(string? template)
    {
        var normalized = template?.Trim().ToLowerInvariant() ?? string.Empty;
        return ValidTemplates.Contains(normalized) ? normalized : "compact2";
    }

    private static string CleanAccountHolder(string? accountHolder)
    {
        return MultiSpaceRegex()
            .Replace(RemoveDiacritics(accountHolder), " ")
            .Trim();
    }

    /// <summary>
    /// Tạo payload JSON chuẩn cho API POST https://api.vietqr.io/v2/generate để nhận ảnh PNG.
    /// </summary>
    public static object BuildGenerateApiRequest(VietQrSettings settings, decimal amount, string orderNumber, int acqId)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var cleanAccount = NormalizeAccountNumber(settings.AccountNumber);
        if (string.IsNullOrWhiteSpace(cleanAccount))
            throw new ArgumentException("Số tài khoản (AccountNumber) không được để trống.", nameof(settings));

        if (acqId <= 0)
            throw new ArgumentOutOfRangeException(nameof(acqId), "Mã BIN ngân hàng không hợp lệ.");

        var roundedAmount = (long)Math.Round(amount, MidpointRounding.AwayFromZero);
        var transferContent = BuildTransferContent(settings.DescriptionPrefix, orderNumber);
        var cleanHolder = CleanAccountHolder(settings.AccountHolder);

        return new
        {
            accountNo = cleanAccount,
            accountName = string.IsNullOrWhiteSpace(cleanHolder) ? null : cleanHolder.ToUpperInvariant(),
            acqId,
            amount = roundedAmount > 0 ? (long?)roundedAmount : null,
            addInfo = string.IsNullOrWhiteSpace(transferContent) ? null : transferContent,
            format = "text",
            template = ResolveTemplate(settings.Template)
        };
    }

    /// <summary>
    /// Giải mã chuỗi Data URL (ví dụ data:image/png;base64,...) thành mảng byte ảnh.
    /// </summary>
    public static byte[] ExtractImageBytesFromDataUrl(string? dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl))
            throw new FormatException("Data URL ảnh VietQR rỗng.");

        var commaIndex = dataUrl.IndexOf("base64,", StringComparison.OrdinalIgnoreCase);
        if (commaIndex < 0)
            throw new FormatException("Data URL ảnh VietQR không đúng định dạng base64.");

        var base64Part = dataUrl[(commaIndex + "base64,".Length)..].Trim();
        if (string.IsNullOrWhiteSpace(base64Part))
            throw new FormatException("Nội dung base64 của ảnh VietQR rỗng.");

        return Convert.FromBase64String(base64Part);
    }

    /// <summary>
    /// Dựng URL ảnh PNG dự phòng qua SePay QR khi API VietQR v2 không khả dụng.
    /// </summary>
    public static string BuildSePayFallbackUrl(VietQrSettings settings, decimal amount, string orderNumber)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var bankId = settings.BankId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bankId))
            throw new ArgumentException("Mã ngân hàng (BankId) không được để trống.", nameof(settings));

        var cleanAccount = NormalizeAccountNumber(settings.AccountNumber);
        if (string.IsNullOrWhiteSpace(cleanAccount))
            throw new ArgumentException("Số tài khoản (AccountNumber) không được để trống.", nameof(settings));

        var template = ResolveTemplate(settings.Template) == "qr_only" ? "qronly" : "compact";
        var queryParams = new List<string>(5)
        {
            $"acc={Uri.EscapeDataString(cleanAccount)}",
            $"bank={Uri.EscapeDataString(bankId)}"
        };

        var roundedAmount = (long)Math.Round(amount, MidpointRounding.AwayFromZero);
        if (roundedAmount > 0)
            queryParams.Add($"amount={roundedAmount}");

        var transferContent = BuildTransferContent(settings.DescriptionPrefix, orderNumber);
        if (!string.IsNullOrWhiteSpace(transferContent))
            queryParams.Add($"des={Uri.EscapeDataString(transferContent)}");

        queryParams.Add($"template={template}");
        return $"https://qr.sepay.vn/img?{string.Join('&', queryParams)}";
    }

    /// <summary>
    /// Dựng URL ảnh VietQR từ cấu hình tài khoản, số tiền và mã đơn hàng.
    /// </summary>
    public static string BuildQrUrl(VietQrSettings settings, decimal amount, string orderNumber)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var bankId = settings.BankId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(bankId))
            throw new ArgumentException("Mã ngân hàng (BankId) không được để trống.", nameof(settings));

        var cleanAccount = NormalizeAccountNumber(settings.AccountNumber);
        if (string.IsNullOrWhiteSpace(cleanAccount))
            throw new ArgumentException("Số tài khoản (AccountNumber) không được để trống.", nameof(settings));

        var template = ResolveTemplate(settings.Template);

        var queryParams = new List<string>(3);

        var roundedAmount = (long)Math.Round(amount, MidpointRounding.AwayFromZero);
        if (roundedAmount > 0)
            queryParams.Add($"amount={roundedAmount}");

        var transferContent = BuildTransferContent(settings.DescriptionPrefix, orderNumber);
        if (!string.IsNullOrWhiteSpace(transferContent))
            queryParams.Add($"addInfo={Uri.EscapeDataString(transferContent)}");

        var cleanHolder = CleanAccountHolder(settings.AccountHolder);
        if (!string.IsNullOrWhiteSpace(cleanHolder))
            queryParams.Add($"accountName={Uri.EscapeDataString(cleanHolder)}");

        var baseUrl = $"https://img.vietqr.io/image/{Uri.EscapeDataString(bankId)}-{Uri.EscapeDataString(cleanAccount)}-{template}.png";
        return queryParams.Count > 0 ? $"{baseUrl}?{string.Join('&', queryParams)}" : baseUrl;
    }

    /// <summary>
    /// Đọc cấu hình VietQR từ vietqr_config.json (hoặc file mẫu), cho phép ghi đè bằng biến môi trường.
    /// </summary>
    public static VietQrSettings LoadSettings(string? baseDirectory = null)
    {
        var rootDir = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;

        var settings = new VietQrSettings();

        var configPath = Path.Combine(rootDir, "vietqr_config.json");
        var examplePath = Path.Combine(rootDir, "vietqr_config.example.json");
        var pathToRead = File.Exists(configPath) ? configPath : (File.Exists(examplePath) ? examplePath : null);

        if (pathToRead != null)
        {
            try
            {
                var json = File.ReadAllText(pathToRead);
                var parsed = JsonSerializer.Deserialize<VietQrSettings>(json, JsonOptions);
                if (parsed != null)
                    settings = parsed;
            }
            catch
            {
                // Fallback về giá trị mặc định nếu file JSON lỗi cú pháp để tránh crash luồng thanh toán.
            }
        }

        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_BANK_ID"), v => settings.BankId = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_BANK_BIN"), v => settings.BankBin = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_BANK_NAME"), v => settings.BankName = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_ACCOUNT_NO"), v => settings.AccountNumber = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_ACCOUNT_HOLDER"), v => settings.AccountHolder = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_TEMPLATE"), v => settings.Template = v);
        ApplyEnvOverride(Environment.GetEnvironmentVariable("CAFEMANAGEMENT_VIETQR_PREFIX"), v => settings.DescriptionPrefix = v);

        return settings;
    }

    private static void ApplyEnvOverride(string? envValue, Action<string> setter)
    {
        if (!string.IsNullOrWhiteSpace(envValue))
            setter(envValue.Trim());
    }
}
