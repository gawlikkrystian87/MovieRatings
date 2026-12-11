using System.Text.Json;
using Npgsql;

namespace MovieRatings.Api;

public sealed class MovieRatingRepository(NpgsqlDataSource dataSource)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS movie_ratings (
                title_key TEXT PRIMARY KEY,
                query_title TEXT NOT NULL,
                title TEXT NOT NULL,
                year TEXT,
                imdb_id TEXT,
                imdb_rating TEXT,
                ratings_json TEXT NOT NULL,
                cached_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            """);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MovieRatingResult>> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT query_title, title, year, imdb_id, imdb_rating, ratings_json
            FROM movie_ratings
            ORDER BY cached_at DESC, query_title;
            """);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<MovieRatingResult>();
        while (await reader.ReadAsync(cancellationToken))
        {
            var ratings = JsonSerializer.Deserialize<List<MovieSourceRating>>(reader.GetString(5))
                ?? [];
            results.Add(new MovieRatingResult(
                reader.GetString(0),
                true,
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                ratings,
                true));
        }

        return results;
    }

    public async Task<MovieRatingResult?> FindAsync(string query, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT title, year, imdb_id, imdb_rating, ratings_json
            FROM movie_ratings
            WHERE title_key = $1;
            """);
        command.Parameters.AddWithValue(NormalizeTitle(query));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var ratings = JsonSerializer.Deserialize<List<MovieSourceRating>>(reader.GetString(4))
            ?? [];
        return new MovieRatingResult(
            query,
            true,
            reader.GetString(0),
            reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            ratings,
            true);
    }

    public async Task SaveAsync(
        string query,
        MovieRatingResult result,
        CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            INSERT INTO movie_ratings
                (title_key, query_title, title, year, imdb_id, imdb_rating, ratings_json)
            VALUES ($1, $2, $3, $4, $5, $6, $7)
            ON CONFLICT (title_key) DO UPDATE SET
                query_title = EXCLUDED.query_title,
                title = EXCLUDED.title,
                year = EXCLUDED.year,
                imdb_id = EXCLUDED.imdb_id,
                imdb_rating = EXCLUDED.imdb_rating,
                ratings_json = EXCLUDED.ratings_json,
                cached_at = NOW();
            """);
        command.Parameters.AddWithValue(NormalizeTitle(query));
        command.Parameters.AddWithValue(query.Trim());
        command.Parameters.AddWithValue(result.Title ?? query.Trim());
        command.Parameters.AddWithValue((object?)result.Year ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)result.ImdbId ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)result.ImdbRating ?? DBNull.Value);
        command.Parameters.AddWithValue(JsonSerializer.Serialize(result.Ratings));
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string NormalizeTitle(string title) =>
        string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
