using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Services.Inventory;
using CafeManagement.Api.Services.KDS;
using CafeManagement.Api.Services.Orders;
using CafeManagement.Api.Services.Promotions;
using CafeManagement.Api.Services.Reports;
using CafeManagement.Api.Services.Sync;
using CafeManagement.Api.Services.WorkShifts;
using CafeManagement.Core.Common.Constants;
using CafeManagement.Core.DTOs.Inventory;
using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.DTOs.Sync;
using CafeManagement.Core.DTOs.WorkShifts;
using CafeManagement.Core.Models;
using CafeManagement.Core.Utils;
using Xunit;

namespace CafeManagement.Tests;

public class BugRegressionTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CafeManagement.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc chứa CafeManagement.slnx");
    }

    [Fact]
    public async Task BUG01_CompletedKdsOrder_MustBeIncludedInDashboardAndWeeklyReport()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var orderService = new OrderService(scope.Db);
        var kdsService = new KdsService(scope.Db);
        var reportService = new ReportService(scope.Db);

        var created = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 50000m,
            SubTotal = 35000m,
            DiscountAmount = 0m,
            FinalAmount = 35000m,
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
        });

        bool completed = await kdsService.CompleteOrderAsync(created.OrderId);
        Assert.True(completed);

        var dbOrder = await scope.Db.Orders.AsNoTracking().FirstAsync(o => o.OrderId == created.OrderId);
        Assert.Equal(OrderStatuses.Completed, dbOrder.OrderStatus);

        var report = await reportService.GetDashboardReportAsync(fx.Branch1.BranchId, "ALL", 7);

        Assert.Equal(1, report.TotalOrders);
        Assert.Equal(35000m, report.TotalRevenue);
        Assert.Equal(1, report.TotalCups);
        Assert.Equal(35000m, report.WeeklySales.Sum(w => w.TotalRevenue));
    }

    [Fact]
    public void BUG02_WpfHttpClients_MustUseMatchingPutAndPatchVerbsForUpdateAndToggle()
    {
        string root = FindRepoRoot();

        string productClient = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "Services", "Http", "ProductApiClient.cs"));
        string promotionClient = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "Services", "Http", "PromotionApiClient.cs"));
        string productsController = File.ReadAllText(Path.Combine(root, "CafeManagement.Api", "Controllers", "ProductsController.cs"));
        string promotionsController = File.ReadAllText(Path.Combine(root, "CafeManagement.Api", "Controllers", "PromotionsController.cs"));

        Assert.Contains("[HttpPut(\"{id:int}\")]", productsController);
        Assert.Contains("[HttpPatch(\"{id:int}/toggle-active\")]", productsController);
        Assert.Contains("_api.PutAsync<ProductUpdateRequest, ProductDto>($\"/api/products/{id}\"", productClient);
        Assert.Contains("_api.PatchAsync($\"/api/products/{id}/toggle-active\"", productClient);
        Assert.DoesNotContain("_api.PostAsync<ProductUpdateRequest, ProductDto>($\"/api/products/{id}\"", productClient);
        Assert.DoesNotContain("_api.PostAsync($\"/api/products/{id}/toggle-active\"", productClient);

        Assert.Contains("[HttpPut(\"{id:int}\")]", promotionsController);
        Assert.Contains("[HttpPatch(\"{id:int}/toggle-active\")]", promotionsController);
        Assert.Contains("_api.PutAsync<PromotionCreateUpdateRequest, PromotionDto>($\"/api/promotions/{id}\"", promotionClient);
        Assert.Contains("_api.PatchAsync($\"/api/promotions/{id}/toggle-active\"", promotionClient);
        Assert.DoesNotContain("_api.PostAsync<PromotionCreateUpdateRequest, PromotionDto>($\"/api/promotions/{id}\"", promotionClient);
        Assert.DoesNotContain("_api.PostAsync($\"/api/promotions/{id}/toggle-active\"", promotionClient);

        // Kiểm tra thêm BranchApiClient và ApiClient hỗ trợ đủ PutAsync + PatchAsync
        string apiClient = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "Services", "Http", "ApiClient.cs"));
        Assert.True(Regex.IsMatch(apiClient, @"public\s+async\s+Task<.*?>\s+PutAsync<"), "ApiClient phải có PutAsync");
        Assert.True(Regex.IsMatch(apiClient, @"public\s+async\s+Task<bool>\s+PatchAsync\b"), "ApiClient phải có PatchAsync");
    }

    [Fact]
    public async Task BUG03_VietnamTimezoneConversion_MustAlignDashboardAndStaffingHours()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var reportService = new ReportService(scope.Db);

        // Giả lập đơn phát sinh lúc 00:30 sáng giờ Việt Nam hôm nay (= 17:30 UTC ngày hôm trước)
        DateTime todayVn = VietnamTimeHelper.TodayVietnam();
        DateTime localEarlyMorningVn = todayVn.AddMinutes(30); // 00:30 VN
        DateTime utcTimestamp = VietnamTimeHelper.ToUtcFromVietnam(localEarlyMorningVn);

        // Giả lập thêm đơn lúc 14:15 sáng/chiều VN (= 07:15 UTC)
        DateTime localAfternoonVn = todayVn.AddHours(14).AddMinutes(15);
        DateTime utcAfternoon = VietnamTimeHelper.ToUtcFromVietnam(localAfternoonVn);

        var earlyOrder = new Order
        {
            OrderNumber = "HD_VN_0030",
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            OrderStatus = OrderStatuses.Completed,
            SubTotal = 40000m,
            FinalAmount = 40000m,
            CreatedAt = utcTimestamp,
            Items = [new OrderItem { VariantId = fx.VariantM.VariantId, Quantity = 1, UnitPrice = 40000m, SubTotal = 40000m }]
        };
        var afternoonOrder = new Order
        {
            OrderNumber = "HD_VN_1415",
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            OrderStatus = OrderStatuses.Completed,
            SubTotal = 60000m,
            FinalAmount = 60000m,
            CreatedAt = utcAfternoon,
            Items = [new OrderItem { VariantId = fx.VariantM.VariantId, Quantity = 2, UnitPrice = 30000m, SubTotal = 60000m }]
        };
        scope.Db.Orders.AddRange(earlyOrder, afternoonOrder);
        await scope.Db.SaveChangesAsync();

        var todayReport = await reportService.GetDashboardReportAsync(fx.Branch1.BranchId, "TODAY", 7);
        Assert.Equal(2, todayReport.TotalOrders);
        Assert.Equal(100000m, todayReport.TotalRevenue);

        var hour14 = todayReport.HourlySales.First(h => h.Hour == 14);
        Assert.Equal(2, hour14.TotalCups);
        Assert.Equal(60000m, hour14.TotalRevenue);

        var staffing = await reportService.GetStaffingAnalyticsAsync(fx.Branch1.BranchId, 7, "ALL");
        var slot0 = staffing.HourlyTraffics.First(h => h.Hour == 0);
        var slot14 = staffing.HourlyTraffics.First(h => h.Hour == 14);
        Assert.Equal(1, slot0.TotalOrders);
        Assert.Equal(1, slot14.TotalOrders);
    }

    [Fact]
    public async Task BUG04_CancelReceiptAsync_MustPreventDoubleCancellation()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var inventoryService = new InventoryService(scope.Db);

        decimal initialQty = (await scope.Db.BranchInventories
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId))
            .QuantityOnHand;

        await inventoryService.ImportStockAsync(new ImportStockRequest
        {
            BranchId = fx.Branch1.BranchId,
            IngredientId = fx.IngCoffee.IngredientId,
            Quantity = 250m,
            Note = "Nhập test chống hủy trùng"
        });

        var receiptTx = await scope.Db.InventoryTransactions
            .OrderByDescending(t => t.TransactionId)
            .FirstAsync(t => t.TransactionType == "GOODS_RECEIPT");

        bool firstCancel = await inventoryService.CancelReceiptAsync(receiptTx.TransactionId);
        bool secondCancel = await inventoryService.CancelReceiptAsync(receiptTx.TransactionId);

        Assert.True(firstCancel);
        Assert.False(secondCancel);

        decimal finalQty = (await scope.Db.BranchInventories
            .AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId))
            .QuantityOnHand;

        Assert.Equal(initialQty, finalQty);

        int cancelCount = await scope.Db.InventoryTransactions
            .CountAsync(t => t.TransactionType == "RECEIPT_CANCELLED");
        Assert.Equal(1, cancelCount);
    }

    [Fact]
    public async Task BUG05_GetPromotionByCodeAsync_MustEnforceActiveDatesAndUsageLimit()
    {
        using var scope = new TestDbContextScope();
        var now = DateTime.UtcNow;

        scope.Db.Promotions.AddRange(
            new Promotion
            {
                PromotionCode = "VALID_PROMO",
                PromotionName = "Hợp lệ",
                DiscountType = "PERCENT",
                DiscountValue = 10m,
                StartDate = now.AddDays(-1),
                EndDate = now.AddDays(5),
                UsageLimit = 10,
                UsedCount = 2,
                IsActive = true
            },
            new Promotion
            {
                PromotionCode = "EXPIRED_PROMO",
                PromotionName = "Hết hạn",
                DiscountType = "PERCENT",
                DiscountValue = 15m,
                StartDate = now.AddDays(-10),
                EndDate = now.AddMinutes(-1),
                UsageLimit = 10,
                UsedCount = 0,
                IsActive = true
            },
            new Promotion
            {
                PromotionCode = "FUTURE_PROMO",
                PromotionName = "Chưa mở",
                DiscountType = "FIXED_AMOUNT",
                DiscountValue = 20000m,
                StartDate = now.AddDays(1),
                EndDate = now.AddDays(10),
                UsageLimit = 10,
                UsedCount = 0,
                IsActive = true
            },
            new Promotion
            {
                PromotionCode = "MAXED_PROMO",
                PromotionName = "Hết lượt",
                DiscountType = "FIXED_AMOUNT",
                DiscountValue = 10000m,
                StartDate = now.AddDays(-2),
                EndDate = now.AddDays(5),
                UsageLimit = 5,
                UsedCount = 5,
                IsActive = true
            },
            new Promotion
            {
                PromotionCode = "PAUSED_PROMO",
                PromotionName = "Tạm ngưng",
                DiscountType = "PERCENT",
                DiscountValue = 20m,
                StartDate = now.AddDays(-2),
                EndDate = now.AddDays(5),
                IsActive = false
            }
        );
        await scope.Db.SaveChangesAsync();

        var promoService = new PromotionService(scope.Db);

        Assert.NotNull(await promoService.GetPromotionByCodeAsync("valid_promo"));
        Assert.Null(await promoService.GetPromotionByCodeAsync("EXPIRED_PROMO"));
        Assert.Null(await promoService.GetPromotionByCodeAsync("FUTURE_PROMO"));
        Assert.Null(await promoService.GetPromotionByCodeAsync("MAXED_PROMO"));
        Assert.Null(await promoService.GetPromotionByCodeAsync("PAUSED_PROMO"));
    }

    [Fact]
    public async Task BUG06_SyncConflictDetectionAndUseLocalResolution_MustUpdateItemsPaymentShiftAndStock()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var shiftService = new ShiftService(scope.Db);
        var orderService = new OrderService(scope.Db);
        var syncService = new SyncService(scope.Db, orderService);

        var shift = await shiftService.OpenShiftAsync(new OpenShiftRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            CashierName = "Thu ngân Test",
            OpeningCash = 500000m
        });

        // Đơn gốc trên server: 1 ly M = 35,000đ qua VIETQR (trừ 25g Robusta, 40ml sữa đặc)
        var serverOrder = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            ShiftId = shift.ShiftId,
            PaymentMethod = "VIETQR",
            CustomerGivenAmount = 35000m,
            SubTotal = 35000m,
            FinalAmount = 35000m,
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
        });

        var localRequest = new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            ShiftId = shift.ShiftId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 100000m,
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
        };

        var batchResult = await syncService.SyncBatchOrdersAsync(new SyncBatchRequest
        {
            BranchId = fx.Branch1.BranchId,
            Orders =
            [
                new OfflineOrderRecord
                {
                    LocalId = "LOCAL-CONFLICT-01",
                    OrderNumber = serverOrder.OrderNumber,
                    OrderRequest = localRequest
                }
            ]
        });

        Assert.Equal(1, batchResult.ConflictCount);
        var conflictItem = Assert.Single(batchResult.Results);
        Assert.Equal("CONFLICT", conflictItem.Status);
        Assert.NotNull(conflictItem.ConflictDetail);
        Assert.Equal("VIETQR", conflictItem.ConflictDetail!.ServerPaymentMethod);

        // Giải quyết xung đột chọn USE_LOCAL (đổi sang 2 ly, 70,000đ tiền mặt)
        var resolved = await syncService.ResolveConflictAsync(new ResolveConflictRequest
        {
            LocalId = "LOCAL-CONFLICT-01",
            ServerOrderId = serverOrder.OrderId,
            ResolutionChoice = "USE_LOCAL",
            LocalOrderData = localRequest
        });

        Assert.Equal("SUCCESS", resolved.Status);

        var updatedOrder = await scope.Db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .Include(o => o.Payments)
            .FirstAsync(o => o.OrderId == serverOrder.OrderId);

        Assert.Equal(70000m, updatedOrder.FinalAmount);
        Assert.Equal(2, updatedOrder.Items.Sum(i => i.Quantity));
        Assert.Equal("CASH", updatedOrder.Payments.Single().PaymentMethod);
        Assert.Equal(70000m, updatedOrder.Payments.Single().Amount);

        var updatedShift = await scope.Db.WorkShifts.AsNoTracking().FirstAsync(s => s.ShiftId == shift.ShiftId);
        Assert.Equal(70000m, updatedShift.CashSales);
        Assert.Equal(0m, updatedShift.VietQrSales);
        Assert.Equal(570000m, updatedShift.ExpectedClosingCash);

        // Tồn kho ban đầu 1000g Robusta -> sau USE_LOCAL còn 1000 - (2 * 25) = 950g
        var coffeeStock = await scope.Db.BranchInventories
            .AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);
        Assert.Equal(950m, coffeeStock.QuantityOnHand);
    }

    [Fact]
    public void BUG07_WpfZReportOfflineTicketAndOfflineInventoryBranch_MustBeFixed()
    {
        string root = FindRepoRoot();

        string zReportCs = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "Views", "WorkShifts", "ZReportWindow.xaml.cs"));
        string mainVm = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "ViewModels", "MainViewModel.cs"));
        string offlineInvCs = File.ReadAllText(Path.Combine(root, "CafeManagement.Wpf", "Views", "Inventory", "OfflineInventoryWindow.xaml.cs"));

        Assert.Contains("new PrintDialog()", zReportCs);
        Assert.Contains("printDlg.PrintVisual(ZReportPrintArea", zReportCs);

        Assert.Contains("Status = \"OFFLINE_PENDING\"", mainVm);
        Assert.Contains("Items = CartItems.Select(c => new OrderItemDto", mainVm);

        Assert.Contains("int branchId = _branchId;", offlineInvCs);
        Assert.DoesNotContain("int branchId = 1;", offlineInvCs);
    }
}
