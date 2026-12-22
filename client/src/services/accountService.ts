import { apiFetch } from "../api/apiClient";
import { ApiError } from "../types/auth/ApiError";
import type { ChangePasswordRequest, ProfileSettings, UpdateProfileRequest } from "../types/auth/ProfileSettings";

export async function readApiErrors(res: Response, fallback: string): Promise<string[]> {
  const content = await res.json().catch(() => ({}));
  const errors: string[] = [];

  // ModelState validation returns a ProblemDetails-like object with errors: { Field: ["msg"] }
  // ServiceResult failures return { error: string, suggestions: string[] }
  if (content?.errors && typeof content.errors === "object" && !Array.isArray(content.errors)) {
    for (const key of Object.keys(content.errors)) {
      const vals = content.errors[key];
      if (Array.isArray(vals)) {
        for (const v of vals) {
          errors.push(`${key}:${v}`);
        }
      } else if (typeof vals === "string") {
        errors.push(`${key}:${vals}`);
      }
    }
  }

  if (Array.isArray(content?.errors)) {
    for (const e of content.errors) {
      if (typeof e === "string") errors.push(e);
    }
  }

  if (Array.isArray(content?.suggestions)) {
    for (const s of content.suggestions) {
      if (typeof s === "string") errors.push(s);
    }
  }

  if (errors.length === 0) {
    errors.push(typeof content?.error === "string" && content.error ? content.error : fallback);
  }

  return errors;
}

async function getProfile(): Promise<ProfileSettings> {
  const res = await apiFetch("/api/account/profile");

  if (!res.ok) {
    throw new ApiError("Failed to load profile", await readApiErrors(res, "Unable to load profile"));
  }

  return await res.json();
}

async function updateProfile(request: UpdateProfileRequest): Promise<ProfileSettings> {
  const res = await apiFetch("/api/account/profile", {
    method: "PUT",
    body: JSON.stringify(request)
  });

  if (!res.ok) {
    throw new ApiError("Failed to update profile", await readApiErrors(res, "Unable to update profile"));
  }

  return await res.json();
}

async function changePassword(request: ChangePasswordRequest): Promise<void> {
  const res = await apiFetch("/api/account/password", {
    method: "PUT",
    body: JSON.stringify(request)
  });

  if (!res.ok) {
    throw new ApiError("Failed to change password", await readApiErrors(res, "Unable to change password"));
  }
}

async function deleteAccount(password: string): Promise<void> {
  const res = await apiFetch("/api/account", {
    method: "DELETE",
    body: JSON.stringify({ password })
  });

  if (!res.ok) {
    const fallback = res.status === 429
      ? "Too many attempts. Please wait a minute and try again."
      : "Unable to delete your account";
    throw new ApiError("Failed to delete account", await readApiErrors(res, fallback));
  }
}

async function resendConfirmation(): Promise<void> {
  const res = await apiFetch("/api/account/resend-confirmation", { method: "POST" });

  if (!res.ok) {
    const fallback = res.status === 429
      ? "Too many attempts. Please wait a minute and try again."
      : "The confirmation email could not be sent.";
    throw new ApiError("Failed to resend confirmation", await readApiErrors(res, fallback));
  }
}

export const accountService = {
  getProfile,
  updateProfile,
  changePassword,
  deleteAccount,
  resendConfirmation
};
