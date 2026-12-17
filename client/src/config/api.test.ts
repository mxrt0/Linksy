import { afterEach, describe, expect, it, vi } from "vitest";

async function loadConfig(apiUrl?: string) {
  vi.resetModules();
  vi.unstubAllEnvs();

  if (apiUrl !== undefined) {
    vi.stubEnv("VITE_API_URL", apiUrl);
  }

  return await import("./api");
}

describe("api config", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
  });

  it("uses same-origin requests when no API url is configured", async () => {
    const config = await loadConfig();

    expect(config.API_URL).toBe("");
    expect(config.SHORT_LINK_BASE).toBe(`${window.location.origin}/r/`);
  });

  it("points short links at the configured API origin", async () => {
    const config = await loadConfig("https://api.example.com");

    expect(config.API_URL).toBe("https://api.example.com");
    expect(config.SHORT_LINK_BASE).toBe("https://api.example.com/r/");
    expect(config.shortLinkUrl("abc123")).toBe("https://api.example.com/r/abc123");
  });

  it("labels short links with the host, without a scheme", async () => {
    const config = await loadConfig("https://api.example.com");

    expect(config.SHORT_LINK_LABEL).toBe("api.example.com/r/");
  });

  it("keeps a port in the label for local development", async () => {
    const config = await loadConfig("http://localhost:5090");

    expect(config.SHORT_LINK_LABEL).toBe("localhost:5090/r/");
  });

  it("derives the app domain from the short link label", async () => {
    vi.resetModules();
    vi.stubEnv("VITE_API_URL", "https://links.example.com");

    const { APP_DOMAIN } = await import("./app");

    expect(APP_DOMAIN).toBe("links.example.com/r");
  });
});
