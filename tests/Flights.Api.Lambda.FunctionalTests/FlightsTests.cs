using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Flights.Core.Models;
using NodaTime;
using Shared.Contracts;

namespace Flights.Api.Lambda.FunctionalTests;

public class FlightsTests : BaseFunctionalTest<FunctionalTestWebAppFactory>
{
    public FlightsTests(FunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Schedule_Should_ReturnBadRequest_WhenDepartureTimeIsInThePast()
    {
        var now = Clock.GetCurrentInstant();
        var departure = now.Minus(Duration.FromMinutes(30));
        var arrival = now.Plus(Duration.FromMinutes(30));
        var request = CreateValidScheduleRequest(
            departureLocalTime: departure.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            arrivalLocalTime: arrival.InZone(SchipholTimeZone).ToDateTimeUnspecified());
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        var expected = "Departure time cannot be in the past (Parameter 'args')";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Schedule_Should_ReturnBadRequest_WhenArrivalTimeIsBeforeDepartureTime()
    {
        var expected = "Arrival time cannot be before departure time (Parameter 'args')";
        var now = Clock.GetCurrentInstant();
        var soon = now.Plus(Duration.FromMinutes(30));
        var request = CreateValidScheduleRequest(
            departureLocalTime: soon.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            arrivalLocalTime: now.InZone(SchipholTimeZone).ToDateTimeUnspecified());
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Schedule_Should_ReturnNotFound_WhenAircraftDoesNotExist()
    {
        var id = Guid.NewGuid();
        var request = CreateValidScheduleRequest(aircraftId: id);
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        var expected = $"Aircraft with ID {id} not found";
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Schedule_Should_ReturnNotFound_WhenDepartureAirportDoesNotExist()
    {
        var id = Guid.NewGuid();
        var request = CreateValidScheduleRequest(departureAirportId: id);
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        var expected = $"Departure airport with ID {id} not found";
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Schedule_Should_ReturnNotFound_WhenArrivalAirportDoesNotExist()
    {
        var id = Guid.NewGuid();
        var request = CreateValidScheduleRequest(arrivalAirportId: id);
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        var expected = $"Arrival airport with ID {id} not found";
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Schedule_Should_ReturnBadRequest_WhenSchedulingAmbiguityPolicyIsInvalid()
    {
        var request = CreateValidScheduleRequest(schedulingAmbiguityPolicy: "None");
        var response = await HttpClient.PostAsJsonAsync("flights", request, TestContext.Current.CancellationToken);
        var expected = "Invalid scheduling ambiguity policy: None";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetById_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var id = Guid.NewGuid();
        var uri = new Uri($"flights/{id}", UriKind.Relative);
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AssignAircraft_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var id = Guid.NewGuid();
        var dto = new AssignAircraftToFlightDto(Guid.NewGuid());
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/aircraft", dto, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AdjustFlightPricing_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var id = Guid.NewGuid();
        var dto = new AdjustFlightPricingDto(500, 5000);
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/pricing", dto, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AdjustFlightStatus_Should_ReturnBadRequest_WhenFlightStatusIsInvalid()
    {
        var expected = "Only Delayed and Cancelled can be set directly. Record operational milestones to transition to EnRoute or Arrived.";
        var id = Guid.NewGuid();
        var dto = new AdjustFlightStatusDto("Asdf");
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/status", dto, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AdjustFlightStatus_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var id = Guid.NewGuid();
        var dto = new AdjustFlightStatusDto("Cancelled");
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/status", dto, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RescheduleFlight_Should_ReturnBadRequest_WhenSchedulingAmbiguityPolicyIsInvalid()
    {
        var id = Guid.NewGuid();
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 60);
        var arrivalInstant = departureInstant + FlightDuration;
        var dto = new RescheduleFlightDto
        {
            DepartureLocalTime = departureInstant.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            ArrivalLocalTime = arrivalInstant.InZone(SchipholTimeZone).ToDateTimeUnspecified(),
            SchedulingAmbiguityPolicy = "InvalidPolicy"
        };
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/schedule", dto, TestContext.Current.CancellationToken);
        var expected = "Invalid scheduling ambiguity policy";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RescheduleFlight_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var id = Guid.NewGuid();
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 60);
        var arrivalInstant = departureInstant + FlightDuration;
        var dto = new RescheduleFlightDto
        {
            DepartureLocalTime = departureInstant.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            ArrivalLocalTime = arrivalInstant.InZone(SchipholTimeZone).ToDateTimeUnspecified(),
            SchedulingAmbiguityPolicy = "ThrowWhenAmbiguous"
        };
        var response = await HttpClient.PatchAsJsonAsync($"flights/{id}/schedule", dto, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RecordOffBlockMilestone_Should_ReturnNotFound_WhenFlightDoesNotExist()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        using var response = await RecordMilestoneAsync(id, FlightMilestone.OffBlock, Clock.GetCurrentInstant(), ct);
        await AssertProblemDetailsAsync(response, HttpStatusCode.NotFound, $"Flight with ID {id} not found", ct);
    }

    [Fact]
    public async Task RecordOffBlockMilestone_Should_ReturnBadRequest_WhenFutureToleranceLimitIsViolated()
    {
        var ct = TestContext.Current.CancellationToken;
        var id = Guid.NewGuid();
        var occurredAt = Clock.GetCurrentInstant() + Duration.FromMinutes(15);
        using var response = await RecordMilestoneAsync(id, FlightMilestone.OffBlock, occurredAt, ct);
        var expected = "The request submitted a timestamp which violates the future tolerance limit.";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, ct);
    }

    [Fact]
    public async Task Flight_Lifecycle_Should_Succeed()
    {
        await VerifyFlightListIsEmptyAsync();
        var flight = await ScheduleAndVerifyFlightAsync(TestContext.Current.CancellationToken);
        await VerifyFlightIsListedAsync(flight);
        await VerifyFilteredListContainsFlightAsync(flight);
        await VerifyExcessPageReturnsLastPageAsync(flight);
        await VerifyFlightCanBeRetrievedByIdAsync(flight);
        flight = await AssignAircraftAsync(flight, Aircraft2);
        flight = await AdjustPricingAsync(flight, new AdjustFlightPricingDto(500, 5000));
        var dto = new AdjustFlightPricingDto(-500, 5000);
        var response = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/pricing", dto, TestContext.Current.CancellationToken);
        var pricingError = "Value must be greater than or equal to zero. (Parameter 'amount')";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, pricingError, TestContext.Current.CancellationToken);
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, -59);
        var arrivalInstant = departureInstant + FlightDuration;
        var departureZoned = departureInstant.InZone(IncheonTimeZone);
        var arrivalZoned = arrivalInstant.InZone(SchipholTimeZone);
        var dto2 = new RescheduleFlightDto
        {
            DepartureLocalTime = departureZoned.ToDateTimeUnspecified(),
            ArrivalLocalTime = arrivalZoned.ToDateTimeUnspecified(),
            SchedulingAmbiguityPolicy = "ThrowWhenAmbiguous"
        };
        var response2 = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/schedule", dto2, TestContext.Current.CancellationToken);
        var scheduleError = "Departure time cannot be in the past (Parameter 'args')";
        await AssertProblemDetailsAsync(response2, HttpStatusCode.BadRequest, scheduleError, TestContext.Current.CancellationToken);
        await RescheduleFlightAsync(flight);
        await RecordOffBlockMilestoneAsync(flight);
    }
    private async Task VerifyFlightListIsEmptyAsync()
    {
        var flights = await ListFlightsAsync(new Uri("flights", UriKind.Relative));
        flights.Should().BeEquivalentTo(new FlightListDto([], 1, 50, 0, false));
    }
    private async Task VerifyFlightIsListedAsync(FlightDto flight)
    {
        var flights = await ListFlightsAsync(new Uri("flights", UriKind.Relative));
        flights.Should().BeEquivalentTo(new FlightListDto([flight], 1, 50, 1, false));
    }
    private async Task VerifyFilteredListContainsFlightAsync(FlightDto flight)
    {
        var uri = new Uri($"flights?from={Incheon.IataCode}&to={Schiphol.IataCode}&page=1&pageSize=50", UriKind.Relative);
        var flights = await ListFlightsAsync(uri);
        flights.Should().BeEquivalentTo(new FlightListDto([flight], 1, 50, 1, false));
    }
    private async Task VerifyExcessPageReturnsLastPageAsync(FlightDto flight)
    {
        var uri = new Uri($"flights?from={Incheon.IataCode}&to={Schiphol.IataCode}&page=2&pageSize=50", UriKind.Relative);
        var flights = await ListFlightsAsync(uri);
        flights.Should().BeEquivalentTo(new FlightListDto([flight], 1, 50, 1, false));
    }
    private async Task VerifyFlightCanBeRetrievedByIdAsync(FlightDto flight)
    {
        var uri = new Uri($"flights/{flight.Id}", UriKind.Relative);
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var fetchedFlight = await DeserializeAsync<FlightDto>(response, TestContext.Current.CancellationToken);
        fetchedFlight.Should().BeEquivalentTo(flight);
    }
    private async Task<FlightDto> AssignAircraftAsync(FlightDto flight, Aircraft aircraft)
    {
        var request = new AssignAircraftToFlightDto(aircraft.Id);
        var response = await HttpClient.PatchAsJsonAsync(
            $"flights/{flight.Id}/aircraft",
            request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var updatedFlight = await DeserializeAsync<FlightDto>(response, TestContext.Current.CancellationToken);
        updatedFlight.AircraftId.Should().Be(aircraft.Id);
        return updatedFlight;
    }
    private async Task<FlightDto> AdjustPricingAsync(FlightDto flight, AdjustFlightPricingDto request)
    {
        var response = await HttpClient.PatchAsJsonAsync(
            $"flights/{flight.Id}/pricing",
            request,
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var updatedFlight = await DeserializeAsync<FlightDto>(response, TestContext.Current.CancellationToken);
        updatedFlight.Should().Match<FlightDto>(x =>
            x.AircraftId == flight.AircraftId &&
            x.Status == "Scheduled" &&
            x.EconomyPrice == request.EconomyPrice &&
            x.BusinessPrice == request.BusinessPrice);
        return updatedFlight;
    }
    private async Task RescheduleFlightAsync(FlightDto flight)
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 35);
        var arrivalInstant = departureInstant + FlightDuration;
        var departureZoned = departureInstant.InZone(IncheonTimeZone);
        var arrivalZoned = arrivalInstant.InZone(SchipholTimeZone);
        var request = new RescheduleFlightDto
        {
            DepartureLocalTime = departureZoned.ToDateTimeUnspecified(),
            ArrivalLocalTime = arrivalZoned.ToDateTimeUnspecified(),
            SchedulingAmbiguityPolicy = "ThrowWhenAmbiguous"
        };
        var response = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/schedule", request, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var rescheduledFlight = await DeserializeAsync<FlightDto>(response, TestContext.Current.CancellationToken);
        rescheduledFlight.Should().Match<FlightDto>(x =>
            x.DepartureTime == departureZoned.ToDateTimeOffset() &&
            x.ArrivalTime == arrivalZoned.ToDateTimeOffset() &&
            x.Status == "Scheduled" &&
            x.EconomyPrice == flight.EconomyPrice &&
            x.BusinessPrice == flight.BusinessPrice &&
            x.AircraftId == flight.AircraftId);
    }
    private async Task RecordOffBlockMilestoneAsync(FlightDto flight)
    {
        var ct = TestContext.Current.CancellationToken;
        using var response = await RecordMilestoneAsync(flight.Id, FlightMilestone.OffBlock, Clock.GetCurrentInstant(), ct);
        response.EnsureSuccessStatusCode();
        var enRouteFlight = await DeserializeAsync<FlightDto>(response, ct);
        enRouteFlight.Status.Should().BeEquivalentTo("EnRoute");
    }
    private async Task<FlightListDto> ListFlightsAsync(Uri uri)
    {
        var response = await HttpClient.GetAsync(uri, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return await DeserializeAsync<FlightListDto>(response, TestContext.Current.CancellationToken);
    }
    private async Task<FlightDto> ScheduleAndVerifyFlightAsync(CancellationToken ct)
    {
        var departureInstant =
            TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        var departureZoned = departureInstant.InZone(IncheonTimeZone);
        var arrivalZoned = arrivalInstant.InZone(SchipholTimeZone);
        var request = CreateValidScheduleRequest(
            departureLocalTime: departureZoned.ToDateTimeUnspecified(),
            arrivalLocalTime: arrivalZoned.ToDateTimeUnspecified());
        var flight = await ScheduleFlightAsync(request, ct);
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
            x.Duration == FlightDuration.ToTimeSpan() &&
            x.EconomyPrice == request.EconomyPrice &&
            x.BusinessPrice == request.BusinessPrice &&
            x.AircraftId == request.AircraftId &&
            x.AircraftEquipmentCode == Aircraft1.EquipmentCode &&
            x.Status == "Scheduled" &&
            x.AircraftTailNumber == Aircraft1.TailNumber);
        return flight;
    }
}
