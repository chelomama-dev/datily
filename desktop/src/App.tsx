import { useEffect, useState } from "react";
import {
  ActivitySummary,
  DailyHealthRow,
  HealthStatus,
  TrainingLoadPoint,
  fetchActivities,
  fetchApiHealth,
  fetchDailyHealth,
  fetchTrainingLoad,
  formatDuration,
  formatPace,
  triggerSync
} from "./api";

export default function App() {
  const [health, setHealth] = useState<HealthStatus | null>(null);
  const [activities, setActivities] = useState<ActivitySummary[]>([]);
  const [load, setLoad] = useState<TrainingLoadPoint[]>([]);
  const [dailyHealth, setDailyHealth] = useState<DailyHealthRow[]>([]);
  const [syncing, setSyncing] = useState(false);
  const [statusMsg, setStatusMsg] = useState<string>("");

  async function refreshAll() {
    try {
      const h = await fetchApiHealth();
      setHealth(h);
      if (h.dbConfigured) {
        const [acts, tl, dh] = await Promise.all([
          fetchActivities(20),
          fetchTrainingLoad(60),
          fetchDailyHealth(7)
        ]);
        setActivities(acts);
        setLoad(tl);
        setDailyHealth(dh);
      }
    } catch (err) {
      setStatusMsg(`API no accesible (${err instanceof Error ? err.message : "error"}). Ejecuta src/Datily.Api.`);
    }
  }

  useEffect(() => {
    void refreshAll();
  }, []);

  async function handleSync() {
    setSyncing(true);
    setStatusMsg("");
    try {
      const res = await triggerSync();
      setStatusMsg(
        res.warning
          ? res.warning
          : `Sincronizado: ${res.activitiesImported} actividades nuevas, ${res.healthDaysUpdated} días de salud.`
      );
      await refreshAll();
    } catch (err) {
      setStatusMsg(`Error al sincronizar: ${err instanceof Error ? err.message : "desconocido"}`);
    } finally {
      setSyncing(false);
    }
  }

  const latestLoad = load.length > 0 ? load[load.length - 1] : null;
  const latestHealth = dailyHealth.length > 0 ? dailyHealth[0] : null;

  return (
    <div className="app-shell">
      <header className="topbar">
        <div>
          <h1>Datily</h1>
          <p className="subtitle">Personal Running Analytics · Garmin Personal API</p>
        </div>
        <div className="topbar-actions">
          <span className={`badge ${health?.status === "ok" ? "ok" : "warn"}`}>
            {health?.status === "ok" ? "API conectada" : "API desconectada"}
          </span>
          <button className="btn-primary" onClick={handleSync} disabled={syncing || !health}>
            {syncing ? "Sincronizando..." : "Sincronizar Garmin"}
          </button>
        </div>
      </header>

      {statusMsg && <div className="banner">{statusMsg}</div>}

      <section className="kpi-grid">
        <div className="card">
          <span className="kpi-label">Fitness (CTL)</span>
          <strong className="kpi-value">{latestLoad ? latestLoad.ctl.toFixed(1) : "—"}</strong>
        </div>
        <div className="card">
          <span className="kpi-label">Fatiga (ATL)</span>
          <strong className="kpi-value">{latestLoad ? latestLoad.atl.toFixed(1) : "—"}</strong>
        </div>
        <div className="card">
          <span className="kpi-label">Forma (TSB)</span>
          <strong className="kpi-value">{latestLoad ? latestLoad.tsb.toFixed(1) : "—"}</strong>
        </div>
        <div className="card">
          <span className="kpi-label">FC Reposo / Body Battery</span>
          <strong className="kpi-value">
            {latestHealth?.resting_hr ?? "—"} bpm / {latestHealth?.body_battery_max ?? "—"}
          </strong>
        </div>
      </section>

      <section className="card">
        <h2>Últimas carreras</h2>
        {activities.length === 0 ? (
          <p className="empty">
            Todavía no hay carreras importadas. Configura <code>DATABASE_URL</code> y{" "}
            <code>GARMIN_PERSONAL_API_KEY</code> en la API y pulsa <strong>Sincronizar Garmin</strong>.
          </p>
        ) : (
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
                <th>TRIMP</th>
                <th>Deriva</th>
              </tr>
            </thead>
            <tbody>
              {activities.map((a) => (
                <tr key={a.id}>
                  <td>{new Date(a.startedAt).toLocaleDateString()}</td>
                  <td>{a.name}</td>
                  <td>{(a.distanceMeters / 1000).toFixed(2)} km</td>
                  <td>{formatDuration(a.movingSeconds)}</td>
                  <td>{formatPace(a.avgPaceSecPerKm)}</td>
                  <td>{formatPace(a.gapSecPerKm)}</td>
                  <td>{a.avgHr ? `${a.avgHr} bpm` : "—"}</td>
                  <td>{a.trimp ?? "—"}</td>
                  <td>{a.aerobicDecouplingPct != null ? `${a.aerobicDecouplingPct}%` : "—"}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </div>
  );
}
