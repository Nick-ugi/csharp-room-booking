using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Data;

/// <summary>EF Core DB 컨텍스트. Identity 테이블(AspNetUsers 등)과 예약 테이블을 함께 관리한다.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity 테이블 매핑

        builder.Entity<Resource>(e =>
        {
            e.Property(r => r.Name).HasMaxLength(100);
            e.HasIndex(r => r.Name).IsUnique();
            e.Property(r => r.Location).HasMaxLength(100);
        });

        builder.Entity<Reservation>(e =>
        {
            e.Property(r => r.Purpose).HasMaxLength(200);
            e.HasOne(r => r.Resource).WithMany().HasForeignKey(r => r.ResourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<IdentityUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Restrict);
            // 하루 시간표 조회와 겹침 검사가 모두 이 조건으로 찾는다.
            e.HasIndex(r => new { r.ResourceId, r.Date });
        });
    }
}
