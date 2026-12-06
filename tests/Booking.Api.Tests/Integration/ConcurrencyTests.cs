using System.Net;
using System.Net.Http.Json;
using Booking.Shared;
using Microsoft.EntityFrameworkCore;

namespace Booking.Api.Tests.Integration;

/// <summary>스펙 8장 시나리오 7: 동시에 같은 시간대를 예약하면 정확히 1건만 저장된다.</summary>
[Collection(IntegrationCollection.Name)]
public class ConcurrencyTests(BookingApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task TenUsersSameSlot_ExactlyOneCreated()
    {
        var resourceId = await AddResourceAsync();
        var users = new List<HttpClient>();
        for (var i = 0; i < 10; i++)
            users.Add(await RegisterAndLoginAsync()); // 가입·로그인은 경쟁 전에 미리 끝낸다.

        var request = NewReservation(resourceId);
        var responses = await Task.WhenAll(users.Select(u => u.PostAsJsonAsync("api/reservations", request)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        var failures = responses.Where(r => r.StatusCode != HttpStatusCode.Created).ToList();
        Assert.Equal(9, failures.Count);
        foreach (var failure in failures)
        {
            Assert.Equal(HttpStatusCode.Conflict, failure.StatusCode);
            Assert.Contains(await ReadCodeAsync(failure), new[] { ErrorCodes.ReservationOverlap, ErrorCodes.ConcurrentUpdate });
        }
        Assert.Equal(1, await QueryDbAsync(db => db.Reservations.CountAsync(r => r.ResourceId == resourceId && r.CancelledAt == null)));
    }
}
