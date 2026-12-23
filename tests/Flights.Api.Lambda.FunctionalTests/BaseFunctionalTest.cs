using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Flights.Core.Models;
using Flights.Infrastructure.Database;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults.Extensions;

namespace Flights.Api.Lambda.FunctionalTests;

public abstract class BaseFunctionalTest<TFactory> : IClassFixture<TFactory> where TFactory : FunctionalTestWebAppFactory
{
    protected BaseFunctionalTest(TFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory.IncheonAirport);
        ArgumentNullException.ThrowIfNull(factory.SchipholAirport);
        ArgumentNullException.ThrowIfNull(factory.Aircraft1);
        ArgumentNullException.ThrowIfNull(factory.Aircraft2);
        Factory = factory;
        HttpClient = factory.CreateClient();
        Incheon = factory.IncheonAirport;
        Schiphol = factory.SchipholAirport;
        Aircraft1 = factory.Aircraft1;
        Aircraft2 = factory.Aircraft2;
        Clock = factory.Services.GetRequiredService<IClock>();
    }
    protected Aircraft Aircraft1 { get; }
    protected Aircraft Aircraft2 { get; }
    protected IClock Clock { get; }
    protected TFactory Factory { get; }
    protected static readonly Duration FlightDuration = Duration.FromHours(10) + Duration.FromMinutes(30);
    protected HttpClient HttpClient { get; }
    protected Airport Incheon { get; }
    protected static readonly DateTimeZone IncheonTimeZone = DateTimeZoneProviders.Tzdb["Asia/Seoul"];
    protected Airport Schiphol { get; }
    protected static readonly DateTimeZone SchipholTimeZone = DateTimeZoneProviders.Tzdb["Europe/Amsterdam"];
    protected static async Task AssertProblemDetailsAsync(HttpResponseMessage response,
                                                          HttpStatusCode expectedStatusCode,
                                                          string detail,
                                                          CancellationToken ct)
    {
        response.StatusCode.Should().Be(expectedStatusCode);
        var expected = expectedStatusCode.CreateExpectedProblemDetails(detail);
        var actual = await DeserializeAsync<ProblemDetails>(response, ct);
        actual.Should().BeEquivalentTo(expected, options => options.Excluding(p => p.Extensions));
    }
    protected static async Task AssertProblemDetailsWithDetailPrefixAsync(HttpResponseMessage response,
                                                                                       HttpStatusCode expectedStatusCode,
                                                                                       string expectedDetailPrefix,
                                                                                       CancellationToken ct)
    {
        response.StatusCode.Should().Be(expectedStatusCode);
        var expected = expectedStatusCode.CreateExpectedProblemDetails(expectedDetailPrefix);
        var actual = await DeserializeAsync<ProblemDetails>(response, ct);
        actual.Should().BeEquivalentTo(expected, options => options.Excluding(p => p.Extensions).Excluding(p => p.Detail));
        actual.Detail.Should().StartWith(expectedDetailPrefix);
    }
    protected static async Task<T> DeserializeAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        var result = await response.Content.ReadFromJsonAsync<T>(ct);
        if (result is null)
        {
            throw new JsonException($"Deserialisation of HTTP response content to type {typeof(T).FullName} returned null.");
        }
        return result;
    }
    protected ScheduleFlightDto CreateValidScheduleRequest(
    Guid? aircraftId = null,
    Guid? departureAirportId = null,
    Guid? arrivalAirportId = null,
    DateTime? departureLocalTime = null,
    DateTime? arrivalLocalTime = null,
    string schedulingAmbiguityPolicy = "ThrowWhenAmbiguous",
    string flightNumberIata = "EB1",
    string flightNumberIcao = "EBY1")
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        return new ScheduleFlightDto
        {
            AircraftId = aircraftId ?? Aircraft1.Id,
            FlightNumberIata = flightNumberIata,
            FlightNumberIcao = flightNumberIcao,
            DepartureAirportId = departureAirportId ?? Incheon.Id,
            DepartureLocalTime = departureLocalTime ??
                departureInstant.InZone(IncheonTimeZone)
                                .ToDateTimeUnspecified(),
            ArrivalAirportId = arrivalAirportId ?? Schiphol.Id,
            ArrivalLocalTime = arrivalLocalTime ??
                arrivalInstant.InZone(SchipholTimeZone)
                              .ToDateTimeUnspecified(),
            EconomyPrice = 400,
            BusinessPrice = 4000,
            SchedulingAmbiguityPolicy = schedulingAmbiguityPolicy,
            OperationType = "RevenuePassenger"
        };
    }
    protected async Task<FlightDto> ScheduleFlightAsync(ScheduleFlightDto request, CancellationToken ct)
    {
        using var response = await HttpClient.PostAsJsonAsync("flights", request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var problemDetails = await DeserializeAsync<ProblemDetails>(response, ct);
            throw new HttpRequestException($"Scheduling flight failed with status code {response.StatusCode}: {problemDetails.Detail}");
        }
        return await DeserializeAsync<FlightDto>(response, ct);
    }
    protected Task<FlightDto> ScheduleFlightAsync(CancellationToken ct) => ScheduleFlightAsync(CreateValidScheduleRequest(), ct);
    protected async Task<Flight> LoadFlightAsync(Guid flightId, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Flights
                       .AsNoTracking()
                       .SingleAsync(f => f.Id == flightId, ct);
    }
    protected Task<HttpResponseMessage> RecordMilestoneAsync(Guid flightId, FlightMilestone milestone, Instant occurredAt, CancellationToken ct)
    {
        var request = new RecordFlightMilestoneDto(milestone.ToString(), occurredAt.ToDateTimeOffset());
        return HttpClient.PatchAsJsonAsync($"flights/{flightId}/milestones", request, ct);
    }
    protected async Task RecordMilestoneSuccessfullyAsync(Guid flightId, FlightMilestone milestone, Instant occurredAt, CancellationToken ct)
    {
        using var response = await RecordMilestoneAsync(flightId, milestone, occurredAt, ct);
        response.EnsureSuccessStatusCode();
    }
}
