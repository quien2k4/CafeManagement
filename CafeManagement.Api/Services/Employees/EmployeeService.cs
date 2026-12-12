using Microsoft.EntityFrameworkCore;
using CafeManagement.Api.Data;
using CafeManagement.Api.Services.Authentication;
using CafeManagement.Api.Services.Interfaces;
using CafeManagement.Core.Common.Constants;
using CafeManagement.Core.DTOs.Employees;
using CafeManagement.Core.Models;

namespace CafeManagement.Api.Services.Employees;

public class EmployeeService : IEmployeeService
{
    private readonly CafeDbContext _db;

    public EmployeeService(CafeDbContext db)
    {
        _db = db;
    }

    public async Task<List<EmployeeDto>> GetEmployeesAsync()
    {
        var emps = await _db.Employees
            .AsNoTracking()
            .OrderBy(e => e.EmployeeId)
            .ToListAsync();

        var users = await _db.UserAccounts
            .AsNoTracking()
            .ToListAsync();

        var assignments = await _db.UserRoleBranchAssignments
            .AsNoTracking()
            .Include(a => a.Role)
            .Include(a => a.Branch)
            .ToListAsync();

        var list = new List<EmployeeDto>();
        foreach (var emp in emps)
        {
            var user = users.FirstOrDefault(u => u.EmployeeId == emp.EmployeeId);
            var assign = user != null ? assignments.FirstOrDefault(a => a.UserId == user.UserId) : null;

            list.Add(new EmployeeDto
            {
                EmployeeId = emp.EmployeeId,
                EmployeeCode = emp.EmployeeCode,
                FullName = emp.FullName,
                Phone = emp.Phone,
                Email = emp.Email,
                CitizenId = emp.CitizenId,
                Status = emp.Status,
                HireDate = emp.HireDate,
                UserId = user?.UserId,
                Username = user?.Username ?? string.Empty,
                RoleId = assign?.RoleId,
                RoleCode = assign?.Role?.RoleCode ?? string.Empty,
                RoleName = assign?.Role?.RoleName ?? "Chưa phân vai trò",
                BranchId = assign?.BranchId,
                BranchName = assign?.Branch?.BranchName ?? "Chưa gán chi nhánh"
            });
        }

        return list;
    }

    public async Task<List<RoleDto>> GetRolesAsync(int? actorUserId = null)
    {
        var roles = await _db.Roles.AsNoTracking().OrderBy(r => r.RoleId).ToListAsync();

        if (actorUserId.HasValue && actorUserId.Value > 0)
        {
            var actor = await ResolveActorAuthorityAsync(actorUserId.Value);
            roles = roles.Where(r => RoleHierarchy.CanAssignRole(actor.RoleCode, r.RoleCode)).ToList();
        }

        return roles.Select(r => new RoleDto
        {
            RoleId = r.RoleId,
            RoleCode = r.RoleCode,
            RoleName = r.RoleName
        }).ToList();
    }

    public async Task<EmployeeDto> CreateEmployeeAsync(EmployeeCreateRequest req)
    {
        var targetRole = await _db.Roles.FindAsync(req.RoleId);
        if (targetRole == null)
        {
            throw new InvalidOperationException("Vai trò được chọn không tồn tại!");
        }

        if (req.ActorUserId.HasValue && req.ActorUserId.Value > 0)
        {
            var actor = await ResolveActorAuthorityAsync(req.ActorUserId.Value);
            if (!RoleHierarchy.CanAssignRole(actor.RoleCode, targetRole.RoleCode))
            {
                throw new UnauthorizedAccessException($"Vai trò '{actor.RoleCode}' không có quyền tạo tài khoản với vai trò '{targetRole.RoleName}'!");
            }

            if (!RoleHierarchy.IsOwnerOrAdmin(actor.RoleCode) &&
                actor.BranchId.HasValue && actor.BranchId.Value > 0 &&
                req.BranchId != actor.BranchId.Value)
            {
                throw new UnauthorizedAccessException("Quản lý chi nhánh chỉ được thêm nhân viên vào đúng chi nhánh mình phụ trách!");
            }
        }

        string username = req.Username.Trim().ToLower();
        if (await _db.UserAccounts.AnyAsync(u => u.Username.ToLower() == username))
        {
            throw new InvalidOperationException($"Tên đăng nhập '{req.Username}' đã tồn tại!");
        }

        var emp = new Employee
        {
            EmployeeCode = req.EmployeeCode.Trim(),
            FullName = req.FullName.Trim(),
            Phone = req.Phone.Trim(),
            Email = req.Email?.Trim(),
            CitizenId = req.CitizenId?.Trim(),
            Status = req.Status,
            HireDate = DateTime.UtcNow
        };

        _db.Employees.Add(emp);
        await _db.SaveChangesAsync();

        string salt = "SALT_CAFE_2026";
        string pwdHash = AuthenticationService.HashMd5(string.IsNullOrWhiteSpace(req.Password) ? "123456" : req.Password);

        var user = new UserAccount
        {
            EmployeeId = emp.EmployeeId,
            Username = username,
            PasswordHash = pwdHash,
            PasswordSalt = salt,
            IsActive = req.Status == "ACTIVE"
        };
        _db.UserAccounts.Add(user);
        await _db.SaveChangesAsync();

        var assignment = new UserRoleBranchAssignment
        {
            UserId = user.UserId,
            RoleId = req.RoleId,
            BranchId = req.BranchId,
            IsActive = true,
            AssignedAt = DateTime.UtcNow
        };
        _db.UserRoleBranchAssignments.Add(assignment);
        await _db.SaveChangesAsync();

        var branch = await _db.Branches.FindAsync(req.BranchId);

        return new EmployeeDto
        {
            EmployeeId = emp.EmployeeId,
            EmployeeCode = emp.EmployeeCode,
            FullName = emp.FullName,
            Phone = emp.Phone,
            Email = emp.Email,
            CitizenId = emp.CitizenId,
            Status = emp.Status,
            HireDate = emp.HireDate,
            UserId = user.UserId,
            Username = user.Username,
            RoleId = req.RoleId,
            RoleCode = targetRole.RoleCode,
            RoleName = targetRole.RoleName,
            BranchId = req.BranchId,
            BranchName = branch?.BranchName ?? string.Empty
        };
    }

