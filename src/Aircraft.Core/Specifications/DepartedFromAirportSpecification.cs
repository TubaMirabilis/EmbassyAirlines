using System.Linq.Expressions;
using Aircraft.Core.Models;
using Shared.Abstractions;

namespace Aircraft.Core.Specifications;

public sealed class DepartedFromAirportSpecification : ISpecification<CompletedFlight>
{
    public DepartedFromAirportSpecification(string airportIcaoCode)
    {
        var normalized = airportIcaoCode.Trim().ToUpperInvariant();
        Criteria = f => f.DepartureAirportIcao == normalized;
    }
    public Expression<Func<CompletedFlight, bool>> Criteria { get; }
}
