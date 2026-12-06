using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Booking.Shared;
using Booking.Shared.Dtos;

namespace Booking.Api.Tests.Integration;

/// <summary>관리자 전체 예약 조회 (날짜 필수, 자원 선택).</summary>
[Collection(IntegrationCollection.Name)]
public class AdminReservationApiTests(BookingApiFactory factory) : IntegrationTestBase(factory)
{
    private static string TomorrowText => Tomorrow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Fact]
    public async Task AdminReservations_AsNormalUser_Returns403()
    {
        var user = await RegisterAndLoginAsync();

        var response = await user.GetAsync($"api/admin/reservations?date={TomorrowText}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdminReservations_WithoutDate_Returns400()
    {
        var admin = await LoginAsAdminAsync();

        var response = await admin.GetAsync("api/admin/reservations");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(ErrorMessages.DateRequired, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AdminReservations_ListsReservationsWithEmail()
    {
        var x = await AddResourceAsync();
        var y = await AddResourceAsync();
        var emailA = NewEmail();
        var userA = await RegisterAndLoginAsync(emailA);
        var userB = await RegisterAndLoginAsync();

        await ReserveAsync(userA, NewReservation(x, startHour: 10));
        var cancelledId = await ReserveAsync(userB, NewReservation(x, startHour: 13));
        Assert.Equal(HttpStatusCode.NoContent, (await userB.PostAsync($"api/reservations/{cancelledId}/cancel", null)).StatusCode);
        await ReserveAsync(userA, NewReservation(y, startHour: 10));
        var admin = await LoginAsAdminAsync();

        var list = await admin.GetFromJsonAsync<List<AdminReservationDto>>($"api/admin/reservations?date={TomorrowText}&resourceId={x}");

        Assert.NotNull(list);
        Assert.Equal(2, list.Count);
        Assert.Equal(new TimeOnly(10, 0), list[0].StartTime);
        Assert.Equal(emailA, list[0].UserEmail);
        Assert.False(list[0].IsCancelled);
        Assert.Equal(new TimeOnly(13, 0), list[1].StartTime);
        Assert.True(list[1].IsCancelled);
        Assert.DoesNotContain(list, r => r.ResourceId == y);
    }

    private static async Task<int> ReserveAsync(HttpClient user, CreateReservationRequest request)
    {
        var response = await user.PostAsJsonAsync("api/reservations", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReservationDto>())!.Id;
    }
}
