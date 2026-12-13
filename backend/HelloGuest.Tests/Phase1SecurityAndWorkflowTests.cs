using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Modules.Auth;
using HelloGuest.Application.Modules.Birthdays;
using HelloGuest.Application.Modules.Branches;
using HelloGuest.Application.Modules.GuestQr;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Application.Modules.Rewards;
using HelloGuest.Application.Modules.Visits;
using HelloGuest.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace HelloGuest.Tests;

public sealed class Phase1SecurityAndWorkflowTests : IClassFixture<HelloGuestTestFactory>
{
    private readonly HelloGuestTestFactory _factory;

    public Phase1SecurityAndWorkflowTests(HelloGuestTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Unauthenticated_Requests_Are_Rejected_With_401()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/guests");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task RestaurantA_Cannot_Access_Or_Modify_RestaurantB_Guests_And_Same_Phone_Is_Isolated()
    {
        var (clientA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (clientB, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerB@test.in");

        const string sharedPhone = "+919820099901";

        // Register guest in Restaurant A
        var regA = await clientA.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Rohan Sharma", sharedPhone, new DateOnly(1994, 6, 15), null, null, null, _factory.BranchAId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Created, regA.StatusCode);
        var guestA = await regA.Content.ReadFromJsonAsync<GuestDetailDto>();
        Assert.NotNull(guestA);

        // Duplicate phone inside Restaurant A must return 409 Conflict
        var dupA = await clientA.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Rohan Dup", sharedPhone, null, null, null, null, _factory.BranchAId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Conflict, dupA.StatusCode);

        // Same phone inside Restaurant B must succeed (tenant-isolated)
        var regB = await clientB.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Rohan Beta", sharedPhone, null, null, null, null, _factory.BranchBId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Created, regB.StatusCode);

        // Restaurant B must NOT read Restaurant A's guest by ID or GuestCode
        var crossGet = await clientB.GetAsync($"/api/guests/{guestA.Guest.Id}");
        Assert.Equal(HttpStatusCode.NotFound, crossGet.StatusCode);

        var crossLookup = await clientB.GetAsync($"/api/guests/lookup?term={guestA.Guest.GuestCode}");
        Assert.Equal(HttpStatusCode.NotFound, crossLookup.StatusCode);
    }

    [Fact]
    public async Task Staff_Cannot_Access_Owner_Or_SuperAdmin_Endpoints()
    {
        var (staffClient, _, _) = await _factory.CreateAuthenticatedClientAsync("staffA@test.in");

        var branchRes = await staffClient.PostAsJsonAsync("/api/branches", new SaveBranchRequest(
            "Unauthorized Branch", "UNAUTH-1", null, null, "Mumbai", false));
        Assert.Equal(HttpStatusCode.Forbidden, branchRes.StatusCode);

        var rewardRes = await staffClient.PostAsJsonAsync("/api/rewards", new SaveBirthdayRewardRequest(
            null, "Free Champagne", null, RewardType.FreeItem, 0m, null, 1, 1));
        Assert.Equal(HttpStatusCode.Forbidden, rewardRes.StatusCode);

        var adminRes = await staffClient.GetAsync("/api/admin/restaurants");
        Assert.Equal(HttpStatusCode.Forbidden, adminRes.StatusCode);
    }

    [Fact]
    public async Task Refresh_Token_Rotation_And_Reuse_Detection_Revokes_Session_Family()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

        var loginResp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ownerA@test.in", "TestPass@123"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);

        var cookie1 = loginResp.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("hg_refresh=")).Split(';')[0];

        // First refresh succeeds and rotates token
        var refreshReq1 = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshReq1.Headers.Add("Cookie", cookie1);
        refreshReq1.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var refreshResp1 = await client.SendAsync(refreshReq1);
        Assert.Equal(HttpStatusCode.OK, refreshResp1.StatusCode);
        var cookie2 = refreshResp1.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("hg_refresh=")).Split(';')[0];

        // Replaying old cookie1 must fail AND revoke the entire family (including cookie2)
        var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        replayReq.Headers.Add("Cookie", cookie1);
        replayReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var replayResp = await client.SendAsync(replayReq);
        Assert.Equal(HttpStatusCode.Unauthorized, replayResp.StatusCode);

        // Even cookie2 is now revoked due to reuse detection
        var afterReuseReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        afterReuseReq.Headers.Add("Cookie", cookie2);
        afterReuseReq.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var afterReuseResp = await client.SendAsync(afterReuseReq);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuseResp.StatusCode);
    }

    [Fact]
    public async Task QrCode_Cannot_Verify_CrossTenant_Or_After_Revocation_Or_Tampering()
    {
        var (clientA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (clientB, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerB@test.in");

        var regRes = await clientA.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Priya Nair", "+919820088802", new DateOnly(1992, 6, 15), null, null, null, _factory.BranchAId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var guest = await regRes.Content.ReadFromJsonAsync<GuestDetailDto>();
        Assert.NotNull(guest?.ActiveQrPayload);

        // Tampered signature rejected
        var tamperedRes = await clientA.PostAsJsonAsync("/api/guest-qr/verify", new VerifyQrRequest(guest.ActiveQrPayload + "X", _factory.BranchAId));
        Assert.Equal(HttpStatusCode.BadRequest, tamperedRes.StatusCode);

        // Restaurant B cannot resolve Restaurant A's valid signed QR
        var crossTenantRes = await clientB.PostAsJsonAsync("/api/guest-qr/verify", new VerifyQrRequest(guest.ActiveQrPayload, _factory.BranchBId));
        Assert.Equal(HttpStatusCode.NotFound, crossTenantRes.StatusCode);

        // Restaurant A verifies validly
        var validRes = await clientA.PostAsJsonAsync("/api/guest-qr/verify", new VerifyQrRequest(guest.ActiveQrPayload, _factory.BranchAId));
        Assert.Equal(HttpStatusCode.OK, validRes.StatusCode);

        // Rotate QR -> old QR must return 410 Gone
        var rotateRes = await clientA.PostAsync($"/api/guest-qr/{guest.Guest.Id}/rotate", null);
        Assert.Equal(HttpStatusCode.OK, rotateRes.StatusCode);

        var oldQrRes = await clientA.PostAsJsonAsync("/api/guest-qr/verify", new VerifyQrRequest(guest.ActiveQrPayload, _factory.BranchAId));
        Assert.Equal(HttpStatusCode.Gone, oldQrRes.StatusCode);
    }

    [Fact]
    public async Task BirthdayReward_SingleUse_Cannot_Be_Redeemed_Twice_And_Cooldown_Protects_Duplicate_Visits()
    {
        var (staffClient, _, _) = await _factory.CreateAuthenticatedClientAsync("staffA@test.in");
        var istToday = BirthdayService.GetLocalDate(DateTime.UtcNow, "Asia/Kolkata");
        var dob = new DateOnly(1990, istToday.Month, istToday.Day);

        var regRes = await staffClient.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Kabir Verma", "+919820077703", dob, null, null, null, _factory.BranchAId, null, null, true, false, true));
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);
        var guest = await regRes.Content.ReadFromJsonAsync<GuestDetailDto>();
        Assert.NotNull(guest);

        // Immediate repeat check-in without override blocked by cooldown
        var dupVisit = await staffClient.PostAsJsonAsync("/api/guest-visits", new RecordVisitRequest(
            guest.Guest.Id, _factory.BranchAId, VisitSource.Manual, null, false));
        Assert.Equal(HttpStatusCode.Conflict, dupVisit.StatusCode);

        // Below minimum bill amount (1000) rejected
        var lowBillRes = await staffClient.PostAsJsonAsync("/api/redemptions", new RedeemRewardRequest(
            guest.Guest.Id, _factory.RewardAId, _factory.BranchAId, "BILL-1", 500m, null));
        Assert.Equal(HttpStatusCode.BadRequest, lowBillRes.StatusCode);

        // Valid redemption succeeds
        var firstRedeem = await staffClient.PostAsJsonAsync("/api/redemptions", new RedeemRewardRequest(
            guest.Guest.Id, _factory.RewardAId, _factory.BranchAId, "BILL-2", 2000m, null));
        Assert.Equal(HttpStatusCode.OK, firstRedeem.StatusCode);
        var redemptionDto = await firstRedeem.Content.ReadFromJsonAsync<RedemptionResultDto>();
        Assert.Equal(300m, redemptionDto!.DiscountApplied); // 15% of 2000

        // Second redemption in same cycle rejected with 409 Conflict
        var secondRedeem = await staffClient.PostAsJsonAsync("/api/redemptions", new RedeemRewardRequest(
            guest.Guest.Id, _factory.RewardAId, _factory.BranchAId, "BILL-3", 2000m, null));
        Assert.Equal(HttpStatusCode.Conflict, secondRedeem.StatusCode);
    }

    [Fact]
    public async Task BirthdayReminderJob_Is_Idempotent_And_Respects_Timezone()
    {
        var (clientA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");

        var regRes = await clientA.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Ananya Joshi", "+919820066604", new DateOnly(1995, 6, 15), null, null, null, _factory.BranchAId, null, null, true, false));
        Assert.Equal(HttpStatusCode.Created, regRes.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var tenantCtx = scope.ServiceProvider.GetRequiredService<IMutableTenantContext>();
        tenantCtx.SetTenant(_factory.RestaurantAId);

        var birthdayService = scope.ServiceProvider.GetRequiredService<IBirthdayService>();

        // 03:30 UTC == 09:00 IST (matches BirthdayGreetingHourLocal = 9)
        _factory.Clock.OverrideUtcNow = new DateTime(2026, 6, 15, 3, 30, 0, DateTimeKind.Utc);
        try
        {
            var firstRun = await birthdayService.ProcessDailyRemindersForRestaurantAsync(_factory.RestaurantAId, CancellationToken.None);
            Assert.True(firstRun >= 1);

            // Second run on same day creates 0 duplicates
            var secondRun = await birthdayService.ProcessDailyRemindersForRestaurantAsync(_factory.RestaurantAId, CancellationToken.None);
            Assert.Equal(0, secondRun);
        }
        finally
        {
            _factory.Clock.OverrideUtcNow = null;
        }
    }
}
