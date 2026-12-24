using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Application.DTOs.Common;

namespace MotorcycleRental.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public abstract class BaseController : ControllerBase
    {
        protected IActionResult HandleResponse<T>(ApiResponse<T> response)
        {
            if (response.Success)
            {
                return Ok(response);
            }

            return response.Kind switch
            {
                ErrorKind.NotFound => NotFound(response),
                ErrorKind.Validation or ErrorKind.Refusal => BadRequest(response),
                _ => StatusCode(StatusCodes.Status500InternalServerError, response)
            };
        }
    }
}