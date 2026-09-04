using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using MediatR;

namespace ClinicBookingSystem.Application.Features.Tenants;

public record CreateTenantCommand(
    string Name,
    string? Subdomain,
    string? LogoUrl,
    string? ClinicImageUrl,
    string? Address,
    string? PhoneNumber
) : IRequest<TenantDto>;

public class CreateTenantCommandHandler : IRequestHandler<CreateTenantCommand, TenantDto>
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;

    public CreateTenantCommandHandler(IUnitOfWork uow, ICurrentUserService currentUser)
    {
        _uow = uow;
        _currentUser = currentUser;
    }

    public async Task<TenantDto> Handle(CreateTenantCommand request, CancellationToken cancellationToken)
    {
        if (_currentUser.Role != "SuperAdmin")
            throw new UnauthorizedActionException("Only SuperAdmin can create a tenant.");
        var tenant = new Tenant
        {
            Name = request.Name,
            Subdomain = request.Subdomain,
            LogoUrl = request.LogoUrl,
            ClinicImageUrl = request.ClinicImageUrl,
            Address = request.Address,
            PhoneNumber = request.PhoneNumber,
            IsActive = true,
            SubscriptionExpiry = DateTime.UtcNow.AddYears(1) // Default 1 year subscription
        };

        await _uow.Tenants.AddAsync(tenant, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        return new TenantDto(tenant.Id, tenant.Name, tenant.Subdomain, tenant.LogoUrl, tenant.ClinicImageUrl, tenant.Address, tenant.PhoneNumber);
    }
}
