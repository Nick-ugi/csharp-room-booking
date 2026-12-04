namespace Booking.Shared;

/// <summary>예약 규칙 위반 하나. Code는 <see cref="ErrorCodes"/>, Message는 <see cref="ErrorMessages"/>의 값.</summary>
public sealed record RuleViolation(string Code, string Message);
