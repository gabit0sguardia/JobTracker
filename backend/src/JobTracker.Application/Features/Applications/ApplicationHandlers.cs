using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using JobTracker.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using AppEntity = JobTracker.Domain.Entities.Application;
using System.Security.Cryptography;

namespace JobTracker.Application.Features.Applications;

public record ListApplicationsQuery(ApplicationStatus? Status, Domain.Enums.Priority? Priority, bool? FavoritesOnly,
    bool NoResponseOnly, int NoResponseDays, int Page, int PageSize, string SortBy) : IRequest<PagedResult<ApplicationDto>>;

public class ListApplicationsHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListApplicationsQuery, PagedResult<ApplicationDto>>
{
    public async Task<PagedResult<ApplicationDto>> Handle(ListApplicationsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var query = db.Applications.AsNoTracking()
            .Include(a => a.JobOffer)
            .Where(a => a.UserId == userId);

        if (request.Status is not null) query = query.Where(a => a.Status == request.Status);
        if (request.Priority is not null) query = query.Where(a => a.Priority == request.Priority);
        if (request.FavoritesOnly == true) query = query.Where(a => a.IsFavorite);
        if (request.NoResponseOnly)
        {
            var cutoff = DateTime.UtcNow.AddDays(-request.NoResponseDays);
            query = query.Where(a =>
                a.AppliedAt != null && a.AppliedAt < cutoff &&
                a.Status != ApplicationStatus.Rejected && a.Status != ApplicationStatus.Discarded &&
                    a.Status != ApplicationStatus.Hired && a.Status != ApplicationStatus.Expired &&
                    a.Status != ApplicationStatus.Withdrawn && a.Status != ApplicationStatus.NoResponse &&
                    a.Status != ApplicationStatus.OfferReceived);
        }

        var totalCount = await query.CountAsync(ct);
        query = request.SortBy switch
        {
            "status" => query.OrderBy(a => a.Status).ThenByDescending(a => a.UpdatedAt),
            "priority" => query.OrderByDescending(a => a.Priority).ThenByDescending(a => a.UpdatedAt),
            "interview" => query.OrderBy(a => a.InterviewAt),
            _ => query.OrderByDescending(a => a.UpdatedAt)
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new ApplicationDto
            {
                Id = a.Id,
                JobOfferId = a.JobOfferId,
                JobOfferTitle = a.JobOffer.Title,
                Company = a.JobOffer.Company,
                ApplicationUrl = a.JobOffer.ApplicationUrl,
                Status = a.Status,
                Priority = a.Priority,
                IsFavorite = a.IsFavorite,
                AppliedAt = a.AppliedAt,
                ContactedAt = a.ContactedAt,
                InterviewAt = a.InterviewAt,
                FollowUpAt = a.FollowUpAt,
                ClosedAt = a.ClosedAt,
                ExpectedSalary = a.ExpectedSalary,
                SalaryCurrency = a.SalaryCurrency,
                Notes = a.Notes,
                RejectionReason = a.RejectionReason,
                CreatedAt = a.CreatedAt,
                UpdatedAt = a.UpdatedAt
            })
            .ToListAsync(ct);

        return new PagedResult<ApplicationDto> { Items = items, Page = page, PageSize = pageSize, TotalCount = totalCount };
    }
}

public record GetApplicationQuery(Guid Id) : IRequest<ApplicationDto>;

