using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using MotorcycleRental.Api.Controllers;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>The controllers translate the kind of a result, and nothing else, to a status (#163).</summary>
public class BaseControllerTests
{
    private sealed class AnyController : BaseController
    {
        public int? StatusOf(ApiResponse<string> response) => Assert.IsAssignableFrom<IStatusCodeActionResult>(HandleResponse(response)).StatusCode;
    }

    private static int? StatusOf(ApiResponse<string> response) => new AnyController().StatusOf(response);

    [Fact]
    public void The_status_of_an_answer_does_not_depend_on_the_words_of_its_message()
    {
        Assert.Equal(StatusCodes.Status409Conflict, StatusOf(ApiResponse<string>.Refusal("Driver not found")));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(ApiResponse<string>.ValidationFailure(new FieldError("driverId", "Driver not found"))));
        Assert.Equal(StatusCodes.Status500InternalServerError, StatusOf(ApiResponse<string>.Failure("Driver not found")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(ApiResponse<string>.NotFound("There is no such driver")));
        Assert.Equal(StatusCodes.Status200OK, StatusOf(ApiResponse<string>.SuccessResponse("Driver not found")));
    }

    [Fact]
    public void A_successful_answer_keeps_its_envelope_with_nothing_internal()
    {
        var json = JsonSerializer.Serialize(ApiResponse<string>.SuccessResponse("the data", "done"), JsonSerializerOptions.Web);

        Assert.Equal("""{"success":true,"data":"the data","message":"done","errors":[]}""", json);
    }
}
