using CafeManagement.Core.DTOs.Employees;

namespace CafeManagement.Api.Services.Interfaces;

public interface IEmployeeService
{
    Task<List<EmployeeDto>> GetEmployeesAsync();
    Task<List<RoleDto>> GetRolesAsync(int? actorUserId = null);
    Task<EmployeeDto> CreateEmployeeAsync(EmployeeCreateRequest req);
    Task<EmployeeDto> UpdateEmployeeAsync(int id, EmployeeUpdateRequest req);
    Task<bool> ToggleStatusAsync(int employeeId, int? actorUserId = null);
    Task<bool> ResetPasswordAsync(int userId, string newPassword, int? actorUserId = null);
}
