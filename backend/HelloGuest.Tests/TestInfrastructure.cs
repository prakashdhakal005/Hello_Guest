using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Auth;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;
using HelloGuest.Infrastructure.Persistence;
using HelloGuest.Infrastructure.Persistence.Interceptors;
using HelloGuest.Infrastructure.Persistence.Seed;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HelloGuest.Tests;

public sealed class MutableTestClock : IDateTimeProvider
{
    public DateTime? OverrideUtcNow { get; set; }
    public DateTime UtcNow => OverrideUtcNow ?? DateTime.UtcNow;
}

public sealed class HelloGuestTestFactory : WebApplicationFactory<ApiEntryPoint>, IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"helloguest-test-{Guid.NewGuid():N}.db");
    private readonly string _uploadsRoot = Path.Combine(Path.GetTempPath(), "helloguest-test-uploads-" + Guid.NewGuid().ToString("N"));
    public MutableTestClock Clock { get; } = new();

    public Guid RestaurantAId { get; private set; }
    public Guid BranchAId { get; private set; }
    public Guid RestaurantBId { get; private set; }
    public Guid BranchBId { get; private set; }
    public Guid RewardAId { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Testing:SkipDefaultPostgresRegistration", "true");
        builder.UseSetting("Database:AutoMigrateAndSeed", "false");
        builder.UseSetting("Jwt:SigningKey", "TEST_ONLY_JWT_SIGNING_KEY_AT_LEAST_32_CHARS_LONG");
        builder.UseSetting("Jwt:Issuer", "https://api.helloguest.test");
        builder.UseSetting("Jwt:Audience", "https://app.helloguest.test");
        builder.UseSetting("QrSecurity:HmacKey", "TEST_ONLY_QR_HMAC_KEY_AT_LEAST_32_CHARS_LONG");
        builder.UseSetting("Auth:CookieSecure", "false");
        builder.UseSetting("RateLimiting:AuthPerMinute", "500");
        builder.UseSetting("Storage:UploadsRoot", _uploadsRoot);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);

            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<AppDbContext>();

            services.AddDbContext<AppDbContext>((sp, options) =>
            {
                options.UseSqlite($"Data Source={_dbPath};Pooling=False")
                    .UseSnakeCaseNamingConvention()
                    .AddInterceptors(sp.GetRequiredService<TenantWriteGuardInterceptor>());
            });
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000;");

        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync(seedPilotRestaurant: false);

        var tenantCtx = scope.ServiceProvider.GetRequiredService<IMutableTenantContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
        tenantCtx.SetSuperAdminScope();

        var ownerRole = await db.Roles.FirstAsync(r => r.Name == RoleNames.RestaurantOwner);
        var staffRole = await db.Roles.FirstAsync(r => r.Name == RoleNames.Staff);

        var restA = new Restaurant
        {
            Name = "Restaurant Alpha",
            Slug = "alpha-mumbai",
            Email = "alpha@test.in",
            PhoneE164 = "+912220001111",
            Timezone = "Asia/Kolkata",
            VisitCooldownMinutes = 30,
            BirthdayGreetingHourLocal = 9,
            Status = RestaurantStatus.Active
        };
        var branchA = new Branch { Restaurant = restA, Name = "Alpha Bandra", Code = "ALP-1", IsDefault = true };

        var restB = new Restaurant
        {
            Name = "Restaurant Beta",
            Slug = "beta-mumbai",
            Email = "beta@test.in",
            PhoneE164 = "+912220002222",
            Timezone = "Asia/Kolkata",
            VisitCooldownMinutes = 30,
            BirthdayGreetingHourLocal = 9,
            Status = RestaurantStatus.Active
        };
        var branchB = new Branch { Restaurant = restB, Name = "Beta Colaba", Code = "BET-1", IsDefault = true };

        var ownerA = new User
        {
            Email = "ownerA@test.in",
            NormalizedEmail = "OWNERA@TEST.IN",
            FullName = "Owner Alpha",
            PasswordHash = hasher.HashPassword("TestPass@123"),
            IsActive = true
        };
        var staffA = new User
        {
            Email = "staffA@test.in",
            NormalizedEmail = "STAFFA@TEST.IN",
            FullName = "Staff Alpha",
            PasswordHash = hasher.HashPassword("TestPass@123"),
            IsActive = true
        };
        var ownerB = new User
        {
            Email = "ownerB@test.in",
            NormalizedEmail = "OWNERB@TEST.IN",
            FullName = "Owner Beta",
            PasswordHash = hasher.HashPassword("TestPass@123"),
            IsActive = true
        };
        var superAdmin = new User
        {
            Email = "superadmin@test.in",
            NormalizedEmail = "SUPERADMIN@TEST.IN",
            FullName = "Super Admin",
            PasswordHash = hasher.HashPassword("TestPass@123"),
            IsSuperAdmin = true,
            IsActive = true
        };

        var rewardA = new BirthdayReward
        {
            Restaurant = restA,
            Title = "15% Birthday Discount",
            RewardType = RewardType.PercentageDiscount,
            DiscountValue = 15m,
            MinBillAmount = 1000m,
            ValidDaysBefore = 3,
            ValidDaysAfter = 7,
            MaxRedemptionsPerCycle = 1,
            IsActive = true
        };

        db.AddRange(
            restA, branchA, restB, branchB,
            ownerA, staffA, ownerB, superAdmin,
            new RestaurantUser { Restaurant = restA, User = ownerA, Role = ownerRole },
            new RestaurantUser { Restaurant = restA, User = staffA, Role = staffRole },
            new RestaurantUser { Restaurant = restB, User = ownerB, Role = ownerRole },
            rewardA);

        await db.SaveChangesAsync();
        tenantCtx.Clear();

        RestaurantAId = restA.Id;
        BranchAId = branchA.Id;
        RestaurantBId = restB.Id;
        BranchBId = branchB.Id;
        RewardAId = rewardA.Id;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _dbPath, $"{_dbPath}-wal", $"{_dbPath}-shm" })
        {
            if (File.Exists(path))
            {
                try { File.Delete(path); } catch { }
            }
        }
        if (Directory.Exists(_uploadsRoot))
        {
            try { Directory.Delete(_uploadsRoot, true); } catch { }
        }
    }

    public async Task<(HttpClient Client, AuthTokenResponse Session, string RefreshCookie)> CreateAuthenticatedClientAsync(
        string email,
        string password = "TestPass@123")
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<AuthTokenResponse>();
        Assert.NotNull(body);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.AccessToken);

        var setCookie = resp.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("hg_refresh="));
        var refreshValue = setCookie.Split(';')[0]["hg_refresh=".Length..];
        return (client, body, refreshValue);
    }
}
