// Tipos compartidos con el backend (docs/openapi.json).

export type ApplicationStatus =
  | 'new' | 'pendingReview' | 'interested' | 'applied' | 'contacted' | 'hrInterview'
  | 'technicalInterview' | 'technicalAssessment' | 'offerReceived' | 'hired'
  | 'rejected' | 'discarded' | 'noResponse' | 'expired' | 'withdrawn';

export type Priority = 'low' | 'medium' | 'high' | 'urgent';
export type VerificationStatus = 'verifiedActive' | 'pendingVerification' | 'unreachable' | 'expired' | 'removed';
export type Seniority = 'trainee' | 'junior' | 'semiSenior' | 'senior' | 'lead' | 'architect' | 'notSpecified';
export type WorkMode = 'remote' | 'hybrid' | 'onSite' | 'notSpecified';
export type EmploymentType = 'fullTime' | 'partTime' | 'permanent' | 'contractor' | 'freelance' | 'internship' | 'temporary' | 'notSpecified';
export type SearchExecutionStatus = 'pending' | 'running' | 'completed' | 'partiallyCompleted' | 'failed';

export interface JobOffer {
  id: string;
  externalId?: string | null;
  title: string;
  company: string;
  description?: string | null;
  requirements?: string | null;
  responsibilities?: string | null;
  benefits?: string | null;
  seniority: Seniority;
  country?: string | null;
  location?: string | null;
  workMode: WorkMode;
  employmentType: EmploymentType;
  salaryMinimum?: number | null;
  salaryMaximum?: number | null;
  salaryCurrency?: string | null;
  salaryPeriod?: string | null;
  publishedAt?: string | null;
  publicationDatePrecision: string;
  firstDiscoveredAt: string;
  lastDiscoveredAt: string;
  lastVerifiedAt?: string | null;
  expirationDate?: string | null;
  originalUrl: string;
  applicationUrl?: string | null;
  portal: string;
  recruiterName?: string | null;
  recruiterContact?: string | null;
  compatibilityScore?: number | null;
  compatibilityExplanation?: string | null;
  verificationStatus: VerificationStatus;
  isArchived: boolean;
  technologies: string[];
  tags: string[];
  agents: string[];
  sourceCount: number;
  applicationId?: string | null;
  applicationStatus?: ApplicationStatus | null;
  priority?: Priority | null;
  isFavorite: boolean;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface Application {
  id: string;
  jobOfferId: string;
  jobOfferTitle: string;
  company: string;
  applicationUrl?: string | null;
  status: ApplicationStatus;
  priority: Priority;
  isFavorite: boolean;
  appliedAt?: string | null;
  contactedAt?: string | null;
  interviewAt?: string | null;
  followUpAt?: string | null;
  closedAt?: string | null;
  expectedSalary?: number | null;
  salaryCurrency?: string | null;
  notes?: string | null;
  rejectionReason?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ApplicationHistoryItem {
  id: string;
  previousStatus?: ApplicationStatus | null;
  newStatus: ApplicationStatus;
  notes?: string | null;
  changedAt: string;
}

export interface AiAgent {
  id: string;
  name: string;
  provider: string;
  description?: string | null;
  color: string;
  isActive: boolean;
  createdAt: string;
  lastExecutionAt?: string | null;
  lastSuccessfulExecutionAt?: string | null;
  totalExecutions: number;
  successfulExecutions: number;
  successRate: number;
  totalOffers: number;
  offersCreated: number;
  duplicatesDetected: number;
  errors: number;
  activeApiKeys: number;
}

export interface ApiKey {
  id: string;
  aiAgentId: string;
  name: string;
  keyPrefix: string;
  permissions: string;
  createdAt: string;
  expiresAt?: string | null;
  lastUsedAt?: string | null;
  revokedAt?: string | null;
  isActive: boolean;
}

export interface SearchExecution {
  id: string;
  aiAgentId: string;
  agentName: string;
  externalExecutionId?: string | null;
  startedAt: string;
  finishedAt?: string | null;
  status: SearchExecutionStatus;
  offersFound: number;
  offersReceived: number;
  offersCreated: number;
  offersUpdated: number;
  duplicatesDetected: number;
  offersRejected: number;
  portalsConsulted: string[];
  errors: string[];
}

export interface Reminder {
  id: string;
  applicationId: string;
  applicationTitle: string;
  title: string;
  description?: string | null;
  dueAt: string;
  isCompleted: boolean;
  completedAt?: string | null;
}

export interface DashboardSummary {
  totalOffers: number;
  offersToday: number;
  offersLast24h: number;
  offersLast7d: number;
  offersPendingReview: number;
  offersVerified: number;
  offersPendingVerification: number;
  favoriteOffers: number;
  applicationsSent: number;
  pendingInterviews: number;
  activeSelectionProcesses: number;
  offersReceived: number;
  activeAgents: number;
  lastSearchReceivedAt?: string | null;
}

export interface NamedCount { name: string; count: number; color?: string | null; }
export interface ActivityItem { occurredAt: string; type: string; description: string; relatedId?: string | null; }
export interface FunnelStage { stage: string; count: number; }
export interface TimelinePoint { date: string; offers: number; applications: number; }

export interface Me { id: string; email: string; firstName: string; lastName: string; timeZone: string; roles: string[]; }
export interface LoginResponse { accessToken: string; accessTokenExpiresAt: string; refreshToken: string; userId: string; email: string; fullName: string; }
export interface ImportHistoryItem {
  id: string; source: string; format: string; fileName?: string | null;
  recordsReceived: number; recordsCreated: number; recordsUpdated: number; recordsRejected: number; importedAt: string;
}

export interface ApplicationNote { id: string; applicationId: string; content: string; createdAt: string; updatedAt: string; }
export interface ImportPreviewDto {
  totalRecords: number; validRecords: number; invalidRecords: number;
  confirmedDuplicates: number; possibleDuplicates: number; items: ImportPreviewItem[];
}
export interface ImportPreviewItem {
  index: number; isValid: boolean; errors: string[];
  isConfirmedDuplicate: boolean; isPossibleDuplicate: boolean;
  data: Record<string, unknown>;
}
export interface ImportResultDto {
  success: boolean; recordsReceived: number; recordsCreated: number;
  recordsUpdated: number; recordsRejected: number; errors: string[];
}
