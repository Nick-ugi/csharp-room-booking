using Booking.Shared;
using Booking.Shared.Dtos;

namespace Booking.Api.Tests.Unit;

public class ScheduleSlotsTests
{
    [Fact]
    public void Build_NoItems_Returns18FreeSlots()
    {
        var slots = ScheduleSlots.Build([]);
        Assert.Equal(18, slots.Count);
        Assert.Equal(new TimeOnly(9, 0), slots[0].Start);
        Assert.Equal(new TimeOnly(9, 30), slots[0].End);
        Assert.Equal(new TimeOnly(17, 30), slots[^1].Start);
        Assert.Equal(new TimeOnly(18, 0), slots[^1].End);
        Assert.All(slots, s => Assert.Equal(SlotState.Free, s.State));
    }

    [Fact]
    public void Build_MarksTakenAndMine()
    {
        var slots = ScheduleSlots.Build([
            new ScheduleItemDto(new(10, 0), new(11, 0), IsMine: false, ReservationId: null),
            new ScheduleItemDto(new(13, 0), new(13, 30), IsMine: true, ReservationId: 42),
        ]);
        SlotView At(int h, int m) => slots.Single(s => s.Start == new TimeOnly(h, m));
        Assert.Equal(SlotState.Taken, At(10, 0).State);
        Assert.Equal(SlotState.Taken, At(10, 30).State);
        Assert.Equal(SlotState.Free, At(11, 0).State);
        Assert.Equal(SlotState.Mine, At(13, 0).State);
        Assert.Equal(42, At(13, 0).ReservationId);
        Assert.Equal(SlotState.Free, At(13, 30).State);
    }
}
