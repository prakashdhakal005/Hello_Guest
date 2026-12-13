using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Application.Modules.Rewards;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.GuestQr;

public sealed record VerifyQrRequest(string Payload, Guid? BranchId = null);

public sealed record QrTokenDto(Guid TokenId, string Payload, int TokenVersion, string Status, DateTime IssuedAtUtc);

public sealed record QrVerificationResultDto(
    GuestSummaryDto Guest,
    IReadOnlyList<EligibleBirthdayRewardDto> EligibleRewards);

public interface IGuestQrService
{
    Task<QrTokenDto> GetActiveTokenAsync(Guid guestId, CancellationToken ct);
    Task<byte[]> GetQrPngAsync(Guid guestId, CancellationToken ct);
    Task<string> GetQrSvgAsync(Guid guestId, CancellationToken ct);
    Task<QrTokenDto> RotateQrAsync(Guid guestId, CancellationToken ct);
    Task RevokeQrAsync(Guid guestId, CancellationToken ct);
    Task<QrVerificationResultDto> VerifyAsync(VerifyQrRequest request, CancellationToken ct);
}

public sealed class GuestQrService : IGuestQrService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly IQrTokenService _qrTokenService;
    private readonly IRewardService _rewardService;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public GuestQrService(
        IAppDbContext db,
        ITenantContext tenantContext,
        IQrTokenService qrTokenService,
        IRewardService rewardService,
        IDateTimeProvider clock,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _qrTokenService = qrTokenService;
        _rewardService = rewardService;
        _clock = clock;
        _audit = audit;
    }

    public async Task<QrTokenDto> GetActiveTokenAsync(Guid guestId, CancellationToken ct)
    {
        var token = await GetActiveTokenEntityAsync(guestId, ct);
        return new QrTokenDto(
            token.Id,
            _qrTokenService.CreateSignedPayload(token.Id),
            token.TokenVersion,
            token.Status.ToString(),
            token.IssuedAtUtc);
    }

    public async Task<byte[]> GetQrPngAsync(Guid guestId, CancellationToken ct)
    {
        var token = await GetActiveTokenEntityAsync(guestId, ct);
        return _qrTokenService.RenderPng(_qrTokenService.CreateSignedPayload(token.Id));
    }

    public async Task<string> GetQrSvgAsync(Guid guestId, CancellationToken ct)
    {
        var token = await GetActiveTokenEntityAsync(guestId, ct);
        return _qrTokenService.RenderSvg(_qrTokenService.CreateSignedPayload(token.Id));
    }

    public async Task<QrTokenDto> RotateQrAsync(Guid guestId, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var utcNow = _clock.UtcNow;

        var guestExists = await _db.Guests.AnyAsync(g => g.Id == guestId, ct);
        if (!guestExists)
        {
            throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");
        }

        var existingTokens = await _db.GuestQrTokens
            .Where(t => t.GuestId == guestId && t.Status == QrTokenStatus.Active)
            .ToListAsync(ct);

        var nextVersion = existingTokens.Count > 0 ? existingTokens.Max(t => t.TokenVersion) + 1 : 1;
        foreach (var t in existingTokens)
        {
            t.Status = QrTokenStatus.Revoked;
            t.RevokedAtUtc = utcNow;
        }

        var newToken = new GuestQrToken
        {
            RestaurantId = restaurantId,
            GuestId = guestId,
            TokenVersion = nextVersion,
            Status = QrTokenStatus.Active,
            IssuedAtUtc = utcNow
        };
        _db.GuestQrTokens.Add(newToken);
        _audit.Record("GuestQr.Rotated", nameof(GuestQrToken), newToken.Id.ToString(), new { guestId, nextVersion });
        await _db.SaveChangesAsync(ct);

        return new QrTokenDto(
            newToken.Id,
            _qrTokenService.CreateSignedPayload(newToken.Id),
            newToken.TokenVersion,
            newToken.Status.ToString(),
            newToken.IssuedAtUtc);
    }

    public async Task RevokeQrAsync(Guid guestId, CancellationToken ct)
    {
        var utcNow = _clock.UtcNow;
        var activeTokens = await _db.GuestQrTokens
            .Where(t => t.GuestId == guestId && t.Status == QrTokenStatus.Active)
            .ToListAsync(ct);

        foreach (var t in activeTokens)
        {
            t.Status = QrTokenStatus.Revoked;
            t.RevokedAtUtc = utcNow;
        }

        _audit.Record("GuestQr.Revoked", nameof(Guest), guestId.ToString());
        await _db.SaveChangesAsync(ct);
    }

    public async Task<QrVerificationResultDto> VerifyAsync(VerifyQrRequest request, CancellationToken ct)
    {
        if (!_qrTokenService.TryVerifyPayload(request.Payload, out var qrTokenId))
        {
            throw new DomainException("INVALID_QR_TOKEN", "Invalid or tampered guest QR code.", 400);
        }

        // Tenant global filter guarantees cross-tenant QR tokens cannot be resolved.
        var token = await _db.GuestQrTokens
            .AsNoTracking()
            .Include(t => t.Guest)
            .FirstOrDefaultAsync(t => t.Id == qrTokenId, ct);

        if (token is null)
        {
            _audit.Record("GuestQr.UnknownOrCrossTenantScan", nameof(GuestQrToken), qrTokenId.ToString());
            await _db.SaveChangesAsync(ct);
            throw new NotFoundException("QR_TOKEN_NOT_FOUND", "Guest QR code not recognized for this restaurant.");
        }

        if (!token.IsUsable(_clock.UtcNow))
        {
            throw new DomainException("QR_TOKEN_REVOKED_OR_EXPIRED", "This guest QR code has been revoked or expired.", 410);
        }

        if (token.Guest.Status != GuestStatus.Active)
        {
            throw new DomainException("GUEST_INACTIVE", "Guest profile is blocked or inactive.", 403);
        }

        var g = token.Guest;
        var summary = new GuestSummaryDto(
            g.Id, g.GuestCode, g.FullName, g.PhoneE164, g.Email,
            g.DateOfBirth, g.BirthMonth, g.BirthDay, g.DobYearKnown,
            g.WhatsAppOptIn, g.MarketingOptIn, g.Status.ToString(),
            g.TotalVisits, g.LastVisitAtUtc, g.CreatedAtUtc);

        var eligibleRewards = await _rewardService.GetEligibleRewardsForGuestAsync(g.Id, request.BranchId, ct);
        return new QrVerificationResultDto(summary, eligibleRewards);
    }

    private async Task<GuestQrToken> GetActiveTokenEntityAsync(Guid guestId, CancellationToken ct)
    {
        var token = await _db.GuestQrTokens.AsNoTracking()
            .Where(t => t.GuestId == guestId && t.Status == QrTokenStatus.Active && t.RevokedAtUtc == null)
            .OrderByDescending(t => t.TokenVersion)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("QR_TOKEN_NOT_FOUND", "No active QR code found for this guest.");

        if (!token.IsUsable(_clock.UtcNow))
        {
            throw new DomainException("QR_TOKEN_EXPIRED", "Guest QR code has expired.", 410);
        }

        return token;
    }
}
