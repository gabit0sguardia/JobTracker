using JobTracker.Domain.Enums;

namespace JobTracker.Application.DTOs;

// ---------- Authentication ----------

public record LoginRequest(string Email, string Password);
public record LoginResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, Guid UserId, string Email, string FullName);
public record RefreshRequest(string RefreshToken);
public record RefreshResponse(string AccessToken, DateTime AccessTokenExpiresAt, string? RefreshToken);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public record MeResponse(Guid Id, string Email, string FirstName, string LastName, string TimeZone, IReadOnlyList<string> Roles);

// ---------- Job offers ----------

public class JobOfferDto
{
    public Guid Id { get; set; }
    public string? ExternalId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public string? Responsibilities { get; set; }
    public string? Benefits { get; set; }
    public Seniority Seniority { get; set; }
    public string? Country { get; set; }
    public string? Location { get; set; }
    public WorkMode WorkMode { get; set; }
    public EmploymentType EmploymentType { get; set; }
    public decimal? SalaryMinimum { get; set; }
    public decimal? SalaryMaximum { get; set; }
    public string? SalaryCurrency { get; set; }
    public string? SalaryPeriod { get; set; }
    public DateTime? PublishedAt { get; set; }
    public PublicationDatePrecision PublicationDatePrecision { get; set; }
    public DateTime FirstDiscoveredAt { get; set; }
    public DateTime LastDiscoveredAt { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string OriginalUrl { get; set; } = string.Empty;
    public string? ApplicationUrl { get; set; }
    public string Portal { get; set; } = string.Empty;
    public string? RecruiterName { get; set; }
    public string? RecruiterContact { get; set; }
    public decimal? CompatibilityScore { get; set; }
    public string? CompatibilityExplanation { get; set; }
    public VerificationStatus VerificationStatus { get; set; }
    public bool IsArchived { get; set; }
    public IReadOnlyList<string> Technologies { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Tags { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Agents { get; set; } = Array.Empty<string>();
    public int SourceCount { get; set; }
    public Guid? ApplicationId { get; set; }
    public ApplicationStatus? ApplicationStatus { get; set; }
    public Domain.Enums.Priority? Priority { get; set; }
    public bool IsFavorite { get; set; }
}

public class JobOfferFilter
{
    public string? Search { get; set; }
    public string? Company { get; set; }
    public string? Title { get; set; }
    public string? Technology { get; set; }
    public Seniority? Seniority { get; set; }
    public string? Country { get; set; }
    public string? Location { get; set; }
    public WorkMode? WorkMode { get; set; }
    public EmploymentType? EmploymentType { get; set; }
    public string? Portal { get; set; }
    public Guid? AgentId { get; set; }
    public DateTime? PublishedFrom { get; set; }
    public DateTime? PublishedTo { get; set; }
    public DateTime? DiscoveredFrom { get; set; }
    public DateTime? DiscoveredTo { get; set; }
    public VerificationStatus? VerificationStatus { get; set; }
    public decimal? MinCompatibility { get; set; }
    public decimal? MaxCompatibility { get; set; }
    public decimal? MinSalary { get; set; }
    public bool? FavoritesOnly { get; set; }
    public Domain.Enums.Priority? Priority { get; set; }
    public Guid? TagId { get; set; }
    public ApplicationStatus? ApplicationStatus { get; set; }
    public bool Archived { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string SortBy { get; set; } = "discovered_desc";
}

// ---------- Agent batch ingestion contract (docs/INTEGRATION.md) ----------

public class BatchRequestDto
{
    public string? ExternalExecutionId { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public string? ExecutionStatus { get; set; }
    public int OffersFound { get; set; }
    public List<string> PortalsConsulted { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public List<JobOfferSubmissionDto> Offers { get; set; } = [];
}

public class JobOfferSubmissionDto
{
    public string? ExternalId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public string? Responsibilities { get; set; }
    public string? Benefits { get; set; }
    public string? Seniority { get; set; }
    public List<string> Technologies { get; set; } = [];
    public string? Country { get; set; }
    public string? Location { get; set; }
    public string? WorkMode { get; set; }
    public string? EmploymentType { get; set; }
    public DateTime? PublishedAt { get; set; }
    public string? PublicationDatePrecision { get; set; }
    public string Portal { get; set; } = string.Empty;
    public string OriginalUrl { get; set; } = string.Empty;
    public string? ApplicationUrl { get; set; }
    public decimal? SalaryMinimum { get; set; }
    public decimal? SalaryMaximum { get; set; }
    public string? SalaryCurrency { get; set; }
    public string? SalaryPeriod { get; set; }
    public decimal? CompatibilityScore { get; set; }
    public string? CompatibilityExplanation { get; set; }
    public string? VerificationStatus { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
}

public class BatchItemResultDto
{
    public int Index { get; set; }
    public Guid? JobOfferId { get; set; }
    public string Result { get; set; } = "Created"; // Created | Updated | Duplicate | Rejected
    public string Message { get; set; } = string.Empty;
}

public class BatchResponseDto
{
    public bool Success { get; set; }
    public Guid? ExecutionId { get; set; }
    public int Received { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Duplicates { get; set; }
    public int Rejected { get; set; }
    public List<BatchItemResultDto> Items { get; set; } = [];
    public List<string> Errors { get; set; } = [];
}

public class CheckDuplicateResponseDto
{
    public bool IsConfirmedDuplicate { get; set; }
    public List<JobOfferDto> ConfirmedMatches { get; set; } = [];
    public List<JobOfferDto> PossibleMatches { get; set; } = [];
}

// ---------- Applications ----------

public class ApplicationDto
{
    public Guid Id { get; set; }
    public Guid JobOfferId { get; set; }
    public string JobOfferTitle { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? ApplicationUrl { get; set; }
    public ApplicationStatus Status { get; set; }
    public Domain.Enums.Priority Priority { get; set; }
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
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class CreateApplicationDto
{
    public Guid JobOfferId { get; set; }
    public Domain.Enums.Priority Priority { get; set; } = Domain.Enums.Priority.Medium;
    public string? Notes { get; set; }
}

public class UpdateApplicationDto
{
    public DateTime? AppliedAt { get; set; }
    public DateTime? ContactedAt { get; set; }
    public DateTime? InterviewAt { get; set; }
    public DateTime? FollowUpAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal? ExpectedSalary { get; set; }
    public string? SalaryCurrency { get; set; }
    public string? Notes { get; set; }
    public string? RejectionReason { get; set; }
}

public class ChangeStatusDto
{
    public ApplicationStatus Status { get; set; }
    public string? Notes { get; set; }
}

public class ApplicationHistoryDto
{
    public Guid Id { get; set; }
    public ApplicationStatus? PreviousStatus { get; set; }
    public ApplicationStatus NewStatus { get; set; }
    public string? Notes { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class ApplicationNoteDto
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// ---------- Agents / API keys ----------

public class AiAgentDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Color { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastExecutionAt { get; set; }
    public DateTime? LastSuccessfulExecutionAt { get; set; }
    public int TotalExecutions { get; set; }
    public int SuccessfulExecutions { get; set; }
    public double SuccessRate { get; set; }
    public int TotalOffers { get; set; }
    public int OffersCreated { get; set; }
    public int DuplicatesDetected { get; set; }
    public int Errors { get; set; }
    public int ActiveApiKeys { get; set; }
}

public class CreateAgentDto
{
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Color { get; set; }
}

public class ApiKeyDto
{
    public Guid Id { get; set; }
    public Guid AiAgentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string KeyPrefix { get; set; } = string.Empty;
    public string Permissions { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsActive { get; set; }
}

public class CreateApiKeyDto
{
    public string Name { get; set; } = string.Empty;
    public List<string> Permissions { get; set; } = ["SubmitOffers", "SubmitBatch", "CheckDuplicates", "ManageExecutions"];
    public DateTime? ExpiresAt { get; set; }
}

/// <summary>Contains the raw API key — returned only once, at creation time.</summary>
public class ApiKeyCreatedDto
{
    public ApiKeyDto Key { get; set; } = new();
    public string RawKey { get; set; } = string.Empty;
}

// ---------- Search executions ----------

public class SearchExecutionDto
{
    public Guid Id { get; set; }
    public Guid AiAgentId { get; set; }
    public string AgentName { get; set; } = string.Empty;
    public string? ExternalExecutionId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public SearchExecutionStatus Status { get; set; }
    public int OffersFound { get; set; }
    public int OffersReceived { get; set; }
    public int OffersCreated { get; set; }
    public int OffersUpdated { get; set; }
    public int DuplicatesDetected { get; set; }
    public int OffersRejected { get; set; }
    public List<string> PortalsConsulted { get; set; } = [];
    public List<string> Errors { get; set; } = [];
}

/// <summary>Cuerpo para registrar o actualizar una ejecución de búsqueda por parte de un agente.</summary>
public class ExecutionRegisterDto
{
    public string? ExternalExecutionId { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    /// <summary>Estado de la búsqueda informado por el agente: Pending | Running | Completed | PartiallyCompleted | Failed.</summary>
    public string? ExecutionStatus { get; set; }
    public int OffersFound { get; set; }
    public List<string> PortalsConsulted { get; set; } = [];
    public List<string> Errors { get; set; } = [];
}

// ---------- Dashboard ----------

public class DashboardSummaryDto
{
    public int TotalOffers { get; set; }
    public int OffersToday { get; set; }
    public int OffersLast24h { get; set; }
    public int OffersLast7d { get; set; }
    public int OffersPendingReview { get; set; }
    public int OffersVerified { get; set; }
    public int OffersPendingVerification { get; set; }
    public int FavoriteOffers { get; set; }
    public int ApplicationsSent { get; set; }
    public int PendingInterviews { get; set; }
    public int ActiveSelectionProcesses { get; set; }
    public int OffersReceived { get; set; }
    public int ActiveAgents { get; set; }
    public DateTime? LastSearchReceivedAt { get; set; }
}

public class NamedCountDto
{
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
    public string? Color { get; set; }
}

public class ActivityItemDto
{
    public DateTime OccurredAt { get; set; }
    public string Type { get; set; } = string.Empty; // OfferReceived | StatusChange | SearchCompleted | SearchFailed | Interview | Reminder | Duplicate
    public string Description { get; set; } = string.Empty;
    public Guid? RelatedId { get; set; }
}

public class FunnelStageDto
{
    public string Stage { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class TimelinePointDto
{
    public DateTime Date { get; set; }
    public int Offers { get; set; }
    public int Applications { get; set; }
}

// ---------- Tags / Technologies / Reminders ----------

public class TagDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
}

public class TechnologyDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Category { get; set; }
    public bool IsActive { get; set; }
}

public class ReminderDto
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string ApplicationTitle { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class CreateReminderDto
{
    public Guid ApplicationId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
}

// ---------- Import ----------

public class ImportPreviewItemDto
{
    public int Index { get; set; }
    public bool IsValid { get; set; }
    public List<string> Errors { get; set; } = [];
    public bool IsConfirmedDuplicate { get; set; }
    public bool IsPossibleDuplicate { get; set; }
    public JobOfferSubmissionDto Data { get; set; } = new();
}

public class ImportPreviewDto
{
    public int TotalRecords { get; set; }
    public int ValidRecords { get; set; }
    public int InvalidRecords { get; set; }
    public int ConfirmedDuplicates { get; set; }
    public int PossibleDuplicates { get; set; }
    public List<ImportPreviewItemDto> Items { get; set; } = [];
}

public class ImportResultDto
{
    public bool Success { get; set; }
    public int RecordsReceived { get; set; }
    public int RecordsCreated { get; set; }
    public int RecordsUpdated { get; set; }
    public int RecordsRejected { get; set; }
    public List<string> Errors { get; set; } = [];
}

public class ImportHistoryDto
{
    public Guid Id { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Format { get; set; } = string.Empty;
    public string? FileName { get; set; }
    public int RecordsReceived { get; set; }
    public int RecordsCreated { get; set; }
    public int RecordsUpdated { get; set; }
    public int RecordsRejected { get; set; }
    public DateTime ImportedAt { get; set; }
}

// ---------- Preferences ----------

public class UserPreferencesDto
{
    public string PreferencesJson { get; set; } = "{}";
}
