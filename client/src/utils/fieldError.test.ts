import { describe, expect, it } from "vitest";
import { collectErrors, parseFieldError } from "./fieldError";
import { ApiError } from "../types/auth/ApiError";

describe("parseFieldError", () => {
  it("splits a field name from its message and lowercases the field", () => {
    expect(parseFieldError("DisplayName:Display name must be between 2 and 50 characters.")).toEqual({
      field: "displayname",
      message: "Display name must be between 2 and 50 characters.",
    });
  });

  it("understands the password fields the API reports", () => {
    expect(parseFieldError("currentPassword:Incorrect password.").field).toBe("currentpassword");
    expect(parseFieldError("newPassword:Passwords must have at least one digit.").field).toBe("newpassword");
  });

  it("keeps everything after the first colon, even when the message has colons of its own", () => {
    expect(parseFieldError("newPassword:Password must contain: a digit, a symbol.")).toEqual({
      field: "newpassword",
      message: "Password must contain: a digit, a symbol.",
    });
  });

  it("trims whitespace around the message", () => {
    expect(parseFieldError("newPassword:   too short  ").message).toBe("too short");
  });

  it("treats a message without a field prefix as a general error", () => {
    expect(parseFieldError("Something went wrong")).toEqual({ field: null, message: "Something went wrong" });
  });

  it("does not mistake an ordinary sentence containing a colon for a field", () => {
    expect(parseFieldError("Heads up: this failed")).toEqual({ field: null, message: "Heads up: this failed" });
  });
});

describe("collectErrors", () => {
  it("routes prefixed errors to known fields and keeps the rest general", () => {
    const err = new ApiError("Request failed", [
      "CurrentPassword: Incorrect password.",
      "NewPassword: Too short.",
      "Something else broke",
      "Unknown: not a field we show",
    ]);

    const result = collectErrors(err, ["currentpassword", "newpassword"]);

    expect(result.fields).toEqual({ currentpassword: "Incorrect password.", newpassword: "Too short." });
    expect(result.general).toEqual(["Something else broke", "not a field we show"]);
  });

  it("keeps only the first message for a field", () => {
    const err = { errors: ["DisplayName: First.", "DisplayName: Second."] };

    expect(collectErrors(err, ["displayname"]).fields.displayname).toBe("First.");
  });

  it("skips blank and non-string entries", () => {
    const err = { errors: ["", 42, null, "Real problem"] };

    expect(collectErrors(err, []).general).toEqual(["Real problem"]);
  });

  it("falls back to the error message for plain errors", () => {
    expect(collectErrors(new Error("Network down"), [])).toEqual({ fields: {}, general: ["Network down"] });
  });

  it("uses the fallback for anything else", () => {
    expect(collectErrors("weird", [], "Try again").general).toEqual(["Try again"]);
    expect(collectErrors(undefined, []).general).toEqual(["Something went wrong"]);
  });
});
