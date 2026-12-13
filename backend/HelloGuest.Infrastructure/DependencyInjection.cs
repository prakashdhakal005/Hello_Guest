using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Admin;
using HelloGuest.Application.Modules.Auth;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Application.Modules.Branches;
using HelloGuest.Application.Modules.Dashboard;
using HelloGuest.Application.Modules.GuestQr;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Application.Modules.Reports;
using HelloGuest.Application.Modules.Restaurants;
using HelloGuest.Application.Modules.Rewards;
using HelloGuest.Application.Modules.Users;
using HelloGuest.Application.Modules.Visits;
using HelloGuest.Infrastructure.Context;
using HelloGuest.Infrastructure.Persistence;
using HelloGuest.Infrastructure.Persistence.Interceptors;
using HelloGuest.Infrastructure.Persistence.Seed;
using HelloGuest.Infrastructure.Security;
using HelloGuest.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HelloGuest.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddHelloGuestCore(
        this IServiceCollection services,
        IConfiguration configuration,
        bool configurePostgresDb = true)
    {
        services.Configure<JwtOptions>(o => configuration.GetSection(JwtOptions.SectionName).Bind(o));
        services.AddOptions<JwtOptions>()
            .Validate(o => !string.IsNullOrWhiteSpace(o.SigningKey) && o.SigningKey.Length >= 32,
                "Jwt:SigningKey must be configured and at least 32 characters.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
                "Jwt:Issuer and Jwt:Audience must be configured.")
            .ValidateOnStart();

        services.Configure<QrSecurityOptions>(o => configuration.GetSection(QrSecurityOptions.SectionName).Bind(o));
        services.AddOptions<QrSecurityOptions>()
            .Validate(o => !string.IsNullOrWhiteSpace(o.HmacKey) && o.HmacKey.Length >= 32,
                "QrSecurity:HmacKey must be configured and at least 32 characters.")
            .ValidateOnStart();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IQrTokenService, HmacQrTokenService>();
        services.AddSingleton<IPhoneNumberService, PhoneNumberService>();
        services.AddSingleton<ILogoStorageService, LocalLogoStorageService>();

        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<IMutableTenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantWriteGuardInterceptor>();
        services.AddScoped<IAuditService, AuditService>();

        if (configurePostgresDb)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

            services.AddDbContext<AppDbContext>((sp, options) =>
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    npgsql.EnableRetryOnFailure(3);
                })
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<TenantWriteGuardInterceptor>());
            });
        }

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<DatabaseSeeder>();

        // Application module services
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IRestaurantService, RestaurantService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IStaffService, StaffService>();
        services.AddScoped<IGuestService, GuestService>();
        services.AddScoped<IGuestQrService, GuestQrService>();
        services.AddScoped<IVisitService, VisitService>();
        services.AddScoped<IBirthdayService, BirthdayService>();
        services.AddScoped<IRewardService, RewardService>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IPilotAnalyticsService, PilotAnalyticsService>();
        services.AddScoped<ISystemLogQueryService, SystemLogQueryService>();
        services.AddScoped<IPlatformAdminService, PlatformAdminService>();

        return services;
    }
}
