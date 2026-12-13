using FluentValidation;
using HelloGuest.Application.Common.Models;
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
    private readonly ISystemLogQueryService _logs;

    public ReportsController(IPilotAnalyticsService service, ISystemLogQueryService logs)
    {
        _service = service;
        _logs = logs;
    }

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

    [HttpGet("logs")]
    [Authorize(Policy = Permissions.ReportsRead)]
    public async Task<ActionResult<PagedResult<SystemLogDto>>> GetTenantLogs(
        [FromQuery] string? level,
        [FromQuery] string? eventName,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default) =>
        Ok(await _logs.QueryForTenantAsync(
            new SystemLogQuery(level, eventName, search, null, page, pageSize), ct));
}
