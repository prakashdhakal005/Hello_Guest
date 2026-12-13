using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Entities.Tenancy;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Admin;

public sealed record PlatformRestaurantDto(
    Guid Id,
    string Name,
    string Slug,
    string? LogoUrl,
    string Email,
    string City,
    string Status,
    string PlanName,
    int GuestCount,
    DateTime CreatedAtUtc);

public sealed record CreateTenantRestaurantRequest(
    string RestaurantName,
    string Slug,
    string Email,
    string Phone,
    string City,
    string Timezone,
    string DefaultBranchName,
    string DefaultBranchCode,
    string OwnerFullName,
    string OwnerEmail,
    string OwnerPassword,
    string PlanCode = "starter");

public sealed class CreateTenantRestaurantValidator : AbstractValidator<CreateTenantRestaurantRequest>
{
    public CreateTenantRestaurantValidator()
    {
        RuleFor(x => x.RestaurantName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(120).Matches("^[a-z0-9-]+$");
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Phone).NotEmpty();
        RuleFor(x => x.OwnerFullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.OwnerEmail).NotEmpty().EmailAddress();
        RuleFor(x => x.OwnerPassword).NotEmpty().MinimumLength(8);
    }
}

public interface IPlatformAdminService
{
    Task<IReadOnlyList<PlatformRestaurantDto>> ListRestaurantsAsync(CancellationToken ct);
    Task<PlatformRestaurantDto> CreateRestaurantAsync(CreateTenantRestaurantRequest request, CancellationToken ct);
    Task<string> UploadRestaurantLogoAsync(Guid restaurantId, Stream fileStream, string fileName, CancellationToken ct);
    Task SetRestaurantStatusAsync(Guid restaurantId, RestaurantStatus status, CancellationToken ct);
}

