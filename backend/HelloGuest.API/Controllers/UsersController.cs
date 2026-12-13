using FluentValidation;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = Permissions.StaffManage)]
public sealed class UsersController : ControllerBase
{
    private readonly IStaffService _service;

    public UsersController(IStaffService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffMemberDto>>> List(CancellationToken ct) =>
        Ok(await _service.ListAsync(ct));

    [HttpPost]
    public async Task<ActionResult<StaffMemberDto>> Create(
        [FromBody] CreateStaffRequest request,
        [FromServices] IValidator<CreateStaffRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(List), new { id = created.RestaurantUserId }, created);
    }

    [HttpPut("{restaurantUserId:guid}")]
    public async Task<ActionResult<StaffMemberDto>> Update(
        Guid restaurantUserId,
        [FromBody] UpdateStaffRequest request,
        CancellationToken ct) =>
        Ok(await _service.UpdateAsync(restaurantUserId, request, ct));
}
