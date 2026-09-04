using System.Security.Claims;
using ClinicBookingSystem.Domain.Enums;

namespace ClinicBookingSystem.Application.Common;

public static class RoleHelper
{
    public static bool IsSuperAdmin(ClaimsPrincipal? principal)
        => HasRole(principal, UserRole.SuperAdmin);

    public static bool IsStaff(ClaimsPrincipal? principal)
        => HasRole(principal, UserRole.SuperAdmin)
           || HasRole(principal, UserRole.Admin)
           || HasRole(principal, UserRole.Receptionist);

    public static bool HasRole(ClaimsPrincipal? principal, UserRole role)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return false;

        var roleName = role.ToString();
        var roleNumber = ((int)role).ToString();

        return principal.IsInRole(roleName)
               || principal.IsInRole(roleNumber)
               || principal.HasClaim(c => (c.Type == ClaimTypes.Role || c.Type == "role" || c.Type.EndsWith("/role", StringComparison.OrdinalIgnoreCase) || c.Type.EndsWith("claims/role", StringComparison.OrdinalIgnoreCase))
                                         && (c.Value.Equals(roleName, StringComparison.OrdinalIgnoreCase) || c.Value == roleNumber));
    }

    public static UserRole? ParseRole(string? roleStr)
    {
        if (string.IsNullOrWhiteSpace(roleStr))
            return null;

        if (Enum.TryParse<UserRole>(roleStr, true, out var parsedRole))
            return parsedRole;

        if (int.TryParse(roleStr, out var intRole) && Enum.IsDefined(typeof(UserRole), intRole))
            return (UserRole)intRole;

        return null;
    }
}
