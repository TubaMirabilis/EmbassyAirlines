namespace Shared.Contracts;

public sealed record CompletedFlightListDto(IEnumerable<CompletedFlightDto> Items, int Page, int PageSize, int TotalItems, bool HasNextPage);
