using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Entities.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace HelloGuest.Application.Common.Abstractions;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Restaurant> Restaurants { get; }
    DbSet<Branch> Branches { get; }
    DbSet<RestaurantUser> RestaurantUsers { get; }

    DbSet<Guest> Guests { get; }
    DbSet<GuestQrToken> GuestQrTokens { get; }
    DbSet<GuestVisit> GuestVisits { get; }

    DbSet<BirthdayReward> BirthdayRewards { get; }
    DbSet<BirthdayRedemption> BirthdayRedemptions { get; }

    DbSet<SubscriptionPlan> SubscriptionPlans { get; }
    DbSet<Subscription> Subscriptions { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BirthdayReminderDispatch> BirthdayReminderDispatches { get; }
    DbSet<StaffFeedback> StaffFeedbacks { get; }
    DbSet<SystemLog> SystemLogs { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ITenantContext
{
    Guid? RestaurantId { get; }
    bool HasTenant { get; }
    bool IsSuperAdminScope { get; }
    Guid GetRequiredRestaurantId();
}

public interface IMutableTenantContext : ITenantContext
{
    void SetTenant(Guid restaurantId);
    void SetSuperAdminScope();
    void Clear();
}

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsSuperAdmin { get; }
    Guid? RestaurantId { get; }
    string? RoleName { get; }
    IReadOnlyCollection<string> Permissions { get; }
    IReadOnlyCollection<Guid> AssignedBranchIds { get; }
    string? IpAddress { get; }
    bool HasAllBranchesAccess => AssignedBranchIds.Count == 0;
    bool CanAccessBranch(Guid branchId) => HasAllBranchesAccess || AssignedBranchIds.Contains(branchId);
}

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
}

public interface IPasswordHasherService
{
    string HashPassword(string password);
    bool VerifyPassword(string passwordHash, string providedPassword);
}

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) GenerateAccessToken(
        User user,
        Guid? restaurantId,
        string? roleName,
        IReadOnlyCollection<string> permissions);

    string GenerateRefreshTokenRaw();
    string HashRefreshToken(string rawToken);
}

public interface IQrTokenService
{
    string CreateSignedPayload(Guid qrTokenId);
    bool TryVerifyPayload(string payload, out Guid qrTokenId);
    byte[] RenderPng(string payload, int pixelsPerModule = 10);
    string RenderSvg(string payload, int pixelsPerModule = 8);
}

public interface IPhoneNumberService
{
    string NormalizeToE164(string phoneNumber, string defaultRegion = "IN");
    bool TryNormalizeToE164(string phoneNumber, out string normalized, string defaultRegion = "IN");
}

public interface IAuditService
{
    void Record(string action, string entityType, string? entityId = null, object? metadata = null, Guid? restaurantIdOverride = null);
}
