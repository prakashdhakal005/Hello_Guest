using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using HelloGuest.Application.Modules.Guests;
using HelloGuest.Application.Modules.Reports;
using HelloGuest.Application.Modules.Visits;
using HelloGuest.Domain.Enums;

namespace HelloGuest.Tests;

public sealed class Phase2PilotAndImportTests : IClassFixture<HelloGuestTestFactory>
{
    private readonly HelloGuestTestFactory _factory;

    public Phase2PilotAndImportTests(HelloGuestTestFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthReady_Returns_200_When_Database_Is_Connected()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task CsvImport_Creates_Guests_And_QR_Skips_Duplicates_And_Rejects_Invalid_Rows()
    {
        var (clientA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (clientB, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerB@test.in");

        var csv = string.Join("\n",
            "FullName,Phone,DateOfBirth,Email,Preferences,WhatsAppOptIn,MarketingOptIn",
            "\"Meera Deshmukh\",\"+919820055501\",\"1993-04-12\",\"meera@test.in\",\"Corner booth\",true,true",
            "\"Meera Duplicate\",\"+919820055501\",\"1993-04-12\",\"\",\"\",true,false",
            "\"Bad Phone Guest\",\"123\",\"\",\"\",\"\",false,false",
            "\"Vikram Seth\",\"9820055502\",\"1988-11-02\",\"\",\"Vegan\",true,false");

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "guests.csv");

        var importRes = await clientA.PostAsync($"/api/guests/import?branchId={_factory.BranchAId}", form);
        Assert.Equal(HttpStatusCode.OK, importRes.StatusCode);
        var result = await importRes.Content.ReadFromJsonAsync<GuestImportResultDto>();
        Assert.NotNull(result);
        Assert.Equal(4, result.TotalRows);
        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(1, result.SkippedDuplicateCount);
        Assert.Equal(1, result.ErrorCount);

        // Verify imported guest has GuestCode + active QR
        var lookupRes = await clientA.GetAsync("/api/guests/lookup?term=+919820055502");
        Assert.Equal(HttpStatusCode.OK, lookupRes.StatusCode);
        var vikram = await lookupRes.Content.ReadFromJsonAsync<GuestSummaryDto>();
        Assert.NotNull(vikram);
        Assert.StartsWith("HG-", vikram.GuestCode);

        // Restaurant B cannot see Restaurant A's imported guest
        var crossLookup = await clientB.GetAsync("/api/guests/lookup?term=+919820055502");
        Assert.Equal(HttpStatusCode.NotFound, crossLookup.StatusCode);
    }

    [Fact]
    public async Task PilotKpis_Calculate_Exact_Repeat_Ratio_And_Keep_Phase3_Phase4_Unavailable()
    {
        var (clientA, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerA@test.in");
        var (clientB, _, _) = await _factory.CreateAuthenticatedClientAsync("ownerB@test.in");

        // Register 2 guests in Restaurant B with clean isolated metrics
        var g1Res = await clientB.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Guest One", "+919820044401", null, null, null, null, _factory.BranchBId, null, null, true, false, true));
        Assert.Equal(HttpStatusCode.Created, g1Res.StatusCode);
        var g1 = await g1Res.Content.ReadFromJsonAsync<GuestDetailDto>();

        var g2Res = await clientB.PostAsJsonAsync("/api/guests", new RegisterGuestRequest(
            "Guest Two", "+919820044402", null, null, null, null, _factory.BranchBId, null, null, true, false, true));
        Assert.Equal(HttpStatusCode.Created, g2Res.StatusCode);

        // Add a 2nd visit for Guest One (override cooldown) -> 1 of 2 visiting guests is a repeat visitor (50.0%)
        var visitRes = await clientB.PostAsJsonAsync("/api/guest-visits", new RecordVisitRequest(
            g1!.Guest.Id, _factory.BranchBId, VisitSource.Manual, "Repeat check-in", true));
        Assert.Equal(HttpStatusCode.OK, visitRes.StatusCode);

        // Submit staff feedback for Restaurant B (5 and 4 -> avg 4.5)
        var fb1 = await clientB.PostAsJsonAsync("/api/reports/staff-feedback", new SubmitStaffFeedbackRequest(
            _factory.BranchBId, 5, 5, "Very fast QR check-in"));
        Assert.Equal(HttpStatusCode.Created, fb1.StatusCode);

        var fb2 = await clientB.PostAsJsonAsync("/api/reports/staff-feedback", new SubmitStaffFeedbackRequest(
            _factory.BranchBId, 4, 4, "Easy birthday lookup"));
        Assert.Equal(HttpStatusCode.Created, fb2.StatusCode);

        // Invalid rating (6) rejected
        var badFb = await clientB.PostAsJsonAsync("/api/reports/staff-feedback", new SubmitStaffFeedbackRequest(
            _factory.BranchBId, 6, 5, null));
        Assert.Equal(HttpStatusCode.BadRequest, badFb.StatusCode);

        var kpiRes = await clientB.GetAsync("/api/reports/pilot-kpis?windowDays=30");
        Assert.Equal(HttpStatusCode.OK, kpiRes.StatusCode);
        var report = await kpiRes.Content.ReadFromJsonAsync<PilotKpiReportDto>();
        Assert.NotNull(report);

        var repeatKpi = report.Kpis.First(k => k.Key == "repeat_customer_activity");
        Assert.True(repeatKpi.IsTelemetryAvailable);
        Assert.Equal(50.0m, repeatKpi.ActualValue);
        Assert.Equal(1, repeatKpi.Numerator);
        Assert.Equal(2, repeatKpi.Denominator);

        var staffKpi = report.Kpis.First(k => k.Key == "staff_satisfaction");
        Assert.True(staffKpi.IsTelemetryAvailable);
        Assert.Equal(4.5m, staffKpi.ActualValue);

        // WhatsApp and Reservations must remain null / unavailable until Phases 3 & 4
        var waKpi = report.Kpis.First(k => k.Key == "whatsapp_read_rate");
        Assert.False(waKpi.IsTelemetryAvailable);
        Assert.Null(waKpi.ActualValue);

        var resKpi = report.Kpis.First(k => k.Key == "reservation_enquiries");
        Assert.False(resKpi.IsTelemetryAvailable);
        Assert.Null(resKpi.ActualValue);

        // Tenant isolation: Restaurant A's feedback list must not include Restaurant B's feedback
        var kpiResA = await clientA.GetAsync("/api/reports/pilot-kpis?windowDays=30");
        var reportA = await kpiResA.Content.ReadFromJsonAsync<PilotKpiReportDto>();
        Assert.Empty(reportA!.RecentFeedback);
    }
}
