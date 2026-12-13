using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Hangfire.Dashboard;
using HelloGuest.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace HelloGuest.API.Authorization;

public sealed class SuperAdminHangfireAuthFilter : IDashboardAuthorizationFilter
{
    public const string HangfireCookieName = "hg_hangfire";

    public bool Authorize(DashboardContext context)
    {
        var httpContext = context.GetHttpContext();

        if (httpContext.User.Identity?.IsAuthenticated == true &&
            string.Equals(httpContext.User.FindFirst("is_sa")?.Value, "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!httpContext.Request.Cookies.TryGetValue(HangfireCookieName, out var token) ||
            string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            var jwtOpts = httpContext.RequestServices.GetRequiredService<IOptions<JwtOptions>>().Value;
            var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOpts.SigningKey)),
                ValidateIssuer = true,
                ValidIssuer = jwtOpts.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOpts.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(15)
            }, out _);

            return string.Equals(principal.FindFirst("is_sa")?.Value, "true", StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(principal.FindFirst("scope")?.Value, "hangfire_dashboard", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }
}
