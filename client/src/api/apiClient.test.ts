import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { apiFetch } from "./apiClient";

describe("apiFetch", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    fetchMock.mockReset();
    fetchMock.mockResolvedValue(new Response("{}"));
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("always sends cookies so the HttpOnly session works", async () => {
    await apiFetch("/api/links");

    expect(fetchMock).toHaveBeenCalledOnce();
    expect(fetchMock.mock.calls[0][1].credentials).toBe("include");
  });

  it("sends JSON by default", async () => {
    await apiFetch("/api/links", { method: "POST", body: "{}" });

    const options = fetchMock.mock.calls[0][1];
    expect(options.method).toBe("POST");
    expect(options.headers["Content-Type"]).toBe("application/json");
  });

  it("lets callers add headers without losing the defaults", async () => {
    await apiFetch("/api/links", { headers: { "X-Test": "1" } });

    const headers = fetchMock.mock.calls[0][1].headers;
    expect(headers["X-Test"]).toBe("1");
    expect(headers["Content-Type"]).toBe("application/json");
  });

  it("returns the underlying response untouched", async () => {
    const response = new Response("hello", { status: 418 });
    fetchMock.mockResolvedValue(response);

    expect(await apiFetch("/anything")).toBe(response);
  });
});
