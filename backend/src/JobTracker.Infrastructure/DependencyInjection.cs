using JobTracker.Application.Common;
using JobTracker.Application.Interfaces;
using JobTracker.Infrastructure.Persistence;
using JobTracker.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore.InMemory;
using JobTracker.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace JobTracker.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var provider = config.GetValue("Database:Provider", "SqlServer");

        if (provider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
        {
            // Only for local smoke tests / CI without SQL Server. NOT for production.
            services.AddDbContext<JobTrackerDbContext>(options =>
                options.UseInMemoryDatabase(config.GetValue("Database:Name", "JobTracker_Test")));
        }
        else
        {
            var connectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection no está configurada.");
            services.AddDbContext<JobTrackerDbContext>(options =>
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
                    sql.CommandTimeout(30);
                }));
        }

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<JobTrackerDbContext>());

        // Identity
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 10;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<JobTrackerDbContext>()
            .AddSignInManager();

        services.AddSingleton<IPasswordHasher<object>, PasswordHasher<object>>();
        services.AddScoped<IApiKeyService, ApiKeyService>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<Application.Interfaces.IIdentityService, IdentityService>();

        return services;
    }
}
