using CafeManagement.Core.DTOs.Employees;
using CafeManagement.Core.Models;

namespace CafeManagement.Wpf.Services.Http;

public class EmployeeApiClient
{
    private static readonly Lazy<EmployeeApiClient> _instance = new(() => new EmployeeApiClient());
    public static EmployeeApiClient Instance => _instance.Value;

    private readonly ApiClient _api;

    public EmployeeApiClient() : this(ApiClient.Instance)
    {
    }

    public EmployeeApiClient(ApiClient api)
    {
        _api = api;
    }

    public async Task<List<EmployeeDto>> GetEmployeesAsync()
    {
        try
        {
            var list = await _api.GetAsync<List<EmployeeDto>>("/api/employees");
            return list ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task<List<Role>> GetRolesAsync(int? actorUserId = null)
    {
        try
        {
            string url = actorUserId.HasValue && actorUserId.Value > 0
                ? $"/api/employees/roles?actorUserId={actorUserId.Value}"
                : "/api/employees/roles";

            var list = await _api.GetAsync<List<RoleDto>>(url);
            return list?.Select(r => new Role
            {
                RoleId = r.RoleId,
                RoleCode = r.RoleCode,
                RoleName = r.RoleName
            }).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task<EmployeeDto?> CreateEmployeeAsync(EmployeeCreateRequest req)
    {
        return await _api.PostAsync<EmployeeCreateRequest, EmployeeDto>("/api/employees", req);
    }

    public async Task<EmployeeDto?> UpdateEmployeeAsync(int id, EmployeeUpdateRequest req)
    {
        return await _api.PutAsync<EmployeeUpdateRequest, EmployeeDto>($"/api/employees/{id}", req);
    }

    public async Task<bool> ToggleStatusAsync(int id, int? actorUserId = null)
    {
        string url = actorUserId.HasValue && actorUserId.Value > 0
            ? $"/api/employees/{id}/toggle-status?actorUserId={actorUserId.Value}"
            : $"/api/employees/{id}/toggle-status";

        return await _api.PostAsync(url, new { });
    }

    public async Task<bool> ResetPasswordAsync(int userId, string newPassword = "123456", int? actorUserId = null)
    {
        return await _api.PostAsync("/api/employees/reset-password", new ResetPasswordRequest
        {
            UserId = userId,
            NewPassword = newPassword,
            ActorUserId = actorUserId
        });
    }
}
