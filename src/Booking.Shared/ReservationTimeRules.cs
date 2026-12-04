namespace Booking.Shared;

/// <summary>
/// 시각만으로 판단할 수 있는 규칙(R1~R3). 화면(즉시 안내)과 서버(최종 검증)가 같은 코드를 쓴다.
/// </summary>
public static class ReservationTimeRules
{
    /// <summary>R1 → R2 → R3 순서로 확인하고, 처음 어긋난 규칙 하나를 돌려준다. 모두 통과하면 null.</summary>
    public static RuleViolation? Check(TimeOnly start, TimeOnly end)
    {
        // R1: 종료가 시작보다 늦어야 한다.
        if (start >= end)
            return new(ErrorCodes.InvalidTimeRange, ErrorMessages.InvalidTimeRange);

        // R2: 30분 단위 (초 이하 단위는 0)
        if (!IsOnSlotBoundary(start) || !IsOnSlotBoundary(end))
            return new(ErrorCodes.Not30MinUnit, ErrorMessages.Not30MinUnit);

        // R3: 운영 시간 안
        if (start < ReservationPolicy.OpenTime || end > ReservationPolicy.CloseTime)
            return new(ErrorCodes.OutsideBusinessHours, ErrorMessages.OutsideBusinessHours);

        return null;
    }

    private static bool IsOnSlotBoundary(TimeOnly time) =>
        time.Ticks % TimeSpan.TicksPerMinute == 0 && time.Minute % ReservationPolicy.SlotMinutes == 0;
}
