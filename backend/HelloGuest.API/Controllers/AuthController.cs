using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelloGuest.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    public const string RefreshCookieName = "hg_refresh";
    private readonly IAuthService _authService;
    private readonly ICurrentUser _currentUser;
    private readonly IConfiguration _configuration;

    public AuthController(IAuthService authService, ICurrentUser currentUser, IConfiguration configuration)
    {
        _authService = authService;
        _currentUser = currentUser;
        _configuration = configuration;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthTokenResponse>> Login(
        [FromBody] LoginRequest request,
        [FromServices] IValidator<LoginRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var result = await _authService.LoginAsync(request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        SetRefreshCookie(result.RefreshTokenRaw, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AuthTokenResponse>> Refresh(CancellationToken ct)
    {
        if (!Request.Headers.TryGetValue("X-Requested-With", out var header) || header != "XMLHttpRequest")
        {
            return BadRequest(new { code = "CSRF_HEADER_REQUIRED", message = "Missing required CSRF protection header." });
        }

        Request.Cookies.TryGetValue(RefreshCookieName, out var rawToken);
        var result = await _authService.RefreshAsync(rawToken ?? string.Empty, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        SetRefreshCookie(result.RefreshTokenRaw, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        Request.Cookies.TryGetValue(RefreshCookieName, out var rawToken);
        await _authService.LogoutAsync(rawToken, ct);
        Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTime.UtcNow.AddDays(-1)));
        return NoContent();
    }

    [HttpPost("switch-restaurant")]
    [Authorize]
    public async Task<ActionResult<AuthTokenResponse>> SwitchRestaurant(
        [FromBody] SwitchRestaurantRequest request,
        CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var result = await _authService.SwitchRestaurantAsync(userId, request.RestaurantId, _currentUser.IpAddress, ct);
        SetRefreshCookie(result.RefreshTokenRaw, result.RefreshTokenExpiresAtUtc);
        return Ok(result.Response);
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        [FromServices] IValidator<ChangePasswordRequest> validator,
        CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(request, ct);
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        await _authService.ChangePasswordAsync(userId, request, ct);
        Response.Cookies.Delete(RefreshCookieName, BuildCookieOptions(DateTime.UtcNow.AddDays(-1)));
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken ct)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return Ok(await _authService.GetMeAsync(userId, _currentUser.RestaurantId, ct));
    }

    private void SetRefreshCookie(string rawToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, rawToken, BuildCookieOptions(expiresAtUtc));
    }

    private CookieOptions BuildCookieOptions(DateTime expiresAtUtc)
    {
        var secure = _configuration.GetValue("Auth:CookieSecure", true);
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = secure ? SameSiteMode.Strict : SameSiteMode.Lax,
            Path = "/api/auth",
            Expires = expiresAtUtc
        };
    }
}
