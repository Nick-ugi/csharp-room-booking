using System.Globalization;
using Booking.Api.Domain;
using Booking.Shared;
using Microsoft.Extensions.Time.Testing;

namespace Booking.Api.Tests.Unit;

public class ReservationScheduleRulesTests
{
    // 2026-12-10 08:00 UTC == 2026-12-10 17:00 KST
    private static readonly DateTime NowKst =
        KoreanTime.Now(new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero)));

    private static DateOnly D(string s) => DateOnly.Parse(s, CultureInfo.InvariantCulture);
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    [Fact]
    public void KoreanTime_Now_ConvertsUtcToKst()
        => Assert.Equal(new DateTime(2026, 12, 10, 17, 0, 0), NowKst);

    [Fact]
    public void KoreanTime_Now_CrossesMidnight()
    {
        var tp = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 16, 0, 0, TimeSpan.Zero));
        Assert.Equal(new DateTime(2026, 12, 11, 1, 0, 0), KoreanTime.Now(tp));
        Assert.Equal(new DateOnly(2026, 12, 11), KoreanTime.Today(tp));
    }

    [Theory]
    [InlineData("2026-12-10", "17:30")]
    [InlineData("2026-12-11", "09:00")]
    [InlineData("2027-01-09", "09:00")] // 오늘 + 30일
    public void Check_Allowed_ReturnsNull(string date, string start)
        => Assert.Null(ReservationScheduleRules.Check(D(date), T(start), NowKst));

    [Theory]
    [InlineData("2026-12-10", "16:30", ErrorCodes.PastTime)]
    [InlineData("2026-12-10", "17:00", ErrorCodes.PastTime)] // 지금과 같은 시각도 불가
    [InlineData("2026-12-09", "10:00", ErrorCodes.PastTime)]
    [InlineData("2027-01-10", "09:00", ErrorCodes.TooFarAhead)] // 오늘 + 31일
    public void Check_Rejected_ReturnsCode(string date, string start, string expectedCode)
        => Assert.Equal(expectedCode, ReservationScheduleRules.Check(D(date), T(start), NowKst)!.Code);
}
