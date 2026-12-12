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
          <p className="subtitle">TMDB ratings saved from your movie lookups.</p>
          <a className="test-link" href="/test">Open the API tester →</a>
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
                  <th scope="col">TMDB rating</th>
                  <th scope="col">Known titles</th>
                </tr>
              </thead>
              <tbody>
                {results.map((movie) => (
                  <tr key={movie.query}>
                    <td className="movie-title">{movie.title}</td>
                    <td className="muted-cell">{movie.year || "—"}</td>
                    <td>
                      {movie.voteAverage ? (
                        <span className="rating-pill">
                          <span aria-hidden="true">
                            {movie.mediaType === "movie" ? "🎬" : movie.mediaType === "tv" ? "📺" : "🎞️"}
                          </span>{" "}
                          {movie.voteAverage}
                        </span>
                      ) : "—"}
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
      <footer>
        Movie Ratings <span aria-hidden="true">·</span> Data from TMDB.
        This product uses the TMDB API but is not endorsed or certified by TMDB.
      </footer>
    </main>
  );
}

function RatingsTestPage() {
  const [titles, setTitles] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [responseData, setResponseData] = useState(null);

  async function callApi(path, method, body) {
    setLoading(true);
    setError("");
    setResponseData(null);

    try {
      const response = await fetch(path, {
        method,
        ...(body && {
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(body),
        }),
      });

      let data = null;
      if (response.status !== 204) {
        const responseText = await response.text();
        if (responseText) {
          try {
            data = JSON.parse(responseText);
          } catch {
            throw new Error(`Could not read the API response (${response.status}).`);
          }
        }
      }

      if (!response.ok) {
        throw new Error(data?.error || data?.detail || data?.title || `Request failed (${response.status}).`);
      }

      setResponseData(data || {
        status: response.status,
        message: response.status === 204
          ? "Movie deleted from the internal database."
          : "Request completed successfully.",
      });
    } catch (requestError) {
      setError(requestError.message || "Could not send the request.");
    } finally {
      setLoading(false);
    }
  }

  function getTitleList() {
    return titles.split(/\r?\n/).map((title) => title.trim()).filter(Boolean);
  }

  function callRatings(method) {
    const titleList = getTitleList();
    if (method === "POST" && titleList.length === 0) {
      setError("Enter at least one movie title.");
      setResponseData(null);
      return;
    }

    callApi("/api/ratings", method, method === "POST" ? { titles: titleList } : null);
  }

  function callTmdb() {
    const titleList = getTitleList();
    if (titleList.length === 0) {
      setError("Enter at least one movie title.");
      setResponseData(null);
      return;
    }

    callApi("/api/tmdb", "POST", { titles: titleList });
  }

  function deleteMovie() {
    const titleList = getTitleList();
    if (titleList.length !== 1) {
      setError("Enter exactly one movie title to delete.");
      setResponseData(null);
      return;
    }

    const query = new URLSearchParams({ title: titleList[0] });
    callApi(`/api/ratings?${query}`, "DELETE", null);
  }

  function submitTitles(event) {
    event.preventDefault();
    callRatings("POST");
  }

  return (
    <main className="page-shell">
      <header className="page-header">
        <div>
          <p className="eyebrow">DEVELOPER TOOLS</p>
          <h1>Test ratings API</h1>
          <p className="subtitle">Call the ratings API or TMDB directly and inspect the response.</p>
        </div>
        <a className="test-link back-link" href="/">← Back to ratings</a>
      </header>

      <form className="test-form" onSubmit={submitTitles}>
        <label htmlFor="movie-titles">Movie titles <span>One title per line; deletion requires exactly one</span></label>
        <textarea
          id="movie-titles"
          value={titles}
          onChange={(event) => setTitles(event.target.value)}
          placeholder={"Inception\nThe Matrix"}
          rows={6}
        />
        <div className="test-actions">
          <button
            className="refresh-button test-submit"
            type="button"
            onClick={() => callRatings("GET")}
            disabled={loading}
          >
            {loading ? "Sending request…" : "Send GET request"}
          </button>
          <button className="refresh-button test-submit" type="submit" disabled={loading}>
            {loading ? "Sending request…" : "Send POST request"}
          </button>
          <button
            className="refresh-button test-submit"
            type="button"
            onClick={callTmdb}
            disabled={loading}
          >
            {loading ? "Sending request…" : "Call TMDB directly"}
          </button>
          <button
            className="refresh-button test-submit"
            type="button"
            onClick={deleteMovie}
            disabled={loading}
          >
            {loading ? "Sending request…" : "Delete movie from cache"}
          </button>
        </div>
      </form>

      {error && (
        <section className="test-result error-card" role="alert">
          <h2>Request failed</h2>
          <p>{error}</p>
        </section>
      )}
      {responseData && (
        <section className="test-result" aria-live="polite">
          <h2>API response</h2>
          <pre>{JSON.stringify(responseData, null, 2)}</pre>
        </section>
      )}

      <footer>
        Movie Ratings <span aria-hidden="true">·</span> Data from TMDB.
        This product uses the TMDB API but is not endorsed or certified by TMDB.
      </footer>
    </main>
  );
}

function App() {
  return window.location.pathname.replace(/\/+$/, "") === "/test"
    ? <RatingsTestPage />
    : <RatingsPage />;
}

createRoot(document.getElementById("root")).render(<App />);
