using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.IntegrationTests.Support;

namespace MotorcycleRental.IntegrationTests;

/// <summary>
/// What a reader who has only the published document finds in it (#133). The operations and the fields are asked of the
/// document, not listed here: a new one is covered the day it is added.
/// </summary>
[Collection(ApiCollection.Name)]
public class ApiDocumentTests(ApiFixture api) : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await api.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Every_operation_parameter_field_and_answer_is_described()
    {
        var document = await PublishedDocument.ReadAsync(api);
        var silent = new List<string>();

        void Expect(string text, string where)
        {
            if (string.IsNullOrWhiteSpace(text)) silent.Add(where);
        }

        foreach (var operation in document.Operations)
        {
            Expect(PublishedDocument.TextOf(operation.Json, "summary"), $"{operation.Name}: summary");
            Expect(operation.Description, $"{operation.Name}: description");

            foreach (var parameter in operation.Parameters)
            {
                Expect(PublishedDocument.TextOf(parameter, "description"), $"{operation.Name}: parameter {parameter.GetProperty("name")}");
            }

            if (operation.Body is { } body && body.GetProperty("content").TryGetProperty("multipart/form-data", out var form))
            {
                foreach (var field in form.GetProperty("schema").GetProperty("properties").EnumerateObject())
                {
                    Expect(PublishedDocument.TextOf(field.Value, "description"), $"{operation.Name}: field {field.Name}");
                }
            }

            foreach (var (status, response) in operation.Responses)
            {
                // the name of the status is what the framework writes when nobody described the answer
                var text = PublishedDocument.TextOf(response, "description");
                Expect(text.Contains(' ') && text is not ("Bad Request" or "Not Found" or "Content Too Large") ? text : "", $"{operation.Name}: answer {status}");
            }
        }

        foreach (var (name, schema) in document.Schemas)
        {
            Expect(PublishedDocument.TextOf(schema, "description"), $"schema {name}");
            if (!schema.TryGetProperty("properties", out var fields)) continue;
            foreach (var field in fields.EnumerateObject())
            {
                Expect(PublishedDocument.TextOf(field.Value, "description"), $"schema {name}: {field.Name}");
            }
        }

        Assert.True(silent.Count == 0, $"{silent.Count} with no description:\n{string.Join("\n", silent)}");
    }

    /// <summary>
    /// The rules a client meets, each looked for where the client meets it. Prices, penalties, photo formats, sizes and
    /// the time zone are filled in from the domain and the settings, so they are asked of those here too. The ages,
    /// lengths of texts, digit counts and first year are text in the XML comments and written here by hand: no test of
    /// the document fails when a validator changes one, so the comment is changed together with it.
    /// </summary>
    [Fact]
    public async Task Each_rule_is_stated_where_the_client_meets_it()
    {
        var document = await PublishedDocument.ReadAsync(api, b => b
            .UseSetting("RequestLimits:MaxPhotoBytes", (3 * 1024 * 1024).ToString(CultureInfo.InvariantCulture))
            .UseSetting("RequestLimits:MaxJsonBodyBytes", (48 * 1024).ToString(CultureInfo.InvariantCulture))
            .UseSetting("Business:TimeZone", "Asia/Tokyo"));
        var missing = new List<string>();

        void Expect(string rule, string text, params string[] words)
        {
            foreach (var word in words.Where(w => !text.Contains(w, StringComparison.OrdinalIgnoreCase))) missing.Add($"{rule}: \"{word}\"");
        }

        string FieldOf(string schema, string field) => document.Schemas.Where(s => s.Name == schema)
            .Select(s => PublishedDocument.TextOf(s.Json.GetProperty("properties").GetProperty(field), "description")).SingleOrDefault("");

        var signUp = document["POST /api/drivers"].Description;
        Expect("BR-07 in the sign-up", signUp, "18 or older");
        Expect("BR-07 in the birth date", FieldOf("CreateDriverRequest", "birthDate"), "18 or older", "Asia/Tokyo");

        Expect("BR-08 in the company number", FieldOf("CreateDriverRequest", "cnpj"), "14 digits from 0 to 9", "not all the same", "one driver only");
        Expect("BR-09 in the licence number", FieldOf("CreateDriverRequest", "cnhNumber"), "11 digits from 0 to 9", "one driver only");

        var photo = document["POST /api/drivers/{id}/cnh-image"];
        var file = PublishedDocument.TextOf(photo.Body!.Value.GetProperty("content").GetProperty("multipart/form-data")
            .GetProperty("schema").GetProperty("properties").GetProperty("file"), "description");
        Expect("BR-11 in the upload", photo.Description, "PNG, BMP or JPEG", "3 MB");
        Expect("BR-11 in the file", file, "PNG, BMP or JPEG", "3 MB");

        var rent = document["POST /api/rentals"].Description;
        Expect("BR-12", rent, "category A or AB");
        Expect("BR-13", rent, "a driver has at most one active rental");
        Expect("BR-14", rent, "a motorcycle with an active rental cannot be rented");
        Expect("BR-16", rent, "starts on the day after it is created", "Asia/Tokyo");
        Expect("BR-16 in the start date", FieldOf("RentalResponse", "startDate"), "the day after the rental was created");
        Expect("BR-18", rent, "the photo of the driving licence is required");
        Expect("BR-17", rent, "expected end is the start plus the days of the plan", "total is the daily rate times those days");

        foreach (var name in new[] { "GET /api/rentals/plans", "POST /api/rentals", "POST /api/rentals/{id}/simulate-return", "POST /api/rentals/{id}/return" })
        {
            foreach (var plan in RentalPlanCatalog.All)
            {
                var line = document[name].Description.Split('\n').SingleOrDefault(l => l.Contains($"{plan.Plan}:"));
                Expect($"BR-15 of {plan.Plan} in {name}", line ?? "", $"{plan.Days} days", $"{Reais(plan.DailyRate)} a day", $"{Reais(plan.TotalAmount)} in total");
                Expect($"BR-19 of {plan.Plan} in {name}", line ?? "", plan.EarlyReturnPenaltyRate == 0
                    ? "no penalty"
                    : $"penalty of {(plan.EarlyReturnPenaltyRate * 100).ToString("0.##", CultureInfo.InvariantCulture)}% of the value of the unused days");
                Expect($"BR-20 of {plan.Plan} in {name}", line ?? "", $"{Reais(plan.ExtraDayCharge)} for each extra day");
            }
        }

        foreach (var name in new[] { "POST /api/rentals/{id}/simulate-return", "POST /api/rentals/{id}/return" })
        {
            var text = document[name].Description;
            Expect($"BR-19 in {name}", text, "the days used are charged, plus a penalty over the unused days");
            Expect($"The first day in {name}", text, "a return on the start date counts as one day used");
            Expect($"BR-20 in {name}", text, "the total of the plan is charged, plus a fixed amount for each extra day");
            Expect($"BR-21 in {name}", text, "only an active rental");
            Expect($"The start date in {name}", text, "before the start date is refused");
        }

        var simulationFields = document.Schemas.Single(s => s.Name.Contains("ReturnSimulation") && !s.Name.Contains("ApiResponse")).Json;
        Expect("The days used of a simulation", PublishedDocument.TextOf(simulationFields.GetProperty("properties").GetProperty("totalDays"), "description"), "at least 1");

        var doReturn = document["POST /api/rentals/{id}/return"];
        const string floor = "before today, in the time zone Asia/Tokyo";
        Expect("The floor of today in the return", doReturn.Description, $"{floor}, is refused");
        Expect("The floor of today in the refusal of the return",
            doReturn.Responses.Where(r => r.Status == "409").Select(r => PublishedDocument.TextOf(r.Json, "description")).Single(), floor);
        Assert.DoesNotContain("before today", document["POST /api/rentals/{id}/simulate-return"].Json.GetRawText(), StringComparison.OrdinalIgnoreCase);

        const string lastDay = "the last day accepted";
        var returnRequest = document.Schemas.Single(s => s.Name == "ProcessReturnRequest").Json;
        Expect("The last day of the return", doReturn.Description, lastDay);
        Expect("The last day in the refusal of the return",
            doReturn.Responses.Where(r => r.Status == "409").Select(r => PublishedDocument.TextOf(r.Json, "description")).Single(), lastDay);
        Expect("The last day of the date of the return", PublishedDocument.TextOf(returnRequest.GetProperty("properties").GetProperty("returnDate"), "description"), lastDay);
        Assert.DoesNotContain(lastDay, document["POST /api/rentals/{id}/simulate-return"].Json.GetRawText(), StringComparison.OrdinalIgnoreCase);

        Expect("The size of a JSON body", document.Overview, "48 KB");
        foreach (var step in new[]
        {
            "POST /api/admin/motorcycles", "POST /api/drivers", "POST /api/drivers/{id}/cnh-image", "GET /api/motorcycles/available",
            "GET /api/rentals/plans", "POST /api/rentals", "POST /api/rentals/{id}/simulate-return", "POST /api/rentals/{id}/return",
            "GET /api/admin/notifications"
        })
        {
            Expect("The happy path", document.Overview, $"`{step}`");
        }

        Assert.True(missing.Count == 0, $"{missing.Count} not stated:\n{string.Join("\n", missing)}");
        Assert.DoesNotContain("{{", document.Root.GetRawText());
        Assert.DoesNotContain(@"\r", document.Root.GetRawText());
    }

    /// <summary>What each operation answers in "data": the fields a client reads next, one by one.</summary>
    [Theory]
    [InlineData("GET /api/admin/motorcycles", "200", "items,page,pageSize,total")]
    [InlineData("POST /api/admin/motorcycles", "201", Motorcycle)]
    [InlineData("GET /api/admin/motorcycles/{id}", "200", Motorcycle)]
    [InlineData("PUT /api/admin/motorcycles/{id}/plate", "200", Motorcycle)]
    [InlineData("DELETE /api/admin/motorcycles/{id}", "200", "boolean")]
    [InlineData("GET /api/admin/notifications", "200", "items,page,pageSize,total")]
    [InlineData("GET /api/motorcycles/available", "200", "items,page,pageSize,total")]
    [InlineData("GET /api/drivers/me", "200", Driver)]
    [InlineData("GET /api/drivers/{id}", "200", Driver)]
    [InlineData("GET /api/drivers/by-identifier/{identifier}", "200", Driver)]
    [InlineData("POST /api/drivers", "201", Driver)]
    [InlineData("POST /api/drivers/{id}/cnh-image", "200", Driver)]
    [InlineData("GET /api/drivers/{id}/cnh-image", "200", Photo)]
    [InlineData("GET /api/rentals/plans", "200", "array of plan,days,dailyRate,totalAmount,earlyReturnPenaltyPercent,extraDayCharge,startDate,expectedEndDate")]
    [InlineData("GET /api/rentals/{id}", "200", Rental)]
    [InlineData("GET /api/rentals/driver/{driverId}", "200", "items,page,pageSize,total")]
    [InlineData("POST /api/rentals", "201", Rental)]
    [InlineData("POST /api/rentals/{id}/simulate-return", "200", "returnDate,totalDays,dailyRate,baseAmount,penaltyAmount,additionalAmount,finalAmount,message")]
    [InlineData("POST /api/rentals/{id}/return", "200", Rental)]
    public async Task The_success_of_each_operation_has_the_schema_of_what_it_answers(string operation, string status, string data)
    {
        var document = await PublishedDocument.ReadAsync(api);

        var success = Assert.Single(document[operation].Responses, r => r.Status.StartsWith('2'));

        Assert.Equal(status, success.Status);
        Assert.True(success.Json.TryGetProperty("content", out var content), "the success has no schema");
        if (data == Photo)
        {
            // the bytes, with no envelope around them
            Assert.Equal(["image/bmp", "image/jpeg", "image/png"], content.EnumerateObject().Select(c => c.Name).Order());
            Assert.All(content.EnumerateObject(), c => Assert.Equal("binary", c.Value.GetProperty("schema").GetProperty("format").GetString()));
            return;
        }
        var schema = Assert.Single(content.EnumerateObject());
        Assert.Equal("application/json", schema.Name);
        Assert.Equal(data, Shape(document, document.Field(schema.Value.GetProperty("schema"), "data")));
    }

    [Fact]
    public async Task No_operation_is_missing_from_the_list_of_the_successes()
    {
        var document = await PublishedDocument.ReadAsync(api);
        var listed = typeof(ApiDocumentTests).GetMethod(nameof(The_success_of_each_operation_has_the_schema_of_what_it_answers))!
            .GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>().Select(row => (string)row.Data[0]!);

        Assert.Equal(document.Operations.Select(o => o.Name).Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
    }

    private const string Photo = "a photo";
    private const string Motorcycle = "id,identifier,year,model,plate,createdAt,updatedAt";
    private const string Driver = "id,identifier,name,cnpj,birthDate,cnhNumber,cnhType,cnhImageUrl,cnhImageReceived,createdAt,updatedAt";
    private const string Rental = "id,motorcycleId,motorcycleModel,motorcyclePlate,driverId,plan,startDate,expectedEndDate,endDate,dailyRate,totalAmount,status,"
        + "returnDate,penaltyAmount,additionalAmount,finalAmount,paymentStatus,createdAt,updatedAt";

    private static string Shape(PublishedDocument document, JsonElement schema)
    {
        var resolved = document.Resolve(schema);
        return resolved.TryGetProperty("properties", out var fields) ? string.Join(",", fields.EnumerateObject().Select(f => f.Name))
            : resolved.TryGetProperty("items", out var items) ? $"array of {Shape(document, items)}"
            : resolved.GetProperty("type").GetString()!;
    }

    /// <summary>Not compared with the validators, which the document asks: the API itself is asked, with a request that has nothing.</summary>
    [Fact]
    public async Task The_required_fields_of_each_request_are_the_ones_the_API_refuses_to_miss()
    {
        var document = await PublishedDocument.ReadAsync(api);
        var requests = 0;

        foreach (var operation in document.Operations.Where(o => o.Body is not null))
        {
            using var person = api.Person(++requests);
            var driver = await person.SignUpDriverAsync(cnpj: $"{requests:D3}45678000195", cnhNumber: $"{requests:D3}45678901");
            var content = operation.Body!.Value.GetProperty("content");
            var isForm = content.TryGetProperty("multipart/form-data", out var form);
            using HttpContent nothing = isForm
                ? new MultipartFormDataContent { { new StringContent("x"), "other" } }
                : new StringContent("{}", Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(new HttpMethod(operation.Method), operation.Path.Replace("{id}", driver.Id.ToString())) { Content = nothing };
            using var response = await person.SendAsync(request, TestContext.Current.CancellationToken);
            var refused = (await Answer.FromAsync(response)).FieldErrors().Select(e => e.Field).Order();

            var schema = document.Resolve((isForm ? form : content.GetProperty("application/json")).GetProperty("schema"));
            var required = schema.TryGetProperty("required", out var names) ? names.EnumerateArray().Select(n => n.GetString()!).ToArray() : [];

            Assert.True(refused.SequenceEqual(required.Order()), $"{operation.Name}: refused {string.Join(",", refused)}; required {string.Join(",", required)}");
            Assert.All(required, name => Assert.False(schema.GetProperty("properties").GetProperty(name).TryGetProperty("nullable", out _), $"{name} is required and nullable"));
            Assert.True(operation.Body.Value.TryGetProperty("required", out var body) && body.GetBoolean(), $"{operation.Name}: the body is not required");
        }

        Assert.Equal(7, requests);
    }

    /// <summary>The refusal of a date asks for yyyy-MM-dd, and an example written so has to be valid for the schema.</summary>
    [Fact]
    public async Task A_date_of_a_request_is_a_day()
    {
        var document = await PublishedDocument.ReadAsync(api);

        Assert.Equal("date", document.Field(document.Schemas.Single(s => s.Name == "CreateDriverRequest").Json, "birthDate").GetProperty("format").GetString());
        Assert.Equal("date", document.Field(document.Schemas.Single(s => s.Name == "SimulateReturnRequest").Json, "returnDate").GetProperty("format").GetString());
        Assert.Equal("date", document.Field(document.Schemas.Single(s => s.Name == "ProcessReturnRequest").Json, "returnDate").GetProperty("format").GetString());
    }

    /// <summary>The members are compared with the ones of two real refusals: one about fields and one that is not.</summary>
    [Fact]
    public async Task Every_refusal_has_the_schema_of_the_problem_details_the_API_answers()
    {
        var document = await PublishedDocument.ReadAsync(api);
        var ofFields = Members(await api.Client.PostAsync("/api/drivers", new { }));
        var ofARule = Members(await api.Client.ReadAsync($"/api/rentals/{Guid.NewGuid()}"));
        var refusals = document.Operations.SelectMany(o => o.Responses.Select(r => (o.Name, r.Status, r.Json))).Where(r => r.Status[0] != '2').ToList();

        Assert.NotEmpty(refusals);
        Assert.All(refusals, refusal =>
        {
            Assert.True(refusal.Json.TryGetProperty("content", out var content), $"{refusal.Name} {refusal.Status} has no schema");
            var schema = Assert.Single(content.EnumerateObject());
            Assert.Equal("application/problem+json", schema.Name);

            var stated = document.Resolve(schema.Value.GetProperty("schema")).GetProperty("properties").EnumerateObject().Select(p => p.Name).ToHashSet();
            Assert.Superset(ofARule, stated);
            Assert.Equal(refusal.Status == "400", stated.IsSupersetOf(ofFields));
        });
    }

    /// <summary>
    /// The path of the client, walked with nothing but the document: the example of each request, with the ids that the
    /// answers before it gave, and the photo as the operation describes it.
    /// </summary>
    [Fact]
    public async Task The_example_of_each_request_is_accepted_and_the_answer_has_the_fields_of_its_schema()
    {
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Swagger:Enabled", "true");
            b.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedClock(new DateTimeOffset(ApiFixture.Today, TimeSpan.Zero))));
        });
        using var client = host.CreateClient();
        var document = new PublishedDocument((await client.ReadAsync("/swagger/v1/swagger.json")).Body);
        var walked = new List<string>();
        var ids = new Dictionary<string, Guid>();

        async Task<Answer> SendAsync(string name, Guid? id, HttpContent content)
        {
            using var request = new HttpRequestMessage(new HttpMethod(name.Split(' ')[0]), name.Split(' ')[1].Replace("{id}", id.ToString())) { Content = content };
            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            var answer = await Answer.FromAsync(response);

            var (status, success) = document[name].Responses.Single(r => r.Status[0] == '2');
            Assert.True(status == ((int)answer.Status).ToString(CultureInfo.InvariantCulture), $"{name} with its example: {answer}");
            var data = document.Field(success.GetProperty("content").GetProperty("application/json").GetProperty("schema"), "data");
            Assert.Equal(Shape(document, data), string.Join(",", answer.Data.EnumerateObject().Select(m => m.Name)));
            if (!walked.Contains(name)) walked.Add(name);
            return answer;
        }

        Task<Answer> SendTheExampleAsync(string name, Guid? id = null)
        {
            var json = document[name].Body!.Value.GetProperty("content").GetProperty("application/json");
            Assert.True(json.TryGetProperty("example", out var example), $"{name} has no example");
            var body = JsonNode.Parse(example.GetRawText())!.AsObject();
            foreach (var (field, known) in ids.Where(i => body.ContainsKey(i.Key))) body[field] = known;
            return SendAsync(name, id, new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"));
        }

        ids["motorcycleId"] = (await SendTheExampleAsync("POST /api/admin/motorcycles")).Id;
        ids["driverId"] = (await SendTheExampleAsync("POST /api/drivers")).Id;

        foreach (var (content, name) in new[] { (Photos.Png, "licence.png"), (Photos.Bmp, "licence.bmp"), (Photos.Jpeg, "licence.jpg"), (Photos.Jpeg, "licence.jpeg") })
        {
            using var photo = new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } };
            await SendAsync("POST /api/drivers/{id}/cnh-image", ids["driverId"], photo);
        }

        var rental = await SendTheExampleAsync("POST /api/rentals");
        var simulated = await SendTheExampleAsync("POST /api/rentals/{id}/simulate-return", rental.Id);
        var returned = await SendTheExampleAsync("POST /api/rentals/{id}/return", rental.Id);
        await SendTheExampleAsync("PUT /api/admin/motorcycles/{id}/plate", ids["motorcycleId"]);

        // the date of the example follows the day the document is read: it is the expected end of the rental of the example
        Assert.Equal(rental.Day("expectedEndDate"), simulated.Day("returnDate"));
        Assert.Equal((rental.Amount("totalAmount"), rental.Amount("totalAmount")), (simulated.Amount("finalAmount"), returned.Amount("finalAmount")));
        Assert.Equal(document.Operations.Where(o => o.Body is not null).Select(o => o.Name).Order(), walked.Order());
    }

    /// <summary>The API runs for weeks: the date of the example is the one of the day of the reading, not of the start.</summary>
    [Fact]
    public async Task The_date_of_an_example_follows_the_day_the_document_is_read()
    {
        var clock = new MovableClock(ApiFixture.Today);
        await using var host = api.NewHost(b =>
        {
            b.UseSetting("Swagger:Enabled", "true");
            b.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock));
        });
        using var client = host.CreateClient();

        async Task<string?> DateAsync() => new PublishedDocument((await client.ReadAsync("/swagger/v1/swagger.json")).Body)["POST /api/rentals/{id}/return"]
            .Body!.Value.GetProperty("content").GetProperty("application/json").GetProperty("example").GetProperty("returnDate").GetString();

        Assert.Equal("2030-06-18", await DateAsync());
        clock.UtcNow = ApiFixture.Today.AddDays(30);
        Assert.Equal("2030-07-18", await DateAsync());
    }

    /// <summary>The API is sent a field it does not know: a schema that forbids one would promise a refusal.</summary>
    [Fact]
    public async Task No_request_schema_forbids_the_fields_the_API_ignores()
    {
        var accepted = await api.Client.PostAsync("/api/admin/motorcycles", new { identifier = "MOTO-001", year = 2024, model = "Sport 160", plate = "ABC1D23", unknown = 1 });
        Assert.Equal(HttpStatusCode.Created, accepted.Status);

        var document = await PublishedDocument.ReadAsync(api);
        var requests = document.Operations.Where(o => o.Body is not null)
            .SelectMany(o => o.Body!.Value.GetProperty("content").EnumerateObject().Select(c => (o.Name, Schema: document.Resolve(c.Value.GetProperty("schema")))))
            .ToList();

        Assert.NotEmpty(requests);
        var closed = requests.Where(r => r.Schema.TryGetProperty("additionalProperties", out var more) && more.ValueKind == JsonValueKind.False).Select(r => r.Name);
        Assert.Empty(closed);
    }

    /// <summary>The API only stores the event; the notification is written by the worker, which this host does not run.</summary>
    [Fact]
    public async Task The_notification_is_said_to_wait_for_the_process_that_stores_it()
    {
        var document = await PublishedDocument.ReadAsync(api);
        const string sentence = "A separate process stores it, and it is listed only after that: where that process does not run, it does not appear.";

        Assert.Contains(sentence, document["POST /api/admin/motorcycles"].Description);
        Assert.Contains(sentence, document.Overview);
        Assert.DoesNotContain("moments", document.Root.GetRawText());
    }

    /// <summary>The API is asked first: when the photo becomes required to rent, the sentence has to change with it.</summary>
    [Fact]
    public async Task Who_may_rent_says_that_the_photo_is_required()
    {
        var motorcycle = await api.Client.RegisterMotorcycleAsync();
        var driver = await api.Client.SignUpDriverAsync();
        var rental = await api.Client.RentAsync(motorcycle.Id);
        rental.AssertRefused("The photo of your driving licence was not received. Send it before renting");

        var document = await PublishedDocument.ReadAsync(api);

        Assert.Contains("The photo of the driving licence is required: a driver who has not sent one is refused until it is sent.", document["POST /api/rentals"].Description);
    }

    [Fact]
    public async Task A_date_that_ends_in_Z_is_said_to_be_the_day_written()
    {
        var document = await PublishedDocument.ReadAsync(api);

        Assert.Contains("One that ends in \"Z\" is read as the day written.", document.Overview);
    }

    /// <summary>The matrix says who may call each operation, and its tests prove it of the API: the document says the same.</summary>
    [Fact]
    public async Task Each_protected_operation_shows_the_lock_and_who_may_call_it_and_the_public_ones_do_not()
    {
        var document = await PublishedDocument.ReadAsync(api);
        var rows = AuthorizationMatrixTests.Matrix.Select(row => row.Data).ToDictionary(row => $"{row.Item1} {row.Item2}");

        Assert.All(document.Operations, operation =>
        {
            var (_, _, noToken, driver, administrator) = rows[operation.Name];
            var statuses = operation.Responses.Select(r => r.Status).ToList();
            if (noToken != "401")
            {
                Assert.False(operation.Json.TryGetProperty("security", out _), $"{operation.Name} is public and shows a lock");
                Assert.DoesNotContain("Who may call it", operation.Description);
                Assert.DoesNotContain(statuses, status => status is "401" or "403");
                return;
            }

            Assert.Equal("token", Assert.Single(Assert.Single(operation.Json.GetProperty("security").EnumerateArray()).EnumerateObject()).Name);
            var who = (driver, administrator) switch
            {
                (not "403", not "403") => "a driver or the administrator (role `driver` or `admin`)",
                (not "403", _) => "a driver (role `driver`)",
                _ => "the administrator (role `admin`)"
            };
            Assert.EndsWith($"Who may call it: {who}.", operation.Description);
            Assert.Contains("401", statuses);
            Assert.Contains("403", statuses);
        });
    }

    [Fact]
    public async Task The_document_says_how_to_send_a_token()
    {
        var document = await PublishedDocument.ReadAsync(api);

        var scheme = Assert.Single(document.Root.GetProperty("components").GetProperty("securitySchemes").EnumerateObject());
        Assert.Equal(("token", "http", "bearer"), (scheme.Name, PublishedDocument.TextOf(scheme.Value, "type"), PublishedDocument.TextOf(scheme.Value, "scheme")));
        Assert.Contains("`Authorization: Bearer <token>`", document.Overview);
    }

    /// <summary>They are the ones a browser opens, and the page of the provider sends the person back to the page of the document.</summary>
    [Fact]
    public async Task The_sign_in_of_the_provider_is_offered_only_when_its_addresses_are_set()
    {
        const string authorization = "https://id.example/authorize", token = "https://id.example/token";
        await using var host = api.NewHost(b => b.UseSetting("Swagger:Enabled", "true")
            .UseSetting("Swagger:AuthorizationUrl", authorization).UseSetting("Swagger:TokenUrl", token));
        using var client = host.CreateClient();

        var document = new PublishedDocument((await client.ReadAsync("/swagger/v1/swagger.json")).Body);
        var page = await client.GetStringAsync("/swagger/index.js", TestContext.Current.CancellationToken);

        var flow = document.Root.GetProperty("components").GetProperty("securitySchemes").GetProperty("sign-in").GetProperty("flows").GetProperty("authorizationCode");
        Assert.Equal((authorization, token), (PublishedDocument.TextOf(flow, "authorizationUrl"), PublishedDocument.TextOf(flow, "tokenUrl")));
        Assert.Equal(["token", "sign-in"], document["POST /api/rentals"].Json.GetProperty("security").EnumerateArray().Select(s => Assert.Single(s.EnumerateObject()).Name));
        Assert.Contains("moto-rental-web", page);
        Assert.Matches("(?i)usePkce[^,}]*true", page);
    }

    private static HashSet<string> Members(Answer refusal) => [.. refusal.Body.EnumerateObject().Select(m => m.Name)];

    private static string Reais(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"R$ {amount:F2}");
}
