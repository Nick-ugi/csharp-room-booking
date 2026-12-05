using Booking.Api.Data;
using Booking.Api.Domain;
using Booking.Shared;

namespace Booking.Api.Tests.Unit;

public class ReservationCancelRulesTests
{
    // 기준: "owner"의 2026-12-10 10:00~11:00 예약, 현재 2026-12-10 09:00 (KST)
    private static readonly DateTime BeforeStart = new(2026, 12, 10, 9, 0, 0);

    private static Reservation NewReservation(DateTimeOffset? cancelledAt = null) => new()
    {
        Id = 1,
        ResourceId = 1,
        UserId = "owner",
        Date = new DateOnly(2026, 12, 10),
        StartTime = new TimeOnly(10, 0),
        EndTime = new TimeOnly(11, 0),
        Purpose = "회의",
        CancelledAt = cancelledAt,
    };

    [Fact]
    public void Owner_BeforeStart_Allowed()
        => Assert.Null(ReservationCancelRules.Check(NewReservation(), "owner", isAdmin: false, BeforeStart));

    [Fact]
    public void OtherUser_Forbidden()
    {
        var error = ReservationCancelRules.Check(NewReservation(), "other", isAdmin: false, BeforeStart);

        Assert.NotNull(error);
        Assert.Equal(403, error.Status);
        Assert.Equal(ErrorCodes.Forbidden, error.Code);
    }

    [Fact]
    public void Admin_OtherUsersReservation_Allowed()
        => Assert.Null(ReservationCancelRules.Check(NewReservation(), "admin", isAdmin: true, BeforeStart));

    [Fact]
    public void Admin_AlreadyCancelled_Conflict()
    {
        var cancelled = NewReservation(cancelledAt: new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero));

        var error = ReservationCancelRules.Check(cancelled, "admin", isAdmin: true, BeforeStart);

        Assert.NotNull(error);
        Assert.Equal(409, error.Status);
        Assert.Equal(ErrorCodes.AlreadyCancelled, error.Code);
    }

    [Theory]
    [InlineData(10, 0)]
    [InlineData(10, 30)]
    public void Admin_AtOrAfterStart_AlreadyStarted(int hour, int minute)
    {
        var now = new DateTime(2026, 12, 10, hour, minute, 0);

        var error = ReservationCancelRules.Check(NewReservation(), "admin", isAdmin: true, now);

        Assert.NotNull(error);
        Assert.Equal(409, error.Status);
        Assert.Equal(ErrorCodes.AlreadyStarted, error.Code);
    }

    [Fact]
    public void OtherUser_CancelledReservation_ForbiddenFirst()
    {
        var cancelled = NewReservation(cancelledAt: new DateTimeOffset(2026, 12, 9, 0, 0, 0, TimeSpan.Zero));

        var error = ReservationCancelRules.Check(cancelled, "other", isAdmin: false, BeforeStart);

        Assert.NotNull(error);
        Assert.Equal(403, error.Status);
        Assert.Equal(ErrorCodes.Forbidden, error.Code);
    }
}
