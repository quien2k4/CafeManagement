using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Services.Authentication;
using CafeManagement.Api.Services.Employees;
using CafeManagement.Api.Services.Orders;
using CafeManagement.Api.Services.Reports;
using CafeManagement.Core.Common.Constants;
using CafeManagement.Core.DTOs.Employees;
using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.DTOs.Payments;
using CafeManagement.Core.Models;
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

    [Fact]
    public async Task RBAC_BranchManager_MustNotCreateOwnerOrManager_AndMustNotAssignOtherBranch()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var managerRole = new Role { RoleCode = RoleHierarchy.BranchManager, RoleName = "Quản lý chi nhánh" };
        var baristaRole = new Role { RoleCode = RoleHierarchy.Barista, RoleName = "Pha chế" };
        scope.Db.Roles.AddRange(managerRole, baristaRole);
        await scope.Db.SaveChangesAsync();

        var ownerRole = await scope.Db.Roles.FirstAsync(r => r.RoleCode == RoleHierarchy.Owner);
        var cashierRole = await scope.Db.Roles.FirstAsync(r => r.RoleCode == RoleHierarchy.Cashier);

        var empMgr = new Employee { EmployeeCode = "EMP_MGR", FullName = "Quản Lý CN1", Phone = "0909111222", Status = "ACTIVE" };
        scope.Db.Employees.Add(empMgr);
        await scope.Db.SaveChangesAsync();

        var accMgr = new UserAccount
        {
            EmployeeId = empMgr.EmployeeId,
            Username = "mgr_test",
            PasswordHash = AuthenticationService.HashMd5("pass123"),
            PasswordSalt = "SALT",
            IsActive = true
        };
        scope.Db.UserAccounts.Add(accMgr);
        await scope.Db.SaveChangesAsync();

        scope.Db.UserRoleBranchAssignments.Add(new UserRoleBranchAssignment
        {
            UserId = accMgr.UserId,
            RoleId = managerRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            IsActive = true
        });
        await scope.Db.SaveChangesAsync();

        var empService = new EmployeeService(scope.Db);

        // 1. GetRolesAsync lọc chỉ còn vai trò cấp dưới (CASHIER, BARISTA), không có OWNER hay BRANCH_MANAGER
        var visibleRoles = await empService.GetRolesAsync(accMgr.UserId);
        Assert.DoesNotContain(visibleRoles, r => r.RoleCode == RoleHierarchy.Owner);
        Assert.DoesNotContain(visibleRoles, r => r.RoleCode == RoleHierarchy.BranchManager);
        Assert.Contains(visibleRoles, r => r.RoleCode == RoleHierarchy.Cashier);
        Assert.Contains(visibleRoles, r => r.RoleCode == RoleHierarchy.Barista);

        // 2. Chặn tạo nhân viên với vai trò OWNER hoặc BRANCH_MANAGER
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.CreateEmployeeAsync(new EmployeeCreateRequest
        {
            EmployeeCode = "EMP_FAKE_OWN",
            FullName = "Fake Owner",
            Phone = "0909333444",
            Username = "fake_owner",
            RoleId = ownerRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            ActorUserId = accMgr.UserId
        }));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.CreateEmployeeAsync(new EmployeeCreateRequest
        {
            EmployeeCode = "EMP_FAKE_MGR",
            FullName = "Fake Manager",
            Phone = "0909333445",
            Username = "fake_mgr",
            RoleId = managerRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            ActorUserId = accMgr.UserId
        }));

        // 3. Chặn tạo nhân viên sang chi nhánh khác (BR02)
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.CreateEmployeeAsync(new EmployeeCreateRequest
        {
            EmployeeCode = "EMP_BR2",
            FullName = "NV Chi Nhánh 2",
            Phone = "0909333446",
            Username = "nv_br2",
            RoleId = cashierRole.RoleId,
            BranchId = fx.Branch2.BranchId,
            ActorUserId = accMgr.UserId
        }));

        // 4. Cho phép tạo nhân viên cấp dưới (CASHIER) trong đúng chi nhánh mình quản lý (BR01)
        var createdCashier = await empService.CreateEmployeeAsync(new EmployeeCreateRequest
        {
            EmployeeCode = "EMP_OK",
            FullName = "Thu Ngân Mới",
            Phone = "0909333447",
            Username = "thungan_ok",
            RoleId = cashierRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            ActorUserId = accMgr.UserId
        });
        Assert.Equal(RoleHierarchy.Cashier, createdCashier.RoleCode);
        Assert.Equal(fx.Branch1.BranchId, createdCashier.BranchId);
    }

    [Fact]
    public async Task RBAC_BranchManager_MustNotEscalateOrModifyOwner_WhileOwnerCanManageAll()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var managerRole = new Role { RoleCode = RoleHierarchy.BranchManager, RoleName = "Quản lý chi nhánh" };
        scope.Db.Roles.Add(managerRole);
        await scope.Db.SaveChangesAsync();

        var ownerRole = await scope.Db.Roles.FirstAsync(r => r.RoleCode == RoleHierarchy.Owner);
        var cashierRole = await scope.Db.Roles.FirstAsync(r => r.RoleCode == RoleHierarchy.Cashier);

        var empOwner = new Employee { EmployeeCode = "EMP_OWN", FullName = "Chủ Chuỗi", Phone = "0909888000", Status = "ACTIVE" };
        var empMgr = new Employee { EmployeeCode = "EMP_MGR2", FullName = "Quản Lý CN1", Phone = "0909888001", Status = "ACTIVE" };
        scope.Db.Employees.AddRange(empOwner, empMgr);
        await scope.Db.SaveChangesAsync();

        var accOwner = new UserAccount
        {
            EmployeeId = empOwner.EmployeeId,
            Username = "owner_test",
            PasswordHash = AuthenticationService.HashMd5("pass123"),
            PasswordSalt = "SALT",
            IsActive = true
        };
        var accMgr = new UserAccount
        {
            EmployeeId = empMgr.EmployeeId,
            Username = "mgr_test2",
            PasswordHash = AuthenticationService.HashMd5("pass123"),
            PasswordSalt = "SALT",
            IsActive = true
        };
        scope.Db.UserAccounts.AddRange(accOwner, accMgr);
        await scope.Db.SaveChangesAsync();

        scope.Db.UserRoleBranchAssignments.AddRange(
            new UserRoleBranchAssignment { UserId = accOwner.UserId, RoleId = ownerRole.RoleId, BranchId = fx.Branch1.BranchId, IsActive = true },
            new UserRoleBranchAssignment { UserId = accMgr.UserId, RoleId = managerRole.RoleId, BranchId = fx.Branch1.BranchId, IsActive = true }
        );
        await scope.Db.SaveChangesAsync();

        var empService = new EmployeeService(scope.Db);

        // 1. Manager không được nâng quyền thu ngân lên OWNER
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.UpdateEmployeeAsync(fx.CashierUser.EmployeeId, new EmployeeUpdateRequest
        {
            FullName = "Trần Thu Ngân",
            Phone = "0909000111",
            Status = "ACTIVE",
            Username = fx.CashierUser.Username,
            RoleId = ownerRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            ActorUserId = accMgr.UserId
        }));

        // 2. Manager không được sửa, khóa hoặc reset mật khẩu tài khoản OWNER
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.UpdateEmployeeAsync(empOwner.EmployeeId, new EmployeeUpdateRequest
        {
            FullName = "Sửa Chủ Chuỗi",
            Phone = "0909888000",
            Status = "ACTIVE",
            Username = accOwner.Username,
            RoleId = cashierRole.RoleId,
            BranchId = fx.Branch1.BranchId,
            ActorUserId = accMgr.UserId
        }));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.ToggleStatusAsync(empOwner.EmployeeId, accMgr.UserId));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.ResetPasswordAsync(accOwner.UserId, "123456", accMgr.UserId));

        // 3. OWNER tạo được Quản lý mới ở chi nhánh BR02 và không được tự khóa chính mình
        var createdMgr = await empService.CreateEmployeeAsync(new EmployeeCreateRequest
        {
            EmployeeCode = "EMP_MGR_BR2",
            FullName = "Quản Lý CN2",
            Phone = "0909777888",
            Username = "mgr_br2",
            RoleId = managerRole.RoleId,
            BranchId = fx.Branch2.BranchId,
            ActorUserId = accOwner.UserId
        });
        Assert.Equal(RoleHierarchy.BranchManager, createdMgr.RoleCode);
        Assert.Equal(fx.Branch2.BranchId, createdMgr.BranchId);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => empService.ToggleStatusAsync(empOwner.EmployeeId, accOwner.UserId));
    }

    [Fact]
    public async Task SalesLog_GetSalesLogAsync_MustFilterFastByDateBranchPaymentAndRefundStatus()
    {
        using var scope = new TestDbContextScope();
        var fx = await scope.SeedBasicAsync();

        var orderService = new OrderService(scope.Db);
        var refundService = new RefundService(scope.Db);
        var reportService = new ReportService(scope.Db);

        var orderCashBr1 = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 50000m,
            SubTotal = 35000m,
            FinalAmount = 35000m,
            Items = [new OrderItemRequest { ProductId = fx.Product.ProductId, VariantId = fx.VariantM.VariantId, Quantity = 1, UnitPrice = 35000m }]
        });

        var orderQrBr1 = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch1.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "VIETQR",
            CustomerGivenAmount = 70000m,
            SubTotal = 70000m,
            FinalAmount = 70000m,
            Items = [new OrderItemRequest { ProductId = fx.Product.ProductId, VariantId = fx.VariantM.VariantId, Quantity = 2, UnitPrice = 35000m }]
        });

        var orderBr2 = await orderService.CreateOrderAsync(new CreateOrderRequest
        {
            BranchId = fx.Branch2.BranchId,
            CashierUserId = fx.CashierUser.UserId,
            PaymentMethod = "CASH",
            CustomerGivenAmount = 45000m,
            SubTotal = 45000m,
            FinalAmount = 45000m,
            Items = [new OrderItemRequest { ProductId = fx.Product.ProductId, VariantId = fx.VariantL.VariantId, Quantity = 1, UnitPrice = 45000m }]
        });

        await refundService.CreateRefundAsync(new RefundCreateRequest
        {
            OrderId = orderQrBr1.OrderId,
            RefundAmount = 70000m,
            RefundMethod = "VIETQR",
            RefundReason = "Test lọc đơn hoàn tiền trong SalesLog",
            ProcessedByUserId = fx.CashierUser.UserId
        });

        // Lọc theo chi nhánh 1 hôm nay
        var br1Today = await reportService.GetSalesLogAsync(fx.Branch1.BranchId, "TODAY");
        Assert.Equal(2, br1Today.Count);
        Assert.DoesNotContain(br1Today, o => o.OrderId == orderBr2.OrderId);

        // Lọc theo phương thức VIETQR
        var qrOnly = await reportService.GetSalesLogAsync(fx.Branch1.BranchId, "TODAY", paymentMethod: "VIETQR");
        Assert.Single(qrOnly);
        Assert.Equal(orderQrBr1.OrderId, qrOnly[0].OrderId);
        Assert.Equal(70000m, qrOnly[0].RefundedAmount);

        // Lọc chỉ đơn đã hoàn tiền vs chưa hoàn tiền
        var refundedOnly = await reportService.GetSalesLogAsync(fx.Branch1.BranchId, "TODAY", statusFilter: "REFUNDED_ONLY");
        Assert.Single(refundedOnly);
        Assert.Equal(orderQrBr1.OrderId, refundedOnly[0].OrderId);

        var activeOnly = await reportService.GetSalesLogAsync(fx.Branch1.BranchId, "TODAY", statusFilter: "ACTIVE_ONLY");
        Assert.Single(activeOnly);
        Assert.Equal(orderCashBr1.OrderId, activeOnly[0].OrderId);

        // Lọc theo từ khóa mã đơn
        var byKeyword = await reportService.GetSalesLogAsync(null, "TODAY", keyword: orderBr2.OrderNumber);
        Assert.Single(byKeyword);
        Assert.Equal(orderBr2.OrderId, byKeyword[0].OrderId);
    }
}
