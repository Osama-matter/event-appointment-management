using ClinicBookingSystem.Application.Features.Tenants;
using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Exceptions;
using ClinicBookingSystem.Domain.Interfaces;
using Moq;
using Xunit;

namespace ClinicBookingSystem.IntegrationTests;

public class TenantHandlerAuthorizationTests
{
    private readonly Mock<IUnitOfWork> _uowMock;
    private readonly Mock<ICurrentUserService> _currentUserMock;

    public TenantHandlerAuthorizationTests()
    {
        _uowMock = new Mock<IUnitOfWork>();
        _currentUserMock = new Mock<ICurrentUserService>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Admin")]
    [InlineData("Doctor")]
    [InlineData("Receptionist")]
    [InlineData("User")]
    public async Task CreateTenantCommandHandler_NonSuperAdmin_ThrowsUnauthorizedActionException(string? role)
    {
        _currentUserMock.Setup(c => c.Role).Returns(role);
        var handler = new CreateTenantCommandHandler(_uowMock.Object, _currentUserMock.Object);
        var command = new CreateTenantCommand("Clinic", null, null, null, null, null);

        await Assert.ThrowsAsync<UnauthorizedActionException>(() => handler.Handle(command, CancellationToken.None));
    }

    [Fact]
    public async Task CreateTenantCommandHandler_SuperAdmin_Succeeds()
    {
        _currentUserMock.Setup(c => c.Role).Returns("SuperAdmin");
        _uowMock.Setup(u => u.Tenants.AddAsync(It.IsAny<Tenant>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var handler = new CreateTenantCommandHandler(_uowMock.Object, _currentUserMock.Object);
        var command = new CreateTenantCommand("Valid Clinic", "valid", null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("Valid Clinic", result.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Doctor")]
    [InlineData("Admin")]
    public async Task UpdateTenantCommandHandler_NonSuperAdmin_ThrowsUnauthorizedActionException(string? role)
    {
        _currentUserMock.Setup(c => c.Role).Returns(role);
        var handler = new UpdateTenantCommandHandler(_uowMock.Object, _currentUserMock.Object);
        var command = new UpdateTenantCommand(Guid.NewGuid(), "Name", null, null, null, null, null, true);

        await Assert.ThrowsAsync<UnauthorizedActionException>(() => handler.Handle(command, CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Doctor")]
    [InlineData("Admin")]
    public async Task DeleteTenantCommandHandler_NonSuperAdmin_ThrowsUnauthorizedActionException(string? role)
    {
        _currentUserMock.Setup(c => c.Role).Returns(role);
        var handler = new DeleteTenantCommandHandler(_uowMock.Object, _currentUserMock.Object);
        var command = new DeleteTenantCommand(Guid.NewGuid());

        await Assert.ThrowsAsync<UnauthorizedActionException>(() => handler.Handle(command, CancellationToken.None));
    }
}
