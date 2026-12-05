using System.ComponentModel.DataAnnotations;

namespace Booking.Shared.Dtos;

/// <summary>자원 정보.</summary>
public sealed record ResourceDto(int Id, string Name, ResourceType Type, int? Capacity, string? Location, bool IsActive);

/// <summary>하루 시간표의 예약 한 건. 다른 사람의 예약은 예약자 정보 없이 시간만 보인다.</summary>
public sealed record ScheduleItemDto(TimeOnly StartTime, TimeOnly EndTime, bool IsMine, int? ReservationId);

/// <summary>GET /api/resources/{id}/schedule 응답.</summary>
public sealed record ResourceScheduleDto(ResourceDto Resource, DateOnly Date, IReadOnlyList<ScheduleItemDto> Items);

/// <summary>
/// POST /api/resources, PUT /api/resources/{id} 요청 본문(관리자).
/// 화면의 자원 폼이 값을 바꿔야 하므로 record가 아닌 class로 만든다.
/// 검증 규칙은 화면(DataAnnotationsValidator)과 서버([ApiController])가 함께 쓴다.
/// </summary>
public sealed class ResourceRequest : IValidatableObject
{
    public const int MinCapacity = 1;
    public const int MaxCapacity = 100;

    [Required(ErrorMessage = "이름을 입력해 주세요.")]
    [StringLength(100, ErrorMessage = "이름은 100자 이하로 입력해 주세요.")]
    public string Name { get; set; } = "";

    [EnumDataType(typeof(ResourceType), ErrorMessage = "종류를 선택해 주세요.")]
    public ResourceType Type { get; set; }

    public int? Capacity { get; set; }

    [StringLength(100, ErrorMessage = "위치는 100자 이하로 입력해 주세요.")]
    public string? Location { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>수용 인원은 종류에 따라 다르다: 회의실은 1~100명 필수, 장비는 비워 둔다.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Type == ResourceType.MeetingRoom && Capacity is not (>= MinCapacity and <= MaxCapacity))
            yield return new ValidationResult("회의실은 수용 인원을 1~100명으로 입력해 주세요.", [nameof(Capacity)]);

        if (Type == ResourceType.Equipment && Capacity is not null)
            yield return new ValidationResult("장비는 수용 인원을 비워 두세요.", [nameof(Capacity)]);
    }
}
