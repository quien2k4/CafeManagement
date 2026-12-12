using CafeManagement.Core.DTOs.Reports;

namespace CafeManagement.Api.Services.Interfaces;

public interface IReportService
{
    Task<DashboardReportDto> GetDashboardReportAsync(int? branchId = null, string dateFilter = "ALL", int days = 7, DateTime? fromDate = null, DateTime? toDate = null);
    Task<BranchStaffingAnalyticsResponse> GetStaffingAnalyticsAsync(int? branchId = null, int days = 14, string dayType = "ALL", DateTime? fromDate = null, DateTime? toDate = null);
    Task<List<OrderReportDto>> GetSalesLogAsync(
        int? branchId = null,
        string dateFilter = "TODAY",
        DateTime? fromDate = null,
        DateTime? toDate = null,
        string paymentMethod = "ALL",
        string statusFilter = "ALL",
        string? keyword = null,
        int limit = 200);
}
