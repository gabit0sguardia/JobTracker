using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Application.Features.Dashboard;

public record DashboardSummaryQuery : IRequest<DashboardSummaryDto>;

public class DashboardSummaryHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DashboardSummaryQuery, DashboardSummaryDto>
{
    public async Task<DashboardSummaryDto> Handle(DashboardSummaryQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var now = DateTime.UtcNow;
        var today = now.Date;

        var offers = db.JobOffers.AsNoTracking().Where(j => j.UserId == userId && !j.IsArchived);
        var apps = db.Applications.AsNoTracking().Where(a => a.UserId == userId);
        var executions = db.SearchExecutions.AsNoTracking().Where(e => e.UserId == userId);
        var agents = db.AiAgents.AsNoTracking().Where(a => a.UserId == userId && a.IsActive);

        var result = new DashboardSummaryDto
        {
            TotalOffers = await offers.CountAsync(ct),
            OffersToday = await offers.CountAsync(j => j.FirstDiscoveredAt >= today, ct),
            OffersLast24h = await offers.CountAsync(j => j.FirstDiscoveredAt >= now.AddHours(-24), ct),
            OffersLast7d = await offers.CountAsync(j => j.FirstDiscoveredAt >= today.AddDays(-7), ct),
            OffersPendingReview = await offers.CountAsync(j => !apps.Any(a => a.JobOfferId == j.Id), ct),
            OffersVerified = await offers.CountAsync(j => j.VerificationStatus == VerificationStatus.VerifiedActive, ct),
            OffersPendingVerification = await offers.CountAsync(j => j.VerificationStatus == VerificationStatus.PendingVerification, ct),
            FavoriteOffers = await apps.CountAsync(a => a.IsFavorite, ct),
            ApplicationsSent = await apps.CountAsync(a => a.AppliedAt != null, ct),
            PendingInterviews = await apps.CountAsync(a => a.InterviewAt != null && a.InterviewAt > now, ct),
            ActiveSelectionProcesses = await apps.CountAsync(a =>
                (a.Status != ApplicationStatus.Rejected && a.Status != ApplicationStatus.Discarded &&
                    a.Status != ApplicationStatus.Hired && a.Status != ApplicationStatus.Expired &&
                    a.Status != ApplicationStatus.Withdrawn && a.Status != ApplicationStatus.NoResponse)
                && a.AppliedAt != null, ct),
            OffersReceived = await executions.SumAsync(e => e.OffersReceived, ct),
            ActiveAgents = await agents.CountAsync(ct),
            LastSearchReceivedAt = await executions.MaxAsync(e => (DateTime?)e.StartedAt, ct)
        };
        return result;
    }
}

public record DashboardTimeSeriesQuery(DateTime From, DateTime To) : IRequest<List<TimelinePointDto>>;

public class DashboardTimeSeriesHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DashboardTimeSeriesQuery, List<TimelinePointDto>>
{
    public async Task<List<TimelinePointDto>> Handle(DashboardTimeSeriesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offersByDay = await db.JobOffers.AsNoTracking()
            .Where(j => j.UserId == userId && j.FirstDiscoveredAt >= request.From && j.FirstDiscoveredAt <= request.To)
            .GroupBy(j => j.FirstDiscoveredAt.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, ct);
        var appsByDay = await db.Applications.AsNoTracking()
            .Where(a => a.UserId == userId && a.AppliedAt != null && a.AppliedAt >= request.From && a.AppliedAt <= request.To)
            .GroupBy(a => a.AppliedAt!.Value.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, ct);

        var points = new List<TimelinePointDto>();
        for (var day = request.From.Date; day <= request.To.Date; day = day.AddDays(1))
            points.Add(new TimelinePointDto
            {
                Date = day,
                Offers = offersByDay.GetValueOrDefault(day),
                Applications = appsByDay.GetValueOrDefault(day)
            });
        return points;
    }
}

public record DashboardBreakdownQuery(string Type, DateTime From, DateTime To) : IRequest<List<NamedCountDto>>;

