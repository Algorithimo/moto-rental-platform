using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Controllers;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.UnitTests.Api;

/// <summary>The controllers translate the kind of a result, and nothing else, to a status (#163).</summary>
public class BaseControllerTests
{
    private sealed class AnyController : BaseController
    {
        public int? StatusOf(ApiResponse<string> response) => Assert.IsAssignableFrom<ObjectResult>(HandleResponse(response)).StatusCode;
    }

    private static int? StatusOf(ApiResponse<string> response) => new AnyController().StatusOf(response);

    [Fact]
    public void The_status_of_an_answer_does_not_depend_on_the_words_of_its_message()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(ApiResponse<string>.Refusal("Driver not found")));
        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(ApiResponse<string>.ValidationFailure("Driver not found")));
        Assert.Equal(StatusCodes.Status500InternalServerError, StatusOf(ApiResponse<string>.Failure("Driver not found")));
        Assert.Equal(StatusCodes.Status404NotFound, StatusOf(ApiResponse<string>.NotFound("There is no such driver")));
        Assert.Equal(StatusCodes.Status200OK, StatusOf(ApiResponse<string>.SuccessResponse("Driver not found")));
    }

    [Fact]
    public void The_kind_of_a_result_is_not_part_of_the_answer()
    {
        var json = JsonSerializer.Serialize(ApiResponse<string>.NotFound("Driver not found"), JsonSerializerOptions.Web);

        Assert.Equal("""{"success":false,"data":null,"message":null,"errors":["Driver not found"]}""", json);
    }
}
