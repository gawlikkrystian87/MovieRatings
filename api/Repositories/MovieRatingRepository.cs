using System.Text.Json;
using Npgsql;
using Api.Models;

namespace Api.Repositories;

public sealed class MovieRatingRepository(NpgsqlDataSource dataSource)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var command = dataSource.CreateCommand(
            """
            DO $$
            BEGIN
                IF (to_regclass('public.movie_ratings') IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'movie_ratings' AND column_name = 'tmdb_key'
                )) OR (to_regclass('public.movie_title_aliases') IS NOT NULL AND NOT EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = 'public' AND table_name = 'movie_title_aliases' AND column_name = 'tmdb_key'
                )) THEN
                    DROP TABLE IF EXISTS movie_title_aliases;
                    DROP TABLE IF EXISTS movie_ratings;
                END IF;
            END $$;

            CREATE TABLE IF NOT EXISTS movie_ratings (
                tmdb_key TEXT PRIMARY KEY,
                query_title TEXT NOT NULL,
                tmdb_id TEXT NOT NULL,
                media_type TEXT NOT NULL,
                title TEXT NOT NULL,
                year TEXT,
                vote_average TEXT,
                cached_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );

            CREATE TABLE IF NOT EXISTS movie_title_aliases (
                title_key TEXT PRIMARY KEY,
                alias_title TEXT NOT NULL,
                tmdb_key TEXT NOT NULL REFERENCES movie_ratings(tmdb_key) ON DELETE CASCADE
            );
            """);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MovieRatingResult>> ListAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT query_title, title, year, tmdb_id, media_type, vote_average,
                   COALESCE((
                       SELECT json_agg(DISTINCT alias_title ORDER BY alias_title)::text
                       FROM movie_title_aliases
                       WHERE tmdb_key = movie_ratings.tmdb_key
                   ), '[]')
            FROM movie_ratings
            ORDER BY cached_at DESC, query_title;
            """);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var results = new List<MovieRatingResult>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new MovieRatingResult(
                reader.GetString(0),
                true,
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                true,
                JsonSerializer.Deserialize<List<string>>(reader.GetString(6)) ?? []));
        }

        return results;
    }

    public async Task<MovieRatingResult?> FindAsync(string query, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            SELECT movie_ratings.query_title, title, year, tmdb_id, media_type, vote_average,
                   COALESCE((
                       SELECT json_agg(DISTINCT alias_title ORDER BY alias_title)::text
                       FROM movie_title_aliases
                       WHERE tmdb_key = movie_ratings.tmdb_key
                   ), '[]')
            FROM movie_ratings
            WHERE tmdb_key = (
                SELECT tmdb_key FROM movie_title_aliases WHERE title_key = $1
            )
            LIMIT 1;
            """);
        command.Parameters.AddWithValue(NormalizeTitle(query));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new MovieRatingResult(
            query,
            true,
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            true,
            JsonSerializer.Deserialize<List<string>>(reader.GetString(6)) ?? []);
    }

    public async Task<bool> DeleteAsync(string title, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(
            """
            DELETE FROM movie_ratings
            WHERE tmdb_key = (
                SELECT tmdb_key FROM movie_title_aliases WHERE title_key = $1
            )
            RETURNING tmdb_key;
            """);
        command.Parameters.AddWithValue(NormalizeTitle(title));
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    public async Task SaveAsync(
        MovieRatingResult result,
        CancellationToken cancellationToken)
    {
        if (!result.Found ||
            string.IsNullOrWhiteSpace(result.TmdbId) ||
            string.IsNullOrWhiteSpace(result.MediaType) ||
            string.IsNullOrWhiteSpace(result.Title))
        {
            throw new InvalidOperationException("Only a found TMDB result with an ID, media type, and title can be cached.");
        }

        var tmdbKey = $"{result.MediaType}:{result.TmdbId}";
        await using var command = dataSource.CreateCommand(
            """
            INSERT INTO movie_ratings
                (tmdb_key, query_title, tmdb_id, media_type, title, year, vote_average)
            VALUES ($1, $2, $3, $4, $5, $6, $7)
            ON CONFLICT (tmdb_key) DO UPDATE SET
                query_title = EXCLUDED.query_title,
                tmdb_id = EXCLUDED.tmdb_id,
                media_type = EXCLUDED.media_type,
                title = EXCLUDED.title,
                year = EXCLUDED.year,
                vote_average = EXCLUDED.vote_average,
                cached_at = NOW();
            """);
        command.Parameters.AddWithValue(tmdbKey);
        command.Parameters.AddWithValue(result.Query.Trim());
        command.Parameters.AddWithValue(result.TmdbId);
        command.Parameters.AddWithValue(result.MediaType);
        command.Parameters.AddWithValue(result.Title);
        command.Parameters.AddWithValue((object?)result.Year ?? DBNull.Value);
        command.Parameters.AddWithValue((object?)result.VoteAverage ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(cancellationToken);

        foreach (var alias in result.Aliases.Append(result.Query).Append(result.Title)
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await using var aliasCommand = dataSource.CreateCommand(
                """
                INSERT INTO movie_title_aliases (title_key, alias_title, tmdb_key)
                VALUES ($1, $2, $3)
                ON CONFLICT (title_key) DO UPDATE
                SET alias_title = EXCLUDED.alias_title, tmdb_key = EXCLUDED.tmdb_key;
                """);
            aliasCommand.Parameters.AddWithValue(NormalizeTitle(alias));
            aliasCommand.Parameters.AddWithValue(alias.Trim());
            aliasCommand.Parameters.AddWithValue(tmdbKey);
            await aliasCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static string NormalizeTitle(string title) =>
        string.Join(' ', title.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
