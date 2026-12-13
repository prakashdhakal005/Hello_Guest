namespace HelloGuest.Domain.Common;

public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
}

public interface ITenantEntity
{
    Guid RestaurantId { get; set; }
}

public interface IAuditableEntity
{
    DateTime CreatedAtUtc { get; set; }
    DateTime UpdatedAtUtc { get; set; }
}

public interface ISoftDeletable
{
    DateTime? DeletedAtUtc { get; set; }
}
