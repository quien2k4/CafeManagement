using CafeManagement.Core.DTOs.Reports;

namespace CafeManagement.Wpf.Services.Http;

public class ReportApiClient
{
    private static readonly Lazy<ReportApiClient> _instance = new(() => new ReportApiClient());
    public static ReportApiClient Instance => _instance.Value;

    private readonly ApiClient _api;

    public ReportApiClient() : this(ApiClient.Instance)
    {
    }

    public ReportApiClient(ApiClient api)
    {
        _api = api;
    }

    public async Task<DashboardReportDto?> GetDashboardReportAsync(
        int? branchId = null, 
        string dateFilter = "ALL", 
        int days = 7,
        DateTime? fromDate = null,
        DateTime? toDate = null)
    {
        try
        {
            string url = $"/api/reports/dashboard?dateFilter={Uri.EscapeDataString(dateFilter)}&days={days}";
            if (branchId.HasValue && branchId.Value > 0)
            {
                url += $"&branchId={branchId.Value}";
            }
            if (fromDate.HasValue)
            {
                url += $"&fromDate={fromDate.Value:yyyy-MM-dd}";
            }
            if (toDate.HasValue)
            {
                url += $"&toDate={toDate.Value:yyyy-MM-dd}";
            }
            return await _api.GetAsync<DashboardReportDto>(url);
        }
        catch
        {
            return null;
        }
    }

    public async Task<BranchStaffingAnalyticsResponse?> GetStaffingAnalyticsAsync(
        int? branchId = null,
        int days = 14,
        string dayType = "ALL",
        DateTime? fromDate = null,
        DateTime? toDate = null)
    {
        try
        {
            string url = $"/api/reports/staffing-analytics?days={days}&dayType={Uri.EscapeDataString(dayType)}";
            if (branchId.HasValue && branchId.Value > 0)
            {
                url += $"&branchId={branchId.Value}";
            }
            if (fromDate.HasValue)
            {
                url += $"&fromDate={fromDate.Value:yyyy-MM-dd}";
            }
            if (toDate.HasValue)
            {
                url += $"&toDate={toDate.Value:yyyy-MM-dd}";
            }
            return await _api.GetAsync<BranchStaffingAnalyticsResponse>(url);
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<OrderReportDto>> GetSalesLogAsync(
        int? branchId = null,
        string dateFilter = "TODAY",
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string paymentMethod = "ALL",
        string statusFilter = "ALL",
        string? keyword = null,
        int limit = 200)
    {
        try
        {
            string url = $"/api/reports/sales-log?dateFilter={Uri.EscapeDataString(dateFilter)}&paymentMethod={Uri.EscapeDataString(paymentMethod)}&statusFilter={Uri.EscapeDataString(statusFilter)}&limit={limit}";
            if (branchId.HasValue && branchId.Value > 0)
            {
                url += $"&branchId={branchId.Value}";
            }
            if (fromDate.HasValue)
            {
                url += $"&fromDate={fromDate.Value:yyyy-MM-dd}";
            }
            if (toDate.HasValue)
            {
                url += $"&toDate={toDate.Value:yyyy-MM-dd}";
            }
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                url += $"&keyword={Uri.EscapeDataString(keyword.Trim())}";
            }

            var list = await _api.GetAsync<List<OrderReportDto>>(url);
            return list ?? [];
        }
        catch
        {
            return [];
        }
    }
}
