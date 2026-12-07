using CafeManagement.Core.DTOs.Orders;
using CafeManagement.Core.Models;

namespace CafeManagement.Api.Services.Interfaces;

public interface IOrderService
{
    Task<OrderDto> CreateOrderAsync(CreateOrderRequest req);
    Task<List<OrderDto>> GetOrdersAsync(int? branchId = null, DateTime? from = null, DateTime? to = null);
    Task<OrderDto?> GetOrderByIdAsync(long id);
    Task DeductInventoryForOrderAsync(Order order, int branchId);
}
