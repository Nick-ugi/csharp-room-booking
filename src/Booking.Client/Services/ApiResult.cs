using System.Diagnostics.CodeAnalysis;

namespace Booking.Client.Services;

/// <summary>
/// 화면에 보여줄 오류 정보. 서버의 ProblemDetails에서 만든다.
/// Status 0은 서버에 연결하지 못했다는 뜻이다.
/// </summary>
public sealed record ApiErrorInfo(int Status, string? Code, string Message, IReadOnlyDictionary<string, string[]>? FieldErrors);

/// <summary>API 호출 결과: 성공(값) 또는 실패(ApiErrorInfo).</summary>
public sealed class ApiResult<T>
{
    private ApiResult(T? value, ApiErrorInfo? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }
    public ApiErrorInfo? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess => Error is null;

    public static ApiResult<T> Ok(T value) => new(value, null);
    public static ApiResult<T> Fail(ApiErrorInfo error) => new(default, error);
}

/// <summary>돌려받을 값이 없는 API 호출 결과.</summary>
public sealed class ApiResult
{
    private ApiResult(ApiErrorInfo? error) => Error = error;

    public ApiErrorInfo? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static ApiResult Ok() => new(null);
    public static ApiResult Fail(ApiErrorInfo error) => new(error);
}
