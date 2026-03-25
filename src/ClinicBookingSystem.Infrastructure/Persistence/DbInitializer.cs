using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Entities;
using ClinicBookingSystem.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using BC = BCrypt.Net.BCrypt;

namespace ClinicBookingSystem.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task SeedAsync(ApplicationDbContext context)
    {
        // Seed Tenant
        var defaultTenant = await context.Tenants.FirstOrDefaultAsync(t => t.Name == "Default Clinic");
        if (defaultTenant == null)
        {
            defaultTenant = new Tenant
            {
                Name = "Default Clinic",
                IsActive = true,
                SubscriptionExpiry = DateTime.UtcNow.AddYears(1)
            };
            await context.Tenants.AddAsync(defaultTenant);
            await context.SaveChangesAsync();
        }

        if (!await context.Users.AnyAsync(u => u.Email == "admin@clinic.com"))
        {
            var admin = new User
            {
                Name = "System Admin",
                Email = "admin@clinic.com",
                PasswordHash = BC.HashPassword("Admin123!"),
                Role = UserRole.Admin,
                PhoneNumber = "1234567890",
                TenantId = defaultTenant.Id
            };
            await context.Users.AddAsync(admin);
        }

        if (!await context.Users.AnyAsync(u => u.Email == "staff@clinic.com"))
        {
            var receptionist = new User
            {
                Name = "Main Receptionist",
                Email = "staff@clinic.com",
                PasswordHash = BC.HashPassword("Staff123!"),
                Role = UserRole.Receptionist,
                TenantId = defaultTenant.Id
            };
            await context.Users.AddAsync(receptionist);
        }

        await context.SaveChangesAsync();
    }
}
