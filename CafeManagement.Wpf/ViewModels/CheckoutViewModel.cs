using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media.Imaging;
using CafeManagement.Core.Utils;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CafeManagement.Wpf.ViewModels;

public partial class CheckoutViewModel : ObservableObject
{
    private const string VietQrGenerateEndpoint = "https://api.vietqr.io/v2/generate";

    private static readonly JsonSerializerOptions JsonRequestOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly HttpClient _qrHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly VietQrSettings _qrSettings;
    private CancellationTokenSource? _qrCts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TransferContent))]
    [NotifyPropertyChangedFor(nameof(QrImageUrl))]
    private string _orderNumber = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChangeAmount))]
    [NotifyPropertyChangedFor(nameof(IsCashValid))]
    [NotifyPropertyChangedFor(nameof(QrImageUrl))]
    private decimal _finalAmount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCashMode))]
    [NotifyPropertyChangedFor(nameof(IsQrMode))]
    private string _paymentMethod = "CASH"; // CASH, VIETQR

    public bool IsCashMode => PaymentMethod == "CASH";
    public bool IsQrMode => PaymentMethod == "VIETQR";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChangeAmount))]
    [NotifyPropertyChangedFor(nameof(IsCashValid))]
    [NotifyPropertyChangedFor(nameof(CustomerGivenAmountDisplay))]
    private decimal _customerGivenAmount;

    public string CustomerGivenAmountDisplay => CustomerGivenAmount.ToString("N0") + " đ";

    public decimal ChangeAmount => CustomerGivenAmount >= FinalAmount ? CustomerGivenAmount - FinalAmount : 0;
    public bool IsCashValid => PaymentMethod != "CASH" || CustomerGivenAmount >= FinalAmount;

    public string BankId => _qrSettings.BankId;
    public string BankName => _qrSettings.BankName;
    public string AccountNumber => _qrSettings.AccountNumber;
    public string AccountHolder => _qrSettings.AccountHolder;
    public string TransferContent => VietQrHelper.BuildTransferContent(_qrSettings.DescriptionPrefix, OrderNumber);
    public string QrImageUrl => VietQrHelper.BuildQrUrl(_qrSettings, FinalAmount, OrderNumber);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQrImage))]
    private BitmapImage? _qrImage;

    [ObservableProperty]
    private bool _isQrLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQrError))]
    private string? _qrErrorMessage;

    public bool HasQrImage => QrImage != null;
    public bool HasQrError => !string.IsNullOrWhiteSpace(QrErrorMessage);

    public CheckoutViewModel(string orderNumber, decimal finalAmount, VietQrSettings? qrSettings = null)
    {
        _orderNumber = orderNumber;
        _finalAmount = finalAmount;
        _customerGivenAmount = finalAmount; // Mặc định khách đưa vừa đủ tiền
        _qrSettings = qrSettings ?? VietQrHelper.LoadSettings();
    }

    [RelayCommand]
    public void SelectCash()
    {
        PaymentMethod = "CASH";
    }

    [RelayCommand]
    public void SelectQr()
    {
        PaymentMethod = "VIETQR";
        _ = LoadQrImageAsync();
    }

    [RelayCommand]
    public Task ReloadQrAsync() => LoadQrImageAsync(forceReload: true);

    public async Task LoadQrImageAsync(bool forceReload = false)
    {
        if (!forceReload && QrImage != null)
            return;

        CancelPendingQrLoad();
        var cts = new CancellationTokenSource();
        _qrCts = cts;

        IsQrLoading = true;
        QrErrorMessage = null;
        QrImage = null;

        try
        {
            var bytes = await DownloadQrPngBytesAsync(cts.Token);
            if (bytes.Length == 0)
                throw new InvalidOperationException("Dữ liệu ảnh VietQR rỗng.");

            using var ms = new MemoryStream(bytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();

            if (!cts.IsCancellationRequested)
                QrImage = bitmap;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            // Bỏ qua khi hộp thoại bị đóng hoặc người dùng bấm tải lại lần mới.
        }
        catch (Exception)
        {
            if (!cts.IsCancellationRequested)
                QrErrorMessage = "Không thể tải VietQR động (kiểm tra kết nối mạng). Khách có thể chuyển khoản thủ công theo thông tin bên phải.";
        }
        finally
        {
            if (ReferenceEquals(_qrCts, cts))
                IsQrLoading = false;
        }
    }

    private async Task<byte[]> DownloadQrPngBytesAsync(CancellationToken token)
    {
        Exception? primaryError = null;

        // Nguồn 1 (chính thức): API v2/generate trả về PNG base64 đúng mẫu compact2 / compact / qr_only.
        if (VietQrHelper.TryResolveBankBin(_qrSettings, out var acqId))
        {
            try
            {
                var payload = VietQrHelper.BuildGenerateApiRequest(_qrSettings, FinalAmount, OrderNumber, acqId);
                var jsonBody = JsonSerializer.Serialize(payload, JsonRequestOptions);
                using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
                using var apiResponse = await _qrHttpClient.PostAsync(VietQrGenerateEndpoint, content, token);
                apiResponse.EnsureSuccessStatusCode();

                var responseJson = await apiResponse.Content.ReadAsStringAsync(token);
                using var doc = JsonDocument.Parse(responseJson);
                var root = doc.RootElement;
                var code = root.TryGetProperty("code", out var codeProp) ? codeProp.GetString() : null;
                if (string.Equals(code, "00", StringComparison.Ordinal) &&
                    root.TryGetProperty("data", out var dataProp) &&
                    dataProp.TryGetProperty("qrDataURL", out var qrDataUrlProp))
                {
                    var pngBytes = VietQrHelper.ExtractImageBytesFromDataUrl(qrDataUrlProp.GetString());
                    if (pngBytes.Length > 0)
                        return pngBytes;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                primaryError = ex;
            }
        }

        // Nguồn 2 (dự phòng): SePay trả trực tiếp image/png.
        var fallbackUrl = VietQrHelper.BuildSePayFallbackUrl(_qrSettings, FinalAmount, OrderNumber);
        using var fallbackResponse = await _qrHttpClient.GetAsync(fallbackUrl, token);
        fallbackResponse.EnsureSuccessStatusCode();

        var mediaType = fallbackResponse.Content.Headers.ContentType?.MediaType;
        if (string.IsNullOrWhiteSpace(mediaType) ||
            !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
            mediaType.Contains("svg", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"Định dạng ảnh QR không được WPF hỗ trợ: {mediaType ?? "unknown"}", primaryError);
        }

        var fallbackBytes = await fallbackResponse.Content.ReadAsByteArrayAsync(token);
        if (fallbackBytes.Length == 0)
            throw new InvalidOperationException("Dữ liệu ảnh QR dự phòng rỗng.", primaryError);

        return fallbackBytes;
    }

    public void CancelPendingQrLoad()
    {
        var previous = Interlocked.Exchange(ref _qrCts, null);
        if (previous == null)
            return;

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        finally
        {
            previous.Dispose();
        }
    }

    [RelayCommand]
    public void SetQuickCash(object? parameter)
    {
        if (parameter != null && decimal.TryParse(parameter.ToString(), out decimal amount))
        {
            if (amount == 0)
            {
                CustomerGivenAmount = FinalAmount;
            }
            else
            {
                CustomerGivenAmount = amount;
            }
        }
    }

    [RelayCommand]
    public void AddQuickCash(object? parameter)
    {
        if (parameter != null && decimal.TryParse(parameter.ToString(), out decimal amount))
        {
            CustomerGivenAmount += amount;
        }
    }
}
