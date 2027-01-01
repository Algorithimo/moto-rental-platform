using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Errors;
using MotorcycleRental.Api.Limits;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Driver;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Driver
{
    [Route("api/drivers")]
    public class DriversController : BaseController
    {
        private readonly IDriverService _driverService;

        private readonly LimitSettings _limits;

        public DriversController(IDriverService driverService, LimitSettings limits)
        {
            _driverService = driverService;
            _limits = limits;
        }

        /// <summary>Read your own registration</summary>
        /// <remarks>The driver who signed in, found with the sign-in alone: no id is asked for. The answer has the id the other operations ask for.</remarks>
        /// <response code="200">The driver who signed in.</response>
        /// <response code="404">Who signed in is not registered as a driver.</response>
        [HttpGet("me")]
        [Authorize(Policies.Driver)]
        [ProducesResponseType<ApiResponse<DriverResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetOwn()
        {
            var result = await _driverService.GetOwnAsync(User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Read a driver by the id</summary>
        /// <remarks>The data of one driver, with the address of the photo of the licence, when one was sent. A driver reads only their own; the administrator reads any.</remarks>
        /// <param name="id">The id of the driver, from the answer of the sign-up.</param>
        /// <response code="200">The driver.</response>
        /// <response code="400">The id is not in the format of an id.</response>
        /// <response code="404">There is no driver with this id, or it is another driver than the one who signed in.</response>
        [HttpGet("{id}")]
        [Authorize(Policies.DriverOrAdministrator)]
        [ProducesResponseType<ApiResponse<DriverResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _driverService.GetByIdAsync(id, User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Read a driver by the identifier</summary>
        /// <remarks>The identifier is the code of the driver in the answer of the sign-up. Only a driver who signed up before the API made it has one that is not the id.</remarks>
        /// <param name="identifier">The identifier of the driver, exactly as it was answered.</param>
        /// <response code="200">The driver.</response>
        /// <response code="404">There is no driver with this identifier, or it is another driver than the one who signed in.</response>
        [HttpGet("by-identifier/{identifier}")]
        [Authorize(Policies.DriverOrAdministrator)]
        [ProducesResponseType<ApiResponse<DriverResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetByIdentifier(string identifier)
        {
            var result = await _driverService.GetByIdentifierAsync(identifier, User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Sign a driver up</summary>
        /// <remarks>
        /// A driver is 18 or older, on the day in the time zone {{businessTimeZone}}. The company number (CNPJ) and the licence number (CNH)
        /// belong to one driver only. The API makes the identifier of the driver; one that is sent is ignored.
        ///
        /// The driver is the person who signed in, once and for good: nobody signs up for somebody else.
        ///
        /// Any category of licence signs up, but only a driver with category A or AB can rent, after sending the photo of the licence.
        /// </remarks>
        /// <param name="request" example='{"name":"Ana Lima","cnpj":"12.345.678/0001-95","birthDate":"1990-05-15","cnhNumber":"12345678901","cnhType":"A"}'>The data of the driver.</param>
        /// <response code="201">The driver was signed up. The header Location has its address.</response>
        /// <response code="400">A field is missing or not valid: "errors" tells each one.</response>
        /// <response code="409">The person who signed in is already a driver, or the company number or the licence number belongs to another one.</response>
        [HttpPost]
        [Authorize(Policies.Driver)]
        [ProducesResponseType<ApiResponse<DriverResponse>>(StatusCodes.Status201Created, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        public async Task<IActionResult> Register([FromBody] CreateDriverRequest request)
        {
            var result = await _driverService.CreateAsync(request, User.Caller());
            return HandleCreation(result, created => created.Id);
        }

        /// <summary>Send the photo of the driving licence</summary>
        /// <remarks>
        /// Send a form (multipart/form-data) with the photo in the field "file": a {{photoFormats}} file of at most {{maxPhotoSize}}.
        /// A photo sent again takes the place of the one before. Only the driver sends it, whatever other role the caller has.
        /// A rental asks for it.
        /// </remarks>
        /// <param name="id">The id of the driver, from the answer of the sign-up.</param>
        /// <param name="file">The photo: a {{photoFormats}} file, told by the extension of its name and by its content, of at most {{maxPhotoSize}}.</param>
        /// <response code="200">The driver, with the address where the photo is read.</response>
        /// <response code="400">The id is not in the format of an id, there is no file, or the file is not {{photoFormats}}.</response>
        /// <response code="404">There is no driver with this id, or it is another driver than the one who signed in.</response>
        /// <response code="409">Another request changed the driver at the same moment.</response>
        /// <response code="413">The photo is larger than {{maxPhotoSize}}.</response>
        [HttpPost("{id}/cnh-image")]
        [Authorize(Policies.Driver)]
        [PhotoUpload]
        [ProducesResponseType<ApiResponse<DriverResponse>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status409Conflict)]
        [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
        public async Task<IActionResult> UploadCNHImage(Guid id, IFormFile file)
        {
            if (file == null || file.Length == 0)
            {
                return HandleResponse(ApiResponse<DriverResponse>.ValidationFailure(new FieldError(nameof(file), "File is required")));
            }

            if (file.Length > _limits.MaxPhotoBytes)
            {
                return ErrorAnswer.Of(StatusCodes.Status413PayloadTooLarge,
                    $"The photo is larger than {ByteSize.InWords(_limits.MaxPhotoBytes)}");
            }

            using var stream = file.OpenReadStream();
            var request = new UpdateDriverCNHImageRequest
            {
                ImageStream = stream,
                FileName = file.FileName
            };

            var result = await _driverService.UpdateCNHImageAsync(id, request, User.Caller());
            return HandleResponse(result);
        }

        /// <summary>Read the photo of the driving licence</summary>
        /// <remarks>
        /// The content of the photo, in the format it was sent: {{photoFormats}}. A refusal is problem details, as in every operation.
        /// A driver reads only their own; the administrator reads any.
        /// </remarks>
        /// <param name="id">The id of the driver, from the answer of the sign-up.</param>
        /// <response code="200">The photo.</response>
        /// <response code="400">The id is not in the format of an id.</response>
        /// <response code="404">The driver has no photo, there is no driver with this id, or it is another driver than the one who signed in.</response>
        [HttpGet("{id}/cnh-image")]
        [Authorize(Policies.DriverOrAdministrator)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, MediaTypeNames.Image.Png, MediaTypeNames.Image.Bmp, MediaTypeNames.Image.Jpeg)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<IActionResult> GetCNHImage(Guid id)
        {
            var result = await _driverService.GetCNHImageAsync(id, User.Caller());
            return result.Success ? File(result.Data!.Content, result.Data.ContentType) : ErrorAnswer.From(result);
        }
    }
}
