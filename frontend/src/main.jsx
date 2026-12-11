import { useCallback, useEffect, useState } from "react";
import { createRoot } from "react-dom/client";
import "./styles.css";

function RatingsPage() {
  const [results, setResults] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const loadRatings = useCallback(async () => {
    setLoading(true);
    setError("");

    try {
      const response = await fetch("/api/ratings");
      if (!response.ok) {
        throw new Error(`Could not load saved ratings (${response.status}).`);
      }

      const data = await response.json();
      setResults(data.results);
    } catch (loadError) {
      setError(loadError.message || "Could not load saved ratings.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadRatings();
  }, [loadRatings]);

  return (
    <main className="page-shell">
      <header className="page-header">
        <div>
          <p className="eyebrow">YOUR COLLECTION</p>
          <h1>Movie ratings</h1>
          <p className="subtitle">Ratings saved from your movie lookups.</p>
        </div>
        <button className="refresh-button" onClick={loadRatings} disabled={loading}>
          <span aria-hidden="true">↻</span>
          {loading ? "Refreshing…" : "Refresh"}
        </button>
      </header>

      {error ? (
        <section className="message-card error-card" role="alert">
          <div>
            <h2>Couldn't load your ratings</h2>
            <p>{error}</p>
          </div>
          <button className="retry-button" onClick={loadRatings} disabled={loading}>
            Try again
          </button>
        </section>
      ) : loading ? (
        <section className="message-card" aria-live="polite">
          <span className="loader" aria-hidden="true" />
          <p>Loading saved ratings…</p>
        </section>
      ) : results.length === 0 ? (
        <section className="message-card empty-card">
          <div className="empty-icon" aria-hidden="true">✦</div>
          <h2>No saved ratings yet</h2>
          <p>Look up a movie with the API and its rating will show up here.</p>
        </section>
      ) : (
        <section className="ratings-section" aria-label="Saved movie ratings">
          <div className="section-heading">
            <h2>Saved movies</h2>
            <span className="count-badge">
              {results.length} {results.length === 1 ? "movie" : "movies"}
            </span>
          </div>
          <div className="table-scroll">
            <table>
              <thead>
                <tr>
                  <th scope="col">Movie</th>
                  <th scope="col">Year</th>
                  <th scope="col">IMDb</th>
                  <th scope="col">Other ratings</th>
                  <th scope="col">Known titles</th>
                </tr>
              </thead>
              <tbody>
                {results.map((movie) => (
                  <tr key={movie.query}>
                    <td className="movie-title">{movie.title}</td>
                    <td className="muted-cell">{movie.year || "—"}</td>
                    <td>
                      {movie.imdbRating && movie.imdbRating !== "N/A" ? (
                        <span className="rating-pill">
                          <span aria-hidden="true">★</span> {movie.imdbRating}
                        </span>
                      ) : "—"}
                    </td>
                    <td>
                      <div className="source-ratings">
                        {movie.ratings?.length
                          ? movie.ratings.map((rating) => (
                            <span className="source-rating" key={rating.source}>
                              <span>{rating.source}</span>
                              <strong>{rating.value}</strong>
                            </span>
                          ))
                          : <span className="muted-cell">—</span>}
                      </div>
                    </td>
                    <td>
                      <div className="movie-aliases">
                        {(movie.aliases?.length ? movie.aliases : [movie.query]).map((alias) => (
                          <span className="movie-alias" key={alias}>{alias}</span>
                        ))}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}
      <footer>Movie Ratings <span aria-hidden="true">·</span> Powered by OMDb</footer>
    </main>
  );
}

createRoot(document.getElementById("root")).render(<RatingsPage />);
