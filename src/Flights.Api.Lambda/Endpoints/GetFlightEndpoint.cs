using ErrorOr;
using Flights.Infrastructure.Database;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults;

namespace Flights.Api.Lambda.Endpoints;

internal sealed class GetFlightEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
        => app.MapGet("flights/{id}", InvokeAsync)
              .WithSummary("Get a flight by ID")
              .Produces<FlightDto>(StatusCodes.Status200OK)
              .ProducesProblem(StatusCodes.Status404NotFound)
              .ProducesProblem(StatusCodes.Status500InternalServerError);
    private static async Task<Results<Ok<FlightDto>, ProblemHttpResult>> InvokeAsync(ApplicationDbContext ctx,
                                                                                     ILogger<GetFlightEndpoint> logger,
                                                                                     Guid id,
                                                                                     CancellationToken ct)
    {
        var flight = await ctx.Flights
                              .AsNoTracking()
                              .Where(f => f.Id == id)
                              .SelectDto()
                              .FirstOrDefaultAsync(ct);
        if (flight is null)
        {
            logger.LogWarning("Flight with ID {Id} not found", id);
            var error = Error.NotFound("Flight.NotFound", $"Flight with ID {id} not found");
            return TypedResults.Problem(ErrorHandlingHelper.GetProblemDetails(error));
        }
        return TypedResults.Ok(flight);
    }
}
