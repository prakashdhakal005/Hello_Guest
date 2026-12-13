using FluentValidation;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Admin;
using HelloGuest.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/admin/restaurants")]
[Authorize(Policy = Policies.SuperAdminOnly)]
public sealed class AdminController : ControllerBase
{
    private readonly IPlatformAdminService _service;

    public AdminController(IPlatformAdminService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PlatformRestaurantDto>>> List(CancellationToken ct) =>
        Ok(await _service.ListRestaurantsAsync(ct));

    [HttpPost]
    public async Task<ActionResult<PlatformRestaurantDto>> Create(
        [FromBody] CreateTenantRestaurantRequest request,
        [FromServices] IValidator<CreateTenantRestaurantRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.CreateRestaurantAsync(request, ct);
        return CreatedAtAction(nameof(List), new { id = created.Id }, created);
    }

    public sealed record UpdateStatusRequest(RestaurantStatus Status);

    [HttpPatch("{restaurantId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid restaurantId,
        [FromBody] UpdateStatusRequest request,
        CancellationToken ct)
    {
        await _service.SetRestaurantStatusAsync(restaurantId, request.Status, ct);
        return NoContent();
    }
}
