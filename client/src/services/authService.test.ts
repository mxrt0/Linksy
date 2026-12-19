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
