using Booking.Api.Auth;
using Booking.Api.Data;
using Booking.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// DB: SQL Server. 연결 문자열은 user-secrets(개발) 또는 환경 변수(배포)에서 읽는다.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("Default"),
        sql => sql.EnableRetryOnFailure()));

// 현재 시각은 TimeProvider로 받는다. 테스트에서는 FakeTimeProvider로 바꿀 수 있다.
builder.Services.AddSingleton(TimeProvider.System);

// 인증: Identity + 쿠키 (공식 "standalone Blazor WebAssembly + Identity" 예제 방식)
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.SameSite = SameSiteMode.Lax;
    // API이므로 로그인 페이지로 리다이렉트하지 않고 상태 코드만 돌려준다.
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
builder.Services.AddIdentityCore<IdentityUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddApiEndpoints()
    .AddErrorDescriber<KoreanIdentityErrorDescriber>();

// 오류 응답을 ProblemDetails 형식으로 통일한다.
builder.Services.AddProblemDetails();

// 개발 중에는 Client와 Api의 포트가 달라서 CORS가 필요하다. (배포 시에는 같은 주소라 필요 없음)
if (builder.Environment.IsDevelopment())
{
    var clientOrigin = builder.Configuration["Cors:ClientOrigin"]
        ?? throw new InvalidOperationException("Cors:ClientOrigin 설정이 필요합니다.");
    builder.Services.AddCors(options => options.AddPolicy("DevClient", policy => policy
        .WithOrigins(clientOrigin)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));
}

builder.Services.AddScoped<ReservationService>();
builder.Services.AddScoped<ResourceService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

await SeedData.InitializeAsync(app.Services);

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseCors("DevClient");
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapAuthEndpoints();

app.Run();
