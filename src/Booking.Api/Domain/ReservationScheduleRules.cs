using Booking.Shared;

namespace Booking.Api.Domain;

/// <summary>현재 시각이 필요한 규칙(R4·R5). 서버에서만 확인한다.</summary>
public static class ReservationScheduleRules
{
    /// <summary>R4 → R5 순서로 확인하고, 처음 어긋난 규칙 하나를 돌려준다. 모두 통과하면 null.</summary>
    public static RuleViolation? Check(DateOnly date, TimeOnly start, DateTime nowKst)
    {
        // R4: 시작 시각이 현재보다 뒤여야 한다.
        if (date.ToDateTime(start) <= nowKst)
            return new(ErrorCodes.PastTime, ErrorMessages.PastTime);

        // R5: 오늘부터 30일 이내
        if (date > DateOnly.FromDateTime(nowKst).AddDays(ReservationPolicy.MaxDaysAhead))
            return new(ErrorCodes.TooFarAhead, ErrorMessages.TooFarAhead);

        return null;
    }
}
