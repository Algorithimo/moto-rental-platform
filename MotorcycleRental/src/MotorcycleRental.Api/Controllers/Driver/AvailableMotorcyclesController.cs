using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Driver
{
    [Route("api/motorcycles")]
    public class AvailableMotorcyclesController : BaseController
    {
        private readonly IMotorcycleService _motorcycleService;

        public AvailableMotorcyclesController(IMotorcycleService motorcycleService)
        {
            _motorcycleService = motorcycleService;
        }

        /// <summary>List the motorcycles that can be rented</summary>
        /// <remarks>The motorcycles with no active rental, in the order of the models. The id of one of them goes in `POST /api/rentals`.</remarks>
        /// <response code="200">The motorcycles; the list is empty when all are rented.</response>
        [HttpGet("available")]
        [ProducesResponseType<ApiResponse<MotorcycleListResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetAvailable()
        {
            var result = await _motorcycleService.GetAvailableAsync();
            return HandleResponse(result);
        }
    }
}
