/**
 * Adds Movie Ratings API ratings to matching Netflix title cards.
 */
(async function runMovieRatingsBookmarklet() {
  const API_URL = "http://localhost:8080/api/ratings";
  const CARD_SELECTOR = '[data-uia="standard-card"][aria-label]';
  const OBSERVER_KEY = "__movieRatingsBookmarkletObserver";
  const ratingsByTitle = new Map();
  const decoratedCards = new Set();

  function normalizeTitle(title) {
    return title.trim().replace(/\s+/g, " ").toLocaleLowerCase();
  }

  function addRatingToCard(card) {
    const title = card.getAttribute("aria-label")?.trim();
    const movie = title && ratingsByTitle.get(normalizeTitle(title));
    if (!movie) {
      return;
    }

    const ratings = Array.isArray(movie.ratings) ? movie.ratings : [];
    const imdbRating = movie.imdbRating && movie.imdbRating !== "N/A"
      ? `IMDb ${movie.imdbRating}`
      : "";
    const primaryRating = imdbRating
      || (ratings[0] ? `${ratings[0].source}: ${ratings[0].value}` : "No rating");
    const details = [
      movie.title && `Title: ${movie.title}`,
      movie.year && `Year: ${movie.year}`,
      imdbRating,
      ...ratings.map(({ source, value }) => `${source}: ${value}`),
    ].filter(Boolean);

    let badge = [...card.children].find((child) =>
      child.hasAttribute("data-movie-ratings-bookmarklet"));
    if (!badge) {
      badge = document.createElement("span");
      badge.setAttribute("data-movie-ratings-bookmarklet", "");
      Object.assign(badge.style, {
        position: "absolute",
        zIndex: "2147483647",
        left: "8px",
        bottom: "8px",
        maxWidth: "calc(100% - 16px)",
        overflow: "hidden",
        padding: "6px 9px",
        border: "1px solid rgba(255,255,255,.25)",
        borderLeft: "3px solid #f5c518",
        borderRadius: "4px",
        background: "rgba(20,20,20,.94)",
        color: "#fff",
        font: "600 13px/1.3 sans-serif",
        textOverflow: "ellipsis",
        whiteSpace: "nowrap",
        pointerEvents: "none",
        boxSizing: "border-box",
      });
      card.append(badge);
      if (getComputedStyle(card).position === "static") {
        card.style.position = "relative";
      }
    }

    badge.textContent = movie.found ? primaryRating : "Not found";
    badge.title = details.join(" | ") || "No rating found";
    badge.setAttribute("aria-label", badge.title);
    decoratedCards.add(card);
  }

  function updateCardsWithin(root) {
    if (!(root instanceof Element)) {
      return;
    }
    if (root.matches(CARD_SELECTOR)) {
      addRatingToCard(root);
    }
    root.querySelectorAll(CARD_SELECTOR).forEach(addRatingToCard);
  }

  window[OBSERVER_KEY]?.disconnect();
  const observer = new MutationObserver((mutations) => {
    for (const mutation of mutations) {
      if (mutation.type === "attributes") {
        addRatingToCard(mutation.target);
        continue;
      }
      mutation.addedNodes.forEach(updateCardsWithin);
    }
  });
  window[OBSERVER_KEY] = observer;
  observer.observe(document.body, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ["aria-label"],
  });

  const titles = [...new Set(
    [...document.querySelectorAll(CARD_SELECTOR)]
      .map((element) => element.getAttribute("aria-label")?.trim())
      .filter(Boolean),
  )];

  if (titles.length === 0) {
    console.info("No movie titles found. Make sure the Netflix page has finished loading.");
    return;
  }

  console.info(`Fetching ratings for ${titles.length} movies from Movie Ratings API...`);

  try {
    const results = [];

    for (let index = 0; index < titles.length; index += 20) {
      const batch = titles.slice(index, index + 20);
      const response = await fetch(API_URL, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ titles: batch }),
      });
      const data = await response.json();

      if (!response.ok) {
        throw new Error(data.detail || data.error || data.title || `Request failed (${response.status}).`);
      }
      if (!Array.isArray(data.results)) {
        throw new Error("The Movie Ratings API returned an invalid response.");
      }

      results.push(...data.results);
      for (const movie of data.results) {
        if (movie.query) {
          ratingsByTitle.set(normalizeTitle(movie.query), movie);
        }
      }
      updateCardsWithin(document.documentElement);
    }

    console.info(
      `Added ratings for ${results.length} movies to ${decoratedCards.size} matching Netflix tiles.`,
    );
  } catch (error) {
    console.error("Could not fetch movie ratings:", error);
  }
})();
