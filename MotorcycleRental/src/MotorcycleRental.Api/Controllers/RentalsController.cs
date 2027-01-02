using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Idempotency;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Rental;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers
{
    [Route("api/rentals")]
    public class RentalsController : BaseController
    {
        private readonly IRentalService _rentalService;

        public RentalsController(IRentalService rentalService)
        {
            _rentalService = rentalService;
        }

        /// <summary>List the rental plans</summary>
        /// <remarks>
        /// The prices of today, in reais, and the dates of a rental created today. An early return is one before the expected end of the rental; an extra day is one after it.
        ///
        /// The plans, by name:
        ///
        /// {{plans}}
        /// </remarks>
        /// <response code="200">The plans, from the shortest to the longest.</response>
        [HttpGet("plans")]
        [AllowAnonymous]
        [ProducesResponseType<ApiResponse<IEnumerable<RentalPlanResponse>>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        public async Task<IActionResult> GetPlans()
        {
            var result = await _rentalService.GetPlansAsync();
            return HandleResponse(result);
        }

        /// <summary>Read a rental by its id</summary>
        /// <remarks>Tells whether the rental is active, its dates and, after the return, what was charged. A driver reads only their own; the administrator reads any.</remarks>
        /// <param name="id">The id of the rental, from the answer that created it.</param>
        /// <response code="200">The rental.</response>
        /// <response code="400">The id is not in the format of an id.</response>
        /// <response code="404">There is no rental with this id, or it is of another driver than the one who signed in.</response>
        [HttpGet("{id}")]
        [Authorize(Policies.DriverOrAdministrator)]
        [ProducesResponseType<ApiResponse<RentalResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _rentalService.GetByIdAsync(id, User.Caller());
            return HandleResponse(result);
        }

        /// <summary>List the rentals of a driver</summary>
        /// <remarks>Every rental of the driver, active or completed, newest first, in pages. A driver lists only their own; the administrator lists the ones of any driver.</remarks>
        /// <param name="driverId">The id of the driver, from the answer of the sign-up.</param>
        /// <param name="page">The number of the page; the first is 1.</param>
        /// <param name="pageSize">How many rentals in a page, from 1 to {{maxPageSize}}.</param>
        /// <response code="200">The page asked for, with the total of the driver; empty when the driver has none, or the page is after the last one.</response>
        /// <response code="400">The id, the page or its size is not valid: "errors" tells each one.</response>
        /// <response code="404">There is no driver with this id, or it is another driver than the one who signed in.</response>
        [HttpGet("driver/{driverId}")]
        [Authorize(Policies.DriverOrAdministrator)]
        [ProducesResponseType<ApiResponse<PagedResult<RentalResponse>>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetByDriverId(
            Guid driverId,
            [FromQuery] int page = PageRequest.FirstPage,
            [FromQuery] int pageSize = PageRequest.DefaultPageSize)
        {
            var result = await _rentalService.GetByDriverIdAsync(driverId, new PageRequest(page, pageSize), User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Rent a motorcycle</summary>
        /// <remarks>
        /// Creates an active rental of one motorcycle for the driver who signed in. A driverId that is sent is ignored.
        ///
        /// Who may rent:
        /// - Only who is registered as a driver rents.
        /// - Only a driver with category A or AB rents.
        /// - A driver has at most one active rental.
        /// - A motorcycle with an active rental cannot be rented.
        /// - The photo of the driving licence is required: a driver who has not sent one is refused until it is sent.
        ///
        /// Dates and price:
        /// - A rental starts on the day after it is created, counted in the time zone {{businessTimeZone}}. The request does not choose it.
        /// - The expected end is the start plus the days of the plan, and the total is the daily rate times those days.
        ///
        /// The plans, by name:
        ///
        /// {{plans}}
        /// </remarks>
        /// <param name="request" example='{"motorcycleId":"7c9e6679-7425-40de-944b-e07fc1f90ae7","plan":"Days7"}'>The motorcycle and the plan.</param>
        /// <response code="201">The rental was created. The header Location has its address.</response>
        /// <response code="400">A field is missing or not valid: "errors" tells each one.</response>
        /// <response code="404">There is no motorcycle with this id.</response>
        /// <response code="409">Who signed in is not registered as a driver, has no category A, already has an active rental or has sent no photo of the driving licence, or the motorcycle is already rented.</response>
        [HttpPost]
        [Authorize(Policies.Driver)]
        [Idempotent]
        [ProducesResponseType<ApiResponse<RentalResponse>>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Create([FromBody] CreateRentalRequest request)
        {
            var result = await _rentalService.CreateAsync(request, User.Caller());
            return HandleCreation(result, created => created.Id);
        }

        /// <summary>Ask what a return on a day would cost</summary>
        /// <remarks>
        /// Calculates the return of a rental without doing it: nothing is stored, and it can be asked as many times as wanted. Only the driver of the rental asks it.
        ///
        /// - Only an active rental can be simulated.
        /// - A return before the start date is refused.
        /// - Return on the expected end: the total of the plan is charged.
        /// - Early return: the days used are charged, plus a penalty over the unused days; a return on the start date counts as one day used.
        /// - Late return: the total of the plan is charged, plus a fixed amount for each extra day.
        ///
        /// The plans, by name:
        ///
        /// {{plans}}
        /// </remarks>
        /// <param name="id">The id of the rental, from the answer that created it.</param>
        /// <param name="request" example='{"returnDate":"{{returnDate}}"}'>The day of the return.</param>
        /// <response code="200">What would be charged, part by part.</response>
        /// <response code="400">The id or the body is not valid: "errors" tells each field.</response>
        /// <response code="404">There is no rental with this id, or it is of another driver than the one who signed in.</response>
        /// <response code="409">The rental is not active, or the day is before its start date.</response>
        [HttpPost("{id}/simulate-return")]
        [Authorize(Policies.Driver)]
        [ProducesResponseType<ApiResponse<RentalReturnSimulationResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> SimulateReturn(Guid id, [FromBody] SimulateReturnRequest request)
        {
            var result = await _rentalService.SimulateReturnAsync(id, request, User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Return the motorcycle and close the rental</summary>
        /// <remarks>
        /// Charges as the simulation of the same day does and completes the rental. It cannot be undone. Only the driver of the rental returns it.
        ///
        /// - Only an active rental can be returned, and it is returned once.
        /// - A return before the start date is refused.
        /// - A return dated before today, in the time zone {{businessTimeZone}}, is refused, and so is one after the last day accepted: the expected end or, when the rental is already late, today.
        /// - Return on the expected end: the total of the plan is charged.
        /// - Early return: the days used are charged, plus a penalty over the unused days; a return on the start date counts as one day used.
        /// - Late return: the total of the plan is charged, plus a fixed amount for each extra day.
        ///
        /// The plans, by name:
        ///
        /// {{plans}}
        /// </remarks>
        /// <param name="id">The id of the rental, from the answer that created it.</param>
        /// <param name="request" example='{"returnDate":"{{returnDate}}"}'>The day of the return.</param>
        /// <response code="200">The rental, completed, with what was charged in finalAmount.</response>
        /// <response code="400">The id or the body is not valid: "errors" tells each field.</response>
        /// <response code="404">There is no rental with this id, or it is of another driver than the one who signed in.</response>
        /// <response code="409">The rental is not active, or the day is before its start date, before today, in the time zone {{businessTimeZone}}, or after the last day accepted.</response>
        [HttpPost("{id}/return")]
        [Authorize(Policies.Driver)]
        [Idempotent]
        [ProducesResponseType<ApiResponse<RentalResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> ProcessReturn(Guid id, [FromBody] ProcessReturnRequest request)
        {
            var result = await _rentalService.ProcessReturnAsync(id, request, User.Caller());
            return HandleResponse(result);
        }
    }
}
