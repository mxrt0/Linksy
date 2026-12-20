import { useMemo, useState } from "react";
import { useLinks } from "../../hooks/links/useLinks";
import { useAnalytics } from "../../hooks/links/useAnalytics";
import { StatCard } from "../../components/StatCard";
import {
  ResponsiveContainer,
  LineChart,
  Line,
  XAxis,
  YAxis,
  Tooltip,
  CartesianGrid
} from "recharts";
import type { AnalyticsRange } from "../../types/link/Range";
import { useParams } from "react-router-dom";
import { BreakdownList } from "../../components/analytics/BreakdownList";
import { DeviceIcon, SiteIcon, SourceIcon } from "../../components/analytics/BreakdownIcons";
import { analyticsService } from "../../services/analyticsService";
import { useToast } from "../../hooks/toast/useToast";

export function AnalyticsPage() {
  const { links } = useLinks();

  const { code } = useParams();
  const [picked, setPicked] = useState<{ code: string | undefined; id: string } | null>(null);

  const selectedId = useMemo(() => {
    if (picked && picked.code === code && links.some((l) => l.id === picked.id)) {
      return picked.id;
    }

    const fromUrl = code ? links.find((l) => l.shortCode === code) : undefined;

    return (fromUrl ?? links[0])?.id;
  }, [picked, code, links]);

  const setSelectedId = (id: string) => setPicked({ code, id });

  const [range, setRange] = useState<AnalyticsRange>(30);
  const { data, loading } = useAnalytics(selectedId, range);
  const { showToast } = useToast();
  const [exporting, setExporting] = useState(false);

  const selectedLink = useMemo(() => {
    return links.find((l) => l.id === selectedId) ?? null;
  }, [links, selectedId]);

  const topLink = useMemo(() => {
  if (!links.length) return null;

  return [...links].sort((a, b) => b.clicks - a.clicks)[0];
}, [links]);

  const avgDailyClicks = useMemo(() => {
    if (!data?.clicksByDay.length) return 0;

    const total = data.clicksByDay.reduce((sum, d) => sum + d.count, 0);

    return Math.round(total / data.clicksByDay.length);
  }, [data]);

  const peakDay = useMemo(() => {
    if (!data?.clicksByDay.length) return null;

    return [...data.clicksByDay].sort((a, b) => b.count - a.count)[0];
  }, [data]);

  const handleExport = async () => {
    if (!selectedLink) return;

    setExporting(true);

    try {
      const ok = await analyticsService.exportCsv(selectedLink.id, selectedLink.shortCode, range);
      if (!ok) {
        showToast("Could not export clicks", "error");
      }
    } catch {
      showToast("Could not export clicks", "error");
    } finally {
      setExporting(false);
    }
  };

  return (
    <div className="min-h-screen bg-gray-50 dark:bg-[#0a0a0f]">
      <main className="max-w-5xl mx-auto px-4 md:px-6 py-8">

        {/* Header */}
        <div className="mb-8">
          <p className="text-[11px] uppercase cursor-default tracking-widest text-indigo-500 dark:text-indigo-400 mb-2">
            Analytics
          </p>

          <h1 className="text-3xl font-semibold cursor-default text-gray-900 dark:text-white">
            Insights into your links
          </h1>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 mb-6">

          <StatCard
            label="Top performing link"
            value={topLink ? topLink.shortCode : "—"}
            subValue={topLink ? `${topLink.clicks} clicks` : "—"}
          />

          <StatCard
            label="Peak traffic day"
            value={
              peakDay
                ? new Date(peakDay.date).toLocaleDateString(undefined, {
                    month: "short",
                    day: "numeric"
                  })
                : "—"
            }
            subValue={peakDay ? peakDay.count + " clicks" : undefined}
          />

          <StatCard
            label="Average daily clicks"
            value={avgDailyClicks}
            subValue={range === 365 ? "Last 12 months" : `${range}-day window`}
          />

        </div>
        
        {/* Main layout */}
        <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">

          {/* Left: list of links */}
          <div className="lg:col-span-1 min-w-0 bg-white dark:bg-white/5 border border-gray-200 dark:border-white/10 rounded-xl overflow-hidden">
            <div className="p-3 border-b cursor-default border-gray-100 dark:border-white/10 text-xs text-gray-400 dark:text-white/40 uppercase tracking-widest">
              Links
            </div>

            <div className="max-h-48 lg:max-h-130 overflow-y-auto">
              {links.map((link) => (
                <button
                  key={link.id}
                  onClick={() => setSelectedId(link.id)}
                  className={`cursor-pointer
                    w-full text-left px-3 py-2 text-sm transition
                    hover:bg-gray-50 dark:hover:bg-white/5
                    ${selectedId === link.id ? "bg-indigo-500/10 text-indigo-600 dark:text-indigo-400" : "text-gray-700 dark:text-white/70"}
                  `}
                >
                  <div className="truncate font-medium">
                    {link.shortCode}
                  </div>
                  <div className="text-xs text-gray-400 dark:text-white/30">
                    {link.clicks} clicks
                  </div>
                </button>
              ))}
            </div>
          </div>

          {/* Right: analytics panel */}
          <div className="lg:col-span-2 min-w-0 bg-white dark:bg-white/5 border border-gray-200 dark:border-white/10 rounded-xl p-4 sm:p-5">

            {!selectedLink ? (
              <div className="text-sm text-gray-400 text-center dark:text-white/30">
                Select a link to view analytics
              </div>
            ) : loading ? (
                <div>Loading analytics...</div>
            ) : (
              <>
                <div className="flex flex-wrap items-center justify-between gap-3 mb-5">
                  <div>
                    <p className="text-xs uppercase tracking-widest text-gray-400 dark:text-white/30">
                      Click activity
                    </p>

                    <p className="text-2xl font-semibold text-gray-900 dark:text-white">
                      {data?.totalClicks ?? 0}
                    </p>

                    <p className="text-xs text-gray-400 dark:text-white/40">
                      {(data?.uniqueVisitors ?? 0).toLocaleString()} unique {data?.uniqueVisitors === 1 ? "visitor" : "visitors"}
                    </p>
                  </div>

                  <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={handleExport}
                    disabled={exporting || !data?.totalClicks}
                    title={data?.totalClicks ? "Download this period's clicks as CSV" : "No clicks to export"}
                    className="
                      flex items-center gap-1.5 px-3 py-2 rounded-xl text-xs font-medium transition cursor-pointer
                      bg-white dark:bg-white/5
                      border border-gray-200 dark:border-white/10
                      text-gray-600 dark:text-white/60
                      hover:text-gray-900 dark:hover:text-white hover:border-gray-300 dark:hover:border-white/20
                      disabled:opacity-40 disabled:cursor-not-allowed
                    "
                  >
                    <svg width="12" height="12" viewBox="0 0 16 16" fill="none" aria-hidden="true">
                      <path d="M8 2.5v7.5M4.5 6.5 8 10l3.5-3.5M3 13h10" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
                    </svg>
                    {exporting ? "Exporting..." : "Export CSV"}
                  </button>

                  <div className="
                    flex items-center gap-1 p-1 rounded-xl
                    bg-gray-100 dark:bg-white/5
                    border border-gray-200 dark:border-white/10
                  ">
                    {[7, 30, 90, 365].map((d) => (
                      <button
                        key={d}
                        onClick={() => setRange(d as AnalyticsRange)}
                        className={`
                          px-3 py-1.5 rounded-lg text-xs font-medium transition-all cursor-pointer
                          ${
                            range === d
                              ? "bg-white dark:bg-white/10 text-gray-900 dark:text-white shadow-sm"
                              : "text-gray-500 dark:text-white/40 hover:text-gray-900 dark:hover:text-white"
                          }
                        `}
                      >
                        {d === 365 ? "1Y" : `${d}D`}
                      </button>
                    ))}
                </div>
                </div>

              </div>             

                {!data?.clicksByDay.length 
                  ? "No analytics data yet"
                : 
                <div className="h-64">
                  <ResponsiveContainer width="100%" height="100%">
                    <LineChart data={data?.clicksByDay}>

                      <CartesianGrid
                        vertical={false}
                        strokeDasharray="3 3"
                        stroke="rgba(255,255,255,0.05)"
                      />

                      <XAxis
                        dataKey="date"
                        tickFormatter={(value) =>
                          new Date(value).toLocaleDateString(undefined, {
                            month: "short",
                            day: "numeric"
                          })
                        }
                        tick={{
                          fill: "#9ca3af",
                          fontSize: 11
                        }}
                        axisLine={false}
                        tickLine={false}
                      />

                      <YAxis
                        tick={{
                          fill: "#9ca3af",
                          fontSize: 11
                        }}
                        axisLine={false}
                        tickLine={false}
                        allowDecimals={false}
                      />

                      <Tooltip
                        contentStyle={{
                          background: "#111118",
                          border: "1px solid rgba(255,255,255,0.08)",
                          borderRadius: "12px",
                          fontSize: "12px"
                        }}
                        labelFormatter={(value) =>
                          new Date(value).toLocaleDateString()
                        }
                      />

                      <Line
                        type="monotone"
                        dataKey="count"
                        stroke="#6366f1"
                        strokeWidth={2.5}
                        dot={false}
                        activeDot={{
                          r: 5,
                          strokeWidth: 0,
                          fill: "#818cf8"
                        }}
                        animationDuration={450}
                      />

                    </LineChart>
                  </ResponsiveContainer>
                </div>               
              }
                {!!data?.totalClicks && (
                  <>
                  <BreakdownList
                    title="Traffic sources"
                    total={data?.totalClicks ?? 0}
                    items={(data?.referrers ?? []).map((r) => ({
                      key: r.source,
                      label: r.source,
                      count: r.count,
                      icon: <SourceIcon source={r.source} />
                    }))}
                  />
  
                  <BreakdownList
                    title="Top sites"
                    total={data?.totalClicks ?? 0}
                    emptyText="No referring websites in this period"
                    items={(data?.topSites ?? []).map((s) => ({
                      key: s.name,
                      label: s.name,
                      count: s.count,
                      icon: <SiteIcon />
                    }))}
                  />
  
                  <BreakdownList
                    title="Devices"
                    total={data?.totalClicks ?? 0}
                    items={(data?.devices ?? []).map((d) => ({
                      key: d.device,
                      label: d.device,
                      count: d.count,
                      icon: <DeviceIcon device={d.device} />
                    }))}
                  />
  
                  <div className="grid sm:grid-cols-2 gap-x-4">
                    <BreakdownList
                      title="Browsers"
                      total={data?.totalClicks ?? 0}
                      items={(data?.browsers ?? []).map((b) => ({
                        key: b.name,
                        label: b.name,
                        count: b.count
                      }))}
                    />
  
                    <BreakdownList
                      title="Operating systems"
                      total={data?.totalClicks ?? 0}
                      items={(data?.operatingSystems ?? []).map((o) => ({
                        key: o.name,
                        label: o.name,
                        count: o.count
                      }))}
                    />
                  </div>
                  </>
                )}
               </>
            )}
          </div>

        </div>
      </main>
    </div>
  );
}