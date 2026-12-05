namespace Booking.Shared.Dtos;

/// <summary>자원 정보.</summary>
public sealed record ResourceDto(int Id, string Name, ResourceType Type, int? Capacity, string? Location, bool IsActive);

/// <summary>하루 시간표의 예약 한 건. 다른 사람의 예약은 예약자 정보 없이 시간만 보인다.</summary>
public sealed record ScheduleItemDto(TimeOnly StartTime, TimeOnly EndTime, bool IsMine, int? ReservationId);

/// <summary>GET /api/resources/{id}/schedule 응답.</summary>
public sealed record ResourceScheduleDto(ResourceDto Resource, DateOnly Date, IReadOnlyList<ScheduleItemDto> Items);
