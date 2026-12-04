namespace Booking.Api.Data;

/// <summary>자원 예약 한 건. 취소해도 행을 지우지 않고 CancelledAt만 기록한다.</summary>
public class Reservation
{
    public int Id { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;

    /// <summary>예약한 사용자(Identity 사용자 Id).</summary>
    public string UserId { get; set; } = "";

    /// <summary>예약 날짜(한국 날짜).</summary>
    public DateOnly Date { get; set; }

    /// <summary>시작·종료 시각(한국 벽시계 시각). 종료 시각은 범위에 포함하지 않는다.</summary>
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    public string Purpose { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>null이면 유효한 예약.</summary>
    public DateTimeOffset? CancelledAt { get; set; }
}
