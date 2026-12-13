using FluentValidation;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Application.Modules.Dashboard;
using HelloGuest.Application.Modules.Rewards;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/birthdays")]
[Authorize(Policy = Permissions.BirthdaysRead)]
public sealed class BirthdaysController : ControllerBase
{
    private readonly IBirthdayService _service;

    public BirthdaysController(IBirthdayService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<BirthdayCalendarResponse>> GetCalendar(
        [FromQuery] string range = "week",
        [FromQuery] int? month = null,
        CancellationToken ct = default) =>
        Ok(await _service.GetCalendarAsync(range, month, ct));
}

[ApiController]
[Route("api/rewards")]
[Authorize]
public sealed class RewardsController : ControllerBase
{
    private readonly IRewardService _service;

    public RewardsController(IRewardService service) => _service = service;

    [HttpGet]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<IReadOnlyList<BirthdayRewardDto>>> List(CancellationToken ct) =>
        Ok(await _service.ListAsync(ct));

    [HttpPost]
    [Authorize(Policy = Permissions.RewardsConfigure)]
    public async Task<ActionResult<BirthdayRewardDto>> Create(
        [FromBody] SaveBirthdayRewardRequest request,
        [FromServices] IValidator<SaveBirthdayRewardRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(List), new { id = created.Id }, created);
    }

    [HttpPut("{rewardId:guid}")]
    [Authorize(Policy = Permissions.RewardsConfigure)]
    public async Task<ActionResult<BirthdayRewardDto>> Update(
        Guid rewardId,
        [FromBody] SaveBirthdayRewardRequest request,
        [FromServices] IValidator<SaveBirthdayRewardRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        return Ok(await _service.UpdateAsync(rewardId, request, ct));
    }

    [HttpGet("eligible/{guestId:guid}")]
    [Authorize(Policy = Permissions.RewardsRedeem)]
    public async Task<ActionResult<IReadOnlyList<EligibleBirthdayRewardDto>>> GetEligibleForGuest(
        Guid guestId,
        [FromQuery] Guid? branchId,
        CancellationToken ct) =>
        Ok(await _service.GetEligibleRewardsForGuestAsync(guestId, branchId, ct));
}

[ApiController]
[Route("api/redemptions")]
[Authorize(Policy = Permissions.RewardsRedeem)]
public sealed class RedemptionsController : ControllerBase
{
    private readonly IRewardService _service;

    public RedemptionsController(IRewardService service) => _service = service;

    [HttpPost]
    public async Task<ActionResult<RedemptionResultDto>> Redeem([FromBody] RedeemRewardRequest request, CancellationToken ct) =>
        Ok(await _service.RedeemAsync(request, ct));
}

[ApiController]
[Route("api/dashboard")]
[Authorize(Policy = Permissions.DashboardRead)]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _service;

    public DashboardController(IDashboardService service) => _service = service;

    [HttpGet("summary")]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(
        [FromQuery] Guid? branchId,
        [FromQuery] int days = 30,
        CancellationToken ct = default) =>
        Ok(await _service.GetSummaryAsync(branchId, days, ct));
}
