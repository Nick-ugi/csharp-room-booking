using System.Globalization;

namespace Booking.Shared;

/// <summary>사용자에게 보여주는 한국어 오류 문구.</summary>
public static class ErrorMessages
{
    public const string InvalidTimeRange = "종료 시각은 시작 시각보다 늦어야 합니다.";
    public const string Not30MinUnit = "시각은 30분 단위(정각 또는 30분)로 선택해 주세요.";
    public const string OutsideBusinessHours = "예약은 09:00~18:00 사이에서만 할 수 있습니다.";
    public const string PastTime = "이미 지난 시각은 예약할 수 없습니다.";
    public const string TooFarAhead = "예약은 오늘부터 30일 이내만 할 수 있습니다.";
    public const string ResourceInactive = "현재 예약을 받지 않는 자원입니다.";
    public const string AlreadyStarted = "이미 시작된 예약은 취소할 수 없습니다.";
    public const string AlreadyCancelled = "이미 취소된 예약입니다.";
    public const string ConcurrentUpdate = "다른 예약과 동시에 처리되었습니다. 잠시 후 다시 시도해 주세요.";
    public const string ResourceNotFound = "자원을 찾을 수 없습니다.";
    public const string ReservationNotFound = "예약을 찾을 수 없습니다.";
    public const string NotOwner = "본인 예약만 취소할 수 있습니다.";
    public const string DuplicateResourceName = "같은 이름의 자원이 이미 있습니다.";
    public const string DateRequired = "날짜를 선택해 주세요.";

    public static string Overlap(TimeOnly start, TimeOnly end) =>
        string.Create(CultureInfo.InvariantCulture, $"{start:HH:mm}~{end:HH:mm}에 이미 예약이 있습니다.");
}
