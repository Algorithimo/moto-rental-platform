using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Motorcycle;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Admin
{
    [Route("api/admin/motorcycles")]
    public class MotorcyclesController : BaseController
    {
        private readonly IMotorcycleService _motorcycleService;

        public MotorcyclesController(IMotorcycleService motorcycleService)
        {
            _motorcycleService = motorcycleService;
        }

        /// <summary>List the motorcycles</summary>
        /// <remarks>Every motorcycle, rented or not, in the order of the plates, in pages.</remarks>
        /// <param name="plate">Part of a plate or a whole one, in any case: only the motorcycles whose plate has it are listed. Without it, all are.</param>
        /// <param name="page">The number of the page; the first is 1.</param>
        /// <param name="pageSize">How many motorcycles in a page, from 1 to {{maxPageSize}}.</param>
        /// <response code="200">The page asked for, with the total of the motorcycles found; empty when there is none or the page is after the last one.</response>
        /// <response code="400">The plate has a character that is not accepted, or the page or its size is not valid: "errors" tells each one.</response>
        [HttpGet]
        [ProducesResponseType<ApiResponse<PagedResult<MotorcycleResponse>>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? plate = null,
            [FromQuery] int page = PageRequest.FirstPage,
            [FromQuery] int pageSize = PageRequest.DefaultPageSize)
        {
            var result = await _motorcycleService.GetAllAsync(plate, new PageRequest(page, pageSize));
            return HandleResponse(result);
        }

        /// <summary>Read a motorcycle by its id</summary>
        /// <remarks>The data of one motorcycle, as registered, with its current plate.</remarks>
        /// <param name="id">The id of the motorcycle, from the answer of its registration or from a list.</param>
        /// <response code="200">The motorcycle.</response>
        /// <response code="400">The id is not in the format of an id.</response>
        /// <response code="404">There is no motorcycle with this id.</response>
        [HttpGet("{id}")]
        [ProducesResponseType<ApiResponse<MotorcycleResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _motorcycleService.GetByIdAsync(id);
            return HandleResponse(result);
        }

        /// <summary>Register a motorcycle</summary>
        /// <remarks>
        /// The motorcycle can be rented as soon as it is registered. A plate belongs to one motorcycle only.
        ///
        /// When the year is {{notifiedYear}}, the platform also stores a notification: read it in `GET /api/admin/notifications`. A separate process stores it, and it is listed only after that: where that process does not run, it does not appear.
        /// </remarks>
        /// <param name="request" example='{"identifier":"MOTO-001","year":2024,"model":"Sport 160","plate":"ABC1D23"}'>The data of the motorcycle.</param>
        /// <response code="201">The motorcycle was registered. The header Location has its address.</response>
        /// <response code="400">A field is missing or not valid: "errors" tells each one.</response>
        /// <response code="409">The plate already belongs to a motorcycle.</response>
        [HttpPost]
        [Authorize(Policies.Administrator)]
        [ProducesResponseType<ApiResponse<MotorcycleResponse>>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create([FromBody] CreateMotorcycleRequest request)
        {
            var result = await _motorcycleService.CreateAsync(request);
            return HandleCreation(result, created => created.Id);
        }

        /// <summary>Change the plate of a motorcycle</summary>
        /// <remarks>The plate cannot change while the motorcycle has an active rental, and a plate belongs to one motorcycle only.</remarks>
        /// <param name="id">The id of the motorcycle, from the answer of its registration or from a list.</param>
        /// <param name="request" example='{"plate":"XYZ9K87"}'>The new plate.</param>
        /// <response code="200">The motorcycle, with the new plate.</response>
        /// <response code="400">The id or the body is not valid: "errors" tells each field.</response>
        /// <response code="404">There is no motorcycle with this id.</response>
        /// <response code="409">The motorcycle has an active rental, or the plate already belongs to a motorcycle.</response>
        [HttpPut("{id}/plate")]
        [ProducesResponseType<ApiResponse<MotorcycleResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> UpdatePlate(Guid id, [FromBody] UpdateMotorcyclePlateRequest request)
        {
            var result = await _motorcycleService.UpdatePlateAsync(id, request);
            return HandleResponse(result);
        }

        /// <summary>Remove a motorcycle</summary>
        /// <remarks>A motorcycle that was ever rented cannot be removed, even after its return.</remarks>
        /// <param name="id">The id of the motorcycle, from the answer of its registration or from a list.</param>
        /// <response code="200">The motorcycle was removed: "data" is true.</response>
        /// <response code="400">The id is not in the format of an id.</response>
        /// <response code="404">There is no motorcycle with this id.</response>
        /// <response code="409">The motorcycle was rented before.</response>
        [HttpDelete("{id}")]
        [ProducesResponseType<ApiResponse<bool>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Delete(Guid id)
        {
            var result = await _motorcycleService.DeleteAsync(id);
            return HandleResponse(result);
        }
    }
}