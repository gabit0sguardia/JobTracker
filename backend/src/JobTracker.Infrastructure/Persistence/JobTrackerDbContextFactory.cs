using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JobTracker.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for `dotnet ef` (migrations / SQL scripts).
/// Uses a placeholder connection string: real credentials are only set via the
/// hosting environment (ConnectionStrings__DefaultConnection).
/// </summary>
public class JobTrackerDbContextFactory : IDesignTimeDbContextFactory<JobTrackerDbContext>
{
    public JobTrackerDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<JobTrackerDbContext>()
            .UseSqlServer("Server=DESIGN_TIME;Database=JobTracker;User Id=placeholder;Password=placeholder;TrustServerCertificate=true")
            .Options;
        return new JobTrackerDbContext(options);
    }
}
