using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Booking.Api.Tests.Integration;

/// <summary>
/// 실제 API(WebApplicationFactory)와 실제 SQL Server(Testcontainers)를 띄운다.
/// 통합 테스트 묶음 하나가 이 팩토리 하나(= 컨테이너 하나, DB 하나)를 함께 쓴다.
/// </summary>
public sealed class BookingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local";

    /// <summary>관리자와 테스트 사용자가 함께 쓰는 테스트 전용 비밀번호.</summary>
    public const string Password = "Test1234!";

    private readonly MsSqlContainer sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    // 테스트 묶음이 시작될 때 컨테이너를 띄우고, 끝나면 지운다.
    public Task InitializeAsync() => sql.StartAsync();
    public new Task DisposeAsync() => sql.DisposeAsync().AsTask();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // 컨테이너 기본 DB(master) 대신 테스트용 DB를 쓴다. 앱 시작 시 MigrateAsync가 DB를 만들고 시드를 넣는다.
        var connectionString = new SqlConnectionStringBuilder(sql.GetConnectionString()) { InitialCatalog = "BookingTests" }.ConnectionString;

        builder.UseEnvironment("Testing"); // user-secrets와 개발용 설정(CORS 등)을 읽지 않는다.
        // Development가 아니면 빌드 결과의 Blazor 화면 파일을 자동으로 찾지 않으므로 직접 켠다. (배포 시에는 publish 결과에 포함됨)
        builder.UseStaticWebAssets();
        builder.UseSetting("ConnectionStrings:Default", connectionString);
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", Password);
    }
}
