using System.Security.Claims;
using Booking.Api.Common;
using Booking.Api.Services;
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

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
