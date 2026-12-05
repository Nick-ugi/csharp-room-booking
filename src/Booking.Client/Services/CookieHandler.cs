using Microsoft.AspNetCore.Components.WebAssembly.Http;

namespace Booking.Client.Services;

/// <summary>
/// API로 가는 모든 요청에 브라우저 쿠키(로그인 쿠키)를 함께 보내게 한다.
/// Client와 API의 주소(포트)가 다르면 브라우저는 기본적으로 쿠키를 보내지 않기 때문에 필요하다.
/// </summary>
public class CookieHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.SetBrowserRequestCredentials(BrowserRequestCredentials.Include);

        // 로그인이 필요할 때 API가 로그인 페이지로 리디렉트하지 않고 401을 돌려주도록 알리는 관례적인 헤더.
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");

        return base.SendAsync(request, cancellationToken);
    }
}
