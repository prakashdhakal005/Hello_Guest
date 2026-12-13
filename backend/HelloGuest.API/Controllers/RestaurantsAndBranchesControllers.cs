using FluentValidation;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Branches;
using HelloGuest.Application.Modules.Restaurants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/restaurants")]
[Authorize]
public sealed class RestaurantsController : ControllerBase
{
    private readonly IRestaurantService _service;

    public RestaurantsController(IRestaurantService service) => _service = service;

    [HttpGet("current")]
    public async Task<ActionResult<RestaurantProfileDto>> GetCurrent(CancellationToken ct) =>
        Ok(await _service.GetCurrentAsync(ct));

    [HttpPut("current")]
    [Authorize(Policy = Permissions.RestaurantManage)]
    public async Task<ActionResult<RestaurantProfileDto>> UpdateCurrent(
        [FromBody] UpdateRestaurantProfileRequest request,
        [FromServices] IValidator<UpdateRestaurantProfileRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        return Ok(await _service.UpdateCurrentAsync(request, ct));
    }

    [HttpPost("current/logo")]
    [Authorize(Policy = Permissions.RestaurantManage)]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<RestaurantProfileDto>> UploadLogo(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { code = "FILE_REQUIRED", message = "Please select an image file." });
        }

        await using var stream = file.OpenReadStream();
        return Ok(await _service.UpdateLogoAsync(stream, file.FileName, ct));
    }
}

[ApiController]
[Route("api/branches")]
[Authorize]
public sealed class BranchesController : ControllerBase
{
    private readonly IBranchService _service;

    public BranchesController(IBranchService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> List(CancellationToken ct) =>
        Ok(await _service.ListAsync(ct));

    [HttpPost]
    [Authorize(Policy = Permissions.BranchesManage)]
    public async Task<ActionResult<BranchDto>> Create(
        [FromBody] SaveBranchRequest request,
        [FromServices] IValidator<SaveBranchRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(List), new { id = created.Id }, created);
    }

    [HttpPut("{branchId:guid}")]
    [Authorize(Policy = Permissions.BranchesManage)]
    public async Task<ActionResult<BranchDto>> Update(
        Guid branchId,
        [FromBody] SaveBranchRequest request,
        [FromServices] IValidator<SaveBranchRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        return Ok(await _service.UpdateAsync(branchId, request, ct));
    }
}
