namespace JobTracker.Domain.Enums;

public enum Seniority
{
    Trainee = 1,
    Junior = 2,
    SemiSenior = 3,
    Senior = 4,
    Lead = 5,
    Architect = 6,
    NotSpecified = 0
}

public enum WorkMode
{
    Remote = 1,
    Hybrid = 2,
    OnSite = 3,
    NotSpecified = 0
}

public enum EmploymentType
{
    FullTime = 1,
    PartTime = 2,
    Permanent = 3,
    Contractor = 4,
    Freelance = 5,
    Internship = 6,
    Temporary = 7,
    NotSpecified = 0
}

public enum ApplicationStatus
{
    New = 0,
    PendingReview = 1,
    Interested = 2,
    Applied = 3,
    Contacted = 4,
    HrInterview = 5,
    TechnicalInterview = 6,
    TechnicalAssessment = 7,
    OfferReceived = 8,
    Hired = 9,
    Rejected = 10,
    Discarded = 11,
    NoResponse = 12,
    Expired = 13,
    Withdrawn = 14
}

public enum VerificationStatus
{
    VerifiedActive = 1,
    PendingVerification = 2,
    Unreachable = 3,
    Expired = 4,
    Removed = 5
}

public enum PublicationDatePrecision
{
    Exact = 1,
    DateOnly = 2,
    Approximate = 3,
    Unknown = 4
}

public enum Priority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Urgent = 4
}

public enum SearchExecutionStatus
{
    Pending = 1,
    Running = 2,
    Completed = 3,
    PartiallyCompleted = 4,
    Failed = 5
}

public enum ApiKeyPermission
{
    SubmitOffers = 1,
    SubmitBatch = 2,
    CheckDuplicates = 3,
    ManageExecutions = 4
}
