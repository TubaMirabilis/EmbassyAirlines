using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Flights.Core.Models;
using Flights.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Shared.Contracts;

namespace Flights.Api.Lambda.FunctionalTests;

public class AdjustFlightStatusTests : BaseFunctionalTest<FunctionalTestWebAppFactory>
{
    public AdjustFlightStatusTests(FunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task AdjustFlightStatus_Should_ReturnOk_WhenFlightStatusIsAdjustedRepeatedly()
    {
        var flight = await ScheduleFlightAsync(TestContext.Current.CancellationToken);
        var id = flight.Id;
        var dto = new AdjustFlightStatusDto("Delayed");
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/status", dto, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var flight2 = await DeserializeAsync<FlightDto>(response, TestContext.Current.CancellationToken);
        flight2.Status.Should().BeEquivalentTo("Delayed");
        var dto2 = new AdjustFlightStatusDto("Cancelled");
        var response2 = await HttpClient.PatchAsJsonAsync($"flights/{id}/status", dto2, TestContext.Current.CancellationToken);
        response2.StatusCode.Should().Be(HttpStatusCode.OK);
        var flight3 = await DeserializeAsync<FlightDto>(response2, TestContext.Current.CancellationToken);
        flight3.Status.Should().BeEquivalentTo("Cancelled");
    }

    [Fact]
    public async Task AdjustStatus_Should_ReturnConflict_WhenDelayingArrivedFlight()
    {
        var ct = TestContext.Current.CancellationToken;
        var flight = await ScheduleFlightAsync(ct);
        var start = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        FlightMilestone[] milestones =
        [
            FlightMilestone.OffBlock,
        FlightMilestone.Takeoff,
        FlightMilestone.Landing,
        FlightMilestone.OnBlock
        ];
        for (var i = 0; i < milestones.Length; i++)
        {
            using var response = await RecordMilestoneAsync(flight.Id, milestones[i], start + Duration.FromMinutes(i * 10), ct);
            response.EnsureSuccessStatusCode();
        }
        var arrivedFlight = await LoadFlightAsync(flight.Id, ct);
        arrivedFlight.Status.Should().Be(FlightStatus.Arrived);
        var request = new AdjustFlightStatusDto("Delayed");
        using var invalidResponse = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/status", request, ct);
        await AssertProblemDetailsAsync(invalidResponse, HttpStatusCode.Conflict, "Cannot transition flight from Arrived to Delayed.", ct);
        var unchangedFlight = await LoadFlightAsync(flight.Id, ct);
        unchangedFlight.Status.Should().Be(FlightStatus.Arrived);
    }
    private async Task<HttpResponseMessage> RecordMilestoneAsync(Guid flightId, FlightMilestone milestone, Instant occurredAt, CancellationToken ct)
    {
        var request = new RecordFlightMilestoneDto(milestone.ToString(), occurredAt.ToDateTimeOffset());
        return await HttpClient.PatchAsJsonAsync($"flights/{flightId}/milestones", request, ct);
    }
    private async Task<Flight> LoadFlightAsync(Guid flightId, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Flights
                       .AsNoTracking()
                       .SingleAsync(f => f.Id == flightId, ct);
    }
}
