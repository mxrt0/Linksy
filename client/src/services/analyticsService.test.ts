import { afterEach, beforeEach, describe, expect, it, vi, type MockInstance } from "vitest";
import { analyticsService, exportFileName } from "./analyticsService";

describe("exportFileName", () => {
  it("names the file after the alias and range", () => {
    expect(exportFileName("launch-page", 30)).toBe("linksy-launch-page-30d.csv");
  });

  it("replaces characters that are unsafe in file names", () => {
    expect(exportFileName("a/b\\c:d", 7)).toBe("linksy-a-b-c-d-7d.csv");
  });
});

describe("analyticsService.exportCsv", () => {
  const fetchMock = vi.fn();
  let clickSpy: MockInstance<() => void>;
  const clicked = () => clickSpy.mock.contexts[0] as HTMLAnchorElement | undefined;

  beforeEach(() => {
    vi.stubGlobal("fetch", fetchMock);
    URL.createObjectURL = vi.fn(() => "blob:csv");
    URL.revokeObjectURL = vi.fn();
    clickSpy = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => {});
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
    fetchMock.mockReset();
  });

  it("downloads the CSV for the chosen range", async () => {
    fetchMock.mockResolvedValue(new Response("clicked_at_utc\r\n", { status: 200 }));

    const ok = await analyticsService.exportCsv("link-1", "launch", 90);

    expect(ok).toBe(true);
    expect(fetchMock.mock.calls[0][0]).toBe("/api/analytics/link-1/export?days=90");
    expect(fetchMock.mock.calls[0][1]).toMatchObject({ credentials: "include" });
    expect(clicked()?.download).toBe("linksy-launch-90d.csv");
    expect(clicked()?.href).toBe("blob:csv");
    expect(URL.revokeObjectURL).toHaveBeenCalledWith("blob:csv");
    expect(document.querySelector("a[download]")).toBeNull();
  });

  it("reports failure without downloading anything", async () => {
    fetchMock.mockResolvedValue(new Response("{}", { status: 404 }));

    const ok = await analyticsService.exportCsv("link-1", "launch", 30);

    expect(ok).toBe(false);
    expect(clickSpy).not.toHaveBeenCalled();
  });
});
