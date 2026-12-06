using System.Security.Claims;
using Booking.Api.Common;
using Booking.Api.Data;
using Booking.Api.Domain;
using Booking.Api.Services;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Controllers;

/// <summary>자원 API. 조회는 로그인한 사용자, 추가·수정은 관리자만 쓸 수 있다.</summary>
[ApiController]
[Authorize]
[Route("api/resources")]
public class ResourcesController(AppDbContext db, TimeProvider time, ResourceService resources) : ControllerBase
{
    /// <summary>
    /// 자원 목록. type을 주면 그 종류만 돌려준다.
    /// 비활성 자원은 관리자가 includeInactive=true로 요청할 때만 포함한다. 일반 사용자에게는 403 대신 활성 자원만 돌려준다.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<List<ResourceDto>>> GetAll(
        [FromQuery] ResourceType? type, [FromQuery] bool includeInactive, CancellationToken ct)
    {
        var query = db.Resources.AsNoTracking();
        if (!(includeInactive && User.IsInRole(AppRoles.Admin)))
            query = query.Where(r => r.IsActive);
        if (type is not null)
            query = query.Where(r => r.Type == type);

        var list = await query.OrderBy(r => r.Type).ThenBy(r => r.Name).ToListAsync(ct);
        return list.Select(r => r.ToDto()).ToList();
    }

    /// <summary>자원 추가(관리자): 성공 201, 입력 오류 400, 이름 중복 409</summary>
    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<ResourceDto>> Create(ResourceRequest request, CancellationToken ct)
    {
        var result = await resources.CreateAsync(request, ct);
        return result.IsSuccess
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : this.ToProblem(result.Error);
    }

    /// <summary>자원 수정과 활성/비활성 전환(관리자): 성공 200, 입력 오류 400, 없음 404, 이름 중복·동시 충돌 409</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<ResourceDto>> Update(int id, ResourceRequest request, CancellationToken ct)
    {
        var result = await resources.UpdateAsync(id, request, ct);
        return result.IsSuccess ? result.Value : this.ToProblem(result.Error);
    }

    /// <summary>자원 상세. 비활성 자원도 돌려준다.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResourceDto>> GetById(int id, CancellationToken ct)
    {
        var resource = await db.Resources.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        return resource is null ? ResourceNotFound() : resource.ToDto();
    }

    /// <summary>자원 하나의 하루 시간표. date가 없으면 오늘(한국 날짜).</summary>
    [HttpGet("{id:int}/schedule")]
    public async Task<ActionResult<ResourceScheduleDto>> GetSchedule(int id, [FromQuery] DateOnly? date, CancellationToken ct)
    {
        var resource = await db.Resources.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (resource is null)
            return ResourceNotFound();

        var day = date ?? KoreanTime.Today(time);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var reservations = await db.Reservations.AsNoTracking()
            .Where(r => r.ResourceId == id && r.Date == day && r.CancelledAt == null)
            .OrderBy(r => r.StartTime)
            .ToListAsync(ct);

        var items = reservations
            .Select(r =>
            {
                var isMine = r.UserId == userId;
                return new ScheduleItemDto(r.StartTime, r.EndTime, isMine, isMine ? r.Id : null);
            })
            .ToList();

        return new ResourceScheduleDto(resource.ToDto(), day, items);
    }

    private ObjectResult ResourceNotFound() =>
        this.ToProblem(new ApiError(StatusCodes.Status404NotFound, ErrorCodes.NotFound, ErrorMessages.ResourceNotFound));
}
