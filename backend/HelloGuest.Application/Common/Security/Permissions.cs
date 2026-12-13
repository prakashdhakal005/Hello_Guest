namespace HelloGuest.Application.Common.Security;

public static class RoleNames
{
    public const string SuperAdmin = "SuperAdmin";
    public const string RestaurantOwner = "RestaurantOwner";
    public const string RestaurantAdmin = "RestaurantAdmin";
    public const string Manager = "Manager";
    public const string Staff = "Staff";
}

public static class Permissions
{
    public const string GuestsRead = "guests.read";
    public const string GuestsWrite = "guests.write";
    public const string VisitsRecord = "visits.record";
    public const string QrScan = "qr.scan";
    public const string QrManage = "qr.manage";
    public const string BirthdaysRead = "birthdays.read";
    public const string RewardsConfigure = "rewards.configure";
    public const string RewardsRedeem = "rewards.redeem";
    public const string DashboardRead = "dashboard.read";
    public const string BranchesManage = "branches.manage";
    public const string StaffManage = "staff.manage";
    public const string RestaurantManage = "restaurant.manage";
    public const string ReportsRead = "reports.read";
    public const string PlatformManage = "platform.manage";

    public static readonly IReadOnlyList<(string Code, string Module, string Description)> All =
    [
        (GuestsRead, "Guests", "Search and view guest profiles"),
        (GuestsWrite, "Guests", "Register and edit guests"),
        (VisitsRecord, "Visits", "Record guest check-ins and view visit history"),
        (QrScan, "QR", "Verify guest QR codes"),
        (QrManage, "QR", "Issue or revoke guest QR codes"),
        (BirthdaysRead, "Birthdays", "View birthday calendar and reminders"),
        (RewardsConfigure, "Rewards", "Create and configure birthday rewards"),
        (RewardsRedeem, "Rewards", "Verify and redeem birthday rewards"),
        (DashboardRead, "Dashboard", "View restaurant dashboard metrics"),
        (BranchesManage, "Branches", "Create and manage restaurant branches"),
        (StaffManage, "Staff", "Invite and manage restaurant employees"),
        (RestaurantManage, "Restaurant", "Update restaurant profile and settings"),
        (ReportsRead, "Reports", "View operational and analytics reports"),
        (PlatformManage, "Platform", "Manage platform tenants, subscriptions, and audit logs")
    ];
}

public static class Policies
{
    public const string SuperAdminOnly = "Policy.SuperAdminOnly";
}
