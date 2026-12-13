using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Rewards;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Rewards;

public sealed record BirthdayRewardDto(
    Guid Id,
    Guid? EligibleBranchId,
    string? EligibleBranchName,
    string Title,
    string? Description,
    RewardType RewardType,
    decimal DiscountValue,
    decimal? MinBillAmount,
    int ValidDaysBefore,
    int ValidDaysAfter,
    int MaxRedemptionsPerCycle,
    bool IsActive);

public sealed record SaveBirthdayRewardRequest(
    Guid? EligibleBranchId,
    string Title,
    string? Description,
    RewardType RewardType,
    decimal DiscountValue,
    decimal? MinBillAmount,
    int ValidDaysBefore,
    int ValidDaysAfter,
    int MaxRedemptionsPerCycle = 1,
    bool IsActive = true);

public sealed record EligibleBirthdayRewardDto(
    Guid RewardId,
    string Title,
    string? Description,
    RewardType RewardType,
    decimal DiscountValue,
    decimal? MinBillAmount,
    bool IsEligibleNow,
    string EligibilityReason,
    DateOnly? WindowStart,
    DateOnly? WindowEnd);

public sealed record RedeemRewardRequest(
    Guid GuestId,
    Guid RewardId,
    Guid BranchId,
    string? BillReference,
    decimal? BillAmount,
    string? Notes);

public sealed record RedemptionResultDto(
    Guid RedemptionId,
    Guid GuestId,
    Guid RewardId,
    string RewardTitle,
    int RedemptionYear,
    decimal DiscountApplied,
    DateTime RedeemedAtUtc);

public sealed class SaveBirthdayRewardValidator : AbstractValidator<SaveBirthdayRewardRequest>
{
    public SaveBirthdayRewardValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(160);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.DiscountValue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountValue).LessThanOrEqualTo(100)
            .When(x => x.RewardType == RewardType.PercentageDiscount);
        RuleFor(x => x.MinBillAmount).GreaterThanOrEqualTo(0).When(x => x.MinBillAmount.HasValue);
        RuleFor(x => x.ValidDaysBefore).InclusiveBetween(0, 30);
        RuleFor(x => x.ValidDaysAfter).InclusiveBetween(0, 60);
        RuleFor(x => x.MaxRedemptionsPerCycle).InclusiveBetween(1, 5);
    }
}

public interface IRewardService
{
    Task<IReadOnlyList<BirthdayRewardDto>> ListAsync(CancellationToken ct);
    Task<BirthdayRewardDto> CreateAsync(SaveBirthdayRewardRequest request, CancellationToken ct);
    Task<BirthdayRewardDto> UpdateAsync(Guid rewardId, SaveBirthdayRewardRequest request, CancellationToken ct);
    Task<IReadOnlyList<EligibleBirthdayRewardDto>> GetEligibleRewardsForGuestAsync(Guid guestId, Guid? branchId, CancellationToken ct);
    Task<RedemptionResultDto> RedeemAsync(RedeemRewardRequest request, CancellationToken ct);
}

