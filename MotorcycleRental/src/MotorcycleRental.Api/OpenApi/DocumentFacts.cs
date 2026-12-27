using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.OpenApi;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Application.Common;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Notifications;
using MotorcycleRental.Domain.Pricing;
using MotorcycleRental.Domain.ValueObjects;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.Api.OpenApi
{
    /// <summary>
    /// Fills in the {{name}} of the descriptions with the value the code uses: prices, sizes, formats, the time zone. So a
    /// price that changes in the domain changes in the document too.
    /// </summary>
    public sealed partial class DocumentFacts(LimitSettings limits, TimeProvider clock, MotorcycleNotificationSettings notifications) : IDocumentFilter
    {
        // asked at each use: the filter lives as long as the process, and the day changes
        private Dictionary<string, string> Facts() => new()
        {
            ["plans"] = string.Join("\n", RentalPlanCatalog.All.Select(Line)),
            ["photoFormats"] = string.Join(" or ", LicencePhotoFormats.Names),
            ["maxPhotoSize"] = Size(limits.MaxPhotoBytes),
            ["maxJsonSize"] = Size(limits.MaxJsonBodyBytes),
            ["maxPageSize"] = ListNotificationsRequest.MaxPageSize.ToString(CultureInfo.InvariantCulture),
            ["notifiedYear"] = notifications.CutoffYear.ToString(CultureInfo.InvariantCulture),
            ["businessTimeZone"] = clock.LocalTimeZone.Id,
            ["returnDate"] = ReturnDate(clock.Today())
        };

        [GeneratedRegex(@"\{\{(\w+)\}\}")]
        private static partial Regex Name();

        /// <summary>An end of line of the source, with the spaces a blank line of a comment brings.</summary>
        [GeneratedRegex(@"[ \t]*\r?\n")]
        private static partial Regex EndOfLine();

        public void Apply(OpenApiDocument document, DocumentFilterContext context)
        {
            var facts = Facts();
            string? Fill(string? text) => FillIn(text, facts);
            void FillFields(IOpenApiSchema? schema)
            {
                foreach (var field in schema?.Properties?.Values.AsEnumerable() ?? []) field.Description = Fill(field.Description);
            }

            document.Info.Description = Fill(document.Info.Description);

            foreach (var operation in document.Paths.Values.SelectMany(path => path.Operations?.Values.AsEnumerable() ?? []))
            {
                operation.Summary = Fill(operation.Summary);
                operation.Description = Fill(operation.Description);
                foreach (var parameter in operation.Parameters ?? []) parameter.Description = Fill(parameter.Description);
                foreach (var response in operation.Responses?.Values.AsEnumerable() ?? []) response.Description = Fill(response.Description);

                if (operation.RequestBody is not { } body) continue;
                body.Description = Fill(body.Description);
                foreach (var content in body.Content?.Values.AsEnumerable() ?? [])
                {
                    FillFields(content.Schema);
                    if (content.Example is { } example) content.Example = JsonNode.Parse(Fill(example.ToJsonString())!);
                }
            }

            foreach (var schema in context.SchemaRepository.Schemas.Values)
            {
                schema.Description = Fill(schema.Description);
                FillFields(schema);
            }
        }

        /// <summary>A name that is not a fact stops the document: it would be published as it is.</summary>
        private static string? FillIn(string? text, Dictionary<string, string> facts) => text is null
            ? null
            : Name().Replace(EndOfLine().Replace(text, "\n"), name => facts[name.Groups[1].Value]);

        private static string Line(RentalPlanTerms plan) =>
            $"- {plan.Plan}: {plan.Days} days, {Reais(plan.DailyRate)} a day, {Reais(plan.TotalAmount)} in total. Early return: "
            + (plan.EarlyReturnPenaltyRate == 0 ? "no penalty" : $"penalty of {(plan.EarlyReturnPenaltyRate * 100).ToString("0.##", CultureInfo.InvariantCulture)}% of the value of the unused days")
            + $". Late return: {Reais(plan.ExtraDayCharge)} for each extra day.";

        /// <summary>For the examples, a date that is never in the past: the expected end of the shortest plan, rented today.</summary>
        private static string ReturnDate(DateTime today) =>
            today.AddDays(1 + RentalPlanCatalog.All.Min(plan => plan.Days)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        private static string Reais(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"R$ {amount:F2}");

        private static string Size(long bytes) => bytes switch
        {
            >= 1024 * 1024 when bytes % (1024 * 1024) == 0 => $"{bytes / (1024 * 1024)} MiB",
            >= 1024 when bytes % 1024 == 0 => $"{bytes / 1024} KiB",
            _ => $"{bytes} bytes"
        };
    }
}
