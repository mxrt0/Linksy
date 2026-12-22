import { useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { AuthCard, AuthNotice, authButtonClass, authInputClass, authLabelClass } from "../../components/auth/AuthCard";
import { useAuth } from "../../hooks/auth/useAuth";
import { useToast } from "../../hooks/toast/useToast";
import { authService } from "../../services/authService";
import { collectErrors } from "../../utils/fieldError";

export function ResetPasswordPage() {
  const [params] = useSearchParams();
  const userId = params.get("uid") ?? "";
  const token = params.get("token") ?? "";

  const { user, logout } = useAuth();
  const { showToast } = useToast();
  const navigate = useNavigate();

  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [fieldError, setFieldError] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);

  const mismatch = confirm.length > 0 && password !== confirm;

  const footer = (
    <p className="text-center text-white/35 text-sm">
      <Link to="/forgot-password" className="text-indigo-400 hover:text-indigo-300 transition">Request a new link</Link>
    </p>
  );

  if (!userId || !token) {
    return (
      <AuthCard title="Choose a new password" footer={footer}>
        <AuthNotice tone="error">This reset link is incomplete. Open the link from the email again, or request a new one.</AuthNotice>
      </AuthCard>
    );
  }

  const handleSubmit = async (e: React.SubmitEvent) => {
    e.preventDefault();
    if (!password || mismatch || isSaving) return;

    setIsSaving(true);
    setError(null);
    setFieldError(null);

    try {
      await authService.resetPassword({ userId, token, newPassword: password });
      // The reset ends every existing session, including one in this browser.
      if (user) await logout();
      showToast("Password changed. Sign in with your new password.", "success");
      navigate("/login", { replace: true });
    } catch (err: unknown) {
      const { fields, general } = collectErrors(err, ["newpassword"]);
      setFieldError(fields.newpassword ?? null);
      setError(general[0] ?? null);
      setIsSaving(false);
    }
  };

  return (
    <AuthCard title="Choose a new password" subtitle="This signs you out everywhere else." footer={footer}>
      <form onSubmit={handleSubmit} className="flex flex-col gap-4">
        <div>
          <label htmlFor="reset-password" className={authLabelClass}>New password</label>
          <input
            id="reset-password"
            type="password"
            autoComplete="new-password"
            autoFocus
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className={authInputClass}
          />
          {fieldError && <p className="mt-1.5 text-xs text-red-400">{fieldError}</p>}
        </div>

        <div>
          <label htmlFor="reset-confirm" className={authLabelClass}>Confirm new password</label>
          <input
            id="reset-confirm"
            type="password"
            autoComplete="new-password"
            value={confirm}
            onChange={(e) => setConfirm(e.target.value)}
            className={authInputClass}
          />
          {mismatch && <p className="mt-1.5 text-xs text-red-400">Passwords don't match.</p>}
        </div>

        {error && <AuthNotice tone="error">{error}</AuthNotice>}

        <button type="submit" disabled={!password || !confirm || mismatch || isSaving} className={authButtonClass}>
          {isSaving ? "Saving..." : "Set new password"}
        </button>
      </form>
    </AuthCard>
  );
}
