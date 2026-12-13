using System.Text.Json;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Entities.Platform;
using Microsoft.Extensions.Logging;

namespace HelloGuest.Infrastructure.Services;

public sealed class AuditService : IAuditService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<AuditService> _logger;

    public AuditService(
        IAppDbContext db,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IDateTimeProvider clock,
        ILogger<AuditService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _clock = clock;
        _logger = logger;
    }

    public void Record(
        string action,
        string entityType,
        string? entityId = null,
        object? metadata = null,
        Guid? restaurantIdOverride = null)
    {
        var restaurantId = restaurantIdOverride ?? _tenantContext.RestaurantId;

        _db.AuditLogs.Add(new AuditLog
        {
            RestaurantId = restaurantId,
            ActorUserId = _currentUser.UserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            MetadataJson = metadata is null ? null : JsonSerializer.Serialize(metadata),
            IpAddress = _currentUser.IpAddress,
            CreatedAtUtc = _clock.UtcNow
        });

        _logger.LogInformation(
            "Event {EventName} on {EntityType} ({EntityId}) for Restaurant {RestaurantId} by User {UserId}",
            action,
            entityType,
            entityId ?? "-",
            restaurantId,
            _currentUser.UserId);
    }
}
