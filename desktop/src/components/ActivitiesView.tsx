import { useMemo, useState } from "react";
import { ActivitySummary, formatDuration, formatPace } from "../api";

interface ActivitiesViewProps {
  activities: ActivitySummary[];
  loadingMore: boolean;
  hasMore: boolean;
  onLoadMore: () => void;
  onSelectActivity: (id: string) => void;
}

export function ActivitiesView({
  activities,
  loadingMore,
  hasMore,
  onLoadMore,
  onSelectActivity
}: ActivitiesViewProps) {
  const [query, setQuery] = useState("");
  const [sportFilter, setSportFilter] = useState<string>("all");

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase();
    return activities.filter((a) => {
      if (sportFilter !== "all" && a.sportType !== sportFilter) return false;
      if (q && !a.name.toLowerCase().includes(q)) return false;
      return true;
    });
  }, [activities, query, sportFilter]);

  return (
    <section className="card">
      <div className="card-header wrap">
        <div>
          <h2>Actividades ({filtered.length})</h2>
          <p className="muted">Haz clic en cualquier carrera para ver el mapa, gráficas sincronizadas, splits y zonas.</p>
        </div>

        <div className="filter-bar">
          <input
            type="search"
            className="input"
            placeholder="Buscar por nombre..."
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
          <div className="segmented">
            {[
              { key: "all", label: "Todas" },
              { key: "running", label: "Asfalto" },
              { key: "trail_running", label: "Trail" },
              { key: "treadmill_running", label: "Cinta" }
            ].map((opt) => (
              <button
                key={opt.key}
                className={sportFilter === opt.key ? "seg-btn active" : "seg-btn"}
                onClick={() => setSportFilter(opt.key)}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>
      </div>

      {filtered.length === 0 ? (
        <p className="empty">No hay actividades que coincidan con el filtro.</p>
      ) : (
        <>
          <div className="table-wrap">
            <table className="runs-table">
              <thead>
                <tr>
                  <th>Fecha</th>
                  <th>Nombre</th>
                  <th>Distancia</th>
                  <th>Tiempo</th>
                  <th>Ritmo</th>
                  <th>GAP</th>
                  <th>FC Media</th>
                  <th>Desnivel +</th>
                  <th>TRIMP</th>
                  <th>Deriva</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map((a) => (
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
                    <td>{formatPace(a.gapSecPerKm)}</td>
                    <td>{a.avgHr ? `${a.avgHr} bpm` : "—"}</td>
                    <td>{a.elevationGainMeters != null ? `${Math.round(a.elevationGainMeters)} m` : "—"}</td>
                    <td>{a.trimp ?? "—"}</td>
                    <td>{a.aerobicDecouplingPct != null ? `${a.aerobicDecouplingPct}%` : "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {hasMore && (
            <div className="center-actions">
              <button className="btn-secondary" onClick={onLoadMore} disabled={loadingMore}>
                {loadingMore ? "Cargando..." : "Cargar más actividades"}
              </button>
            </div>
          )}
        </>
      )}
    </section>
  );
}
