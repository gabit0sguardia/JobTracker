namespace JobTracker.Application.Common;

/// <summary>Paged result envelope for list endpoints.</summary>
public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = Array.Empty<T>();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

/// <summary>Resource not found.</summary>
public class NotFoundException(string entity, object key)
    : Exception($"{entity} con id '{key}' no fue encontrado.");

/// <summary>Validation failure with per-field errors.</summary>
public class AppValidationException(IDictionary<string, string[]> errors)
    : Exception("La solicitud contiene datos inválidos.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>Thrown when an agent API key is invalid, expired or revoked.</summary>
public class UnauthorizedAgentException(string message) : Exception(message);

/// <summary>Business rule violation.</summary>
public class BusinessRuleException(string message) : Exception(message);

/// <summary>Conflict (e.g. duplicate uniqueness violation by user action).</summary>
public class ConflictException(string message) : Exception(message);
