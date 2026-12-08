using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.Dashboard;
using JobTracker.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobTracker.Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
[Authorize(Policy = Policies.UserOnly)]
[EndpointAuth("Bearer")]
public class DashboardController(IMediator mediator) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary(CancellationToken ct)
        => Ok(await mediator.Send(new DashboardSummaryQuery(), ct));

    /// <summary>Serie temporal de ofertas descubiertas y postulaciones por día (rango configurable).</summary>
    [HttpGet("timeline")]
    public async Task<IActionResult> Timeline([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
    {
        var end = to ?? DateTime.UtcNow;
        var start = from ?? end.AddDays(-30);
        return Ok(await mediator.Send(new DashboardTimeSeriesQuery(start, end), ct));
    }

    /// <summary>Desgloses: technology | seniority | workmode | company | portal | status | agent.</summary>
    [HttpGet("statistics")]
    public async Task<IActionResult> Statistics([FromQuery] string type, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
    {
        var end = to ?? DateTime.UtcNow;
        var start = from ?? end.AddDays(-365);
        return Ok(await mediator.Send(new DashboardBreakdownQuery(type, start, end), ct));
    }

    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery] int count = 20, CancellationToken ct = default)
        => Ok(await mediator.Send(new DashboardActivityQuery(count), ct));

    [HttpGet("technologies")]
    public async Task<IActionResult> Technologies([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
        => Ok(await mediator.Send(new DashboardBreakdownQuery("technology", from ?? DateTime.UtcNow.AddDays(-365), to ?? DateTime.UtcNow), ct));

    [HttpGet("agents")]
    public async Task<IActionResult> Agents([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
        => Ok(await mediator.Send(new DashboardBreakdownQuery("agent", from ?? DateTime.UtcNow.AddDays(-365), to ?? DateTime.UtcNow), ct));

    [HttpGet("portals")]
    public async Task<IActionResult> Portals([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken ct = default)
        => Ok(await mediator.Send(new DashboardBreakdownQuery("portal", from ?? DateTime.UtcNow.AddDays(-365), to ?? DateTime.UtcNow), ct));

    [HttpGet("application-funnel")]
    public async Task<IActionResult> Funnel(CancellationToken ct)
        => Ok(await mediator.Send(new DashboardFunnelQuery(), ct));
}
