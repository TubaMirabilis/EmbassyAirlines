using Shared.Abstractions;

namespace Shared;

public static class SpecificationQueryExtensions
{
    public static IQueryable<T> Where<T>(this IQueryable<T> query, ISpecification<T> specification) => query.Where(specification.Criteria);
    public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, bool condition, Func<ISpecification<T>> specification)
        => condition ? query.Where(specification()) : query;
}
