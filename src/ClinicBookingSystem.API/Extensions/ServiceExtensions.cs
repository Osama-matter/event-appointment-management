using ClinicBookingSystem.Application.Interfaces;
using ClinicBookingSystem.Domain.Interfaces;
using ClinicBookingSystem.Infrastructure.Identity;
using ClinicBookingSystem.Infrastructure.Persistence;
using ClinicBookingSystem.Infrastructure.Persistence.Repositories;
using ClinicBookingSystem.Infrastructure.Services;
using ClinicBookingSystem.Infrastructure.Settings;
using FluentValidation;
using Hangfire;
using Hangfire.MemoryStorage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;

namespace ClinicBookingSystem.API.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(
            typeof(ClinicBookingSystem.Application.Features.Auth.RegisterCommand).Assembly));
        services.AddValidatorsFromAssembly(
            typeof(ClinicBookingSystem.Application.Features.Auth.RegisterCommandValidator).Assembly);
        return services;
    }

    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<ApplicationDbContext>(opt =>
            opt.UseSqlServer(config.GetConnectionString("DefaultConnection"),
                sqlOpt => sqlOpt.EnableRetryOnFailure()));
        services.Configure<EmailSettings>(config.GetSection("EmailSettings"));


        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ITenantProvider, TenantProvider>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddScoped<IBackgroundEmailService, ClinicBookingSystem.Infrastructure.Services.Background.BackgroundEmailService>();
        services.AddScoped<IReportExportService, ReportExportService>();
        services.AddScoped<IFileService, FileService>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        services.AddHangfire(cfg =>
        {
            cfg.SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
               .UseSimpleAssemblyNameTypeSerializer()
               .UseRecommendedSerializerSettings();

            var connStr = config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connStr) || connStr.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
            {
                cfg.UseMemoryStorage();
            }
            else
            {
                cfg.UseSqlServerStorage(connStr, new Hangfire.SqlServer.SqlServerStorageOptions
                {
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                    QueuePollInterval = TimeSpan.Zero,
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true,
                    PrepareSchemaIfNecessary = true
                });
            }
        });
        services.AddHangfireServer();

        return services;
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration config)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IConfiguration>((opt, configuration) =>
            {
                var jwtSecret = configuration["Jwt:Secret"];
                if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
                {
                    jwtSecret = "YOUR_SUPER_SECRET_KEY_MINIMUM_32_CHARACTERS_LONG";
                }

                opt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"] ?? "EventManagement.API",
                    ValidAudience = configuration["Jwt:Audience"] ?? "EventManagement.Client",
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                    RoleClaimType = ClaimTypes.Role, // Use standard Microsoft Role claim
                    NameClaimType = ClaimTypes.NameIdentifier
                };
            });

        services.AddAuthorization(opt =>
        {
            opt.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin", "SuperAdmin", "2", "6"));
            opt.AddPolicy("UserOrAdmin", policy => policy.RequireRole("User", "Admin", "SuperAdmin", "1", "2", "6", "0"));
            opt.AddPolicy("DoctorOnly", policy => policy.RequireRole("Doctor", "Admin", "SuperAdmin", "4", "2", "6"));
            opt.AddPolicy("DoctorOrAdmin", policy => policy.RequireRole("Doctor", "Admin", "SuperAdmin", "4", "2", "6"));
            opt.AddPolicy("MedicalStaff", policy => policy.RequireRole("Doctor", "Receptionist", "Admin", "SuperAdmin", "4", "3", "2", "6"));
            opt.AddPolicy("StaffOnly", policy => policy.RequireRole("Admin", "Receptionist", "Doctor", "SuperAdmin", "2", "3", "4", "6"));
        });

        return services;
    }

    public static IServiceCollection AddRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy("PublicBookingPolicy", context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromHours(1),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = 0
                    }));
        });

        return services;
    }

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Clinic Booking System API",
                Version = "v1",
                Description = "REST API for managing clinic appointments, doctors, schedules, and notifications."
            });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "Bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Enter your JWT token."
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
                    Array.Empty<string>()
                }
            });
            var xmlFile = $"{System.Reflection.Assembly.GetExecutingAssembly().GetName().Name}.xml";
            var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);
        });

        return services;
    }
}
