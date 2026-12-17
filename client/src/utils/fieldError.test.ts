import { describe, expect, it } from "vitest";
import { parseFieldError } from "./fieldError";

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
