using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Reports;

public sealed record PilotKpiItemDto(
    string Key,
    string Label,
    decimal? ActualValue,
    string Unit,
    decimal TargetValue,
    bool IsTelemetryAvailable,
    long? Numerator,
    long? Denominator,
    string Definition,
    string? AvailabilityNote);

public sealed record StaffFeedbackDto(
    Guid Id,
    Guid? BranchId,
    string? BranchName,
    int OverallRating,
    int? EaseOfUseRating,
    string? Comment,
    DateTime SubmittedAtUtc);

public sealed record SubmitStaffFeedbackRequest(
    Guid? BranchId,
    int OverallRating,
    int? EaseOfUseRating,
    string? Comment);

public sealed record PilotKpiReportDto(
    int WindowDays,
    DateTime PeriodStartUtc,
    DateTime PeriodEndUtc,
    IReadOnlyList<PilotKpiItemDto> Kpis,
    IReadOnlyList<StaffFeedbackDto> RecentFeedback);

public sealed class SubmitStaffFeedbackValidator : AbstractValidator<SubmitStaffFeedbackRequest>
{
    public SubmitStaffFeedbackValidator()
    {
        RuleFor(x => x.OverallRating).InclusiveBetween(1, 5);
        RuleFor(x => x.EaseOfUseRating).InclusiveBetween(1, 5).When(x => x.EaseOfUseRating.HasValue);
        RuleFor(x => x.Comment).MaximumLength(1000);
    }
}

public interface IPilotAnalyticsService
{
    Task<PilotKpiReportDto> GetPilotKpisAsync(Guid? branchId, int windowDays, CancellationToken ct);
    Task<StaffFeedbackDto> SubmitStaffFeedbackAsync(SubmitStaffFeedbackRequest request, CancellationToken ct);
}

