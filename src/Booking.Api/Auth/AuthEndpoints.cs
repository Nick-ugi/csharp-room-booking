using System.Security.Claims;
using Booking.Shared.Dtos;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Auth;

public static class AuthEndpoints
{
    /// <summary>
    /// /api/auth 아래에 인증 API를 연결한다.
    /// register, login 등은 Identity의 MapIdentityApi가 만들고, logout과 me는 직접 만든다.
    /// </summary>
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapIdentityApi<IdentityUser>();

        // 본문에 빈 JSON({})을 요구해서, 다른 사이트의 단순 폼 전송으로 로그아웃되는 것을 막는다.
        group.MapPost("/logout", async (SignInManager<IdentityUser> signInManager, [FromBody] object? empty) =>
        {
            if (empty is null)
                return Results.Unauthorized();

            await signInManager.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();

        group.MapGet("/me", (ClaimsPrincipal user) => new MeDto(
            user.FindFirstValue(ClaimTypes.Email) ?? user.Identity?.Name ?? "",
            user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList()))
            .RequireAuthorization();

        return app;
    }
}
