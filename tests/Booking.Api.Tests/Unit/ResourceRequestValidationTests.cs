using System.ComponentModel.DataAnnotations;
using Booking.Shared;
using Booking.Shared.Dtos;

namespace Booking.Api.Tests.Unit;

public class ResourceRequestValidationTests
{
    // 서버([ApiController])와 화면(DataAnnotationsValidator)이 쓰는 것과 같은 방식으로 검증한다.
    private static List<ValidationResult> Validate(ResourceRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return results;
    }

    private static ResourceRequest ValidMeetingRoom() =>
        new() { Name = "회의실 X", Type = ResourceType.MeetingRoom, Capacity = 6 };

    [Theory]
    [InlineData(ResourceType.MeetingRoom, 1, true)]
    [InlineData(ResourceType.MeetingRoom, 100, true)]
    [InlineData(ResourceType.MeetingRoom, null, false)]
    [InlineData(ResourceType.MeetingRoom, 0, false)]
    [InlineData(ResourceType.MeetingRoom, 101, false)]
    [InlineData(ResourceType.Equipment, null, true)]
    [InlineData(ResourceType.Equipment, 5, false)]
    public void Capacity_DependsOnType(ResourceType type, int? capacity, bool valid)
    {
        var results = Validate(new ResourceRequest { Name = "회의실 X", Type = type, Capacity = capacity });

        if (valid)
        {
            Assert.Empty(results);
        }
        else
        {
            var error = Assert.Single(results);
            Assert.Contains(nameof(ResourceRequest.Capacity), error.MemberNames);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_Blank_IsInvalid(string name)
    {
        var request = ValidMeetingRoom();
        request.Name = name;

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ResourceRequest.Name), error.MemberNames);
        Assert.Equal("이름을 입력해 주세요.", error.ErrorMessage);
    }

    [Fact]
    public void Name_Over100_IsInvalid()
    {
        var request = ValidMeetingRoom();
        request.Name = new string('가', 101);

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ResourceRequest.Name), error.MemberNames);
    }

    [Fact]
    public void Type_Undefined_IsInvalid()
    {
        var request = ValidMeetingRoom();
        request.Type = 0;

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ResourceRequest.Type), error.MemberNames);
        Assert.Equal("종류를 선택해 주세요.", error.ErrorMessage);
    }

    [Fact]
    public void Location_Over100_IsInvalid()
    {
        var request = ValidMeetingRoom();
        request.Location = new string('가', 101);

        var error = Assert.Single(Validate(request));
        Assert.Contains(nameof(ResourceRequest.Location), error.MemberNames);
    }
}
