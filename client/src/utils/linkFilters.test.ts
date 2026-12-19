import { describe, expect, it } from "vitest";
import type { Link } from "../types/link/Link";
import { filterLinks, getLinkStatus, matchesFilter, sortLinks } from "./linkFilters";

const NOW = new Date("2026-06-15T12:00:00Z").getTime();

function link(overrides: Partial<Link>): Link {
  return {
    id: overrides.shortCode ?? "id",
    originalUrl: "https://example.com",
    shortCode: "code",
    clicks: 0,
    isActive: true,
    createdAt: "2026-06-01T00:00:00Z",
    shortUrl: "https://lnk/code",
    expiresAt: null,
    isPasswordProtected: false,
    ...overrides,
  };
}

const active = link({ shortCode: "bravo", clicks: 5, createdAt: "2026-06-10T00:00:00Z", originalUrl: "https://docs.example/guide" });
const inactive = link({ shortCode: "alpha", clicks: 12, isActive: false, createdAt: "2026-06-05T00:00:00Z" });
const expired = link({ shortCode: "charlie", clicks: 1, expiresAt: "2026-06-14T00:00:00Z", createdAt: "2026-06-12T00:00:00Z" });
const futureExpiry = link({ shortCode: "delta", expiresAt: "2026-07-01T00:00:00Z", isPasswordProtected: true, createdAt: "2026-06-01T00:00:00Z" });
const all = [active, inactive, expired, futureExpiry];

describe("getLinkStatus", () => {
  it("treats a past expiry as expired even when the link is enabled", () => {
    expect(getLinkStatus(expired, NOW)).toBe("expired");
  });

  it("reports enabled links with a future or no expiry as active", () => {
    expect(getLinkStatus(active, NOW)).toBe("active");
    expect(getLinkStatus(futureExpiry, NOW)).toBe("active");
  });

  it("reports disabled links as inactive", () => {
    expect(getLinkStatus(inactive, NOW)).toBe("inactive");
  });

  it("prefers expired over inactive", () => {
    expect(getLinkStatus({ ...expired, isActive: false }, NOW)).toBe("expired");
  });
});

describe("matchesFilter", () => {
  it.each([
    ["all", ["bravo", "alpha", "charlie", "delta"]],
    ["active", ["bravo", "delta"]],
    ["inactive", ["alpha"]],
    ["expired", ["charlie"]],
    ["protected", ["delta"]],
  ] as const)("%s keeps the right links", (filter, expected) => {
    expect(all.filter((l) => matchesFilter(l, filter, NOW)).map((l) => l.shortCode)).toEqual(expected);
  });
});

describe("sortLinks", () => {
  it("sorts newest first by default", () => {
    expect(sortLinks(all, "newest").map((l) => l.shortCode)).toEqual(["charlie", "bravo", "alpha", "delta"]);
  });

  it("sorts by clicks, highest first", () => {
    expect(sortLinks(all, "clicks").map((l) => l.shortCode)).toEqual(["alpha", "bravo", "charlie", "delta"]);
  });

  it("sorts aliases alphabetically", () => {
    expect(sortLinks(all, "alias").map((l) => l.shortCode)).toEqual(["alpha", "bravo", "charlie", "delta"]);
  });

  it("does not mutate the input", () => {
    const copy = [...all];
    sortLinks(all, "alias");
    expect(all).toEqual(copy);
  });
});

describe("filterLinks", () => {
  it("combines search, filter and sort", () => {
    const result = filterLinks(all, { query: "  DOCS ", filter: "active", sort: "clicks", now: NOW });
    expect(result.map((l) => l.shortCode)).toEqual(["bravo"]);
  });

  it("matches the alias as well as the destination", () => {
    const result = filterLinks(all, { query: "char", filter: "all", sort: "newest", now: NOW });
    expect(result.map((l) => l.shortCode)).toEqual(["charlie"]);
  });

  it("returns nothing when no link fits", () => {
    expect(filterLinks(all, { query: "zzz", filter: "all", sort: "newest", now: NOW })).toEqual([]);
  });
});
