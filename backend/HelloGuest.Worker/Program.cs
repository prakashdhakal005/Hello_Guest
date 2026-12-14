using Hangfire;
using Hangfire.PostgreSql;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Domain.Enums;
using HelloGuest.Infrastructure;
using HelloGuest.Infrastructure.Logging;
using HelloGuest.Infrastructure.Persistence;
using HelloGuest.Worker.Jobs;
using Microsoft.EntityFrameworkCore;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

var dbLogSink = new DatabaseLogSink();
builder.Services.AddSingleton(dbLogSink);

builder.Services.AddSerilog((ctx, lc) => lc
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.Sink(dbLogSink));

builder.Services.AddHelloGuestCore(builder.Configuration);
builder.Services.AddScoped<ICurrentUser, WorkerSystemUser>();
builder.Services.AddScoped<IBirthdayCheckJob, BirthdayCheckJob>();

var conn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required for Worker.");

builder.Services.AddHangfire(config => config
    .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
    .UseSimpleAssemblyNameTypeSerializer()
    .UseRecommendedSerializerSettings()
    .UsePostgreSqlStorage(c => c.UseNpgsqlConnection(conn)));

builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = 2;
    options.Queues = ["default", "birthdays"];
});

var host = builder.Build();
dbLogSink.AttachScopeFactory(host.Services.GetRequiredService<IServiceScopeFactory>());

using (var scope = host.Services.CreateScope())
{
    var recurringJobs = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
    recurringJobs.AddOrUpdate<IBirthdayCheckJob>(
        "hourly-birthday-reminder-check",
        job => job.ExecuteAsync(CancellationToken.None),
        "5 * * * *");
}

await host.RunAsync();

public sealed class WorkerSystemUser : ICurrentUser
{
    public Guid? UserId => null;
    public string? Email => "worker@helloguest.system";
    public bool IsSuperAdmin => false;
    public Guid? RestaurantId => null;
    public string? RoleName => "SystemWorker";
    public IReadOnlyCollection<string> Permissions => [];
    public IReadOnlyCollection<Guid> AssignedBranchIds => [];
    public string? IpAddress => null;
}
