using System.Text.Json;
using Npgsql;

namespace Api;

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

            CREATE TABLE IF NOT EXISTS movie_title_aliases (
                title_key TEXT PRIMARY KEY,
                alias_title TEXT,
                imdb_id TEXT NOT NULL
            );

            ALTER TABLE movie_title_aliases
            ADD COLUMN IF NOT EXISTS alias_title TEXT;

            UPDATE movie_title_aliases
            SET alias_title = title_key
            WHERE alias_title IS NULL;

            ALTER TABLE movie_title_aliases
            ALTER COLUMN alias_title SET NOT NULL;

            INSERT INTO movie_title_aliases (title_key, alias_title, imdb_id)
            SELECT title_key, query_title, imdb_id
            FROM movie_ratings
            WHERE imdb_id IS NOT NULL
            ON CONFLICT (title_key) DO UPDATE
            SET alias_title = EXCLUDED.alias_title, imdb_id = EXCLUDED.imdb_id;

            INSERT INTO movie_title_aliases (title_key, alias_title, imdb_id)
            SELECT DISTINCT ON (title_key) title_key, title, imdb_id
            FROM (
                SELECT upper(regexp_replace(trim(title), '\s+', ' ', 'g')) AS title_key,
                       title, imdb_id, cached_at
                FROM movie_ratings
                WHERE imdb_id IS NOT NULL
            ) AS normalized_titles
            ORDER BY title_key, cached_at DESC, title, imdb_id
            ON CONFLICT (title_key) DO UPDATE
            SET alias_title = EXCLUDED.alias_title, imdb_id = EXCLUDED.imdb_id;
            """);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MovieRatingResult>> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT query_title, title, year, imdb_id, imdb_rating, ratings_json,
                   COALESCE((
                       SELECT json_agg(DISTINCT alias_title ORDER BY alias_title)::text
                       FROM movie_title_aliases
                       WHERE imdb_id = movie_ratings.imdb_id
                   ), '[]')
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
                true,
                JsonSerializer.Deserialize<List<string>>(reader.GetString(6)) ?? []));
        }

        return results;
    }

    public async Task<MovieRatingResult?> FindAsync(string query, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT title, year, imdb_id, imdb_rating, ratings_json,
                   COALESCE((
                       SELECT json_agg(DISTINCT alias_title ORDER BY alias_title)::text
                       FROM movie_title_aliases
                       WHERE imdb_id = movie_ratings.imdb_id
                   ), '[]')
            FROM movie_ratings
            WHERE title_key = $1
               OR imdb_id = (
                   SELECT imdb_id
                   FROM movie_title_aliases
                   WHERE title_key = $1
               )
               OR lower(trim(title)) = lower(trim($2))
            LIMIT 1;
            """);
        command.Parameters.AddWithValue(NormalizeTitle(query));
        command.Parameters.AddWithValue(query.Trim());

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
            true,
            JsonSerializer.Deserialize<List<string>>(reader.GetString(5)) ?? []);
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
        var canonicalKey = string.IsNullOrWhiteSpace(result.ImdbId)
            ? NormalizeTitle(query)
            : result.ImdbId;
        command.Parameters.AddWithValue(canonicalKey);
        command.Parameters.AddWithValue(query.Trim());
        command.Parameters.AddWithValue(result.Title ?? query.Trim());
        command.Parameters.AddWithValue((object?)result.Year ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)result.ImdbId ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)result.ImdbRating ?? DBNull.Value);
        command.Parameters.AddWithValue(JsonSerializer.Serialize(result.Ratings));
        await command.ExecuteNonQueryAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(result.ImdbId))
        {
            await using var aliasCommand = dataSource.CreateCommand(
                """
                INSERT INTO movie_title_aliases (title_key, alias_title, imdb_id)
                SELECT DISTINCT ON (title_key) title_key, alias_title, imdb_id
                FROM (VALUES ($1, $2, $5), ($3, $4, $5)) AS aliases(title_key, alias_title, imdb_id)
                ORDER BY title_key, alias_title
                ON CONFLICT (title_key) DO UPDATE
                SET alias_title = EXCLUDED.alias_title, imdb_id = EXCLUDED.imdb_id;
                """);
            aliasCommand.Parameters.AddWithValue(NormalizeTitle(query));
            aliasCommand.Parameters.AddWithValue(query.Trim());
            aliasCommand.Parameters.AddWithValue(NormalizeTitle(result.Title ?? query));
            aliasCommand.Parameters.AddWithValue(result.Title ?? query.Trim());
            aliasCommand.Parameters.AddWithValue(result.ImdbId);
            await aliasCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static string NormalizeTitle(string title) =>
        string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
