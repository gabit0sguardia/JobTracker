using System.ComponentModel.DataAnnotations;

namespace JobTracker.Domain.Common;

/// <summary>Base for owned entities with audit timestamps (UTC).</summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Marks entities that belong to a single user (multi-tenant isolation).</summary>
public interface IUserOwned
{
    Guid UserId { get; set; }
}

/// <summary>Optimistic concurrency token (rowversion on SQL Server).</summary>
public interface IVersioned
{
    byte[] RowVersion { get; set; }
}
