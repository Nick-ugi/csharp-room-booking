namespace Booking.Shared;

/// <summary>오류 응답(ProblemDetails)의 확장 필드 <c>code</c>에 들어가는 값.</summary>
public static class ErrorCodes
{
    public const string InvalidTimeRange = "INVALID_TIME_RANGE";
    public const string Not30MinUnit = "NOT_30_MIN_UNIT";
    public const string OutsideBusinessHours = "OUTSIDE_BUSINESS_HOURS";
    public const string PastTime = "PAST_TIME";
    public const string TooFarAhead = "TOO_FAR_AHEAD";
    public const string ResourceInactive = "RESOURCE_INACTIVE";
    public const string ReservationOverlap = "RESERVATION_OVERLAP";
    public const string AlreadyStarted = "ALREADY_STARTED";
    public const string AlreadyCancelled = "ALREADY_CANCELLED";
    public const string ConcurrentUpdate = "CONCURRENT_UPDATE";
    public const string NotFound = "NOT_FOUND";
    public const string Forbidden = "FORBIDDEN";
    public const string DuplicateResourceName = "DUPLICATE_RESOURCE_NAME";
}
