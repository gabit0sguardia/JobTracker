using JobTracker.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace JobTracker.Api.Services;

/// <summary>Health check verifying the database accepts a simple query.</summary>
public class DbContextHealthCheck(JobTrackerDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Database.CanConnectAsync(cancellationToken);
            return HealthCheckResult.Healthy("Base de datos accesible.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Base de datos inaccesible.", ex);
        }
    }
}
