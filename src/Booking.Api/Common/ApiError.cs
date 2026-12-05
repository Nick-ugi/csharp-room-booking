using Booking.Shared;

namespace Booking.Api.Common;

/// <summary>예상할 수 있는 실패 하나. Controller가 ProblemDetails 응답으로 바꾼다.</summary>
public sealed record ApiError(int Status, string Code, string Message)
{
    public static ApiError FromViolation(RuleViolation violation, int status) =>
        new(status, violation.Code, violation.Message);
}
