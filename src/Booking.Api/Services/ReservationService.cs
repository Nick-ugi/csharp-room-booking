using Booking.Api.Common;
using Booking.Api.Data;
using Booking.Api.Domain;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Services;

/// <summary>예약 생성·조회·취소. 규칙 위반은 예외 대신 Result로 돌려준다.</summary>
public class ReservationService(AppDbContext db, TimeProvider time)
{
    /// <summary>동시 저장 충돌 시 처음부터 다시 확인하는 최대 횟수(첫 시도 포함).</summary>
    private const int MaxAttempts = 3;

    public async Task<Result<ReservationDto>> CreateAsync(string userId, CreateReservationRequest request, CancellationToken ct)
    {
        // R1~R3, R4·R5: DB 없이 확인할 수 있는 규칙을 먼저 본다.
        var violation = ReservationTimeRules.Check(request.StartTime, request.EndTime)
            ?? ReservationScheduleRules.Check(request.Date, request.StartTime, KoreanTime.Now(time));
        if (violation is not null)
            return Result<ReservationDto>.Fail(ApiError.FromViolation(violation, StatusCodes.Status400BadRequest));

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            // 자원을 반드시 예약보다 먼저 읽는다(변경 추적 상태, ReservationVersion 포함).
            var resource = await db.Resources.SingleOrDefaultAsync(r => r.Id == request.ResourceId, ct);
            if (resource is null)
                return Fail(StatusCodes.Status404NotFound, ErrorCodes.NotFound, ErrorMessages.ResourceNotFound);

            // R6
            if (!resource.IsActive)
                return Fail(StatusCodes.Status409Conflict, ErrorCodes.ResourceInactive, ErrorMessages.ResourceInactive);

            // R7: 같은 자원·같은 날짜의 유효한 예약과 겹치는지
            var sameDay = await db.Reservations.AsNoTracking()
                .Where(r => r.ResourceId == resource.Id && r.Date == request.Date && r.CancelledAt == null)
                .ToListAsync(ct);
            var conflict = ReservationOverlap.FindConflict(sameDay, request.StartTime, request.EndTime);
            if (conflict is not null)
                return Fail(StatusCodes.Status409Conflict, ErrorCodes.ReservationOverlap, ReservationOverlap.ConflictMessage(conflict));

            var reservation = new Reservation
            {
                ResourceId = resource.Id,
                UserId = userId,
                Date = request.Date,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                Purpose = request.Purpose.Trim(),
                CreatedAt = time.GetUtcNow(),
            };
            db.Reservations.Add(reservation);

            // 버전을 바꿔 두면, 그 사이 다른 요청이 같은 자원에 예약을 저장했을 때 이 저장이 실패한다.
            resource.ReservationVersion = Guid.NewGuid();

            try
            {
                await db.SaveChangesAsync(ct); // 예약 추가 + 버전 변경이 하나의 트랜잭션으로 저장된다.
                return Result<ReservationDto>.Ok(ToDto(reservation, resource.Name));
            }
            catch (DbUpdateConcurrencyException)
            {
                // 다른 요청이 먼저 저장했다. 추적 상태를 비우고 처음부터 다시 확인한다.
                db.ChangeTracker.Clear();
            }
        }

        return Fail(StatusCodes.Status409Conflict, ErrorCodes.ConcurrentUpdate, ErrorMessages.ConcurrentUpdate);
    }

    /// <summary>오늘(한국 날짜) 이후의 내 예약. 취소한 예약도 포함하고, 날짜 → 시작 시각 순.</summary>
    public async Task<IReadOnlyList<ReservationDto>> GetMineAsync(string userId, CancellationToken ct)
    {
        var today = KoreanTime.Today(time);
        return await db.Reservations.AsNoTracking()
            .Where(r => r.UserId == userId && r.Date >= today)
            .OrderBy(r => r.Date).ThenBy(r => r.StartTime)
            .Select(r => new ReservationDto(
                r.Id, r.ResourceId, r.Resource.Name, r.Date, r.StartTime, r.EndTime, r.Purpose, r.CancelledAt != null))
            .ToListAsync(ct);
    }

    /// <summary>
    /// 관리자용 전체 예약: 그 날짜의 예약(취소 포함). resourceId가 있으면 그 자원만.
    /// 시작 시각 → 자원 이름 순이고, 예약자 이메일을 함께 돌려준다.
    /// </summary>
    public async Task<IReadOnlyList<AdminReservationDto>> GetForAdminAsync(DateOnly date, int? resourceId, CancellationToken ct)
    {
        var reservations = db.Reservations.AsNoTracking().Where(r => r.Date == date);
        if (resourceId is not null)
            reservations = reservations.Where(r => r.ResourceId == resourceId);

        return await reservations
            .Join(db.Users, r => r.UserId, u => u.Id, (r, u) => new { Reservation = r, u.Email })
            .OrderBy(x => x.Reservation.StartTime).ThenBy(x => x.Reservation.Resource.Name)
            .Select(x => new AdminReservationDto(
                x.Reservation.Id, x.Reservation.ResourceId, x.Reservation.Resource.Name, x.Reservation.Date,
                x.Reservation.StartTime, x.Reservation.EndTime, x.Reservation.Purpose,
                x.Email ?? "", x.Reservation.CancelledAt != null))
            .ToListAsync(ct);
    }

    /// <summary>R8: 본인 예약(관리자는 모든 예약)을 시작 전까지만 취소한다. 행은 지우지 않고 CancelledAt만 기록한다.</summary>
    public async Task<Result> CancelAsync(int reservationId, string userId, bool isAdmin, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null)
            return Result.Fail(new ApiError(StatusCodes.Status404NotFound, ErrorCodes.NotFound, ErrorMessages.ReservationNotFound));

        var error = ReservationCancelRules.Check(reservation, userId, isAdmin, KoreanTime.Now(time));
        if (error is not null)
            return Result.Fail(error);

        // 취소는 빈 시간을 늘리기만 하므로 자원의 ReservationVersion은 바꾸지 않는다.
        reservation.CancelledAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    internal static ReservationDto ToDto(Reservation r, string resourceName) =>
        new(r.Id, r.ResourceId, resourceName, r.Date, r.StartTime, r.EndTime, r.Purpose, r.CancelledAt is not null);

    private static Result<ReservationDto> Fail(int status, string code, string message) =>
        Result<ReservationDto>.Fail(new ApiError(status, code, message));
}
