using FluentValidation;
using JobTracker.Application.Common;
using JobTracker.Domain.Enums;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Applications;
using JobTracker.Application.Features.Notes;
using JobTracker.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/applications")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class ApplicationsController(IMediator mediator, IValidator<CreateApplicationDto> createValidator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ApplicationDto>>> List(
        [FromQuery] ApplicationStatus? status, [FromQuery] Domain.Enums.Priority? priority,
        [FromQuery] bool? favoritesOnly, [FromQuery] bool noResponseOnly, [FromQuery] int noResponseDays = 10,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string sortBy = "updated_desc",
        CancellationToken ct = default)
        => Ok(await mediator.Send(new ListApplicationsQuery(status, priority, favoritesOnly,
            noResponseOnly, noResponseDays, page, pageSize, sortBy), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetApplicationQuery(id), ct));

    /// <summary>Crea el seguimiento de una oferta (máximo uno por usuario y oferta; ingresa como Nueva).</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateApplicationDto dto, CancellationToken ct)
    {
        var validation = await createValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid) throw new AppValidationException(validation.ToDictionary());
        var id = await mediator.Send(new CreateApplicationCommand(dto), ct);
        return CreatedAtAction(nameof(Get), new { id }, await mediator.Send(new GetApplicationQuery(id), ct));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateApplicationDto dto, CancellationToken ct)
    {
        await mediator.Send(new UpdateApplicationCommand(id, dto), ct);
        return Ok(new { success = true });
    }

    /// <summary>Cambia el estado y registra la transición en ApplicationHistory.</summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ChangeStatusDto dto, CancellationToken ct)
    {
        await mediator.Send(new ChangeApplicationStatusCommand(id, dto), ct);
        return Ok(new { success = true });
    }

    [HttpPatch("{id:guid}/favorite")]
    public async Task<IActionResult> Favorite(Guid id, [FromBody] Dictionary<string, bool> body, CancellationToken ct)
    {
        body.TryGetValue("favorite", out var favorite);
        await mediator.Send(new ToggleFavoriteCommand(id, favorite), ct);
        return Ok(new { favorite });
    }

    [HttpPatch("{id:guid}/priority")]
    public async Task<IActionResult> Priority(Guid id, [FromBody] Dictionary<string, int> body, CancellationToken ct)
    {
        if (!body.TryGetValue("priority", out var raw) || !Enum.IsDefined(typeof(Domain.Enums.Priority), raw))
            throw new AppValidationException(new Dictionary<string, string[]> { ["priority"] = ["Prioridad inválida."] });
        await mediator.Send(new SetPriorityCommand(id, (Domain.Enums.Priority)raw), ct);
        return Ok(new { priority = raw });
    }

    [HttpGet("{id:guid}/history")]
    public async Task<IActionResult> History(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetApplicationHistoryQuery(id), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteApplicationCommand(id), ct);
        return NoContent();
    }

    // ---------- Notes ----------

    [HttpGet("{id:guid}/notes")]
    public async Task<IActionResult> Notes(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new ListNotesQuery(id), ct));

    [HttpPost("{id:guid}/notes")]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] Dictionary<string, string> body, CancellationToken ct)
    {
        body.TryGetValue("content", out var content);
        var noteId = await mediator.Send(new CreateNoteCommand(id, content ?? string.Empty), ct);
        return StatusCode(201, new { id = noteId });
    }
}

[ApiController]
[Route("api/v1/notes")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class NotesController(IMediator mediator) : ControllerBase
{
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] Dictionary<string, string> body, CancellationToken ct)
    {
        body.TryGetValue("content", out var content);
        await mediator.Send(new UpdateNoteCommand(id, content ?? string.Empty), ct);
        return Ok(new { success = true });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteNoteCommand(id), ct);
        return NoContent();
    }
}
