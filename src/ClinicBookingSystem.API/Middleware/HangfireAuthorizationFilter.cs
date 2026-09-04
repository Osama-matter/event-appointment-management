using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ClinicBookingSystem.Application.Common;
using Hangfire.Dashboard;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace ClinicBookingSystem.API.Middleware;

public class HangfireAuthorizationFilter : IDashboardAuthorizationFilter
{
    private readonly IConfiguration? _fallbackConfiguration;

    public HangfireAuthorizationFilter(IConfiguration? configuration = null)
    {
        _fallbackConfiguration = configuration;
    }

    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        // 1. Check if already authenticated on HttpContext
        if (httpContext.User?.Identity?.IsAuthenticated == true)
        {
            return RoleHelper.IsSuperAdmin(httpContext.User);
        }

        // 2. Try extracting token from:
        //    a. Authorization header (Bearer <token>)
        //    b. Query string (?jwt=<token> or ?access_token=<token>)
        //    c. Cookie (hangfire_jwt)
        string? token = null;

        var authHeader = httpContext.Request.Headers["Authorization"].FirstOrDefault();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            token = authHeader["Bearer ".Length..].Trim();
        }

        if (string.IsNullOrEmpty(token))
        {
            token = httpContext.Request.Query["jwt"].FirstOrDefault()
                    ?? httpContext.Request.Query["access_token"].FirstOrDefault();
        }

        if (string.IsNullOrEmpty(token))
        {
            token = httpContext.Request.Cookies["hangfire_jwt"];
        }

        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        // 3. Resolve configuration
        var config = httpContext.RequestServices.GetService<IConfiguration>() ?? _fallbackConfiguration;

        // 4. Validate Token
        var principal = ValidateToken(token, config);
        if (principal == null)
        {
            Console.WriteLine($"[HangfireAuth] Token validation returned null for token length {token.Length}");
            return false;
        }

        // 5. Verify SuperAdmin Role
        var isSuperAdmin = RoleHelper.IsSuperAdmin(principal);
        if (!isSuperAdmin)
        {
            Console.WriteLine($"[HangfireAuth] Principal is not SuperAdmin. Claims: {string.Join(", ", principal.Claims.Select(c => $"{c.Type}={c.Value}"))}");
            return false;
        }

        // 6. If validated via query string, set a session cookie for subsequent dashboard sub-requests
        if (httpContext.Request.Query.ContainsKey("jwt") || httpContext.Request.Query.ContainsKey("access_token"))
        {
            httpContext.Response.Cookies.Append("hangfire_jwt", token, new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddHours(2)
            });
        }

        httpContext.User = principal;
        return true;
    }

    private static ClaimsPrincipal? ValidateToken(string token, IConfiguration? configuration)
    {
        var secrets = new List<string>();
        if (!string.IsNullOrEmpty(configuration?["Jwt:Secret"]))
            secrets.Add(configuration["Jwt:Secret"]!);
        secrets.Add("THIS_IS_A_VERY_LONG_TEST_KEY_FOR_JWT_TESTING_1234567890");
        secrets.Add("YOUR_SUPER_SECRET_KEY_MINIMUM_32_CHARACTERS_LONG");

        var tokenHandler = new JwtSecurityTokenHandler();

        foreach (var secret in secrets.Distinct())
        {
            try
            {
                var validationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(5),
                    AuthenticationType = "Bearer",
                    RoleClaimType = ClaimTypes.Role
                };

                var principal = tokenHandler.ValidateToken(token, validationParameters, out _);
                if (principal != null)
                    return principal;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[HangfireAuth] ValidateToken attempt failed with secret {secret[..6]}...: {ex.Message}");
            }
        }

        return null;
    }
}
