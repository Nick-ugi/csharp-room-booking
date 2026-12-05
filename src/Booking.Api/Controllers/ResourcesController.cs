using System.Security.Claims;
using Booking.Api.Common;
using Booking.Api.Data;
using Booking.Api.Domain;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Controllers;

/// <summary>자원 조회 API. 로그인한 사용자만 쓸 수 있다.</summary>
[ApiController]
[Authorize]
[Route("api/resources")]
public class ResourcesController(AppDbContext db, TimeProvider time) : ControllerBase
{
    /// <summary>활성 자원 목록. type을 주면 그 종류만 돌려준다.</summary>
    [HttpGet]
    public async Task<ActionResult<List<ResourceDto>>> GetAll([FromQuery] ResourceType? type, CancellationToken ct)
    {
        var query = db.Resources.AsNoTracking().Where(r => r.IsActive);
        if (type is not null)
            query = query.Where(r => r.Type == type);

        var resources = await query.OrderBy(r => r.Type).ThenBy(r => r.Name).ToListAsync(ct);
        return resources.Select(ToDto).ToList();
    }

    /// <summary>자원 상세. 비활성 자원도 돌려준다.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ResourceDto>> GetById(int id, CancellationToken ct)
    {
        var resource = await db.Resources.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        return resource is null ? ResourceNotFound() : ToDto(resource);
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

        return new ResourceScheduleDto(ToDto(resource), day, items);
    }

    private ObjectResult ResourceNotFound() =>
        this.ToProblem(new ApiError(StatusCodes.Status404NotFound, ErrorCodes.NotFound, ErrorMessages.ResourceNotFound));

    private static ResourceDto ToDto(Resource r) =>
        new(r.Id, r.Name, r.Type, r.Capacity, r.Location, r.IsActive);
}
