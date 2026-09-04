using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using MediatR;
using BC = BCrypt.Net.BCrypt;

namespace ClinicBookingSystem.Application.Features.Auth;

public class RegisterCommandHandler : IRequestHandler<RegisterCommand, UserDto>
{
    private readonly IUnitOfWork _uow;

    public RegisterCommandHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<UserDto> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        // 1. Check for duplicate email
        var users = await _uow.Users.GetAllAsync(
            u => u.Email == request.Email.ToLowerInvariant(),
            cancellationToken);
        if (users.Any())
            throw new DomainException("A user with this email already exists.");

        // 2. Create patient user — always Patient role, never auto Admin
        var user = new User
        {
            Name = request.Name,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = BC.HashPassword(request.Password, workFactor: 12),
            Role = UserRole.User,  // Always patient
            TenantId = request.TenantId  // optional, set if clinic is passed
        };

        await _uow.Users.AddAsync(user, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return new UserDto(user.Id, user.Name, user.Email, ((int)user.Role).ToString(), user.CreatedAt, user.TenantId);
    }
}

public class CreateAdminCommandHandler : IRequestHandler<CreateAdminCommand, UserDto>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    public CreateAdminCommandHandler(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    public async Task<UserDto> Handle(CreateAdminCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.Role != "Admin")
            throw new UnauthorizedActionException("Only administrators can create other administrator accounts.");

        var currentUserId = _currentUser.UserId ?? throw new UnauthorizedActionException("User not found.");
        var currentUser = await _uow.Users.GetByIdAsync(currentUserId, cancellationToken)
            ?? throw new UnauthorizedActionException("User account not found.");

        var users = await _uow.Users.GetAllAsync(
            u => u.Email == request.Email.ToLowerInvariant(),
            cancellationToken);
        if (users.Any())
            throw new DomainException("A user with this email already exists.");

        var user = new User
        {
            Name = request.Name,
            Email = request.Email.ToLowerInvariant(),
            PasswordHash = BC.HashPassword(request.Password, workFactor: 12),
            Role = UserRole.Admin,
            TenantId = currentUser.TenantId
        };

        await _uow.Users.AddAsync(user, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return new UserDto(user.Id, user.Name, user.Email, ((int)user.Role).ToString(), user.CreatedAt, user.TenantId);
    }
}

public class LoginCommandHandler : IRequestHandler<LoginCommand, AuthTokenDto>
{
    private readonly IUnitOfWork _uow;
    private readonly ITokenService _tokenService;

    public LoginCommandHandler(IUnitOfWork uow, ITokenService tokenService)
    {
        _uow = uow;
        _tokenService = tokenService;
    }

    public async Task<AuthTokenDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var users = await _uow.Users.GetAllAsync(
            u => u.Email == request.Email.ToLowerInvariant(),
            cancellationToken);
        var user = users.FirstOrDefault()
            ?? throw new UnauthorizedException("Invalid email or password.");

        if (!BC.Verify(request.Password, user.PasswordHash))
            throw new UnauthorizedException("Invalid email or password.");

        var accessToken = _tokenService.GenerateAccessToken(user.Id, user.Email, user.Role, user.TenantId ?? Guid.Empty);
        var refreshToken = _tokenService.GenerateRefreshToken();
        var tokenHash = _tokenService.HashToken(refreshToken);

        var refreshTokenEntity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            IsRevoked = false
        };

        await _uow.RefreshTokens.AddAsync(refreshTokenEntity, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        var userDto = new UserDto(user.Id, user.Name, user.Email, ((int)user.Role).ToString(), user.CreatedAt, user.TenantId);
        return new AuthTokenDto(accessToken, refreshToken, DateTime.UtcNow.AddMinutes(15), userDto);
    }
}

public class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, AuthTokenDto>
{
    private readonly IUnitOfWork _uow;
    private readonly ITokenService _tokenService;

    public RefreshTokenCommandHandler(IUnitOfWork uow, ITokenService tokenService)
    {
        _uow = uow;
        _tokenService = tokenService;
    }

    public async Task<AuthTokenDto> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new UnauthorizedException("Invalid refresh token.");

        var tokenHash = _tokenService.HashToken(request.RefreshToken);

        var tokens = await _uow.RefreshTokens.GetAllAsync(
            r => r.TokenHash == tokenHash,
            cancellationToken,
            r => r.User);

        var tokenRecord = tokens.FirstOrDefault()
            ?? throw new UnauthorizedException("Invalid refresh token.");

