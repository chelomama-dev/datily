import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  ActivitiesQuery,
  ActivitySummary,
  fetchActivities,
  formatDuration,
  formatPace
} from "../api";
import { HR_ZONES_META, getHrZoneMeta } from "../hrZones";

interface ActivitiesViewProps {
  refreshKey: number;
  onSelectActivity: (id: string) => void;
}

const PAGE_SIZE = 35;

const SPORT_OPTIONS = [
  { key: "all", label: "Todas" },
  { key: "running", label: "Asfalto" },
  { key: "trail_running", label: "Trail" },
  { key: "treadmill_running", label: "Cinta" }
];

function parseOptionalNumber(raw: string): number | null {
  const normalized = raw.trim().replace(",", ".");
  if (!normalized) return null;
  const n = Number(normalized);
  return Number.isFinite(n) ? n : null;
}

function parseOptionalPaceSeconds(raw: string): number | null {
  const trimmed = raw.trim();
  if (!trimmed) return null;
  if (trimmed.includes(":")) {
    const parts = trimmed.split(":");
    if (parts.length !== 2) return null;
    const mins = Number(parts[0]);
    const secs = Number(parts[1]);
    if (!Number.isFinite(mins) || !Number.isFinite(secs) || mins < 0 || secs < 0 || secs >= 60) return null;
    return mins * 60 + secs;
  }
  const minsOnly = Number(trimmed.replace(",", "."));
  return Number.isFinite(minsOnly) && minsOnly > 0 ? Math.round(minsOnly * 60) : null;
}

