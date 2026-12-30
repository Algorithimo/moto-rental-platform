using System.Net.Mime;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Api.Security;
using MotorcycleRental.Application.DTOs.Common;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Admin
{
    [Route("api/admin/notifications")]
    [Authorize(Policies.Administrator)]
    public class NotificationsController : BaseController
    {
        private readonly INotificationService _notificationService;

        public NotificationsController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        /// <summary>List what was recorded about the motorcycles of the year {{notifiedYear}}</summary>
        /// <remarks>
        /// One notification is stored for each motorcycle registered with the year {{notifiedYear}}, after the registration, by a separate process.
        /// They are listed newest first, in pages.
        /// </remarks>
        /// <param name="page">The number of the page; the first is 1.</param>
        /// <param name="pageSize">How many notifications in a page, from 1 to {{maxPageSize}}.</param>
        /// <response code="200">The page asked for, with the total of all stored.</response>
        /// <response code="400">The page or its size is not valid: "errors" tells each one.</response>
        [HttpGet]
        [ProducesResponseType<ApiResponse<PagedResult<NotificationResponse>>>(StatusCodes.Status200OK, MediaTypeNames.Application.Json)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> List(
            [FromQuery] int page = PageRequest.FirstPage,
            [FromQuery] int pageSize = PageRequest.DefaultPageSize)
        {
            var result = await _notificationService.ListAsync(new PageRequest(page, pageSize));
            return HandleResponse(result);
        }
    }
}
