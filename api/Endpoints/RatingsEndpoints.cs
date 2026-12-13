using Microsoft.AspNetCore.Http.HttpResults;
using Api.Clients;
using Api.Models;
using Api.Repositories;

namespace Api;

public static class RatingsEndpoints
{
    public static void MapRatingsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/ratings")
            .WithTags("Ratings");

        group.MapGet("", async Task<Ok<RatingsResponse>> (
            MovieRatingRepository ratings,
            CancellationToken cancellationToken) =>
            TypedResults.Ok(new RatingsResponse(await ratings.ListAsync(cancellationToken))))
            .WithName("GetRatings")
            .WithSummary("Get cached movie ratings")
            .Produces<RatingsResponse>(StatusCodes.Status200OK);

        group.MapDelete("", async Task<Results<NoContent, NotFound, BadRequest<ErrorResponse>>> (
            string? title,
            MovieRatingRepository ratings,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            {
                return TypedResults.BadRequest(new ErrorResponse(
                    "Provide a movie title of 1 to 200 non-whitespace characters."));
            }

            return await ratings.DeleteAsync(title, cancellationToken)
                ? TypedResults.NoContent()
                : TypedResults.NotFound();
        })
        .WithName("DeleteRating")
        .WithSummary("Delete a cached movie rating")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest);

        group.MapPost("", async Task<Results<Ok<RatingsResponse>, BadRequest<ErrorResponse>, ProblemHttpResult>> (
            RatingsRequest request,
            MovieRatingRepository ratings,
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

            var results = new List<MovieRatingResult>(request.Titles.Count);
            foreach (var title in request.Titles)
            {
                var cached = await ratings.FindAsync(title, cancellationToken);
                if (cached is not null)
                {
                    results.Add(cached with { Cached = true });
                    continue;
                }

                try
                {
                    var movie = await tmdb.FindAsync(title, cancellationToken);
                    if (movie is null)
                    {
                        results.Add(new MovieRatingResult(title, false, null, null, null, null, null, false, []));
                        continue;
                    }

                    var aliases = new[] { title, movie.Title, movie.OriginalTitle }
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                    var result = new MovieRatingResult(
                        title,
                        true,
                        movie.Title,
                        movie.Year,
                        movie.TmdbId,
                        movie.MediaType,
                        movie.VoteAverage,
                        false,
                        aliases);
                    await ratings.SaveAsync(result, cancellationToken);
                    results.Add(result);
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

            return TypedResults.Ok(new RatingsResponse(results));
        })
        .WithName("GetOrCreateRatings")
        .WithSummary("Resolve and cache movie ratings")
        .Produces<RatingsResponse>(StatusCodes.Status200OK)
        .Produces<ErrorResponse>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status502BadGateway)
        .Produces(StatusCodes.Status503ServiceUnavailable);
    }
}
