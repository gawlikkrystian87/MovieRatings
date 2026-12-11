using System.Text.Json;

namespace MovieRatings.Api;

public sealed class TmdbClient(HttpClient httpClient, IConfiguration configuration)
{
    public async Task<string?> FindEnglishTitleAsync(
        string title,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["Tmdb:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new TmdbConfigurationException("Set the TMDB_API_KEY environment variable.");
        }

        var searchUrl =
            $"https://api.themoviedb.org/3/search/movie?api_key={Uri.EscapeDataString(apiKey)}&query={Uri.EscapeDataString(title)}&language=pl-PL&include_adult=false";
        using var searchDocument = await GetJsonAsync(searchUrl, cancellationToken);
        if (!searchDocument.RootElement.TryGetProperty("results", out var results) ||
            results.ValueKind != JsonValueKind.Array)
        {
            throw new TmdbException("TMDB returned an unexpected search response.");
        }

        if (results.GetArrayLength() == 0)
        {
            return null;
        }

        if (!results[0].TryGetProperty("id", out var idElement) ||
            !idElement.TryGetInt32(out var movieId))
        {
            throw new TmdbException("TMDB returned a search result without a valid movie ID.");
        }

        var detailsUrl =
            $"https://api.themoviedb.org/3/movie/{movieId}?api_key={Uri.EscapeDataString(apiKey)}&language=en-US";
        using var detailsDocument = await GetJsonAsync(detailsUrl, cancellationToken);
        var englishTitle = GetString(detailsDocument.RootElement, "title");
        return string.IsNullOrWhiteSpace(englishTitle)
            ? throw new TmdbException("TMDB returned movie details without an English title.")
            : englishTitle;
    }

    private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new TmdbException($"TMDB returned HTTP {(int)response.StatusCode}.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                throw new TmdbException("TMDB returned an unexpected response.");
            }

            return document;
        }
        catch (HttpRequestException exception)
        {
            throw new TmdbException($"Could not reach TMDB: {exception.Message}");
        }
        catch (JsonException exception)
        {
            throw new TmdbException($"TMDB returned invalid JSON: {exception.Message}");
        }
    }

    private static string? GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) &&
        property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
}

public sealed class TmdbConfigurationException(string message) : Exception(message);

public sealed class TmdbException(string message) : Exception(message);
