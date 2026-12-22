using Microsoft.AspNetCore.Mvc;
using MotorcycleRental.Application.DTOs.Notification;
using MotorcycleRental.Application.Interfaces;

namespace MotorcycleRental.Api.Controllers.Admin
{
    [Route("api/admin/notifications")]
    public class NotificationsController : BaseController
    {
        private readonly INotificationService _notificationService;

        public NotificationsController(INotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        /// <summary>
        /// List the stored notifications of motorcycles, newest first
        /// </summary>
        /// <param name="page">Page number, starting at 1</param>
        /// <param name="pageSize">Items per page, from 1 to 100</param>
        [HttpGet]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> List(
            [FromQuery] int page = ListNotificationsRequest.FirstPage,
            [FromQuery] int pageSize = ListNotificationsRequest.DefaultPageSize)
        {
            var result = await _notificationService.ListAsync(new ListNotificationsRequest(page, pageSize));
            return HandleResponse(result);
        }
    }
}
