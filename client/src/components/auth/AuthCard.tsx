import type { ReactNode } from "react";

interface Props {
  title: string;
  subtitle?: string;
  children: ReactNode;
  footer?: ReactNode;
}

/** The centred card used by the sign-in, sign-up and account-recovery pages. */
export function AuthCard({ title, subtitle, children, footer }: Props) {
  return (
    <div className="min-h-screen bg-[#0a0a0f] flex items-center justify-center px-4">
      <div className="w-full max-w-md bg-white/3 border border-white/10 rounded-2xl p-6 sm:p-8">
        <div className="flex items-center gap-2 mb-7">
          <div className="w-7 h-7 rounded-lg bg-indigo-500 flex items-center justify-center">
            <svg width="14" height="14" viewBox="0 0 14 14" fill="none" aria-hidden="true">
              <path d="M2 7h6M6 4l3 3-3 3" stroke="white" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </div>
          <span className="text-white font-semibold text-lg tracking-tight">Linksy</span>
        </div>

        <h1 className="text-white text-2xl font-semibold tracking-tight mb-1">{title}</h1>
        {subtitle && <p className="text-white/40 text-sm mb-6">{subtitle}</p>}

        {children}

        {footer && <div className="border-t border-white/[0.07] mt-6 pt-5">{footer}</div>}
      </div>
    </div>
  );
}

export const authInputClass =
  "w-full px-3 py-2 rounded-lg bg-white/5 border border-white/10 text-white text-sm placeholder-white/20 outline-none focus:border-indigo-500 focus:bg-indigo-500/10 transition";

export const authLabelClass = "block text-white/50 text-xs uppercase tracking-wider mb-1.5";

export const authButtonClass =
  "w-full cursor-pointer mt-1 py-2.5 rounded-lg bg-indigo-600 hover:bg-indigo-500 text-white text-sm font-medium transition disabled:opacity-40 disabled:cursor-not-allowed disabled:hover:bg-indigo-600";

export function AuthNotice({ tone, children }: { tone: "error" | "success" | "info"; children: ReactNode }) {
  const styles = {
    error: "bg-red-500/10 border-red-500/30 text-red-400",
    success: "bg-green-500/10 border-green-500/30 text-green-400",
    info: "bg-indigo-500/10 border-indigo-500/30 text-indigo-300",
  }[tone];

  return (
    <div role={tone === "error" ? "alert" : "status"} className={`border rounded-lg px-3 py-2.5 text-sm ${styles}`}>
      {children}
    </div>
  );
}
