import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { AuthCard, AuthNotice, authButtonClass } from "../../components/auth/AuthCard";
import { useAuth } from "../../hooks/auth/useAuth";
import { accountService } from "../../services/accountService";
import { authService } from "../../services/authService";
import { collectErrors } from "../../utils/fieldError";

type Outcome = { key: string; ok: boolean; message?: string };

export function ConfirmEmailPage() {
  const [params] = useSearchParams();
  const userId = params.get("uid") ?? "";
  const token = params.get("token") ?? "";
  const key = `${userId}:${token}`;
  const complete = !!userId && !!token;

  const { user, refreshProfile } = useAuth();
  const [outcome, setOutcome] = useState<Outcome | null>(null);
  const [resent, setResent] = useState<"idle" | "sending" | "sent" | string>("idle");

  useEffect(() => {
    if (!complete) return;
    let cancelled = false;

    authService.confirmEmail({ userId, token })
      .then(() => {
        if (cancelled) return;
        setOutcome({ key, ok: true });
        refreshProfile().catch(() => undefined);
      })
      .catch((err: unknown) => {
        if (!cancelled) setOutcome({ key, ok: false, message: collectErrors(err, []).general[0] });
      });

    return () => { cancelled = true; };
  }, [complete, key, userId, token, refreshProfile]);

  const current = outcome?.key === key ? outcome : null;

  const resend = async () => {
    setResent("sending");
    try {
      await accountService.resendConfirmation();
      setResent("sent");
    } catch (err: unknown) {
      setResent(collectErrors(err, []).general[0] ?? "The email could not be sent.");
    }
  };

  const next = (
    <Link to={user ? "/dashboard" : "/login"} className={`${authButtonClass} block text-center`}>
      {user ? "Go to dashboard" : "Sign in"}
    </Link>
  );

  if (complete && !current) {
    return (
      <AuthCard title="Confirming your email">
        <p className="text-white/50 text-sm" role="status">One moment...</p>
      </AuthCard>
    );
  }

  if (current?.ok) {
    return (
      <AuthCard title="Email confirmed">
        <div className="flex flex-col gap-4">
          <AuthNotice tone="success">Thanks, your email address is confirmed.</AuthNotice>
          {next}
        </div>
      </AuthCard>
    );
  }

  return (
    <AuthCard title="Link didn't work">
      <div className="flex flex-col gap-4">
        <AuthNotice tone="error">
          {complete
            ? current?.message ?? "This link is invalid or has expired."
            : "This confirmation link is incomplete. Open the link from the email again."}
        </AuthNotice>

        {user ? (
          <>
            {resent === "sent" ? (
              <AuthNotice tone="success">A new confirmation link is on its way.</AuthNotice>
            ) : (
              <button type="button" onClick={resend} disabled={resent === "sending"} className={authButtonClass}>
                {resent === "sending" ? "Sending..." : "Send a new link"}
              </button>
            )}
            {resent !== "idle" && resent !== "sending" && resent !== "sent" && (
              <AuthNotice tone="error">{resent}</AuthNotice>
            )}
          </>
        ) : (
          <p className="text-white/40 text-sm">Sign in and you can send a new link from your account settings.</p>
        )}

        {next}
      </div>
    </AuthCard>
  );
}
