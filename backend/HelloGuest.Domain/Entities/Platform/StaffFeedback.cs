using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Tenancy;

namespace HelloGuest.Domain.Entities.Platform;

public class StaffFeedback : BaseEntity, ITenantEntity
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public Guid? BranchId { get; set; }
    public Branch? Branch { get; set; }

    public Guid SubmittedByUserId { get; set; }
    public int OverallRating { get; set; }
    public int? EaseOfUseRating { get; set; }
    public string? Comment { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
}
