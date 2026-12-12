using CafeManagement.Core.Utils;
using Xunit;

namespace CafeManagement.Tests;

public class VietQrHelperTests
{
    [Fact]
    public void BuildQrUrl_WithTechcombankCompact2_FormatsUrlAndEncodesParamsCorrectly()
    {
        var settings = new VietQrSettings
        {
            BankId = "TCB",
            BankName = "Techcombank",
            AccountNumber = "1903 7898 4580 18",
            AccountHolder = "CHAU TRI KIEN",
            Template = "compact2",
            DescriptionPrefix = "TT"
        };

        var url = VietQrHelper.BuildQrUrl(settings, 65000m, "HD261212-001");

        Assert.Equal(
            "https://img.vietqr.io/image/TCB-19037898458018-compact2.png?amount=65000&addInfo=TT%20HD261212-001&accountName=CHAU%20TRI%20KIEN",
            url);
    }

    [Fact]
    public void BuildTransferContent_RemovesDiacriticsAndTruncatesTo50Chars()
    {
        var longOrder = "ĐƠN_HÀNG_SỐ_2026_12_12_QUÁN_CÀ_PHÊ_ĐẶC_BIỆT_RẤT_DÀI_123456";

        var result = VietQrHelper.BuildTransferContent("Thanh toán", longOrder);

        Assert.StartsWith("Thanh toan DON_HANG_SO_2026_12_12_QUAN_CA_PHE_DAC_", result);
        Assert.True(result.Length <= 50, $"Expected <= 50 chars, got {result.Length}: {result}");
        Assert.DoesNotContain("đ", result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildQrUrl_InvalidTemplateFallsBackToCompact2_AndZeroAmountOmitsAmountParam()
    {
        var settings = new VietQrSettings
        {
            BankId = "VCB",
            AccountNumber = "0123-456 789",
            AccountHolder = "NGUYỄN VĂN ĐẠT",
            Template = "unknown_tpl",
            DescriptionPrefix = "TT"
        };

        var url = VietQrHelper.BuildQrUrl(settings, 0m, "HD01");

        Assert.Equal(
            "https://img.vietqr.io/image/VCB-0123456789-compact2.png?addInfo=TT%20HD01&accountName=NGUYEN%20VAN%20DAT",
            url);
    }

    [Fact]
    public void LoadSettings_ReadsConfigFileAndSupportsEnvOverride()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"vietqr_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        const string envVar = "CAFEMANAGEMENT_VIETQR_BANK_ID";
        var originalEnv = Environment.GetEnvironmentVariable(envVar);

        try
        {
            var configFile = Path.Combine(tempDir, "vietqr_config.json");
            File.WriteAllText(configFile, """
                {
                  "BankId": "TCB",
                  "BankName": "Techcombank",
                  "AccountNumber": "1903 7898 4580 18",
                  "AccountHolder": "CHAU TRI KIEN",
                  "Template": "compact2",
                  "DescriptionPrefix": "TT"
                }
                """);

            Environment.SetEnvironmentVariable(envVar, null);
            var loaded = VietQrHelper.LoadSettings(tempDir);
            Assert.Equal("TCB", loaded.BankId);
            Assert.Equal("Techcombank", loaded.BankName);
            Assert.Equal("1903 7898 4580 18", loaded.AccountNumber);
            Assert.Equal("CHAU TRI KIEN", loaded.AccountHolder);
            Assert.Equal("compact2", loaded.Template);
            Assert.Equal("TT", loaded.DescriptionPrefix);

            Environment.SetEnvironmentVariable(envVar, "MB");
            var overridden = VietQrHelper.LoadSettings(tempDir);
            Assert.Equal("MB", overridden.BankId);
            Assert.Equal("Techcombank", overridden.BankName);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envVar, originalEnv);
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void TryResolveBankBin_ResolvesKnownBankCodesAndNumericBins()
    {
        Assert.True(VietQrHelper.TryResolveBankBin(new VietQrSettings { BankId = "TCB" }, out var tcbBin));
        Assert.Equal(970407, tcbBin);

        Assert.True(VietQrHelper.TryResolveBankBin(new VietQrSettings { BankId = "vcb" }, out var vcbBin));
        Assert.Equal(970436, vcbBin);

        Assert.True(VietQrHelper.TryResolveBankBin(new VietQrSettings { BankId = "970407" }, out var numericIdBin));
        Assert.Equal(970407, numericIdBin);

        Assert.True(VietQrHelper.TryResolveBankBin(new VietQrSettings { BankId = "CUSTOM", BankBin = "970422" }, out var customBin));
        Assert.Equal(970422, customBin);

        Assert.False(VietQrHelper.TryResolveBankBin(new VietQrSettings { BankId = "UNKNOWN" }, out _));
    }

    [Fact]
    public void ExtractImageBytesFromDataUrl_DecodesBase64PngDataUrl()
    {
        var sampleBytes = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var dataUrl = $"data:image/png;base64,{Convert.ToBase64String(sampleBytes)}";

        var decoded = VietQrHelper.ExtractImageBytesFromDataUrl(dataUrl);

        Assert.Equal(sampleBytes, decoded);
        Assert.Throws<FormatException>(() => VietQrHelper.ExtractImageBytesFromDataUrl("not-a-data-url"));
    }

    [Fact]
    public void BuildSePayFallbackUrl_MapsTemplatesAndEncodesParamsCorrectly()
    {
        var settings = new VietQrSettings
        {
            BankId = "TCB",
            AccountNumber = "1903 7898 4580 18",
            Template = "compact2",
            DescriptionPrefix = "TT"
        };

        var compactUrl = VietQrHelper.BuildSePayFallbackUrl(settings, 94000m, "HD261212-466");
        Assert.Equal(
            "https://qr.sepay.vn/img?acc=19037898458018&bank=TCB&amount=94000&des=TT%20HD261212-466&template=compact",
            compactUrl);

        settings.Template = "qr_only";
        var qrOnlyUrl = VietQrHelper.BuildSePayFallbackUrl(settings, 94000m, "HD261212-466");
        Assert.EndsWith("&template=qronly", qrOnlyUrl);
    }
}
