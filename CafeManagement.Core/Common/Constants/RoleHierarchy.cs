namespace CafeManagement.Core.Common.Constants;

public static class RoleHierarchy
{
    public const string Owner = "OWNER";
    public const string Admin = "ADMIN";
    public const string BranchManager = "BRANCH_MANAGER";
    public const string Cashier = "CASHIER";
    public const string Barista = "BARISTA";
    public const string InventoryStaff = "INVENTORY_STAFF";

    public static bool IsOwnerOrAdmin(string? roleCode) =>
        string.Equals(roleCode, Owner, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(roleCode, Admin, StringComparison.OrdinalIgnoreCase);

    public static int GetRank(string? roleCode)
    {
        if (string.IsNullOrWhiteSpace(roleCode)) return 0;

        return roleCode.Trim().ToUpperInvariant() switch
        {
            Owner or Admin => 100,
            BranchManager => 50,
            Cashier or Barista or InventoryStaff => 10,
            _ => 0
        };
    }

    public static bool CanAssignRole(string? actorRoleCode, string? targetRoleCode)
    {
        int targetRank = GetRank(targetRoleCode);
        if (targetRank <= 0) return false;

        if (IsOwnerOrAdmin(actorRoleCode))
        {
            return true;
        }

        if (string.Equals(actorRoleCode, BranchManager, StringComparison.OrdinalIgnoreCase))
        {
            return targetRank < GetRank(BranchManager);
        }

        return false;
    }

    public static bool CanManageTargetEmployee(string? actorRoleCode, int? actorBranchId, string? targetRoleCode, int? targetBranchId)
    {
        if (IsOwnerOrAdmin(actorRoleCode))
        {
            return true;
        }

        if (string.Equals(actorRoleCode, BranchManager, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(targetRoleCode) && GetRank(targetRoleCode) >= GetRank(BranchManager))
            {
                return false;
            }

            if (actorBranchId.HasValue && actorBranchId.Value > 0 &&
                targetBranchId.HasValue && targetBranchId.Value > 0 &&
                actorBranchId.Value != targetBranchId.Value)
            {
                return false;
            }

            return true;
        }

        return false;
    }
}
