# Movie Ratings API

A .NET API that accepts film and series titles in English or Polish, checks PostgreSQL for a cached rating, and looks up uncached titles through OMDb. When OMDb cannot find a title, TMDB searches for it in Polish and supplies an English title for a second OMDb lookup. Matched titles are stored as aliases under the same title.

## Run with Docker Compose

1. Copy `.env.example` to `.env` and set `OMDB_API_KEY` from [OMDb](https://www.omdbapi.com/apikey.aspx) and `TMDB_API_KEY` from [TMDB](https://www.themoviedb.org/settings/api).
2. Start both containers:

   ```powershell
   docker compose up --build
   ```

The API listens on `http://localhost:8080`. PostgreSQL is available only inside the Compose network. Its data persists in the `movie-ratings-data` volume. The sample database password is intended for local development; change `POSTGRES_PASSWORD` for other deployments.

The React frontend is available at `http://localhost:3000`. It lists saved movie ratings and can be refreshed to load the latest records.

## Endpoint

`GET /api/ratings` returns the saved ratings, most recently cached first.

`POST /api/tmdb` searches TMDB directly without calling OMDb or saving ratings. It accepts the same `titles` array as the ratings endpoint and returns each query with its English title, if found. Use the `/test` page's **Call TMDB directly** button to try it.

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

Titles are passed to OMDb as entered first. If OMDb cannot find one, TMDB searches the Polish title, fetches the corresponding English title, and the API retries OMDb with it. Successful lookups save the submitted and English titles as aliases for that movie. Existing cache entries are also indexed under their canonical title and IMDb ID during startup. A title neither service can resolve returns a result with `"found": false`. Service request failures return `502 Bad Gateway`, and missing API-key configuration returns `503 Service Unavailable`.

The frontend displays this TMDB attribution: “This product uses the TMDB API but is not endorsed or certified by TMDB.”

## Netflix bookmarklet

The bookmarklet source is in [`bookmarklet/source.js`](bookmarklet/source.js). It collects movie titles from the Netflix page, submits them to `POST /api/ratings` in batches of up to 20, and overlays the returned IMDb rating on matching movie tiles. Hover over a badge to see the movie year and other available ratings. It also labels titles the API could not find.

1. Install frontend dependencies if you have not already: `npm --prefix frontend install`.
2. Set `API_URL` in `bookmarklet/source.js` to the reachable address of your API. It defaults to `http://localhost:8080/api/ratings` for local use.
3. Generate the bookmarklet: `npm --prefix frontend run build:bookmarklet`.
4. Copy the complete contents of [`bookmarklet/bookmarklet.txt`](bookmarklet/bookmarklet.txt) into a browser bookmark's URL field. Open Netflix and click the bookmark; ratings appear on matching tiles.

The API allows browser requests from `https://www.netflix.com` and `https://netflix.com` by default. If you use another page origin, configure its exact origin in `Cors:AllowedOrigins` (for Docker Compose, set `BOOKMARKLET_ORIGIN_1` and `BOOKMARKLET_ORIGIN_2` in `.env`). Use the page's origin only—no path or trailing slash. For local API use, Chrome may also require granting Netflix **Local network access** in its site settings. The browser must be able to reach the API URL, and HTTPS-hosted pages generally need an HTTPS API URL.
