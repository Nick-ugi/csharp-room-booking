using Booking.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Data;

/// <summary>앱 시작 시 마이그레이션을 적용하고 기본 데이터를 넣는다. 여러 번 실행해도 결과가 같다.</summary>
public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();

        if (!await db.Resources.AnyAsync())
        {
            db.Resources.AddRange(
                NewResource("회의실 A", ResourceType.MeetingRoom, 6, "3층"),
                NewResource("회의실 B", ResourceType.MeetingRoom, 10, "3층"),
                NewResource("대회의실", ResourceType.MeetingRoom, 20, "5층"),
                NewResource("빔프로젝터", ResourceType.Equipment, null, "총무팀"),
                NewResource("노트북", ResourceType.Equipment, null, "총무팀"));
            await db.SaveChangesAsync();
        }

        await SeedAdminAsync(scope.ServiceProvider);
    }

    /// <summary>
    /// Admin 역할을 만들고, 설정값(Seed:AdminEmail, Seed:AdminPassword)의 계정에 그 역할을 붙인다.
    /// 이미 있는 계정의 비밀번호는 바꾸지 않는다.
    /// </summary>
    private static async Task SeedAdminAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roleManager.RoleExistsAsync(AppRoles.Admin))
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(AppRoles.Admin)));

        var configuration = services.GetRequiredService<IConfiguration>();
        var email = configuration["Seed:AdminEmail"];
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger("SeedData")
                .LogWarning("Seed:AdminEmail 또는 Seed:AdminPassword 설정이 없어 관리자 계정을 만들지 않았습니다.");
            return;
        }

        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var admin = await userManager.FindByEmailAsync(email);
        if (admin is null)
        {
            // MapIdentityApi 로그인은 이메일을 사용자 이름으로 쓰므로 UserName도 이메일로 둔다.
            admin = new IdentityUser { UserName = email, Email = email };
            EnsureSucceeded(await userManager.CreateAsync(admin, password));
        }

        if (!await userManager.IsInRoleAsync(admin, AppRoles.Admin))
            EnsureSucceeded(await userManager.AddToRoleAsync(admin, AppRoles.Admin));
    }

    // 설정 실수(약한 비밀번호 등)를 앱 시작 시점에 바로 알 수 있게 예외로 멈춘다.
    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "관리자 계정을 만들지 못했습니다: " + string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    private static Resource NewResource(string name, ResourceType type, int? capacity, string location) => new()
    {
        Name = name,
        Type = type,
        Capacity = capacity,
        Location = location,
        IsActive = true,
        ReservationVersion = Guid.NewGuid(),
    };
}
