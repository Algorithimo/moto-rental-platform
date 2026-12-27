using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.OpenApi;
using MotorcycleRental.Api.Limits;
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
        private readonly Dictionary<string, string> _facts = new()
        {
            ["plans"] = string.Join("\n", RentalPlanCatalog.All.Select(Line)),
            ["photoFormats"] = string.Join(" or ", LicencePhotoFormats.Names),
            ["maxPhotoSize"] = Size(limits.MaxPhotoBytes),
            ["maxJsonSize"] = Size(limits.MaxJsonBodyBytes),
            ["maxPageSize"] = ListNotificationsRequest.MaxPageSize.ToString(CultureInfo.InvariantCulture),
            ["notifiedYear"] = notifications.CutoffYear.ToString(CultureInfo.InvariantCulture),
            ["businessTimeZone"] = clock.LocalTimeZone.Id
        };

        [GeneratedRegex(@"\{\{(\w+)\}\}")]
        private static partial Regex Name();

        /// <summary>An end of line of the source, with the spaces a blank line of a comment brings.</summary>
        [GeneratedRegex(@"[ \t]*\r?\n")]
        private static partial Regex EndOfLine();

        public void Apply(OpenApiDocument document, DocumentFilterContext context)
        {
            document.Info.Description = Fill(document.Info.Description);

            foreach (var operation in document.Paths.Values.SelectMany(path => path.Operations?.Values.AsEnumerable() ?? []))
            {
                operation.Summary = Fill(operation.Summary);
                operation.Description = Fill(operation.Description);
                foreach (var parameter in operation.Parameters ?? []) parameter.Description = Fill(parameter.Description);
                foreach (var response in operation.Responses?.Values.AsEnumerable() ?? []) response.Description = Fill(response.Description);

                if (operation.RequestBody is not { } body) continue;
                body.Description = Fill(body.Description);
                foreach (var content in body.Content?.Values.AsEnumerable() ?? []) FillFields(content.Schema);
            }

            foreach (var schema in context.SchemaRepository.Schemas.Values)
            {
                schema.Description = Fill(schema.Description);
                FillFields(schema);
            }
        }

        private void FillFields(IOpenApiSchema? schema)
        {
            foreach (var field in schema?.Properties?.Values.AsEnumerable() ?? []) field.Description = Fill(field.Description);
        }

        /// <summary>A name that is not a fact stops the document: it would be published as it is.</summary>
        private string? Fill(string? text) => text is null
            ? null
            : Name().Replace(EndOfLine().Replace(text, "\n"), name => _facts[name.Groups[1].Value]);

        private static string Line(RentalPlanTerms plan) =>
            $"- {plan.Plan}: {plan.Days} days, {Reais(plan.DailyRate)} a day, {Reais(plan.TotalAmount)} in total. Early return: "
            + (plan.EarlyReturnPenaltyRate == 0 ? "no penalty" : $"penalty of {(plan.EarlyReturnPenaltyRate * 100).ToString("0.##", CultureInfo.InvariantCulture)}% of the value of the unused days")
            + $". Late return: {Reais(plan.ExtraDayCharge)} for each extra day.";

        private static string Reais(decimal amount) => string.Create(CultureInfo.InvariantCulture, $"R$ {amount:F2}");

        private static string Size(long bytes) => bytes switch
        {
            >= 1024 * 1024 when bytes % (1024 * 1024) == 0 => $"{bytes / (1024 * 1024)} MiB",
            >= 1024 when bytes % 1024 == 0 => $"{bytes / 1024} KiB",
            _ => $"{bytes} bytes"
        };
    }
}
