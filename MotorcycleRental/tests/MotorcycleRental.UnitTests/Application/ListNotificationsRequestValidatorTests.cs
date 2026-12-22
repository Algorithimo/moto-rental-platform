using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Validators;

namespace MotorcycleRental.UnitTests.Application;

/// <summary>The paging rules of the list of notifications.</summary>
public class ListNotificationsRequestValidatorTests
{
    private static string[] Errors(ListNotificationsRequest request) =>
        new ListNotificationsRequestValidator().Validate(request).Errors.Select(e => e.ErrorMessage).ToArray();

    [Fact]
    public void A_request_with_no_values_asks_for_the_first_page_of_20()
    {
        var request = new ListNotificationsRequest();

        Assert.Equal(1, request.Page);
        Assert.Equal(20, request.PageSize);
        Assert.Empty(Errors(request));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 50)]
    [InlineData(1000, 100)]
    [InlineData(int.MaxValue, 100)]
    public void A_page_from_1_and_a_size_from_1_to_100_are_accepted(int page, int pageSize)
    {
        Assert.Empty(Errors(new ListNotificationsRequest(page, pageSize)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void A_page_below_1_is_refused(int page)
    {
        Assert.Equal(["Page must be at least 1"], Errors(new ListNotificationsRequest(page, 20)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(101)]
    [InlineData(int.MaxValue)]
    public void A_size_below_1_or_above_100_is_refused(int pageSize)
    {
        Assert.Equal(["Page size must be between 1 and 100"], Errors(new ListNotificationsRequest(1, pageSize)));
    }

    [Fact]
    public void A_wrong_page_and_a_wrong_size_are_both_reported()
    {
        Assert.Equal(["Page must be at least 1", "Page size must be between 1 and 100"], Errors(new ListNotificationsRequest(0, 0)));
    }
}
