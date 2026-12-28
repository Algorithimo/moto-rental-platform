namespace MotorcycleRental.Application.DTOs.Common
{
    /// <summary>The page of a list that a client asks for. Pages start at 1.</summary>
    public record PageRequest(int Page = PageRequest.FirstPage, int PageSize = PageRequest.DefaultPageSize)
    {
        public const int FirstPage = 1;
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;
    }
}
