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

public sealed class FlightMilestoneTests : BaseFunctionalTest<FunctionalTestWebAppFactory>
{
    public FlightMilestoneTests(FunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData(FlightMilestone.Takeoff)]
    [InlineData(FlightMilestone.Landing)]
    [InlineData(FlightMilestone.OnBlock)]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenFlightIsNotEnRoute(FlightMilestone milestone)
    {
        var ct = TestContext.Current.CancellationToken;
        var expected = $"Cannot record {milestone} for a flight with status Scheduled. The flight must be EnRoute.";
        var flightId = await ScheduleFlightAsync(ct);
        var occurredAt = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        using var response = await RecordMilestoneAsync(flightId, milestone, occurredAt, ct);
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, ct);
    }

    [Theory]
    [InlineData(FlightMilestone.Takeoff)]
    [InlineData(FlightMilestone.Landing)]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenMilestoneAlreadyRecorded(FlightMilestone milestone)
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
        var start = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        using (var offBlock = await RecordMilestoneAsync(flightId, FlightMilestone.OffBlock, start, ct))
        {
            offBlock.EnsureSuccessStatusCode();
        }
        var occurredAt = start + Duration.FromMinutes(10);
        if (milestone == FlightMilestone.Landing)
        {
            using var takeoff = await RecordMilestoneAsync(flightId, FlightMilestone.Takeoff, occurredAt, ct);
            takeoff.EnsureSuccessStatusCode();
            occurredAt += Duration.FromMinutes(10);
        }
        using (var first = await RecordMilestoneAsync(flightId, milestone, occurredAt, ct))
        {
            first.EnsureSuccessStatusCode();
        }
        using var duplicate = await RecordMilestoneAsync(flightId, milestone, occurredAt, ct);
        await AssertProblemDetailsAsync(duplicate, HttpStatusCode.BadRequest, $"The {milestone} milestone has already been recorded.", ct);
    }

    [Theory]
    [InlineData(FlightMilestone.Takeoff)]
    [InlineData(FlightMilestone.Landing)]
    [InlineData(FlightMilestone.OnBlock)]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenTimestampPrecedesPreviousMilestone(FlightMilestone milestone)
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
        var start = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        FlightMilestone[] prerequisites = milestone switch
        {
            FlightMilestone.Takeoff => [FlightMilestone.OffBlock],
            FlightMilestone.Landing => [FlightMilestone.OffBlock, FlightMilestone.Takeoff],
            FlightMilestone.OnBlock => [FlightMilestone.OffBlock, FlightMilestone.Takeoff, FlightMilestone.Landing],
            _ => throw new ArgumentOutOfRangeException(nameof(milestone))
        };
        for (var i = 0; i < prerequisites.Length; i++)
        {
            using var response = await RecordMilestoneAsync(flightId, prerequisites[i], start + Duration.FromMinutes(i * 10), ct);
            response.EnsureSuccessStatusCode();
        }
        var invalidTime = start + Duration.FromMinutes((prerequisites.Length - 1) * 10 - 1);
        using var invalidResponse = await RecordMilestoneAsync(flightId, milestone, invalidTime, ct);
        var previousMilestone = prerequisites[^1];
        var expected = $"The {milestone} timestamp cannot be earlier than the {previousMilestone} timestamp. (Parameter 'occurredAt')";
        await AssertProblemDetailsWithDetailPrefixAsync(invalidResponse, HttpStatusCode.BadRequest, expected, ct);
    }

    [Fact]
    public async Task RecordMilestone_Should_NotMoveUpdatedAtBackwards_WhenMilestonesAreRecordedRetrospectively()
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
        var previousUpdatedAt = (await LoadFlightAsync(flightId, ct)).UpdatedAt;

        // Every milestone happened before the flight was even scheduled. Whole-minute
        // instants round-trip through PostgreSQL's microsecond precision unchanged.
        var offBlockAt = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        (FlightMilestone Milestone, Instant OccurredAt)[] milestones =
        [
            (FlightMilestone.OffBlock, offBlockAt),
            (FlightMilestone.Takeoff, offBlockAt + Duration.FromMinutes(10)),
            (FlightMilestone.Landing, offBlockAt + Duration.FromMinutes(40)),
            (FlightMilestone.OnBlock, offBlockAt + Duration.FromMinutes(50)),
        ];

        foreach (var (milestone, occurredAt) in milestones)
        {
            var requestedAt = Clock.GetCurrentInstant();
            var request = new RecordFlightMilestoneDto(milestone.ToString(), occurredAt.ToDateTimeOffset());
            var response = await HttpClient.PatchAsJsonAsync($"flights/{flightId}/milestones", request, ct);
            response.EnsureSuccessStatusCode();

            var flight = await LoadFlightAsync(flightId, ct);
            GetMilestoneAt(flight, milestone).Should().Be(occurredAt);
            flight.UpdatedAt.Should().BeGreaterThanOrEqualTo(requestedAt);
            flight.UpdatedAt.Should().BeGreaterThanOrEqualTo(previousUpdatedAt);
            previousUpdatedAt = flight.UpdatedAt;
        }

        (await LoadFlightAsync(flightId, ct)).Status.Should().Be(FlightStatus.Arrived);
    }


    [Theory]
    [InlineData(FlightMilestone.Landing)]
    [InlineData(FlightMilestone.OnBlock)]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenPrerequisiteMilestoneIsMissing(FlightMilestone milestone)
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
        var occurredAt = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        using (var offBlock = await RecordMilestoneAsync(flightId, FlightMilestone.OffBlock, occurredAt, ct))
        {
            offBlock.EnsureSuccessStatusCode();
        }
        using var response = await RecordMilestoneAsync(flightId, milestone, occurredAt + Duration.FromMinutes(10), ct);
        var missingMilestone = milestone switch
        {
            FlightMilestone.Landing => FlightMilestone.Takeoff,
            FlightMilestone.OnBlock => FlightMilestone.Landing,
            _ => throw new ArgumentOutOfRangeException(nameof(milestone))
        };
        var expected = $"Cannot record {milestone} before the {missingMilestone} milestone.";
        await AssertProblemDetailsAsync(response, HttpStatusCode.BadRequest, expected, ct);
        var flight = await LoadFlightAsync(flightId, ct);
        flight.Status.Should().Be(FlightStatus.EnRoute);
        GetMilestoneAt(flight, milestone).Should().BeNull();
    }

    [Fact]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenOffBlockIsRecordedTwice()
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
        var occurredAt = TimeHelpers.MinutesFromNowRoundedUp(Clock, -60);
        using (var first = await RecordMilestoneAsync(flightId, FlightMilestone.OffBlock, occurredAt, ct))
        {
            first.EnsureSuccessStatusCode();
        }
        using var duplicate = await RecordMilestoneAsync(flightId, FlightMilestone.OffBlock, occurredAt + Duration.FromMinutes(10), ct);
        var expected = "Cannot record OffBlock for a flight with status EnRoute. The flight must be Scheduled or Delayed.";
        await AssertProblemDetailsAsync(duplicate, HttpStatusCode.BadRequest, expected, ct);
        var flight = await LoadFlightAsync(flightId, ct);
        flight.Status.Should().Be(FlightStatus.EnRoute);
        flight.OffBlockAt.Should().Be(occurredAt);
    }

    [Fact]
    public async Task RecordMilestone_Should_ReturnBadRequest_WhenOnBlockIsRecordedTwice()
    {
        var ct = TestContext.Current.CancellationToken;
        var flightId = await ScheduleFlightAsync(ct);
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
            using var response = await RecordMilestoneAsync(flightId, milestones[i], start + Duration.FromMinutes(i * 10), ct);
            response.EnsureSuccessStatusCode();
        }
        var originalOnBlockAt = start + Duration.FromMinutes(30);
        using var duplicate = await RecordMilestoneAsync(flightId, FlightMilestone.OnBlock, start + Duration.FromMinutes(40), ct);
        var expected = "Cannot record OnBlock for a flight with status Arrived. The flight must be EnRoute.";
        await AssertProblemDetailsAsync(duplicate, HttpStatusCode.BadRequest, expected, ct);
        var flight = await LoadFlightAsync(flightId, ct);
        flight.Status.Should().Be(FlightStatus.Arrived);
        flight.OnBlockAt.Should().Be(originalOnBlockAt);
    }

    private static Instant? GetMilestoneAt(Flight flight, FlightMilestone milestone) => milestone switch
    {
        FlightMilestone.OffBlock => flight.OffBlockAt,
        FlightMilestone.Takeoff => flight.TakeoffAt,
        FlightMilestone.Landing => flight.LandingAt,
        FlightMilestone.OnBlock => flight.OnBlockAt,
        _ => throw new ArgumentOutOfRangeException(nameof(milestone))
    };

    private async Task<Flight> LoadFlightAsync(Guid flightId, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Flights
                       .AsNoTracking()
                       .SingleAsync(f => f.Id == flightId, ct);
    }

    private async Task<Guid> ScheduleFlightAsync(CancellationToken ct)
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        var request = new ScheduleFlightDto
        {
            AircraftId = Aircraft1.Id,
            FlightNumberIata = "EB2",
            FlightNumberIcao = "EBY2",
            DepartureAirportId = Incheon.Id,
            DepartureLocalTime = departureInstant.InZone(IncheonTimeZone).ToDateTimeUnspecified(),
            ArrivalAirportId = Schiphol.Id,
            ArrivalLocalTime = arrivalInstant.InZone(SchipholTimeZone).ToDateTimeUnspecified(),
            EconomyPrice = 400,
            BusinessPrice = 4000,
            SchedulingAmbiguityPolicy = "ThrowWhenAmbiguous",
            OperationType = "RevenuePassenger"
        };
        var response = await HttpClient.PostAsJsonAsync("flights", request, ct);
        response.EnsureSuccessStatusCode();
        var flight = await DeserializeAsync<FlightDto>(response, ct);
        return flight.Id;
    }

    private async Task<HttpResponseMessage> RecordMilestoneAsync(
    Guid flightId,
    FlightMilestone milestone,
    Instant occurredAt,
    CancellationToken ct)
    {
        var request = new RecordFlightMilestoneDto(
            milestone.ToString(),
            occurredAt.ToDateTimeOffset());

        return await HttpClient.PatchAsJsonAsync(
            $"flights/{flightId}/milestones",
            request,
            ct);
    }
}
