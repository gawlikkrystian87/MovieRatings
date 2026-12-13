using System.Globalization;
using System.Text.Json;
using Api.Models;

namespace Api.Clients;

public sealed class TmdbClient(HttpClient httpClient, IConfiguration configuration)
{
    public async Task<TmdbMovie?> FindAsync(
        string title,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["Tmdb:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new TmdbConfigurationException("Set the TMDB_API_KEY environment variable.");
        }

        var searchUrl =
            $"https://api.themoviedb.org/3/search/multi?api_key={Uri.EscapeDataString(apiKey)}&query={Uri.EscapeDataString(title)}&language=pl-PL&include_adult=false";
        using var searchDocument = await GetJsonAsync(searchUrl, cancellationToken);
        if (!searchDocument.RootElement.TryGetProperty("results", out var results) ||
            results.ValueKind != JsonValueKind.Array)
        {
            throw new TmdbException("TMDB returned an unexpected search response.");
        }

        var result = results.EnumerateArray().FirstOrDefault(candidate =>
            (GetString(candidate, "media_type") is "movie" or "tv") &&
            (GetString(candidate, "title") is not null || GetString(candidate, "name") is not null));
        if (result.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var mediaType = GetString(result, "media_type");
        var matchedTitle = GetString(result, "title") ?? GetString(result, "name");
        var originalTitle = GetString(result, "original_title") ?? GetString(result, "original_name") ?? matchedTitle;
        var tmdbId = result.TryGetProperty("id", out var idElement) &&
            idElement.ValueKind == JsonValueKind.Number &&
            idElement.TryGetInt64(out var id)
                ? id.ToString(CultureInfo.InvariantCulture)
                : null;
        if (string.IsNullOrWhiteSpace(mediaType) ||
            string.IsNullOrWhiteSpace(matchedTitle) ||
            string.IsNullOrWhiteSpace(originalTitle) ||
            tmdbId is null)
        {
            throw new TmdbException("TMDB returned a search result without required movie details.");
        }

        var releaseDate = mediaType == "movie"
            ? GetString(result, "release_date")
            : GetString(result, "first_air_date");
        var year = releaseDate is { Length: >= 4 } && int.TryParse(
            releaseDate.AsSpan(0, 4),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out _)
                ? releaseDate[..4]
                : null;
        var voteAverage = result.TryGetProperty("vote_average", out var voteAverageElement) &&
            voteAverageElement.ValueKind == JsonValueKind.Number &&
            voteAverageElement.TryGetDecimal(out var voteAverageValue) &&
            voteAverageValue is > 0 and <= 10
                ? $"{voteAverageValue.ToString(CultureInfo.InvariantCulture)}/10"
                : null;

        return new TmdbMovie(matchedTitle, originalTitle, year, tmdbId, mediaType, voteAverage);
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
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TmdbException($"TMDB request timed out: {exception.Message}");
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
