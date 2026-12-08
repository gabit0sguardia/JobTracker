using JobTracker.Domain.Common;
using JobTracker.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace JobTracker.Domain.Entities;

/// <summary>Application user built on ASP.NET Core Identity.</summary>
public class ApplicationUser : IdentityUser<Guid>, IUserOwned
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
    public string TimeZone { get; set; } = "UTC";

    Guid IUserOwned.UserId { get => Id; set => Id = value; }
}

/// <summary>A job opportunity received from external agents or created manually.</summary>
public class JobOffer : BaseEntity, IUserOwned, IVersioned
{
    public Guid UserId { get; set; }
    public string? ExternalId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string NormalizedTitle { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string NormalizedCompany { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public string? Responsibilities { get; set; }
    public string? Benefits { get; set; }
    public Seniority Seniority { get; set; } = Seniority.NotSpecified;
    public string? Country { get; set; }
    public string? Location { get; set; }
    public WorkMode WorkMode { get; set; } = WorkMode.NotSpecified;
    public EmploymentType EmploymentType { get; set; } = EmploymentType.NotSpecified;
    public decimal? SalaryMinimum { get; set; }
    public decimal? SalaryMaximum { get; set; }
    public string? SalaryCurrency { get; set; }
    public string? SalaryPeriod { get; set; }
    public DateTime? PublishedAt { get; set; }
    public PublicationDatePrecision PublicationDatePrecision { get; set; } = PublicationDatePrecision.Unknown;
    public DateTime FirstDiscoveredAt { get; set; } = DateTime.UtcNow;
    public DateTime LastDiscoveredAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastVerifiedAt { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string OriginalUrl { get; set; } = string.Empty;
    public string NormalizedUrl { get; set; } = string.Empty;
    public string? ApplicationUrl { get; set; }
    public string Portal { get; set; } = string.Empty;
    public string? RecruiterName { get; set; }
    public string? RecruiterContact { get; set; }
    public decimal? CompatibilityScore { get; set; }
    public string? CompatibilityExplanation { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.PendingVerification;
    public bool IsActive { get; set; } = true;
    public bool IsArchived { get; set; } = false;
    public bool IsManuallyEdited { get; set; } = false;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<JobOfferTechnology> Technologies { get; set; } = new List<JobOfferTechnology>();
    public ICollection<JobOfferTag> Tags { get; set; } = new List<JobOfferTag>();
    public ICollection<JobOfferSource> Sources { get; set; } = new List<JobOfferSource>();
}

/// <summary>Generic technology catalogue (seeded, extensible).</summary>
public class Technology : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public string? Category { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Many-to-many: job offers x technologies.</summary>
public class JobOfferTechnology
{
    public Guid JobOfferId { get; set; }
    public JobOffer JobOffer { get; set; } = null!;
    public Guid TechnologyId { get; set; }
    public Technology Technology { get; set; } = null!;
}

/// <summary>User tracking record for a job offer (at most one per user + offer).</summary>
public class Application : BaseEntity, IUserOwned, IVersioned
{
    public Guid UserId { get; set; }
    public Guid JobOfferId { get; set; }
    public JobOffer JobOffer { get; set; } = null!;
    public ApplicationStatus Status { get; set; } = ApplicationStatus.New;
    public Priority Priority { get; set; } = Priority.Medium;
    public bool IsFavorite { get; set; }
    public DateTime? AppliedAt { get; set; }
    public DateTime? ContactedAt { get; set; }
    public DateTime? InterviewAt { get; set; }
    public DateTime? FollowUpAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal? ExpectedSalary { get; set; }
    public string? SalaryCurrency { get; set; }
    public string? Notes { get; set; }
    public string? RejectionReason { get; set; }

    // RowVersion is configured as a rowversion/concurrency token in the DbContext (works on SQL Server; mapped in-memory for tests).
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public ICollection<ApplicationHistory> History { get; set; } = new List<ApplicationHistory>();
    public ICollection<ApplicationNote> NotesList { get; set; } = new List<ApplicationNote>();
    public ICollection<Reminder> Reminders { get; set; } = new List<Reminder>();
}

/// <summary>Status transition log of an application.</summary>
public class ApplicationHistory : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public ApplicationStatus? PreviousStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public string? Notes { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    public Guid? ChangedByUserId { get; set; }
}

/// <summary>Free-text personal note attached to an application.</summary>
public class ApplicationNote : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Content { get; set; } = string.Empty;
}

/// <summary>Any external agent authorized to push information (provider is free text, never a fixed enum).</summary>
public class AiAgent : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Color { get; set; } = "#6366f1";
    public bool IsActive { get; set; } = true;
    public DateTime? LastExecutionAt { get; set; }
    public DateTime? LastSuccessfulExecutionAt { get; set; }

    public ICollection<ApiKey> ApiKeys { get; set; } = new List<ApiKey>();
    public ICollection<SearchExecution> SearchExecutions { get; set; } = new List<SearchExecution>();
}

/// <summary>API key credential for an agent. Only the hash is stored; the raw key is shown once at creation.</summary>
public class ApiKey : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid AiAgentId { get; set; }
    public AiAgent AiAgent { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string KeyHash { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Permissions { get; set; } = string.Empty; // comma-separated ApiKeyPermission names
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A search run reported by an agent.</summary>
public class SearchExecution : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid AiAgentId { get; set; }
    public AiAgent AiAgent { get; set; } = null!;
    public string? ExternalExecutionId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public SearchExecutionStatus Status { get; set; } = SearchExecutionStatus.Pending;
    public int OffersFound { get; set; }
    public int OffersReceived { get; set; }
    public int OffersCreated { get; set; }
    public int OffersUpdated { get; set; }
    public int DuplicatesDetected { get; set; }
    public int OffersRejected { get; set; }
    public string? PortalsConsulted { get; set; } // JSON array of portal names
    public string? Errors { get; set; } // JSON array of error strings
}

/// <summary>One of possibly many sources (agent/portal run) that discovered a job offer.</summary>
public class JobOfferSource : BaseEntity
{
    public Guid JobOfferId { get; set; }
    public JobOffer JobOffer { get; set; } = null!;
    public Guid AiAgentId { get; set; }
    public AiAgent AiAgent { get; set; } = null!;
    public Guid? SearchExecutionId { get; set; }
    public SearchExecution? SearchExecution { get; set; }
    public string Portal { get; set; } = string.Empty;
    public string? ExternalId { get; set; }
    public string? SourceUrl { get; set; }
    /// <summary>Normalized (tracking-free) copy of SourceUrl, used for cross-source duplicate detection.</summary>
    public string SourceUrlNormalized { get; set; } = string.Empty;
    public DateTime? PublishedAt { get; set; }
    public DateTime DiscoveredAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastVerifiedAt { get; set; }
    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.PendingVerification;
    public decimal? CompatibilityScore { get; set; }
    public string? CompatibilityExplanation { get; set; }
}

/// <summary>User-defined tag.</summary>
public class Tag : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = "#64748b";

    public ICollection<JobOfferTag> JobOffers { get; set; } = new List<JobOfferTag>();
}

/// <summary>Many-to-many: job offers x tags.</summary>
public class JobOfferTag
{
    public Guid JobOfferId { get; set; }
    public JobOffer JobOffer { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

/// <summary>Reminder attached to an application (interviews, follow-ups, tasks).</summary>
public class Reminder : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public Guid ApplicationId { get; set; }
    public Application Application { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>Record of a JSON/CSV import run.</summary>
public class ImportHistory : BaseEntity, IUserOwned
{
    public Guid UserId { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public int RecordsReceived { get; set; }
    public int RecordsCreated { get; set; }
    public int RecordsUpdated { get; set; }
    public int RecordsRejected { get; set; }
    public DateTime ImportedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Security / audit trail.</summary>
public class AuditLog : BaseEntity
{
    public Guid? UserId { get; set; }
    public Guid? AiAgentId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string Result { get; set; } = string.Empty;
}

/// <summary>Refresh token for JWT rotation.</summary>
public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }
    public string? CreatedByIp { get; set; }
}

/// <summary>Stores the response of a batch request keyed by Idempotency-Key so replays return the same result.</summary>
public class IdempotencyRecord : BaseEntity
{
    public Guid UserId { get; set; }
    /// <summary>Agent (API Key) que envió la solicitud, cuando aplica (informativo).</summary>
    public Guid? AgentId { get; set; }
    /// <summary>
    /// Ámbito NO nulo de la clave: id del agente cuando lo envió un agente, Guid.Empty en otro caso.
    /// Forma parte del índice UNIQUE: dos agentes (o dos usuarios) pueden reutilizar la misma clave
    /// de forma independiente (SQL Server trata los NULL como iguales en índices únicos, por eso
    /// se usa un identificador no nulo en lugar de AgentId).
    /// </summary>
    public Guid ScopeId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestPath { get; set; } = string.Empty;
    /// <summary>SHA-256 of the original request body. Same key with a different body → HTTP 409 Conflict.</summary>
    public string RequestBodyHash { get; set; } = string.Empty;
    public string ResponseBody { get; set; } = string.Empty;
    /// <summary>0 = procesamiento en curso (marcador persistente); 2xx = completado; los códigos 4xx/5xx no se almacenan (el marcador se elimina para permitir reintento seguro).</summary>
    public int StatusCode { get; set; }
}

/// <summary>Persisted user preferences (theme, columns, page size, etc.).</summary>
public class UserPreference : IUserOwned
{
    public Guid UserId { get; set; }
    public string PreferencesJson { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
