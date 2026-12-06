using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Booking.Client.Auth;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Components;

namespace Booking.Client.Services;

/// <summary>
/// API 호출을 한곳에 모은 클래스. 화면은 HttpClient를 직접 쓰지 않고 이 클래스의 메서드를 부른다.
/// 성공이면 값을, 실패면 화면에 보여줄 한국어 오류(ApiErrorInfo)를 돌려준다.
/// </summary>
public class ApiClient(HttpClient http, CookieAuthenticationStateProvider auth, NavigationManager nav)
{
    private const string AuthPathPrefix = "api/auth/";
    private const string NetworkErrorMessage = "서버에 연결할 수 없습니다. 잠시 후 다시 시도해 주세요.";
    private const string ServerErrorMessage = "잠시 후 다시 시도해 주세요.";
    private const string InvalidInputMessage = "입력한 내용을 확인해 주세요.";

    // ---- 인증 ----

    /// <summary>로그인. useCookies=true면 API가 토큰 대신 로그인 쿠키를 발급한다.</summary>
    public Task<ApiResult> LoginAsync(CredentialsRequest request) =>
        SendAsync("api/auth/login?useCookies=true", path => http.PostAsJsonAsync(path, request));

    public Task<ApiResult> RegisterAsync(CredentialsRequest request) =>
        SendAsync("api/auth/register", path => http.PostAsJsonAsync(path, request));

    /// <summary>로그아웃. API가 빈 JSON 본문({})을 요구한다.</summary>
    public Task<ApiResult> LogoutAsync() =>
        SendAsync("api/auth/logout", path => http.PostAsJsonAsync(path, new { }));

    // ---- 자원 ----

    /// <summary>
    /// 자원 목록. type이 null이면 전체. includeInactive는 관리자에게만 적용된다
    /// (일반 사용자에게는 서버가 항상 활성 자원만 돌려준다).
    /// </summary>
    public Task<ApiResult<List<ResourceDto>>> GetResourcesAsync(ResourceType? type, bool includeInactive = false)
    {
        var query = new List<string>();
        if (type is not null)
            query.Add(string.Create(CultureInfo.InvariantCulture, $"type={(int)type}"));
        if (includeInactive)
            query.Add("includeInactive=true");

        var path = query.Count == 0 ? "api/resources" : "api/resources?" + string.Join("&", query);
        return SendAsync<List<ResourceDto>>(path, http.GetAsync);
    }

    /// <summary>자원 추가(관리자).</summary>
    public Task<ApiResult<ResourceDto>> CreateResourceAsync(ResourceRequest request) =>
        SendAsync<ResourceDto>("api/resources", path => http.PostAsJsonAsync(path, request));

    /// <summary>자원 수정과 활성/비활성 전환(관리자).</summary>
    public Task<ApiResult<ResourceDto>> UpdateResourceAsync(int id, ResourceRequest request) =>
        SendAsync<ResourceDto>(string.Create(CultureInfo.InvariantCulture, $"api/resources/{id}"), path => http.PutAsJsonAsync(path, request));

    /// <summary>자원의 하루 시간표.</summary>
    public Task<ApiResult<ResourceScheduleDto>> GetScheduleAsync(int resourceId, DateOnly date) =>
        SendAsync<ResourceScheduleDto>(
            string.Create(CultureInfo.InvariantCulture, $"api/resources/{resourceId}/schedule?date={date:yyyy-MM-dd}"),
            http.GetAsync);

    /// <summary>자원 한 건(비활성 자원도 돌려준다).</summary>
    public Task<ApiResult<ResourceDto>> GetResourceAsync(int id) =>
        SendAsync<ResourceDto>(string.Create(CultureInfo.InvariantCulture, $"api/resources/{id}"), http.GetAsync);

    // ---- 예약 ----

    public Task<ApiResult<ReservationDto>> CreateReservationAsync(CreateReservationRequest request) =>
        SendAsync<ReservationDto>("api/reservations", path => http.PostAsJsonAsync(path, request));

