using HelloGuest.Application.Common.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/uploads")]
public sealed class UploadsController : ControllerBase
{
    private readonly ILogoStorageService _storage;

    public UploadsController(ILogoStorageService storage) => _storage = storage;

    [HttpGet("logos/{restaurantId:guid}/{fileName}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetLogo(Guid restaurantId, string fileName, CancellationToken ct)
    {
        var opened = await _storage.OpenLogoAsync(restaurantId, fileName, ct);
        if (opened is null)
        {
            return NotFound();
        }

        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(opened.Value.Stream, opened.Value.ContentType);
    }
}
