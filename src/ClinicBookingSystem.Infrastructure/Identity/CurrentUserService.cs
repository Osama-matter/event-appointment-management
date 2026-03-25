using ClinicBookingSystem.Application.Interfaces;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace ClinicBookingSystem.Infrastructure.Identity;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        => _httpContextAccessor = httpContextAccessor;

    public Guid? UserId
    {
        get
        {
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && Guid.TryParse(claim.Value, out var id) ? id : null;
        }
    }

    public string? Email => _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Email)?.Value;

    public string? Role
    {
        get
        {
            var roleClaim = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value 
                          ?? _httpContextAccessor.HttpContext?.User?.FindFirst("role")?.Value;
            return roleClaim;
        }
    }

    public Guid? TenantId
    {
        get
        {
            // 1. Try "TenantId" claim (standard)
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirst("TenantId")
                      ?? _httpContextAccessor.HttpContext?.User?.FindFirst("tenant_id")
                      ?? _httpContextAccessor.HttpContext?.User?.FindFirst("tenantid");

            if (claim != null && Guid.TryParse(claim.Value, out var id))
                return id;

            // 2. Try Header (X-Tenant-Id)
            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Id"].ToString();
            if (!string.IsNullOrEmpty(header) && Guid.TryParse(header, out var tenantIdFromHeader))
                return tenantIdFromHeader;

            return null;
        }
    }

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated ?? false;
}
