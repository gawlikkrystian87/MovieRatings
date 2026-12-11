namespace Api;

public sealed record RatingsRequest(List<string>? Titles);

public sealed record RatingsResponse(IReadOnlyList<MovieRatingResult> Results);

public sealed record TmdbRequest(List<string>? Titles);

public sealed record TmdbResponse(IReadOnlyList<TmdbResult> Results);

public sealed record TmdbResult(string Query, bool Found, string? EnglishTitle);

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
