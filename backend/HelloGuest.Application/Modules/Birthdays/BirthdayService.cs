using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Birthdays;

public sealed record BirthdayGuestDto(
    Guid GuestId,
    string GuestCode,
    string FullName,
    string PhoneE164,
    short BirthMonth,
    short BirthDay,
    DateOnly UpcomingBirthdayDate,
    int DaysUntilBirthday,
    bool WhatsAppOptIn,
    int TotalVisits,
    bool HasRedeemedThisYear);

public sealed record BirthdayCalendarResponse(
    DateOnly RestaurantLocalDate,
    string Timezone,
    IReadOnlyList<BirthdayGuestDto> Birthdays);

public interface IBirthdayService
{
    Task<BirthdayCalendarResponse> GetCalendarAsync(string range, int? month, CancellationToken ct);
    Task<int> ProcessDailyRemindersForRestaurantAsync(Guid restaurantId, CancellationToken ct);
}

public interface IBirthdayCheckJob
{
    Task ExecuteAsync(CancellationToken ct);
}

public sealed class BirthdayService : IBirthdayService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IDateTimeProvider _clock;

    public BirthdayService(IAppDbContext db, ITenantContext tenantContext, IDateTimeProvider clock)
    {
        _db = db;
        _tenantContext = tenantContext;
        _clock = clock;
    }

    public async Task<BirthdayCalendarResponse> GetCalendarAsync(string range, int? month, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var restaurant = await _db.Restaurants.AsNoTracking().FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        var localToday = GetLocalDate(_clock.UtcNow, restaurant.Timezone);
        var targetYear = localToday.Year;

        var guests = await _db.Guests.AsNoTracking()
            .Where(g => g.Status == GuestStatus.Active && g.BirthMonth != null && g.BirthDay != null)
            .Select(g => new
            {
                g.Id,
                g.GuestCode,
                g.FullName,
                g.PhoneE164,
                BirthMonth = g.BirthMonth!.Value,
                BirthDay = g.BirthDay!.Value,
                g.WhatsAppOptIn,
                g.TotalVisits
            })
            .ToListAsync(ct);

        var redeemedGuestIds = (await _db.BirthdayRedemptions.AsNoTracking()
            .Where(r => r.RedemptionYear == targetYear && r.Status == RedemptionStatus.Redeemed)
            .Select(r => r.GuestId)
            .Distinct()
            .ToListAsync(ct))
            .ToHashSet();

        var normalizedRange = (range ?? "week").Trim().ToLowerInvariant();
        var results = new List<BirthdayGuestDto>();

        foreach (var g in guests)
        {
            var nextBday = ResolveNextBirthday(localToday, g.BirthMonth, g.BirthDay);
            var daysUntil = nextBday.DayNumber - localToday.DayNumber;

            bool matches = normalizedRange switch
            {
                "today" => daysUntil == 0,
                "week" => daysUntil is >= 0 and <= 7,
                "month" => month.HasValue ? g.BirthMonth == month.Value : g.BirthMonth == localToday.Month,
                _ => daysUntil is >= 0 and <= 30
            };

            if (!matches) continue;

            var displayDate = normalizedRange == "month"
                ? ResolveBirthdayInYear(targetYear, g.BirthMonth, g.BirthDay)
                : nextBday;

            results.Add(new BirthdayGuestDto(
                g.Id,
                g.GuestCode,
                g.FullName,
                g.PhoneE164,
                g.BirthMonth,
                g.BirthDay,
                displayDate,
                displayDate.DayNumber - localToday.DayNumber,
                g.WhatsAppOptIn,
                g.TotalVisits,
                redeemedGuestIds.Contains(g.Id)));
        }

        var ordered = results
            .OrderBy(r => r.UpcomingBirthdayDate)
            .ThenBy(r => r.FullName)
            .ToList();

        return new BirthdayCalendarResponse(localToday, restaurant.Timezone, ordered);
    }

    public async Task<int> ProcessDailyRemindersForRestaurantAsync(Guid restaurantId, CancellationToken ct)
    {
        var restaurant = await _db.Restaurants.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == restaurantId, ct);
        if (restaurant is null || restaurant.Status == RestaurantStatus.Suspended) return 0;

        var utcNow = _clock.UtcNow;
        var tz = TimeZoneInfo.FindSystemTimeZoneById(restaurant.Timezone);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz);

        if (localNow.Hour != restaurant.BirthdayGreetingHourLocal)
        {
            return 0;
        }

        var localToday = DateOnly.FromDateTime(localNow);
        var isLeapYear = DateTime.IsLeapYear(localToday.Year);

        var birthdayGuests = await _db.Guests.AsNoTracking()
            .Where(g => g.Status == GuestStatus.Active && g.BirthMonth != null && g.BirthDay != null)
            .Where(g =>
                (g.BirthMonth == localToday.Month && g.BirthDay == localToday.Day) ||
                (!isLeapYear && localToday.Month == 2 && localToday.Day == 28 && g.BirthMonth == 2 && g.BirthDay == 29))
            .Select(g => new { g.Id, g.WhatsAppOptIn })
            .ToListAsync(ct);

        if (birthdayGuests.Count == 0) return 0;

        var existingKeys = (await _db.BirthdayReminderDispatches.AsNoTracking()
            .Where(d => d.BirthdayYear == localToday.Year)
            .Select(d => d.IdempotencyKey)
            .ToListAsync(ct))
            .ToHashSet(StringComparer.Ordinal);

        var created = 0;
        foreach (var g in birthdayGuests)
        {
            var key = $"bday:{restaurantId}:{g.Id}:{localToday.Year}";
            if (existingKeys.Contains(key)) continue;

            _db.BirthdayReminderDispatches.Add(new BirthdayReminderDispatch
            {
                RestaurantId = restaurantId,
                GuestId = g.Id,
                BirthdayYear = localToday.Year,
                IdempotencyKey = key,
                Channel = g.WhatsAppOptIn ? "WhatsAppPending" : "DashboardReminder",
                ScheduledAtUtc = utcNow
            });
            created++;
        }

        if (created > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        return created;
    }

    public static DateOnly GetLocalDate(DateTime utcNow, string timezoneId)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz));
    }

    public static DateOnly ResolveBirthdayInYear(int year, short month, short day)
    {
        var effectiveDay = (month == 2 && day == 29 && !DateTime.IsLeapYear(year)) ? 28 : day;
        return new DateOnly(year, month, effectiveDay);
    }

    private static DateOnly ResolveNextBirthday(DateOnly localToday, short month, short day)
    {
        var thisYear = ResolveBirthdayInYear(localToday.Year, month, day);
        return thisYear >= localToday ? thisYear : ResolveBirthdayInYear(localToday.Year + 1, month, day);
    }
}
