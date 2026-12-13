using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Entities.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<RestaurantUser> RestaurantUsers => Set<RestaurantUser>();

    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<GuestQrToken> GuestQrTokens => Set<GuestQrToken>();
    public DbSet<GuestVisit> GuestVisits => Set<GuestVisit>();

    public DbSet<BirthdayReward> BirthdayRewards => Set<BirthdayReward>();
    public DbSet<BirthdayRedemption> BirthdayRedemptions => Set<BirthdayRedemption>();

    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BirthdayReminderDispatch> BirthdayReminderDispatches => Set<BirthdayReminderDispatch>();
    public DbSet<StaffFeedback> StaffFeedbacks => Set<StaffFeedback>();
    public DbSet<SystemLog> SystemLogs => Set<SystemLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Tenant isolation & soft-delete global query filters.
        // Note: _tenantContext.RestaurantId is evaluated dynamically per query execution.
        modelBuilder.Entity<Branch>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<RestaurantUser>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<Guest>().HasQueryFilter(e =>
            e.DeletedAtUtc == null &&
            (_tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId)));

        modelBuilder.Entity<GuestQrToken>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<GuestVisit>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<BirthdayReward>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<BirthdayRedemption>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<Subscription>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<BirthdayReminderDispatch>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));

        modelBuilder.Entity<StaffFeedback>().HasQueryFilter(e =>
            _tenantContext.IsSuperAdminScope || (_tenantContext.RestaurantId != null && e.RestaurantId == _tenantContext.RestaurantId));
    }
}
