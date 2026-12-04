using Booking.Shared;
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
