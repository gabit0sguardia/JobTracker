using System.Security.Cryptography;
using JobTracker.Application.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobTracker.Api.Middleware;

/// <summary>
/// Idempotency for POST /api/v1/job-offers/batch. Runs AFTER authentication and authorization
/// (see Program.cs), so every record is associated with an authenticated principal:
/// user + SCOPE (agent, non-null) + endpoint path + Idempotency-Key + SHA-256 of the request body.
///
/// Persistent in-flight marker (v1.2): BEFORE running the batch, an IdempotencyRecord with
/// StatusCode = 0 is committed to the database. Guarantees (independently of in-memory locks):
/// - IIS recycle / server crash mid-batch → the marker survives; a retry with the same key+body
///   after the in-flight window reprocesses safely (per-offer dedup makes the batch converge:
///   previously saved offers become Duplicate/Updated, never created twice).
/// - Truly concurrent same-identity requests → the fresh marker returns 409 "en procesamiento"
///   (multi-instance safe); the in-process striped lock serializes the common single-instance case.
/// - Batch failure / non-2xx / unhandled exception → the marker is DELETED so the client can retry
///   the same key+body later (no stale replay of a failed batch).
/// Behaviour summary:
/// - Same identity + same key + same body (completed)  → stored response replayed.
/// - Same identity + same key + different body         → HTTP 409 Conflict.
/// - Different agents (or users), same key             → INDEPENDENT records (ScopeId is part of
///   the unique index; non-null because SQL Server treats NULLs as equal in unique indexes).
/// - Uniqueness race (multi-instance loser)            → reloads the winner AND verifies its body
///   hash before replaying; a hash mismatch returns 409 instead of a foreign response.
/// </summary>
public class IdempotencyMiddleware(RequestDelegate next, ILogger<IdempotencyMiddleware> logger)
{
    // Striped locks: fixed array, never removed → no acquire/release races (unlike a
    // reference-counted ConcurrentDictionary, where a concurrent TryRemove can hand out a
    // second lock for the same key). 256 stripes are enough to avoid contention.
    private const int LockStripes = 256;
    private static readonly SemaphoreSlim[] LockStripesArray =
        Enumerable.Range(0, LockStripes).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private static readonly TimeSpan InFlightTimeout = TimeSpan.FromMinutes(5);

    public async Task InvokeAsync(HttpContext context, JobTracker.Infrastructure.Persistence.JobTrackerDbContext db)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var isBatch = HttpMethods.IsPost(context.Request.Method) &&
                      path.StartsWith("/api/v1/job-offers/batch", StringComparison.OrdinalIgnoreCase);
        if (!isBatch || !context.Request.Headers.TryGetValue("Idempotency-Key", out var keyHeader) ||
            string.IsNullOrWhiteSpace(keyHeader))
        {
            await next(context);
            return;
        }

