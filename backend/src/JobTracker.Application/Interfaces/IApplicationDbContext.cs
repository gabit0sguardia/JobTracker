using JobTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using AppEntity = JobTracker.Domain.Entities.Application;

namespace JobTracker.Application.Interfaces;

/// <summary>
/// EF Core contract consumed by the Application layer. Implemented by
/// Infrastructure's JobTrackerDbContext. InMemory provider is used only for tests.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<JobOffer> JobOffers { get; }
    DbSet<Technology> Technologies { get; }
    DbSet<JobOfferTechnology> JobOfferTechnologies { get; }
    DbSet<AppEntity> Applications { get; }
    DbSet<ApplicationHistory> ApplicationHistories { get; }
    DbSet<ApplicationNote> ApplicationNotes { get; }
    DbSet<AiAgent> AiAgents { get; }
    DbSet<ApiKey> ApiKeys { get; }
    DbSet<SearchExecution> SearchExecutions { get; }
    DbSet<JobOfferSource> JobOfferSources { get; }
    DbSet<Tag> Tags { get; }
    DbSet<JobOfferTag> JobOfferTags { get; }
    DbSet<Reminder> Reminders { get; }
    DbSet<ImportHistory> ImportHistories { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<IdempotencyRecord> IdempotencyRecords { get; }
    DbSet<UserPreference> UserPreferences { get; }

    /// <summary>Acceso al ChangeTracker (aislamiento de entidades fallidas en la ingesta por lotes).</summary>
    Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
