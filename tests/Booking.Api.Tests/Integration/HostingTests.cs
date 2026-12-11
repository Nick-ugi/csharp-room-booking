using System.Net;

namespace Booking.Api.Tests.Integration;

/// <summary>
/// 배포 형태 확인: Api 하나가 헬스 체크, API, Blazor 화면을 함께 내보낸다.
/// 알 수 없는 /api 경로는 화면(HTML)으로 넘어가지 않고 404가 되어야 한다.
/// </summary>
[Collection(IntegrationCollection.Name)]
public class HostingTests(BookingApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task Health_Returns200Healthy()
    {
        var client = CreateClient();

        var response = await client.GetAsync("health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("api/does-not-exist")]
    [InlineData("api/resources/1/unknown")]
    [InlineData("api")]
    public async Task UnknownApiPath_Returns404_NotHtml(string path)
    {
        var client = CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("")]
    [InlineData("admin/resources")]
    public async Task ClientRoute_ReturnsBlazorIndexHtml(string path)
    {
        var client = CreateClient();

        var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<div id=\"app\">", await response.Content.ReadAsStringAsync());
    }
}