public sealed class PlatformAdminService : IPlatformAdminService
{
    private readonly IAppDbContext _db;
    private readonly IMutableTenantContext _tenantContext;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly IPhoneNumberService _phoneService;
    private readonly ILogoStorageService _logoStorage;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public PlatformAdminService(
        IAppDbContext db,
        IMutableTenantContext tenantContext,
        IPasswordHasherService passwordHasher,
        IPhoneNumberService phoneService,
        ILogoStorageService logoStorage,
        IDateTimeProvider clock,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _passwordHasher = passwordHasher;
        _phoneService = phoneService;
        _logoStorage = logoStorage;
        _clock = clock;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PlatformRestaurantDto>> ListRestaurantsAsync(CancellationToken ct)
    {
        _tenantContext.SetSuperAdminScope();

        var restaurants = await _db.Restaurants.AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(ct);

        var guestCounts = await _db.Guests.IgnoreQueryFilters().AsNoTracking()
            .Where(g => g.DeletedAtUtc == null)
            .GroupBy(g => g.RestaurantId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var activeSubs = await _db.Subscriptions.IgnoreQueryFilters().AsNoTracking()
            .Include(s => s.Plan)
            .OrderByDescending(s => s.CreatedAtUtc)
            .ToListAsync(ct);

        return restaurants.Select(r =>
        {
            var sub = activeSubs.FirstOrDefault(s => s.RestaurantId == r.Id);
            return new PlatformRestaurantDto(
                r.Id, r.Name, r.Slug, r.LogoUrl, r.Email, r.City ?? "",
                r.Status.ToString(), sub?.Plan.Name ?? "None",
                guestCounts.GetValueOrDefault(r.Id, 0), r.CreatedAtUtc);
        }).ToList();
    }

    public async Task<PlatformRestaurantDto> CreateRestaurantAsync(CreateTenantRestaurantRequest request, CancellationToken ct)
    {
        _tenantContext.SetSuperAdminScope();
        var slug = request.Slug.Trim().ToLowerInvariant();

        if (await _db.Restaurants.AnyAsync(r => r.Slug == slug, ct))
        {
            throw new ConflictException("SLUG_EXISTS", $"Restaurant slug '{slug}' is already taken.");
        }

        var plan = await _db.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == request.PlanCode && p.IsActive, ct)
            ?? throw new NotFoundException("PLAN_NOT_FOUND", $"Plan '{request.PlanCode}' not found.");

        var ownerRole = await _db.Roles.FirstAsync(r => r.Name == RoleNames.RestaurantOwner, ct);
        var normalizedOwnerEmail = request.OwnerEmail.Trim().ToUpperInvariant();
        var owner = await _db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedOwnerEmail, ct);

        if (owner is null)
        {
            owner = new User
            {
                Email = request.OwnerEmail.Trim(),
                NormalizedEmail = normalizedOwnerEmail,
                FullName = request.OwnerFullName.Trim(),
                PasswordHash = _passwordHasher.HashPassword(request.OwnerPassword),
                IsActive = true
            };
            _db.Users.Add(owner);
        }

        var utcNow = _clock.UtcNow;
        var restaurant = new Restaurant
        {
            Name = request.RestaurantName.Trim(),
            Slug = slug,
            Email = request.Email.Trim(),
            PhoneE164 = _phoneService.NormalizeToE164(request.Phone),
            City = request.City.Trim(),
            Timezone = string.IsNullOrWhiteSpace(request.Timezone) ? "Asia/Kolkata" : request.Timezone.Trim(),
            Status = RestaurantStatus.Active
        };
        _db.Restaurants.Add(restaurant);

        _db.Branches.Add(new Branch
        {
            Restaurant = restaurant,
            Name = request.DefaultBranchName.Trim(),
            Code = request.DefaultBranchCode.Trim().ToUpperInvariant(),
            City = request.City.Trim(),
            IsDefault = true
        });

        _db.RestaurantUsers.Add(new RestaurantUser
        {
            Restaurant = restaurant,
            User = owner,
            Role = ownerRole,
            IsActive = true
        });

        _db.Subscriptions.Add(new Subscription
        {
            Restaurant = restaurant,
            Plan = plan,
            Status = SubscriptionStatus.Trialing,
            StartsAtUtc = utcNow,
            TrialEndsAtUtc = utcNow.AddDays(plan.TrialDays),
            CurrentPeriodEndUtc = utcNow.AddDays(plan.TrialDays)
        });

        _audit.Record("Platform.RestaurantCreated", nameof(Restaurant), restaurant.Id.ToString(), new { restaurant.Slug }, restaurant.Id);
        await _db.SaveChangesAsync(ct);

        return new PlatformRestaurantDto(
            restaurant.Id, restaurant.Name, restaurant.Slug, restaurant.LogoUrl, restaurant.Email,
            restaurant.City ?? "", restaurant.Status.ToString(), plan.Name, 0, restaurant.CreatedAtUtc);
    }

    public async Task<string> UploadRestaurantLogoAsync(Guid restaurantId, Stream fileStream, string fileName, CancellationToken ct)
    {
        _tenantContext.SetSuperAdminScope();
        var restaurant = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        restaurant.LogoUrl = await _logoStorage.SaveRestaurantLogoAsync(restaurantId, fileStream, fileName, ct);
        _audit.Record("Platform.RestaurantLogoUploaded", nameof(Restaurant), restaurant.Id.ToString(), new { restaurant.LogoUrl }, restaurant.Id);
        await _db.SaveChangesAsync(ct);

        return restaurant.LogoUrl;
    }

    public async Task SetRestaurantStatusAsync(Guid restaurantId, RestaurantStatus status, CancellationToken ct)
    {
        _tenantContext.SetSuperAdminScope();
        var restaurant = await _db.Restaurants.FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        restaurant.Status = status;
        _audit.Record("Platform.RestaurantStatusChanged", nameof(Restaurant), restaurant.Id.ToString(), new { Status = status.ToString() }, restaurant.Id);
        await _db.SaveChangesAsync(ct);
    }
}
