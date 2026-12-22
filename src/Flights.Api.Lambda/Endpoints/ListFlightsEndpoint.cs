using Flights.Core.Specifications;
using Flights.Infrastructure.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Shared;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults;
using Shared.Npgsql;

namespace Flights.Api.Lambda.Endpoints;

internal sealed class ListFlightsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
        => app.MapGet("flights", InvokeAsync)
              .WithSummary("List flights with optional filtering and pagination")
              .Produces<FlightListDto>(StatusCodes.Status200OK)
              .ProducesProblem(StatusCodes.Status500InternalServerError);
    private static async Task<Results<Ok<FlightListDto>, ProblemHttpResult>> InvokeAsync(ApplicationDbContext ctx,
                                                                                         int page = 1,
                                                                                         int pageSize = 50,
                                                                                         string? from = null,
                                                                                         string? to = null,
                                                                                         CancellationToken ct = default)
    {
        var result = await ctx.Flights
                              .AsNoTracking()
                              .WhereIf(!string.IsNullOrWhiteSpace(from), () => new DepartureAirportSpecification(from!))
                              .WhereIf(!string.IsNullOrWhiteSpace(to), () => new ArrivalAirportSpecification(to!))
                              .OrderBy(f => f.DepartureLocalTime)
                              .ThenBy(f => f.Id)
                              .SelectDto()
                              .ToPagedResultAsync(page, pageSize, ct);
        return TypedResults.Ok(new FlightListDto(result.Items, result.Page, result.PageSize, result.TotalCount, result.HasNextPage));
    }
}
