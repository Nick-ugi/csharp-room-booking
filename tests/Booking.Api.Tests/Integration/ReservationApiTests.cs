using System.Net;
using System.Net.Http.Json;
using Booking.Shared;
using Booking.Shared.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Tests.Integration;

/// <summary>스펙 8장 통합 테스트 시나리오 1·2·3·4·6.</summary>
[Collection(IntegrationCollection.Name)]
public class ReservationApiTests(BookingApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetResources_WithoutLogin_Returns401()
    {
        var response = await CreateClient().GetAsync("api/resources");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RegisterLoginReserve_Returns201()
    {
        var resourceId = await AddResourceAsync();
        var user = await RegisterAndLoginAsync();

        var response = await user.PostAsJsonAsync("api/reservations", NewReservation(resourceId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var reservation = await response.Content.ReadFromJsonAsync<ReservationDto>();
        Assert.NotNull(reservation);
        Assert.Equal(resourceId, reservation.ResourceId);
        Assert.Equal(new TimeOnly(10, 0), reservation.StartTime);
        Assert.False(reservation.IsCancelled);
    }

    [Fact]
    public async Task SameSlot_Returns409Overlap()
    {
        var resourceId = await AddResourceAsync();
        var userA = await RegisterAndLoginAsync();
        var userB = await RegisterAndLoginAsync();
        Assert.Equal(HttpStatusCode.Created, (await userA.PostAsJsonAsync("api/reservations", NewReservation(resourceId))).StatusCode);

        var response = await userB.PostAsJsonAsync("api/reservations", NewReservation(resourceId));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.ReservationOverlap, await ReadCodeAsync(response));
    }

    [Fact]
    public async Task CancelOthersReservation_Returns403()
    {
        var reservationId = await ReserveAsUserAsync();
        var other = await RegisterAndLoginAsync();

        var response = await other.PostAsync($"api/reservations/{reservationId}/cancel", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.Forbidden, await ReadCodeAsync(response));
        Assert.Null(await QueryDbAsync(db => db.Reservations.Where(r => r.Id == reservationId).Select(r => r.CancelledAt).SingleAsync()));
    }

    [Fact]
    public async Task AdminCancelsOthersReservation_Returns204()
    {
        var reservationId = await ReserveAsUserAsync();
        var admin = await LoginAsAdminAsync();

        var response = await admin.PostAsync($"api/reservations/{reservationId}/cancel", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.NotNull(await QueryDbAsync(db => db.Reservations.Where(r => r.Id == reservationId).Select(r => r.CancelledAt).SingleAsync()));
    }

    // 새 사용자가 새 자원에 내일 10:00 예약을 만들고 예약 Id를 돌려준다.
    private async Task<int> ReserveAsUserAsync()
    {
        var resourceId = await AddResourceAsync();
        var owner = await RegisterAndLoginAsync();
        var response = await owner.PostAsJsonAsync("api/reservations", NewReservation(resourceId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReservationDto>())!.Id;
    }
}
