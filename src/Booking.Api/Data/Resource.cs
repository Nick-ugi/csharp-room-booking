using System.ComponentModel.DataAnnotations;
using Booking.Shared;
using Booking.Shared.Dtos;

namespace Booking.Api.Data;

/// <summary>예약할 수 있는 자원(회의실 또는 장비).</summary>
public class Resource
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public ResourceType Type { get; set; }

    /// <summary>수용 인원. 회의실만 값이 있다.</summary>
    public int? Capacity { get; set; }

    public string? Location { get; set; }

    /// <summary>false이면 새 예약을 받지 않는다.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// 동시 예약을 막는 버전 값(낙관적 동시성 토큰).
    /// 예약을 생성할 때마다 새 Guid로 바꾼다. 다른 요청이 먼저 바꿨다면 저장이 실패한다.
    /// </summary>
    [ConcurrencyCheck]
    public Guid ReservationVersion { get; set; }

    public ResourceDto ToDto() => new(Id, Name, Type, Capacity, Location, IsActive);
}
