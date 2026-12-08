using FluentValidation;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Api.Auth;
using JobTracker.Application.Features.Agents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/agents")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class AgentsController(IMediator mediator, IValidator<CreateAgentDto> validator) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await mediator.Send(new ListAgentsQuery(), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetAgentQuery(id), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAgentDto dto, CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(dto, ct);
        if (!validation.IsValid) throw new AppValidationException(validation.ToDictionary());
        var id = await mediator.Send(new CreateAgentCommand(dto), ct);
        return StatusCode(201, new { id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] CreateAgentDto dto, CancellationToken ct)
    {
        await mediator.Send(new UpdateAgentCommand(id, dto), ct);
        return Ok(new { success = true });
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> Status(Guid id, [FromBody] Dictionary<string, bool> body, CancellationToken ct)
    {
        body.TryGetValue("isActive", out var isActive);
        await mediator.Send(new SetAgentStatusCommand(id, isActive), ct);
        return Ok(new { isActive });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        try
        {
            await mediator.Send(new DeleteAgentCommand(id), ct);
            return NoContent();
        }
        catch (BusinessRuleException ex)
        {
            // Deactivated instead of deleted; still a handled outcome.
            return Ok(new { deactivated = true, message = ex.Message });
        }
    }

    // ---------- API Keys ----------

    [HttpGet("{id:guid}/api-keys")]
    public async Task<IActionResult> ApiKeys(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new ListApiKeysQuery(id), ct));

    /// <summary>Crea una API Key. La clave completa se devuelve una única vez.</summary>
    [HttpPost("{id:guid}/api-keys")]
    public async Task<IActionResult> CreateApiKey(Guid id, [FromBody] CreateApiKeyDto dto,
        [FromServices] IValidator<CreateApiKeyDto> keyValidator, CancellationToken ct)
    {
        var validation = await keyValidator.ValidateAsync(dto, ct);
        if (!validation.IsValid) throw new AppValidationException(validation.ToDictionary());
        var created = await mediator.Send(new CreateApiKeyCommand(id, dto), ct);
        return StatusCode(201, created);
    }
}

[ApiController]
[Route("api/v1/api-keys")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class ApiKeysController(IMediator mediator) : ControllerBase
{
    /// <summary>Revoca una API Key.</summary>
    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        await mediator.Send(new RevokeApiKeyCommand(id), ct);
        return Ok(new { revoked = true });
    }

    /// <summary>Renueva una API Key: revoca la anterior y genera una nueva clave.</summary>
    [HttpPost("{id:guid}/rotate")]
    public async Task<IActionResult> Rotate(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new RotateApiKeyCommand(id), ct));
}

[ApiController]
[Route("api/v1/search-executions")]
[EndpointAuth("Bearer", "ApiKey")]
public class SearchExecutionsController(IMediator mediator) : ControllerBase
{
    /// <summary>Listado de ejecuciones. Solo usuarios JWT.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<ActionResult<PagedResult<SearchExecutionDto>>> List(
        [FromQuery] Guid? agentId, [FromQuery] Domain.Enums.SearchExecutionStatus? status,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
        => Ok(await mediator.Send(new ListSearchExecutionsQuery(agentId, status, from, to, page, pageSize), ct));

    /// <summary>Detalle de una ejecución. Solo usuarios JWT.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetSearchExecutionQuery(id), ct));

    /// <summary>
    /// Registro de una ejecución de búsqueda por parte de un agente (X-API-Key, permiso ManageExecutions).
    /// El estado informado por el agente se conserva tal cual (una búsqueda fallida con cero ofertas queda como Failed).
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.AgentExecution, AuthenticationSchemes = "ApiKey")]
    [EndpointAuth("ApiKey")]
    public async Task<IActionResult> Register([FromBody] ExecutionRegisterDto dto, CancellationToken ct)
    {
        var id = await mediator.Send(new CreateExecutionCommand(dto), ct);
        return StatusCode(201, new { id, executionId = id });
    }

    /// <summary>Actualización de una ejecución propia del agente (X-API-Key, permiso ManageExecutions).</summary>
    [HttpPatch("{id:guid}")]
    [Authorize(Policy = Policies.AgentExecution, AuthenticationSchemes = "ApiKey")]
    [EndpointAuth("ApiKey")]
    public async Task<IActionResult> Update(Guid id, [FromBody] ExecutionRegisterDto dto, CancellationToken ct)
    {
        await mediator.Send(new UpdateExecutionCommand(id, dto), ct);
        return Ok(new { success = true });
    }
}
