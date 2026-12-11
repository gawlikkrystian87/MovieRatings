using System.Text.Json;

namespace MovieRatings.Api;

public sealed class OmdbClient(HttpClient httpClient, IConfiguration configuration)
{
    public async Task<MovieRatingResult> FindAsync(string title, CancellationToken cancellationToken)
    {
        var apiKey = configuration["Omdb:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new OmdbConfigurationException("Set the OMDB_API_KEY environment variable.");
        }

        var url = $"https://www.omdbapi.com/?apikey={Uri.EscapeDataString(apiKey)}&t={Uri.EscapeDataString(title)}&type=movie";
        try
        {
            using var response = await httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new OmdbException($"OMDb returned HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return ParseResponse(title, document.RootElement);
        }
        catch (HttpRequestException exception)
        {
            throw new OmdbException($"Could not reach OMDb: {exception.Message}");
        }
        catch (JsonException exception)
        {
            throw new OmdbException($"OMDb returned invalid JSON: {exception.Message}");
        }
    }

    private static MovieRatingResult ParseResponse(string title, JsonElement root)
    {
        if (GetString(root, "Response") != "True")
        {
            var error = GetString(root, "Error") ?? "OMDb could not find this title.";
            if (string.Equals(error, "Movie not found!", StringComparison.OrdinalIgnoreCase))
            {
                return new MovieRatingResult(title, false, null, null, null, null, [], false, []);
            }

            throw new OmdbException(error);
        }

        var ratings = new List<MovieSourceRating>();
        if (root.TryGetProperty("Ratings", out var ratingElements) &&
            ratingElements.ValueKind == JsonValueKind.Array)
        {
            foreach (var rating in ratingElements.EnumerateArray())
            {
                var source = GetString(rating, "Source");
                var value = GetString(rating, "Value");
                if (source is not null && value is not null)
                {
                    ratings.Add(new MovieSourceRating(source, value));
                }
            }
        }

        return new MovieRatingResult(
            title,
            true,
            GetString(root, "Title"),
            GetString(root, "Year"),
            GetString(root, "imdbID"),
            GetString(root, "imdbRating"),
            ratings,
            false,
            new[] { title, GetString(root, "Title") ?? title }
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray());
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
}
