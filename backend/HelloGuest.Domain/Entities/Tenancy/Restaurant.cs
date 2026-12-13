using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Enums;

namespace HelloGuest.Domain.Entities.Tenancy;

public class Restaurant : BaseEntity, IAuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PhoneE164 { get; set; } = string.Empty;
    public string? AddressLine { get; set; }
    public string? City { get; set; } = "Mumbai";
    public string? State { get; set; } = "Maharashtra";
    public string Country { get; set; } = "India";
    public string Timezone { get; set; } = "Asia/Kolkata";
    public RestaurantStatus Status { get; set; } = RestaurantStatus.Trial;
    public int VisitCooldownMinutes { get; set; } = 30;
    public int BirthdayGreetingHourLocal { get; set; } = 9;
    public bool RequireDobOnRegistration { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
    public ICollection<RestaurantUser> Users { get; set; } = new List<RestaurantUser>();
}

public class Branch : BaseEntity, ITenantEntity, IAuditableEntity
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? PhoneE164 { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? OperatingHoursJson { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public class RestaurantUser : BaseEntity, ITenantEntity, IAuditableEntity
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;

    /// <summary>
    /// Comma-separated or JSON array of branch IDs; null/empty grants access to all branches in the restaurant.
    /// </summary>
    public string? AssignedBranchIdsJson { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
