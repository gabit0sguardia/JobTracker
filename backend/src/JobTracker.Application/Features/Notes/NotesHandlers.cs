using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Interfaces;
using JobTracker.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Application.Features.Notes;

public record ListNotesQuery(Guid ApplicationId) : IRequest<List<ApplicationNoteDto>>;
public record CreateNoteCommand(Guid ApplicationId, string Content) : IRequest<Guid>;
public record UpdateNoteCommand(Guid NoteId, string Content) : IRequest<bool>;
public record DeleteNoteCommand(Guid NoteId) : IRequest<bool>;

public class ListNotesHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<ListNotesQuery, List<ApplicationNoteDto>>
{
    public async Task<List<ApplicationNoteDto>> Handle(ListNotesQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var owns = await db.Applications.AnyAsync(a => a.Id == request.ApplicationId && a.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Postulación", request.ApplicationId);
        return await db.ApplicationNotes.AsNoTracking()
            .Where(n => n.ApplicationId == request.ApplicationId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new ApplicationNoteDto
            {
                Id = n.Id, ApplicationId = n.ApplicationId, Content = n.Content,
                CreatedAt = n.CreatedAt, UpdatedAt = n.UpdatedAt
            })
            .ToListAsync(ct);
    }
}

public class CreateNoteHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<CreateNoteCommand, Guid>
{
    public async Task<Guid> Handle(CreateNoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new AppValidationException(new Dictionary<string, string[]> { ["content"] = ["El contenido es obligatorio."] });
        var owns = await db.Applications.AnyAsync(a => a.Id == request.ApplicationId && a.UserId == userId, ct);
        if (!owns) throw new NotFoundException("Postulación", request.ApplicationId);
        var note = new ApplicationNote { ApplicationId = request.ApplicationId, UserId = userId, Content = request.Content.Trim() };
        db.ApplicationNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return note.Id;
    }
}

public class UpdateNoteHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<UpdateNoteCommand, bool>
{
    public async Task<bool> Handle(UpdateNoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var note = await db.ApplicationNotes.FirstOrDefaultAsync(n => n.Id == request.NoteId && n.UserId == userId, ct)
            ?? throw new NotFoundException("Nota", request.NoteId);
        if (string.IsNullOrWhiteSpace(request.Content))
            throw new AppValidationException(new Dictionary<string, string[]> { ["content"] = ["El contenido es obligatorio."] });
        note.Content = request.Content.Trim();
        note.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}

public class DeleteNoteHandler(IApplicationDbContext db, ICurrentUserService currentUser)
    : IRequestHandler<DeleteNoteCommand, bool>
{
    public async Task<bool> Handle(DeleteNoteCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId ?? throw new UnauthorizedAccessException("No autenticado.");
        var note = await db.ApplicationNotes.FirstOrDefaultAsync(n => n.Id == request.NoteId && n.UserId == userId, ct)
            ?? throw new NotFoundException("Nota", request.NoteId);
        db.ApplicationNotes.Remove(note);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
