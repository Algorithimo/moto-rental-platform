using System.Net;

namespace MotorcycleRental.IntegrationTests.Support;

/// <summary>
/// The only place of the suite that knows how a refusal is written: its status and its shape. A test says what kind
/// of refusal it expects and with which message (#132).
/// </summary>
public static class Refusals
{
    /// <summary>A rule of the business, or a conflict with another request, said no.</summary>
    public static void AssertRefused(this Answer answer, string message) => answer.AssertProblem(HttpStatusCode.BadRequest, message);

    /// <summary>What was asked for does not exist.</summary>
    public static void AssertNotFound(this Answer answer, string message) => answer.AssertProblem(HttpStatusCode.NotFound, message);

    /// <summary>One field of the request is not valid.</summary>
    public static void AssertInvalid(this Answer answer, string field, string message) => answer.AssertProblem(HttpStatusCode.BadRequest, message);

    /// <summary>An answer that is an error with one message and no field.</summary>
    public static void AssertProblem(this Answer answer, HttpStatusCode status, string message)
    {
        Assert.True(answer.Status == status, $"{(int)status} expected: {answer}");
        Assert.False(answer.Body.GetProperty("success").GetBoolean());
        Assert.Equal([message], answer.Body.GetProperty("errors").EnumerateArray().Select(e => e.GetString()!));
    }

    /// <summary>A creation was done: the status of a creation and the envelope of the answers.</summary>
    public static void AssertCreated(this Answer answer)
    {
        Assert.True(answer.Status == HttpStatusCode.OK, $"200 expected: {answer}");
        Assert.True(answer.Body.GetProperty("success").GetBoolean());
    }

    public static bool IsCreated(this Answer answer) => answer.Status == HttpStatusCode.OK;
}