public sealed class PilotAnalyticsService : IPilotAnalyticsService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public PilotAnalyticsService(
        IAppDbContext db,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
    }

    public async Task<PilotKpiReportDto> GetPilotKpisAsync(Guid? branchId, int windowDays, CancellationToken ct)
    {
        windowDays = Math.Clamp(windowDays, 7, 365);
        var utcNow = _clock.UtcNow;
        var periodStartUtc = utcNow.AddDays(-windowDays);

        var guestsQuery = _db.Guests.AsNoTracking().Where(g => g.Status == GuestStatus.Active);
        if (branchId.HasValue)
        {
            guestsQuery = guestsQuery.Where(g => g.RegisteredBranchId == branchId.Value);
        }
        var registeredGuests = await guestsQuery.LongCountAsync(ct);

        var redemptionsQuery = _db.BirthdayRedemptions.AsNoTracking()
            .Where(r => r.Status == RedemptionStatus.Redeemed && r.RedeemedAtUtc >= periodStartUtc);
        if (branchId.HasValue)
        {
            redemptionsQuery = redemptionsQuery.Where(r => r.BranchId == branchId.Value);
        }
        var redemptionsCount = await redemptionsQuery.LongCountAsync(ct);

        var visitsQuery = _db.GuestVisits.AsNoTracking()
            .Where(v => v.VisitedAtUtc >= periodStartUtc);
        if (branchId.HasValue)
        {
            visitsQuery = visitsQuery.Where(v => v.BranchId == branchId.Value);
        }

        var guestVisitCountsInWindow = await visitsQuery
            .GroupBy(v => v.GuestId)
            .Select(g => g.Count())
            .ToListAsync(ct);

        long activeVisitingGuests = guestVisitCountsInWindow.Count;
        long repeatVisitingGuests = guestVisitCountsInWindow.Count(c => c >= 2);
        decimal repeatRate = activeVisitingGuests == 0
            ? 0m
            : Math.Round(repeatVisitingGuests * 100m / activeVisitingGuests, 1);

        var feedbackQuery = _db.StaffFeedbacks.AsNoTracking()
            .Include(f => f.Branch)
            .Where(f => f.SubmittedAtUtc >= periodStartUtc);
        if (branchId.HasValue)
        {
            feedbackQuery = feedbackQuery.Where(f => f.BranchId == branchId.Value);
        }

        var feedbackList = await feedbackQuery
            .OrderByDescending(f => f.SubmittedAtUtc)
            .ToListAsync(ct);

        decimal? avgRating = feedbackList.Count == 0
            ? null
            : Math.Round((decimal)feedbackList.Average(f => f.OverallRating), 2);

        var recentFeedback = feedbackList.Take(10)
            .Select(f => new StaffFeedbackDto(
                f.Id, f.BranchId, f.Branch?.Name,
                f.OverallRating, f.EaseOfUseRating, f.Comment, f.SubmittedAtUtc))
            .ToList();

        var kpis = new List<PilotKpiItemDto>
        {
            new(
                "registered_guests",
                "Registered Guests",
                registeredGuests,
                "guests",
                250m,
                true,
                registeredGuests,
                null,
                "Count of distinct active (non-deleted) guest profiles.",
                null),
            new(
                "birthday_redemptions",
                "Birthday Reward Redemptions",
                redemptionsCount,
                "redemptions",
                15m,
                true,
                redemptionsCount,
                null,
                $"Count of verified, non-voided birthday reward redemptions in the last {windowDays} days.",
                null),
            new(
                "repeat_customer_activity",
                "Repeat Customer Activity",
                repeatRate,
                "%",
                20m,
                true,
                repeatVisitingGuests,
                activeVisitingGuests,
                $"Distinct guests with >= 2 visits divided by distinct visiting guests over the last {windowDays} days.",
                null),
            new(
                "staff_satisfaction",
                "Staff Satisfaction",
                avgRating,
                "/5",
                4.5m,
                avgRating.HasValue,
                feedbackList.Count,
                5,
                $"Average of submitted staff usability ratings (1-5) over the last {windowDays} days.",
                avgRating.HasValue ? null : "No staff feedback ratings submitted yet."),
            new(
                "whatsapp_read_rate",
                "WhatsApp Read Rate",
                null,
                "%",
                70m,
                false,
                null,
                null,
                "Messages marked Read divided by messages with Delivered/Read webhook telemetry.",
                "Pending Phase 3: Official Meta WhatsApp Business Platform webhook telemetry."),
            new(
                "reservation_enquiries",
                "Reservation Enquiries",
                null,
                "enquiries",
                30m,
                false,
                null,
                null,
                "Count of reservation enquiries recorded in the measurement period.",
                "Pending Phase 4: Table Reservation Management module.")
        };

        return new PilotKpiReportDto(windowDays, periodStartUtc, utcNow, kpis, recentFeedback);
    }

    public async Task<StaffFeedbackDto> SubmitStaffFeedbackAsync(SubmitStaffFeedbackRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        string? branchName = null;

        if (request.BranchId.HasValue)
        {
            if (!_currentUser.CanAccessBranch(request.BranchId.Value))
            {
                throw new ForbiddenException("BRANCH_ACCESS_DENIED", "You are not assigned to this branch.");
            }

            var branch = await _db.Branches.AsNoTracking()
                .FirstOrDefaultAsync(b => b.Id == request.BranchId.Value && b.IsActive, ct)
                ?? throw new NotFoundException("BRANCH_NOT_FOUND", "Branch not found.");
            branchName = branch.Name;
        }

        var entity = new StaffFeedback
        {
            RestaurantId = restaurantId,
            BranchId = request.BranchId,
            SubmittedByUserId = _currentUser.UserId ?? Guid.Empty,
            OverallRating = request.OverallRating,
            EaseOfUseRating = request.EaseOfUseRating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            SubmittedAtUtc = _clock.UtcNow
        };

        _db.StaffFeedbacks.Add(entity);
        _audit.Record("Pilot.StaffFeedbackSubmitted", nameof(StaffFeedback), entity.Id.ToString(), new { entity.OverallRating });
        await _db.SaveChangesAsync(ct);

        return new StaffFeedbackDto(
            entity.Id, entity.BranchId, branchName,
            entity.OverallRating, entity.EaseOfUseRating, entity.Comment, entity.SubmittedAtUtc);
    }
}
