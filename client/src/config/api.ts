export const API_URL: string = import.meta.env.VITE_API_URL ?? "";

const shortLinkOrigin = API_URL || window.location.origin;

export const SHORT_LINK_BASE = `${shortLinkOrigin}/r/`;

export const SHORT_LINK_LABEL = `${new URL(shortLinkOrigin).host}/r/`;

export const shortLinkUrl = (shortCode: string) => `${SHORT_LINK_BASE}${shortCode}`;
