using System.Globalization;
using Booking.Api.Data;
using Booking.Api.Domain;

namespace Booking.Api.Tests.Unit;

public class ReservationOverlapTests
{
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    private static Reservation R(string start, string end, bool cancelled = false) => new()
    {
        Id = 1, ResourceId = 1, UserId = "u1", Date = new DateOnly(2026, 12, 10),
        StartTime = T(start), EndTime = T(end), Purpose = "회의",
        CreatedAt = DateTimeOffset.UnixEpoch, CancelledAt = cancelled ? DateTimeOffset.UnixEpoch : null,
    };

    [Theory]
    [InlineData("10:00", "11:00")] // 같음
    [InlineData("09:30", "10:30")] // 앞쪽 걸침
    [InlineData("10:30", "11:30")] // 뒤쪽 걸침
    [InlineData("09:00", "12:00")] // 감쌈
    [InlineData("10:00", "10:30")] // 안에 포함
    public void FindConflict_Overlapping_ReturnsExisting(string start, string end)
    {
        var existing = R("10:00", "11:00");
        Assert.Same(existing, ReservationOverlap.FindConflict([existing], T(start), T(end)));
    }

    [Theory]
    [InlineData("11:00", "12:00")]
    [InlineData("09:00", "10:00")]
    public void FindConflict_Adjacent_ReturnsNull(string start, string end)
        => Assert.Null(ReservationOverlap.FindConflict([R("10:00", "11:00")], T(start), T(end)));

    [Fact]
    public void FindConflict_CancelledReservation_IsIgnored()
        => Assert.Null(ReservationOverlap.FindConflict([R("10:00", "11:00", cancelled: true)], T("10:00"), T("11:00")));

    [Fact]
    public void FindConflict_NoReservations_ReturnsNull()
        => Assert.Null(ReservationOverlap.FindConflict([], T("10:00"), T("11:00")));

    [Fact]
    public void ConflictMessage_ShowsExistingRange()
        => Assert.Equal("10:00~11:00에 이미 예약이 있습니다.", ReservationOverlap.ConflictMessage(R("10:00", "11:00")));
}
