using HelloGuest.Application.Common.Models;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.GuestQr;
using HelloGuest.Application.Modules.Visits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/guest-qr")]
[Authorize]
public sealed class GuestQrController : ControllerBase
{
    private readonly IGuestQrService _service;

    public GuestQrController(IGuestQrService service) => _service = service;

    [HttpGet("{guestId:guid}")]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<QrTokenDto>> GetActive(Guid guestId, CancellationToken ct) =>
        Ok(await _service.GetActiveTokenAsync(guestId, ct));

    [HttpGet("{guestId:guid}/image.png")]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<IActionResult> GetPng(Guid guestId, CancellationToken ct)
    {
        var bytes = await _service.GetQrPngAsync(guestId, ct);
        return File(bytes, "image/png", $"guest-qr-{guestId}.png");
    }

    [HttpGet("{guestId:guid}/image.svg")]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<IActionResult> GetSvg(Guid guestId, CancellationToken ct)
    {
        var svg = await _service.GetQrSvgAsync(guestId, ct);
        return Content(svg, "image/svg+xml");
    }

    [HttpPost("{guestId:guid}/rotate")]
    [Authorize(Policy = Permissions.QrManage)]
    public async Task<ActionResult<QrTokenDto>> Rotate(Guid guestId, CancellationToken ct) =>
        Ok(await _service.RotateQrAsync(guestId, ct));

    [HttpPost("{guestId:guid}/revoke")]
    [Authorize(Policy = Permissions.QrManage)]
    public async Task<IActionResult> Revoke(Guid guestId, CancellationToken ct)
    {
        await _service.RevokeQrAsync(guestId, ct);
        return NoContent();
    }

    [HttpPost("verify")]
    [Authorize(Policy = Permissions.QrScan)]
    public async Task<ActionResult<QrVerificationResultDto>> Verify([FromBody] VerifyQrRequest request, CancellationToken ct) =>
        Ok(await _service.VerifyAsync(request, ct));
}

[ApiController]
[Route("api/guest-visits")]
[Authorize]
public sealed class GuestVisitsController : ControllerBase
{
    private readonly IVisitService _service;

    public GuestVisitsController(IVisitService service) => _service = service;

    [HttpGet]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<PagedResult<VisitListItemDto>>> List(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? guestId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default) =>
        Ok(await _service.ListAsync(branchId, guestId, page, pageSize, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.VisitsRecord)]
    public async Task<ActionResult<VisitListItemDto>> Record([FromBody] RecordVisitRequest request, CancellationToken ct) =>
        Ok(await _service.RecordVisitAsync(request, ct));
}
