using MovieRatings.Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("MovieRatings")
    ?? throw new InvalidOperationException("ConnectionStrings:MovieRatings must be configured.");
builder.Services.AddSingleton<NpgsqlDataSource>(_ => NpgsqlDataSource.Create(connectionString));
builder.Services.AddSingleton<MovieRatingRepository>();
builder.Services.AddHttpClient<OmdbClient>();

var app = builder.Build();

var repository = app.Services.GetRequiredService<MovieRatingRepository>();
await repository.InitializeAsync();

app.MapGet("/api/ratings", async (
    MovieRatingRepository ratings,
    CancellationToken cancellationToken) =>
    Results.Ok(new RatingsResponse(await ratings.ListAsync(cancellationToken))));

app.MapPost("/api/ratings", async (
    RatingsRequest request,
    MovieRatingRepository ratings,
    OmdbClient omdb,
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
            var result = await omdb.FindAsync(title, cancellationToken);
            if (result.Found)
            {
                await ratings.SaveAsync(title, result, cancellationToken);
            }

            results.Add(result);
        }
        catch (OmdbConfigurationException exception)
        {
            return Results.Problem(
                title: "OMDb configuration error",
                detail: exception.Message,
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (OmdbException exception)
        {
            return Results.Problem(
                title: "OMDb request failed",
                detail: exception.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    return Results.Ok(new RatingsResponse(results));
});

app.Run();
