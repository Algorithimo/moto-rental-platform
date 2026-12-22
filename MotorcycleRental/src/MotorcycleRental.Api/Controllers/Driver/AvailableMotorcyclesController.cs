using Microsoft.AspNetCore.Mvc;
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

        /// <summary>
        /// List the motorcycles with no active rental
        /// </summary>
        [HttpGet("available")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<IActionResult> GetAvailable()
        {
            var result = await _motorcycleService.GetAvailableAsync();
            return HandleResponse(result);
        }
    }
}