public class DashboardBreakdownHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DashboardBreakdownQuery, List<NamedCountDto>>
{
    public async Task<List<NamedCountDto>> Handle(DashboardBreakdownQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var query = db.JobOffers.AsNoTracking().Where(j => j.UserId == userId && !j.IsArchived);
        if (request.From != default) query = query.Where(j => j.FirstDiscoveredAt >= request.From);
        if (request.To != default) query = query.Where(j => j.FirstDiscoveredAt <= request.To);

        return request.Type switch
        {
            "technology" => (await query
                .SelectMany(j => j.Technologies.Select(t => t.Technology.Name))
                .GroupBy(n => n).Select(g => new { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(15).ToListAsync(ct))
                .Select(x => new NamedCountDto { Name = x.Name, Count = x.Count }).ToList(),
            "seniority" => await query.GroupBy(j => j.Seniority)
                .Select(g => new NamedCountDto { Name = g.Key.ToString(), Count = g.Count() }).ToListAsync(ct),
            "workmode" => await query.GroupBy(j => j.WorkMode)
                .Select(g => new NamedCountDto { Name = g.Key.ToString(), Count = g.Count() }).ToListAsync(ct),
            "company" => (await query.GroupBy(j => j.Company)
                .Select(g => new { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).Take(15).ToListAsync(ct))
                .Select(x => new NamedCountDto { Name = x.Name, Count = x.Count }).ToList(),
            "portal" => await query.GroupBy(j => j.Portal)
                .Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ToListAsync(ct),
            "status" => await db.Applications.AsNoTracking().Where(a => a.UserId == userId)
                .GroupBy(a => a.Status)
                .Select(g => new NamedCountDto { Name = g.Key.ToString(), Count = g.Count() }).ToListAsync(ct),
            "agent" => await db.JobOfferSources.AsNoTracking()
                .Where(s => s.JobOffer.UserId == userId && s.JobOffer.FirstDiscoveredAt >= request.From && s.JobOffer.FirstDiscoveredAt <= request.To)
                .GroupBy(s => s.AiAgent.Name)
                .Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count).ToListAsync(ct),
            _ => throw new BusinessRuleException($"Desglose desconocido: {request.Type}")
        };
    }
}

public record DashboardFunnelQuery : IRequest<List<FunnelStageDto>>;

public class DashboardFunnelHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DashboardFunnelQuery, List<FunnelStageDto>>
{
    public async Task<List<FunnelStageDto>> Handle(DashboardFunnelQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var statuses = new[]
        {
            (ApplicationStatus.Interested, "Interés"),
            (ApplicationStatus.Applied, "Postuladas"),
            (ApplicationStatus.Contacted, "Contactado"),
            (ApplicationStatus.HrInterview, "Entrevista RRHH"),
            (ApplicationStatus.TechnicalInterview, "Entrevista técnica"),
            (ApplicationStatus.TechnicalAssessment, "Prueba técnica"),
            (ApplicationStatus.OfferReceived, "Oferta recibida"),
            (ApplicationStatus.Hired, "Contratado")
        };
        var counts = await db.Applications.AsNoTracking()
            .Where(a => a.UserId == userId)
            .GroupBy(a => a.Status)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
        return statuses.Select(s => new FunnelStageDto { Stage = s.Item2, Count = counts.GetValueOrDefault(s.Item1) }).ToList();
    }
}

public record DashboardActivityQuery(int Count) : IRequest<List<ActivityItemDto>>;

public class DashboardActivityHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DashboardActivityQuery, List<ActivityItemDto>>
{
    public async Task<List<ActivityItemDto>> Handle(DashboardActivityQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var take = Math.Clamp(request.Count, 1, 100);

        var offers = await db.JobOffers.AsNoTracking()
            .Where(j => j.UserId == userId)
            .OrderByDescending(j => j.FirstDiscoveredAt).Take(take)
            .Select(j => new ActivityItemDto
            {
                OccurredAt = j.FirstDiscoveredAt, Type = "OfferReceived",
                Description = $"Oferta recibida: {j.Title} — {j.Company}", RelatedId = j.Id
            }).ToListAsync(ct);

        var statusChanges = await db.ApplicationHistories.AsNoTracking()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.ChangedAt).Take(take)
            .Select(h => new ActivityItemDto
            {
                OccurredAt = h.ChangedAt, Type = "StatusChange",
                Description = $"Estado de postulación: {h.PreviousStatus} → {h.NewStatus}", RelatedId = h.ApplicationId
            }).ToListAsync(ct);

        var searches = await db.SearchExecutions.AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.StartedAt).Take(take)
            .Select(e => new ActivityItemDto
            {
                OccurredAt = e.StartedAt,
                Type = e.Status == SearchExecutionStatus.Failed ? "SearchFailed" : "SearchCompleted",
                Description = $"Búsqueda {e.Status}: {e.AiAgent.Name} — {e.OffersReceived} recibidas, {e.OffersCreated} nuevas",
                RelatedId = e.Id
            }).ToListAsync(ct);

        var interviews = await db.Applications.AsNoTracking()
            .Where(a => a.UserId == userId && a.InterviewAt != null)
            .OrderByDescending(a => a.InterviewAt).Take(take)
            .Select(a => new ActivityItemDto
            {
                OccurredAt = a.InterviewAt!.Value, Type = "Interview",
                Description = $"Entrevista: {a.JobOffer.Title} — {a.JobOffer.Company}", RelatedId = a.Id
            }).ToListAsync(ct);

        var reminders = await db.Reminders.AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.DueAt).Take(take)
            .Select(r => new ActivityItemDto
            {
                OccurredAt = r.DueAt, Type = "Reminder",
                Description = $"Recordatorio: {r.Title}", RelatedId = r.ApplicationId
            }).ToListAsync(ct);

        return offers.Concat(statusChanges).Concat(searches).Concat(interviews).Concat(reminders)
            .OrderByDescending(a => a.OccurredAt).Take(take).ToList();
    }
}
