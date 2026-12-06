using Trillix.Application.Common;

namespace Trillix.Api.Endpoints;

internal static class ResultExtensions
{
    /// <summary>Maps a failed use-case result to its HTTP response.</summary>
    public static IResult ToProblem(this Result result) => result.Status switch
    {
        ResultStatus.NotFound => Results.NotFound(),
        ResultStatus.Conflict => Results.Conflict(result.Error),
        ResultStatus.Invalid => Results.BadRequest(result.Error),
        _ => throw new InvalidOperationException($"Result status {result.Status} is not a failure.")
    };

    public static IResult ToNoContent(this Result result) =>
        result.Status == ResultStatus.Ok ? Results.NoContent() : result.ToProblem();
}
