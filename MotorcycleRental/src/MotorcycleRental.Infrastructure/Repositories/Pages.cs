using Microsoft.EntityFrameworkCore;

namespace MotorcycleRental.Infrastructure.Repositories
{
    /// <summary>The one way a list is cut into pages.</summary>
    internal static class Pages
    {
        /// <summary>
        /// The count and one page of an ordered list, in two statements. The order must have no ties, or a row could be
        /// in two pages or in none.
        /// </summary>
        public static async Task<(IReadOnlyList<T> Items, int Total)> ToPageAsync<T>(
            this IOrderedQueryable<T> query, int page, int pageSize) where T : class
        {
            var total = await query.CountAsync();

            // A page past the end, or so far that its offset does not fit an int, holds nothing
            var skip = (long)(page - 1) * pageSize;
            if (skip >= total)
            {
                return (Array.Empty<T>(), total);
            }

            var items = await query
                .AsNoTracking()
                .Skip((int)skip)
                .Take(pageSize)
                .ToListAsync();

            return (items, total);
        }
    }
}
