import { TrafficSource } from "../../types/link/TrafficSource";

export function SourceIcon({ source }: { source: string }) {
  switch (source) {
    case TrafficSource.Google:
      return <img src="/google-icon.png" alt="" className="w-3.5 h-3.5 opacity-80" />;
    case TrafficSource.TwitterX:
      return <img src="/twitter-icon.png" alt="" className="w-3.5 h-3.5 opacity-80" />;
    case TrafficSource.Discord:
      return <img src="/discord-icon.png" alt="" className="w-3.5 h-3.5 opacity-80" />;
    case TrafficSource.QR:
      return <img src="/qr-code.png" alt="" className="w-3.5 h-3.5 opacity-80" />;
    case TrafficSource.Direct:
      return (
        <svg width="13" height="13" viewBox="0 0 16 16" fill="none" aria-hidden="true">
          <path d="M4 12L12 4M7 4h5v5" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
        </svg>
      );
    default:
      return (
        <svg width="13" height="13" viewBox="0 0 16 16" fill="none" aria-hidden="true">
          <circle cx="8" cy="8" r="5.5" stroke="currentColor" strokeWidth="1.4" />
        </svg>
      );
  }
}

export function DeviceIcon({ device }: { device: string }) {
  switch (device.toLowerCase()) {
    case "mobile":
      return (
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <rect x="7" y="2" width="10" height="20" rx="2" stroke="currentColor" strokeWidth="1.5" />
          <circle cx="12" cy="18" r="1" fill="currentColor" />
        </svg>
      );
    case "desktop":
      return (
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <rect x="3" y="4" width="18" height="12" rx="2" stroke="currentColor" strokeWidth="1.5" />
          <path d="M8 20h8" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" />
        </svg>
      );
    case "tablet":
      return (
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <rect x="5" y="2" width="14" height="20" rx="2" stroke="currentColor" strokeWidth="1.5" />
          <circle cx="12" cy="18" r="0.8" fill="currentColor" />
        </svg>
      );
    default:
      return (
        <svg width="14" height="14" viewBox="0 0 24 24" fill="none" aria-hidden="true">
          <circle cx="12" cy="12" r="8" stroke="currentColor" strokeWidth="1.5" />
        </svg>
      );
  }
}

export function SiteIcon() {
  return (
    <svg width="13" height="13" viewBox="0 0 16 16" fill="none" aria-hidden="true">
      <circle cx="8" cy="8" r="5.5" stroke="currentColor" strokeWidth="1.4" />
      <path d="M2.5 8h11M8 2.5c1.6 1.6 1.6 9.4 0 11M8 2.5c-1.6 1.6-1.6 9.4 0 11" stroke="currentColor" strokeWidth="1.2" />
    </svg>
  );
}
