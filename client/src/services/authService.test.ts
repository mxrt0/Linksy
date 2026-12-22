import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "../types/auth/ApiError";
import { authService } from "./authService";

function respond(body: unknown, status = 200) {
  const payload = typeof body === "string" ? body : JSON.stringify(body);
  return new Response(payload, { status, headers: { "Content-Type": "application/json" } });
}

async function failureOf(promise: Promise<unknown>): Promise<ApiError> {
  try {
    await promise;
  } catch (error) {
    return error as ApiError;
  }
  throw new Error("Expected the call to fail.");
}

describe("authService", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  describe("login", () => {
    it("posts the credentials and returns the user", async () => {
      fetchMock.mockResolvedValue(respond({ username: "martin" }));

      const user = await authService.login({ email: "m@example.test", password: "Passw0rd!" });

      expect(user).toEqual({ username: "martin" });
      const [url, options] = fetchMock.mock.calls[0];
      expect(url).toBe("/api/auth/login");
      expect(options.method).toBe("POST");
      expect(JSON.parse(options.body)).toEqual({ email: "m@example.test", password: "Passw0rd!" });
    });

    it("shows the API's messages when the API answers with a list of errors", async () => {
      fetchMock.mockResolvedValue(respond(["Invalid email or password."], 400));

      const error = await failureOf(authService.login({ email: "a@b.test", password: "x" }));

      expect(error).toBeInstanceOf(ApiError);
      expect(error.errors).toEqual(["Invalid email or password."]);
    });

    it("shows the API's messages when the API answers with an errors object (rate limiting)", async () => {
      fetchMock.mockResolvedValue(
        respond({ success: false, error: "Too many requests.", errors: ["Too many requests. Please wait a minute and try again."] }, 429),
      );

      const error = await failureOf(authService.login({ email: "a@b.test", password: "x" }));

      expect(error.errors).toEqual(["Too many requests. Please wait a minute and try again."]);
    });

    it("falls back to a generic message when the body is not JSON", async () => {
      fetchMock.mockResolvedValue(respond("<html>Bad gateway</html>", 502));

      const error = await failureOf(authService.login({ email: "a@b.test", password: "x" }));

      expect(error.errors).toEqual(["Login failed. Please try again."]);
    });
  });

  describe("register", () => {
    it("posts the details and returns the new user", async () => {
      fetchMock.mockResolvedValue(respond({ username: "ada" }));

      const user = await authService.register({ username: "ada", email: "ada@example.test", password: "Passw0rd!" });

      expect(user).toEqual({ username: "ada" });
      expect(fetchMock.mock.calls[0][0]).toBe("/api/auth/register");
    });

    it("surfaces every Identity error", async () => {
      fetchMock.mockResolvedValue(respond(["Email is already taken.", "Password is too short."], 400));

      const error = await failureOf(authService.register({ username: "ada", email: "ada@example.test", password: "x" }));

      expect(error.errors).toEqual(["Email is already taken.", "Password is too short."]);
    });

    it("falls back to a generic message when the body is empty", async () => {
      fetchMock.mockResolvedValue(new Response(null, { status: 500 }));

      const error = await failureOf(authService.register({ username: "ada", email: "ada@example.test", password: "x" }));

      expect(error.errors).toEqual(["Registration failed. Please try again."]);
    });
  });
});

describe("authService account recovery", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("reports email as unavailable when the options request fails", async () => {
    fetchMock.mockResolvedValue(new Response("", { status: 500 }));

    expect(await authService.getOptions()).toEqual({ emailEnabled: false });
  });

  it("posts the email for a reset link", async () => {
    fetchMock.mockResolvedValue(respond({ message: "ok" }));

    await authService.forgotPassword("m@example.test");

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe("/api/auth/forgot-password");
    expect(init.method).toBe("POST");
    expect(JSON.parse(init.body)).toEqual({ email: "m@example.test" });
  });

  it("explains when email isn't set up", async () => {
    fetchMock.mockResolvedValue(respond({ success: false, error: "Email isn't set up on this site yet, so this can't be sent." }, 503));

    const error = await failureOf(authService.forgotPassword("m@example.test"));

    expect(error.errors).toEqual(["Email isn't set up on this site yet, so this can't be sent."]);
  });

  it("surfaces password rules from a reset as field errors", async () => {
    fetchMock.mockResolvedValue(respond({ success: false, error: "Too short", suggestions: ["newpassword:Passwords must be at least 8 characters."] }, 400));

    const error = await failureOf(authService.resetPassword({ userId: "u", token: "t", newPassword: "abc" }));

    expect(error.errors).toEqual(["newpassword:Passwords must be at least 8 characters."]);
  });

  it("sends the user id and token to confirm an email", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));

    await authService.confirmEmail({ userId: "u-1", token: "abc_-" });

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe("/api/auth/confirm-email");
    expect(JSON.parse(init.body)).toEqual({ userId: "u-1", token: "abc_-" });
  });
});
