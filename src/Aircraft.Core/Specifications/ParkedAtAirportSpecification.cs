using System.Linq.Expressions;
using Shared.Abstractions;

namespace Aircraft.Core.Specifications;

public sealed class ParkedAtAirportSpecification : ISpecification<Models.Aircraft>
{
    public ParkedAtAirportSpecification(string airportIcaoCode)
    {
        var normalized = airportIcaoCode.Trim().ToUpperInvariant();
        Criteria = a => a.Situation.ParkedAt == normalized;
    }
    public Expression<Func<Models.Aircraft, bool>> Criteria { get; }
}