    public async Task<EmployeeDto> UpdateEmployeeAsync(int id, EmployeeUpdateRequest req)
    {
        var emp = await _db.Employees.FindAsync(id);
        if (emp == null)
        {
            throw new KeyNotFoundException($"Không tìm thấy nhân viên ID {id}");
        }

        var targetRole = await _db.Roles.FindAsync(req.RoleId);
        if (targetRole == null)
        {
            throw new InvalidOperationException("Vai trò được chọn không tồn tại!");
        }

        string username = req.Username.Trim().ToLower();
        var existingUser = await _db.UserAccounts.FirstOrDefaultAsync(u => u.EmployeeId == id);

        if (req.ActorUserId.HasValue && req.ActorUserId.Value > 0)
        {
            var actor = await ResolveActorAuthorityAsync(req.ActorUserId.Value);

            if (existingUser != null)
            {
                var currentTarget = await ResolveTargetAuthorityAsync(existingUser.UserId);
                if (!RoleHierarchy.CanManageTargetEmployee(actor.RoleCode, actor.BranchId, currentTarget.RoleCode, currentTarget.BranchId))
                {
                    throw new UnauthorizedAccessException("Bạn không có quyền chỉnh sửa tài khoản có vai trò ngang cấp/cấp cao hơn hoặc thuộc chi nhánh khác!");
                }
            }

            if (!RoleHierarchy.CanAssignRole(actor.RoleCode, targetRole.RoleCode))
            {
                throw new UnauthorizedAccessException($"Bạn không có quyền gán vai trò '{targetRole.RoleName}' cho nhân viên!");
            }

            if (!RoleHierarchy.IsOwnerOrAdmin(actor.RoleCode) &&
                actor.BranchId.HasValue && actor.BranchId.Value > 0 &&
                req.BranchId != actor.BranchId.Value)
            {
                throw new UnauthorizedAccessException("Quản lý chi nhánh không được chuyển nhân viên sang chi nhánh khác!");
            }
        }

        if (await _db.UserAccounts.AnyAsync(u => u.Username.ToLower() == username && (existingUser == null || u.UserId != existingUser.UserId)))
        {
            throw new InvalidOperationException($"Tên đăng nhập '{req.Username}' đã được sử dụng bởi nhân viên khác!");
        }

        emp.FullName = req.FullName.Trim();
        emp.Phone = req.Phone.Trim();
        emp.Email = req.Email?.Trim();
        emp.CitizenId = req.CitizenId?.Trim();
        emp.Status = req.Status;

        if (existingUser == null)
        {
            existingUser = new UserAccount
            {
                EmployeeId = emp.EmployeeId,
                Username = username,
                PasswordHash = AuthenticationService.HashMd5("123456"),
                PasswordSalt = "SALT_CAFE_2026",
                IsActive = emp.Status == "ACTIVE",
                IsLocked = emp.Status != "ACTIVE"
            };
            _db.UserAccounts.Add(existingUser);
            await _db.SaveChangesAsync();
        }
        else
        {
            existingUser.Username = username;
            existingUser.IsActive = emp.Status == "ACTIVE";
            existingUser.IsLocked = emp.Status != "ACTIVE";
            if (req.ResetPassword)
            {
                existingUser.PasswordHash = AuthenticationService.HashMd5("123456");
            }
        }

        // Cập nhật phân quyền
        var oldAssignments = await _db.UserRoleBranchAssignments.Where(a => a.UserId == existingUser.UserId).ToListAsync();
        _db.UserRoleBranchAssignments.RemoveRange(oldAssignments);

        _db.UserRoleBranchAssignments.Add(new UserRoleBranchAssignment
        {
            UserId = existingUser.UserId,
            RoleId = req.RoleId,
            BranchId = req.BranchId,
            IsActive = true,
            AssignedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();

        var branch = await _db.Branches.FindAsync(req.BranchId);

        return new EmployeeDto
        {
            EmployeeId = emp.EmployeeId,
            EmployeeCode = emp.EmployeeCode,
            FullName = emp.FullName,
            Phone = emp.Phone,
            Email = emp.Email,
            CitizenId = emp.CitizenId,
            Status = emp.Status,
            HireDate = emp.HireDate,
            UserId = existingUser.UserId,
            Username = existingUser.Username,
            RoleId = req.RoleId,
            RoleCode = targetRole.RoleCode,
            RoleName = targetRole.RoleName,
            BranchId = req.BranchId,
            BranchName = branch?.BranchName ?? string.Empty
        };
    }

    public async Task<bool> ToggleStatusAsync(int employeeId, int? actorUserId = null)
    {
        var emp = await _db.Employees.FindAsync(employeeId);
        if (emp == null) return false;

        var user = await _db.UserAccounts.FirstOrDefaultAsync(u => u.EmployeeId == employeeId);

        if (actorUserId.HasValue && actorUserId.Value > 0)
        {
            if (user != null && user.UserId == actorUserId.Value)
            {
                throw new UnauthorizedAccessException("Bạn không thể tự khóa tài khoản đang đăng nhập của chính mình!");
            }

            var actor = await ResolveActorAuthorityAsync(actorUserId.Value);
            if (user != null)
            {
                var target = await ResolveTargetAuthorityAsync(user.UserId);
                if (!RoleHierarchy.CanManageTargetEmployee(actor.RoleCode, actor.BranchId, target.RoleCode, target.BranchId))
                {
                    throw new UnauthorizedAccessException("Bạn không có quyền khóa/mở tài khoản có vai trò ngang cấp/cấp cao hơn hoặc thuộc chi nhánh khác!");
                }
            }
        }

        emp.Status = emp.Status == "ACTIVE" ? "INACTIVE" : "ACTIVE";

        if (user != null)
        {
            user.IsActive = emp.Status == "ACTIVE";
            user.IsLocked = emp.Status != "ACTIVE";
        }

        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> ResetPasswordAsync(int userId, string newPassword, int? actorUserId = null)
    {
        var user = await _db.UserAccounts.FindAsync(userId);
        if (user == null) return false;

        if (actorUserId.HasValue && actorUserId.Value > 0)
        {
            var actor = await ResolveActorAuthorityAsync(actorUserId.Value);
            var target = await ResolveTargetAuthorityAsync(user.UserId);
            if (!RoleHierarchy.CanManageTargetEmployee(actor.RoleCode, actor.BranchId, target.RoleCode, target.BranchId))
            {
                throw new UnauthorizedAccessException("Bạn không có quyền đặt lại mật khẩu cho tài khoản có vai trò ngang cấp/cấp cao hơn hoặc thuộc chi nhánh khác!");
            }
        }

        user.PasswordHash = AuthenticationService.HashMd5(newPassword);
        await _db.SaveChangesAsync();
        return true;
    }

    private async Task<(string RoleCode, int? BranchId)> ResolveActorAuthorityAsync(int actorUserId)
    {
        var user = await _db.UserAccounts
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserId == actorUserId);

        if (user == null || !user.IsActive || user.IsLocked)
        {
            throw new UnauthorizedAccessException("Tài khoản thực hiện thao tác không hợp lệ hoặc đang bị khóa!");
        }

        var assignments = await _db.UserRoleBranchAssignments
            .AsNoTracking()
            .Include(a => a.Role)
            .Where(a => a.UserId == actorUserId && a.IsActive)
            .ToListAsync();

        var primary = assignments
            .OrderByDescending(a => RoleHierarchy.GetRank(a.Role?.RoleCode))
            .FirstOrDefault();

        if (primary?.Role == null)
        {
            throw new UnauthorizedAccessException("Tài khoản không có phân quyền hợp lệ để thực hiện thao tác này!");
        }

        return (primary.Role.RoleCode, primary.BranchId);
    }

    private async Task<(string? RoleCode, int? BranchId)> ResolveTargetAuthorityAsync(int targetUserId)
    {
        var assignments = await _db.UserRoleBranchAssignments
            .AsNoTracking()
            .Include(a => a.Role)
            .Where(a => a.UserId == targetUserId)
            .ToListAsync();

        var primary = assignments
            .OrderByDescending(a => a.IsActive)
            .ThenByDescending(a => RoleHierarchy.GetRank(a.Role?.RoleCode))
            .FirstOrDefault();

        return (primary?.Role?.RoleCode, primary?.BranchId);
    }
}
