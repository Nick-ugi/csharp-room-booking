using System.Net.Http.Json;
using System.Text.Json;
using Booking.Api.Data;
using Booking.Api.Domain;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Booking.Api.Tests.Integration;

/// <summary>통합 테스트 공통 도우미: 클라이언트(로그인 세션), 테스트 자원, DB 조회.</summary>
public abstract class IntegrationTestBase(BookingApiFactory factory)
{
    protected BookingApiFactory Factory { get; } = factory;

    /// <summary>새 클라이언트 = 새 로그인 세션. 쿠키를 유지하고, HTTPS 주소를 써서 리다이렉트를 피한다.</summary>
    protected HttpClient CreateClient() =>
        Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    protected static string NewEmail() => $"user-{Guid.NewGuid():N}@test.local";

    /// <summary>새 사용자로 가입하고 로그인한 클라이언트를 돌려준다.</summary>
    protected async Task<HttpClient> RegisterAndLoginAsync(string? email = null)
    {
        email ??= NewEmail();
        var client = CreateClient();

        var register = await client.PostAsJsonAsync("api/auth/register", new { email, password = BookingApiFactory.Password });
        Assert.True(register.IsSuccessStatusCode, $"가입 실패: {(int)register.StatusCode} {await register.Content.ReadAsStringAsync()}");

        await LoginAsync(client, email);
        return client;
    }

    protected async Task<HttpClient> LoginAsAdminAsync()
    {
        var client = CreateClient();
        await LoginAsync(client, BookingApiFactory.AdminEmail);
        return client;
    }

    /// <summary>DB에 직접 테스트용 회의실을 넣는다. 테스트마다 자기 자원을 써서 서로 간섭하지 않는다.</summary>
    protected async Task<int> AddResourceAsync(bool isActive = true)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var resource = new Resource
        {
            Name = $"테스트 회의실 {Guid.NewGuid():N}",
            Type = ResourceType.MeetingRoom,
            Capacity = 6,
            IsActive = isActive,
            ReservationVersion = Guid.NewGuid(),
        };
        db.Resources.Add(resource);
        await db.SaveChangesAsync();
        return resource.Id;
    }

    protected static DateOnly Tomorrow => KoreanTime.Today(TimeProvider.System).AddDays(1);

    /// <summary>내일 startHour:00~(startHour+1):00 예약 요청.</summary>
    protected static CreateReservationRequest NewReservation(int resourceId, int startHour = 10) => new()
    {
        ResourceId = resourceId,
        Date = Tomorrow,
        StartTime = new TimeOnly(startHour, 0),
        EndTime = new TimeOnly(startHour + 1, 0),
        Purpose = "통합 테스트",
    };

    /// <summary>ProblemDetails 본문의 확장 필드 code.</summary>
    protected static async Task<string?> ReadCodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    protected async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var login = await client.PostAsJsonAsync("api/auth/login?useCookies=true", new { email, password = BookingApiFactory.Password });
        Assert.True(login.IsSuccessStatusCode, $"로그인 실패: {(int)login.StatusCode} {await login.Content.ReadAsStringAsync()}");
    }
}
