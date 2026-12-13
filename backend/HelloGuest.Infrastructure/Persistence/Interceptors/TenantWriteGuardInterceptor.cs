using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HelloGuest.Infrastructure.Persistence.Interceptors;

public sealed class TenantWriteGuardInterceptor : SaveChangesInterceptor
{
    private readonly ITenantContext _tenantContext;
    private readonly IDateTimeProvider _clock;

    public TenantWriteGuardInterceptor(ITenantContext tenantContext, IDateTimeProvider clock)
    {
        _tenantContext = tenantContext;
        _clock = clock;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyGuards(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyGuards(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyGuards(DbContext? context)
    {
        if (context is null) return;
        var utcNow = _clock.UtcNow;

        foreach (var entry in context.ChangeTracker.Entries<IAuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = utcNow;
                entry.Entity.UpdatedAtUtc = utcNow;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = utcNow;
            }
        }

        if (_tenantContext.IsSuperAdminScope)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Unchanged || entry.State == EntityState.Detached)
            {
                continue;
            }

            var currentTenantId = _tenantContext.RestaurantId
                ?? throw new TenantAccessDeniedException("Active tenant context is required for tenant-scoped writes.");

            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.RestaurantId == Guid.Empty)
                {
                    entry.Entity.RestaurantId = currentTenantId;
                }
                else if (entry.Entity.RestaurantId != currentTenantId)
                {
                    throw new TenantAccessDeniedException("Cross-tenant entity creation is forbidden.");
                }
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                var originalTenantId = entry.OriginalValues.GetValue<Guid>(nameof(ITenantEntity.RestaurantId));
                if (originalTenantId != currentTenantId || entry.Entity.RestaurantId != currentTenantId)
                {
                    throw new TenantAccessDeniedException("Cross-tenant entity modification is forbidden.");
                }
            }
        }
    }
}
