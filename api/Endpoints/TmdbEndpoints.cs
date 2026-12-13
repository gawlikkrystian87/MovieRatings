using Microsoft.AspNetCore.Http.HttpResults;
using Api.Clients;
using Api.Models;

namespace Api;

public static class TmdbEndpoints
{
    public static void MapTmdbEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/tmdb", async Task<Results<Ok<TmdbResponse>, BadRequest<ErrorResponse>, ProblemHttpResult>> (
            TmdbRequest request,
            TmdbClient tmdb,
            CancellationToken cancellationToken) =>
        {
            if (request.Titles is null || request.Titles.Count is < 1 or > 20)
            {
                return TypedResults.BadRequest(new ErrorResponse(
                    "Provide between 1 and 20 movie titles."));
            }

            if (request.Titles.Any(title => string.IsNullOrWhiteSpace(title) || title.Length > 200))
            {
                return TypedResults.BadRequest(new ErrorResponse(
                    "Titles must contain 1 to 200 non-whitespace characters."));
            }

            var results = new List<TmdbResult>(request.Titles.Count);
            foreach (var title in request.Titles)
            {
                try
                {
                    var movie = await tmdb.FindAsync(title, cancellationToken);
                    results.Add(new TmdbResult(
                        title,
                        movie is not null,
                        movie?.Title,
                        movie?.Year,
                        movie?.TmdbId,
                        movie?.MediaType,
                        movie?.VoteAverage));
                }
                catch (TmdbConfigurationException exception)
                {
                    return TypedResults.Problem(
                        title: "TMDB configuration error",
                        detail: exception.Message,
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }
                catch (TmdbException exception)
                {
                    return TypedResults.Problem(
                        title: "TMDB request failed",
                        detail: exception.Message,
                        statusCode: StatusCodes.Status502BadGateway);
                }
            }

            return TypedResults.Ok(new TmdbResponse(results));
        })
        .WithName("SearchTmdb")
        .WithTags("TMDB")
        .WithSummary("Search TMDB for movie titles")
        .Produces<TmdbResponse>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}
