import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "../types/auth/ApiError";
import { accountService, readApiErrors } from "./accountService";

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

describe("readApiErrors", () => {
  it("flattens validation errors into field-prefixed messages", async () => {
    const errors = await readApiErrors(respond({ errors: { DisplayName: ["Too short.", "Bad."] } }, 400), "fallback");
    expect(errors).toEqual(["DisplayName:Too short.", "DisplayName:Bad."]);
  });

  it("returns service suggestions", async () => {
    const errors = await readApiErrors(respond({ error: "Nope", suggestions: ["password:Incorrect password."] }, 400), "fallback");
    expect(errors).toEqual(["password:Incorrect password."]);
  });

  it("falls back to the error message, then to the fallback", async () => {
    expect(await readApiErrors(respond({ error: "Not allowed" }, 400), "fallback")).toEqual(["Not allowed"]);
    expect(await readApiErrors(new Response("", { status: 500 }), "fallback")).toEqual(["fallback"]);
  });
});

describe("accountService.deleteAccount", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("sends the password with a DELETE to the account endpoint", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));

    await accountService.deleteAccount("my-password");

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe("/api/account");
    expect(init).toMatchObject({ method: "DELETE", credentials: "include" });
    expect(JSON.parse(init.body)).toEqual({ password: "my-password" });
  });

  it("surfaces a wrong password as a field error", async () => {
    fetchMock.mockResolvedValue(respond({ success: false, error: "Incorrect password.", suggestions: ["password:Incorrect password."] }, 400));

    const error = await failureOf(accountService.deleteAccount("nope"));

    expect(error).toBeInstanceOf(ApiError);
    expect(error.errors).toEqual(["password:Incorrect password."]);
  });

  it("explains rate limiting", async () => {
    fetchMock.mockResolvedValue(new Response("", { status: 429 }));

    const error = await failureOf(accountService.deleteAccount("nope"));

    expect(error.errors[0]).toMatch(/Too many attempts/);
  });
});

describe("accountService.resendConfirmation", () => {
  const fetchMock = vi.fn();

  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal("fetch", fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("posts to the resend endpoint", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 204 }));

    await accountService.resendConfirmation();

    const [url, init] = fetchMock.mock.calls[0];
    expect(url).toBe("/api/account/resend-confirmation");
    expect(init.method).toBe("POST");
  });

  it("passes on the server's reason", async () => {
    fetchMock.mockResolvedValue(respond({ success: false, error: "Your email address is already confirmed." }, 400));

    const error = await failureOf(accountService.resendConfirmation());

    expect(error.errors).toEqual(["Your email address is already confirmed."]);
  });
});
