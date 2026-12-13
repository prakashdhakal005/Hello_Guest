using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using HelloGuest.Application.Common.Models;
using HelloGuest.Application.Modules.Admin;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Application.Modules.Reports;
using HelloGuest.Application.Modules.Restaurants;
using HelloGuest.Infrastructure.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace HelloGuest.Tests;

public sealed class Phase2bLoggingHangfireLogoTests : IClassFixture<HelloGuestTestFactory>
{
    private static readonly byte[] MinimalValidPng =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52
    ];

    private readonly HelloGuestTestFactory _factory;

    public Phase2bLoggingHangfireLogoTests(HelloGuestTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LogoUpload_Validates_MagicBytes_Permissions_And_Works_For_Owner_And_SuperAdmin()
    {
        var (ownerA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (staffA, _, _) = await _factory.CreateAuthenticatedClientAsync("staffA@test.in");
        var (superAdmin, _, _) = await _factory.CreateAuthenticatedClientAsync("superadmin@test.in");

        // Staff cannot upload restaurant logo
        using var staffForm = CreateFileForm(MinimalValidPng, "logo.png");
        var staffRes = await staffA.PostAsync("/api/restaurants/current/logo", staffForm);
        Assert.Equal(HttpStatusCode.Forbidden, staffRes.StatusCode);

        // Spoofed .png containing SVG/XSS script is rejected
        using var spoofForm = CreateFileForm(Encoding.UTF8.GetBytes("<svg><script>alert(1)</script></svg>"), "evil.png");
        var spoofRes = await ownerA.PostAsync("/api/restaurants/current/logo", spoofForm);
        Assert.Equal(HttpStatusCode.BadRequest, spoofRes.StatusCode);

        // Owner uploads valid PNG
        using var ownerForm = CreateFileForm(MinimalValidPng, "brand.png");
        var ownerRes = await ownerA.PostAsync("/api/restaurants/current/logo", ownerForm);
        Assert.Equal(HttpStatusCode.OK, ownerRes.StatusCode);
        var profile = await ownerRes.Content.ReadFromJsonAsync<RestaurantProfileDto>();
        Assert.NotNull(profile?.LogoUrl);
        Assert.StartsWith("/api/uploads/logos/", profile.LogoUrl);

        // Uploaded logo is servable
        var imgRes = await ownerA.GetAsync(profile.LogoUrl);
        Assert.Equal(HttpStatusCode.OK, imgRes.StatusCode);
        Assert.Equal("image/png", imgRes.Content.Headers.ContentType?.MediaType);

        // SuperAdmin onboards a new restaurant and uploads its logo
        var createRes = await superAdmin.PostAsJsonAsync("/api/admin/restaurants", new CreateTenantRestaurantRequest(
            "Bombay Canteen Test",
            "bombay-canteen-test",
            "hi@bombaycanteen.test",
            "+912224445555",
            "Mumbai",
            "Asia/Kolkata",
            "Lower Parel",
            "LPR-1",
            "Owner Canteen",
            "canteen@test.in",
            "TestPass@123",
            "starter"));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var created = await createRes.Content.ReadFromJsonAsync<PlatformRestaurantDto>();
        Assert.NotNull(created);

        using var saLogoForm = CreateFileForm(MinimalValidPng, "canteen.png");
        var saLogoRes = await superAdmin.PostAsync($"/api/admin/restaurants/{created.Id}/logo", saLogoForm);
        Assert.Equal(HttpStatusCode.OK, saLogoRes.StatusCode);
    }

    [Fact]
    public async Task Serilog_Persists_Events_And_Errors_To_SystemLogs_With_Tenant_Isolation()
    {
        var (ownerA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (ownerB, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerB@test.in");
        var (superAdmin, _, _) = await _factory.CreateAuthenticatedClientAsync("superadmin@test.in");

        // Trigger a business event in Restaurant A + a validation error
        var regRes = await ownerA.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Log Test Guest", "+919820033301", null, null, null, null, _factory.BranchAId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        var errRes = await ownerA.GetAsync("/api/guests/" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, errRes.StatusCode);

        // Flush async Serilog DatabaseLogSink batch
        var sink = _factory.Services.GetRequiredService<DatabaseLogSink>();
        await sink.FlushAsync();

        // Restaurant A sees its own Guest.Registered event and Domain.Rejected warning
        var logsA = await ownerA.GetFromJsonAsync<PagedResult<SystemLogDto>>("/api/reports/logs?pageSize=50");
        Assert.NotNull(logsA);
        Assert.Contains(logsA.Items, l => l.EventName == "Guest.Registered");
        Assert.Contains(logsA.Items, l => l.EventName == "Domain.Rejected");

        // Restaurant B must NOT see Restaurant A's Guest.Registered log
        var logsB = await ownerB.GetFromJsonAsync<PagedResult<SystemLogDto>>("/api/reports/logs?pageSize=50");
        Assert.NotNull(logsB);
        Assert.DoesNotContain(logsB.Items, l => l.EventName == "Guest.Registered" && l.RestaurantId == _factory.RestaurantAId);

        // Non-SuperAdmin cannot access /api/admin/logs
        var forbiddenAdminLogs = await ownerA.GetAsync("/api/admin/logs");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenAdminLogs.StatusCode);

        // SuperAdmin can query platform logs
        var adminLogs = await superAdmin.GetFromJsonAsync<PagedResult<SystemLogDto>>("/api/admin/logs?pageSize=50");
        Assert.NotNull(adminLogs);
        Assert.NotEmpty(adminLogs.Items);
    }

    [Fact]
    public async Task Hangfire_Dashboard_Session_Is_Restricted_To_SuperAdmin()
    {
        var (ownerA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (superAdmin, _, _) = await _factory.CreateAuthenticatedClientAsync("superadmin@test.in");

        var forbiddenRes = await ownerA.PostAsync("/api/admin/hangfire-session", null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenRes.StatusCode);

        var okRes = await superAdmin.PostAsync("/api/admin/hangfire-session", null);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
        Assert.Contains(okRes.Headers.GetValues("Set-Cookie"), c => c.StartsWith("hg_hangfire=") && c.Contains("HttpOnly", StringComparison.OrdinalIgnoreCase));
    }

    private static MultipartFormDataContent CreateFileForm(byte[] bytes, string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(content, "file", fileName);
        return form;
    }
}
