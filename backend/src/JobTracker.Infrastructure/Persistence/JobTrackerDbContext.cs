using JobTracker.Application.Common;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using JobTracker.Domain.Enums;
using AppEntity = JobTracker.Domain.Entities.Application;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace JobTracker.Infrastructure.Persistence;

public class JobTrackerDbContext(DbContextOptions<JobTrackerDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IApplicationDbContext
{
    public DbSet<JobOffer> JobOffers => Set<JobOffer>();
    public DbSet<Technology> Technologies => Set<Technology>();
    public DbSet<JobOfferTechnology> JobOfferTechnologies => Set<JobOfferTechnology>();
    public DbSet<AppEntity> Applications => Set<AppEntity>();
    public DbSet<ApplicationHistory> ApplicationHistories => Set<ApplicationHistory>();
    public DbSet<ApplicationNote> ApplicationNotes => Set<ApplicationNote>();
    public DbSet<AiAgent> AiAgents => Set<AiAgent>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<SearchExecution> SearchExecutions => Set<SearchExecution>();
    public DbSet<JobOfferSource> JobOfferSources => Set<JobOfferSource>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<JobOfferTag> JobOfferTags => Set<JobOfferTag>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<ImportHistory> ImportHistories => Set<ImportHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var isSqlServer = Database.ProviderName?.EndsWith("SqlServer", StringComparison.OrdinalIgnoreCase) == true;
        var dateTimeOffsetUtc = new ValueConverter<DateTime, DateTime>(d => d, d => DateTime.SpecifyKind(d, DateTimeKind.Utc));
        var nullableDateTimeOffsetUtc = new ValueConverter<DateTime?, DateTime?>(d => d, d => d.HasValue ? DateTime.SpecifyKind(d.Value, DateTimeKind.Utc) : d);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (isSqlServer)
                {
                    if (property.ClrType == typeof(DateTime) && !property.IsShadowProperty())
                        property.SetValueConverter(dateTimeOffsetUtc);
                    if (property.ClrType == typeof(DateTime?) && !property.IsShadowProperty())
                        property.SetValueConverter(nullableDateTimeOffsetUtc);
                }

                // rowversion (concurrency token) only on SQL Server; InMemory keeps a plain byte[] column.
                if (isSqlServer && property.ClrType == typeof(byte[]) &&
                    (property.Name == "RowVersion" || property.Name == "Timestamp"))
                {
                    property.IsConcurrencyToken = true;
                    property.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate;
                }

                // Limit max lengths on string properties unless already configured.
                if (property.ClrType == typeof(string) && property.GetMaxLength() is null && !property.IsKey() &&
                    property.Name != "ConcurrencyStamp" && property.Name != "NormalizedUserName" &&
                    property.Name != "NormalizedEmail" && property.Name != "PasswordHash" &&
                    property.Name != "SecurityStamp" && property.Name != "PreferencesJson" &&
                    property.Name != "Permissions" && property.Name != "KeyHash")
                {
                    property.SetMaxLength(2000);
                }
            }
        }

        // ---------- Identity ----------
        modelBuilder.Entity<ApplicationUser>(b =>
        {
            b.ToTable("Users");
            b.Property(u => u.FirstName).HasMaxLength(100);
            b.Property(u => u.LastName).HasMaxLength(100);
            b.Property(u => u.TimeZone).HasMaxLength(100);
        });
        modelBuilder.Entity<IdentityRole<Guid>>(b => b.ToTable("Roles"));
        modelBuilder.Entity<IdentityUserRole<Guid>>(b => b.ToTable("UserRoles"));
        modelBuilder.Entity<IdentityUserClaim<Guid>>(b => b.ToTable("UserClaims"));
        modelBuilder.Entity<IdentityUserLogin<Guid>>(b => b.ToTable("UserLogins"));
        modelBuilder.Entity<IdentityUserToken<Guid>>(b => b.ToTable("UserTokens"));
        modelBuilder.Entity<IdentityRoleClaim<Guid>>(b => b.ToTable("RoleClaims"));

        // ---------- JobOffer ----------
        modelBuilder.Entity<JobOffer>(b =>
        {
            b.ToTable("JobOffers");
            b.Property(j => j.Title).HasMaxLength(300).IsRequired();
            b.Property(j => j.NormalizedTitle).HasMaxLength(300).IsRequired();
            b.Property(j => j.Company).HasMaxLength(200).IsRequired();
            b.Property(j => j.NormalizedCompany).HasMaxLength(200).IsRequired();
            b.Property(j => j.Description).HasMaxLength(20000);
            b.Property(j => j.Requirements).HasMaxLength(20000);
            b.Property(j => j.Responsibilities).HasMaxLength(20000);
            b.Property(j => j.Benefits).HasMaxLength(20000);
            b.Property(j => j.Country).HasMaxLength(100);
            b.Property(j => j.Location).HasMaxLength(200);
            b.Property(j => j.SalaryCurrency).HasMaxLength(10);
            b.Property(j => j.SalaryPeriod).HasMaxLength(20);
            b.Property(j => j.OriginalUrl).HasMaxLength(2000).IsRequired();
            b.Property(j => j.NormalizedUrl).HasMaxLength(2000).IsRequired();
            b.Property(j => j.ApplicationUrl).HasMaxLength(2000);
            b.Property(j => j.Portal).HasMaxLength(100).IsRequired();
            b.Property(j => j.RecruiterName).HasMaxLength(200);
            b.Property(j => j.RecruiterContact).HasMaxLength(200);
            b.Property(j => j.CompatibilityExplanation).HasMaxLength(4000);
            b.Property(j => j.SalaryMinimum).HasColumnType("decimal(14,2)");
            b.Property(j => j.SalaryMaximum).HasColumnType("decimal(14,2)");
            b.Property(j => j.CompatibilityScore).HasColumnType("decimal(5,2)");
            b.Property(j => j.ExternalId).HasMaxLength(200);
            b.HasIndex(j => new { j.UserId, j.NormalizedUrl });
            b.HasIndex(j => new { j.UserId, j.ExternalId, j.Portal });
            b.HasIndex(j => new { j.UserId, j.NormalizedTitle, j.NormalizedCompany });
            b.HasIndex(j => new { j.UserId, j.FirstDiscoveredAt });
            b.HasIndex(j => new { j.UserId, j.IsArchived, j.LastDiscoveredAt });
            b.HasIndex(j => new { j.UserId, j.VerificationStatus });
            b.HasQueryFilter(j => j.IsActive);
        });

        modelBuilder.Entity<Technology>(b =>
        {
            b.ToTable("Technologies");
            b.Property(t => t.Name).HasMaxLength(100).IsRequired();
            b.Property(t => t.NormalizedName).HasMaxLength(100).IsRequired();
            b.Property(t => t.Category).HasMaxLength(100);
            b.HasIndex(t => t.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<JobOfferTechnology>(b =>
        {
            b.ToTable("JobOfferTechnologies");
            b.HasKey(x => new { x.JobOfferId, x.TechnologyId });
            b.HasOne(x => x.JobOffer).WithMany(j => j.Technologies).HasForeignKey(x => x.JobOfferId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Technology).WithMany().HasForeignKey(x => x.TechnologyId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Application (tracking) ----------
        modelBuilder.Entity<AppEntity>(b =>
        {
            b.ToTable("Applications");
            b.Property(a => a.ExpectedSalary).HasColumnType("decimal(14,2)");
            b.Property(a => a.SalaryCurrency).HasMaxLength(10);
            b.Property(a => a.Notes).HasMaxLength(2000);
            b.Property(a => a.RejectionReason).HasMaxLength(1000);
            b.HasOne(a => a.JobOffer).WithMany().HasForeignKey(a => a.JobOfferId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(a => new { a.UserId, a.JobOfferId }).IsUnique();
            b.HasIndex(a => new { a.UserId, a.Status });
            b.HasIndex(a => new { a.UserId, a.InterviewAt });
        });

        modelBuilder.Entity<ApplicationHistory>(b =>
        {
            b.ToTable("ApplicationHistories");
            b.Property(h => h.Notes).HasMaxLength(2000);
            b.HasOne(h => h.Application).WithMany(a => a.History).HasForeignKey(h => h.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(h => new { h.ApplicationId, h.ChangedAt });
        });

        modelBuilder.Entity<ApplicationNote>(b =>
        {
            b.ToTable("ApplicationNotes");
            b.Property(n => n.Content).HasMaxLength(5000).IsRequired();
            b.HasOne(n => n.Application).WithMany(a => a.NotesList).HasForeignKey(n => n.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(n => new { n.ApplicationId, n.CreatedAt });
        });

        // ---------- Agents / keys ----------
        modelBuilder.Entity<AiAgent>(b =>
        {
            b.ToTable("AiAgents");
            b.Property(a => a.Name).HasMaxLength(100).IsRequired();
            b.Property(a => a.Provider).HasMaxLength(100).IsRequired();
            b.Property(a => a.Description).HasMaxLength(2000);
            b.Property(a => a.Color).HasMaxLength(9);
            b.HasIndex(a => new { a.UserId, a.Name }).IsUnique();
        });

        modelBuilder.Entity<ApiKey>(b =>
        {
            b.ToTable("ApiKeys");
            b.Property(k => k.Name).HasMaxLength(100).IsRequired();
            b.Property(k => k.KeyHash).HasMaxLength(200).IsRequired();
            b.Property(k => k.KeyPrefix).HasMaxLength(16).IsRequired();
            b.Property(k => k.Permissions).HasMaxLength(200).IsRequired();
            b.HasOne(k => k.AiAgent).WithMany(a => a.ApiKeys).HasForeignKey(k => k.AiAgentId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(k => k.KeyPrefix);
            b.HasIndex(k => new { k.UserId, k.IsActive });
        });

        modelBuilder.Entity<SearchExecution>(b =>
        {
            b.ToTable("SearchExecutions");
            b.Property(e => e.ExternalExecutionId).HasMaxLength(200);
            b.Property(e => e.PortalsConsulted).HasMaxLength(4000);
            b.Property(e => e.Errors).HasMaxLength(8000);
            b.HasOne(e => e.AiAgent).WithMany(a => a.SearchExecutions).HasForeignKey(e => e.AiAgentId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(e => new { e.UserId, e.StartedAt });
            b.HasIndex(e => new { e.AiAgentId, e.Status });
            b.HasIndex(e => new { e.UserId, e.ExternalExecutionId });
        });

        modelBuilder.Entity<JobOfferSource>(b =>
        {
            b.ToTable("JobOfferSources");
            b.Property(s => s.Portal).HasMaxLength(100).IsRequired();
            b.Property(s => s.ExternalId).HasMaxLength(200);
            b.Property(s => s.SourceUrl).HasMaxLength(2000);
            b.Property(s => s.CompatibilityExplanation).HasMaxLength(4000);
            b.Property(s => s.CompatibilityScore).HasColumnType("decimal(5,2)");
            b.HasOne(s => s.JobOffer).WithMany(j => j.Sources).HasForeignKey(s => s.JobOfferId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(s => s.AiAgent).WithMany().HasForeignKey(s => s.AiAgentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(s => s.SearchExecution).WithMany().HasForeignKey(s => s.SearchExecutionId).OnDelete(DeleteBehavior.SetNull);
            b.HasIndex(s => new { s.JobOfferId, s.AiAgentId });
            b.HasIndex(s => new { s.AiAgentId, s.DiscoveredAt });
        });

        // ---------- Tags ----------
        modelBuilder.Entity<Tag>(b =>
        {
            b.ToTable("Tags");
            b.Property(t => t.Name).HasMaxLength(100).IsRequired();
            b.Property(t => t.Color).HasMaxLength(9);
            b.HasIndex(t => new { t.UserId, t.Name }).IsUnique();
        });

        modelBuilder.Entity<JobOfferTag>(b =>
        {
            b.ToTable("JobOfferTags");
            b.HasKey(x => new { x.JobOfferId, x.TagId });
            b.HasOne(x => x.JobOffer).WithMany(j => j.Tags).HasForeignKey(x => x.JobOfferId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tag).WithMany(t => t.JobOffers).HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- Reminders ----------
        modelBuilder.Entity<Reminder>(b =>
        {
            b.ToTable("Reminders");
            b.Property(r => r.Title).HasMaxLength(200).IsRequired();
            b.Property(r => r.Description).HasMaxLength(2000);
            b.HasOne(r => r.Application).WithMany(a => a.Reminders).HasForeignKey(r => r.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(r => new { r.UserId, r.DueAt });
        });

        // ---------- Import / audit / security ----------
        modelBuilder.Entity<ImportHistory>(b =>
        {
            b.ToTable("ImportHistories");
            b.Property(h => h.Source).HasMaxLength(50).IsRequired();
            b.Property(h => h.Format).HasMaxLength(20).IsRequired();
            b.Property(h => h.FileName).HasMaxLength(255);
            b.HasIndex(h => new { h.UserId, h.ImportedAt });
        });

        modelBuilder.Entity<AuditLog>(b =>
        {
            b.ToTable("AuditLogs");
            b.Property(a => a.Action).HasMaxLength(100).IsRequired();
            b.Property(a => a.EntityType).HasMaxLength(100).IsRequired();
            b.Property(a => a.EntityId).HasMaxLength(64);
            b.Property(a => a.Result).HasMaxLength(50).IsRequired();
            b.HasIndex(a => new { a.UserId, a.CreatedAt });
            b.HasIndex(a => new { a.EntityType, a.EntityId });
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("RefreshTokens");
            b.Property(t => t.TokenHash).HasMaxLength(200).IsRequired();
            b.Property(t => t.CreatedByIp).HasMaxLength(64);
            b.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(t => t.TokenHash).IsUnique();
            b.HasIndex(t => new { t.UserId, t.ExpiresAt });
        });

        modelBuilder.Entity<IdempotencyRecord>(b =>
        {
            b.ToTable("IdempotencyRecords");
            b.Property(i => i.IdempotencyKey).HasMaxLength(128).IsRequired();
            b.Property(i => i.RequestPath).HasMaxLength(200).IsRequired();
            b.Property(i => i.ResponseBody).HasMaxLength(100000);
            b.Property(i => i.RequestBodyHash).HasMaxLength(64).IsRequired();
            // El ámbito de la clave (agente) forma parte del índice único: ScopeId es NO nulo
            // porque SQL Server considera iguales múltiples NULL en índices únicos.
            b.HasIndex(i => new { i.UserId, i.ScopeId, i.IdempotencyKey, i.RequestPath }).IsUnique();
        });

        modelBuilder.Entity<UserPreference>(b =>
        {
            b.ToTable("UserPreferences");
            b.HasKey(p => p.UserId);
            b.Property(p => p.PreferencesJson).HasMaxLength(100000);
        });
    }

}
