using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HelloGuest.Infrastructure.Persistence.Seed;

public sealed class DatabaseSeeder
{
    private readonly AppDbContext _db;
    private readonly IMutableTenantContext _tenantContext;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseSeeder> _logger;

    public DatabaseSeeder(
        AppDbContext db,
        IMutableTenantContext tenantContext,
        IPasswordHasherService passwordHasher,
        IConfiguration configuration,
        ILogger<DatabaseSeeder> logger)
    {
        _db = db;
        _tenantContext = tenantContext;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync(bool seedPilotRestaurant = true, CancellationToken cancellationToken = default)
    {
        _tenantContext.SetSuperAdminScope();
        try
        {
            await SeedPermissionsAndRolesAsync(cancellationToken);
            await SeedSubscriptionPlansAsync(cancellationToken);
            await SeedSuperAdminAsync(cancellationToken);

            if (seedPilotRestaurant)
            {
                await SeedPilotRestaurantAsync(cancellationToken);
            }
        }
        finally
        {
            _tenantContext.Clear();
        }
    }

    private async Task SeedPermissionsAndRolesAsync(CancellationToken ct)
    {
        var existingPermissions = await _db.Permissions.ToDictionaryAsync(p => p.Code, ct);
        foreach (var (code, module, description) in Permissions.All)
        {
            if (!existingPermissions.ContainsKey(code))
            {
                var p = new Permission { Code = code, Module = module, Description = description };
                _db.Permissions.Add(p);
                existingPermissions[code] = p;
            }
        }
        await _db.SaveChangesAsync(ct);

        var roleDefs = new Dictionary<string, (RoleScope Scope, string Description, string[] Perms)>
        {
            [RoleNames.SuperAdmin] = (RoleScope.Platform, "Platform administrator", [Permissions.PlatformManage]),
            [RoleNames.RestaurantOwner] = (RoleScope.Restaurant, "Restaurant owner with full tenant access",
            [
                Permissions.GuestsRead, Permissions.GuestsWrite, Permissions.VisitsRecord,
                Permissions.QrScan, Permissions.QrManage, Permissions.BirthdaysRead,
                Permissions.RewardsConfigure, Permissions.RewardsRedeem, Permissions.DashboardRead,
                Permissions.BranchesManage, Permissions.StaffManage, Permissions.RestaurantManage,
                Permissions.ReportsRead
            ]),
            [RoleNames.RestaurantAdmin] = (RoleScope.Restaurant, "Restaurant administrator",
            [
                Permissions.GuestsRead, Permissions.GuestsWrite, Permissions.VisitsRecord,
                Permissions.QrScan, Permissions.QrManage, Permissions.BirthdaysRead,
                Permissions.RewardsConfigure, Permissions.RewardsRedeem, Permissions.DashboardRead,
                Permissions.StaffManage, Permissions.ReportsRead
            ]),
            [RoleNames.Manager] = (RoleScope.Restaurant, "Branch manager",
            [
                Permissions.GuestsRead, Permissions.GuestsWrite, Permissions.VisitsRecord,
                Permissions.QrScan, Permissions.QrManage, Permissions.BirthdaysRead,
                Permissions.RewardsRedeem, Permissions.DashboardRead, Permissions.ReportsRead
            ]),
            [RoleNames.Staff] = (RoleScope.Restaurant, "Front-desk / floor staff",
            [
                Permissions.GuestsRead, Permissions.GuestsWrite, Permissions.VisitsRecord,
                Permissions.QrScan, Permissions.BirthdaysRead, Permissions.RewardsRedeem,
                Permissions.DashboardRead
            ])
        };

        var existingRoles = await _db.Roles.Include(r => r.RolePermissions).ToDictionaryAsync(r => r.Name, ct);
        foreach (var (roleName, (scope, desc, perms)) in roleDefs)
        {
            if (!existingRoles.TryGetValue(roleName, out var role))
            {
                role = new Role { Name = roleName, Scope = scope, Description = desc };
                _db.Roles.Add(role);
                existingRoles[roleName] = role;
            }

            var currentPermIds = role.RolePermissions.Select(rp => rp.PermissionId).ToHashSet();
            foreach (var permCode in perms)
            {
                var perm = existingPermissions[permCode];
                if (!currentPermIds.Contains(perm.Id))
                {
                    role.RolePermissions.Add(new RolePermission { Role = role, Permission = perm });
                }
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedSubscriptionPlansAsync(CancellationToken ct)
    {
        if (await _db.SubscriptionPlans.AnyAsync(ct)) return;

        _db.SubscriptionPlans.AddRange(
            new SubscriptionPlan
            {
                Code = "starter",
                Name = "Starter",
                MonthlyPriceInr = 499m,
                TrialDays = 14,
                FeaturesJson = """{"guests":true,"qr":true,"birthdays":true,"rewards":true,"whatsapp":false,"reservations":false}""",
                LimitsJson = """{"maxBranches":2,"maxStaff":10}"""
            },
            new SubscriptionPlan
            {
                Code = "professional",
                Name = "Professional",
                MonthlyPriceInr = 999m,
                TrialDays = 14,
                FeaturesJson = """{"guests":true,"qr":true,"birthdays":true,"rewards":true,"whatsapp":true,"events":true,"reservations":false}""",
                LimitsJson = """{"maxBranches":5,"maxStaff":30}"""
            },
            new SubscriptionPlan
            {
                Code = "premium",
                Name = "Premium",
                MonthlyPriceInr = 1999m,
                TrialDays = 14,
                FeaturesJson = """{"guests":true,"qr":true,"birthdays":true,"rewards":true,"whatsapp":true,"events":true,"reservations":true}""",
                LimitsJson = """{"maxBranches":20,"maxStaff":100}"""
            });

        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedSuperAdminAsync(CancellationToken ct)
    {
        var email = _configuration["Seed:SuperAdminEmail"] ?? "superadmin@helloguest.in";
        var password = _configuration["Seed:SuperAdminPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogInformation("Seed:SuperAdminPassword not configured; skipping SuperAdmin seed.");
            return;
        }

        var normalized = email.Trim().ToUpperInvariant();
        if (await _db.Users.AnyAsync(u => u.NormalizedEmail == normalized, ct)) return;

        _db.Users.Add(new User
        {
            Email = email.Trim(),
            NormalizedEmail = normalized,
            PasswordHash = _passwordHasher.HashPassword(password),
            FullName = "Hello Guest SuperAdmin",
            IsSuperAdmin = true,
            IsActive = true
        });
        await _db.SaveChangesAsync(ct);
    }

    private async Task SeedPilotRestaurantAsync(CancellationToken ct)
    {
        var ownerEmail = _configuration["Seed:PilotOwnerEmail"] ?? "owner@spiceharbour.in";
        var ownerPassword = _configuration["Seed:PilotOwnerPassword"];
        if (string.IsNullOrWhiteSpace(ownerPassword))
        {
            return;
        }

        if (await _db.Restaurants.AnyAsync(r => r.Slug == "spice-harbour-mumbai", ct))
        {
            return;
        }

        var restaurant = new Restaurant
        {
            Name = "Spice Harbour Bistro",
            Slug = "spice-harbour-mumbai",
            Email = "hello@spiceharbour.in",
            PhoneE164 = "+912226401234",
            AddressLine = "14th Road, Bandra West",
            City = "Mumbai",
            State = "Maharashtra",
            Country = "India",
            Timezone = "Asia/Kolkata",
            Status = RestaurantStatus.Active
        };
        _db.Restaurants.Add(restaurant);

        var bandraBranch = new Branch
        {
            Restaurant = restaurant,
            Name = "Bandra West Flagship",
            Code = "BND-01",
            PhoneE164 = "+912226401234",
            AddressLine = "14th Road, Bandra West",
            City = "Mumbai",
            IsDefault = true
        };
        var lowerParelBranch = new Branch
        {
            Restaurant = restaurant,
            Name = "Lower Parel Lounge",
            Code = "LPR-02",
            PhoneE164 = "+912224901234",
            AddressLine = "Kamala Mills Compound, Lower Parel",
            City = "Mumbai",
            IsDefault = false
        };
        _db.Branches.AddRange(bandraBranch, lowerParelBranch);

        var ownerUser = new User
        {
            Email = ownerEmail.Trim(),
            NormalizedEmail = ownerEmail.Trim().ToUpperInvariant(),
            PasswordHash = _passwordHasher.HashPassword(ownerPassword),
            FullName = "Aarav Mehta",
            PhoneE164 = "+919820012345",
            IsActive = true
        };
        _db.Users.Add(ownerUser);

        var ownerRole = await _db.Roles.FirstAsync(r => r.Name == RoleNames.RestaurantOwner, ct);
        _db.RestaurantUsers.Add(new RestaurantUser
        {
            Restaurant = restaurant,
            User = ownerUser,
            Role = ownerRole,
            IsActive = true
        });

        var starterPlan = await _db.SubscriptionPlans.FirstAsync(p => p.Code == "starter", ct);
        _db.Subscriptions.Add(new Subscription
        {
            Restaurant = restaurant,
            Plan = starterPlan,
            Status = SubscriptionStatus.Active,
            StartsAtUtc = DateTime.UtcNow,
            CurrentPeriodEndUtc = DateTime.UtcNow.AddMonths(1)
        });

        _db.BirthdayRewards.Add(new BirthdayReward
        {
            Restaurant = restaurant,
            Title = "Complimentary Birthday Dessert + 15% Off",
            Description = "Celebrate your birthday with a complimentary chef dessert and 15% off on total bill above ₹1,500.",
            RewardType = RewardType.PercentageDiscount,
            DiscountValue = 15m,
            MinBillAmount = 1500m,
            ValidDaysBefore = 3,
            ValidDaysAfter = 7,
            MaxRedemptionsPerCycle = 1,
            IsActive = true
        });

        await _db.SaveChangesAsync(ct);
    }
}
