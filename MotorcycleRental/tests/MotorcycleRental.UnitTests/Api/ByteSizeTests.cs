using MotorcycleRental.Api.Limits;

namespace MotorcycleRental.UnitTests.Api;

public class ByteSizeTests
{
    [Theory]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    [InlineData(48 * 1024, "48 KB")]
    [InlineData(1536 * 1024, "1536 KB")]
    [InlineData(1000, "1000 bytes")]
    [InlineData(1025, "1025 bytes")]
    public void A_size_is_written_in_the_largest_unit_that_is_exact(long bytes, string words) =>
        Assert.Equal(words, ByteSize.InWords(bytes));
}
