namespace Api.Models;

/// <summary>Payload containing movie titles to look up or cache.</summary>
public sealed record RatingsRequest(List<string>? Titles);

/// <summary>Response containing resolved movie ratings.</summary>
public sealed record RatingsResponse(IReadOnlyList<MovieRatingResult> Results);

/// <summary>Payload containing movie titles to search on TMDB.</summary>
public sealed record TmdbRequest(List<string>? Titles);

/// <summary>Response containing TMDB search results.</summary>
public sealed record TmdbResponse(IReadOnlyList<TmdbResult> Results);

/// <summary>Result of a TMDB title search.</summary>
public sealed record TmdbResult(
    string Query,
    bool Found,
    string? Title,
    string? Year,
    string? TmdbId,
    string? MediaType,
    string? VoteAverage);

/// <summary>Resolved and optionally cached movie rating result.</summary>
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

/// <summary>Error response for invalid API input.</summary>
public sealed record ErrorResponse(string Error);

public sealed record TmdbMovie(
    string Title,
    string OriginalTitle,
    string? Year,
    string TmdbId,
    string MediaType,
    string? VoteAverage);
