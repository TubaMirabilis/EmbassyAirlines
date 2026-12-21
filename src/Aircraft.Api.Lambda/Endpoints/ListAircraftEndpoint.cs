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

internal sealed class ListAircraftEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
        => app.MapGet("aircraft", InvokeAsync)
              .WithSummary("List all aircraft with optional filtering and pagination")
              .Produces<AircraftListDto>(StatusCodes.Status200OK)
              .ProducesProblem(StatusCodes.Status400BadRequest)
              .ProducesProblem(StatusCodes.Status500InternalServerError);
    private static async Task<Results<Ok<AircraftListDto>, ProblemHttpResult>> InvokeAsync(ApplicationDbContext ctx,
                                                                                           int page = 1,
                                                                                           int pageSize = 50,
                                                                                           string? parkedAt = null,
                                                                                           string? enRouteTo = null,
                                                                                           CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(parkedAt) && !string.IsNullOrWhiteSpace(enRouteTo))
        {
            var error = Error.Validation("Aircraft.InvalidQuery", "Cannot filter by both parkedAt and enRouteTo simultaneously.");
            return TypedResults.Problem(ErrorHandlingHelper.GetProblemDetails(error));
        }
        var result = await ctx.Aircraft
                              .AsNoTracking()
                              .WhereIf(!string.IsNullOrWhiteSpace(parkedAt), () => new ParkedAtAirportSpecification(parkedAt!))
                              .WhereIf(!string.IsNullOrWhiteSpace(enRouteTo), () => new EnRouteToAirportSpecification(enRouteTo!))
            .OrderBy(a => a.Id)
            .SelectDto()
            .ToPagedResultAsync(page, pageSize, ct);
        return TypedResults.Ok(new AircraftListDto(result.Items, result.Page, result.PageSize, result.TotalCount, result.HasNextPage));
    }
}
