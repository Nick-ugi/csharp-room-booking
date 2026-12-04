using System.Globalization;
using Booking.Shared;

namespace Booking.Api.Tests.Unit;

public class ReservationTimeRulesTests
{
    private static TimeOnly T(string s) => TimeOnly.Parse(s, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("09:00", "09:30")]
    [InlineData("17:30", "18:00")]
    [InlineData("09:00", "18:00")]
    public void Check_ValidRange_ReturnsNull(string start, string end)
        => Assert.Null(ReservationTimeRules.Check(T(start), T(end)));

    [Theory]
    [InlineData("10:00", "10:00", ErrorCodes.InvalidTimeRange)]
    [InlineData("11:00", "10:00", ErrorCodes.InvalidTimeRange)]
    [InlineData("10:15", "11:00", ErrorCodes.Not30MinUnit)]
    [InlineData("10:00", "10:45", ErrorCodes.Not30MinUnit)]
    [InlineData("10:00:30", "11:00", ErrorCodes.Not30MinUnit)]
    [InlineData("08:30", "09:30", ErrorCodes.OutsideBusinessHours)]
    [InlineData("17:30", "18:30", ErrorCodes.OutsideBusinessHours)]
    public void Check_InvalidRange_ReturnsFirstViolation(string start, string end, string expectedCode)
    {
        var violation = ReservationTimeRules.Check(T(start), T(end));
        Assert.NotNull(violation);
        Assert.Equal(expectedCode, violation.Code);
    }

    [Fact]
    public void Check_OutsideHours_UsesKoreanMessage()
        => Assert.Equal("예약은 09:00~18:00 사이에서만 할 수 있습니다.",
            ReservationTimeRules.Check(T("08:30"), T("09:30"))!.Message);
}
