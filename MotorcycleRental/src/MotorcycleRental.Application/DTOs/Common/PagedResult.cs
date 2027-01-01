namespace MotorcycleRental.Application.DTOs.Common
{
    /// <summary>A page of a list, with the total of the whole list.</summary>
    /// <param name="Items">What is in this page; empty when the page is after the last one.</param>
    /// <param name="Page">The number of this page; the first is 1.</param>
    /// <param name="PageSize">The number of items asked for in a page.</param>
    /// <param name="Total">How many items the list has, over every page.</param>
    public record PagedResult<T>(
        IEnumerable<T> Items,
        int Page,
        int PageSize,
        int Total
    );
}
