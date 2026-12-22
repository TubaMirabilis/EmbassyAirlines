using System.Linq.Expressions;
using Flights.Core.Models;
using Shared.Abstractions;

namespace Flights.Core.Specifications;

public sealed class ArrivalAirportSpecification : ISpecification<Flight>
{
    public ArrivalAirportSpecification(string airportIataCode)
    {
        var normalized = airportIataCode.Trim().ToUpperInvariant();
        Criteria = f => f.ArrivalAirport.IataCode == normalized;
    }
    public Expression<Func<Flight, bool>> Criteria { get; }
}
