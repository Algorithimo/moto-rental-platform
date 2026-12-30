using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Driver
{
    [Route("api/motorcycles")]
    [Authorize(Policies.DriverOrAdministrator)]
    public class AvailableMotorcyclesController : BaseController
    {
        private readonly IMotorcycleService _motorcycleService;

        public AvailableMotorcyclesController(IMotorcycleService motorcycleService)
        {
            _motorcycleService = motorcycleService;
        }

        /// <summary>List the motorcycles that can be rented</summary>
        /// <remarks>The motorcycles with no active rental, in the order of the models and then of the plates, in pages. The id of one of them goes in `POST /api/rentals`.</remarks>
        /// <param name="page">The number of the page; the first is 1.</param>
        /// <param name="pageSize">How many motorcycles in a page, from 1 to {{maxPageSize}}.</param>
        /// <response code="200">The page asked for, with the total of the motorcycles that can be rented; empty when all are rented or the page is after the last one.</response>
        /// <response code="400">The page or its size is not valid: "errors" tells each one.</response>
        [HttpGet("available")]
        [ProducesResponseType<ApiResponse<PagedResult<MotorcycleResponse>>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAvailable(
            [FromQuery] int page = PageRequest.FirstPage,
            [FromQuery] int pageSize = PageRequest.DefaultPageSize)
        {
            var result = await _motorcycleService.GetAvailableAsync(new PageRequest(page, pageSize));
            return HandleResponse(result);
        }
    }
}
