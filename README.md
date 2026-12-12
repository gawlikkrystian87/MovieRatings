# Movie Ratings API

A .NET API that accepts film and series titles in English or Polish, checks PostgreSQL for a cached result, and looks up uncached titles through TMDB. It returns TMDB's `vote_average`, title, release year, and aliases the submitted, localized, and original titles to the same TMDB entry.

## Run with Docker Compose

1. Copy `.env.example` to `.env` and set `TMDB_API_KEY` from [TMDB](https://www.themoviedb.org/settings/api).
2. Start both containers:

   ```powershell
   docker compose up --build
   ```

The API listens on `http://localhost:8080`. PostgreSQL is available only inside the Compose network. Its data persists in the `movie-ratings-data` volume. The sample database password is intended for local development; change `POSTGRES_PASSWORD` for other deployments. On first startup after this change, the API clears the old OMDb-based cache schema.

The React frontend is available at `http://localhost:3000`. It lists saved movie ratings and can be refreshed to load the latest records.

## Endpoint

`GET /api/ratings` returns the saved ratings, most recently cached first.

`DELETE /api/ratings?title=...` removes a saved movie and its title aliases from the internal database. The `/test` page's **Delete movie from cache** button accepts exactly one title or alias.

`POST /api/tmdb` searches TMDB without saving results. It accepts the same `titles` array as the ratings endpoint and returns each query with its matched title, year, TMDB ID, media type, and vote average. Use the `/test` page's **Call TMDB directly** button to try it.

`POST /api/ratings`

Request:

```json
{
  "titles": ["Incepcja", "The Matrix"]
}
```

Provide between 1 and 20 non-empty titles, each no longer than 200 characters. The API returns results in request order. Found titles include TMDB's vote average when available; `cached` indicates whether a result came from PostgreSQL.

```json
{
  "results": [
    {
      "query": "Incepcja",
      "found": true,
      "title": "Inception",
      "year": "2010",
      "tmdbId": "27205",
      "mediaType": "movie",
      "voteAverage": "8.3/10",
      "aliases": ["Incepcja", "Inception"],
      "cached": false
    }
  ]
}
```

Each uncached title is searched on TMDB. Successful lookups save the submitted, localized, and original titles as aliases, keyed by TMDB ID and media type. A title TMDB cannot resolve returns a result with `"found": false`. TMDB request failures return `502 Bad Gateway`, and missing API-key configuration returns `503 Service Unavailable`.

The frontend displays this TMDB attribution: “This product uses the TMDB API but is not endorsed or certified by TMDB.”

## Netflix bookmarklet

The bookmarklet source is in [`bookmarklet/source.js`](bookmarklet/source.js). It collects movie titles from the Netflix page, submits them to `POST /api/ratings` in batches of up to 20, and overlays the TMDB vote average on matching movie tiles. Hover over a badge to see the matched title and year. It also labels titles the API could not find.

1. Install frontend dependencies if you have not already: `npm --prefix frontend install`.
2. Set `API_URL` in `bookmarklet/source.js` to the reachable address of your API. It defaults to `http://localhost:8080/api/ratings` for local use.
3. Generate the bookmarklet: `npm --prefix frontend run build:bookmarklet`.
4. Copy the complete contents of [`bookmarklet/bookmarklet.txt`](bookmarklet/bookmarklet.txt) into a browser bookmark's URL field. Open Netflix and click the bookmark; ratings appear on matching tiles.

The API allows browser requests from `https://www.netflix.com` and `https://netflix.com` by default. If you use another page origin, configure its exact origin in `Cors:AllowedOrigins` (for Docker Compose, set `BOOKMARKLET_ORIGIN_1` and `BOOKMARKLET_ORIGIN_2` in `.env`). Use the page's origin only—no path or trailing slash. For local API use, Chrome may also require granting Netflix **Local network access** in its site settings. The browser must be able to reach the API URL, and HTTPS-hosted pages generally need an HTTPS API URL.
