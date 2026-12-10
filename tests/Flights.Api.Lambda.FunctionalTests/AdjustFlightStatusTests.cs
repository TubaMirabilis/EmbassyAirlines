using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Flights.Core.Models;
using Flights.Infrastructure.Database;
using Microsoft.AspNetCore.Mvc;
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
    private async Task<FlightDto> ScheduleFlightAsync(CancellationToken ct)
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        var departureZoned = departureInstant.InZone(IncheonTimeZone);
        var arrivalZoned = arrivalInstant.InZone(SchipholTimeZone);
        var request = CreateValidScheduleRequest(
            departureLocalTime: departureZoned.ToDateTimeUnspecified(),
            arrivalLocalTime: arrivalZoned.ToDateTimeUnspecified());
        var duration = FlightDuration.ToTimeSpan();
        var response = await HttpClient.PostAsJsonAsync("flights", request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var problemDetails = await DeserializeAsync<ProblemDetails>(response, ct);
            throw new HttpRequestException($"Scheduling flight failed with status code {response.StatusCode}: {problemDetails.Detail}");
        }
        var flight = await DeserializeAsync<FlightDto>(response, ct);
        flight.Should().Match<FlightDto>(x =>
            x.FlightNumberIata == request.FlightNumberIata &&
            x.FlightNumberIcao == request.FlightNumberIcao &&
            x.DepartureAirportId == request.DepartureAirportId &&
            x.DepartureAirportIataCode == Incheon.IataCode &&
            x.DepartureAirportIcaoCode == Incheon.IcaoCode &&
            x.DepartureAirportName == Incheon.Name &&
            x.DepartureAirportTimeZoneId == Incheon.TimeZoneId &&
            x.ArrivalAirportId == request.ArrivalAirportId &&
            x.ArrivalAirportIataCode == Schiphol.IataCode &&
            x.ArrivalAirportIcaoCode == Schiphol.IcaoCode &&
            x.ArrivalAirportName == Schiphol.Name &&
            x.ArrivalAirportTimeZoneId == Schiphol.TimeZoneId &&
            x.DepartureTime == departureZoned.ToDateTimeOffset() &&
            x.ArrivalTime == arrivalZoned.ToDateTimeOffset() &&
            x.Duration == duration &&
            x.EconomyPrice == request.EconomyPrice &&
            x.BusinessPrice == request.BusinessPrice &&
            x.AircraftId == request.AircraftId &&
            x.AircraftEquipmentCode == Aircraft1.EquipmentCode &&
            x.Status == "Scheduled" &&
            x.AircraftTailNumber == Aircraft1.TailNumber);
        return flight;
    }
    private ScheduleFlightDto CreateValidScheduleRequest(
        Guid? aircraftId = null,
        Guid? departureAirportId = null,
        Guid? arrivalAirportId = null,
        DateTime? departureLocalTime = null,
        DateTime? arrivalLocalTime = null,
        string schedulingAmbiguityPolicy = "ThrowWhenAmbiguous")
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        return new ScheduleFlightDto
        {
            AircraftId = aircraftId ?? Aircraft1.Id,
            FlightNumberIata = "EB1",
            FlightNumberIcao = "EBY1",
            DepartureAirportId = departureAirportId ?? Incheon.Id,
            DepartureLocalTime = departureLocalTime ?? departureInstant.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            ArrivalAirportId = arrivalAirportId ?? Schiphol.Id,
            ArrivalLocalTime = arrivalLocalTime ?? arrivalInstant.InZone(SchipholTimeZone).ToDateTimeUnspecified(),
            EconomyPrice = 400,
            BusinessPrice = 4000,
            SchedulingAmbiguityPolicy = schedulingAmbiguityPolicy,
            OperationType = "RevenuePassenger"
        };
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
