using System.Diagnostics;
using System.Globalization;
using System.Text;
using Aircraft.Core.Models;
using Aircraft.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared;
using Shared.Contracts;

namespace Aircraft.Infrastructure;

public sealed class FlightArrivalNotificationProcessor
{
    private readonly IDbContextFactory<ApplicationDbContext> _contextFactory;
    private readonly ILogger<FlightArrivalNotificationProcessor> _logger;
    private readonly TimeProvider _timeProvider;
    public FlightArrivalNotificationProcessor(IDbContextFactory<ApplicationDbContext> contextFactory,
                                              ILogger<FlightArrivalNotificationProcessor> logger,
                                              TimeProvider timeProvider)
    {
        _contextFactory = contextFactory;
        _logger = logger;
        _timeProvider = timeProvider;
    }
    public Task<FlightArrivalProcessingResult> ProcessAsync(FlightArrivedEvent evnt, CancellationToken cancellationToken = default)
        => AircraftConcurrencyRetry.ExecuteAsync(async ct =>
    {
        var stopwatch = Stopwatch.StartNew();
        await using var ctx = await _contextFactory.CreateDbContextAsync(ct);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("DbContext created after {ElapsedMs} ms", stopwatch.Elapsed.TotalMilliseconds);
        }
        stopwatch.Restart();
        _ = ctx.Model;
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("EF model initialised after {ElapsedMs} ms", stopwatch.Elapsed.TotalMilliseconds);
        }
        stopwatch.Restart();
        await using var transaction = await ctx.Database.BeginTransactionAsync(ct);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Transaction started after {ElapsedMs} ms", stopwatch.Elapsed.TotalMilliseconds);
        }
        stopwatch.Restart();
        var claimed = await ctx.Database.ExecuteSqlInterpolatedAsync(
        $"""
            INSERT INTO aircraft.inbox_messages
                (event_id, processed_on_utc)
            VALUES
                ({evnt.Id}, now())
            ON CONFLICT (event_id) DO NOTHING;
        """, ct);
        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Inbox claimed after {ElapsedMs} ms", stopwatch.Elapsed.TotalMilliseconds);
        }
        stopwatch.Stop();
        if (claimed == 0)
        {
            return FlightArrivalProcessingResult.Duplicate;
        }
        var aircraft = await ctx.Aircraft.SingleOrDefaultAsync(a => a.Id == evnt.AircraftId, ct);
        if (aircraft is null)
        {
            throw new InvalidOperationException($"Aircraft with ID {evnt.AircraftId} was not found.");
        }
        var now = _timeProvider.GetUtcNow();
        var milestones = new FlightMilestones(evnt.OffBlockAt, evnt.TakeOffAt, evnt.LandingAt, evnt.OnBlockAt);
        var args = new CompletedFlightCreationArgs
        {
            ArrivalAirportIcao = evnt.ArrivalAirportIcaoCode,
            CreatedAt = now,
            DepartureAirportIcao = evnt.DepartureAirportIcaoCode,
            Id = evnt.FlightId,
            Milestones = milestones
        };
        var flight = CompletedFlight.Create(args);
        var history = await RecordCompletedFlightAsync(ctx, evnt.Id, evnt.AircraftId, flight, ct);
        if (aircraft.IsStaleFlightMovement(milestones.OnBlockAt))
        {
            await transaction.CommitAsync(ct);
            return new FlightArrivalProcessingResult(history, AircraftFlightStatusProcessingResult.Stale);
        }
        aircraft.MarkAsParked(evnt.ArrivalAirportIcaoCode, milestones.OnBlockAt, now);
        await ctx.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new FlightArrivalProcessingResult(history, AircraftFlightStatusProcessingResult.Applied);
    }, cancellationToken);

    private static async Task<CompletedFlightRecordingResult> RecordCompletedFlightAsync(ApplicationDbContext ctx,
                                                                                         Guid eventId,
                                                                                         Guid aircraftId,
                                                                                         CompletedFlight flight,
                                                                                         CancellationToken cancellationToken)
    {
        var inserted = await ctx.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO aircraft.completed_flight
                (id, aircraft_id, departure_airport_icao, arrival_airport_icao,
                 milestones_off_block_at, milestones_take_off_at,
                 milestones_landing_at, milestones_on_block_at, created_at)
            VALUES
                ({flight.Id}, {aircraftId}, {flight.DepartureAirportIcao}, {flight.ArrivalAirportIcao},
                 {flight.Milestones.OffBlockAt}, {flight.Milestones.TakeOffAt},
                 {flight.Milestones.LandingAt}, {flight.Milestones.OnBlockAt}, {flight.CreatedAt})
            ON CONFLICT (id) DO NOTHING;
            """, cancellationToken);
        if (inserted == 1)
        {
            return CompletedFlightRecordingResult.Recorded;
        }
        var matchesExisting = await ctx.Set<CompletedFlight>()
                                       .Where(new MatchingCompletedFlightSpecification(aircraftId, flight))
                                       .AnyAsync(cancellationToken);
        if (!matchesExisting)
        {
            var message = new StringBuilder();
            message.Append(CultureInfo.InvariantCulture, $"Event {eventId} reports flight {flight.Id} as completed by aircraft {aircraftId}. ");
            message.Append("The existing completed-flight record contains conflicting details. ");
            message.Append("The existing record has not been modified.");
            throw new CompletedFlightConflictException(message.ToString());
        }
        return CompletedFlightRecordingResult.AlreadyRecorded;
    }
}
