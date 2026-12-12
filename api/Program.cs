using Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var bookmarkletOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.WithOrigins(bookmarkletOrigins)
            .WithMethods("POST", "DELETE")
            .WithHeaders("Content-Type"));
});

var connectionString = builder.Configuration.GetConnectionString("MovieRatings")
    ?? throw new InvalidOperationException("ConnectionStrings:MovieRatings must be configured.");
builder.Services.AddSingleton<NpgsqlDataSource>(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<MovieRatingRepository>();
builder.Services.AddHttpClient<TmdbClient>();

var app = builder.Build();
app.UseCors();

var repository = app.Services.GetRequiredService<MovieRatingRepository>();
await repository.InitializeAsync();

app.MapGet("/api/ratings", async (
    MovieRatingRepository ratings,
    CancellationToken cancellationToken) =>
    Results.Ok(new RatingsResponse(await ratings.ListAsync(cancellationToken))));

app.MapDelete("/api/ratings", async (
    string? title,
    MovieRatingRepository ratings,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
    {
        return Results.BadRequest(new { error = "Provide a movie title of 1 to 200 non-whitespace characters." });
    }

    return await ratings.DeleteAsync(title, cancellationToken)
        ? Results.NoContent()
        : Results.NotFound();
});

app.MapPost("/api/tmdb", async (
    TmdbRequest request,
    TmdbClient tmdb,
    CancellationToken cancellationToken) =>
{
    if (request.Titles is null || request.Titles.Count is < 1 or > 20)
    {
        return Results.BadRequest(new { error = "Provide between 1 and 20 movie titles." });
    }

    if (request.Titles.Any(title => string.IsNullOrWhiteSpace(title) || title.Length > 200))
    {
        return Results.BadRequest(new { error = "Titles must contain 1 to 200 non-whitespace characters." });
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
            return Results.Problem(
                title: "TMDB configuration error",
                detail: exception.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (TmdbException exception)
        {
            return Results.Problem(
                title: "TMDB request failed",
                detail: exception.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    return Results.Ok(new TmdbResponse(results));
});

app.MapPost("/api/ratings", async (
    RatingsRequest request,
    MovieRatingRepository ratings,
    TmdbClient tmdb,
    CancellationToken cancellationToken) =>
{
    if (request.Titles is null || request.Titles.Count is < 1 or > 20)
    {
        return Results.BadRequest(new { error = "Provide between 1 and 20 movie titles." });
    }

    if (request.Titles.Any(title => string.IsNullOrWhiteSpace(title) || title.Length > 200))
    {
        return Results.BadRequest(new { error = "Titles must contain 1 to 200 non-whitespace characters." });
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
            return Results.Problem(
                title: "TMDB configuration error",
                detail: exception.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (TmdbException exception)
        {
            return Results.Problem(
                title: "TMDB request failed",
                detail: exception.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    return Results.Ok(new RatingsResponse(results));
});

app.Run();
