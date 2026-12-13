using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using HelloGuest.API.Authorization;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Enums;
using HelloGuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Serilog.Context;

namespace HelloGuest.API.Middleware;

public sealed class TenantResolutionMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        AppDbContext db,
        IMutableTenantContext tenantContext,
        HttpCurrentUser currentUser)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString();
        currentUser.SetIpOnly(ip);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var subValue = context.User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            var email = context.User.FindFirstValue(JwtRegisteredClaimNames.Email)
                ?? context.User.FindFirstValue(ClaimTypes.Email)
                ?? string.Empty;
            var isSa = string.Equals(context.User.FindFirstValue("is_sa"), "true", StringComparison.OrdinalIgnoreCase);

            if (!Guid.TryParse(subValue, out var userId))
            {
                throw new UnauthorizedException("INVALID_TOKEN", "Authenticated user identifier is invalid.");
            }

            var user = await db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, context.RequestAborted);
            if (user is null)
            {
                throw new UnauthorizedException("USER_INACTIVE", "User account is inactive.");
            }

            var tidClaim = context.User.FindFirstValue("tid");
            var isAdminRoute = context.Request.Path.StartsWithSegments("/api/admin");

            if (isSa && isAdminRoute)
            {
                tenantContext.SetSuperAdminScope();
                currentUser.Initialize(userId, email, true, null, RoleNames.SuperAdmin, [Permissions.PlatformManage], [], ip);
            }
            else if (Guid.TryParse(tidClaim, out var restaurantId))
            {
                var membership = await db.RestaurantUsers
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Include(ru => ru.Restaurant)
                    .Include(ru => ru.Role)
                        .ThenInclude(r => r.RolePermissions)
                            .ThenInclude(rp => rp.Permission)
                    .FirstOrDefaultAsync(ru => ru.UserId == userId && ru.RestaurantId == restaurantId && ru.IsActive, context.RequestAborted);

                if (membership is null)
                {
                    throw new ForbiddenException("TENANT_MEMBERSHIP_REVOKED", "Access to this restaurant is no longer active.");
                }

                if (membership.Restaurant.Status == RestaurantStatus.Suspended)
                {
                    throw new ForbiddenException("RESTAURANT_SUSPENDED", "This restaurant account has been suspended.");
                }

                var perms = membership.Role.RolePermissions.Select(rp => rp.Permission.Code).ToList();
                var branches = string.IsNullOrWhiteSpace(membership.AssignedBranchIdsJson)
                    ? []
                    : JsonSerializer.Deserialize<Guid[]>(membership.AssignedBranchIdsJson) ?? [];

                tenantContext.SetTenant(restaurantId);
                currentUser.Initialize(userId, email, user.IsSuperAdmin, restaurantId, membership.Role.Name, perms, branches, ip);
            }
            else if (user.IsSuperAdmin)
            {
                currentUser.Initialize(userId, email, true, null, RoleNames.SuperAdmin, [Permissions.PlatformManage], [], ip);
            }
        }

        using (LogContext.PushProperty("RestaurantId", currentUser.RestaurantId))
        using (LogContext.PushProperty("UserId", currentUser.UserId))
        using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
        using (LogContext.PushProperty("TraceId", context.TraceIdentifier))
        {
            await _next(context);
        }
    }
}

public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        context.Response.Headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=(self)";
        await _next(context);
    }
}
