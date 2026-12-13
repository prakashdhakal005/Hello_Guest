using System.Text.Json;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Security;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Identity;
using HelloGuest.Domain.Entities.Platform;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HelloGuest.Application.Modules.Auth;

public interface IAuthService
{
    Task<AuthSessionResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct);
    Task<AuthSessionResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct);
    Task LogoutAsync(string? rawRefreshToken, CancellationToken ct);
    Task<AuthSessionResult> SwitchRestaurantAsync(Guid userId, Guid targetRestaurantId, string? ipAddress, CancellationToken ct);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct);
    Task<AuthUserDto> GetMeAsync(Guid userId, Guid? activeRestaurantId, CancellationToken ct);
}

public sealed class AuthService : IAuthService
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(14);

    private readonly IAppDbContext _db;
    private readonly IPasswordHasherService _passwordHasher;
    private readonly IJwtTokenService _jwtService;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IAppDbContext db,
        IPasswordHasherService passwordHasher,
        IJwtTokenService jwtService,
        IDateTimeProvider clock,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _clock = clock;
        _logger = logger;
    }

    public async Task<AuthSessionResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var utcNow = _clock.UtcNow;

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);

        if (user is null)
        {
            throw new UnauthorizedException("INVALID_CREDENTIALS", "Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException("ACCOUNT_DISABLED", "This user account has been deactivated.");
        }

        if (user.LockoutUntilUtc.HasValue && user.LockoutUntilUtc.Value > utcNow)
        {
            throw new DomainException("ACCOUNT_LOCKED", "Too many failed login attempts. Please try again later.", 429);
        }

        if (!_passwordHasher.VerifyPassword(user.PasswordHash, request.Password))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedLogins)
            {
                user.LockoutUntilUtc = utcNow.Add(LockoutDuration);
            }

            _db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = user.Id,
                Action = "Auth.LoginFailed",
                EntityType = nameof(User),
                EntityId = user.Id.ToString(),
                IpAddress = ipAddress,
                CreatedAtUtc = utcNow
            });
            await _db.SaveChangesAsync(ct);

            throw new UnauthorizedException("INVALID_CREDENTIALS", "Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutUntilUtc = null;
        user.LastLoginAtUtc = utcNow;

        var session = await BuildSessionAsync(user, request.RestaurantId, Guid.NewGuid(), ipAddress, ct);

        _db.AuditLogs.Add(new AuditLog
        {
            RestaurantId = session.Response.User.ActiveRestaurantId,
            ActorUserId = user.Id,
            Action = "Auth.LoginSucceeded",
            EntityType = nameof(User),
            EntityId = user.Id.ToString(),
            IpAddress = ipAddress,
            CreatedAtUtc = utcNow
        });

        await _db.SaveChangesAsync(ct);
        return session;
    }

    public async Task<AuthSessionResult> RefreshAsync(string rawRefreshToken, string? ipAddress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            throw new UnauthorizedException("INVALID_REFRESH_TOKEN", "Refresh token is missing.");
        }

        var utcNow = _clock.UtcNow;
        var hash = _jwtService.HashRefreshToken(rawRefreshToken);

        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var existing = await _db.RefreshTokens
                .Include(t => t.User)
                .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

            if (existing is null)
            {
                throw new UnauthorizedException("INVALID_REFRESH_TOKEN", "Invalid refresh session.");
            }

            // Reuse detection: if a previously rotated/revoked token is replayed, revoke entire family
            if (existing.IsRevoked)
            {
                _logger.LogWarning("Refresh token reuse detected for User {UserId}, Family {FamilyId}", existing.UserId, existing.FamilyId);

                var familyTokens = await _db.RefreshTokens
                    .Where(t => t.FamilyId == existing.FamilyId && t.RevokedAtUtc == null)
                    .ToListAsync(ct);

                foreach (var token in familyTokens)
                {
                    token.RevokedAtUtc = utcNow;
                    token.RevokedReason = "ReuseDetected";
                }

                _db.AuditLogs.Add(new AuditLog
                {
                    RestaurantId = existing.RestaurantId,
                    ActorUserId = existing.UserId,
                    Action = "Auth.RefreshTokenReuseDetected",
                    EntityType = nameof(RefreshToken),
                    EntityId = existing.FamilyId.ToString(),
                    IpAddress = ipAddress,
                    CreatedAtUtc = utcNow
                });

                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                throw new UnauthorizedException("TOKEN_REUSE_DETECTED", "Session compromised. Please log in again.");
            }

            if (existing.IsExpired(utcNow) || !existing.User.IsActive)
            {
                existing.RevokedAtUtc = utcNow;
                existing.RevokedReason = existing.IsExpired(utcNow) ? "Expired" : "UserInactive";
                await _db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                throw new UnauthorizedException("REFRESH_TOKEN_EXPIRED", "Session expired. Please log in again.");
            }

            var session = await BuildSessionAsync(existing.User, existing.RestaurantId, existing.FamilyId, ipAddress, ct);
            existing.RevokedAtUtc = utcNow;
            existing.RevokedReason = "Rotated";
            existing.ReplacedByTokenHash = _jwtService.HashRefreshToken(session.RefreshTokenRaw);

            await _db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return session;
        });
    }

    public async Task LogoutAsync(string? rawRefreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken)) return;

        var hash = _jwtService.HashRefreshToken(rawRefreshToken);
        var token = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || token.IsRevoked) return;

        token.RevokedAtUtc = _clock.UtcNow;
        token.RevokedReason = "Logout";
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthSessionResult> SwitchRestaurantAsync(Guid userId, Guid targetRestaurantId, string? ipAddress, CancellationToken ct)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new UnauthorizedException("USER_NOT_FOUND", "User not found.");

        var session = await BuildSessionAsync(user, targetRestaurantId, Guid.NewGuid(), ipAddress, ct);
        await _db.SaveChangesAsync(ct);
        return session;
    }

    public async Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var utcNow = _clock.UtcNow;
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new NotFoundException("USER_NOT_FOUND", "User not found.");

        if (!_passwordHasher.VerifyPassword(user.PasswordHash, request.CurrentPassword))
        {
            throw new DomainException("INVALID_CURRENT_PASSWORD", "Current password is incorrect.", 400);
        }

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

        var activeTokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAtUtc == null)
            .ToListAsync(ct);

        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = utcNow;
            token.RevokedReason = "PasswordChanged";
        }

        _db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = userId,
            Action = "Auth.PasswordChanged",
            EntityType = nameof(User),
            EntityId = userId.ToString(),
            CreatedAtUtc = utcNow
        });

        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthUserDto> GetMeAsync(Guid userId, Guid? activeRestaurantId, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct)
            ?? throw new UnauthorizedException("USER_NOT_FOUND", "User not found.");

        return await BuildUserDtoAsync(user, activeRestaurantId, ct);
    }

    private async Task<AuthSessionResult> BuildSessionAsync(
        User user,
        Guid? requestedRestaurantId,
        Guid familyId,
        string? ipAddress,
        CancellationToken ct)
    {
        var userDto = await BuildUserDtoAsync(user, requestedRestaurantId, ct);
        var (accessToken, expiresAtUtc) = _jwtService.GenerateAccessToken(
            user,
            userDto.ActiveRestaurantId,
            userDto.RoleName,
            userDto.Permissions);

        var rawRefresh = _jwtService.GenerateRefreshTokenRaw();
        var refreshExpires = _clock.UtcNow.Add(RefreshTokenLifetime);

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            RestaurantId = userDto.ActiveRestaurantId,
            FamilyId = familyId,
            TokenHash = _jwtService.HashRefreshToken(rawRefresh),
            CreatedAtUtc = _clock.UtcNow,
            ExpiresAtUtc = refreshExpires,
            CreatedByIp = ipAddress
        });

        return new AuthSessionResult(
            new AuthTokenResponse(accessToken, expiresAtUtc, userDto),
            rawRefresh,
            refreshExpires);
    }

    private async Task<AuthUserDto> BuildUserDtoAsync(User user, Guid? requestedRestaurantId, CancellationToken ct)
    {
        var memberships = await _db.RestaurantUsers
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(ru => ru.Restaurant)
            .Include(ru => ru.Role)
                .ThenInclude(r => r.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
            .Where(ru => ru.UserId == user.Id && ru.IsActive)
            .ToListAsync(ct);

        var restaurantDtos = memberships
            .Where(m => m.Restaurant.Status != RestaurantStatus.Suspended)
            .Select(m => new UserRestaurantDto(m.RestaurantId, m.Restaurant.Name, m.Restaurant.Slug, m.Role.Name))
            .ToList();

        if (user.IsSuperAdmin && requestedRestaurantId is null && memberships.Count == 0)
        {
            return new AuthUserDto(
                user.Id,
                user.Email,
                user.FullName,
                true,
                null,
                null,
                null,
                "Asia/Kolkata",
                RoleNames.SuperAdmin,
                [Permissions.PlatformManage],
                [],
                restaurantDtos,
                []);
        }

        var activeMembership = requestedRestaurantId.HasValue
            ? memberships.FirstOrDefault(m => m.RestaurantId == requestedRestaurantId.Value)
            : memberships.FirstOrDefault(m => m.Restaurant.Status != RestaurantStatus.Suspended);

        if (activeMembership is null)
        {
            if (user.IsSuperAdmin)
            {
                return new AuthUserDto(
                    user.Id, user.Email, user.FullName, true, null, null, null, "Asia/Kolkata",
                    RoleNames.SuperAdmin, [Permissions.PlatformManage], [], restaurantDtos, []);
            }

            throw new ForbiddenException("NO_ACTIVE_RESTAURANT", "No active restaurant membership found for this account.");
        }

        if (activeMembership.Restaurant.Status == RestaurantStatus.Suspended)
        {
            throw new ForbiddenException("RESTAURANT_SUSPENDED", "This restaurant account is currently suspended.");
        }

        var permissions = activeMembership.Role.RolePermissions
            .Select(rp => rp.Permission.Code)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (user.IsSuperAdmin && !permissions.Contains(Permissions.PlatformManage))
        {
            permissions.Add(Permissions.PlatformManage);
        }

        var assignedBranches = ParseBranchIds(activeMembership.AssignedBranchIdsJson);

        var branchQuery = _db.Branches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.RestaurantId == activeMembership.RestaurantId && b.IsActive);

        if (assignedBranches.Count > 0)
        {
            branchQuery = branchQuery.Where(b => assignedBranches.Contains(b.Id));
        }

        var branches = await branchQuery
            .OrderByDescending(b => b.IsDefault)
            .ThenBy(b => b.Name)
            .Select(b => new BranchOptionDto(b.Id, b.Name, b.Code, b.IsDefault))
            .ToListAsync(ct);

        return new AuthUserDto(
            user.Id,
            user.Email,
            user.FullName,
            user.IsSuperAdmin,
            activeMembership.RestaurantId,
            activeMembership.Restaurant.Name,
            activeMembership.Restaurant.LogoUrl,
            activeMembership.Restaurant.Timezone,
            activeMembership.Role.Name,
            permissions,
            assignedBranches,
            restaurantDtos,
            branches);
    }

    private static IReadOnlyCollection<Guid> ParseBranchIds(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<Guid[]>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
