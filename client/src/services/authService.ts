import { apiFetch } from "../api/apiClient";
import { ApiError } from "../types/auth/ApiError";
import type { LoginRequest } from "../types/auth/LoginRequest";
import type { RegisterRequest } from "../types/auth/RegisterRequest";
import type { User } from "../types/auth/User";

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

export const authService = {
    register,
    login,
    logout,
    me
}
