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

    internal static ReservationDto ToDto(Reservation r, string resourceName) =>
        new(r.Id, r.ResourceId, resourceName, r.Date, r.StartTime, r.EndTime, r.Purpose, r.CancelledAt is not null);

    private static Result<ReservationDto> Fail(int status, string code, string message) =>
        Result<ReservationDto>.Fail(new ApiError(status, code, message));
}
