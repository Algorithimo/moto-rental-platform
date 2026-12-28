using MotorcycleRental.Application.Common;

namespace MotorcycleRental.UnitTests.Application;

public class LogValueTests
{
    [Theory]
    [InlineData("abc\r\ndef", "abc  def")]
    [InlineData("abc\ndef", "abc def")]
    [InlineData("abc\tdef", "abc def")]
    [InlineData("abc\0def", "abc def")]
    public void Line_breaks_and_control_characters_become_spaces(string value, string expected) =>
        Assert.Equal(expected, LogValue.Clean(value));

    [Fact]
    public void The_separators_of_line_and_paragraph_become_spaces() =>
        Assert.Equal("a b c", LogValue.Clean("a" + (char)0x2028 + "b" + (char)0x2029 + "c"));

    [Theory]
    [InlineData("DRV-001")]
    [InlineData("/api/drivers/identifier/Jo%C3%A3o")]
    [InlineData("João da Silva")]
    public void A_value_with_no_control_character_is_kept_as_it_is(string value) =>
        Assert.Equal(value, LogValue.Clean(value));

    [Fact]
    public void A_value_of_the_maximum_length_is_kept_and_one_character_more_is_cut_and_marked()
    {
        var longest = new string('a', 500);

        Assert.Equal(longest, LogValue.CleanAndCut(longest));
        Assert.Equal(longest + "...(cut)", LogValue.CleanAndCut(longest + "b"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void No_value_is_logged_as_an_empty_text(string? value) =>
        Assert.Equal(string.Empty, LogValue.Clean(value));
}
