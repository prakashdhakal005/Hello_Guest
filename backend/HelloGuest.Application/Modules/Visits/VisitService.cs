using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Models;
using HelloGuest.Domain.Common;
using HelloGuest.Domain.Entities.Guests;
using HelloGuest.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Visits;

public sealed record RecordVisitRequest(
    Guid GuestId,
    Guid BranchId,
    VisitSource VisitSource = VisitSource.Manual,
    string? Notes = null,
    bool ConfirmDuplicateOverride = false);

public sealed record VisitListItemDto(
    Guid Id,
    Guid GuestId,
    string GuestCode,
    string GuestName,
    string PhoneE164,
    Guid BranchId,
    string BranchName,
    string VisitSource,
    DateTime VisitedAtUtc,
    string? Notes);

public interface IVisitService
{
    Task<VisitListItemDto> RecordVisitAsync(RecordVisitRequest request, CancellationToken ct);
    Task<PagedResult<VisitListItemDto>> ListAsync(Guid? branchId, Guid? guestId, int page, int pageSize, CancellationToken ct);
}

public sealed class VisitService : IVisitService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditService _audit;

    public VisitService(
        IAppDbContext db,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IDateTimeProvider clock,
        IAuditService audit)
    {
        _db = db;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _clock = clock;
        _audit = audit;
    }

    public async Task<VisitListItemDto> RecordVisitAsync(RecordVisitRequest request, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        var utcNow = _clock.UtcNow;

        if (!_currentUser.CanAccessBranch(request.BranchId))
        {
            throw new ForbiddenException("BRANCH_ACCESS_DENIED", "You are not assigned to this branch.");
        }

        var branch = await _db.Branches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId && b.IsActive, ct)
            ?? throw new NotFoundException("BRANCH_NOT_FOUND", "Branch not found or inactive.");

        var guest = await _db.Guests.FirstOrDefaultAsync(g => g.Id == request.GuestId, ct)
            ?? throw new NotFoundException("GUEST_NOT_FOUND", "Guest not found.");

        if (guest.Status == GuestStatus.Blocked)
        {
            throw new DomainException("GUEST_BLOCKED", "Cannot check in a blocked guest.", 403);
        }

        var restaurant = await _db.Restaurants.AsNoTracking()
            .FirstAsync(r => r.Id == restaurantId, ct);

        if (restaurant.VisitCooldownMinutes > 0 && !request.ConfirmDuplicateOverride)
        {
            var lastVisit = await _db.GuestVisits.AsNoTracking()
                .Where(v => v.GuestId == request.GuestId && v.BranchId == request.BranchId)
                .OrderByDescending(v => v.VisitedAtUtc)
                .FirstOrDefaultAsync(ct);

            if (lastVisit is not null && utcNow - lastVisit.VisitedAtUtc < TimeSpan.FromMinutes(restaurant.VisitCooldownMinutes))
            {
                throw new ConflictException(
                    "DUPLICATE_CHECKIN_COOLDOWN",
                    $"Guest was already checked in at {branch.Name} within the last {restaurant.VisitCooldownMinutes} minutes.",
                    new { lastVisit.VisitedAtUtc, restaurant.VisitCooldownMinutes });
            }
        }

        var visit = new GuestVisit
        {
            RestaurantId = restaurantId,
            BranchId = request.BranchId,
            GuestId = request.GuestId,
            RecordedByUserId = _currentUser.UserId ?? Guid.Empty,
            VisitSource = request.VisitSource,
            VisitedAtUtc = utcNow,
            Notes = request.Notes?.Trim()
        };

        _db.GuestVisits.Add(visit);
        guest.TotalVisits++;
        guest.LastVisitAtUtc = utcNow;

        _audit.Record("Visit.Recorded", nameof(GuestVisit), visit.Id.ToString(), new { guest.GuestCode, branch.Code, request.VisitSource });
        await _db.SaveChangesAsync(ct);

        return new VisitListItemDto(
            visit.Id, guest.Id, guest.GuestCode, guest.FullName, guest.PhoneE164,
            branch.Id, branch.Name, visit.VisitSource.ToString(), visit.VisitedAtUtc, visit.Notes);
    }

    public async Task<PagedResult<VisitListItemDto>> ListAsync(Guid? branchId, Guid? guestId, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = _db.GuestVisits.AsNoTracking()
            .Include(v => v.Guest)
            .Include(v => v.Branch)
            .AsQueryable();

        if (branchId.HasValue)
        {
            q = q.Where(v => v.BranchId == branchId.Value);
        }
        else if (!_currentUser.HasAllBranchesAccess)
        {
            q = q.Where(v => _currentUser.AssignedBranchIds.Contains(v.BranchId));
        }

        if (guestId.HasValue)
        {
            q = q.Where(v => v.GuestId == guestId.Value);
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(v => v.VisitedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new VisitListItemDto(
                v.Id, v.GuestId, v.Guest.GuestCode, v.Guest.FullName, v.Guest.PhoneE164,
                v.BranchId, v.Branch.Name, v.VisitSource.ToString(), v.VisitedAtUtc, v.Notes))
            .ToListAsync(ct);

        return new PagedResult<VisitListItemDto>(items, total, page, pageSize);
    }
}
