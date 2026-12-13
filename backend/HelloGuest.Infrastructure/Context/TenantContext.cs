using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;

namespace HelloGuest.Infrastructure.Context;

public sealed class TenantContext : IMutableTenantContext
{
    public Guid? RestaurantId { get; private set; }
    public bool IsSuperAdminScope { get; private set; }
    public bool HasTenant => RestaurantId.HasValue;

    public Guid GetRequiredRestaurantId() =>
        RestaurantId ?? throw new TenantAccessDeniedException("Active restaurant tenant context is required.");

    public void SetTenant(Guid restaurantId)
    {
        if (restaurantId == Guid.Empty)
        {
            throw new TenantAccessDeniedException("Invalid tenant identifier.");
        }

        RestaurantId = restaurantId;
        IsSuperAdminScope = false;
    }

    public void SetSuperAdminScope()
    {
        RestaurantId = null;
        IsSuperAdminScope = true;
    }

    public void Clear()
    {
        RestaurantId = null;
        IsSuperAdminScope = false;
    }
}

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
