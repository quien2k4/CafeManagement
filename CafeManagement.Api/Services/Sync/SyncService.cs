using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Data;
using CafeManagement.Api.Services.Interfaces;
using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.DTOs.Sync;
using CafeManagement.Core.Models;

namespace CafeManagement.Api.Services.Sync;

public class SyncService : ISyncService
{
    private readonly CafeDbContext _db;
    private readonly IOrderService _orderService;

    public SyncService(CafeDbContext db, IOrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    public Task<HealthCheckResponse> CheckHealthAsync()
    {
        return Task.FromResult(new HealthCheckResponse
        {
            Status = "ONLINE",
            ServerTime = DateTime.UtcNow,
            Version = "1.0.0"
        });
    }

    public async Task<SyncBatchResponse> SyncBatchOrdersAsync(SyncBatchRequest batch)
    {
        var response = new SyncBatchResponse
        {
            TotalSubmitted = batch.Orders.Count
        };

        foreach (var offlineOrder in batch.Orders)
        {
            try
            {
                // Kiểm tra xem đơn này đã từng được đồng bộ lên Server chưa
                var existingOrder = await _db.Orders
                    .Include(o => o.Items)
                        .ThenInclude(i => i.Toppings)
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(o => 
                        (!string.IsNullOrEmpty(offlineOrder.LocalId) && o.Note != null && o.Note.Contains(offlineOrder.LocalId)) ||
                        (!string.IsNullOrEmpty(offlineOrder.OrderNumber) && o.OrderNumber == offlineOrder.OrderNumber));

                if (existingOrder != null)
                {
                    // Đã tồn tại đơn trên Server -> Kiểm tra có xung đột về tiền hoặc trạng thái không
                    decimal localFinal = offlineOrder.OrderRequest.FinalAmount;
                    decimal serverFinal = existingOrder.FinalAmount;

                    if (Math.Abs(localFinal - serverFinal) > 0.01m)
                    {
                        // XUNG ĐỘT (Conflict): Local và Server khác tổng tiền
                        string serverPaymentMethod = existingOrder.Payments
                            .OrderByDescending(p => p.PaidAt)
                            .FirstOrDefault()?.PaymentMethod ?? "CASH";
                        int localCups = offlineOrder.OrderRequest.Items.Sum(i => Math.Max(1, i.Quantity));
                        int serverCups = existingOrder.Items.Sum(i => Math.Max(1, i.Quantity));

                        response.ConflictCount++;
                        response.Results.Add(new SyncItemResult
                        {
                            LocalId = offlineOrder.LocalId,
                            Status = "CONFLICT",
                            ServerOrderId = existingOrder.OrderId,
                            ServerOrderNumber = existingOrder.OrderNumber,
                            Message = $"Xung đột dữ liệu: Quầy={localFinal:N0}đ, Máy chủ={serverFinal:N0}đ",
                            ConflictDetail = new SyncConflictDetailDto
                            {
                                LocalId = offlineOrder.LocalId,
                                OrderNumber = existingOrder.OrderNumber,
                                ServerOrderId = existingOrder.OrderId,
                                ConflictReason = $"Phát hiện sai lệch tiền giữa quầy ({localFinal:N0} đ) và máy chủ ({serverFinal:N0} đ)",
                                LocalSubTotal = offlineOrder.OrderRequest.SubTotal,
                                LocalDiscount = offlineOrder.OrderRequest.DiscountAmount,
                                LocalFinalAmount = localFinal,
                                LocalPaymentMethod = offlineOrder.OrderRequest.PaymentMethod,
                                LocalItemsSummary = $"{offlineOrder.OrderRequest.Items.Count} dòng ({localCups} ly)",
                                LocalCreatedAt = offlineOrder.CreatedAt,
                                ServerSubTotal = existingOrder.SubTotal,
                                ServerDiscount = existingOrder.DiscountAmount,
                                ServerFinalAmount = serverFinal,
                                ServerPaymentMethod = serverPaymentMethod,
                                ServerItemsSummary = $"{existingOrder.Items.Count} dòng ({serverCups} ly)",
                                ServerCreatedAt = existingOrder.CreatedAt,
                                ServerStatus = existingOrder.OrderStatus
                            }
                        });
                        continue;
                    }
                    else
                    {
                        // Đã đồng bộ trước đó và khớp dữ liệu hoàn toàn
                        response.SuccessCount++;
                        response.Results.Add(new SyncItemResult
                        {
                            LocalId = offlineOrder.LocalId,
                            Status = "SUCCESS",
                            ServerOrderId = existingOrder.OrderId,
                            ServerOrderNumber = existingOrder.OrderNumber,
                            Message = "Đơn hàng đã được đồng bộ trước đó."
                        });
                        continue;
                    }
                }

                // Chưa có trên server -> Tạo đơn mới từ dữ liệu Offline
                var req = offlineOrder.OrderRequest;
                if (req.Items == null || req.Items.Count == 0)
                {
                    response.ErrorCount++;
                    response.Results.Add(new SyncItemResult
                    {
                        LocalId = offlineOrder.LocalId,
                        Status = "ERROR",
                        Message = "Đơn hàng offline không có món nào."
                    });
                    continue;
                }

                var createdDto = await _orderService.CreateOrderAsync(req);

                // Cập nhật lại thông tin đồng bộ vào Note và thời gian gốc của đơn hàng
                var createdOrder = await _db.Orders.FindAsync(createdDto.OrderId);
                if (createdOrder != null)
                {
                    createdOrder.Note = $"[Offline Sync: {offlineOrder.LocalId}] " + (createdOrder.Note ?? "");
                    if (offlineOrder.CreatedAt > DateTime.MinValue)
                    {
                        createdOrder.CreatedAt = offlineOrder.CreatedAt;
                    }
                    await _db.SaveChangesAsync();
                }

                response.SuccessCount++;
                response.Results.Add(new SyncItemResult
                {
                    LocalId = offlineOrder.LocalId,
                    Status = "SUCCESS",
                    ServerOrderId = createdDto.OrderId,
                    ServerOrderNumber = createdDto.OrderNumber,
                    Message = "Đồng bộ thành công lên máy chủ."
                });
            }
            catch (Exception ex)
            {
                response.ErrorCount++;
                response.Results.Add(new SyncItemResult
                {
                    LocalId = offlineOrder.LocalId,
                    Status = "ERROR",
                    Message = $"Lỗi đồng bộ: {ex.Message}"
                });
            }
        }

        return response;
    }

    public async Task<SyncItemResult> ResolveConflictAsync(ResolveConflictRequest req)
    {
        if (req.ResolutionChoice == "USE_LOCAL")
        {
            if (req.LocalOrderData == null)
            {
                return new SyncItemResult
                {
                    LocalId = req.LocalId,
                    Status = "ERROR",
                    Message = "Thiếu dữ liệu đơn hàng cục bộ để ghi đè máy chủ."
                };
            }

            await using var tx = await _db.Database.BeginTransactionAsync();

            Order? order = await FindTargetOrderForConflictAsync(req.ServerOrderId, req.LocalId, includeDetails: true);
            if (order == null)
            {
                return new SyncItemResult
                {
                    LocalId = req.LocalId,
                    Status = "ERROR",
                    Message = "Không tìm thấy đơn hàng cần giải quyết xung đột."
                };
            }

            decimal oldFinalAmount = order.FinalAmount;
            var primaryPayment = order.Payments.OrderByDescending(p => p.PaidAt).FirstOrDefault();
            string oldPaymentMethod = primaryPayment?.PaymentMethod ?? "CASH";
            string newPaymentMethod = string.IsNullOrWhiteSpace(req.LocalOrderData.PaymentMethod)
                ? "CASH"
                : req.LocalOrderData.PaymentMethod;

            // 1. Hoàn trả tồn kho đã trừ của đơn cũ trước khi đồng bộ danh sách món mới
            var oldConsumptions = await _db.InventoryTransactions
                .Where(t => t.BranchId == order.BranchId &&
                            t.ReferenceId == order.OrderNumber &&
                            t.TransactionType == "SALE_CONSUMPTION" &&
                            t.QuantityChange < 0)
                .ToListAsync();

            foreach (var oldTx in oldConsumptions)
            {
                decimal restoreQty = Math.Abs(oldTx.QuantityChange);
                var stock = await _db.BranchInventories
                    .FirstOrDefaultAsync(bi => bi.BranchId == order.BranchId && bi.IngredientId == oldTx.IngredientId);

                if (stock != null)
                {
                    stock.QuantityOnHand += restoreQty;
                    stock.UpdatedAt = DateTime.UtcNow;

                    string rollbackNote = $"[Đối soát xung đột Use Local] Hoàn kho đơn #{order.OrderNumber}";
                    _db.InventoryTransactions.Add(new InventoryTransaction
                    {
                        BranchId = order.BranchId,
                        IngredientId = oldTx.IngredientId,
                        TransactionType = "STOCK_ADJUSTMENT",
                        QuantityChange = restoreQty,
                        BalanceAfter = stock.QuantityOnHand,
                        ReferenceType = "SYNC_CONFLICT_ROLLBACK",
                        ReferenceId = order.OrderNumber,
                        Note = rollbackNote.Length > 255 ? rollbackNote[..255] : rollbackNote,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            // 2. Thay thế toàn bộ chi tiết món và topping theo dữ liệu Local
            if (req.LocalOrderData.Items != null && req.LocalOrderData.Items.Count > 0)
            {
                var oldToppings = order.Items.SelectMany(i => i.Toppings).ToList();
                if (oldToppings.Count > 0)
                {
                    _db.OrderItemToppings.RemoveRange(oldToppings);
                }
                if (order.Items.Count > 0)
                {
                    _db.OrderItems.RemoveRange(order.Items);
                    order.Items.Clear();
                }

                string defaultItemStatus = order.OrderStatus == "COMPLETED" ? "SERVED" : "QUEUED";
                foreach (var cart in req.LocalOrderData.Items)
                {
                    var newItem = new OrderItem
                    {
                        OrderId = order.OrderId,
                        VariantId = cart.VariantId > 0 ? cart.VariantId : 1,
                        Quantity = cart.Quantity,
                        UnitPrice = cart.UnitPrice,
                        SubTotal = cart.UnitPrice * cart.Quantity,
                        SugarLevel = cart.Sugar,
                        IceLevel = cart.Ice,
                        Note = cart.Note,
                        ItemStatus = defaultItemStatus
                    };

                    foreach (var top in cart.Toppings)
                    {
                        newItem.Toppings.Add(new OrderItemTopping
                        {
                            ToppingId = top.ToppingId,
                            Quantity = top.Quantity,
                            UnitPrice = top.UnitPrice
                        });
                    }

                    order.Items.Add(newItem);
                }
            }

            // 3. Cập nhật thông tin đơn hàng, thanh toán và biên nhận
            order.SubTotal = req.LocalOrderData.SubTotal;
            order.DiscountAmount = req.LocalOrderData.DiscountAmount;
            order.FinalAmount = req.LocalOrderData.FinalAmount;
            if (!string.IsNullOrWhiteSpace(req.LocalOrderData.OrderType))
            {
                order.OrderType = req.LocalOrderData.OrderType;
            }
            order.Note = AppendNoteSafe(order.Note, $" [Conflict Resolved: Used Local {DateTime.UtcNow:HH:mm dd/MM}]");

            if (primaryPayment != null)
            {
                primaryPayment.PaymentMethod = newPaymentMethod;
                primaryPayment.Amount = req.LocalOrderData.FinalAmount;
                primaryPayment.TransactionCode = newPaymentMethod == "VIETQR" ? $"QR_{order.OrderNumber}" : null;
            }
            else
            {
                _db.Payments.Add(new Payment
                {
                    OrderId = order.OrderId,
                    PaymentMethod = newPaymentMethod,
                    Amount = req.LocalOrderData.FinalAmount,
                    Status = "SUCCESS",
                    TransactionCode = newPaymentMethod == "VIETQR" ? $"QR_{order.OrderNumber}" : null,
                    CashierUserId = order.CashierUserId,
                    PaidAt = DateTime.UtcNow
                });
            }

            var receipt = await _db.OrderReceipts.FirstOrDefaultAsync(r => r.OrderId == order.OrderId);
            if (receipt != null)
            {
                receipt.TotalAmount = req.LocalOrderData.FinalAmount;
                receipt.AmountPaid = req.LocalOrderData.CustomerGivenAmount > 0
                    ? req.LocalOrderData.CustomerGivenAmount
                    : req.LocalOrderData.FinalAmount;
                receipt.ChangeAmount = Math.Max(0, receipt.AmountPaid - req.LocalOrderData.FinalAmount);
            }

            // 4. Điều chỉnh doanh thu ca làm việc nếu đơn thuộc một ca đang ghi nhận
            if (order.ShiftId.HasValue && order.ShiftId.Value > 0)
            {
                var shift = await _db.WorkShifts.FindAsync(order.ShiftId.Value);
                if (shift != null)
                {
                    if (oldPaymentMethod == "CASH") shift.CashSales -= oldFinalAmount;
                    else shift.VietQrSales -= oldFinalAmount;

                    if (newPaymentMethod == "CASH") shift.CashSales += req.LocalOrderData.FinalAmount;
                    else shift.VietQrSales += req.LocalOrderData.FinalAmount;

                    shift.CashSales = Math.Max(0, shift.CashSales);
                    shift.VietQrSales = Math.Max(0, shift.VietQrSales);
                    shift.TotalSales = Math.Max(0, shift.TotalSales - oldFinalAmount + req.LocalOrderData.FinalAmount);
                    shift.ExpectedClosingCash = shift.OpeningCash + shift.CashSales;
                }
            }

            await _db.SaveChangesAsync();

            // 5. Trừ lại tồn kho theo danh sách món mới từ quầy POS
            await _orderService.DeductInventoryForOrderAsync(order, order.BranchId);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return new SyncItemResult
            {
                LocalId = req.LocalId,
                Status = "SUCCESS",
                ServerOrderId = order.OrderId,
                ServerOrderNumber = order.OrderNumber,
                Message = "Đã cập nhật đầy đủ đơn hàng, thanh toán, ca làm việc và tồn kho theo dữ liệu quầy (Use Local)."
            };
        }
        else if (req.ResolutionChoice == "USE_SERVER")
        {
            // Người dùng chọn USE_SERVER: Xác nhận giữ nguyên dữ liệu máy chủ và ghi dấu đối soát
            Order? order = await FindTargetOrderForConflictAsync(req.ServerOrderId, req.LocalId, includeDetails: false);
            if (order == null)
            {
                return new SyncItemResult
                {
                    LocalId = req.LocalId,
                    Status = "ERROR",
                    Message = "Không tìm thấy đơn hàng trên máy chủ để xác nhận (Use Server)."
                };
            }

            order.Note = AppendNoteSafe(order.Note, $" [Conflict Resolved: Used Server {DateTime.UtcNow:HH:mm dd/MM}]");
            await _db.SaveChangesAsync();

            return new SyncItemResult
            {
                LocalId = req.LocalId,
                Status = "SUCCESS",
                ServerOrderId = order.OrderId,
                ServerOrderNumber = order.OrderNumber,
                Message = "Đã xác nhận giữ nguyên số liệu máy chủ (Use Server)."
            };
        }

        return new SyncItemResult
        {
            LocalId = req.LocalId,
            Status = "ERROR",
            Message = "Lựa chọn xử lý xung đột không hợp lệ."
        };
    }

    private async Task<Order?> FindTargetOrderForConflictAsync(long? serverOrderId, string? localId, bool includeDetails)
    {
        IQueryable<Order> query = _db.Orders;
        if (includeDetails)
        {
            query = query
                .Include(o => o.Items)
                    .ThenInclude(i => i.Toppings)
                .Include(o => o.Payments);
        }

        if (serverOrderId.HasValue && serverOrderId.Value > 0)
        {
            return await query.FirstOrDefaultAsync(o => o.OrderId == serverOrderId.Value);
        }

        if (!string.IsNullOrEmpty(localId))
        {
            return await query.FirstOrDefaultAsync(o => o.Note != null && o.Note.Contains(localId));
        }

        return null;
    }

    private static string AppendNoteSafe(string? currentNote, string suffix)
    {
        string combined = string.IsNullOrWhiteSpace(currentNote)
            ? suffix.TrimStart()
            : currentNote + suffix;

        if (combined.Length <= 255) return combined;
        return combined[..255];
    }
}
