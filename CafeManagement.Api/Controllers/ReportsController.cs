using Microsoft.AspNetCore.Mvc;
using CafeManagement.Api.Services.Interfaces;
using CafeManagement.Core.DTOs.Reports;

namespace CafeManagement.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<DashboardReportDto>> GetDashboardReport(
        [FromQuery] int? branchId, 
        [FromQuery] string dateFilter = "ALL", 
        [FromQuery] int days = 7,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        var report = await _reportService.GetDashboardReportAsync(branchId, dateFilter, days, fromDate, toDate);
        return Ok(report);
    }

    [HttpGet("staffing-analytics")]
    public async Task<ActionResult<BranchStaffingAnalyticsResponse>> GetStaffingAnalytics(
        [FromQuery] int? branchId,
        [FromQuery] int days = 14,
        [FromQuery] string dayType = "ALL",
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        var result = await _reportService.GetStaffingAnalyticsAsync(branchId, days, dayType, fromDate, toDate);
        return Ok(result);
    }

    [HttpGet("sales-log")]
    public async Task<ActionResult<List<OrderReportDto>>> GetSalesLog(
        [FromQuery] int? branchId = null,
        [FromQuery] string dateFilter = "TODAY",
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string paymentMethod = "ALL",
        [FromQuery] string statusFilter = "ALL",
        [FromQuery] string? keyword = null,
        [FromQuery] int limit = 200)
    {
        var list = await _reportService.GetSalesLogAsync(branchId, dateFilter, fromDate, toDate, paymentMethod, statusFilter, keyword, limit);
        return Ok(list);
    }
}
