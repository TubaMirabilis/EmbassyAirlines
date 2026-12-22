using System.Linq.Expressions;
using Flights.Core.Models;
using Shared.Abstractions;

namespace Flights.Core.Specifications;

public sealed class DepartureAirportSpecification : ISpecification<Flight>
{
    public DepartureAirportSpecification(string airportIataCode)
    {
        var normalized = airportIataCode.Trim().ToUpperInvariant();
        Criteria = f => f.DepartureAirport.IataCode == normalized;
    }
    public Expression<Func<Flight, bool>> Criteria { get; }
}