public sealed class RewardService : IRewardService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public RewardService(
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

    public async Task<IReadOnlyList<BirthdayRewardDto>> ListAsync(CancellationToken ct)
    {
        return await _db.BirthdayRewards.AsNoTracking()
            .Include(r => r.EligibleBranch)
            .OrderByDescending(r => r.IsActive)
            .ThenBy(r => r.Title)
            .Select(r => new BirthdayRewardDto(
                r.Id, r.EligibleBranchId, r.EligibleBranch != null ? r.EligibleBranch.Name : null,
                r.Title, r.Description, r.RewardType, r.DiscountValue, r.MinBillAmount,
                r.ValidDaysBefore, r.ValidDaysAfter, r.MaxRedemptionsPerCycle, r.IsActive))
            .ToListAsync(ct);
    }

    public async Task<BirthdayRewardDto> CreateAsync(SaveBirthdayRewardRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        await ValidateBranchAsync(request.EligibleBranchId, ct);

        var reward = new BirthdayReward
        {
            RestaurantId = restaurantId,
            EligibleBranchId = request.EligibleBranchId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            RewardType = request.RewardType,
            DiscountValue = request.DiscountValue,
            MinBillAmount = request.MinBillAmount,
            ValidDaysBefore = request.ValidDaysBefore,
            ValidDaysAfter = request.ValidDaysAfter,
            MaxRedemptionsPerCycle = request.MaxRedemptionsPerCycle,
            IsActive = request.IsActive
        };

        _db.BirthdayRewards.Add(reward);
        _audit.Record("Reward.Created", nameof(BirthdayReward), reward.Id.ToString(), new { reward.Title });
        await _db.SaveChangesAsync(ct);

        return (await ListAsync(ct)).First(x => x.Id == reward.Id);
    }

    public async Task<BirthdayRewardDto> UpdateAsync(Guid rewardId, SaveBirthdayRewardRequest request, CancellationToken ct)
    {
        var reward = await _db.BirthdayRewards.FirstOrDefaultAsync(r => r.Id == rewardId, ct)
            ?? throw new NotFoundException("REWARD_NOT_FOUND", "Birthday reward not found.");

        await ValidateBranchAsync(request.EligibleBranchId, ct);

        reward.EligibleBranchId = request.EligibleBranchId;
        reward.Title = request.Title.Trim();
        reward.Description = request.Description?.Trim();
        reward.RewardType = request.RewardType;
        reward.DiscountValue = request.DiscountValue;
        reward.MinBillAmount = request.MinBillAmount;
        reward.ValidDaysBefore = request.ValidDaysBefore;
        reward.ValidDaysAfter = request.ValidDaysAfter;
        reward.MaxRedemptionsPerCycle = request.MaxRedemptionsPerCycle;
        reward.IsActive = request.IsActive;

        _audit.Record("Reward.Updated", nameof(BirthdayReward), reward.Id.ToString());
        await _db.SaveChangesAsync(ct);

        return (await ListAsync(ct)).First(x => x.Id == reward.Id);
    }

    public async Task<IReadOnlyList<EligibleBirthdayRewardDto>> GetEligibleRewardsForGuestAsync(Guid guestId, Guid? branchId, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var restaurant = await _db.Restaurants.AsNoTracking().FirstAsync(r => r.Id == restaurantId, ct);
        var guest = await _db.Guests.AsNoTracking().FirstOrDefaultAsync(g => g.Id == guestId, ct)
            ?? throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");

        var localToday = BirthdayService.GetLocalDate(_clock.UtcNow, restaurant.Timezone);
        var activeRewards = await _db.BirthdayRewards.AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Title)
            .ToListAsync(ct);

        if (!guest.BirthMonth.HasValue || !guest.BirthDay.HasValue)
        {
            return activeRewards.Select(r => new EligibleBirthdayRewardDto(
                r.Id, r.Title, r.Description, r.RewardType, r.DiscountValue, r.MinBillAmount,
                false, "Guest date of birth is not recorded.", null, null)).ToList();
        }

        var existingRedemptions = await _db.BirthdayRedemptions.AsNoTracking()
            .Where(x => x.GuestId == guestId && x.Status == RedemptionStatus.Redeemed)
            .ToListAsync(ct);

        var list = new List<EligibleBirthdayRewardDto>();
        foreach (var reward in activeRewards)
        {
            var eval = EvaluateReward(guest.BirthMonth.Value, guest.BirthDay.Value, localToday, reward, branchId, existingRedemptions);
            list.Add(eval);
        }

        return list;
    }

    public async Task<RedemptionResultDto> RedeemAsync(RedeemRewardRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var utcNow = _clock.UtcNow;

        if (!_currentUser.CanAccessBranch(request.BranchId))
        {
            throw new ForbiddenException("BRANCH_ACCESS_DENIED", "You are not assigned to this branch.");
        }

        var branchExists = await _db.Branches.AnyAsync(b => b.Id == request.BranchId && b.IsActive, ct);
        if (!branchExists)
        {
            throw new NotFoundException("BRANCH_NOT_FOUND", "Branch not found or inactive.");
        }

        var restaurant = await _db.Restaurants.AsNoTracking().FirstAsync(r => r.Id == restaurantId, ct);
        var guest = await _db.Guests.AsNoTracking().FirstOrDefaultAsync(g => g.Id == request.GuestId, ct)
            ?? throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");

        if (guest.Status != GuestStatus.Active)
        {
            throw new DomainException("GUEST_INACTIVE", "Guest is not active.", 403);
        }

        if (!guest.BirthMonth.HasValue || !guest.BirthDay.HasValue)
        {
            throw new DomainException("GUEST_DOB_MISSING", "Guest does not have a recorded birthday.", 400);
        }

        var reward = await _db.BirthdayRewards.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == request.RewardId && r.IsActive, ct)
            ?? throw new NotFoundException("REWARD_NOT_FOUND", "Birthday reward not found or inactive.");

        var localToday = BirthdayService.GetLocalDate(utcNow, restaurant.Timezone);
        var existingRedemptions = await _db.BirthdayRedemptions.AsNoTracking()
            .Where(x => x.GuestId == request.GuestId && x.RewardId == request.RewardId && x.Status == RedemptionStatus.Redeemed)
            .ToListAsync(ct);

        var (isEligible, reason, cycleYear, _, _) = EvaluateCycleAndEligibility(
            guest.BirthMonth.Value, guest.BirthDay.Value, localToday, reward, request.BranchId, existingRedemptions);

        if (!isEligible)
        {
            var code = reason.Contains("already redeemed", StringComparison.OrdinalIgnoreCase)
                ? "REWARD_ALREADY_REDEEMED"
                : "REWARD_NOT_ELIGIBLE";
            var status = code == "REWARD_ALREADY_REDEEMED" ? 409 : 400;
            throw new DomainException(code, reason, status);
        }

        if (reward.MinBillAmount.HasValue && (!request.BillAmount.HasValue || request.BillAmount.Value < reward.MinBillAmount.Value))
        {
            throw new DomainException(
                "MIN_BILL_NOT_MET",
                $"Minimum bill amount of ₹{reward.MinBillAmount.Value:0.##} is required for this offer.",
                400);
        }

        var discountApplied = CalculateDiscount(reward, request.BillAmount);

        var redemption = new BirthdayRedemption
        {
            RestaurantId = restaurantId,
            BranchId = request.BranchId,
            GuestId = request.GuestId,
            RewardId = request.RewardId,
            RedemptionYear = cycleYear,
            VerifiedByUserId = _currentUser.UserId ?? Guid.Empty,
            BillReference = request.BillReference?.Trim(),
            BillAmount = request.BillAmount,
            DiscountApplied = discountApplied,
            Status = RedemptionStatus.Redeemed,
            RedeemedAtUtc = utcNow,
            Notes = request.Notes?.Trim()
        };

        _db.BirthdayRedemptions.Add(redemption);
        _audit.Record("Reward.Redeemed", nameof(BirthdayRedemption), redemption.Id.ToString(),
            new { guest.GuestCode, reward.Title, cycleYear, discountApplied });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Unique partial index protects against concurrent double-redemptions
            throw new ConflictException("REWARD_ALREADY_REDEEMED", "This birthday reward has already been redeemed for this cycle.");
        }

        return new RedemptionResultDto(
            redemption.Id, guest.Id, reward.Id, reward.Title,
            redemption.RedemptionYear, redemption.DiscountApplied, redemption.RedeemedAtUtc);
    }

    private static EligibleBirthdayRewardDto EvaluateReward(
        short birthMonth,
        short birthDay,
        DateOnly localToday,
        BirthdayReward reward,
        Guid? branchId,
        List<BirthdayRedemption> existingRedemptions)
    {
        var (isEligible, reason, _, windowStart, windowEnd) = EvaluateCycleAndEligibility(
            birthMonth, birthDay, localToday, reward, branchId, existingRedemptions);

        return new EligibleBirthdayRewardDto(
            reward.Id, reward.Title, reward.Description, reward.RewardType,
            reward.DiscountValue, reward.MinBillAmount, isEligible, reason, windowStart, windowEnd);
    }

    private static (bool IsEligible, string Reason, int CycleYear, DateOnly WindowStart, DateOnly WindowEnd) EvaluateCycleAndEligibility(
        short birthMonth,
        short birthDay,
        DateOnly localToday,
        BirthdayReward reward,
        Guid? branchId,
        List<BirthdayRedemption> existingRedemptions)
    {
        // Check previous year, current year, and next year birthday windows to handle Dec/Jan crossover accurately
        int? matchedYear = null;
        DateOnly matchedStart = default;
        DateOnly matchedEnd = default;

        foreach (var candidateYear in new[] { localToday.Year - 1, localToday.Year, localToday.Year + 1 })
        {
            var bday = BirthdayService.ResolveBirthdayInYear(candidateYear, birthMonth, birthDay);
            var start = bday.AddDays(-reward.ValidDaysBefore);
            var end = bday.AddDays(reward.ValidDaysAfter);
            if (localToday >= start && localToday <= end)
            {
                matchedYear = candidateYear;
                matchedStart = start;
                matchedEnd = end;
                break;
            }
        }

        if (!matchedYear.HasValue)
        {
            var thisYearBday = BirthdayService.ResolveBirthdayInYear(localToday.Year, birthMonth, birthDay);
            return (false, "Outside birthday validity window.", localToday.Year,
                thisYearBday.AddDays(-reward.ValidDaysBefore), thisYearBday.AddDays(reward.ValidDaysAfter));
        }

        if (reward.EligibleBranchId.HasValue && branchId.HasValue && reward.EligibleBranchId.Value != branchId.Value)
        {
            return (false, "Offer is restricted to a different branch.", matchedYear.Value, matchedStart, matchedEnd);
        }

        var usedInCycle = existingRedemptions.Count(r => r.RewardId == reward.Id && r.RedemptionYear == matchedYear.Value);
        if (usedInCycle >= reward.MaxRedemptionsPerCycle)
        {
            return (false, $"Reward already redeemed ({usedInCycle}/{reward.MaxRedemptionsPerCycle}) for this birthday cycle.",
                matchedYear.Value, matchedStart, matchedEnd);
        }

        return (true, "Eligible for birthday redemption.", matchedYear.Value, matchedStart, matchedEnd);
    }

    private static decimal CalculateDiscount(BirthdayReward reward, decimal? billAmount) =>
        reward.RewardType switch
        {
            RewardType.PercentageDiscount when billAmount.HasValue =>
                Math.Round(billAmount.Value * (reward.DiscountValue / 100m), 2, MidpointRounding.AwayFromZero),
            RewardType.FixedAmountDiscount =>
                billAmount.HasValue ? Math.Min(billAmount.Value, reward.DiscountValue) : reward.DiscountValue,
            _ => 0m
        };

    private async Task ValidateBranchAsync(Guid? branchId, CancellationToken ct)
    {
        if (!branchId.HasValue) return;
        var exists = await _db.Branches.AnyAsync(b => b.Id == branchId.Value && b.IsActive, ct);
        if (!exists)
        {
            throw new NotFoundException("BRANCH_NOT_FOUND", "Selected eligible branch not found.");
        }
    }
}
