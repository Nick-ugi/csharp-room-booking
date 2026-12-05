using System.Security.Claims;
using Booking.Api.Common;
using Booking.Api.Services;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Controllers;

/// <summary>예약 API. Controller는 서비스의 Result를 HTTP 응답으로 바꾸기만 한다.</summary>
[ApiController]
[Authorize]
[Route("api/reservations")]
public class ReservationsController(ReservationService service) : ControllerBase
{
    /// <summary>예약 생성: 성공 201, 입력·규칙 오류 400, 자원 없음 404, 겹침·비활성·동시 충돌 409</summary>
    [HttpPost]
    public async Task<ActionResult<ReservationDto>> Create(CreateReservationRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(CurrentUserId, request, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ToProblem(result.Error);
    }

    /// <summary>오늘 이후의 내 예약(취소 포함)</summary>
    [HttpGet("mine")]
    public async Task<IReadOnlyList<ReservationDto>> GetMine(CancellationToken ct) =>
        await service.GetMineAsync(CurrentUserId, ct);

    /// <summary>예약 취소: 성공 204, 없음 404, 남의 예약 403(관리자는 허용), 이미 취소·이미 시작 409</summary>
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await service.CancelAsync(id, CurrentUserId, User.IsInRole(AppRoles.Admin), ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error);
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
