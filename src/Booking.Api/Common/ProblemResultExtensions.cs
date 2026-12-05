using Microsoft.AspNetCore.Mvc;

namespace Booking.Api.Common;

public static class ProblemResultExtensions
{
    /// <summary>ApiError를 ProblemDetails 응답(application/problem+json, 확장 필드 code 포함)으로 바꾼다.</summary>
    public static ObjectResult ToProblem(this ControllerBase controller, ApiError error)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(
            controller.HttpContext, statusCode: error.Status, detail: error.Message);
        problem.Extensions["code"] = error.Code;

        return new ObjectResult(problem)
        {
            StatusCode = error.Status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
