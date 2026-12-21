using System.Linq.Expressions;
using Aircraft.Core.Models;
using Shared.Abstractions;

namespace Aircraft.Core.Specifications;

public sealed class ArrivedAtAirportSpecification : ISpecification<CompletedFlight>
{
    public ArrivedAtAirportSpecification(string airportIcaoCode)
    {
        var normalized = airportIcaoCode.Trim().ToUpperInvariant();
        Criteria = f => f.ArrivalAirportIcao == normalized;
    }
    public Expression<Func<CompletedFlight, bool>> Criteria { get; }
}
