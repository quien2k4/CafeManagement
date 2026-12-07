using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Services.Authentication;
using CafeManagement.Api.Services.Inventory;
using CafeManagement.Api.Services.Orders;
using CafeManagement.Api.Services.Procurement;
using CafeManagement.Api.Services.WorkShifts;
using CafeManagement.Core.Common.Constants;
using CafeManagement.Core.DTOs.Inventory;
using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.DTOs.Payments;
using CafeManagement.Core.DTOs.Procurement;
using CafeManagement.Core.DTOs.WorkShifts;
using CafeManagement.Core.Utils;
using Xunit;

namespace CafeManagement.Tests;

public class CoreBusinessWorkflowTests
{
    [Fact]
    public async Task OrderWorkflow_WithCustomerPointsBomAndTopping_ShouldCalculateAndDeductCorrectly()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var shiftService = new ShiftService(scope.Db);
        var orderService = new OrderService(scope.Db);

        var shift = await shiftService.OpenShiftAsync(new OpenShiftRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            CashierName = "Thu ngân",
            OpeningCash = 300000m
        });

        // Khách dùng 10 điểm (= 1,000đ), mua 2 ly Size M (35,000 + 8,000 topping = 43,000/ly -> 86,000 -> Final = 85,000)
        var order = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            ShiftId = shift.ShiftId,
            CustomerId = fx.Customer.CustomerId,
            CustomerPointsUsed = 10,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 100000m,
            SubTotal = 86000m,
            DiscountAmount = 1000m,
            FinalAmount = 85000m,
            Items =
            [
                new OrderItemRequest
                {
                    ProductId = fx.Product.ProductId,
                    VariantId = fx.VariantM.VariantId,
                    Quantity = 2,
                    UnitPrice = 43000m,
                    Toppings =
                    [
                        new OrderItemToppingRequest { ToppingId = fx.Topping.ToppingId, Quantity = 1, UnitPrice = 8000m }
                    ]
                }
            ]
        });

        // Kiểm tra tích điểm: floor(85,000 / 10,000) = 8 điểm; ban đầu 50 - 10 + 8 = 48 điểm
        var cust = await scope.Db.Customers.AsNoTracking().FirstAsync(c => c.CustomerId == fx.Customer.CustomerId);
        Assert.Equal(48, cust.TotalPoints);
        Assert.Equal(58, cust.LifetimePoints);

        // Trừ kho BOM: 2 * 25g Robusta = 50g (còn 950g); 2 * 40ml sữa = 80ml (còn 920ml)
        // Trừ kho Topping: 2 * 1 * 30g Trân châu = 60g (còn 440g)
        var stocks = await scope.Db.BranchInventories
            .AsNoTracking()
            .Where(bi => bi.BranchId == fx.Branch1.BranchId)
            .ToDictionaryAsync(bi => bi.IngredientId, bi => bi.QuantityOnHand);

        Assert.Equal(950m, stocks[fx.IngCoffee.IngredientId]);
        Assert.Equal(920m, stocks[fx.IngMilk.IngredientId]);
        Assert.Equal(440m, stocks[fx.IngPearl.IngredientId]);

        var updatedShift = await shiftService.CloseShiftAsync(new CloseShiftRequest
        {
            ShiftId = shift.ShiftId,
            ActualClosingCash = 385000m,
            Notes = "Khớp quỹ"
        });
        Assert.Equal(385000m, updatedShift.ExpectedClosingCash);
        Assert.Equal(0m, updatedShift.DifferenceAmount);
        Assert.Equal("CLOSED", updatedShift.Status);
    }

    [Fact]
    public async Task RefundWorkflow_PartialAndFull_ShouldEnforceLimitAndRestockInventory()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var orderService = new OrderService(scope.Db);
        var refundService = new RefundService(scope.Db);

        var order = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            CustomerId = fx.Customer.CustomerId,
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

        long itemId = order.Items.Single().OrderItemId;

        // Hoàn 1 ly (35,000đ) và hoàn nguyên liệu
        var r1 = await refundService.CreateRefundAsync(new RefundCreateRequest
        {
            OrderId = order.OrderId,
            RefundAmount = 35000m,
            RefundMethod = "CASH",
            RefundReason = "Khách đổi ý 1 ly",
            ProcessedByUserId = fx.CashierUser.UserId,
            ReturnIngredientsToInventory = true,
            Items = [new RefundItemRequest { OrderItemId = itemId, VariantId = fx.VariantM.VariantId, Quantity = 1, UnitPrice = 35000m, LineAmount = 35000m }]
        });

        Assert.Equal("COMPLETED", r1.Status);
        var dbOrderAfterR1 = await scope.Db.Orders.AsNoTracking().FirstAsync(o => o.OrderId == order.OrderId);
        Assert.Equal(OrderStatuses.PartiallyRefunded, dbOrderAfterR1.OrderStatus);

        // Chặn hoàn vượt số tiền còn lại (chỉ còn tối đa 35,000đ)
        await Assert.ThrowsAsync<InvalidOperationException>(() => refundService.CreateRefundAsync(new RefundCreateRequest
        {
            OrderId = order.OrderId,
            RefundAmount = 40000m,
            RefundReason = "Vượt hạn mức"
        }));

        // Hoàn nốt 35,000đ còn lại -> chuyển sang REFUNDED
        await refundService.CreateRefundAsync(new RefundCreateRequest
        {
            OrderId = order.OrderId,
            RefundAmount = 35000m,
            RefundMethod = "CASH",
            RefundReason = "Hoàn phần còn lại",
            ReturnIngredientsToInventory = true,
            Items = [new RefundItemRequest { OrderItemId = itemId, VariantId = fx.VariantM.VariantId, Quantity = 1, UnitPrice = 35000m, LineAmount = 35000m }]
        });

        var dbOrderAfterR2 = await scope.Db.Orders.AsNoTracking().FirstAsync(o => o.OrderId == order.OrderId);
        Assert.Equal(OrderStatuses.Refunded, dbOrderAfterR2.OrderStatus);

        // Tồn kho Robusta ban đầu 1000g -> trừ 50g -> hoàn 25g + 25g = 1000g
        var coffeeStock = await scope.Db.BranchInventories.AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);
        Assert.Equal(1000m, coffeeStock.QuantityOnHand);
    }

    [Fact]
    public async Task ProcurementWorkflow_PoAndQcGrn_ShouldOnlyAddAcceptedQuantity()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var procurement = new ProcurementService(scope.Db);

        var po = await procurement.CreatePurchaseOrderAsync(new CreatePurchaseOrderRequest
        {
            SupplierId = fx.Supplier.SupplierId,
            BranchId = fx.Branch1.BranchId,
            CreatedByUserId = fx.CashierUser.UserId,
            DiscountAmount = 20000m,
            TaxAmount = 10000m,
            Items =
            [
                new CreatePurchaseOrderItemRequest { IngredientId = fx.IngCoffee.IngredientId, OrderedQuantity = 500m, UnitPrice = 400m, Uom = "g" }
            ]
        });

        // SubTotal = 200,000; Total = 200,000 - 20,000 + 10,000 = 190,000
        Assert.Equal(200000m, po.SubTotal);
        Assert.Equal(190000m, po.TotalAmount);

        await procurement.UpdatePoStatusAsync(po.PoId, "ORDERED");

        // Tiếp nhận đợt 1: Giao 400g nhưng chỉ đạt QC 350g, trả lại 50g
        var grn = await procurement.ProcessGoodsReceiptAsync(new CreateGoodsReceiptRequest
        {
            PoId = po.PoId,
            BranchId = fx.Branch1.BranchId,
            ReceivedByUserId = fx.CashierUser.UserId,
            Items =
            [
                new CreateGoodsReceiptItemRequest
                {
                    IngredientId = fx.IngCoffee.IngredientId,
                    DeliveredQuantity = 400m,
                    AcceptedQuantity = 350m,
                    QuarantinedQuantity = 0m,
                    RejectedQuantity = 50m,
                    RejectionReason = "Ẩm bao bì",
                    UnitPrice = 400m,
                    Uom = "g"
                }
            ]
        });

        Assert.Equal(140000m, grn.TotalAcceptedAmount);

        var stock = await scope.Db.BranchInventories.AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);
        Assert.Equal(1350m, stock.QuantityOnHand);

        var updatedPo = await procurement.GetPurchaseOrderByIdAsync(po.PoId);
        Assert.Equal("PARTIALLY_RECEIVED", updatedPo!.Status);
    }

    [Fact]
    public async Task StockTransferWorkflow_DispatchReconcileDiscrepancyAndCancelInTransit()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var transferService = new StockTransferService(scope.Db);

        // Kịch bản 1: Điều chuyển có thất thoát trên đường vận chuyển
        var req = await transferService.CreateTransferRequestAsync(new CreateStockTransferRequest
        {
            FromBranchId = fx.Branch1.BranchId,
            ToBranchId = fx.Branch2.BranchId,
            RequestNote = "Chuyển khẩn cấp",
            Items = [new CreateTransferItemRequest { IngredientId = fx.IngCoffee.IngredientId, Quantity = 200m, Uom = "g" }]
        }, fx.CashierUser.UserId);

        var approved = await transferService.ApproveTransferRequestAsync(new ApproveStockTransferRequest
        {
            TransferId = req.TransferId,
            IsApproved = true
        }, fx.CashierUser.UserId);
        Assert.Equal("APPROVED", approved.Status);

        var dispatched = await transferService.DispatchTransferAsync(new DispatchStockTransferRequest
        {
            TransferId = req.TransferId
        }, fx.CashierUser.UserId);
        Assert.Equal("IN_TRANSIT", dispatched.Status);

        int detailId = dispatched.Details.Single().DetailId;
        var reconciled = await transferService.ReceiveAndReconcileAsync(new ReceiveAndReconcileTransferRequest
        {
            TransferId = req.TransferId,
            Items = [new ReconcileTransferItemRequest { DetailId = detailId, ReceivedQuantity = 180m, DiscrepancyReason = "Hao hụt 20g" }]
        }, fx.CashierUser.UserId);

        Assert.Equal("COMPLETED_DISCREPANCY", reconciled.Status);
        Assert.Equal(-20m, reconciled.Details.Single().DiscrepancyQuantity);

        var br1Stock = await scope.Db.BranchInventories.AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);
        var br2Stock = await scope.Db.BranchInventories.AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch2.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);

        Assert.Equal(800m, br1Stock.QuantityOnHand); // 1000 - 200
        Assert.Equal(280m, br2Stock.QuantityOnHand); // 100 + 180

        // Kịch bản 2: Hủy phiếu khi đang IN_TRANSIT phải hoàn tồn về chi nhánh nguồn
        var req2 = await transferService.CreateTransferRequestAsync(new CreateStockTransferRequest
        {
            FromBranchId = fx.Branch1.BranchId,
            ToBranchId = fx.Branch2.BranchId,
            Items = [new CreateTransferItemRequest { IngredientId = fx.IngCoffee.IngredientId, Quantity = 100m, Uom = "g" }]
        }, fx.CashierUser.UserId);
        await transferService.ApproveTransferRequestAsync(new ApproveStockTransferRequest { TransferId = req2.TransferId, IsApproved = true }, fx.CashierUser.UserId);
        await transferService.DispatchTransferAsync(new DispatchStockTransferRequest { TransferId = req2.TransferId }, fx.CashierUser.UserId);

        bool cancelled = await transferService.CancelTransferAsync(req2.TransferId, fx.CashierUser.UserId, "Hủy điều chuyển");
        Assert.True(cancelled);

        var br1AfterCancel = await scope.Db.BranchInventories.AsNoTracking()
            .FirstAsync(bi => bi.BranchId == fx.Branch1.BranchId && bi.IngredientId == fx.IngCoffee.IngredientId);
        Assert.Equal(800m, br1AfterCancel.QuantityOnHand);
    }

    [Fact]
    public async Task AuthenticationWorkflow_MustBlockLockedUserAndUnauthorizedBranch()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var auth = new AuthenticationService(scope.Db);

        // Tài khoản bị khóa phải ném InvalidOperationException
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            auth.AuthenticateAsync("locked_test", "pass123", fx.Branch1.BranchId));

        // Nhân viên chỉ được phân công BR01 đăng nhập vào BR02 phải bị chặn
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            auth.AuthenticateAsync("cashier_test", "pass123", fx.Branch2.BranchId));

        // Đăng nhập đúng chi nhánh BR01 thành công
        var session = await auth.AuthenticateAsync("cashier_test", "pass123", fx.Branch1.BranchId);
        Assert.NotNull(session);
        Assert.Equal("CASHIER", session!.RoleCode);
        Assert.Equal(fx.Branch1.BranchId, session.BranchId);
    }

    [Fact]
    public void HolidayCalendarHelper_ShouldReturnKnownVietnamHolidayMultiplier()
    {
        var noel = HolidayCalendarHelper.CheckHoliday(new DateTime(2026, 12, 24));
        Assert.NotNull(noel);
        Assert.True(noel!.ExpectedSurgeMultiplier >= 2.0);
    }
}
