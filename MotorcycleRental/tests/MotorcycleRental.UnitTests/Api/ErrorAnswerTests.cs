using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Domain.Exceptions;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>The one place where a result, an exception or a status becomes the answer of a refusal (ADR 0007).</summary>
public class ErrorAnswerTests
{
    private static async Task<(HttpResponse Response, JsonElement Body)> WrittenAsync(ErrorAnswer answer)
    {
        var context = new DefaultHttpContext { TraceIdentifier = "the-connection" };
        var body = new MemoryStream();
        context.Response.Body = body;
        await answer.WriteAsync(context);
        return (context.Response, JsonDocument.Parse(body.ToArray()).RootElement);
    }

    private static string[] Names(JsonElement body) => [.. body.EnumerateObject().Select(p => p.Name)];

    [Fact]
    public async Task A_refusal_is_problem_details_with_the_message_in_the_detail()
    {
        var (response, body) = await WrittenAsync(ErrorAnswer.From(ApiResponse<string>.Refusal("Plate already exists")));

        Assert.Equal(StatusCodes.Status409Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.ContentType);
        Assert.Equal(["title", "status", "detail", "traceId"], Names(body));
        Assert.Equal("Conflict", body.GetProperty("title").GetString());
        Assert.Equal(409, body.GetProperty("status").GetInt32());
        Assert.Equal("Plate already exists", body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_trace_id_of_a_refusal_is_the_one_of_the_activity_and_nothing_else()
    {
        var refusal = ErrorAnswer.Of(StatusCodes.Status409Conflict, "Plate already exists");
        using (var request = new Activity("request").Start())
        {
            var traced = (await WrittenAsync(refusal)).Body.GetProperty("traceId").GetString();

            Assert.Equal(request.TraceId.ToHexString(), traced);
            Assert.Matches("^[0-9a-f]{32}$", traced);
        }

        Activity.Current = null;
        Assert.Equal("the-connection", (await WrittenAsync(refusal)).Body.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task A_validation_failure_gives_the_messages_by_field_with_the_names_of_the_request()
    {
        var (response, body) = await WrittenAsync(ErrorAnswer.From(ApiResponse<string>.ValidationFailure(
            new FieldError("CNHNumber", "CNH number is required"),
            new FieldError("BirthDate", "first"),
            new FieldError("BirthDate", "second"))));

        Assert.Equal(StatusCodes.Status400BadRequest, response.StatusCode);
        Assert.Equal(["title", "status", "errors", "traceId"], Names(body));
        Assert.Equal("""{"cnhNumber":["CNH number is required"],"birthDate":["first","second"]}""", body.GetProperty("errors").GetRawText());
    }

    [Theory]
    [InlineData(false, "An error occurred while processing your request")]
    [InlineData(true, "the text of the exception")]
    public async Task An_unexpected_exception_is_500_and_its_text_is_shown_only_when_asked(bool showMessage, string detail)
    {
        var (response, body) = await WrittenAsync(ErrorAnswer.From(new InvalidOperationException("the text of the exception"), showMessage));

        Assert.Equal(StatusCodes.Status500InternalServerError, response.StatusCode);
        Assert.Equal(detail, body.GetProperty("detail").GetString());
    }

    [Fact]
    public void An_exception_of_the_domain_has_the_status_of_its_kind_and_no_internal_code()
    {
        var rule = ErrorAnswer.From(new BusinessRuleException("PLATE_EXISTS", "Plate already exists"), showMessage: false);
        var operation = ErrorAnswer.From(new InvalidDomainOperationException("Rental is not active"), showMessage: false);
        var unknown = ErrorAnswer.From(new EntityNotFoundException("Driver not found"), showMessage: false);

        Assert.Equal((409, "Plate already exists"), (rule.StatusCode, rule.Detail));
        Assert.Equal((409, "Rental is not active"), (operation.StatusCode, operation.Detail));
        Assert.Equal((404, "Driver not found"), (unknown.StatusCode, unknown.Detail));
    }

    [Fact]
    public void A_request_that_the_server_could_not_read_keeps_the_status_of_the_server_and_not_its_words()
    {
        var answer = ErrorAnswer.From(new BadHttpRequestException("Unexpected end of request content.", StatusCodes.Status400BadRequest), showMessage: true);

        Assert.Equal((400, "The request could not be read"), (answer.StatusCode, answer.Detail));
    }
}
