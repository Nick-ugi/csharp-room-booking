using System.ComponentModel.DataAnnotations;
using Booking.Api.Services;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Controllers;

/// <summary>관리자용 전체 예약 조회. 예약자 이메일은 이 API에만 들어간다.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/reservations")]
public class AdminReservationsController(ReservationService service) : ControllerBase
{
    /// <summary>날짜(필수, yyyy-MM-dd)의 예약(취소 포함). resourceId를 주면 그 자원만. date가 없으면 400.</summary>
    [HttpGet]
    public async Task<IReadOnlyList<AdminReservationDto>> Get(
        [FromQuery, Required(ErrorMessage = ErrorMessages.DateRequired)] DateOnly? date,
        [FromQuery] int? resourceId,
        CancellationToken ct) =>
        await service.GetForAdminAsync(date!.Value, resourceId, ct);
}
