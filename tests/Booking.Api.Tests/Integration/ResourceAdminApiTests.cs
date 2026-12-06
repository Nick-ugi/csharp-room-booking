using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Tests.Integration;

/// <summary>관리자 자원 추가·수정·비활성화 (스펙 8장 시나리오 5 포함).</summary>
[Collection(IntegrationCollection.Name)]
public class ResourceAdminApiTests(BookingApiFactory factory) : IntegrationTestBase(factory)
{
    private static string UniqueName() => $"Room {Guid.NewGuid():N}";

    private static ResourceRequest MeetingRoom(string name, string? location = "4층", bool isActive = true) => new()
    {
        Name = name,
        Type = ResourceType.MeetingRoom,
        Capacity = 8,
        Location = location,
        IsActive = isActive,
    };

    [Fact]
    public async Task CreateResource_AsNormalUser_Returns403()
    {
        var user = await RegisterAndLoginAsync();

        var response = await user.PostAsJsonAsync("api/resources", MeetingRoom(UniqueName()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CreateResource_AsAdmin_Returns201()
    {
        var admin = await LoginAsAdminAsync();
        var name = UniqueName();

        var response = await admin.PostAsJsonAsync("api/resources", MeetingRoom(name));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var resource = await response.Content.ReadFromJsonAsync<ResourceDto>();
        Assert.NotNull(resource);
        Assert.True(resource.Id > 0);
        Assert.True(resource.IsActive);
        Assert.Equal(name, resource.Name);
    }

    [Fact]
    public async Task CreateResource_MeetingRoomWithoutCapacity_Returns400()
    {
        var admin = await LoginAsAdminAsync();
        var request = MeetingRoom(UniqueName());
        request.Capacity = null;

        var response = await admin.PostAsJsonAsync("api/resources", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(nameof(ResourceRequest.Capacity), out _));
    }

    [Fact]
    public async Task CreateResource_DuplicateName_IgnoringCaseAndSpaces_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        var g = Guid.NewGuid().ToString("N");
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("api/resources", MeetingRoom($"Room {g}"))).StatusCode);

        var response = await admin.PostAsJsonAsync("api/resources", MeetingRoom($"  room {g}  "));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.DuplicateResourceName, await ReadCodeAsync(response));
    }

    [Fact]
    public async Task UpdateResource_KeepSameName_Returns200()
    {
        var admin = await LoginAsAdminAsync();
        var created = await CreateAsync(admin, UniqueName());

        var response = await admin.PutAsJsonAsync($"api/resources/{created.Id}", MeetingRoom(created.Name, location: "5층"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ResourceDto>();
        Assert.Equal("5층", updated!.Location);
    }

    [Fact]
    public async Task UpdateResource_ToAnotherResourcesName_Returns409()
    {
        var admin = await LoginAsAdminAsync();
        var a = await CreateAsync(admin, UniqueName());
        var b = await CreateAsync(admin, UniqueName());

        var response = await admin.PutAsJsonAsync($"api/resources/{b.Id}", MeetingRoom(a.Name));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.DuplicateResourceName, await ReadCodeAsync(response));
    }

    [Fact]
    public async Task UpdateResource_Missing_Returns404()
    {
        var admin = await LoginAsAdminAsync();

        var response = await admin.PutAsJsonAsync("api/resources/999999", MeetingRoom(UniqueName()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, await ReadCodeAsync(response));
    }

    [Fact]
    public async Task DeactivateResource_ChangesVersion_AndRejectsNewReservations()
    {
        var resourceId = await AddResourceAsync();
        var before = await QueryDbAsync(db => db.Resources
            .Where(r => r.Id == resourceId).Select(r => new { r.Name, r.ReservationVersion }).SingleAsync());
        var admin = await LoginAsAdminAsync();

        var request = new ResourceRequest { Name = before.Name, Type = ResourceType.MeetingRoom, Capacity = 6, IsActive = false };
        var response = await admin.PutAsJsonAsync($"api/resources/{resourceId}", request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var versionAfter = await QueryDbAsync(db => db.Resources.Where(r => r.Id == resourceId).Select(r => r.ReservationVersion).SingleAsync());
        Assert.NotEqual(before.ReservationVersion, versionAfter);

        var user = await RegisterAndLoginAsync();
        var reserve = await user.PostAsJsonAsync("api/reservations", NewReservation(resourceId));
        Assert.Equal(HttpStatusCode.Conflict, reserve.StatusCode);
        Assert.Equal(ErrorCodes.ResourceInactive, await ReadCodeAsync(reserve));
    }

    [Fact]
    public async Task GetResources_IncludeInactive_OnlyForAdmin()
    {
        var inactiveId = await AddResourceAsync(isActive: false);
        var user = await RegisterAndLoginAsync();
        var admin = await LoginAsAdminAsync();

        var asUser = await user.GetFromJsonAsync<List<ResourceDto>>("api/resources?includeInactive=true");
        var asAdmin = await admin.GetFromJsonAsync<List<ResourceDto>>("api/resources?includeInactive=true");
        var asAdminDefault = await admin.GetFromJsonAsync<List<ResourceDto>>("api/resources");

        Assert.DoesNotContain(asUser!, r => r.Id == inactiveId);
        Assert.Contains(asAdmin!, r => r.Id == inactiveId && !r.IsActive);
        Assert.DoesNotContain(asAdminDefault!, r => r.Id == inactiveId);
    }

    private static async Task<ResourceDto> CreateAsync(HttpClient admin, string name)
    {
        var response = await admin.PostAsJsonAsync("api/resources", MeetingRoom(name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ResourceDto>())!;
    }
}
