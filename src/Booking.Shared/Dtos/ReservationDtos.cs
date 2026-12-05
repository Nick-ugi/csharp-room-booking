using System.ComponentModel.DataAnnotations;

namespace Booking.Shared.Dtos;

/// <summary>
/// POST /api/reservations 요청 본문. 화면의 예약 폼이 값을 바꿔야 하므로 record가 아닌 class로 만든다.
/// 입력 형식 검증(DataAnnotations)은 화면과 서버([ApiController])가 함께 쓴다.
/// </summary>
public sealed class CreateReservationRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "자원을 선택해 주세요.")]
    public int ResourceId { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    [Required(ErrorMessage = "사용 목적을 입력해 주세요.")]
    [StringLength(200, ErrorMessage = "사용 목적은 200자 이하로 입력해 주세요.")]
    public string Purpose { get; set; } = "";
}

/// <summary>예약 한 건 (본인 예약 조회용).</summary>
public sealed record ReservationDto(
    int Id, int ResourceId, string ResourceName, DateOnly Date,
    TimeOnly StartTime, TimeOnly EndTime, string Purpose, bool IsCancelled);

/// <summary>예약 한 건 (관리자의 전체 예약 조회용). 예약자 이메일은 이 응답에만 들어간다.</summary>
public sealed record AdminReservationDto(
    int Id, int ResourceId, string ResourceName, DateOnly Date,
    TimeOnly StartTime, TimeOnly EndTime, string Purpose, string UserEmail, bool IsCancelled);
