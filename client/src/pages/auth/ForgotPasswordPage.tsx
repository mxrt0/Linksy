import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { AuthCard, AuthNotice, authButtonClass, authInputClass, authLabelClass } from "../../components/auth/AuthCard";
import { authService } from "../../services/authService";
import { collectErrors } from "../../utils/fieldError";

export function ForgotPasswordPage() {
  const [email, setEmail] = useState("");
  const [emailEnabled, setEmailEnabled] = useState<boolean | null>(null);
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [isSending, setIsSending] = useState(false);

  useEffect(() => {
    let cancelled = false;
    authService.getOptions().then((options) => {
      if (!cancelled) setEmailEnabled(options.emailEnabled);
    });
    return () => { cancelled = true; };
  }, []);

  const handleSubmit = async (e: React.SubmitEvent) => {
    e.preventDefault();
    if (!email.trim() || isSending) return;

    setIsSending(true);
    setError(null);

    try {
      await authService.forgotPassword(email.trim());
      setSent(true);
    } catch (err: unknown) {
      setError(collectErrors(err, []).general[0] ?? "Something went wrong. Please try again.");
    } finally {
      setIsSending(false);
    }
  };

  const footer = (
    <p className="text-center text-white/35 text-sm">
      Remembered it?{" "}
      <Link to="/login" className="text-indigo-400 hover:text-indigo-300 transition">Back to sign in</Link>
    </p>
  );

  if (emailEnabled === false) {
    return (
      <AuthCard title="Reset your password" footer={footer}>
        <AuthNotice tone="info">
          Password reset needs email, and this demo doesn't have an email provider set up yet,
          so reset links can't be sent right now.
        </AuthNotice>
      </AuthCard>
    );
  }

  if (sent) {
    return (
      <AuthCard title="Check your inbox" footer={footer}>
        <AuthNotice tone="success">
          If <strong>{email.trim()}</strong> has a Linksy account, a reset link is on its way.
          It works once and expires in 2 hours.
        </AuthNotice>
      </AuthCard>
    );
  }

  return (
    <AuthCard
      title="Reset your password"
      subtitle="Enter the email you signed up with and we'll send you a link to choose a new password."
      footer={footer}
    >
      <form onSubmit={handleSubmit} className="flex flex-col gap-4">
        <div>
          <label htmlFor="forgot-email" className={authLabelClass}>Email</label>
          <input
            id="forgot-email"
            type="email"
            autoComplete="email"
            autoFocus
            placeholder="john@example.com"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className={authInputClass}
          />
        </div>

        {error && <AuthNotice tone="error">{error}</AuthNotice>}

        <button type="submit" disabled={!email.trim() || isSending || emailEnabled === null} className={authButtonClass}>
          {isSending ? "Sending..." : "Send reset link"}
        </button>
      </form>
    </AuthCard>
  );
}
