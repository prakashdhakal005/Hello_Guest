using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace HelloGuest.Application.Modules.Reports;

public sealed record SystemLogDto(
    Guid Id,
    DateTime TimestampUtc,
    string Level,
    string Message,
    string? Exception,
    string? SourceContext,
    string? EventName,
    string? TraceId,
    Guid? RestaurantId,
    Guid? UserId,
    string? RequestPath,
    int? StatusCode);

public sealed record SystemLogQuery(
    string? Level = null,
    string? EventName = null,
    string? Search = null,
    Guid? RestaurantId = null,
    int Page = 1,
    int PageSize = 30);

public interface ISystemLogQueryService
{
    Task<PagedResult<SystemLogDto>> QueryForTenantAsync(SystemLogQuery query, CancellationToken ct);
    Task<PagedResult<SystemLogDto>> QueryAllForPlatformAsync(SystemLogQuery query, CancellationToken ct);
}

public sealed class SystemLogQueryService : ISystemLogQueryService
{
    private readonly IAppDbContext _db;
    private readonly ITenantContext _tenantContext;

    public SystemLogQueryService(IAppDbContext db, ITenantContext tenantContext)
    {
        _db = db;
        _tenantContext = tenantContext;
    }

    public Task<PagedResult<SystemLogDto>> QueryForTenantAsync(SystemLogQuery query, CancellationToken ct)
    {
        var restaurantId = _tenantContext.GetRequiredRestaurantId();
        return QueryInternalAsync(query with { RestaurantId = restaurantId }, ct);
    }

    public Task<PagedResult<SystemLogDto>> QueryAllForPlatformAsync(SystemLogQuery query, CancellationToken ct) =>
        QueryInternalAsync(query, ct);

    private async Task<PagedResult<SystemLogDto>> QueryInternalAsync(SystemLogQuery query, CancellationToken ct)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var q = _db.SystemLogs.AsNoTracking();

        if (query.RestaurantId.HasValue)
        {
            q = q.Where(l => l.RestaurantId == query.RestaurantId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Level))
        {
            var lvl = query.Level.Trim();
            q = q.Where(l => l.Level == lvl);
        }

        if (!string.IsNullOrWhiteSpace(query.EventName))
        {
            var evt = query.EventName.Trim();
            q = q.Where(l => l.EventName != null && l.EventName.Contains(evt));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(l =>
                l.Message.Contains(term) ||
                (l.EventName != null && l.EventName.Contains(term)) ||
                (l.RequestPath != null && l.RequestPath.Contains(term)));
        }

        var total = await q.CountAsync(ct);
        var items = await q
            .OrderByDescending(l => l.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new SystemLogDto(
                l.Id, l.TimestampUtc, l.Level, l.Message, l.Exception,
                l.SourceContext, l.EventName, l.TraceId, l.RestaurantId,
                l.UserId, l.RequestPath, l.StatusCode))
            .ToListAsync(ct);

        return new PagedResult<SystemLogDto>(items, total, page, pageSize);
    }
}
