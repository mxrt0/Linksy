import { useParams } from "react-router-dom";
import { useState, type FormEvent } from "react";
import { linkService } from "../../services/linkService";
import { shortLinkUrl } from "../../config/api";

export function LinkPasswordPage() {
  const { code } = useParams();
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  if (!code) return null;

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!password || loading) return;

    setLoading(true);
    setError(null);

    try {
      const res = await linkService.checkPassword(code, password);

      if (res.success) {
        window.location.href = shortLinkUrl(code);
        return;
      }

      setError(res.error);
    } catch {
      setError("Something went wrong. Please try again.");
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center bg-gray-50 dark:bg-[#0a0a0f] px-4">
      <form
        onSubmit={handleSubmit}
        className="w-full max-w-sm p-6 rounded-xl border border-gray-200 dark:border-white/10 bg-white dark:bg-white/5"
      >
        <h1 className="text-lg font-semibold text-gray-900 dark:text-white mb-2">
          Protected Link
        </h1>

        <label htmlFor="link-password" className="block text-sm text-gray-400 dark:text-white/40 mb-4">
          Enter password to continue
        </label>

        <input
          id="link-password"
          type="password"
          autoFocus
          autoComplete="off"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          className="w-full px-3 py-2 rounded-lg bg-gray-50 dark:bg-white/5 border border-gray-200 dark:border-white/10 text-sm text-gray-900 dark:text-white outline-none focus:border-indigo-500/60"
        />

        {error && (
          <p role="alert" className="text-red-400 text-xs mt-2">{error}</p>
        )}

        <button
          type="submit"
          disabled={loading || !password}
          className="w-full mt-4 px-3 py-2 rounded-lg cursor-pointer
           bg-indigo-500 text-white text-sm
            font-medium hover:bg-indigo-600 transition
            disabled:opacity-50 disabled:cursor-not-allowed"
        >
          {loading ? "Checking..." : "Continue"}
        </button>
      </form>
    </div>
  );
}
