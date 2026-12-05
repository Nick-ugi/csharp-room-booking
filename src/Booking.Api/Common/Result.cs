using System.Diagnostics.CodeAnalysis;

namespace Booking.Api.Common;

/// <summary>
/// 성공(값) 또는 실패(ApiError)를 담는 결과. 예상할 수 있는 실패는 예외 대신 이 값으로 돌려준다.
/// </summary>
public sealed class Result<T>
{
    private Result(T? value, ApiError? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }
    public ApiError? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess => Error is null;

    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(ApiError error) => new(default, error);
}

/// <summary>돌려줄 값이 없는 결과.</summary>
public sealed class Result
{
    private Result(ApiError? error) => Error = error;

    public ApiError? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static Result Ok() => new(null);
    public static Result Fail(ApiError error) => new(error);
}