        var idempotencyKey = keyHeader.ToString().Trim();
        if (idempotencyKey.Length > 128)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { title = "Idempotency-Key demasiado larga (máx 128)." });
            return;
        }

        var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userId, out var userGuid))
        {
            await next(context); // unauthenticated requests fall through to authorization (401)
            return;
        }
        Guid.TryParse(context.User.FindFirst("agentId")?.Value, out var agentGuid);
        var isAgent = context.User.HasClaim(c => c.Type == "agentId");
        var agentId = isAgent ? agentGuid : (Guid?)null;
        // Non-null scope: agent id for agents, Guid.Empty otherwise (part of the unique index).
        var scopeId = isAgent ? agentGuid : Guid.Empty;

        // Hash of the original request body (buffered so model binding still works).
        context.Request.EnableBuffering();
        string bodyHash;
        using (var sha = SHA256.Create())
        {
            using var ms = new MemoryStream();
            await context.Request.Body.CopyToAsync(ms, context.RequestAborted);
            context.Request.Body.Position = 0;
            bodyHash = Convert.ToHexString(sha.ComputeHash(ms.ToArray())).ToLowerInvariant();
        }
        context.Items["Idempotency:RequestBodyHash"] = bodyHash;

        var stripe = LockStripesArray[Math.Abs(scopeId.GetHashCode() ^ userGuid.GetHashCode() ^ idempotencyKey.GetHashCode()) % LockStripes];
        await stripe.WaitAsync(context.RequestAborted);
        try
        {
            var existing = await db.IdempotencyRecords.AsNoTracking().FirstOrDefaultAsync(r =>
                r.UserId == userGuid && r.ScopeId == scopeId &&
                r.IdempotencyKey == idempotencyKey && r.RequestPath == path);

            if (existing is not null)
            {
                if (!string.Equals(existing.RequestBodyHash, bodyHash, StringComparison.Ordinal))
                {
                    logger.LogWarning(
                        "Idempotency key {Key} reused by user {UserId} scope {ScopeId} with a different body. Rejecting with 409.",
                        idempotencyKey, userGuid, scopeId);
                    await WriteConflict(context);
                    return;
                }

                if (existing.StatusCode >= 200 && existing.StatusCode < 300)
                {
                    logger.LogInformation("Idempotency replay for key {Key} (user {UserId}, scope {ScopeId}).",
                        idempotencyKey, userGuid, scopeId);
                    context.Response.StatusCode = existing.StatusCode;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(existing.ResponseBody, context.RequestAborted);
                    return;
                }

                // StatusCode == 0 → processing marker (crash, IIS recycle or multi-instance race).
                if (DateTime.UtcNow - existing.CreatedAt < InFlightTimeout)
                {
                    logger.LogWarning(
                        "Idempotency key {Key} (user {UserId}, scope {ScopeId}) is being processed elsewhere. Rejecting with 409.",
                        idempotencyKey, userGuid, scopeId);
                    await WriteConflict(context, detail:
                        "La solicitud con esta Idempotency-Key se está procesando (o quedó pendiente por una interrupción reciente). " +
                        "Reintente con la misma clave y cuerpo cuando finalice; el lote se procesará sin duplicar ofertas.");
                    return;
                }

                // Stale marker (older than the in-flight window): the previous attempt was
                // interrupted — reprocess safely (dedup makes the batch converge).
                logger.LogWarning(
                    "Stale in-flight idempotency marker for key {Key} (user {UserId}, scope {ScopeId}); reprocessing.",
                    idempotencyKey, userGuid, scopeId);
                await RemoveMarkerAsync(db, existing.Id);
            }

            // Persistent in-flight marker committed BEFORE the batch runs: survives process
            // recycling and makes cross-instance concurrent processing detectable.
            var marker = new Domain.Entities.IdempotencyRecord
            {
                UserId = userGuid,
                AgentId = agentId,
                ScopeId = scopeId,
                IdempotencyKey = idempotencyKey,
                RequestPath = path,
                RequestBodyHash = bodyHash,
                ResponseBody = string.Empty,
                StatusCode = 0,
                CreatedAt = DateTime.UtcNow
            };
            db.IdempotencyRecords.Add(marker);
            try
            {
                await db.SaveChangesAsync(context.RequestAborted);
            }
            catch (DbUpdateException ex)
            {
                // Unique-index race (multi-instance): another writer inserted the marker first.
                // Reload the winner, verify its hash, and only replay a matching completed response.
                var winner = await db.IdempotencyRecords.AsNoTracking().FirstOrDefaultAsync(r =>
                    r.UserId == userGuid && r.ScopeId == scopeId &&
                    r.IdempotencyKey == idempotencyKey && r.RequestPath == path);
                if (winner is null) throw;
                logger.LogWarning(ex,
                    "Idempotency marker for key {Key} was inserted concurrently; validating the stored one.",
                    idempotencyKey);
                if (!string.Equals(winner.RequestBodyHash, bodyHash, StringComparison.Ordinal))
                {
                    await WriteConflict(context);
                    return;
                }
                if (winner.StatusCode >= 200 && winner.StatusCode < 300)
                {
                    context.Response.StatusCode = winner.StatusCode;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync(winner.ResponseBody, context.RequestAborted);
                    return;
                }
                // Winner still in flight → reject; the client retries later with the same key.
                await WriteConflict(context, detail:
                    "La solicitud con esta Idempotency-Key se está procesando en otra instancia. " +
                    "Reintente con la misma clave y cuerpo cuando finalice.");
                return;
            }

            await ProcessBatchAsync(context, db, marker, logger);
        }
        finally
        {
            stripe.Release();
        }
    }

    private async Task ProcessBatchAsync(
        HttpContext context,
        JobTracker.Infrastructure.Persistence.JobTrackerDbContext db,
        Domain.Entities.IdempotencyRecord marker,
        ILogger<IdempotencyMiddleware> logger)
    {
        // Buffer the response so it can be stored after a successful execution.
        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            try
            {
                await next(context);
            }
            catch (Exception ex)
            {
                // Unhandled failure (crash before/after persisting offers): the marker is removed
                // so the client can retry the same key+body. Offers already committed are safe:
                // the retry converges via per-offer dedup (Duplicate/Updated, never duplicated).
                logger.LogError(ex, "Batch with idempotency key {Key} failed; marker removed to allow safe retry.", marker.IdempotencyKey);
                try
                {
                    await RemoveMarkerAsync(db, marker.Id);
                }
                catch (Exception dbEx)
                {
                    logger.LogError(dbEx, "Could not remove the in-flight marker {Id}; it will expire after the in-flight window.", marker.Id);
                }
                throw;
            }

            if (context.Response.StatusCode is >= 200 and < 300 && buffer.Length > 0)
            {
                buffer.Position = 0;
                var body = await new StreamReader(buffer).ReadToEndAsync();
                var stored = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Id == marker.Id);
                if (stored is not null)
                {
                    stored.ResponseBody = body;
                    stored.StatusCode = context.Response.StatusCode;
                    stored.AgentId = stored.AgentId ?? marker.AgentId;
                    await db.SaveChangesAsync(context.RequestAborted);
                }
            }
            else
            {
                // Non-2xx (validation, agent inactive, …): nothing was replayed and nothing was
                // committed for THIS response — remove the marker so the client may retry the
                // same key+body after fixing the cause, instead of receiving 409 forever.
                await RemoveMarkerAsync(db, marker.Id);
            }

            buffer.Position = 0;
            context.Response.Body = originalBody;
            await buffer.CopyToAsync(originalBody, context.RequestAborted);
        }
        finally
        {
            context.Response.Body = originalBody;
        }
    }

    // Carga + Remove (y no ExecuteDelete) para funcionar con TODOS los proveedores, incluido InMemory.
    private static async Task RemoveMarkerAsync(JobTracker.Infrastructure.Persistence.JobTrackerDbContext db, Guid id)
    {
        var entity = await db.IdempotencyRecords.FirstOrDefaultAsync(r => r.Id == id);
        if (entity is null) return;
        db.IdempotencyRecords.Remove(entity);
        await db.SaveChangesAsync();
    }

    private static async Task WriteConflict(HttpContext context, string? detail = null)
    {
        context.Response.StatusCode = StatusCodes.Status409Conflict;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(new
        {
            type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
            title = "Conflicto de idempotencia",
            status = 409,
            detail = detail ??
                     "La Idempotency-Key ya fue utilizada (por este agente) con un contenido diferente. " +
                     "Genere una clave nueva para esta solicitud."
        });
    }
}

