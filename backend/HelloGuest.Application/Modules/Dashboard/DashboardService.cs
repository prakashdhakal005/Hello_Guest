using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Application.Modules.Visits;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Dashboard;

public sealed record DailyVisitPointDto(DateOnly Date, int Count);

public sealed record DashboardSummaryDto(
    int TotalGuests,
    int NewGuestsInPeriod,
    int TotalVisitsInPeriod,
    int RepeatGuestsCount,
    decimal RepeatGuestRatePercent,
    int TodaysBirthdaysCount,
    int UpcomingBirthdays7DaysCount,
    int RedemptionsInPeriod,
    IReadOnlyList<DailyVisitPointDto> DailyVisits,
    IReadOnlyList<BirthdayGuestDto> TodaysBirthdays,
    IReadOnlyList<VisitListItemDto> RecentVisits);

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(Guid? branchId, int days, CancellationToken ct);
}

public sealed class DashboardService : IDashboardService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IBirthdayService _birthdayService;
    private readonly IDateTimeProvider _clock;

    public DashboardService(
        IAppDbContext db,
        ITenantContext tenantContext,
        IBirthdayService birthdayService,
        IDateTimeProvider clock)
    {
        _db = db;
        _tenantContext = tenantContext;
        _birthdayService = birthdayService;
        _clock = clock;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid? branchId, int days, CancellationToken ct)
    {
        days = Math.Clamp(days, 7, 90);
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var restaurant = await _db.Restaurants.AsNoTracking().FirstOrDefaultAsync(r => r.Id == restaurantId, ct)
            ?? throw new NotFoundException("RESTAURANT_NOT_FOUND", "Restaurant not found.");

        var utcNow = _clock.UtcNow;
        var periodStartUtc = utcNow.AddDays(-days);
        var tz = TimeZoneInfo.FindSystemTimeZoneById(restaurant.Timezone);
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz));

        var guestQuery = _db.Guests.AsNoTracking().Where(g => g.Status == GuestStatus.Active);
        if (branchId.HasValue)
        {
            guestQuery = guestQuery.Where(g => g.RegisteredBranchId == branchId.Value);
        }

        var totalGuests = await guestQuery.CountAsync(ct);
        var newGuests = await guestQuery.CountAsync(g => g.CreatedAtUtc >= periodStartUtc, ct);
        var repeatGuests = await guestQuery.CountAsync(g => g.TotalVisits >= 2, ct);
        var repeatRate = totalGuests == 0 ? 0m : Math.Round(repeatGuests * 100m / totalGuests, 1);

        var visitsQuery = _db.GuestVisits.AsNoTracking();
        if (branchId.HasValue)
        {
            visitsQuery = visitsQuery.Where(v => v.BranchId == branchId.Value);
        }

        var periodVisits = await visitsQuery
            .Where(v => v.VisitedAtUtc >= periodStartUtc)
            .Select(v => v.VisitedAtUtc)
            .ToListAsync(ct);

        var chartDays = Math.Min(days, 14);
        var chartStartDate = localToday.AddDays(-(chartDays - 1));
        var groupedByLocalDate = periodVisits
            .Select(v => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(v, tz)))
            .GroupBy(d => d)
            .ToDictionary(g => g.Key, g => g.Count());

        var dailySeries = Enumerable.Range(0, chartDays)
            .Select(offset =>
            {
                var date = chartStartDate.AddDays(offset);
                return new DailyVisitPointDto(date, groupedByLocalDate.GetValueOrDefault(date, 0));
            })
            .ToList();

        var redemptionsQuery = _db.BirthdayRedemptions.AsNoTracking()
            .Where(r => r.Status == RedemptionStatus.Redeemed && r.RedeemedAtUtc >= periodStartUtc);
        if (branchId.HasValue)
        {
            redemptionsQuery = redemptionsQuery.Where(r => r.BranchId == branchId.Value);
        }
        var redemptionsInPeriod = await redemptionsQuery.CountAsync(ct);

        var weekBirthdays = await _birthdayService.GetCalendarAsync("week", null, ct);
        var todaysBirthdays = weekBirthdays.Birthdays.Where(b => b.DaysUntilBirthday == 0).ToList();

        var recentVisits = await _db.GuestVisits.AsNoTracking()
            .Include(v => v.Guest)
            .Include(v => v.Branch)
            .Where(v => !branchId.HasValue || v.BranchId == branchId.Value)
            .OrderByDescending(v => v.VisitedAtUtc)
            .Take(8)
            .Select(v => new VisitListItemDto(
                v.Id, v.GuestId, v.Guest.GuestCode, v.Guest.FullName, v.Guest.PhoneE164,
                v.BranchId, v.Branch.Name, v.VisitSource.ToString(), v.VisitedAtUtc, v.Notes))
            .ToListAsync(ct);

        return new DashboardSummaryDto(
            totalGuests,
            newGuests,
            periodVisits.Count,
            repeatGuests,
            repeatRate,
            todaysBirthdays.Count,
            weekBirthdays.Birthdays.Count,
            redemptionsInPeriod,
            dailySeries,
            todaysBirthdays,
            recentVisits);
    }
}
