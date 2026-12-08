IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [AiAgents] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Provider] nvarchar(100) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [Color] nvarchar(9) NOT NULL,
        [IsActive] bit NOT NULL,
        [LastExecutionAt] datetime2 NULL,
        [LastSuccessfulExecutionAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AiAgents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [AiAgentId] uniqueidentifier NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityType] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(64) NULL,
        [Result] nvarchar(50) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [IdempotencyRecords] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [IdempotencyKey] nvarchar(128) NOT NULL,
        [RequestPath] nvarchar(200) NOT NULL,
        [ResponseBody] nvarchar(max) NOT NULL,
        [StatusCode] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [ImportHistories] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Source] nvarchar(50) NOT NULL,
        [Format] nvarchar(20) NOT NULL,
        [FileName] nvarchar(255) NULL,
        [RecordsReceived] int NOT NULL,
        [RecordsCreated] int NOT NULL,
        [RecordsUpdated] int NOT NULL,
        [RecordsRejected] int NOT NULL,
        [ImportedAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ImportHistories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [JobOffers] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [ExternalId] nvarchar(200) NULL,
        [Title] nvarchar(300) NOT NULL,
        [NormalizedTitle] nvarchar(300) NOT NULL,
        [Company] nvarchar(200) NOT NULL,
        [NormalizedCompany] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Requirements] nvarchar(max) NULL,
        [Responsibilities] nvarchar(max) NULL,
        [Benefits] nvarchar(max) NULL,
        [Seniority] int NOT NULL,
        [Country] nvarchar(100) NULL,
        [Location] nvarchar(200) NULL,
        [WorkMode] int NOT NULL,
        [EmploymentType] int NOT NULL,
        [SalaryMinimum] decimal(14,2) NULL,
        [SalaryMaximum] decimal(14,2) NULL,
        [SalaryCurrency] nvarchar(10) NULL,
        [SalaryPeriod] nvarchar(20) NULL,
        [PublishedAt] datetime2 NULL,
        [PublicationDatePrecision] int NOT NULL,
        [FirstDiscoveredAt] datetime2 NOT NULL,
        [LastDiscoveredAt] datetime2 NOT NULL,
        [LastVerifiedAt] datetime2 NULL,
        [ExpirationDate] datetime2 NULL,
        [OriginalUrl] nvarchar(2000) NOT NULL,
        [NormalizedUrl] nvarchar(2000) NOT NULL,
        [ApplicationUrl] nvarchar(2000) NULL,
        [Portal] nvarchar(100) NOT NULL,
        [RecruiterName] nvarchar(200) NULL,
        [RecruiterContact] nvarchar(200) NULL,
        [CompatibilityScore] decimal(5,2) NULL,
        [CompatibilityExplanation] nvarchar(4000) NULL,
        [VerificationStatus] int NOT NULL,
        [IsActive] bit NOT NULL,
        [IsArchived] bit NOT NULL,
        [IsManuallyEdited] bit NOT NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_JobOffers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Tags] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Color] nvarchar(9) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Tags] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Technologies] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [NormalizedName] nvarchar(100) NOT NULL,
        [Category] nvarchar(100) NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Technologies] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [UserPreferences] (
        [UserId] uniqueidentifier NOT NULL,
        [PreferencesJson] nvarchar(max) NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_UserPreferences] PRIMARY KEY ([UserId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] uniqueidentifier NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        [TimeZone] nvarchar(100) NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(2000) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [ApiKeys] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [AiAgentId] uniqueidentifier NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [KeyHash] nvarchar(200) NOT NULL,
        [KeyPrefix] nvarchar(16) NOT NULL,
        [Permissions] nvarchar(200) NOT NULL,
        [ExpiresAt] datetime2 NULL,
        [LastUsedAt] datetime2 NULL,
        [RevokedAt] datetime2 NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ApiKeys] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApiKeys_AiAgents_AiAgentId] FOREIGN KEY ([AiAgentId]) REFERENCES [AiAgents] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [SearchExecutions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [AiAgentId] uniqueidentifier NOT NULL,
        [ExternalExecutionId] nvarchar(200) NULL,
        [StartedAt] datetime2 NOT NULL,
        [FinishedAt] datetime2 NULL,
        [Status] int NOT NULL,
        [OffersFound] int NOT NULL,
        [OffersReceived] int NOT NULL,
        [OffersCreated] int NOT NULL,
        [OffersUpdated] int NOT NULL,
        [DuplicatesDetected] int NOT NULL,
        [OffersRejected] int NOT NULL,
        [PortalsConsulted] nvarchar(4000) NULL,
        [Errors] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SearchExecutions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SearchExecutions_AiAgents_AiAgentId] FOREIGN KEY ([AiAgentId]) REFERENCES [AiAgents] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Applications] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [JobOfferId] uniqueidentifier NOT NULL,
        [Status] int NOT NULL,
        [Priority] int NOT NULL,
        [IsFavorite] bit NOT NULL,
        [AppliedAt] datetime2 NULL,
        [ContactedAt] datetime2 NULL,
        [InterviewAt] datetime2 NULL,
        [FollowUpAt] datetime2 NULL,
        [ClosedAt] datetime2 NULL,
        [ExpectedSalary] decimal(14,2) NULL,
        [SalaryCurrency] nvarchar(10) NULL,
        [Notes] nvarchar(2000) NULL,
        [RejectionReason] nvarchar(1000) NULL,
        [RowVersion] rowversion NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Applications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Applications_JobOffers_JobOfferId] FOREIGN KEY ([JobOfferId]) REFERENCES [JobOffers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [RoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(2000) NULL,
        [ClaimValue] nvarchar(2000) NULL,
        CONSTRAINT [PK_RoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RoleClaims_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [JobOfferTags] (
        [JobOfferId] uniqueidentifier NOT NULL,
        [TagId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_JobOfferTags] PRIMARY KEY ([JobOfferId], [TagId]),
        CONSTRAINT [FK_JobOfferTags_JobOffers_JobOfferId] FOREIGN KEY ([JobOfferId]) REFERENCES [JobOffers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_JobOfferTags_Tags_TagId] FOREIGN KEY ([TagId]) REFERENCES [Tags] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [JobOfferTechnologies] (
        [JobOfferId] uniqueidentifier NOT NULL,
        [TechnologyId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_JobOfferTechnologies] PRIMARY KEY ([JobOfferId], [TechnologyId]),
        CONSTRAINT [FK_JobOfferTechnologies_JobOffers_JobOfferId] FOREIGN KEY ([JobOfferId]) REFERENCES [JobOffers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_JobOfferTechnologies_Technologies_TechnologyId] FOREIGN KEY ([TechnologyId]) REFERENCES [Technologies] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [RefreshTokens] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(200) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [RevokedAt] datetime2 NULL,
        [ReplacedByTokenHash] nvarchar(2000) NULL,
        [CreatedByIp] nvarchar(64) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_RefreshTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [UserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(2000) NULL,
        [ClaimValue] nvarchar(2000) NULL,
        CONSTRAINT [PK_UserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserClaims_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [UserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(2000) NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_UserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_UserLogins_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [UserRoles] (
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_UserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_UserRoles_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UserRoles_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [UserTokens] (
        [UserId] uniqueidentifier NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(2000) NULL,
        CONSTRAINT [PK_UserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_UserTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [JobOfferSources] (
        [Id] uniqueidentifier NOT NULL,
        [JobOfferId] uniqueidentifier NOT NULL,
        [AiAgentId] uniqueidentifier NOT NULL,
        [SearchExecutionId] uniqueidentifier NULL,
        [Portal] nvarchar(100) NOT NULL,
        [ExternalId] nvarchar(200) NULL,
        [SourceUrl] nvarchar(2000) NULL,
        [PublishedAt] datetime2 NULL,
        [DiscoveredAt] datetime2 NOT NULL,
        [LastVerifiedAt] datetime2 NULL,
        [VerificationStatus] int NOT NULL,
        [CompatibilityScore] decimal(5,2) NULL,
        [CompatibilityExplanation] nvarchar(4000) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_JobOfferSources] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_JobOfferSources_AiAgents_AiAgentId] FOREIGN KEY ([AiAgentId]) REFERENCES [AiAgents] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_JobOfferSources_JobOffers_JobOfferId] FOREIGN KEY ([JobOfferId]) REFERENCES [JobOffers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_JobOfferSources_SearchExecutions_SearchExecutionId] FOREIGN KEY ([SearchExecutionId]) REFERENCES [SearchExecutions] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [ApplicationHistories] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NOT NULL,
        [PreviousStatus] int NULL,
        [NewStatus] int NOT NULL,
        [Notes] nvarchar(2000) NULL,
        [ChangedAt] datetime2 NOT NULL,
        [ChangedByUserId] uniqueidentifier NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ApplicationHistories] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApplicationHistories_Applications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [Applications] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [ApplicationNotes] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_ApplicationNotes] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ApplicationNotes_Applications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [Applications] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE TABLE [Reminders] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Description] nvarchar(2000) NULL,
        [DueAt] datetime2 NOT NULL,
        [IsCompleted] bit NOT NULL,
        [CompletedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Reminders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Reminders_Applications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [Applications] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AiAgents_UserId_Name] ON [AiAgents] ([UserId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApiKeys_AiAgentId] ON [ApiKeys] ([AiAgentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApiKeys_KeyPrefix] ON [ApiKeys] ([KeyPrefix]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApiKeys_UserId_IsActive] ON [ApiKeys] ([UserId], [IsActive]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApplicationHistories_ApplicationId_ChangedAt] ON [ApplicationHistories] ([ApplicationId], [ChangedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ApplicationNotes_ApplicationId_CreatedAt] ON [ApplicationNotes] ([ApplicationId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Applications_JobOfferId] ON [Applications] ([JobOfferId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Applications_UserId_InterviewAt] ON [Applications] ([UserId], [InterviewAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Applications_UserId_JobOfferId] ON [Applications] ([UserId], [JobOfferId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Applications_UserId_Status] ON [Applications] ([UserId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_EntityType_EntityId] ON [AuditLogs] ([EntityType], [EntityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_UserId_CreatedAt] ON [AuditLogs] ([UserId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_UserId_IdempotencyKey_RequestPath] ON [IdempotencyRecords] ([UserId], [IdempotencyKey], [RequestPath]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ImportHistories_UserId_ImportedAt] ON [ImportHistories] ([UserId], [ImportedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_ExternalId_Portal] ON [JobOffers] ([UserId], [ExternalId], [Portal]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_FirstDiscoveredAt] ON [JobOffers] ([UserId], [FirstDiscoveredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_IsArchived_LastDiscoveredAt] ON [JobOffers] ([UserId], [IsArchived], [LastDiscoveredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_NormalizedTitle_NormalizedCompany] ON [JobOffers] ([UserId], [NormalizedTitle], [NormalizedCompany]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_NormalizedUrl] ON [JobOffers] ([UserId], [NormalizedUrl]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOffers_UserId_VerificationStatus] ON [JobOffers] ([UserId], [VerificationStatus]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOfferSources_AiAgentId_DiscoveredAt] ON [JobOfferSources] ([AiAgentId], [DiscoveredAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOfferSources_JobOfferId_AiAgentId] ON [JobOfferSources] ([JobOfferId], [AiAgentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOfferSources_SearchExecutionId] ON [JobOfferSources] ([SearchExecutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOfferTags_TagId] ON [JobOfferTags] ([TagId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_JobOfferTechnologies_TechnologyId] ON [JobOfferTechnologies] ([TechnologyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId_ExpiresAt] ON [RefreshTokens] ([UserId], [ExpiresAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reminders_ApplicationId] ON [Reminders] ([ApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reminders_UserId_DueAt] ON [Reminders] ([UserId], [DueAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RoleClaims_RoleId] ON [RoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [Roles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SearchExecutions_AiAgentId_Status] ON [SearchExecutions] ([AiAgentId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SearchExecutions_UserId_ExternalExecutionId] ON [SearchExecutions] ([UserId], [ExternalExecutionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SearchExecutions_UserId_StartedAt] ON [SearchExecutions] ([UserId], [StartedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Tags_UserId_Name] ON [Tags] ([UserId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Technologies_NormalizedName] ON [Technologies] ([NormalizedName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserClaims_UserId] ON [UserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserLogins_UserId] ON [UserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UserRoles_RoleId] ON [UserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [Users] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [Users] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208142349_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208142349_InitialCreate', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208171936_AddIdempotencyHashAndSourceNormalization'
)
BEGIN
    ALTER TABLE [JobOfferSources] ADD [SourceUrlNormalized] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208171936_AddIdempotencyHashAndSourceNormalization'
)
BEGIN
    ALTER TABLE [IdempotencyRecords] ADD [AgentId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208171936_AddIdempotencyHashAndSourceNormalization'
)
BEGIN
    ALTER TABLE [IdempotencyRecords] ADD [RequestBodyHash] nvarchar(2000) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208171936_AddIdempotencyHashAndSourceNormalization'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208171936_AddIdempotencyHashAndSourceNormalization', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208183251_AddIdempotencyScope'
)
BEGIN
    DROP INDEX [IX_IdempotencyRecords_UserId_IdempotencyKey_RequestPath] ON [IdempotencyRecords];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208183251_AddIdempotencyScope'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[IdempotencyRecords]') AND [c].[name] = N'RequestBodyHash');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [IdempotencyRecords] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [IdempotencyRecords] ALTER COLUMN [RequestBodyHash] nvarchar(64) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208183251_AddIdempotencyScope'
)
BEGIN
    ALTER TABLE [IdempotencyRecords] ADD [ScopeId] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208183251_AddIdempotencyScope'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IdempotencyRecords_UserId_ScopeId_IdempotencyKey_RequestPath] ON [IdempotencyRecords] ([UserId], [ScopeId], [IdempotencyKey], [RequestPath]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208183251_AddIdempotencyScope'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208183251_AddIdempotencyScope', N'10.0.0');
END;

COMMIT;
GO

