# Movie Ratings API

A .NET API that accepts movie titles in English or Polish, checks PostgreSQL for a cached rating, and looks up uncached titles through OMDb. Ratings are cached by the submitted title; the cache key ignores case and repeated/leading/trailing whitespace.

## Run with Docker Compose

1. Copy `.env.example` to `.env` and set `OMDB_API_KEY` to an API key from [OMDb](https://www.omdbapi.com/apikey.aspx).
2. Start both containers:

   ```powershell
   docker compose up --build
   ```

The API listens on `http://localhost:8080`. PostgreSQL is available only inside the Compose network. Its data persists in the `movie-ratings-data` volume. The sample database password is intended for local development; change `POSTGRES_PASSWORD` for other deployments.

The React frontend is available at `http://localhost:3000`. It lists saved movie ratings and can be refreshed to load the latest records.

## Endpoint

`GET /api/ratings` returns the saved ratings, most recently cached first.

`POST /api/ratings`

Request:

```json
{
  "titles": ["Incepcja", "The Matrix"]
}
```

Provide between 1 and 20 non-empty titles, each no longer than 200 characters. The API returns results in request order. Found movies include OMDb's IMDb rating and any other ratings OMDb supplies; `cached` indicates whether a result came from PostgreSQL.

```json
{
  "results": [
    {
      "query": "Incepcja",
      "found": true,
      "title": "Inception",
      "year": "2010",
      "imdbId": "tt1375666",
      "imdbRating": "8.8",
      "aliases": ["Incepcja", "Inception"],
      "ratings": [
        { "source": "Internet Movie Database", "value": "8.8/10" }
      ],
      "cached": false
    }
  ]
}
```

Titles are passed to OMDb as entered. When OMDb resolves titles to the same IMDb ID, they are stored as aliases for that movie, so Polish and English titles share one cached record. Existing cache entries are also indexed under their canonical title and IMDb ID during startup. A title OMDb cannot find returns a result with `"found": false`. OMDb request failures return `502 Bad Gateway`, and missing API-key configuration returns `503 Service Unavailable`.
