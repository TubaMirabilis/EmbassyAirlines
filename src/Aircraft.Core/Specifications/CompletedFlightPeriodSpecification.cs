using System.Linq.Expressions;
using Aircraft.Core.Models;
using Shared.Abstractions;

namespace Aircraft.Core.Specifications;

public sealed class CompletedFlightPeriodSpecification : ISpecification<CompletedFlight>
{
    public CompletedFlightPeriodSpecification(DateTimeOffset? from, DateTimeOffset? to)
    {
        var fromUtc = from?.ToUniversalTime();
        var toUtc = to?.ToUniversalTime();
        Criteria = f =>
            (!fromUtc.HasValue || f.Milestones.OnBlockAt >= fromUtc.Value)
            && (!toUtc.HasValue || f.Milestones.OnBlockAt < toUtc.Value);
    }
    public Expression<Func<CompletedFlight, bool>> Criteria { get; }
}
