using FluentValidation;
using JobTracker.Api.Auth;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.JobOffers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/job-offers")]
[EndpointAuth("Bearer", "ApiKey")] // mezcla de endpoints: se ajusta por acción
public class JobOffersController(IMediator mediator) : ControllerBase
{
    /// <summary>Listado de ofertas con filtros combinables, ordenamiento y paginación (server-side). Solo usuarios JWT; los agentes no pueden consultar el listado.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<ActionResult<PagedResult<JobOfferDto>>> List([FromQuery] JobOfferFilter filter, CancellationToken ct)
        => Ok(await mediator.Send(new ListJobOffersQuery(filter), ct));

    /// <summary>Detalle completo de una oferta. Solo usuarios JWT.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<ActionResult<JobOfferDto>> Get(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetJobOfferQuery(id), ct));

    /// <summary>
    /// Recepción de una oferta individual. Usuario JWT (carga manual) o agente con permiso SubmitOffers/SubmitBatch.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = Policies.OfferSubmit, AuthenticationSchemes = "Bearer,ApiKey")]
    [EndpointAuth("Bearer", "ApiKey")]
    public async Task<IActionResult> CreateSingle([FromBody] JobOfferSubmissionDto submission, CancellationToken ct)
    {
        // When an agent submits a single offer, run the full agent pipeline (source registration + execution record).
        var isAgent = User.HasClaim(c => c.Type == "agentId");
        if (isAgent)
        {
            var batch = new BatchRequestDto
            {
                Offers = [submission],
                OffersFound = 1,
                ExecutionStatus = "Completed"
            };
            var batchResult = await mediator.Send(new ReceiveBatchCommand(batch), ct);
            return StatusCode(batchResult.Rejected == batchResult.Received && batchResult.Received > 0 ? 422 : 201, batchResult);
        }
        var id = await mediator.Send(new CreateJobOfferCommand(submission), ct);
        var dto = await mediator.Send(new GetJobOfferQuery(id), ct);
        return CreatedAtAction(nameof(Get), new { id }, dto);
    }

    /// <summary>
    /// Endpoint principal para agentes externos: recepción masiva de ofertas.
    /// Headers: Content-Type: application/json, X-API-Key (permiso SubmitBatch o SubmitOffers), Idempotency-Key (opcional).
    /// Procesa lotes parcialmente válidos; cada ítem informa su resultado individual.
    /// </summary>
    [HttpPost("batch")]
    [Authorize(Policy = Policies.AgentBatch, AuthenticationSchemes = "ApiKey")]
    [EndpointAuth("ApiKey")]
    public async Task<ActionResult<BatchResponseDto>> ReceiveBatch(
        [FromBody] BatchRequestDto request,
        [FromServices] IValidator<BatchRequestDto> validator,
        CancellationToken ct)
    {
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            var errors = validation.ToDictionary();
            return BadRequest(new BatchResponseDto
            {
                Success = false,
                Received = request.Offers.Count,
                Errors = errors.SelectMany(kv => kv.Value).ToList()
            });
        }
        var result = await mediator.Send(new ReceiveBatchCommand(request), ct);
        return Ok(result);
    }

    /// <summary>Detección de duplicados (respuesta limitada; usuario JWT o agente con permiso CheckDuplicates).</summary>
    [HttpPost("check-duplicate")]
    [Authorize(Policy = Policies.DuplicateCheck, AuthenticationSchemes = "Bearer,ApiKey")]
    [EndpointAuth("Bearer", "ApiKey")]
    public async Task<IActionResult> CheckDuplicate([FromBody] JobOfferSubmissionDto submission, CancellationToken ct)
        => Ok(await mediator.Send(new CheckDuplicateQuery(submission), ct));

    /// <summary>Actualización manual de una oferta. Solo usuarios JWT.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Update(Guid id, [FromBody] JobOfferSubmissionDto submission, CancellationToken ct)
    {
        await mediator.Send(new UpdateJobOfferCommand(id, submission), ct);
        return Ok(new { success = true });
    }

    /// <summary>Eliminación controlada. Solo usuarios JWT; los agentes no pueden eliminar ofertas.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await mediator.Send(new DeleteJobOfferCommand(id), ct);
        return NoContent();
    }

    /// <summary>Archivado de una oferta. Solo usuarios JWT.</summary>
    [HttpPatch("{id:guid}/archive")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Archive(Guid id, CancellationToken ct)
    {
        await mediator.Send(new ArchiveJobOfferCommand(id), ct);
        return Ok(new { archived = true });
    }

    /// <summary>Restauración de una oferta archivada. Solo usuarios JWT.</summary>
    [HttpPatch("{id:guid}/restore")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken ct)
    {
        await mediator.Send(new RestoreJobOfferCommand(id), ct);
        return Ok(new { archived = false });
    }

    /// <summary>Fuentes registradas para una oferta. Solo usuarios JWT (los agentes no consultan información privada).</summary>
    [HttpGet("{id:guid}/sources")]
    [Authorize(Policy = Policies.UserOnly)]
    [EndpointAuth("Bearer")]
    public async Task<IActionResult> Sources(Guid id, CancellationToken ct)
        => Ok(await mediator.Send(new GetSourcesQuery(id), ct));
}
