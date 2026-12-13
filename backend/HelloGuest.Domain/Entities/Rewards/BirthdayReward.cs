using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;

namespace HelloGuest.Domain.Entities.Rewards;

public class BirthdayReward : BaseEntity, ITenantEntity, IAuditableEntity
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public Guid? EligibleBranchId { get; set; }
    public Branch? EligibleBranch { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public RewardType RewardType { get; set; }
    public decimal DiscountValue { get; set; }
    public decimal? MinBillAmount { get; set; }
    public int ValidDaysBefore { get; set; } = 3;
    public int ValidDaysAfter { get; set; } = 7;
    public int MaxRedemptionsPerCycle { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class BirthdayRedemption : BaseEntity, ITenantEntity
{
    public Guid RestaurantId { get; set; }
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public Guid GuestId { get; set; }
    public Guest Guest { get; set; } = null!;

    public Guid RewardId { get; set; }
    public BirthdayReward Reward { get; set; } = null!;

    public int RedemptionYear { get; set; }
    public Guid VerifiedByUserId { get; set; }
    public string? BillReference { get; set; }
    public decimal? BillAmount { get; set; }
    public decimal DiscountApplied { get; set; }
    public RedemptionStatus Status { get; set; } = RedemptionStatus.Redeemed;
    public DateTime RedeemedAtUtc { get; set; }
    public string? Notes { get; set; }
}
