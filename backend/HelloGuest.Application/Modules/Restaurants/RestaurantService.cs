using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Restaurants;

public sealed record RestaurantProfileDto(
    Guid Id,
    string Name,
    string Slug,
    string? LogoUrl,
    string Email,
    string PhoneE164,
    string? AddressLine,
    string? City,
    string? State,
    string Country,
    string Timezone,
    string Status,
    int VisitCooldownMinutes,
    int BirthdayGreetingHourLocal,
    bool RequireDobOnRegistration);

public sealed record UpdateRestaurantProfileRequest(
    string Name,
    string Email,
    string Phone,
    string? AddressLine,
    string? City,
    string? State,
    string Timezone,
    int VisitCooldownMinutes,
    int BirthdayGreetingHourLocal,
    bool RequireDobOnRegistration);

public sealed class UpdateRestaurantProfileValidator : AbstractValidator<UpdateRestaurantProfileRequest>
{
    public UpdateRestaurantProfileValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Timezone).NotEmpty().MaximumLength(64);
        RuleFor(x => x.VisitCooldownMinutes).InclusiveBetween(0, 1440);
        RuleFor(x => x.BirthdayGreetingHourLocal).InclusiveBetween(6, 21);
    }
}

public interface IRestaurantService
{
    Task<RestaurantProfileDto> GetCurrentAsync(CancellationToken ct);
    Task<RestaurantProfileDto> UpdateCurrentAsync(UpdateRestaurantProfileRequest request, CancellationToken ct);
    Task<RestaurantProfileDto> UpdateLogoAsync(Stream fileStream, string fileName, CancellationToken ct);
}

public sealed class RestaurantService : IRestaurantService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IPhoneNumberService _phoneService;
    private readonly ILogoStorageService _logoStorage;
    private readonly IAuditService _audit;

    public RestaurantService(
        IAppDbContext db,
        ITenantContext tenantContext,
        IPhoneNumberService phoneService,
        ILogoStorageService logoStorage,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _phoneService = phoneService;
        _logoStorage = logoStorage;
        _audit = audit;
    }

    public async Task<RestaurantProfileDto> GetCurrentAsync(CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var r = await _db.Restaurants.AsNoTracking().FirstOrDefaultAsync(x => x.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        return Map(r);
    }

    public async Task<RestaurantProfileDto> UpdateCurrentAsync(UpdateRestaurantProfileRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var r = await _db.Restaurants.FirstOrDefaultAsync(x => x.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        ValidateTimezone(request.Timezone);

        r.Name = request.Name.Trim();
        r.Email = request.Email.Trim();
        r.PhoneE164 = _phoneService.NormalizeToE164(request.Phone);
        r.AddressLine = request.AddressLine?.Trim();
        r.City = request.City?.Trim();
        r.State = request.State?.Trim();
        r.Timezone = request.Timezone.Trim();
        r.VisitCooldownMinutes = request.VisitCooldownMinutes;
        r.BirthdayGreetingHourLocal = request.BirthdayGreetingHourLocal;
        r.RequireDobOnRegistration = request.RequireDobOnRegistration;

        _audit.Record("Restaurant.Updated", "Restaurant", r.Id.ToString());
        await _db.SaveChangesAsync(ct);

        return Map(r);
    }

    public async Task<RestaurantProfileDto> UpdateLogoAsync(Stream fileStream, string fileName, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var r = await _db.Restaurants.FirstOrDefaultAsync(x => x.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        r.LogoUrl = await _logoStorage.SaveRestaurantLogoAsync(restaurantId, fileStream, fileName, ct);
        _audit.Record("Restaurant.LogoUploaded", "Restaurant", r.Id.ToString(), new { r.LogoUrl });
        await _db.SaveChangesAsync(ct);

        return Map(r);
    }

    private static void ValidateTimezone(string tz)
    {
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(tz.Trim());
        }
        catch (TimeZoneNotFoundException)
        {
            throw new DomainException("INVALID_TIMEZONE", $"Timezone '{tz}' is not recognized.", 400);
        }
    }

    private static RestaurantProfileDto Map(Domain.Entities.Tenancy.Restaurant r) => new(
        r.Id, r.Name, r.Slug, r.LogoUrl, r.Email, r.PhoneE164,
        r.AddressLine, r.City, r.State, r.Country, r.Timezone,
        r.Status.ToString(), r.VisitCooldownMinutes, r.BirthdayGreetingHourLocal, r.RequireDobOnRegistration);
}
