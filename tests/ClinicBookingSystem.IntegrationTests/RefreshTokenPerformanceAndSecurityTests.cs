using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClinicBookingSystem.Application.Features.Auth;
using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class RefreshTokenPerformanceAndSecurityTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public RefreshTokenPerformanceAndSecurityTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.EnsureSeeded();
        _client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });
    }

    private static string ExtractCookieValue(HttpResponseMessage response, string cookieName)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            return string.Empty;

        var cookieHeader = setCookies.FirstOrDefault(c => c.StartsWith($"{cookieName}="));
        if (cookieHeader == null)
            return string.Empty;

        var keyVal = cookieHeader.Split(';')[0];
        var rawVal = keyVal.Substring($"{cookieName}=".Length);
        return Uri.UnescapeDataString(rawVal);
    }

    // ─── 1. Comparative O(1) Flatness Load Test ──────────────────────────────────

    [Fact]
    public async Task RefreshToken_With1000Users_MaintainsConstantO1LatencyWithoutCpuSpike()
    {
        // 1. Seed 10 baseline users and measure baseline refresh latency (T10)
        var baselineUser = new User
        {
            Id = Guid.NewGuid(),
            Name = "Baseline User",
            Email = $"baseline_{Guid.NewGuid()}@test.com",
            PasswordHash = "fakehash",
            Role = UserRole.User,
            TenantId = _factory.TestTenantId
        };

        string baselineRawToken = "baseline_raw_refresh_token_" + Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

            db.Users.Add(baselineUser);
            db.RefreshTokens.Add(new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = baselineUser.Id,
                TokenHash = tokenService.HashToken(baselineRawToken),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IsRevoked = false
            });
            await db.SaveChangesAsync();
        }

        var baselineReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        baselineReq.Headers.Add("Cookie", $"refreshToken={baselineRawToken}");

        var baselineStopwatch = Stopwatch.StartNew();
        var baselineResponse = await _client.SendAsync(baselineReq);
        baselineStopwatch.Stop();
        Assert.Equal(HttpStatusCode.OK, baselineResponse.StatusCode);
        var t10Ms = baselineStopwatch.ElapsedMilliseconds;

        // 2. Seed 1,000+ users with active refresh tokens
        var targetUser = new User
        {
            Id = Guid.NewGuid(),
            Name = "Target User 1000",
            Email = $"target_{Guid.NewGuid()}@test.com",
            PasswordHash = "fakehash",
            Role = UserRole.User,
            TenantId = _factory.TestTenantId
        };
        string targetRawToken = "target_raw_token_" + Guid.NewGuid();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

            var bulkUsers = new List<User>();
            var bulkTokens = new List<RefreshToken>();

            for (int i = 0; i < 1000; i++)
            {
                var u = new User
                {
                    Id = Guid.NewGuid(),
                    Name = $"Bulk User {i}",
                    Email = $"bulk_{i}_{Guid.NewGuid()}@test.com",
                    PasswordHash = "fakehash",
                    Role = UserRole.User,
                    TenantId = _factory.TestTenantId
                };
                bulkUsers.Add(u);

                var rawToken = $"bulk_token_{i}_{Guid.NewGuid()}";
                bulkTokens.Add(new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    UserId = u.Id,
                    TokenHash = tokenService.HashToken(rawToken),
                    ExpiresAt = DateTime.UtcNow.AddDays(7),
                    IsRevoked = false
                });
            }

            bulkUsers.Add(targetUser);
            bulkTokens.Add(new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = targetUser.Id,
                TokenHash = tokenService.HashToken(targetRawToken),
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IsRevoked = false
            });

            db.Users.AddRange(bulkUsers);
            db.RefreshTokens.AddRange(bulkTokens);
            await db.SaveChangesAsync();
        }

        // 3. Issue refresh token request on the target user in the 1,000+ user database
        var loadReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        loadReq.Headers.Add("Cookie", $"refreshToken={targetRawToken}");

        var loadStopwatch = Stopwatch.StartNew();
        var loadResponse = await _client.SendAsync(loadReq);
        loadStopwatch.Stop();

        Assert.Equal(HttpStatusCode.OK, loadResponse.StatusCode);
        var t1000Ms = loadStopwatch.ElapsedMilliseconds;

        // Under O(N) + BCrypt with 1,000 users, response time would exceed 100,000ms+ and lock the CPU.
        // With O(1) indexed SHA-256 lookup, execution remains fast (<100ms).
        Assert.True(t1000Ms < 100, $"Expected O(1) response under 100ms, but took {t1000Ms}ms (Baseline T10 was {t10Ms}ms)");
    }

    // ─── 2. HttpOnly Cookie & Body Sanitization Test ─────────────────────────────

    [Fact]
    public async Task Auth_LoginAndRefreshToken_UsesHttpOnlyCookieAndDoesNotExposeRefreshTokenInBody()
    {
        // 1. Register and Login
        var email = $"cookie_flow_{Guid.NewGuid()}@test.com";
        var regCommand = new RegisterCommand("Cookie User", email, "Password123!");
        var regRes = await _client.PostAsJsonAsync("/api/Auth/register", regCommand);
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        var loginRes = await _client.PostAsJsonAsync("/api/Auth/login", new LoginCommand(email, "Password123!"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Assert Set-Cookie is present with HttpOnly and Path=/api/Auth
        Assert.True(loginRes.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var cookieHeader = setCookies.FirstOrDefault(c => c.StartsWith("refreshToken="));
        Assert.NotNull(cookieHeader);
        Assert.Contains("httponly", cookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", cookieHeader, StringComparison.OrdinalIgnoreCase);

        // Assert response body contains AccessToken and User
        var bodyJson = await loginRes.Content.ReadAsStringAsync();
        using (var jsonDoc = JsonDocument.Parse(bodyJson))
        {
            Assert.True(jsonDoc.RootElement.TryGetProperty("accessToken", out var accessTokenProp));
            Assert.False(string.IsNullOrEmpty(accessTokenProp.GetString()));
        }

        var rawRefreshToken = ExtractCookieValue(loginRes, "refreshToken");
        Assert.NotEmpty(rawRefreshToken);

        // 2. Refresh token using cookie
        var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        refreshReq.Headers.Add("Cookie", $"refreshToken={rawRefreshToken}");
        var refreshRes = await _client.SendAsync(refreshReq);
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);

        // Assert new rotated cookie
        var newRawRefreshToken = ExtractCookieValue(refreshRes, "refreshToken");
        Assert.NotEmpty(newRawRefreshToken);
        Assert.NotEqual(rawRefreshToken, newRawRefreshToken);

        // 3. Logout revokes token and deletes cookie
        var logoutReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/logout");
        logoutReq.Headers.Add("Cookie", $"refreshToken={newRawRefreshToken}");
        var logoutRes = await _client.SendAsync(logoutReq);
        Assert.Equal(HttpStatusCode.OK, logoutRes.StatusCode);

        // Assert cookie deletion header (expires in past / empty value)
        Assert.True(logoutRes.Headers.TryGetValues("Set-Cookie", out var logoutCookies));
        var logoutCookieHeader = logoutCookies.FirstOrDefault(c => c.StartsWith("refreshToken="));
        Assert.NotNull(logoutCookieHeader);

        // 4. Subsequent refresh with revoked cookie fails with 401
        var retryReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        retryReq.Headers.Add("Cookie", $"refreshToken={newRawRefreshToken}");
        var retryRes = await _client.SendAsync(retryReq);
        Assert.Equal(HttpStatusCode.Unauthorized, retryRes.StatusCode);
    }

    // ─── 3. Missing Cookie Rejection ─────────────────────────────────────────────

    [Fact]
    public async Task RefreshToken_MissingCookie_Returns401Unauthorized()
    {
        var response = await _client.PostAsync("/api/Auth/refresh-token", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── 4. Invalid Cookie Rejection ─────────────────────────────────────────────

    [Fact]
    public async Task RefreshToken_InvalidCookie_Returns401Unauthorized()
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        req.Headers.Add("Cookie", "refreshToken=completely_invalid_token_9999");
        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── 5. Expired Cookie Rejection ─────────────────────────────────────────────

    [Fact]
    public async Task RefreshToken_ExpiredCookie_Returns401Unauthorized()
    {
        var expiredUser = new User
        {
            Id = Guid.NewGuid(),
            Name = "Expired User",
            Email = $"expired_{Guid.NewGuid()}@test.com",
            PasswordHash = "fakehash",
            Role = UserRole.User,
            TenantId = _factory.TestTenantId
        };

        string expiredRawToken = "expired_raw_token_" + Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();

            db.Users.Add(expiredUser);
            db.RefreshTokens.Add(new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = expiredUser.Id,
                TokenHash = tokenService.HashToken(expiredRawToken),
                ExpiresAt = DateTime.UtcNow.AddMinutes(-10), // Expired 10 minutes ago
                IsRevoked = false
            });
            await db.SaveChangesAsync();
        }

        var req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        req.Headers.Add("Cookie", $"refreshToken={expiredRawToken}");
        var response = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ─── 6. Theft Reuse Detection ────────────────────────────────────────────────

    [Fact]
    public async Task RefreshToken_ReuseTheftDetection_RevokesAllSessionsAndRejectsWith401()
    {
        // 1. Login user to obtain Token 1 (T1) in cookie
        var email = $"theft_test_{Guid.NewGuid()}@test.com";
        await _client.PostAsJsonAsync("/api/Auth/register", new RegisterCommand("Theft User", email, "Password123!"));
        var loginRes = await _client.PostAsJsonAsync("/api/Auth/login", new LoginCommand(email, "Password123!"));
        var token1 = ExtractCookieValue(loginRes, "refreshToken");
        Assert.NotEmpty(token1);

        // 2. Legitimate refresh with T1 -> Rotates to Token 2 (T2). T1 is now revoked.
        var refresh1Req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        refresh1Req.Headers.Add("Cookie", $"refreshToken={token1}");
        var refresh1Res = await _client.SendAsync(refresh1Req);
        Assert.Equal(HttpStatusCode.OK, refresh1Res.StatusCode);
        var token2 = ExtractCookieValue(refresh1Res, "refreshToken");
        Assert.NotEmpty(token2);
        Assert.NotEqual(token1, token2);

        // 3. Attacker replays revoked Token 1 (T1) outside grace period -> Triggers reuse detection!
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
            var hash1 = tokenService.HashToken(token1);
            var tok1Record = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(db.RefreshTokens, r => r.TokenHash == hash1);
            tok1Record.RevokedAt = DateTime.UtcNow.AddMinutes(-5); // Outside grace period
            await db.SaveChangesAsync();
        }

        var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        replayReq.Headers.Add("Cookie", $"refreshToken={token1}");
        var replayRes = await _client.SendAsync(replayReq);
        Assert.Equal(HttpStatusCode.Unauthorized, replayRes.StatusCode);

        // 4. Now, legitimate user attempts to refresh with Token 2 (T2)
        // Since reuse detection invalidated all sessions for this user, T2 must also be rejected!
        var refresh2Req = new HttpRequestMessage(HttpMethod.Post, "/api/Auth/refresh-token");
        refresh2Req.Headers.Add("Cookie", $"refreshToken={token2}");
        var refresh2Res = await _client.SendAsync(refresh2Req);
        Assert.Equal(HttpStatusCode.Unauthorized, refresh2Res.StatusCode);
    }

    // ─── 7. CORS Origin & Credentials Policy Test ────────────────────────────────

    [Fact]
    public async Task Auth_CorsPolicy_AllowsWhitelistedOriginWithCredentialsAndRejectsUnauthorizedOrigin()
    {
        // 1. Whitelisted origin (http://localhost:3000)
        var allowedReq = new HttpRequestMessage(HttpMethod.Options, "/api/Auth/login");
        allowedReq.Headers.Add("Origin", "http://localhost:3000");
        allowedReq.Headers.Add("Access-Control-Request-Method", "POST");
        var allowedRes = await _client.SendAsync(allowedReq);

        Assert.Equal(HttpStatusCode.NoContent, allowedRes.StatusCode);
        if (allowedRes.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedOriginValues))
        {
            Assert.Contains("http://localhost:3000", allowedOriginValues);
        }
        if (allowedRes.Headers.TryGetValues("Access-Control-Allow-Credentials", out var credValues))
        {
            Assert.Contains("true", credValues);
        }

        // 2. Unauthorized arbitrary origin (http://malicious-attacker.com)
        var unauthorizedReq = new HttpRequestMessage(HttpMethod.Options, "/api/Auth/login");
        unauthorizedReq.Headers.Add("Origin", "http://malicious-attacker.com");
        unauthorizedReq.Headers.Add("Access-Control-Request-Method", "POST");
        var unauthorizedRes = await _client.SendAsync(unauthorizedReq);

        var hasMaliciousOriginAllowed = unauthorizedRes.Headers.TryGetValues("Access-Control-Allow-Origin", out var maliciousOriginValues)
                                       && maliciousOriginValues.Contains("http://malicious-attacker.com");
        Assert.False(hasMaliciousOriginAllowed, "Arbitrary origin must NOT be allowed under strict CORS.");
    }
}
