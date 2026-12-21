using System.Linq.Expressions;
using Shared.Abstractions;

namespace Aircraft.Core.Specifications;

public sealed class EnRouteToAirportSpecification : ISpecification<Models.Aircraft>
{
    public EnRouteToAirportSpecification(string airportIcaoCode)
    {
        var normalized = airportIcaoCode.Trim().ToUpperInvariant();
        Criteria = a => a.Situation.EnRouteTo == normalized;
    }
    public Expression<Func<Models.Aircraft, bool>> Criteria { get; }
}