export function ActivitiesView({ refreshKey, onSelectActivity }: ActivitiesViewProps) {
  const [search, setSearch] = useState("");
  const [sportFilter, setSportFilter] = useState<string>("all");
  const [zoneFilter, setZoneFilter] = useState<number | null>(null);
  const [fromDate, setFromDate] = useState("");
  const [toDate, setToDate] = useState("");
  const [minDistanceKm, setMinDistanceKm] = useState("");
  const [maxDistanceKm, setMaxDistanceKm] = useState("");
  const [minAvgHr, setMinAvgHr] = useState("");
  const [maxAvgHr, setMaxAvgHr] = useState("");
  const [minPaceText, setMinPaceText] = useState("");
  const [maxPaceText, setMaxPaceText] = useState("");
  const [minElevation, setMinElevation] = useState("");
  const [maxElevation, setMaxElevation] = useState("");

  const [items, setItems] = useState<ActivitySummary[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [nextCursor, setNextCursor] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState("");

  const tableWrapRef = useRef<HTMLDivElement | null>(null);
  const sentinelRef = useRef<HTMLDivElement | null>(null);
  const requestIdRef = useRef(0);
  const loadingMoreRef = useRef(false);

  const rawQuery = useMemo<ActivitiesQuery>(() => {
    const minDistKm = parseOptionalNumber(minDistanceKm);
    const maxDistKm = parseOptionalNumber(maxDistanceKm);
    const minHr = parseOptionalNumber(minAvgHr);
    const maxHr = parseOptionalNumber(maxAvgHr);
    const paceA = parseOptionalPaceSeconds(minPaceText);
    const paceB = parseOptionalPaceSeconds(maxPaceText);
    const minElev = parseOptionalNumber(minElevation);
    const maxElev = parseOptionalNumber(maxElevation);

    // Normalize pace bounds so both "4:00 - 5:00" and "5:00 - 4:00" work as expected.
    let minPaceSecPerKm = paceA;
    let maxPaceSecPerKm = paceB;
    if (minPaceSecPerKm != null && maxPaceSecPerKm != null && minPaceSecPerKm > maxPaceSecPerKm) {
      [minPaceSecPerKm, maxPaceSecPerKm] = [maxPaceSecPerKm, minPaceSecPerKm];
    }

    return {
      limit: PAGE_SIZE,
      search: search.trim() || undefined,
      sportType: sportFilter !== "all" ? sportFilter : undefined,
      primaryHrZone: zoneFilter,
      fromDate: fromDate || undefined,
      toDate: toDate || undefined,
      minDistanceMeters: minDistKm != null ? minDistKm * 1000 : null,
      maxDistanceMeters: maxDistKm != null ? maxDistKm * 1000 : null,
      minAvgHr: minHr != null ? Math.round(minHr) : null,
      maxAvgHr: maxHr != null ? Math.round(maxHr) : null,
      minPaceSecPerKm,
      maxPaceSecPerKm,
      minElevationGainMeters: minElev,
      maxElevationGainMeters: maxElev
    };
  }, [
    search,
    sportFilter,
    zoneFilter,
    fromDate,
    toDate,
    minDistanceKm,
    maxDistanceKm,
    minAvgHr,
    maxAvgHr,
    minPaceText,
    maxPaceText,
    minElevation,
    maxElevation
  ]);

  const [debouncedQuery, setDebouncedQuery] = useState<ActivitiesQuery>(rawQuery);

  useEffect(() => {
    const timer = window.setTimeout(() => setDebouncedQuery(rawQuery), 250);
    return () => window.clearTimeout(timer);
  }, [rawQuery]);

  const hasActiveFilters = Boolean(
    search.trim() ||
    sportFilter !== "all" ||
    zoneFilter != null ||
    fromDate ||
    toDate ||
    minDistanceKm.trim() ||
    maxDistanceKm.trim() ||
    minAvgHr.trim() ||
    maxAvgHr.trim() ||
    minPaceText.trim() ||
    maxPaceText.trim() ||
    minElevation.trim() ||
    maxElevation.trim()
  );

  function clearFilters() {
    setSearch("");
    setSportFilter("all");
    setZoneFilter(null);
    setFromDate("");
    setToDate("");
    setMinDistanceKm("");
    setMaxDistanceKm("");
    setMinAvgHr("");
    setMaxAvgHr("");
    setMinPaceText("");
    setMaxPaceText("");
    setMinElevation("");
    setMaxElevation("");
  }

  useEffect(() => {
    const reqId = ++requestIdRef.current;
    loadingMoreRef.current = false;
    setLoading(true);
    setLoadingMore(false);
    setError("");

    fetchActivities({ ...debouncedQuery, cursor: null })
      .then((res) => {
        if (requestIdRef.current !== reqId) return;
        setItems(res.items);
        setTotalCount(res.totalCount);
        setNextCursor(res.nextCursor);
        setHasMore(res.hasMore);
        if (tableWrapRef.current) {
          tableWrapRef.current.scrollTop = 0;
        }
      })
      .catch((err) => {
        if (requestIdRef.current !== reqId) return;
        setError(err instanceof Error ? err.message : "Error cargando actividades.");
      })
      .finally(() => {
        if (requestIdRef.current === reqId) {
          setLoading(false);
        }
      });
  }, [debouncedQuery, refreshKey]);

  const loadMore = useCallback(() => {
    if (!hasMore || !nextCursor || loading || loadingMoreRef.current) return;
    const reqId = requestIdRef.current;
    loadingMoreRef.current = true;
    setLoadingMore(true);

    fetchActivities({ ...debouncedQuery, cursor: nextCursor })
      .then((res) => {
        if (requestIdRef.current !== reqId) return;
        setItems((prev) => [...prev, ...res.items]);
        setTotalCount(res.totalCount);
        setNextCursor(res.nextCursor);
        setHasMore(res.hasMore);
      })
      .catch((err) => {
        if (requestIdRef.current !== reqId) return;
        setError(err instanceof Error ? err.message : "Error cargando más actividades.");
      })
      .finally(() => {
        if (requestIdRef.current === reqId) {
          loadingMoreRef.current = false;
          setLoadingMore(false);
        }
      });
  }, [debouncedQuery, hasMore, loading, nextCursor]);

  useEffect(() => {
    const root = tableWrapRef.current;
    const sentinel = sentinelRef.current;
    if (!root || !sentinel || !hasMore) return;

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting)) {
          loadMore();
        }
      },
      { root, rootMargin: "240px 0px" }
    );

    observer.observe(sentinel);
    return () => observer.disconnect();
  }, [hasMore, loadMore, items.length]);

  return (
    <section className="card activities-card">
      <div className="activities-header">
        <div className="card-header wrap activities-title-row">
          <div>
            <h2>Actividades ({totalCount})</h2>
            <p className="muted">Haz clic en cualquier carrera para ver el mapa, gráficas sincronizadas, splits y zonas.</p>
          </div>

          <div className="filter-bar">
            <input
              type="search"
              className="input"
              placeholder="Buscar por nombre..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
            <div className="segmented" role="group" aria-label="Tipo de actividad">
              {SPORT_OPTIONS.map((opt) => (
                <button
                  key={opt.key}
                  className={sportFilter === opt.key ? "seg-btn active" : "seg-btn"}
                  onClick={() => setSportFilter(opt.key)}
                >
                  {opt.label}
                </button>
              ))}
            </div>
            <div className="segmented" role="group" aria-label="Zona principal">
              <button
                className={zoneFilter === null ? "seg-btn active" : "seg-btn"}
                onClick={() => setZoneFilter(null)}
              >
                Todas
              </button>
              {HR_ZONES_META.map((z) => (
                <button
                  key={z.zone}
                  className={zoneFilter === z.zone ? "seg-btn active" : "seg-btn"}
                  onClick={() => setZoneFilter(z.zone)}
                  title={z.label}
                >
                  {z.shortLabel}
                </button>
              ))}
            </div>
            {hasActiveFilters && (
              <button className="btn-ghost" onClick={clearFilters}>
                Limpiar
              </button>
            )}
          </div>
        </div>

        <div className="range-filters-bar">
          <div className="range-filter">
            <span className="range-label">Fecha</span>
            <div className="range-inputs">
              <input
                type="date"
                className="input input-compact"
                aria-label="Fecha desde"
                value={fromDate}
                onChange={(e) => setFromDate(e.target.value)}
              />
              <span className="range-sep">–</span>
              <input
                type="date"
                className="input input-compact"
                aria-label="Fecha hasta"
                value={toDate}
                onChange={(e) => setToDate(e.target.value)}
              />
            </div>
          </div>

          <div className="range-filter">
            <span className="range-label">Distancia (km)</span>
            <div className="range-inputs">
              <input
                type="text"
                inputMode="decimal"
                className="input input-compact input-num"
                placeholder="Min"
                aria-label="Distancia mínima en km"
                value={minDistanceKm}
                onChange={(e) => setMinDistanceKm(e.target.value)}
              />
              <span className="range-sep">–</span>
              <input
                type="text"
                inputMode="decimal"
                className="input input-compact input-num"
                placeholder="Max"
                aria-label="Distancia máxima en km"
                value={maxDistanceKm}
                onChange={(e) => setMaxDistanceKm(e.target.value)}
              />
            </div>
          </div>

          <div className="range-filter">
            <span className="range-label">FC media (bpm)</span>
            <div className="range-inputs">
              <input
                type="number"
                className="input input-compact input-num"
                placeholder="Min"
                aria-label="FC media mínima"
                value={minAvgHr}
                onChange={(e) => setMinAvgHr(e.target.value)}
              />
              <span className="range-sep">–</span>
              <input
                type="number"
                className="input input-compact input-num"
                placeholder="Max"
                aria-label="FC media máxima"
                value={maxAvgHr}
                onChange={(e) => setMaxAvgHr(e.target.value)}
              />
            </div>
          </div>

          <div className="range-filter">
            <span className="range-label">Ritmo (m:ss)</span>
            <div className="range-inputs">
              <input
                type="text"
                className="input input-compact input-num"
                placeholder="4:00"
                aria-label="Ritmo mínimo"
                value={minPaceText}
                onChange={(e) => setMinPaceText(e.target.value)}
              />
              <span className="range-sep">–</span>
              <input
                type="text"
                className="input input-compact input-num"
                placeholder="5:30"
                aria-label="Ritmo máximo"
                value={maxPaceText}
                onChange={(e) => setMaxPaceText(e.target.value)}
              />
            </div>
          </div>

          <div className="range-filter">
            <span className="range-label">Desnivel + (m)</span>
            <div className="range-inputs">
              <input
                type="number"
                className="input input-compact input-num"
                placeholder="Min"
                aria-label="Desnivel mínimo en metros"
                value={minElevation}
                onChange={(e) => setMinElevation(e.target.value)}
              />
              <span className="range-sep">–</span>
              <input
                type="number"
                className="input input-compact input-num"
                placeholder="Max"
                aria-label="Desnivel máximo en metros"
                value={maxElevation}
                onChange={(e) => setMaxElevation(e.target.value)}
              />
            </div>
          </div>
        </div>
      </div>

      {error && <p className="text-warn">{error}</p>}

      {loading ? (
        <p className="empty">Cargando actividades...</p>
      ) : items.length === 0 ? (
        <p className="empty">No hay actividades que coincidan con el filtro.</p>
      ) : (
        <div className="table-wrap activities-table-wrap" ref={tableWrapRef}>
          <table className="runs-table">
            <thead>
              <tr>
                <th>Fecha</th>
                <th>Nombre</th>
                <th>Distancia</th>
                <th>Tiempo</th>
                <th>Ritmo</th>
                <th>FC Media</th>
                <th>Desnivel +</th>
                <th>Zona principal</th>
              </tr>
            </thead>
            <tbody>
              {items.map((a) => {
                const zoneMeta = getHrZoneMeta(a.primaryHrZone);
                return (
                  <tr key={a.id} className="clickable-row" onClick={() => onSelectActivity(a.id)}>
                    <td>{new Date(a.startedAt).toLocaleDateString()}</td>
                    <td>
                      <div className="run-name-cell">
                        <strong>{a.name}</strong>
                        {a.startLat == null && <span className="mini-tag">Indoor</span>}
                      </div>
                    </td>
                    <td>{(a.distanceMeters / 1000).toFixed(2)} km</td>
                    <td>{formatDuration(a.movingSeconds)}</td>
                    <td>{formatPace(a.avgPaceSecPerKm)}</td>
                    <td>{a.avgHr ? `${a.avgHr} bpm` : "—"}</td>
                    <td>{a.elevationGainMeters != null ? `${Math.round(a.elevationGainMeters)} m` : "—"}</td>
                    <td>
                      {zoneMeta && a.primaryHrZoneSeconds != null && a.primaryHrZonePct != null ? (
                        <div className="zone-cell">
                          <strong style={{ color: zoneMeta.color }}>{zoneMeta.label}</strong>
                          <span className="muted-inline">
                            {formatDuration(a.primaryHrZoneSeconds)} · {Math.round(a.primaryHrZonePct)}%
                          </span>
                        </div>
                      ) : (
                        "—"
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>

          <div ref={sentinelRef} className="scroll-sentinel">
            {loadingMore && <span className="muted">Cargando más actividades...</span>}
          </div>
        </div>
      )}
    </section>
  );
}
