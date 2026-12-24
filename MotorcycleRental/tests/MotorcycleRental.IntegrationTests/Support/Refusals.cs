using System.Net;
using System.Text.Json;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The only place of the suite that knows how a refusal is written: its status and its shape (ADR 0007). A test says
/// what kind of refusal it expects and with which message.
/// </summary>
public static class Refusals
{
    private static readonly string[] Members = ["title", "status", "detail", "errors", "traceId"];

    /// <summary>A rule of the business, or a conflict with another request, said no.</summary>
    public static void AssertRefused(this Answer answer, string message) => answer.AssertProblem(HttpStatusCode.Conflict, message);

    /// <summary>What was asked for does not exist.</summary>
    public static void AssertNotFound(this Answer answer, string message) => answer.AssertProblem(HttpStatusCode.NotFound, message);

    /// <summary>One field of the request is not valid, and nothing else is.</summary>
    public static void AssertInvalid(this Answer answer, string field, string message) => answer.AssertInvalid((field, message));

    /// <summary>Exactly these fields of the request are not valid, each with one message.</summary>
    public static void AssertInvalid(this Answer answer, params (string Field, string Message)[] mistakes)
    {
        answer.AssertShape(HttpStatusCode.BadRequest);
        Assert.Equal(
            mistakes.Select(m => $"{m.Field}: {m.Message}").Order(StringComparer.Ordinal),
            answer.FieldErrors().Select(m => $"{m.Field}: {m.Message}").Order(StringComparer.Ordinal));
        Assert.False(answer.Body.TryGetProperty("detail", out _), $"no detail expected: {answer}");
    }

    /// <summary>An answer that is an error with one message and no field.</summary>
    public static void AssertProblem(this Answer answer, HttpStatusCode status, string message)
    {
        answer.AssertShape(status);
        Assert.Equal(message, answer.Body.GetProperty("detail").GetString());
        Assert.Empty(answer.FieldErrors());
    }

    /// <summary>The one shape: problem details, with what is wrong in "errors" by field, in "detail", or in both.</summary>
    public static void AssertShape(this Answer answer, HttpStatusCode status)
    {
        Assert.True(answer.Status == status, $"{(int)status} expected: {answer}");
        Assert.True(answer.MediaType == "application/problem+json", $"problem details expected: {answer}");
        Assert.Equal((int)status, answer.Body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(answer.Body.GetProperty("title").GetString()), $"a title expected: {answer}");
        Assert.All(answer.Body.EnumerateObject(), member => Assert.Contains(member.Name, Members));

        var hasDetail = answer.Body.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString());
        Assert.True(hasDetail || answer.FieldErrors().Count > 0, $"nothing says what is wrong: {answer}");
        Assert.All(answer.FieldErrors(), error => Assert.False(string.IsNullOrWhiteSpace(error.Field) || string.IsNullOrWhiteSpace(error.Message), $"{answer}"));
    }

    /// <summary>A creation was done: the status, the envelope of the answers, and the address of what was created.</summary>
    public static void AssertCreated(this Answer answer)
    {
        Assert.True(answer.IsCreated(), $"201 expected: {answer}");
        Assert.True(answer.Body.GetProperty("success").GetBoolean());
        Assert.EndsWith($"/{answer.Id}", answer.Location);
    }

    public static bool IsCreated(this Answer answer) => answer.Status == HttpStatusCode.Created;

    /// <summary>The errors by field, one entry for each message.</summary>
    public static IReadOnlyList<(string Field, string Message)> FieldErrors(this Answer answer) =>
        answer.Body.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object
            ? [.. errors.EnumerateObject().SelectMany(field => field.Value.EnumerateArray().Select(m => (field.Name, m.GetString()!)))]
            : [];
}
