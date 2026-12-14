using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Domain.Enums;
using HelloGuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HelloGuest.Worker.Jobs;

public sealed class BirthdayCheckJob : IBirthdayCheckJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BirthdayCheckJob> _logger;

    public BirthdayCheckJob(IServiceScopeFactory scopeFactory, ILogger<BirthdayCheckJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct)
    {
        List<Guid> activeRestaurantIds;
        using (var rootScope = _scopeFactory.CreateScope())
        {
            var db = rootScope.ServiceProvider.GetRequiredService<AppDbContext>();
            activeRestaurantIds = await db.Restaurants.AsNoTracking()
                .Where(r => r.Status != RestaurantStatus.Suspended)
                .Select(r => r.Id)
                .ToListAsync(ct);
        }

        foreach (var restaurantId in activeRestaurantIds)
        {
            using var tenantScope = _scopeFactory.CreateScope();
            var tenantContext = tenantScope.ServiceProvider.GetRequiredService<IMutableTenantContext>();
            tenantContext.SetTenant(restaurantId);

            try
            {
                var birthdayService = tenantScope.ServiceProvider.GetRequiredService<IBirthdayService>();
                var scheduledCount = await birthdayService.ProcessDailyRemindersForRestaurantAsync(restaurantId, ct);
                if (scheduledCount > 0)
                {
                    _logger.LogInformation("Scheduled {Count} birthday reminders for Restaurant {RestaurantId}", scheduledCount, restaurantId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed processing birthday reminders for Restaurant {RestaurantId}", restaurantId);
            }
            finally
            {
                tenantContext.Clear();
            }
        }
    }
}