/// <summary>Global exception handler: converts known exceptions into RFC 7807 ProblemDetails responses.</summary>
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            var (status, title, detail, errors) = Map(ex);
            logger.LogError(ex, "Unhandled exception on {Path}", context.Request.Path);

            if (context.Response.HasStarted) throw;

            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
            {
                Type = $"https://tools.ietf.org/html/rfc9110#section-15.5.{status - 400 + 1}",
                Title = title,
                Status = status,
                Detail = detail,
                Instance = context.Request.Path
            };
            if (errors is not null)
                problem.Extensions["errors"] = errors;
            await context.Response.WriteAsJsonAsync(problem);
        }
    }

    private static (int Status, string Title, string Detail, IDictionary<string, string[]>? Errors) Map(Exception ex) => ex switch
    {
        AppValidationException v => (400, "Validación fallida", v.Message, v.Errors),
        UnauthorizedAgentException => (401, "Agente no autorizado", ex.Message, null),
        UnauthorizedAccessException => (401, "No autorizado", ex.Message, null),
        NotFoundException => (404, "Recurso no encontrado", ex.Message, null),
        ConflictException => (409, "Conflicto", ex.Message, null),
        BusinessRuleException => (422, "Regla de negocio", ex.Message, null),
        _ => (500, "Error interno del servidor",
            "Ocurrió un error inesperado. Consulte los logs del servidor.", null)
    };
}
