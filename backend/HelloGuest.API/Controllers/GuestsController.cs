using FluentValidation;
using HelloGuest.Application.Common.Models;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/guests")]
[Authorize]
public sealed class GuestsController : ControllerBase
{
    private readonly IGuestService _service;

    public GuestsController(IGuestService service) => _service = service;

    [HttpGet]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<PagedResult<GuestSummaryDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] GuestStatus? status,
        [FromQuery] Guid? branchId,
        [FromQuery] string sortBy = "createdAt",
        [FromQuery] bool sortDesc = true,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _service.SearchAsync(
            new GuestSearchQuery(search, status, branchId, sortBy, sortDesc, page, pageSize), ct);
        return Ok(result);
    }

    [HttpGet("lookup")]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<GuestSummaryDto>> Lookup([FromQuery] string term, CancellationToken ct)
    {
        var guest = await _service.LookupAsync(term, ct);
        return guest is null ? NotFound() : Ok(guest);
    }

    [HttpGet("{guestId:guid}")]
    [Authorize(Policy = Permissions.GuestsRead)]
    public async Task<ActionResult<GuestDetailDto>> GetById(Guid guestId, CancellationToken ct) =>
        Ok(await _service.GetByIdAsync(guestId, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.GuestsWrite)]
    public async Task<ActionResult<GuestDetailDto>> Register(
        [FromBody] RegisterGuestRequest request,
        [FromServices] IValidator<RegisterGuestRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.RegisterAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { guestId = created.Guest.Id }, created);
    }

    [HttpPut("{guestId:guid}")]
    [Authorize(Policy = Permissions.GuestsWrite)]
    public async Task<ActionResult<GuestDetailDto>> Update(
        Guid guestId,
        [FromBody] UpdateGuestRequest request,
        [FromServices] IValidator<UpdateGuestRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        return Ok(await _service.UpdateAsync(guestId, request, ct));
    }

    [HttpGet("export")]
    [Authorize(Policy = Permissions.ReportsRead)]
    public async Task<IActionResult> ExportCsv(CancellationToken ct)
    {
        var bytes = await _service.ExportCsvAsync(ct);
        return File(bytes, "text/csv", $"hello-guest-directory-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpPost("import")]
    [Authorize(Policy = Permissions.GuestsWrite)]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<GuestImportResultDto>> ImportCsv(
        IFormFile file,
        [FromQuery] Guid? branchId,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { code = "FILE_REQUIRED", message = "Please upload a non-empty CSV file." });
        }

        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { code = "INVALID_FILE_TYPE", message = "Only .csv files are accepted." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await _service.ImportCsvAsync(stream, branchId, ct));
    }
}
