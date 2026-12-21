using Aircraft.Core.Specifications;
using Aircraft.Infrastructure.Database;
using ErrorOr;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Shared;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults;
using Shared.Npgsql;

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
        var aircraftExists = await ctx.Aircraft
                                      .AsNoTracking()
                                      .AnyAsync(a => a.Id == id, ct);
        if (!aircraftExists)
        {
            logger.LogWarning("Aircraft with ID {Id} not found", id);
            var error = Error.NotFound("Aircraft.NotFound", $"Aircraft with ID {id} not found");
            return TypedResults.Problem(ErrorHandlingHelper.GetProblemDetails(error));
        }
        var result = await ctx.Aircraft
                              .AsNoTracking()
                              .Where(a => a.Id == id)
                              .SelectMany(a => a.CompletedFlights)
                              .WhereIf(from.HasValue || to.HasValue,
                                  () => new CompletedFlightPeriodSpecification(from, to))
                              .WhereIf(!string.IsNullOrWhiteSpace(departureAirportIcaoCode),
                                  () => new DepartedFromAirportSpecification(departureAirportIcaoCode!))
                              .WhereIf(!string.IsNullOrWhiteSpace(arrivalAirportIcaoCode),
                                  () => new ArrivedAtAirportSpecification(arrivalAirportIcaoCode!))
                              .OrderByDescending(f => f.Milestones.OnBlockAt)
                              .ThenBy(f => f.Id)
                              .SelectDto()
                              .ToPagedResultAsync(page, pageSize, ct);
        return TypedResults.Ok(new CompletedFlightListDto(result.Items, result.Page, result.PageSize, result.TotalCount, result.HasNextPage));
    }
}
