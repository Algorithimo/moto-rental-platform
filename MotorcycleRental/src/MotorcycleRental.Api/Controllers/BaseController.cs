using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public abstract class BaseController : ControllerBase
    {
        protected IActionResult HandleResponse<T>(ApiResponse<T> response)
        {
            return response.Success ? Ok(response) : ErrorAnswer.From(response);
        }

        /// <summary>For an operation that creates a record: 201 with the address where the action GetById reads it.</summary>
        protected IActionResult HandleCreation<T>(ApiResponse<T> response, Func<T, Guid> id)
        {
            return response.Success
                ? Created(Url.Action("GetById", new { id = id(response.Data!) }), response)
                : ErrorAnswer.From(response);
        }
    }
}
