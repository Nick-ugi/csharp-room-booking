using Booking.Api.Common;
using Booking.Api.Data;
using Booking.Shared;

namespace Booking.Api.Domain;

/// <summary>R8: 예약 취소 조건. DB와 상관없는 순수 함수다.</summary>
public static class ReservationCancelRules
{
    /// <summary>
    /// 권한 → 이미 취소 → 이미 시작 순서로 확인하고, 처음 어긋난 조건 하나를 돌려준다. 모두 통과하면 null.
    /// 관리자 예외는 "본인 예약" 조건 하나뿐이다.
    /// </summary>
    public static ApiError? Check(Reservation reservation, string userId, bool isAdmin, DateTime nowKst)
    {
        if (reservation.UserId != userId && !isAdmin)
            return new(StatusCodes.Status403Forbidden, ErrorCodes.Forbidden, ErrorMessages.NotOwner);

        if (reservation.CancelledAt is not null)
            return new(StatusCodes.Status409Conflict, ErrorCodes.AlreadyCancelled, ErrorMessages.AlreadyCancelled);

        if (reservation.Date.ToDateTime(reservation.StartTime) <= nowKst)
            return new(StatusCodes.Status409Conflict, ErrorCodes.AlreadyStarted, ErrorMessages.AlreadyStarted);

        return null;
    }
}
