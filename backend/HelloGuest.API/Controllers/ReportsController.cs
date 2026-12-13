using FluentValidation;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public sealed class ReportsController : ControllerBase
{
    private readonly IPilotAnalyticsService _service;

    public ReportsController(IPilotAnalyticsService service) => _service = service;

    [HttpGet("pilot-kpis")]
    [Authorize(Policy = Permissions.DashboardRead)]
    public async Task<ActionResult<PilotKpiReportDto>> GetPilotKpis(
        [FromQuery] Guid? branchId,
        [FromQuery] int windowDays = 30,
        CancellationToken ct = default) =>
        Ok(await _service.GetPilotKpisAsync(branchId, windowDays, ct));

    [HttpPost("staff-feedback")]
    [Authorize(Policy = Permissions.DashboardRead)]
    public async Task<ActionResult<StaffFeedbackDto>> SubmitStaffFeedback(
        [FromBody] SubmitStaffFeedbackRequest request,
        [FromServices] IValidator<SubmitStaffFeedbackRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.SubmitStaffFeedbackAsync(request, ct);
        return Created(string.Empty, created);
    }
}
