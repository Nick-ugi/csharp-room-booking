using Booking.Shared.Dtos;

namespace Booking.Shared;

/// <summary>시간표 한 칸의 상태: 비어 있음 / 다른 사람이 예약함 / 내가 예약함.</summary>
public enum SlotState
{
    Free,
    Taken,
    Mine,
}

/// <summary>시간표 한 칸(30분). 내 예약이면 ReservationId가 있다.</summary>
public sealed record SlotView(TimeOnly Start, TimeOnly End, SlotState State, int? ReservationId);

/// <summary>하루 시간표를 30분 칸으로 나눈다(09:00~18:00 → 18칸).</summary>
public static class ScheduleSlots
{
    public static IReadOnlyList<SlotView> Build(IReadOnlyList<ScheduleItemDto> items)
    {
        var slots = new List<SlotView>();
        for (var start = ReservationPolicy.OpenTime; start < ReservationPolicy.CloseTime; start = start.AddMinutes(ReservationPolicy.SlotMinutes))
        {
            // 칸의 시작 시각이 예약 범위 [StartTime, EndTime) 안에 있으면 그 예약이 차지한 칸이다.
            var item = items.FirstOrDefault(i => i.StartTime <= start && start < i.EndTime);
            var state = item is null ? SlotState.Free
                : item.IsMine ? SlotState.Mine
                : SlotState.Taken;

            slots.Add(new SlotView(start, start.AddMinutes(ReservationPolicy.SlotMinutes), state, item?.IsMine == true ? item.ReservationId : null));
        }
        return slots;
    }
}
