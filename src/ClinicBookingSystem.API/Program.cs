using ClinicBookingSystem.API.Extensions;
using ClinicBookingSystem.API.Middleware;
using ClinicBookingSystem.Infrastructure.Persistence;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ── Serilog ──────────────────────────────────────────
builder.Host.UseSerilog((ctx, lc) => lc
    .ReadFrom.Configuration(ctx.Configuration)
    .WriteTo.Console()
    .WriteTo.File("logs/eams-.txt", rollingInterval: RollingInterval.Day));

// ── Services ─────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);
builder.Services.AddJwtAuthentication(builder.Configuration);
builder.Services.AddSwaggerWithJwt();
builder.Services.AddRateLimiting();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:3000", "http://localhost:3001", "http://localhost:5173", "https://localhost:3000", "https://localhost:3001", "https://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.SetIsOriginAllowed(origin =>
              {
                  if (string.IsNullOrWhiteSpace(origin))
                      return false;

                  if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
                  {
                      if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                          uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase))
                      {
                          return true;
                      }
                  }

                  return allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase);
              })
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var app = builder.Build();
var runStartupTasks = builder.Configuration.GetValue<bool>("RunStartupTasks");

// ── CLI Deploy-Time Migration Handler ─────────────────
var isMigrateCommand = args.Contains("--migrate") || args.Contains("--apply-migrations");
if (isMigrateCommand)
{
    Console.WriteLine("Executing deploy-time database migration step...");
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();

        Console.WriteLine("Applying EF Core migrations...");
        await db.Database.MigrateAsync();

        var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrEmpty(connStr) && !connStr.Contains("InMemory", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("Ensuring Hangfire schema is installed...");
            using var sqlConn = new Microsoft.Data.SqlClient.SqlConnection(connStr);
            Hangfire.SqlServer.SqlServerObjectsInstaller.Install(sqlConn);
        }

        Console.WriteLine("Seeding database...");
        await ClinicBookingSystem.Infrastructure.Persistence.DbInitializer.SeedAsync(db);
    }
    Console.WriteLine("Migration step completed successfully.");
    return;
}

// ── Middleware ────────────────────────────────────────
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Clinic Booking System API v1"));
}

app.UseHttpsRedirection();
app.UseCors();

// ── Hangfire Browser Token Extractor ──────────────────
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/hangfire"))
    {
        if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
        {
            var queryToken = context.Request.Query["jwt"].FirstOrDefault()
                             ?? context.Request.Query["access_token"].FirstOrDefault();
            
            var cookieToken = context.Request.Cookies["hangfire_jwt"];
            var token = queryToken ?? cookieToken;

            if (!string.IsNullOrEmpty(token))
            {
                context.Request.Headers.Authorization = $"Bearer {token}";

                if (!string.IsNullOrEmpty(queryToken))
                {
                    context.Response.Cookies.Append("hangfire_jwt", queryToken, new CookieOptions
                    {
                        HttpOnly = true,
                        Secure = context.Request.IsHttps,
                        SameSite = SameSiteMode.Lax,
                        Expires = DateTimeOffset.UtcNow.AddHours(2)
                    });
                }
            }
        }
    }
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.Append("Access-Control-Allow-Origin", "*");
        ctx.Context.Response.Headers.Append("Access-Control-Allow-Headers", "Origin, X-Requested-With, Content-Type, Accept");
    }
});
app.MapControllers();

// ── Hangfire Dashboard (Restricted to SuperAdmin) ──────
app.UseHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = new[] { new HangfireAuthorizationFilter(builder.Configuration) }
});

// ── Recurring Background Jobs Registration ────────────
try
{
    using var scope = app.Services.CreateScope();
    var recurringJobManager = scope.ServiceProvider.GetService<IRecurringJobManager>();
    if (recurringJobManager != null)
    {
        recurringJobManager.AddOrUpdate<ClinicBookingSystem.Infrastructure.Services.Background.ReminderJob>(
            "send-reminders",
            job => job.SendRemindersAsync(),
            "*/15 * * * *"); // Every 15 minutes

        recurringJobManager.AddOrUpdate<ClinicBookingSystem.Infrastructure.Services.Background.FeedbackJob>(
            "send-feedback-requests",
            job => job.SendFeedbackRequestsAsync(),
            "0 * * * *"); // Every hour

        recurringJobManager.AddOrUpdate<ClinicBookingSystem.Infrastructure.Services.Background.AppointmentCleanupJob>(
            "cleanup-expired-appointments",
            job => job.CleanupExpiredAppointmentsAsync(),
            "0 * * * *"); // Every hour
    }
}
catch (Exception ex)
{
    Console.WriteLine($"[Hangfire] Note: Recurring jobs could not be registered on boot: {ex.Message}");
}

// ── Optional Legacy Startup Tasks Flag ────────────────
if (runStartupTasks)
{
    try
    {
        Console.WriteLine("Starting startup tasks (RunStartupTasks=true)...");
        using var scope = app.Services.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<ApplicationDbContext>();
        
        await db.Database.MigrateAsync();
        await ClinicBookingSystem.Infrastructure.Persistence.DbInitializer.SeedAsync(db);
        Console.WriteLine("Startup tasks completed successfully.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error during startup tasks: {ex.Message}");
    }
}

app.Run();

public partial class Program { }
