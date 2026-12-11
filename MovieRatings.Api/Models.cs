namespace MovieRatings.Api;

public sealed record RatingsRequest(List<string>? Titles);

public sealed record RatingsResponse(IReadOnlyList<MovieRatingResult> Results);

public sealed record MovieRatingResult(
    string Query,
    bool Found,
    string? Title,
    string? Year,
    string? ImdbId,
    string? ImdbRating,
    IReadOnlyList<MovieSourceRating> Ratings,
    bool Cached,
    IReadOnlyList<string> Aliases);

public sealed record MovieSourceRating(string Source, string Value);

public sealed class OmdbConfigurationException(string message) : Exception(message);

public sealed class OmdbException(string message) : Exception(message);
