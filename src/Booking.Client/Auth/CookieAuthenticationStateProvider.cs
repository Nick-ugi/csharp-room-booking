using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Components.Authorization;

namespace Booking.Client.Auth;

/// <summary>
/// "지금 로그인했는가"를 Blazor에 알려 주는 클래스.
/// 로그인 쿠키는 브라우저가 관리하고 JavaScript에서 읽을 수 없으므로, API의 /api/auth/me를 호출해서 확인한다.
/// </summary>
public class CookieAuthenticationStateProvider(HttpClient http) : AuthenticationStateProvider
{
    private static readonly AuthenticationState Anonymous = new(new ClaimsPrincipal(new ClaimsIdentity()));

    /// <summary>한 번 확인한 결과를 보관해서, 화면을 옮길 때마다 API를 다시 부르지 않게 한다.</summary>
    private Task<AuthenticationState>? cached;

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => cached ??= LoadAsync();

    /// <summary>로그인 직후 호출한다. 보관한 결과를 버리고 다시 확인한 뒤 화면에 알린다.</summary>
    public void NotifyAuthenticationChanged()
    {
        cached = null;
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }

    /// <summary>로그아웃했거나 쿠키가 만료됐을 때 호출한다. 서버에 묻지 않고 바로 익명으로 바꾼다.</summary>
    public void MarkSignedOut()
    {
        cached = Task.FromResult(Anonymous);
        NotifyAuthenticationStateChanged(cached);
    }

    private async Task<AuthenticationState> LoadAsync()
    {
        try
        {
            using var response = await http.GetAsync("api/auth/me");
            if (!response.IsSuccessStatusCode)
                return Anonymous;

            var me = await response.Content.ReadFromJsonAsync<MeDto>();
            if (me is null)
                return Anonymous;

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, me.Email),
                new(ClaimTypes.Email, me.Email),
            };
            claims.AddRange(me.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

            // authenticationType을 지정해야 IsAuthenticated가 true가 된다.
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Cookie")));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException)
        {
            // 서버에 연결할 수 없으면 로그아웃 상태로 본다. 로그인 화면에서 연결 오류 문구가 보인다.
            return Anonymous;
        }
    }
}
