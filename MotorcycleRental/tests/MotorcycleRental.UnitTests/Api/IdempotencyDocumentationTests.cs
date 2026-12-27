using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.OpenApi;
using MotorcycleRental.Api.Idempotency;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace MotorcycleRental.UnitTests.Api;

public class IdempotencyDocumentationTests
{
    /// <summary>The mark is all an endpoint takes (ADR 0009): one that refuses nothing with 409 of its own is described too.</summary>
    [Fact]
    public void A_marked_action_that_declares_no_409_gets_one_about_the_key()
    {
        var operation = new OpenApiOperation { Responses = new() { ["200"] = new OpenApiResponse() } };

        DescribeMarked(operation);

        Assert.StartsWith("The first request with this Idempotency-Key is still running", operation.Responses["409"].Description);
    }

    [Fact]
    public void The_reason_an_action_states_for_its_409_stays_next_to_the_one_of_the_key()
    {
        var operation = new OpenApiOperation { Responses = new() { ["409"] = new OpenApiResponse { Description = "The motorcycle is already rented." } } };

        DescribeMarked(operation);

        Assert.StartsWith("The motorcycle is already rented. Or the first request with this Idempotency-Key is still running", operation.Responses!["409"].Description);
    }

    private static void DescribeMarked(OpenApiOperation operation)
    {
        var api = new ApiDescription { ActionDescriptor = new ActionDescriptor { EndpointMetadata = [new IdempotentAttribute()] } };

        new IdempotencyDocumentation().Apply(operation, new OperationFilterContext(api, null!, new SchemaRepository(), new OpenApiDocument(), null!));
    }
}
