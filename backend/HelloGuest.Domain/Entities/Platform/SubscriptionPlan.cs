using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;

namespace HelloGuest.Domain.Entities.Platform;

public class SubscriptionPlan : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPriceInr { get; set; }
    public int TrialDays { get; set; } = 14;
    public string FeaturesJson { get; set; } = "{}";
    public string LimitsJson { get; set; } = "{}";
    public bool IsActive { get; set; } = true;
}

public class Subscription : BaseEntity, ITenantEntity, IAuditableEntity
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public Guid PlanId { get; set; }
    public SubscriptionPlan Plan { get; set; } = null!;

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Trialing;
    public DateTime StartsAtUtc { get; set; }
    public DateTime? TrialEndsAtUtc { get; set; }
    public DateTime CurrentPeriodEndUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class AuditLog : BaseEntity
{
    public Guid? RestaurantId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? MetadataJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public class BirthdayReminderDispatch : BaseEntity, ITenantEntity
{
    public Guid RestaurantId { get; set; }
    public Guid GuestId { get; set; }
    public int BirthdayYear { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Channel { get; set; } = "DashboardReminder";
    public DateTime ScheduledAtUtc { get; set; }
}
