using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;

namespace HelloGuest.Domain.Entities.Guests;

public class Guest : BaseEntity, ITenantEntity, IAuditableEntity, ISoftDeletable
{
    public Guid RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;

    public Guid? RegisteredBranchId { get; set; }
    public Branch? RegisteredBranch { get; set; }

    public string GuestCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PhoneE164 { get; set; } = string.Empty;
    public string? Email { get; set; }

    public DateOnly? DateOfBirth { get; set; }
    public short? BirthMonth { get; set; }
    public short? BirthDay { get; set; }
    public bool DobYearKnown { get; set; }

    public string? Preferences { get; set; }
    public string? Notes { get; set; }

    public bool WhatsAppOptIn { get; set; }
    public bool MarketingOptIn { get; set; }
    public DateTime? ConsentCapturedAtUtc { get; set; }
    public ConsentSource ConsentSource { get; set; } = ConsentSource.WalkIn;
    public string? PrivacyNoticeVersion { get; set; }

    public GuestStatus Status { get; set; } = GuestStatus.Active;
    public int TotalVisits { get; set; }
    public DateTime? LastVisitAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? DeletedAtUtc { get; set; }

    public ICollection<GuestQrToken> QrTokens { get; set; } = new List<GuestQrToken>();
    public ICollection<GuestVisit> Visits { get; set; } = new List<GuestVisit>();

    public void SetBirthday(DateOnly? dateOfBirth, short? birthMonth = null, short? birthDay = null)
    {
        if (dateOfBirth.HasValue)
        {
            DateOfBirth = dateOfBirth;
            BirthMonth = (short)dateOfBirth.Value.Month;
            BirthDay = (short)dateOfBirth.Value.Day;
            DobYearKnown = true;
        }
        else if (birthMonth.HasValue && birthDay.HasValue)
        {
            DateOfBirth = null;
            BirthMonth = birthMonth;
            BirthDay = birthDay;
            DobYearKnown = false;
        }
        else
        {
            DateOfBirth = null;
            BirthMonth = null;
            BirthDay = null;
            DobYearKnown = false;
        }
    }
}

public class GuestQrToken : BaseEntity, ITenantEntity
{
    public Guid RestaurantId { get; set; }
    public Guid GuestId { get; set; }
    public Guest Guest { get; set; } = null!;

    public int TokenVersion { get; set; } = 1;
    public QrTokenStatus Status { get; set; } = QrTokenStatus.Active;
    public DateTime IssuedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }

    public bool IsUsable(DateTime utcNow) =>
        Status == QrTokenStatus.Active &&
        !RevokedAtUtc.HasValue &&
        (!ExpiresAtUtc.HasValue || ExpiresAtUtc.Value > utcNow);
}

public class GuestVisit : BaseEntity, ITenantEntity
{
    public Guid RestaurantId { get; set; }
    public Guid BranchId { get; set; }
    public Branch Branch { get; set; } = null!;

    public Guid GuestId { get; set; }
    public Guest Guest { get; set; } = null!;

    public Guid RecordedByUserId { get; set; }
    public VisitSource VisitSource { get; set; } = VisitSource.Manual;
    public DateTime VisitedAtUtc { get; set; }
    public string? Notes { get; set; }
}
