using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Flights.Core.Models;
using Flights.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shared.Contracts;
using Shared.TransactionalOutbox;

namespace Flights.Api.Lambda.FunctionalTests;

public sealed class FlightConcurrencyFunctionalTests : BaseFunctionalTest<ConcurrencyFunctionalTestWebAppFactory>
{
    private const string ConcurrencyConflictDetail = "The resource has changed or is no longer available. Refresh its state before retrying the operation.";
    public FlightConcurrencyFunctionalTests(ConcurrencyFunctionalTestWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task AdjustFlightPricing_should_return_conflict_when_flight_was_modified_concurrently()
    {
        var ct = TestContext.Current.CancellationToken;
        var flight = await ScheduleFlightAsync(ct);
        var competingPricing = new AdjustFlightPricingDto(450, 4500);
        Factory.Services
               .GetRequiredService<ForceFlightConcurrencyConflictInterceptor>()
               .Arm(flight.Id, (flightId, token) => AdjustPricingOutOfBandAsync(flightId, competingPricing, token));
        var response = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/pricing", new AdjustFlightPricingDto(500, 5000), ct);
        await AssertProblemDetailsAsync(response, HttpStatusCode.Conflict, ConcurrencyConflictDetail, ct);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var persisted = await db.Flights
                                .AsNoTracking()
                                .SingleAsync(f => f.Id == flight.Id, ct);
        persisted.EconomyPrice.Amount.Should().Be(competingPricing.EconomyPrice);
        persisted.BusinessPrice.Amount.Should().Be(competingPricing.BusinessPrice);
        var pricingEventContents = await db.Set<OutboxMessage>()
                                           .AsNoTracking()
                                           .Where(m => m.Name == nameof(FlightPricingAdjustedEvent))
                                           .Select(m => m.Content)
                                           .ToListAsync(ct);
        pricingEventContents.Select(content => JsonSerializer.Deserialize<FlightPricingAdjustedEvent>(content, JsonSerializerOptions.Web))
                            .Where(e => e?.FlightId == flight.Id)
                            .Should()
                            .ContainSingle()
                            .Which
                            .Should()
                            .Match<FlightPricingAdjustedEvent>(e =>
                                e.EconomyPrice == competingPricing.EconomyPrice &&
                                e.BusinessPrice == competingPricing.BusinessPrice);
    }

    private async Task<FlightDto> ScheduleFlightAsync(CancellationToken ct)
    {
        var departureInstant = TimeHelpers.MinutesFromNowRoundedUp(Clock, 30);
        var arrivalInstant = departureInstant + FlightDuration;
        var request = new ScheduleFlightDto
        {
            AircraftId = Aircraft1.Id,
            FlightNumberIata = "EB1",
            FlightNumberIcao = "EBY1",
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
        return await DeserializeAsync<FlightDto>(response, ct);
    }

    private async Task AdjustPricingOutOfBandAsync(Guid flightId, AdjustFlightPricingDto pricing, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var flight = await db.Flights.SingleAsync(f => f.Id == flightId, ct);
        flight.AdjustPricing(new Money(pricing.EconomyPrice), new Money(pricing.BusinessPrice), Clock.GetCurrentInstant());
        await db.SaveChangesAsync(ct);
    }
}
