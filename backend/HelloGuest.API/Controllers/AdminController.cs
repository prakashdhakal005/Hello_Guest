using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentValidation;
using HelloGuest.API.Authorization;
using HelloGuest.Application.Common.Models;
using HelloGuest.Application.Common.Security;
using HelloGuest.Application.Modules.Admin;
using HelloGuest.Application.Modules.Reports;
using HelloGuest.Domain.Enums;
using HelloGuest.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Policies.SuperAdminOnly)]
public sealed class AdminController : ControllerBase
{
    private readonly IPlatformAdminService _service;
    private readonly ISystemLogQueryService _logs;

    public AdminController(IPlatformAdminService service, ISystemLogQueryService logs)
    {
        _service = service;
        _logs = logs;
    }

    [HttpGet("restaurants")]
    public async Task<ActionResult<IReadOnlyList<PlatformRestaurantDto>>> List(CancellationToken ct) =>
        Ok(await _service.ListRestaurantsAsync(ct));

    [HttpPost("restaurants")]
    public async Task<ActionResult<PlatformRestaurantDto>> Create(
        [FromBody] CreateTenantRestaurantRequest request,
        [FromServices] IValidator<CreateTenantRestaurantRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var created = await _service.CreateRestaurantAsync(request, ct);
        return CreatedAtAction(nameof(List), new { id = created.Id }, created);
    }

    [HttpPost("restaurants/{restaurantId:guid}/logo")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<object>> UploadLogo(Guid restaurantId, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { code = "FILE_REQUIRED", message = "Please select an image file." });
        }

        await using var stream = file.OpenReadStream();
        var logoUrl = await _service.UploadRestaurantLogoAsync(restaurantId, stream, file.FileName, ct);
        return Ok(new { logoUrl });
    }

    public sealed record UpdateStatusRequest(RestaurantStatus Status);

    [HttpPatch("restaurants/{restaurantId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid restaurantId,
        [FromBody] UpdateStatusRequest request,
        CancellationToken ct)
    {
        await _service.SetRestaurantStatusAsync(restaurantId, request.Status, ct);
        return NoContent();
    }

    [HttpGet("logs")]
    public async Task<ActionResult<PagedResult<SystemLogDto>>> GetLogs(
        [FromQuery] string? level,
        [FromQuery] string? eventName,
        [FromQuery] string? search,
        [FromQuery] Guid? restaurantId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default) =>
        Ok(await _logs.QueryAllForPlatformAsync(
            new SystemLogQuery(level, eventName, search, restaurantId, page, pageSize), ct));

    [HttpPost("hangfire-session")]
    public IActionResult CreateHangfireSession(
        [FromServices] IOptions<JwtOptions> jwtOptions,
        [FromServices] IConfiguration configuration)
    {
        var opts = jwtOptions.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(opts.SigningKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(30);

        var token = new JwtSecurityToken(
            issuer: opts.Issuer,
            audience: opts.Audience,
            claims:
            [
                new Claim("is_sa", "true"),
                new Claim("scope", "hangfire_dashboard")
            ],
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: creds);

        var jwt = new JwtSecurityTokenHandler().WriteToken(token);
        var secure = configuration.GetValue("Auth:CookieSecure", true);

        Response.Cookies.Append(SuperAdminHangfireAuthFilter.HangfireCookieName, jwt, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/hangfire",
            Expires = expires
        });

        return Ok(new { dashboardUrl = "/hangfire", expiresAtUtc = expires });
    }
}
