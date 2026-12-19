import type { ReactNode } from "react";

export type BreakdownItem = {
  key: string;
  label: string;
  count: number;
  icon?: ReactNode;
};

type BreakdownListProps = {
  title: string;
  items: BreakdownItem[];
  total: number;
  emptyText?: string;
};

export function BreakdownList({ title, items, total, emptyText }: BreakdownListProps) {
  return (
    <div className="mt-7">
      <div className="flex items-center justify-between mb-3">
        <p className="text-xs uppercase tracking-widest text-gray-400 dark:text-white/30">
          {title}
        </p>
      </div>

      {items.length === 0 ? (
        <p className="text-sm text-gray-400 dark:text-white/30">{emptyText ?? "No data yet"}</p>
      ) : (
        <div className="space-y-2">
          {items.map((item) => {
            const percentage = Math.round((item.count / (total || 1)) * 100);

            return (
              <div
                key={item.key}
                className="
                  p-3 rounded-xl
                  bg-gray-50 dark:bg-white/3
                  border border-gray-100 dark:border-white/5
                "
              >
                <div className="flex items-center justify-between gap-3 mb-2">
                  <div className="flex items-center gap-2 min-w-0">
                    {item.icon && (
                      <div className="
                        w-7 h-7 rounded-lg
                        flex items-center justify-center
                        bg-white dark:bg-white/5
                        border border-gray-200 dark:border-white/10
                        text-gray-500 dark:text-white/50
                        shrink-0
                      ">
                        {item.icon}
                      </div>
                    )}

                    <div className="min-w-0">
                      <p className="text-sm font-medium text-gray-800 dark:text-white/80 truncate" title={item.label}>
                        {item.label}
                      </p>
                      <p className="text-[11px] text-gray-400 dark:text-white/30">
                        {percentage}% of traffic
                      </p>
                    </div>
                  </div>

                  <span className="shrink-0 text-xs text-gray-400 dark:text-white/40">
                    {item.count} {item.count === 1 ? "click" : "clicks"}
                  </span>
                </div>

                <div className="h-1.5 rounded-full bg-gray-200 dark:bg-white/5 overflow-hidden">
                  <div
                    className="h-full rounded-full bg-indigo-500"
                    style={{ width: `${percentage}%` }}
                  />
                </div>
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}
