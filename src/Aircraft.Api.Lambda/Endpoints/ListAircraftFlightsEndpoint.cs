using Aircraft.Core.Specifications;
using Aircraft.Infrastructure.Database;
using ErrorOr;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Shared;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults;

namespace Aircraft.Api.Lambda.Endpoints;

internal sealed class ListAircraftFlightsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
        => app.MapGet("aircraft/{id}/flights", InvokeAsync)
              .WithSummary("List completed flights operated by an aircraft with optional filtering and pagination")
              .Produces<CompletedFlightListDto>(StatusCodes.Status200OK)
              .ProducesProblem(StatusCodes.Status400BadRequest)
              .ProducesProblem(StatusCodes.Status404NotFound)
              .ProducesProblem(StatusCodes.Status500InternalServerError);
    private static async Task<Results<Ok<CompletedFlightListDto>, ProblemHttpResult>> InvokeAsync(ApplicationDbContext ctx,
                                                                                                  ILogger<ListAircraftFlightsEndpoint> logger,
                                                                                                  Guid id,
                                                                                                  int page = 1,
                                                                                                  int pageSize = 50,
                                                                                                  DateTimeOffset? from = null,
                                                                                                  DateTimeOffset? to = null,
                                                                                                  string? departureAirportIcaoCode = null,
                                                                                                  string? arrivalAirportIcaoCode = null,
                                                                                                  CancellationToken ct = default)
    {
        if (from.HasValue && to.HasValue && from.Value >= to.Value)
        {
            var error = Error.Validation("Aircraft.InvalidQuery", "From must be earlier than to.");
            return TypedResults.Problem(ErrorHandlingHelper.GetProblemDetails(error));
        }
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var aircraftExists = await ctx.Aircraft
                                      .AsNoTracking()
                                      .AnyAsync(a => a.Id == id, ct);
        if (!aircraftExists)
        {
            logger.LogWarning("Aircraft with ID {Id} not found", id);
            var error = Error.NotFound("Aircraft.NotFound", $"Aircraft with ID {id} not found");
            return TypedResults.Problem(ErrorHandlingHelper.GetProblemDetails(error));
        }
        var query = ctx.Aircraft
                    .AsNoTracking()
                    .Where(a => a.Id == id)
                    .SelectMany(a => a.CompletedFlights);
        if (from.HasValue || to.HasValue)
        {
            query = query.Where(new CompletedFlightPeriodSpecification(from, to));
        }
        if (!string.IsNullOrWhiteSpace(departureAirportIcaoCode))
        {
            query = query.Where(new DepartedFromAirportSpecification(departureAirportIcaoCode));
        }
        if (!string.IsNullOrWhiteSpace(arrivalAirportIcaoCode))
        {
            query = query.Where(new ArrivedAtAirportSpecification(arrivalAirportIcaoCode));
        }
        var count = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize));
        page = Math.Min(page, pages);
        var list = await query.OrderByDescending(f => f.Milestones.OnBlockAt)
                              .ThenBy(f => f.Id)
                              .Skip((page - 1) * pageSize)
                              .Take(pageSize)
                              .ToListAsync(ct);
        var res = new CompletedFlightListDto(list.Select(f => f.ToDto()), page, pageSize, count, page < pages);
        return TypedResults.Ok(res);
    }
}
