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
        var flight = await ScheduleFlightAsync(TestContext.Current.CancellationToken);
        var competingPricing = new AdjustFlightPricingDto(450, 4500);
        Factory.Services
               .GetRequiredService<ForceFlightConcurrencyConflictInterceptor>()
               .Arm(flight.Id, (flightId, token) => AdjustPricingOutOfBandAsync(flightId, competingPricing, token));
        var request = new AdjustFlightPricingDto(500, 5000);
        var response = await HttpClient.PatchAsJsonAsync($"flights/{flight.Id}/pricing", request, TestContext.Current.CancellationToken);
        await AssertProblemDetailsAsync(response, HttpStatusCode.Conflict, ConcurrencyConflictDetail, TestContext.Current.CancellationToken);
        var persisted = await LoadFlightAsync(flight.Id, TestContext.Current.CancellationToken);
        persisted.EconomyPrice.Amount.Should().Be(competingPricing.EconomyPrice);
        persisted.BusinessPrice.Amount.Should().Be(competingPricing.BusinessPrice);
        using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var pricingEventContents = await db.Set<OutboxMessage>()
                                           .AsNoTracking()
                                           .Where(m => m.Name == nameof(FlightPricingAdjustedEvent))
                                           .Select(m => m.Content)
                                           .ToListAsync(TestContext.Current.CancellationToken);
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
    private async Task AdjustPricingOutOfBandAsync(Guid flightId, AdjustFlightPricingDto pricing, CancellationToken ct)
    {
        using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var flight = await db.Flights.SingleAsync(f => f.Id == flightId, ct);
        flight.AdjustPricing(new Money(pricing.EconomyPrice), new Money(pricing.BusinessPrice), Clock.GetCurrentInstant());
        await db.SaveChangesAsync(ct);
    }
}
