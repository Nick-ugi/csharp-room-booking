namespace Booking.Api.Domain;

/// <summary>
/// 한국 시간(KST) 계산. 한국은 서머타임이 없으므로 고정 오프셋 +09:00을 쓴다.
/// 서버 OS의 시간대 설정과 상관없이 같은 결과가 나온다.
/// </summary>
public static class KoreanTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(9);

    /// <summary>현재 한국 벽시계 시각 (Kind = Unspecified).</summary>
    public static DateTime Now(TimeProvider timeProvider) =>
        timeProvider.GetUtcNow().ToOffset(Offset).DateTime;

    /// <summary>오늘 한국 날짜.</summary>
    public static DateOnly Today(TimeProvider timeProvider) =>
        DateOnly.FromDateTime(Now(timeProvider));
}
