namespace Booking.Shared;

/// <summary>예약 정책 상수. 숫자를 바꿀 때는 이 파일만 고치면 된다.</summary>
public static class ReservationPolicy
{
    public const int SlotMinutes = 30;
    public static readonly TimeOnly OpenTime = new(9, 0);
    public static readonly TimeOnly CloseTime = new(18, 0);
    public const int MaxDaysAhead = 30;
}
