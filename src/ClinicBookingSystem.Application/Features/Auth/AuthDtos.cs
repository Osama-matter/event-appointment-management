using MediatR;

namespace ClinicBookingSystem.Application.Features.Auth;

// ── DTOs ──────────────────────────────────────────────
public record AuthResponseDto(string AccessToken, DateTime ExpiresAt, UserDto User, string? RefreshToken = null);

public record RefreshTokenRequest(string? RefreshToken = null);

public record AuthTokenDto(string AccessToken, string RefreshToken, DateTime ExpiresAt, UserDto User);

public record UserDto(Guid Id, string Name, string Email, string Role, DateTime CreatedAt, Guid? TenantId = null);

// ── Commands ──────────────────────────────────────────
public record RegisterCommand(string Name, string Email, string Password, Guid? TenantId = null) : IRequest<UserDto>;

public record CreateAdminCommand(string Name, string Email, string Password) : IRequest<UserDto>;

public record LoginCommand(string Email, string Password) : IRequest<AuthTokenDto>;

public record RefreshTokenCommand(string RefreshToken) : IRequest<AuthTokenDto>;

public record LogoutCommand(string? RefreshToken) : IRequest<bool>;

public record GetPatientsQuery() : IRequest<IEnumerable<UserDto>>;
