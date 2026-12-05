using Booking.Client;
using Booking.Client.Auth;
using Booking.Client.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// API 주소. 개발 중에는 wwwroot/appsettings.Development.json의 값을 쓰고,
// 비어 있으면 Client와 같은 주소를 쓴다.
var apiBaseAddress = builder.Configuration["ApiBaseAddress"];
if (string.IsNullOrWhiteSpace(apiBaseAddress))
    apiBaseAddress = builder.HostEnvironment.BaseAddress;

// "Api"라는 이름의 HttpClient: 모든 요청에 CookieHandler를 거쳐 로그인 쿠키를 함께 보낸다.
builder.Services.AddTransient<CookieHandler>();
builder.Services.AddHttpClient("Api", client => client.BaseAddress = new Uri(apiBaseAddress))
    .AddHttpMessageHandler<CookieHandler>();
builder.Services.AddScoped(sp => sp.GetRequiredService<IHttpClientFactory>().CreateClient("Api"));

// 로그인 상태: [Authorize], <AuthorizeView>가 CookieAuthenticationStateProvider에게 묻는다.
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<CookieAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<CookieAuthenticationStateProvider>());

builder.Services.AddScoped<ApiClient>();

await builder.Build().RunAsync();
