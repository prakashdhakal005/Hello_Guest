using System.Text.Json;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Entities.Platform;

namespace HelloGuest.Infrastructure.Services;

public sealed class AuditService : IAuditService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IDateTimeProvider _clock;

    public AuditService(
        IAppDbContext db,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IDateTimeProvider clock)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _clock = clock;
    }

    public void Record(
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        Guid? restaurantIdOverride = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            RestaurantId = restaurantIdOverride ?? _tenantContext.RestaurantId,
            ActorUserId = _currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            IpAddress = _currentUser.IpAddress,
            CreatedAtUtc = _clock.UtcNow
        });
    }
}
