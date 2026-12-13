using HelloGuest.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HelloGuest.Infrastructure.Persistence;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var conn = Environment.GetEnvironmentVariable("HELLO_GUEST_MIGRATION_CONN")
            ?? "Host=localhost;Port=5432;Database=helloguest;Username=helloguest_app;Password=dev_only_postgres_pw";

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(conn)
            .UseSnakeCaseNamingConvention();

        return new AppDbContext(optionsBuilder.Options, new TenantContext());
    }
}
