using CafeManagement.Api.Services.Orders;
using CafeManagement.Api.Services.Reports;
using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.DTOs.Payments;
using Xunit;

namespace CafeManagement.Tests;

public class SecurityAndEdgeCaseTests
{
    [Fact]
    public async Task BUG09_ReportWeeklySales_MustDeductCompletedRefunds_ConsistentWithNetRevenue()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var orderService = new OrderService(scope.Db);
        var refundService = new RefundService(scope.Db);
        var reportService = new ReportService(scope.Db);

        var order = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 70000m,
            SubTotal = 70000m,
            FinalAmount = 70000m,
            Items =
            [
                new OrderItemRequest
                {
                    ProductId = fx.Product.ProductId,
                    VariantId = fx.VariantM.VariantId,
                    Quantity = 2,
                    UnitPrice = 35000m
                }
            ]
        });

        await refundService.CreateRefundAsync(new RefundCreateRequest
        {
            OrderId = order.OrderId,
            RefundAmount = 70000m,
            RefundMethod = "CASH",
            RefundReason = "Hoàn toàn bộ để kiểm tra biểu đồ doanh thu ngày",
            ProcessedByUserId = fx.CashierUser.UserId
        });

        var report = await reportService.GetDashboardReportAsync(fx.Branch1.BranchId, "TODAY", 7);

        Assert.Equal(0m, report.TotalRevenue);
        Assert.Equal(0m, report.WeeklySales.Sum(w => w.TotalRevenue));
    }

    [Fact]
    public async Task BUG10_OrderService_MustRejectNegativeFinalAmount()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var orderService = new OrderService(scope.Db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 0m,
            SubTotal = 35000m,
            DiscountAmount = 85000m,
            FinalAmount = -50000m,
            Items =
            [
                new OrderItemRequest
                {
                    ProductId = fx.Product.ProductId,
                    VariantId = fx.VariantM.VariantId,
                    Quantity = 1,
                    UnitPrice = 35000m
                }
            ]
        }));
    }
}
