using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Flights.Core.Models;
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
        var flight = await ScheduleFlightAsync(TestContext.Current.CancellationToken);
        var start = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        FlightMilestone[] milestones =
        [
            FlightMilestone.OffBlock,
        FlightMilestone.Takeoff,
        FlightMilestone.Landing,
        FlightMilestone.OnBlock
        ];
        var error = "Cannot transition flight from Arrived to Delayed.";
        for (var i = 0; i < milestones.Length; i++)
        {
            await RecordMilestoneSuccessfullyAsync(flight.Id, milestones[i], start + Duration.FromMinutes(i * 10), TestContext.Current.CancellationToken);
        }
        var arrivedFlight = await LoadFlightAsync(flight.Id, TestContext.Current.CancellationToken);
        arrivedFlight.Status.Should().Be(FlightStatus.Arrived);
        var request = new AdjustFlightStatusDto("Delayed");
        using var invalidResponse = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/status", request, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(invalidResponse, HttpStatusCode.Conflict, error, TestContext.Current.CancellationToken);
        var unchangedFlight = await LoadFlightAsync(flight.Id, TestContext.Current.CancellationToken);
        unchangedFlight.Status.Should().Be(FlightStatus.Arrived);
    }
}
