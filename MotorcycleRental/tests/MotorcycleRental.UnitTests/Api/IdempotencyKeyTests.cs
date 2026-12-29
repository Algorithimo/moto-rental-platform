using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using MotorcycleRental.Api.Idempotency;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>The header a client sends, and the settings of the keys (#73).</summary>
public class IdempotencyKeyTests
{
    private static IdempotencySettings Read(params (string Key, string Value)[] settings) =>
        IdempotencySettings.Read(new ConfigurationBuilder().AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value)).Build());

    [Theory]
    [InlineData("8e03978e-40d5-43e8-bc93-6894a57f9324")]
    [InlineData("\"quoted, as the draft of the standard writes it\"")]
    [InlineData("k")]
    public void Any_text_of_the_client_is_a_key(string key)
    {
        Assert.True(IdempotencyKey.IsValid(key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a\tb")]
    [InlineData("a\0b")]
    [InlineData("a\u007fb")]
    [InlineData("a\u0085b")]
    public void An_empty_key_or_one_with_a_control_character_is_not_valid(string key)
    {
        Assert.False(IdempotencyKey.IsValid(key));
    }

    [Fact]
    public void The_longest_key_has_255_characters()
    {
        Assert.True(IdempotencyKey.IsValid(new string('k', 255)));
        Assert.False(IdempotencyKey.IsValid(new string('k', 256)));
    }

    [Fact]
    public void Two_keys_in_one_request_are_not_a_key()
    {
        Assert.False(IdempotencyKey.IsValid(new StringValues(["one", "two"])));
    }

    [Fact]
    public void With_no_setting_an_answer_is_kept_24_hours_and_a_claim_60_seconds()
    {
        Assert.Equal(new IdempotencySettings(TimeSpan.FromHours(24), TimeSpan.FromSeconds(60), TimeSpan.FromHours(24)), Read());
    }

    [Fact]
    public void The_times_come_from_the_settings()
    {
        Assert.Equal(new IdempotencySettings(TimeSpan.FromHours(2), TimeSpan.FromSeconds(5), TimeSpan.FromHours(3)),
            Read(("Idempotency:KeyLifetimeHours", "2"), ("Idempotency:ClaimSeconds", "5"), ("Idempotency:RemoveAfterHours", "3")));
    }

    [Theory]
    [InlineData("Idempotency:KeyLifetimeHours", "0")]
    [InlineData("Idempotency:ClaimSeconds", "-1")]
    [InlineData("Idempotency:RemoveAfterHours", "0")]
    [InlineData("Idempotency:RemoveAfterHours", "-1")]
    public void A_time_that_is_not_above_zero_stops_the_start_and_names_the_setting(string key, string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read((key, value)));

        Assert.Contains(key, error.Message);
    }
}
