import { useEffect, useMemo, useRef, useState } from "react";
import { StatCard } from "../../components/StatCard";
import { useLinks } from "../../hooks/links/useLinks";
import { useDebounce } from "../../hooks/dashboard/useDebounce";
import { SHORT_LINK_LABEL, shortLinkUrl } from "../../config/api";
import { ConfirmModal } from "../../components/ConfirmModal";
import { useToast } from "../../hooks/toast/useToast";
import type { Link } from "../../types/link/Link";
import { useNavigate } from "react-router-dom";
import { QrModal } from "../../components/QrModal";
import { EditLinkModal } from "../../components/EditLinkModal";
import {
  LINK_FILTERS,
  LINK_SORTS,
  filterLinks,
  getLinkStatus,
  type LinkFilter,
  type LinkSort,
} from "../../utils/linkFilters";

export function DashboardPage() {
  const {
    links,
    loading,
    error,
    toggleActive,
    update,
    remove,
    restore,
  } = useLinks();
  
  const { showToast } = useToast();
  const navigate = useNavigate();

  const [search, setSearch] = useState("");
  const [currentTime, setCurrentTime] = useState(() => Date.now());
  const debouncedSearch = useDebounce(search, 250);
  const isSearching = search !== debouncedSearch;
  const [statusFilter, setStatusFilter] = useState<LinkFilter>("all");
  const [sort, setSort] = useState<LinkSort>("newest");

  const [openMenu, setOpenMenu] = useState<string | null>(null);
  const [copiedCode, setCopiedCode] = useState<string | null>(null);

  const [deleteTarget, setDeleteTarget] = useState<Link | null>(null);
  const [editTarget, setEditTarget] = useState<Link | null>(null);
  const [deleting, setDeleting] = useState(false);

    const [qrLink, setQrLink] = useState<{
    shortCode: string;
    url: string;
  } | null>(null);

  const menuRef = useRef<Map<string, HTMLDivElement>>(new Map());

  const filtered = useMemo(
    () => filterLinks(links, { query: debouncedSearch, filter: statusFilter, sort, now: currentTime }),
    [links, debouncedSearch, statusFilter, sort, currentTime]
  );

  const totalClicks = links.reduce((sum, l) => sum + l.clicks, 0);
  const activeCount = links.filter((link) => getLinkStatus(link, currentTime) === "active").length;

  const handleToggleActive = async (id: string) => {
      setOpenMenu(null);
      await toggleActive(id);
  }

  const confirmDelete = async () => {
  if (!deleteTarget) return;

  setDeleting(true);

  await handleDelete(deleteTarget.id);

  setDeleting(false);
  setDeleteTarget(null);
  };

  const handleDelete = async (id: string) => {
  setOpenMenu(null);

  const deleted = await remove(id);

  if (!deleted) return;

  showToast("Link deleted", "error", {
    label: "Undo",
    onClick: () => restore(deleted)
  });
};

  const handleCopy = (shortCode: string) => {
    setCopiedCode(shortCode);
       
    navigator.clipboard.writeText(shortLinkUrl(shortCode));
    showToast("Copied to clipboard", "success");
    
    setOpenMenu(null);
    setTimeout(() => setCopiedCode(null), 2000);
  };

  useEffect(() => {
    const timer = window.setInterval(() => setCurrentTime(Date.now()), 60_000);
    return () => window.clearInterval(timer);
  }, []);

  useEffect(() => {
    const handler = (e: MouseEvent) => {
      if (!openMenu) return;

      const el = menuRef.current.get(openMenu);
      if (!el) return;

      requestAnimationFrame(() => {
        if (!el.contains(e.target as Node)) {
          setOpenMenu(null);
        }
      });
    };

    document.addEventListener("mousedown", handler);
    return () => document.removeEventListener("mousedown", handler);
  }, [openMenu]);

  if (error) {
    return <div className="text-red-400 text-center py-10">{error}</div>;
  }
  return (
    <div className="min-h-screen bg-gray-50 dark:bg-[#0a0a0f] transition-colors">

      <main className="max-w-5xl mx-auto px-4 md:px-6 py-8">

        {/* Header */}
        <div className="mb-7">
          <p className="text-[11px] cursor-default uppercase tracking-widest text-indigo-500 dark:text-indigo-400 mb-2 font-medium">
            Dashboard
          </p>

          <h1 className="text-3xl font-semibold tracking-tight text-gray-900 
          dark:text-white leading-tight cursor-default">
            Your links,{" "}
            <span className="text-gray-400 cursor-default dark:text-white/35">
              all in one place.
            </span>
          </h1>
        </div>

        {/* Stats */}
        <div className="grid grid-cols-3 gap-3 mb-6">

          <StatCard label="Total links" value={links.length} />
          <StatCard label="Total clicks" value={totalClicks.toLocaleString()} />
          <StatCard label="Active links" value={activeCount} />

        </div>

        {/* Search */}
        <div className="relative mb-3">

          <svg
            className="absolute left-3 top-1/2 -translate-y-1/2 text-gray-400 dark:text-white/30 pointer-events-none"
            width="13"
            height="13"
            viewBox="0 0 16 16"
            fill="none"
          >
            <circle cx="7" cy="7" r="4.5" stroke="currentColor" strokeWidth="1.5" />
            <path d="M10.5 10.5l2.5 2.5" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" />
          </svg>

          <input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search links..."
            className="
              w-full pl-8 pr-10 py-2 rounded-lg
              bg-white dark:bg-white/5
              border border-gray-200 dark:border-white/10
              text-gray-900 dark:text-white text-sm
              placeholder-gray-400 dark:placeholder-white/25
              outline-none focus:border-indigo-500/60 transition
            "
          />
          <button
            className="absolute right-3 top-1/2 -translate-y-1/2
            text-gray-400 hover:text-gray-700
            dark:text-gray-500 dark:hover:text-gray-300
            transition text-right cursor-pointer text-xl"
            onClick={() => setSearch('')}
            title="Clear search"
          >
            ×
          </button>
        </div>

        {/* Filters */}
        <div className="flex flex-wrap items-center justify-between gap-2 mb-3">
          <div
            role="group"
            aria-label="Filter links by status"
            className="
              flex flex-wrap items-center gap-1 p-1 rounded-xl
              bg-gray-100 dark:bg-white/5
              border border-gray-200 dark:border-white/10
            "
          >
            {LINK_FILTERS.map((option) => (
              <button
                key={option.value}
                onClick={() => setStatusFilter(option.value)}
                aria-pressed={statusFilter === option.value}
                className={`
                  px-3 py-1.5 rounded-lg text-xs font-medium transition-all cursor-pointer
                  ${
                    statusFilter === option.value
                      ? "bg-white dark:bg-white/10 text-gray-900 dark:text-white shadow-sm"
                      : "text-gray-500 dark:text-white/40 hover:text-gray-900 dark:hover:text-white"
                  }
                `}
              >
                {option.label}
              </button>
            ))}
          </div>

          <label className="flex items-center gap-2 text-xs text-gray-500 dark:text-white/40">
            Sort by
            <select
              value={sort}
              onChange={(e) => setSort(e.target.value as LinkSort)}
              className="
                px-2.5 py-1.5 rounded-lg text-xs font-medium cursor-pointer
                bg-white dark:bg-white/5
                border border-gray-200 dark:border-white/10
                text-gray-900 dark:text-white
                outline-none focus:border-indigo-500/60 transition
              "
            >
              {LINK_SORTS.map((option) => (
                <option key={option.value} value={option.value} className="text-gray-900">
                  {option.label}
                </option>
              ))}
            </select>
          </label>
        </div>

        {/* Table */}
        <div
            className={`
              relative bg-white dark:bg-white/5 border border-gray-200 dark:border-white/10
              transition-opacity duration-200
              ${isSearching ? "opacity-60 blur-[0.3px]" : "opacity-100 blur-0"}
            `}
          >

          {/* Header */}
          <div className="
            hidden md:grid grid-cols-[minmax(0,2fr)_minmax(0,1.1fr)_64px_66px_28px]
            gap-3 px-4 py-2.5
            border-b border-gray-100 dark:border-white/10
            bg-gray-50 dark:bg-white/5
          ">
            {["Original URL", "Short link", "Clicks", "Status", ""].map((col, i) => (
              <span
                key={i}
                className={`text-[10px] uppercase cursor-default tracking-widest text-gray-400 dark:text-white/30`}
              >
                {col}
              </span>
            ))}
          </div>

          {/* Empty state */}
          {loading ? (
            <div className="py-14 text-center">
              <div className="flex justify-center items-center gap-2 text-gray-400 dark:text-white/30 text-sm">
                <svg className="animate-spin" width="14" height="14" viewBox="0 0 14 14" fill="none">
                  <circle
                    cx="7"
                    cy="7"
                    r="5.5"
                    stroke="currentColor"
                    strokeWidth="1.5"
                    strokeDasharray="8 8"
                  />
                </svg>
                Loading links...
              </div>
            </div>
          ) : filtered.length === 0 ? (
            <div className="py-14 text-center">
              <p className="text-gray-400 dark:text-white/25 text-sm">
                {links.length === 0
                  ? "You haven't created any links yet."
                  : search
                    ? "No links match your search"
                    : "No links match this filter"}
              </p>
            </div>
          ) : (
            filtered.map((link) => {
              const isExpired = getLinkStatus(link, currentTime) === "expired";
              const isInactive = !link.isActive;

              return (
              <div
                key={link.id}
                className={`
                  relative grid grid-cols-[auto_auto_minmax(0,1fr)_auto] md:grid-cols-[minmax(0,2fr)_minmax(0,1.1fr)_64px_66px_28px]
                  gap-x-3 gap-y-2 md:gap-3 px-4 py-3 items-center
                  border-b border-gray-100 dark:border-white/10
                  transition-all duration-200

                  ${
                    isExpired
                      ? "bg-gray-50/70 dark:bg-white/2"
                      : isInactive
                        ? "bg-gray-50/40 dark:bg-white/1"
                        : ""
                  }

                  hover:bg-gray-50 dark:hover:bg-white/5
                  hover:border-gray-300 dark:hover:border-white/15
                `}
              >
                {/* URL */}
                <div className="min-w-0 col-span-3 md:col-span-1">
                  <div className="flex items-center gap-1.5">
                  <p 
                    className="text-gray-900 cursor-default dark:text-white text-sm font-medium truncate"
                    title={link.originalUrl}
                  >
                    {link.originalUrl}
                  </p>
                  {link.isPasswordProtected && (
                  <div
                  title="Password protected"
                  className="shrink-0 px-1.5 py-1 rounded-lg 
                  flex items-center justify-center bg-amber-500/10 border
                  border-amber-500/20 text-amber-600
                    dark:text-amber-400"
                >
                    <svg width="10" height="10" viewBox="0 0 24 24" fill="none">
                  <rect x="5" y="11" width="14" height="10" rx="2" stroke="currentColor" strokeWidth="1.8"/>
                  <path d="M8 11V7a4 4 0 0 1 8 0v4" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round"/>
                </svg>
                  </div>
                )}
                </div>
                  <div className="flex items-center gap-2 mt-0.5 flex-wrap">
                    <p className="text-gray-400 cursor-default dark:text-white/25 text-[11px] truncate">
                      {SHORT_LINK_LABEL}{link.shortCode}
                    </p>                    
                </div>
                </div>

                {/* Short link + copy */}
                <div className="flex items-center gap-2 min-w-0 row-start-2 md:row-start-auto">
                  <div className="hidden md:flex items-center gap-1.5 min-w-0">
                    <span className="text-indigo-600 dark:text-indigo-400 text-[12px] font-mono truncate">
                      {SHORT_LINK_LABEL}{link.shortCode}
                    </span>
                  </div>
                  <button
                    onClick={() => handleCopy(link.shortCode)}
                    disabled={copiedCode === link.shortCode}
                    title="Copy link"
                    aria-label={"Copy short link for " + link.shortCode}
                    className={`shrink-0 flex items-center gap-1 px-2 py-1 rounded-lg text-[11px] font-medium transition-all duration-150 border ${
                      copiedCode === link.shortCode
                        ? "bg-green-500/10 border-green-500/20 text-green-600 dark:text-green-400 cursor-default"
                        : "bg-black/4 cursor-pointer dark:bg-white/4 border-black/8 dark:border-white/8 text-black/45 dark:text-white/40 hover:bg-black/8 dark:hover:bg-white/8 hover:text-black/70 dark:hover:text-white/65 hover:border-black/12 dark:hover:border-white/12"
                    }`}
                  >
                    {copiedCode === link.shortCode ? (
                      <>
                        <svg width="11" height="11" viewBox="0 0 14 14" fill="none">
                          <path d="M2.5 7.5l3 3 6-6" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
                        </svg>
                        Copied
                      </>
                    ) : (
                      <>
                        <svg width="11" height="11" viewBox="0 0 24 24" fill="none">
                          <path d="M8 8h10v10H8V8Z" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round" />
                          <path d="M6 16H5a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round" />
                        </svg>
                        
                      </>
                    )}
                  </button>
                </div>

                {/* Clicks */}
                <span className="row-start-2 md:row-start-auto text-gray-900 cursor-default text-left dark:text-white text-sm font-medium whitespace-nowrap">
                  {link.clicks.toLocaleString()}
                  <span className="md:hidden font-normal text-gray-400 dark:text-white/40"> {link.clicks === 1 ? "click" : "clicks"}</span>
                </span>

                {/* Status */}
                <span
  className={`
    row-start-2 md:row-start-auto
    text-[10px] px-2 py-1 rounded-full w-fit border inline-flex items-center gap-1.5
    ${
      isExpired
  ? "bg-gray-500/10 border-gray-500/20 text-gray-500 dark:text-white/40"
        :  link.isActive
            ? "bg-green-500/10 border-green-500/20 text-green-600 dark:text-green-400"
            : isExpired 
              ? "bg-gray-500/10 border-gray-500/20 text-gray-500 dark:text-white/40"
              : "bg-amber-500/10 border-amber-500/20 text-amber-600 dark:text-amber-400"
    }
  `}
>
                    {isExpired ? (
    <svg width="10" height="10" viewBox="0 0 14 14" fill="none">
  <circle cx="7" cy="7" r="5.5" stroke="currentColor" strokeWidth="1.5" />
  <path d="M7 4v3.5L9 9" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" />
</svg>
  ) : (
    <span
      className={`w-1.5 h-1.5 rounded-full ${
        link.isActive 
        ? "bg-green-500" 
        : isExpired 
          ? "bg-gray-400"
          : "bg-amber-500"
      }`}
    />
  )}
                    {isExpired
  ? "Expired"
  : link.isActive
    ? "Active"
    : "Inactive"}
</span>

                {/* Menu */}
                <div className="relative col-start-4 row-start-1 justify-self-end md:col-start-auto md:row-start-auto md:justify-self-auto">
                  <button
                    onClick={() => {
                      if (openMenu === link.id) return;
                      setOpenMenu(link.id);
                    }}
                    aria-label={"Actions for " + link.shortCode}
                    aria-expanded={openMenu === link.id}
                    className="
                      w-8 h-8 md:w-6 md:h-6 flex items-center justify-center rounded-md
                      text-gray-400 dark:text-white/30
                      hover:bg-gray-100 dark:hover:bg-white/10
                      hover:text-gray-600 dark:hover:text-white
                      transition cursor-pointer
                    "
                  >
                    <svg width="13" height="3" viewBox="0 0 13 3" fill="currentColor">
                      <circle cx="1.5" cy="1.5" r="1.5" />
                      <circle cx="6.5" cy="1.5" r="1.5" />
                      <circle cx="11.5" cy="1.5" r="1.5" />
                    </svg>
                  </button>

                  {openMenu === link.id && (
                    <div
                      ref={(el) => {
                        if (el) menuRef.current.set(link.id, el);
                        else menuRef.current.delete(link.id);
                      }}
                      className="
                        absolute right-0 sm:right-auto sm:left-0
                         mt-1 w-40 rounded-xl shadow-xl overflow-hidden z-999
                        bg-white dark:bg-[#111118]
                        border border-gray-200 dark:border-white/10
                      "
                    >
                      <button
                        disabled={isExpired ? isExpired : false}
                        onClick={() => {
                          setOpenMenu(null);
                          window.open(shortLinkUrl(link.shortCode), "_blank");
                        }}
                        className={`w-full text-left px-3 py-2.5 text-sm transition ${
                          isExpired
                            ? "text-gray-300 dark:text-white/20 cursor-not-allowed"
                            : "cursor-pointer hover:bg-gray-50 dark:hover:bg-white/5 text-gray-700 dark:text-white/70"
                        }`}
                      >
                        Open link
                      </button>

                      <button
                        onClick={() => { 
                          setOpenMenu(null);
                          navigate(`/analytics/${link.shortCode}`);
                        }}
                        className="w-full cursor-pointer text-left px-3 py-2.5 text-sm hover:bg-gray-50 dark:hover:bg-white/5 text-gray-700 dark:text-white/70"
                      >
                        View analytics
                      </button>

                      <button
                        onClick={() => {
                          setOpenMenu(null);
                          setEditTarget(link);
                        }}
                        className="w-full cursor-pointer text-left px-3 py-2.5 text-sm hover:bg-gray-50 dark:hover:bg-white/5 text-gray-700 dark:text-white/70"
                      >
                        Edit link
                      </button>

                      <button
                        disabled={isExpired ? isExpired : false}
                        onClick={() => {
                          setOpenMenu(null);

                          setQrLink({
                            shortCode: link.shortCode,
                            url: `${shortLinkUrl(link.shortCode)}?source=qr`
                          });
                        }}
                        className={`w-full text-left px-3 py-2.5 text-sm transition ${
                          isExpired
                            ? "text-gray-300 dark:text-white/20 cursor-not-allowed"
                            : "cursor-pointer hover:bg-gray-50 dark:hover:bg-white/5 text-gray-700 dark:text-white/70"
                        }`}
                    >
                        View QR code
                    </button>

                      <button
                        disabled={isExpired ? isExpired : false}
                        onClick={() => handleToggleActive(link.id)}
                        className={`w-full text-left px-3 py-2.5 text-sm transition ${
                          isExpired
                            ? "text-gray-300 dark:text-white/20 cursor-not-allowed"
                            : "cursor-pointer hover:bg-gray-50 dark:hover:bg-white/5 text-gray-700 dark:text-white/70"
                        }`}
                      >
                        {link.isActive ? "Deactivate" : "Activate"}
                      </button>

                      <div className="border-t border-gray-100 dark:border-white/10" />

                      <button 
                      onClick={() => {
                        setOpenMenu(null);
                        setDeleteTarget(link);
                      }}
                      className="w-full cursor-pointer text-left px-3 py-2.5 text-sm text-red-500
                       dark:text-red-400 hover:bg-gray-50 dark:hover:bg-white/5">
                        Delete
                      </button>
                    </div>
                  )}
                </div>
              </div>
            )})
          )}

        </div>

      </main>

      <ConfirmModal
        open={!!deleteTarget}
        title="Delete this link?"
        description={`${SHORT_LINK_LABEL}${deleteTarget?.shortCode} -> ${deleteTarget?.originalUrl}`}
        confirmText="Delete"
        danger
        loading={deleting}
        onCancel={() => setDeleteTarget(null)}
        onConfirm={confirmDelete}
      />
      <QrModal
        open={!!qrLink}
        shortCode={qrLink?.shortCode ?? null}
        url={qrLink?.url ?? null}
        onClose={() => setQrLink(null)}
      />
      {editTarget && (
        <EditLinkModal
          link={editTarget}
          onClose={() => setEditTarget(null)}
          onSave={async (id, request) => {
            const result = await update(id, request);
            if (result.success) {
              showToast("Link updated", "success");
            }
            return result;
          }}
        />
      )}
    </div>
  );
}
