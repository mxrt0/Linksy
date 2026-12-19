import type { Link } from "../types/link/Link";

export type LinkStatus = "active" | "inactive" | "expired";
export type LinkFilter = "all" | LinkStatus | "protected";
export type LinkSort = "newest" | "clicks" | "alias";

export const LINK_FILTERS: { value: LinkFilter; label: string }[] = [
  { value: "all", label: "All" },
  { value: "active", label: "Active" },
  { value: "inactive", label: "Inactive" },
  { value: "expired", label: "Expired" },
  { value: "protected", label: "Protected" },
];

export const LINK_SORTS: { value: LinkSort; label: string }[] = [
  { value: "newest", label: "Newest" },
  { value: "clicks", label: "Most clicks" },
  { value: "alias", label: "Alias A–Z" },
];

export function getLinkStatus(link: Link, now: number): LinkStatus {
  if (link.expiresAt && new Date(link.expiresAt).getTime() <= now) {
    return "expired";
  }

  return link.isActive ? "active" : "inactive";
}

export function matchesFilter(link: Link, filter: LinkFilter, now: number): boolean {
  if (filter === "all") return true;
  if (filter === "protected") return link.isPasswordProtected;
  return getLinkStatus(link, now) === filter;
}

export function matchesSearch(link: Link, query: string): boolean {
  const q = query.trim().toLowerCase();
  if (!q) return true;

  return (
    link.originalUrl.toLowerCase().includes(q) ||
    link.shortCode.toLowerCase().includes(q)
  );
}

export function sortLinks(links: Link[], sort: LinkSort): Link[] {
  const sorted = [...links];

  switch (sort) {
    case "clicks":
      return sorted.sort((a, b) => b.clicks - a.clicks || compareNewest(a, b));
    case "alias":
      return sorted.sort((a, b) => a.shortCode.localeCompare(b.shortCode));
    default:
      return sorted.sort(compareNewest);
  }
}

export function filterLinks(
  links: Link[],
  options: { query: string; filter: LinkFilter; sort: LinkSort; now: number }
): Link[] {
  const visible = links.filter(
    (link) => matchesSearch(link, options.query) && matchesFilter(link, options.filter, options.now)
  );

  return sortLinks(visible, options.sort);
}

function compareNewest(a: Link, b: Link): number {
  return new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime();
}
