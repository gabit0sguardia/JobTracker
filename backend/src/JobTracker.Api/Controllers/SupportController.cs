using FluentValidation;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Support;
using JobTracker.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/tags")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class TagsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await mediator.Send(new ListTagsQuery(), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Dictionary<string, string> body, CancellationToken ct)
    {
        body.TryGetValue("name", out var name);
        body.TryGetValue("color", out var color);
        var id = await mediator.Send(new CreateTagCommand(name ?? string.Empty, color), ct);
        return StatusCode(201, new { id });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteTagCommand(id), ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/technologies")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class TechnologiesController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await mediator.Send(new ListTechnologiesQuery(), ct));
}

[ApiController]
[Route("api/v1/reminders")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class RemindersController(IMediator mediator, IValidator<CreateReminderDto> validator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] bool? completed, CancellationToken ct)
        => Ok(await mediator.Send(new ListRemindersQuery(from, to, completed), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateReminderDto dto, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(dto, ct);
        if (!validation.IsValid) throw new AppValidationException(validation.ToDictionary());
        var id = await mediator.Send(new CreateReminderCommand(dto), ct);
        return StatusCode(201, new { id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateReminderBody body, CancellationToken ct)
    {
        await mediator.Send(new UpdateReminderCommand(id, body.Title ?? string.Empty, body.Description, body.DueAt), ct);
        return Ok(new { success = true });
    }

    [HttpPatch("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] Dictionary<string, bool> body, CancellationToken ct)
    {
        body.TryGetValue("completed", out var completed);
        await mediator.Send(new CompleteReminderCommand(id, completed), ct);
        return Ok(new { completed });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteReminderCommand(id), ct);
        return NoContent();
    }
}

public class UpdateReminderBody
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
}

[ApiController]
[Route("api/v1/config")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class ConfigController(IMediator mediator) : ControllerBase
{
    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken ct)
        => Ok(await mediator.Send(new GetPreferencesQuery(), ct));

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreferences([FromBody] UserPreferencesDto dto, CancellationToken ct)
    {
        await mediator.Send(new SetPreferencesCommand(dto.PreferencesJson), ct);
        return Ok(new { success = true });
    }
}

[ApiController]
[Route("api/v1/system")]
[EndpointAuth()] // público (version); health es AllowAnonymous en Program.cs
public class SystemController : ControllerBase
{
    /// <summary>Versión del sistema.</summary>
    [HttpGet("version")]
    [AllowAnonymous]
    public IActionResult Version() => Ok(new
    {
        name = "JobTracker AI",
        version = GetType().Assembly.GetName().Version?.ToString() ?? "1.0.0",
        api = "v1"
    });
}
