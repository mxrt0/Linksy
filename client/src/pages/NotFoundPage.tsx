import { Link } from "react-router-dom";
import { useAuth } from "../hooks/auth/useAuth";

export function NotFoundPage() {
  const { user } = useAuth();

  return (
    <div className="min-h-screen flex items-center justify-center bg-gray-50 dark:bg-[#0a0a0f] px-6">
      <div className="max-w-md w-full rounded-2xl border border-gray-200 dark:border-white/10 bg-white dark:bg-white/5 p-7 text-center">
        <p className="text-5xl font-semibold text-indigo-500 dark:text-indigo-400 mb-4">404</p>

        <h1 className="text-2xl font-semibold text-gray-900 dark:text-white">
          Page not found
        </h1>

        <p className="mt-3 text-sm text-gray-500 dark:text-white/50">
          There's nothing at this address. Check the URL, or head back.
        </p>

        <Link
          to={user ? "/dashboard" : "/"}
          className="inline-block mt-5 px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-sm font-medium transition"
        >
          {user ? "Go to Dashboard" : "Back Home"}
        </Link>
      </div>
    </div>
  );
}
