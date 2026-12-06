using Booking.Api.Common;
using Booking.Api.Data;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

/// <summary>자원 추가·수정(관리자). 규칙 위반은 예외 대신 Result로 돌려준다.</summary>
public class ResourceService(AppDbContext db)
{
    /// <summary>동시 저장 충돌 시 처음부터 다시 확인하는 최대 횟수(첫 시도 포함). 예약 생성과 같다.</summary>
    private const int MaxAttempts = 3;

    public async Task<Result<ResourceDto>> CreateAsync(ResourceRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await NameTakenAsync(name, exceptId: null, ct))
            return Fail(StatusCodes.Status409Conflict, ErrorCodes.DuplicateResourceName, ErrorMessages.DuplicateResourceName);

        var resource = new Resource { ReservationVersion = Guid.NewGuid() };
        Apply(resource, request, name);
        db.Resources.Add(resource);
        await db.SaveChangesAsync(ct);
        return Result<ResourceDto>.Ok(resource.ToDto());
    }

    /// <summary>
    /// 자원 정보를 덮어쓰고 ReservationVersion도 바꾼다. 그래서 비활성화와 동시에 저장되던 예약 생성은
    /// 버전 충돌로 처음부터 다시 확인되어 RESOURCE_INACTIVE가 된다.
    /// </summary>
    public async Task<Result<ResourceDto>> UpdateAsync(int id, ResourceRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var resource = await db.Resources.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (resource is null)
                return Fail(StatusCodes.Status404NotFound, ErrorCodes.NotFound, ErrorMessages.ResourceNotFound);

            // 자기 자신은 빼고 확인한다(이름은 그대로 두고 다른 값만 바꾸는 수정).
            if (await NameTakenAsync(name, exceptId: id, ct))
                return Fail(StatusCodes.Status409Conflict, ErrorCodes.DuplicateResourceName, ErrorMessages.DuplicateResourceName);

            Apply(resource, request, name);
            resource.ReservationVersion = Guid.NewGuid();

            try
            {
                await db.SaveChangesAsync(ct);
                return Result<ResourceDto>.Ok(resource.ToDto());
            }
            catch (DbUpdateConcurrencyException)
            {
                // 그 사이 이 자원에 예약이 저장됐다. 추적 상태를 비우고 처음부터 다시 한다.
                db.ChangeTracker.Clear();
            }
        }

        return Fail(StatusCodes.Status409Conflict, ErrorCodes.ConcurrentUpdate, ErrorMessages.ConcurrentUpdate);
    }

    // SQL Server 기본 정렬은 대소문자를 구분하지 않으므로 "Room X"와 "room x"도 같은 이름이다(고유 인덱스와 같은 기준).
    private Task<bool> NameTakenAsync(string name, int? exceptId, CancellationToken ct) =>
        db.Resources.AnyAsync(r => r.Name == name && r.Id != exceptId, ct);

    private static void Apply(Resource resource, ResourceRequest request, string trimmedName)
    {
        resource.Name = trimmedName;
        resource.Type = request.Type;
        resource.Capacity = request.Capacity;
        resource.Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();
        resource.IsActive = request.IsActive;
    }

    private static Result<ResourceDto> Fail(int status, string code, string message) =>
        Result<ResourceDto>.Fail(new ApiError(status, code, message));
}
