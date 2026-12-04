using Booking.Api.Data;
using Booking.Shared;

namespace Booking.Api.Domain;

/// <summary>겹침 판정(R7). DB와 상관없는 순수 함수라서 단위 테스트로 확인한다.</summary>
public static class ReservationOverlap
{
    /// <summary>
    /// 같은 자원·같은 날짜의 예약 목록에서, 취소되지 않았고 새 시간대와 겹치는 첫 예약을 돌려준다.
    /// 겹침 조건: 기존.시작 &lt; 새.종료 그리고 새.시작 &lt; 기존.종료 (끝과 시작이 같으면 겹치지 않음)
    /// </summary>
    public static Reservation? FindConflict(IEnumerable<Reservation> sameDay, TimeOnly start, TimeOnly end) =>
        sameDay.FirstOrDefault(e => e.CancelledAt is null && e.StartTime < end && start < e.EndTime);

    public static string ConflictMessage(Reservation conflict) =>
        ErrorMessages.Overlap(conflict.StartTime, conflict.EndTime);
}
