using Shared.Abstractions;

namespace Shared;

public static class SpecificationQueryExtensions
{
    public static IQueryable<T> Where<T>(
        this IQueryable<T> query,
        ISpecification<T> specification)
        => query.Where(specification.Criteria);
}
