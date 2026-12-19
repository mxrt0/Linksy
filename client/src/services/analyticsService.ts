import { apiFetch } from "../api/apiClient";
import type { AnalyticsSummary } from "../types/link/AnalyticsSummary";
import type { AnalyticsRange } from "../types/link/Range";
import type { ServiceResult } from "../types/services/ServiceResult";

async function getAnalytics(
    linkId: string,
    range?: AnalyticsRange)
: Promise<ServiceResult<AnalyticsSummary>> {

    const daysQuery = range ? `?days=${range}` : '';
    const res = await apiFetch(`/api/analytics/${linkId}${daysQuery}`);

    if (!res.ok) {
        return await res.json();
    }

    const data = await res.json() as AnalyticsSummary;

    return {
        success: true,
        data
    }
}

export function exportFileName(shortCode: string, range: AnalyticsRange) {
    const safeCode = shortCode.replace(/[^A-Za-z0-9_-]/g, "-");
    return `linksy-${safeCode}-${range}d.csv`;
}

async function exportCsv(linkId: string, shortCode: string, range: AnalyticsRange): Promise<boolean> {
    const res = await apiFetch(`/api/analytics/${linkId}/export?days=${range}`);

    if (!res.ok) {
        return false;
    }

    const blob = await res.blob();
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");

    anchor.href = url;
    anchor.download = exportFileName(shortCode, range);
    document.body.appendChild(anchor);
    anchor.click();
    anchor.remove();
    URL.revokeObjectURL(url);

    return true;
}

export const analyticsService = {
    getAnalytics,
    exportCsv
}
