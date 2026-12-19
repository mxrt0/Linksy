import type { BreakdownStat, DeviceStat, ReferrerStat } from "./AnalyticsStatTypes";

export type AnalyticsSummary = {
    linkId: string;
    totalClicks: number;
    uniqueVisitors: number;
    clicksByDay: {
      date: string;
      count: number; }[];
    referrers: ReferrerStat[];
    devices: DeviceStat[];
    browsers: BreakdownStat[];
    operatingSystems: BreakdownStat[];
    topSites: BreakdownStat[];
}
