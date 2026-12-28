using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>What a person is told about each kind of mistake in a request: which field, and what is accepted (#132).</summary>
[Collection(ApiCollection.Name)]
public class RequestMistakeTests(ApiFixture api) : IAsyncLifetime
{
    private const string AnId = "11111111-1111-1111-1111-111111111111";
    private const string NoId = "00000000-0000-0000-0000-000000000000";

    private const string ADate = "Must be a date in the format yyyy-MM-dd, for example 2026-12-31";
    private const string AnIdFormat = "Must be an id in the format 3fa85f64-5717-4562-b3fc-2c963f66afa6";
    private const string APlan = "Must be one of: Days7, Days15, Days30, Days45, Days50";
    private const string ACategory = "Must be one of: A, B, AB";
    private const string AWholeNumber = "Must be a whole number";
    private const string AText = "Must be a text";

    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<Answer> PostAsync(string path, string body, string mediaType = "application/json")
    {
        using var content = new StringContent(body, Encoding.UTF8, mediaType);
        return await Answer.FromAsync(await api.Client.PostAsync(path, content, TestContext.Current.CancellationToken));
    }

    /// <summary>A valid sign-up with one field replaced by the JSON given.</summary>
    private static string SignUpWith(string field, string json)
    {
        var fields = new Dictionary<string, string>
        {
            ["identifier"] = "\"DRV-001\"", ["name"] = "\"Driver One\"", ["cnpj"] = "\"12345678000195\"",
            ["birthDate"] = "\"1990-05-15\"", ["cnhNumber"] = "\"12345678901\"", ["cnhType"] = "\"A\"",
            [field] = json
        };
        return "{" + string.Join(",", fields.Select(f => $"\"{f.Key}\":{f.Value}")) + "}";
    }

    [Fact]
    public async Task A_sign_up_with_nothing_is_told_every_required_field_at_once()
    {
        var answer = await PostAsync("/api/drivers", "{}");

        answer.AssertInvalid(
            ("identifier", "Identifier is required"), ("name", "Name is required"), ("cnpj", "CNPJ is required"),
            ("birthDate", "Birth date is required"), ("cnhNumber", "CNH number is required"),
            ("cnhType", "CNH type is required: A, B or AB"));
    }

    [Fact]
    public async Task A_motorcycle_and_a_rental_with_nothing_are_told_every_required_field_at_once()
    {
        (await PostAsync("/api/admin/motorcycles", "{}")).AssertInvalid(
            ("identifier", "Identifier is required"), ("year", "Year is required"), ("model", "Model is required"), ("plate", "Plate is required"));
        (await PostAsync("/api/rentals", "{}")).AssertInvalid(
            ("driverId", "Driver ID is required"), ("motorcycleId", "Motorcycle ID is required"),
            ("plan", "Plan is required: Days7, Days15, Days30, Days45 or Days50"));
    }

    [Theory]
    [InlineData("birthDate", "\"10/05/1995\"", ADate)]
    [InlineData("birthDate", "\"\"", ADate)]
    [InlineData("birthDate", "19950510", ADate)]
    [InlineData("birthDate", "{\"year\":1995}", ADate)]
    [InlineData("cnhType", "\"C\"", ACategory)]
    [InlineData("cnhType", "0", ACategory)]
    [InlineData("cnhType", "\"0\"", ACategory)]
    [InlineData("cnhType", "\"A, B\"", ACategory)]
    [InlineData("cnhType", "\"\"", ACategory)]
    [InlineData("identifier", "5", AText)]
    [InlineData("name", "[\"Driver One\"]", AText)]
    [InlineData("name", "\"half a character \\ud800\"", AText)]
    [InlineData("cnhType", "\"\\ud800\"", ACategory)]
    public async Task A_field_of_a_sign_up_in_a_wrong_format_is_told_what_is_accepted(string field, string json, string message)
    {
        var answer = await PostAsync("/api/drivers", SignUpWith(field, json));

        answer.AssertInvalid(field, message);
        Assert.Equal(0, await api.OnDatabaseAsync(db => db.Drivers.CountAsync()));
    }

    [Theory]
    [InlineData("\"Days10\"")]
    [InlineData("\"7\"")]
    [InlineData("7")]
    [InlineData("10")]
    [InlineData("true")]
    public async Task A_plan_that_is_not_one_of_the_documented_names_is_told_the_names(string plan)
    {
        var answer = await PostAsync("/api/rentals", $$"""{"driverId":"{{AnId}}","motorcycleId":"{{AnId}}","plan":{{plan}}}""");

        answer.AssertInvalid("plan", APlan);
    }

    [Theory]
    [InlineData("\"abc\"")]
    [InlineData("2024.5")]
    [InlineData("99999999999")]
    public async Task A_year_that_is_not_a_whole_number_is_told_so(string year)
    {
        var answer = await PostAsync("/api/admin/motorcycles", $$"""{"identifier":"MOTO-001","year":{{year}},"model":"Model A","plate":"ABC1D23"}""");

        answer.AssertInvalid("year", AWholeNumber);
    }

    [Fact]
    public async Task Mistakes_of_different_kinds_are_all_in_one_answer_and_a_wrong_format_is_not_also_called_missing()
    {
        // the name is missing, the birth date is in a wrong format, the category is not allowed, the company number is short
        var answer = await PostAsync("/api/drivers",
            """{"identifier":"DRV-001","cnpj":"123","birthDate":"10/05/1995","cnhNumber":"12345678901","cnhType":"C"}""");

        answer.AssertInvalid(
            ("name", "Name is required"), ("birthDate", ADate), ("cnhType", ACategory), ("cnpj", "CNPJ must have 14 digits"));
    }

    [Fact]
    public async Task An_id_of_zeros_is_not_called_missing_and_an_id_in_a_wrong_format_is_told_the_format()
    {
        (await PostAsync("/api/rentals", $$"""{"driverId":"{{AnId}}","motorcycleId":"{{NoId}}","plan":"Days7"}"""))
            .AssertInvalid("motorcycleId", "Motorcycle ID cannot be all zeros");
        (await PostAsync("/api/rentals", $$"""{"driverId":"{{NoId}}","motorcycleId":"abc","plan":"Days7"}"""))
            .AssertInvalid(("driverId", "Driver ID cannot be all zeros"), ("motorcycleId", AnIdFormat));
    }

    [Theory]
    [InlineData("return")]
    [InlineData("simulate-return")]
    public async Task A_return_date_in_a_wrong_format_is_told_the_format(string action)
    {
        (await PostAsync($"/api/rentals/{AnId}/{action}", """{"returnDate":"30/12/2026"}""")).AssertInvalid("returnDate", ADate);
    }

    [Fact]
    public async Task A_field_written_in_another_case_is_read_and_reported_by_its_documented_name()
    {
        (await PostAsync("/api/drivers", SignUpWith("birthDate", "\"1990-05-15\"").Replace("birthDate", "BIRTHDATE"))).AssertCreated();
        (await PostAsync("/api/drivers", SignUpWith("birthDate", "\"10/05/1995\"").Replace("birthDate", "BIRTHDATE"))).AssertInvalid("birthDate", ADate);
    }

    [Fact]
    public async Task A_name_that_is_not_a_field_of_the_request_is_ignored_even_when_it_is_not_text()
    {
        (await PostAsync("/api/drivers", SignUpWith("startDate", "1"))).AssertCreated();
        (await PostAsync("/api/drivers", SignUpWith("identifier", "\"\"").Replace("{", "{\"half \\ud800\":1,"))).AssertInvalid("identifier", "Identifier is required");
    }

    [Theory]
    [InlineData("", "The request has no body: send a JSON object with the fields")]
    [InlineData("   ", "The body is not valid JSON: send a JSON object with the fields")]
    [InlineData("this is not json", "The body is not valid JSON: send a JSON object with the fields")]
    [InlineData("{\"name\":\"Driver One\"", "The body is not valid JSON: send a JSON object with the fields")]
    [InlineData("[]", "The body must be a JSON object, with the fields between { and }")]
    [InlineData("null", "The body must be a JSON object, with the fields between { and }")]
    [InlineData("\"text\"", "The body must be a JSON object, with the fields between { and }")]
    public async Task A_body_that_is_not_an_object_is_told_what_to_send(string body, string message)
    {
        (await PostAsync("/api/drivers", body)).AssertProblem(HttpStatusCode.BadRequest, message);
    }

    [Fact]
    public async Task A_body_of_another_type_is_answered_415()
    {
        (await PostAsync("/api/drivers", "name=Driver", "application/x-www-form-urlencoded")).AssertShape(HttpStatusCode.UnsupportedMediaType);
    }

    [Theory]
    [InlineData("/api/drivers/abc", "id", AnIdFormat)]
    [InlineData("/api/rentals/driver/123", "driverId", AnIdFormat)]
    [InlineData("/api/admin/notifications?page=abc", "page", AWholeNumber)]
    [InlineData("/api/admin/notifications?pageSize=", "pageSize", AWholeNumber)]
    public async Task A_value_of_the_address_in_a_wrong_format_is_told_what_is_accepted(string path, string field, string message)
    {
        (await api.Client.ReadAsync(path)).AssertInvalid(field, message);
    }

    [Fact]
    public async Task A_wrong_id_in_the_address_and_a_wrong_field_in_the_body_are_told_together()
    {
        (await PostAsync("/api/rentals/abc/return", "{}")).AssertInvalid(("id", AnIdFormat), ("returnDate", "Return date is required"));
    }

    [Fact]
    public async Task A_photo_that_was_not_sent_is_told_by_its_field()
    {
        using var form = new MultipartFormDataContent { { new StringContent("x"), "other" } };

        (await Answer.FromAsync(await api.Client.PostAsync($"/api/drivers/{AnId}/cnh-image", form, TestContext.Current.CancellationToken)))
            .AssertInvalid("file", "File is required");
    }

    [Fact]
    public async Task A_form_that_cannot_be_read_is_told_what_to_send()
    {
        using var content = new StringContent("not a form");
        content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("multipart/form-data; boundary=x");

        (await Answer.FromAsync(await api.Client.PostAsync($"/api/drivers/{AnId}/cnh-image", content, TestContext.Current.CancellationToken)))
            .AssertProblem(HttpStatusCode.BadRequest, "The form could not be read: send multipart/form-data with the file in the field \"file\"");
    }

    /// <summary>A valid motorcycle with the fields given, as they are written, in place of the year.</summary>
    private Task<Answer> PostMotorcycleWithYearsAsync(string years) =>
        PostAsync("/api/admin/motorcycles", $$"""{"identifier":"MOTO-001",{{years}},"model":"Sport","plate":"ABC1D23"}""");

    private Task<int> CountMotorcyclesAsync() => api.OnDatabaseAsync(db => db.Motorcycles.CountAsync());

    private Task<int> StoredYearAsync() => api.OnDatabaseAsync(db => db.Motorcycles.Select(m => m.Year).SingleAsync());

    [Theory]
    [InlineData("2020")]
    [InlineData("\"abc\"")]
    public async Task Of_a_field_sent_twice_the_last_value_is_stored(string first)
    {
        var answer = await PostMotorcycleWithYearsAsync($"\"year\":{first},\"year\":2024");

        answer.AssertCreated();
        Assert.Equal(2024, await StoredYearAsync());
    }

    [Theory]
    [InlineData("2024", "\"abc\"")]
    [InlineData("\"abc\"", "\"def\"")]
    public async Task Of_a_field_sent_twice_an_unreadable_last_value_is_refused(string first, string last)
    {
        var answer = await PostMotorcycleWithYearsAsync($"\"year\":{first},\"year\":{last}");

        answer.AssertInvalid("year", AWholeNumber);
        Assert.Equal(0, await CountMotorcyclesAsync());
    }

    [Fact]
    public async Task Of_a_field_sent_twice_an_empty_last_value_is_missing()
    {
        var answer = await PostMotorcycleWithYearsAsync("\"year\":2024,\"year\":null");

        answer.AssertInvalid("year", "Year is required");
        Assert.Equal(0, await CountMotorcyclesAsync());
    }

    [Fact]
    public async Task A_field_sent_again_in_another_case_is_the_same_field()
    {
        var answer = await PostMotorcycleWithYearsAsync("\"year\":2020,\"YEAR\":2024");

        answer.AssertCreated();
        Assert.Equal(2024, await StoredYearAsync());
    }

    [Fact]
    public async Task The_mistakes_of_a_body_with_repeated_fields_are_all_told()
    {
        var answer = await PostAsync("/api/admin/motorcycles",
            """{"identifier":"MOTO-001","year":2024,"year":"abc","plate":"ABC1D23","plate":"1"}""");

        answer.AssertInvalid(
            ("model", "Model is required"), ("year", AWholeNumber), ("plate", "Plate must be in format ABC1234 or ABC1D23"));
    }
}
