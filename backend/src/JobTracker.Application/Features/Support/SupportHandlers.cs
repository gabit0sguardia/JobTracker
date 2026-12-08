using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Application.Features.Support;

// ======================= Tags =======================

public record ListTagsQuery : IRequest<List<TagDto>>;
public record CreateTagCommand(string Name, string? Color) : IRequest<Guid>;
public record DeleteTagCommand(Guid Id) : IRequest<bool>;

public class ListTagsHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListTagsQuery, List<TagDto>>
{
    public async Task<List<TagDto>> Handle(ListTagsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        return await db.Tags.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.Name)
            .Select(t => new TagDto { Id = t.Id, Name = t.Name, Color = t.Color })
            .ToListAsync(ct);
    }
}

public class CreateTagHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateTagCommand, Guid>
{
    public async Task<Guid> Handle(CreateTagCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new AppValidationException(new Dictionary<string, string[]> { ["name"] = ["El nombre es obligatorio."] });
        var tag = new Tag { UserId = userId, Name = request.Name.Trim(), Color = string.IsNullOrWhiteSpace(request.Color) ? "#64748b" : request.Color };
        db.Tags.Add(tag);
        await db.SaveChangesAsync(ct);
        return tag.Id;
    }
}

public class DeleteTagHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteTagCommand, bool>
{
    public async Task<bool> Handle(DeleteTagCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var tag = await db.Tags.FirstOrDefaultAsync(t => t.Id == request.Id && t.UserId == userId, ct)
            ?? throw new NotFoundException("Etiqueta", request.Id);
        var links = await db.JobOfferTags.Where(x => x.TagId == tag.Id).ToListAsync(ct);
        db.JobOfferTags.RemoveRange(links);
        db.Tags.Remove(tag);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

// ======================= Technologies =======================

public record ListTechnologiesQuery : IRequest<List<TechnologyDto>>;

public class ListTechnologiesHandler(IApplicationDbContext db)
    : IRequestHandler<ListTechnologiesQuery, List<TechnologyDto>>
{
    public async Task<List<TechnologyDto>> Handle(ListTechnologiesQuery request, CancellationToken ct)
    {
        return await db.Technologies.AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TechnologyDto { Id = t.Id, Name = t.Name, Category = t.Category, IsActive = t.IsActive })
            .ToListAsync(ct);
    }
}

// ======================= Reminders =======================

public record ListRemindersQuery(DateTime? From, DateTime? To, bool? Completed) : IRequest<List<ReminderDto>>;
public record CreateReminderCommand(CreateReminderDto Dto) : IRequest<Guid>;
public record UpdateReminderCommand(Guid Id, string Title, string? Description, DateTime DueAt) : IRequest<bool>;
public record CompleteReminderCommand(Guid Id, bool Completed) : IRequest<bool>;
public record DeleteReminderCommand(Guid Id) : IRequest<bool>;

public class ListRemindersHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListRemindersQuery, List<ReminderDto>>
{
    public async Task<List<ReminderDto>> Handle(ListRemindersQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var query = db.Reminders.AsNoTracking().Include(r => r.Application).ThenInclude(a => a!.JobOffer)
            .Where(r => r.UserId == userId);
        if (request.From is not null) query = query.Where(r => r.DueAt >= request.From);
        if (request.To is not null) query = query.Where(r => r.DueAt <= request.To);
        if (request.Completed is not null) query = query.Where(r => r.IsCompleted == request.Completed);
        return await query.OrderBy(r => r.DueAt)
            .Select(r => new ReminderDto
            {
                Id = r.Id, ApplicationId = r.ApplicationId,
                ApplicationTitle = r.Application.JobOffer.Title + " — " + r.Application.JobOffer.Company,
                Title = r.Title, Description = r.Description, DueAt = r.DueAt,
                IsCompleted = r.IsCompleted, CompletedAt = r.CompletedAt
            })
            .ToListAsync(ct);
    }
}

public class CreateReminderHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateReminderCommand, Guid>
{
    public async Task<Guid> Handle(CreateReminderCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        if (string.IsNullOrWhiteSpace(request.Dto.Title))
            throw new AppValidationException(new Dictionary<string, string[]> { ["title"] = ["El título es obligatorio."] });
        var owns = await db.Applications.AnyAsync(a => a.Id == request.Dto.ApplicationId && a.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Postulación", request.Dto.ApplicationId);
        var reminder = new Reminder
        {
            UserId = userId,
            ApplicationId = request.Dto.ApplicationId,
            Title = request.Dto.Title.Trim(),
            Description = request.Dto.Description,
            DueAt = request.Dto.DueAt,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Reminders.Add(reminder);
        await db.SaveChangesAsync(ct);
        return reminder.Id;
    }
}

public class UpdateReminderHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateReminderCommand, bool>
{
    public async Task<bool> Handle(UpdateReminderCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var reminder = await db.Reminders.FirstOrDefaultAsync(r => r.Id == request.Id && r.UserId == userId, ct)
            ?? throw new NotFoundException("Recordatorio", request.Id);
        reminder.Title = request.Title.Trim();
        reminder.Description = request.Description;
        reminder.DueAt = request.DueAt;
        reminder.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class CompleteReminderHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CompleteReminderCommand, bool>
{
    public async Task<bool> Handle(CompleteReminderCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var reminder = await db.Reminders.FirstOrDefaultAsync(r => r.Id == request.Id && r.UserId == userId, ct)
            ?? throw new NotFoundException("Recordatorio", request.Id);
        reminder.IsCompleted = request.Completed;
        reminder.CompletedAt = request.Completed ? DateTime.UtcNow : null;
        reminder.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class DeleteReminderHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteReminderCommand, bool>
{
    public async Task<bool> Handle(DeleteReminderCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var reminder = await db.Reminders.FirstOrDefaultAsync(r => r.Id == request.Id && r.UserId == userId, ct)
            ?? throw new NotFoundException("Recordatorio", request.Id);
        db.Reminders.Remove(reminder);
        await db.SaveChangesAsync(ct);
        return true;
    }
}

// ======================= User preferences =======================

public record GetPreferencesQuery : IRequest<UserPreferencesDto>;
public record SetPreferencesCommand(string PreferencesJson) : IRequest<bool>;

public class GetPreferencesHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<GetPreferencesQuery, UserPreferencesDto>
{
    public async Task<UserPreferencesDto> Handle(GetPreferencesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var prefs = await db.UserPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        return new UserPreferencesDto { PreferencesJson = prefs?.PreferencesJson ?? "{}" };
    }
}

public class SetPreferencesHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<SetPreferencesCommand, bool>
{
    public async Task<bool> Handle(SetPreferencesCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var prefs = await db.UserPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new UserPreference { UserId = userId, PreferencesJson = request.PreferencesJson, UpdatedAt = DateTime.UtcNow };
            db.UserPreferences.Add(prefs);
        }
        else
        {
            prefs.PreferencesJson = request.PreferencesJson;
            prefs.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
}