        // Theft / Reuse Detection: Replaying a revoked token invalidates all sessions for this user
        if (tokenRecord.IsRevoked)
        {
            // Grace period: allow concurrent/duplicate requests (e.g. React StrictMode / multi-tab refresh) within 30s
            var isWithinGracePeriod = tokenRecord.RevokedAt.HasValue &&
                tokenRecord.RevokedAt.Value > DateTime.UtcNow.AddSeconds(-30) &&
                !string.IsNullOrEmpty(tokenRecord.ReplacedByTokenHash);

            if (isWithinGracePeriod)
            {
                var userRecord = tokenRecord.User 
                    ?? await _uow.Users.GetByIdAsync(tokenRecord.UserId, cancellationToken);

                if (userRecord != null)
                {
                    var graceAccessToken = _tokenService.GenerateAccessToken(userRecord.Id, userRecord.Email, userRecord.Role, userRecord.TenantId ?? Guid.Empty);
                    var graceUserDto = new UserDto(userRecord.Id, userRecord.Name, userRecord.Email, ((int)userRecord.Role).ToString(), userRecord.CreatedAt, userRecord.TenantId);
                    return new AuthTokenDto(graceAccessToken, request.RefreshToken, DateTime.UtcNow.AddMinutes(15), graceUserDto);
                }
            }

            var activeTokens = await _uow.RefreshTokens.GetAllAsync(
                r => r.UserId == tokenRecord.UserId && !r.IsRevoked,
                cancellationToken);

            foreach (var active in activeTokens)
            {
                active.IsRevoked = true;
                active.RevokedAt = DateTime.UtcNow;
                await _uow.RefreshTokens.UpdateAsync(active, cancellationToken);
            }
            await _uow.SaveChangesAsync(cancellationToken);

            throw new UnauthorizedException("Refresh token reuse detected. All sessions terminated.");
        }

        if (tokenRecord.ExpiresAt < DateTime.UtcNow)
        {
            tokenRecord.IsRevoked = true;
            tokenRecord.RevokedAt = DateTime.UtcNow;
            await _uow.RefreshTokens.UpdateAsync(tokenRecord, cancellationToken);
            await _uow.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedException("Refresh token expired.");
        }

        var user = tokenRecord.User 
            ?? await _uow.Users.GetByIdAsync(tokenRecord.UserId, cancellationToken)
            ?? throw new UnauthorizedException("User account not found.");

        // Rotate token
        tokenRecord.IsRevoked = true;
        tokenRecord.RevokedAt = DateTime.UtcNow;

        var newAccessToken = _tokenService.GenerateAccessToken(user.Id, user.Email, user.Role, user.TenantId ?? Guid.Empty);
        var newRefreshToken = _tokenService.GenerateRefreshToken();
        var newTokenHash = _tokenService.HashToken(newRefreshToken);

        tokenRecord.ReplacedByTokenHash = newTokenHash;
        await _uow.RefreshTokens.UpdateAsync(tokenRecord, cancellationToken);

        var newTokenRecord = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = newTokenHash,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            IsRevoked = false
        };
        await _uow.RefreshTokens.AddAsync(newTokenRecord, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        var userDto = new UserDto(user.Id, user.Name, user.Email, ((int)user.Role).ToString(), user.CreatedAt, user.TenantId);
        return new AuthTokenDto(newAccessToken, newRefreshToken, DateTime.UtcNow.AddMinutes(15), userDto);
    }
}

public class LogoutCommandHandler : IRequestHandler<LogoutCommand, bool>
{
    private readonly IUnitOfWork _uow;
    private readonly ITokenService _tokenService;

    public LogoutCommandHandler(IUnitOfWork uow, ITokenService tokenService)
    {
        _uow = uow;
        _tokenService = tokenService;
    }

    public async Task<bool> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return true;

        try
        {
            var tokenHash = _tokenService.HashToken(request.RefreshToken);
            var tokens = await _uow.RefreshTokens.GetAllAsync(
                r => r.TokenHash == tokenHash,
                cancellationToken);

            var tokenRecord = tokens.FirstOrDefault();
            if (tokenRecord != null && !tokenRecord.IsRevoked)
            {
                tokenRecord.IsRevoked = true;
                tokenRecord.RevokedAt = DateTime.UtcNow;
                await _uow.RefreshTokens.UpdateAsync(tokenRecord, cancellationToken);
                await _uow.SaveChangesAsync(cancellationToken);
            }
        }
        catch
        {
            // Idempotent: safe failover
        }

        return true;
    }
}

public class GetPatientsQueryHandler : IRequestHandler<GetPatientsQuery, IEnumerable<UserDto>>
{
    private readonly IUnitOfWork _uow;

    public GetPatientsQueryHandler(IUnitOfWork uow) => _uow = uow;

    public async Task<IEnumerable<UserDto>> Handle(GetPatientsQuery request, CancellationToken cancellationToken)
    {
        var patients = await _uow.Users.GetAllAsync(
            u => u.Role == UserRole.User,
            cancellationToken);

        return patients.Select(u => new UserDto(
            u.Id,
            u.Name,
            u.Email,
            ((int)u.Role).ToString(),
            u.CreatedAt,
            u.TenantId));
    }
}