    /// <summary>오늘 이후의 내 예약(취소 포함).</summary>
    public Task<ApiResult<List<ReservationDto>>> GetMyReservationsAsync() =>
        SendAsync<List<ReservationDto>>("api/reservations/mine", http.GetAsync);

    /// <summary>관리자용 전체 예약: 그 날짜의 예약(취소 포함, 예약자 이메일 포함). resourceId가 null이면 모든 자원.</summary>
    public Task<ApiResult<List<AdminReservationDto>>> GetAdminReservationsAsync(DateOnly date, int? resourceId) =>
        SendAsync<List<AdminReservationDto>>(
            resourceId is null
                ? string.Create(CultureInfo.InvariantCulture, $"api/admin/reservations?date={date:yyyy-MM-dd}")
                : string.Create(CultureInfo.InvariantCulture, $"api/admin/reservations?date={date:yyyy-MM-dd}&resourceId={resourceId}"),
            http.GetAsync);

    public Task<ApiResult> CancelReservationAsync(int id) =>
        SendAsync(string.Create(CultureInfo.InvariantCulture, $"api/reservations/{id}/cancel"), path => http.PostAsync(path, null));

    // ---- 공통 처리 ----

    /// <summary>값을 돌려받는 요청.</summary>
    private async Task<ApiResult<T>> SendAsync<T>(string path, Func<string, Task<HttpResponseMessage>> send)
    {
        try
        {
            using var response = await send(path);
            if (!response.IsSuccessStatusCode)
                return ApiResult<T>.Fail(await ReadErrorAsync(path, response));

            var value = await response.Content.ReadFromJsonAsync<T>();
            return value is null
                ? ApiResult<T>.Fail(new ApiErrorInfo((int)response.StatusCode, null, ServerErrorMessage, null))
                : ApiResult<T>.Ok(value);
        }
        catch (HttpRequestException)
        {
            return ApiResult<T>.Fail(new ApiErrorInfo(0, null, NetworkErrorMessage, null));
        }
    }

    /// <summary>값을 돌려받지 않는 요청(본문을 읽지 않는다).</summary>
    private async Task<ApiResult> SendAsync(string path, Func<string, Task<HttpResponseMessage>> send)
    {
        try
        {
            using var response = await send(path);
            return response.IsSuccessStatusCode
                ? ApiResult.Ok()
                : ApiResult.Fail(await ReadErrorAsync(path, response));
        }
        catch (HttpRequestException)
        {
            return ApiResult.Fail(new ApiErrorInfo(0, null, NetworkErrorMessage, null));
        }
    }

    /// <summary>실패 응답의 ProblemDetails 본문을 화면용 오류로 바꾼다.</summary>
    private async Task<ApiErrorInfo> ReadErrorAsync(string path, HttpResponseMessage response)
    {
        var status = (int)response.StatusCode;

        // 로그인 쿠키가 없거나 만료됐다. 로그인·회원가입 요청 자체의 401(비밀번호 틀림 등)은 화면이 직접 처리한다.
        if (response.StatusCode == HttpStatusCode.Unauthorized && !path.StartsWith(AuthPathPrefix, StringComparison.Ordinal))
        {
            auth.MarkSignedOut();
            nav.NavigateTo("/login");
        }

        if (status >= 500)
            return new ApiErrorInfo(status, null, ServerErrorMessage, null);

        ProblemBody? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<ProblemBody>();
        }
        catch (JsonException)
        {
            // 본문이 없거나 JSON이 아니면 기본 문구를 쓴다.
        }

        var fieldErrors = problem?.Errors is { Count: > 0 } errors ? errors : null;
        var message = problem?.Detail ?? (fieldErrors is not null ? InvalidInputMessage : ServerErrorMessage);
        return new ApiErrorInfo(status, problem?.Code, message, fieldErrors);
    }

    /// <summary>ProblemDetails 중 화면에 필요한 필드만 읽는다.</summary>
    private sealed record ProblemBody(string? Detail, string? Code, Dictionary<string, string[]>? Errors);
}
