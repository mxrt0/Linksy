import { apiFetch } from "../api/apiClient";
import { ApiError } from "../types/auth/ApiError";
import type { LoginRequest } from "../types/auth/LoginRequest";
import type { RegisterRequest } from "../types/auth/RegisterRequest";
import type { User } from "../types/auth/User";
import { readApiErrors } from "./accountService";

async function readErrors(res: Response, fallback: string): Promise<string[]> {
    const body: unknown = await res.json().catch(() => null);

    if (Array.isArray(body)) {
        return body.map(String);
    }

    if (body && typeof body === "object" && "errors" in body && Array.isArray(body.errors)) {
        return body.errors.map(String);
    }

    return [fallback];
}

async function register(request: RegisterRequest): Promise<User> {
    const res = await apiFetch('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify(request)
    })

    if (!res.ok) {
        throw new ApiError("Register failed", await readErrors(res, "Registration failed. Please try again."));
    }

    return await res.json();
}

async function login(request: LoginRequest): Promise<User> {
    const res = await apiFetch('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify(request)
    })

    if (!res.ok) {
        throw new ApiError("Login failed", await readErrors(res, "Login failed. Please try again."));
    }

    return await res.json();
}

async function logout(): Promise<void> {
    await apiFetch('/api/auth/logout', {
        method: 'POST'
    })
}

async function me(): Promise<User> {
    const res = await apiFetch('/api/auth/me');
    
    if (res.ok) {
        return await res.json();
    }
    else {
        const content = await res.json() as { errors: string[] }; 
        throw new ApiError("User unauthenticated", content.errors);
    }
}

export interface AuthOptions {
    emailEnabled: boolean;
}

async function getOptions(): Promise<AuthOptions> {
    const res = await apiFetch('/api/auth/options');
    if (!res.ok) return { emailEnabled: false };
    return await res.json();
}

async function forgotPassword(email: string): Promise<void> {
    const res = await apiFetch('/api/auth/forgot-password', {
        method: 'POST',
        body: JSON.stringify({ email })
    });

    if (!res.ok) {
        const fallback = res.status === 429
            ? "Too many attempts. Please wait a minute and try again."
            : "The reset email could not be sent. Please try again.";
        throw new ApiError("Forgot password failed", await readApiErrors(res, fallback));
    }
}

async function resetPassword(request: { userId: string; token: string; newPassword: string }): Promise<void> {
    const res = await apiFetch('/api/auth/reset-password', {
        method: 'POST',
        body: JSON.stringify(request)
    });

    if (!res.ok) {
        const fallback = res.status === 429
            ? "Too many attempts. Please wait a minute and try again."
            : "The password could not be reset.";
        throw new ApiError("Reset password failed", await readApiErrors(res, fallback));
    }
}

async function confirmEmail(request: { userId: string; token: string }): Promise<void> {
    const res = await apiFetch('/api/auth/confirm-email', {
        method: 'POST',
        body: JSON.stringify(request)
    });

    if (!res.ok) {
        throw new ApiError("Confirm email failed", await readApiErrors(res, "This link is invalid or has expired."));
    }
}

export const authService = {
    register,
    login,
    logout,
    me,
    getOptions,
    forgotPassword,
    resetPassword,
    confirmEmail
}