public class GetApplicationHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetApplicationQuery, ApplicationDto>
{
    public async Task<ApplicationDto> Handle(GetApplicationQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var a = await db.Applications.AsNoTracking()
            .Include(x => x.JobOffer)
            .FirstOrDefaultAsync(x => x.Id == request.Id && x.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        return new ApplicationDto
        {
            Id = a.Id, JobOfferId = a.JobOfferId, JobOfferTitle = a.JobOffer.Title, Company = a.JobOffer.Company,
            ApplicationUrl = a.JobOffer.ApplicationUrl, Status = a.Status, Priority = a.Priority,
            IsFavorite = a.IsFavorite, AppliedAt = a.AppliedAt, ContactedAt = a.ContactedAt, InterviewAt = a.InterviewAt,
            FollowUpAt = a.FollowUpAt, ClosedAt = a.ClosedAt, ExpectedSalary = a.ExpectedSalary,
            SalaryCurrency = a.SalaryCurrency, Notes = a.Notes, RejectionReason = a.RejectionReason,
            CreatedAt = a.CreatedAt, UpdatedAt = a.UpdatedAt
        };
    }
}

public record CreateApplicationCommand(CreateApplicationDto Dto) : IRequest<Guid>;

public class CreateApplicationHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateApplicationCommand, Guid>
{
    public async Task<Guid> Handle(CreateApplicationCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var offerExists = await db.JobOffers.AnyAsync(j => j.Id == request.Dto.JobOfferId && j.UserId == userId, ct);
        if (!offerExists) throw new NotFoundException("Oferta laboral", request.Dto.JobOfferId);

        var exists = await db.Applications.AnyAsync(a => a.JobOfferId == request.Dto.JobOfferId && a.UserId == userId, ct);
        if (exists) throw new ConflictException("Ya existe un seguimiento para esta oferta. Máximo un seguimiento por oferta.");

        var app = new AppEntity
        {
            UserId = userId,
            JobOfferId = request.Dto.JobOfferId,
            Status = ApplicationStatus.New,
            Priority = request.Dto.Priority,
            Notes = request.Dto.Notes,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Applications.Add(app);
        db.ApplicationHistories.Add(new ApplicationHistory
        {
            UserId = userId,
            ApplicationId = app.Id,
            PreviousStatus = null,
            NewStatus = ApplicationStatus.New,
            Notes = "Seguimiento creado.",
            ChangedAt = DateTime.UtcNow,
            ChangedByUserId = userId
        });
        await db.SaveChangesAsync(ct);
        return app.Id;
    }
}

public record UpdateApplicationCommand(Guid Id, UpdateApplicationDto Dto) : IRequest<bool>;

public class UpdateApplicationHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateApplicationCommand, bool>
{
    public async Task<bool> Handle(UpdateApplicationCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var app = await db.Applications.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        var d = request.Dto;
        app.AppliedAt = d.AppliedAt;
        app.ContactedAt = d.ContactedAt;
        app.InterviewAt = d.InterviewAt;
        app.FollowUpAt = d.FollowUpAt;
        app.ClosedAt = d.ClosedAt;
        app.ExpectedSalary = d.ExpectedSalary;
        app.SalaryCurrency = d.SalaryCurrency;
        app.Notes = d.Notes;
        app.RejectionReason = d.RejectionReason;
        app.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public record ChangeApplicationStatusCommand(Guid Id, ChangeStatusDto Dto) : IRequest<bool>;

public class ChangeApplicationStatusHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ChangeApplicationStatusCommand, bool>
{
    public async Task<bool> Handle(ChangeApplicationStatusCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var app = await db.Applications.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        if (app.Status == request.Dto.Status) return true;

        var previous = app.Status;
        app.Status = request.Dto.Status;
        app.UpdatedAt = DateTime.UtcNow;
        if (request.Dto.Status == ApplicationStatus.Applied && app.AppliedAt is null)
            app.AppliedAt = DateTime.UtcNow;
        if (request.Dto.Status == ApplicationStatus.Contacted && app.ContactedAt is null)
            app.ContactedAt = DateTime.UtcNow;
        if (request.Dto.Status is ApplicationStatus.Hired or ApplicationStatus.Rejected or ApplicationStatus.Discarded
            or ApplicationStatus.Withdrawn or ApplicationStatus.Expired)
            app.ClosedAt ??= DateTime.UtcNow;

        db.ApplicationHistories.Add(new ApplicationHistory
        {
            UserId = userId,
            ApplicationId = app.Id,
            PreviousStatus = previous,
            NewStatus = request.Dto.Status,
            Notes = request.Dto.Notes,
            ChangedAt = DateTime.UtcNow,
            ChangedByUserId = userId
        });
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public record ToggleFavoriteCommand(Guid Id, bool Favorite) : IRequest<bool>;
public record SetPriorityCommand(Guid Id, Domain.Enums.Priority Priority) : IRequest<bool>;

public class ToggleFavoriteHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ToggleFavoriteCommand, bool>
{
    public async Task<bool> Handle(ToggleFavoriteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var app = await db.Applications.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        app.IsFavorite = request.Favorite;
        app.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class SetPriorityHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<SetPriorityCommand, bool>
{
    public async Task<bool> Handle(SetPriorityCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var app = await db.Applications.FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        app.Priority = request.Priority;
        app.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public record GetApplicationHistoryQuery(Guid Id) : IRequest<List<ApplicationHistoryDto>>;

public class GetApplicationHistoryHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetApplicationHistoryQuery, List<ApplicationHistoryDto>>
{
    public async Task<List<ApplicationHistoryDto>> Handle(GetApplicationHistoryQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var owns = await db.Applications.AnyAsync(a => a.Id == request.Id && a.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Postulación", request.Id);
        return await db.ApplicationHistories.AsNoTracking()
            .Where(h => h.ApplicationId == request.Id)
            .OrderBy(h => h.ChangedAt)
            .Select(h => new ApplicationHistoryDto
            {
                Id = h.Id, PreviousStatus = h.PreviousStatus, NewStatus = h.NewStatus,
                Notes = h.Notes, ChangedAt = h.ChangedAt
            })
            .ToListAsync(ct);
    }
}

public record DeleteApplicationCommand(Guid Id) : IRequest<bool>;

public class DeleteApplicationHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteApplicationCommand, bool>
{
    public async Task<bool> Handle(DeleteApplicationCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var app = await db.Applications
            .Include(a => a.History)
            .Include(a => a.NotesList)
            .Include(a => a.Reminders)
            .FirstOrDefaultAsync(a => a.Id == request.Id && a.UserId == userId, ct)
            ?? throw new NotFoundException("Postulación", request.Id);
        db.ApplicationHistories.RemoveRange(app.History);
        db.ApplicationNotes.RemoveRange(app.NotesList);
        db.Reminders.RemoveRange(app.Reminders);
        db.Applications.Remove(app);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
