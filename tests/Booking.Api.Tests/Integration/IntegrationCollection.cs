namespace Booking.Api.Tests.Integration;

/// <summary>
/// 통합 테스트 묶음. 이 묶음의 테스트는 BookingApiFactory 하나를 함께 쓰고, 차례로 실행된다.
/// 통합 테스트 클래스에는 모두 [Collection(IntegrationCollection.Name)]을 붙인다.
/// </summary>
[CollectionDefinition(Name)]
public class IntegrationCollection : ICollectionFixture<BookingApiFactory>
{
    public const string Name = "Integration";
}
