using Aircraft.Core.Specifications;
using Aircraft.Infrastructure.Database;
using ErrorOr;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Shared;
using Shared.Contracts;
using Shared.HttpApiLambdaDefaults;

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
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = ctx.Aircraft.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(parkedAt))
        {
            query = query.Where(new ParkedAtAirportSpecification(parkedAt));
        }
        if (!string.IsNullOrWhiteSpace(enRouteTo))
        {
            query = query.Where(new EnRouteToAirportSpecification(enRouteTo));
        }
        var count = await query.CountAsync(ct);
        var pages = (int)Math.Ceiling(count / (double)pageSize);
        if (pages == 0)
        {
            pages = 1;
        }
        if (page > pages)
        {
            page = pages;
        }
        var list = await query.OrderBy(a => a.Id)
                              .Skip((page - 1) * pageSize)
                              .Take(pageSize)
                              .SelectDto()
                              .ToListAsync(ct);
        var res = new AircraftListDto(list, page, pageSize, count, page < pages);
        return TypedResults.Ok(res);
    }
}
