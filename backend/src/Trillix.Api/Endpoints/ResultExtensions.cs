using Trillix.Application.Common;

namespace Trillix.Api.Endpoints;

internal static class ResultExtensions
{
    /// <summary>Maps a failed use-case result to its HTTP response.</summary>
    public static IResult ToProblem(this Result result) => result.Status switch
    {
        ResultStatus.NotFound => Results.Problem(result.Error, statusCode: StatusCodes.Status404NotFound),
        ResultStatus.Conflict => Results.Problem(result.Error, statusCode: StatusCodes.Status409Conflict),
        ResultStatus.Invalid => Results.Problem(result.Error, statusCode: StatusCodes.Status400BadRequest),
        _ => throw new InvalidOperationException($"Result status {result.Status} is not a failure.")
    };

    public static IResult ToNoContent(this Result result) =>
        result.Status == ResultStatus.Ok ? Results.NoContent() : result.ToProblem();

    public static IResult ToOk<T>(this Result<T> result) =>
        result.Status == ResultStatus.Ok ? Results.Ok(result.Value) : result.ToProblem();
}
