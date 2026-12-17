import { describe, expect, it } from "vitest";
import { EXPIRY_OPTIONS } from "./Expiry";

describe("expiry options", () => {
  it("only offers values the API understands", () => {
    expect(EXPIRY_OPTIONS.map((option) => option.value)).toEqual(["never", "1day", "7days", "30days"]);
  });

  it("starts with no expiry", () => {
    expect(EXPIRY_OPTIONS[0].value).toBe("never");
  });

  it("gives every option a readable label", () => {
    for (const option of EXPIRY_OPTIONS) {
      expect(option.label.trim()).not.toBe("");
    }
  });
});
