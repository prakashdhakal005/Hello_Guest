namespace HelloGuest.Domain.Enums;

public enum RestaurantStatus
{
    Trial = 1,
    Active = 2,
    Suspended = 3
}

public enum SubscriptionStatus
{
    Trialing = 1,
    Active = 2,
    PastDue = 3,
    Suspended = 4,
    Cancelled = 5
}

public enum RoleScope
{
    Platform = 1,
    Restaurant = 2
}

public enum GuestStatus
{
    Active = 1,
    OptedOut = 2,
    Blocked = 3
}

public enum ConsentSource
{
    WalkIn = 1,
    StaffAssisted = 2,
    WhatsAppInbound = 3,
    Import = 4
}

public enum QrTokenStatus
{
    Active = 1,
    Revoked = 2,
    Expired = 3
}

public enum VisitSource
{
    QrScan = 1,
    PhoneLookup = 2,
    GuestCodeLookup = 3,
    Manual = 4
}

public enum RewardType
{
    PercentageDiscount = 1,
    FixedAmountDiscount = 2,
    FreeItem = 3,
    CustomOffer = 4
}

public enum RedemptionStatus
{
    Redeemed = 1,
    Voided = 2
}
