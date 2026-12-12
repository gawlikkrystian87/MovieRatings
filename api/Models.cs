namespace Api;

public sealed record RatingsRequest(List<string>? Titles);

public sealed record RatingsResponse(IReadOnlyList<MovieRatingResult> Results);

public sealed record TmdbRequest(List<string>? Titles);

public sealed record TmdbResponse(IReadOnlyList<TmdbResult> Results);

public sealed record TmdbResult(
    string Query,
    bool Found,
    string? Title,
    string? Year,
    string? TmdbId,
    string? MediaType,
    string? VoteAverage);

public sealed record MovieRatingResult(
    string Query,
    bool Found,
    string? Title,
    string? Year,
    string? TmdbId,
    string? MediaType,
    string? VoteAverage,
    bool Cached,
    IReadOnlyList<string> Aliases);
