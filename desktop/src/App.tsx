import { useEffect, useState } from "react";
import {
  ActivitySummary,
  AthleteHeartRateProfile,
  GearItem,
  HealthStatus,
  RaceGoalProgress,
  TrainingLoadPoint,
  fetchActivities,
  fetchApiHealth,
  fetchGear,
  fetchHrProfile,
  fetchRaceGoals,
  fetchTrainingLoad,
  triggerSync
} from "./api";
import { ActivitiesView } from "./components/ActivitiesView";
import { ActivityDetailView } from "./components/ActivityDetailView";
import { ProgressView } from "./components/ProgressView";
import { TodayView } from "./components/TodayView";

type Tab = "today" | "activities" | "progress";

const PAGE_SIZE = 40;

export default function App() {
  const [tab, setTab] = useState<Tab>("today");
  const [selectedActivityId, setSelectedActivityId] = useState<string | null>(null);

  const [health, setHealth] = useState<HealthStatus | null>(null);
  const [activities, setActivities] = useState<ActivitySummary[]>([]);
  const [hasMoreActivities, setHasMoreActivities] = useState(false);
  const [loadingMore, setLoadingMore] = useState(false);

  const [loadDays, setLoadDays] = useState(90);
  const [load, setLoad] = useState<TrainingLoadPoint[]>([]);
  const [raceGoals, setRaceGoals] = useState<RaceGoalProgress[]>([]);
  const [gear, setGear] = useState<GearItem[]>([]);
  const [hrProfile, setHrProfile] = useState<AthleteHeartRateProfile | null>(null);

  const [syncing, setSyncing] = useState(false);
  const [statusMsg, setStatusMsg] = useState<string>("");

  async function refreshAll(days = loadDays) {
    try {
      const h = await fetchApiHealth();
      setHealth(h);
      if (h.dbConfigured) {
        const [acts, tl, goals, gearList, profile] = await Promise.all([
          fetchActivities(PAGE_SIZE, 0),
          fetchTrainingLoad(days),
          fetchRaceGoals(90),
          fetchGear(),
          fetchHrProfile()
        ]);
        setActivities(acts);
        setHasMoreActivities(acts.length === PAGE_SIZE);
        setLoad(tl);
        setRaceGoals(goals);
        setGear(gearList);
        setHrProfile(profile);
      }
    } catch (err) {
      setStatusMsg(`API no accesible (${err instanceof Error ? err.message : "error"}). Ejecuta src/Datily.Api.`);
    }
  }

  useEffect(() => {
    void refreshAll(loadDays);
  }, []);

  async function handleChangeLoadDays(days: number) {
    setLoadDays(days);
    try {
      const tl = await fetchTrainingLoad(days);
      setLoad(tl);
    } catch (err) {
      setStatusMsg(`Error cargando CTL/ATL: ${err instanceof Error ? err.message : "desconocido"}`);
    }
  }

  async function handleLoadMoreActivities() {
    setLoadingMore(true);
    try {
      const next = await fetchActivities(PAGE_SIZE, activities.length);
      setActivities((prev) => [...prev, ...next]);
      setHasMoreActivities(next.length === PAGE_SIZE);
    } finally {
      setLoadingMore(false);
    }
  }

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

  function openActivity(id: string) {
    setSelectedActivityId(id);
    setTab("activities");
  }

  function navigateTab(next: Tab) {
    setSelectedActivityId(null);
    setTab(next);
  }

  return (
    <div className="app-shell">
      <header className="topbar">
        <div className="brand-group">
          <div>
            <h1>Datily</h1>
            <p className="subtitle">Personal Running Analytics</p>
          </div>
          <nav className="nav-tabs" aria-label="Principal">
            <button
              className={tab === "today" && !selectedActivityId ? "nav-tab active" : "nav-tab"}
              onClick={() => navigateTab("today")}
            >
              Hoy
            </button>
            <button
              className={tab === "activities" || selectedActivityId ? "nav-tab active" : "nav-tab"}
              onClick={() => navigateTab("activities")}
            >
              Actividades
            </button>
            <button
              className={tab === "progress" && !selectedActivityId ? "nav-tab active" : "nav-tab"}
              onClick={() => navigateTab("progress")}
            >
              Progreso
            </button>
          </nav>
        </div>

        <div className="topbar-actions">
          <span className={`badge ${health?.status === "ok" ? "ok" : "warn"}`}>
            {health?.status === "ok" ? "API conectada" : "API desconectada"}
          </span>
          <button className="btn-primary" onClick={handleSync} disabled={syncing || !health}>
            {syncing ? "Sincronizando..." : "Sincronizar"}
          </button>
        </div>
      </header>

      {statusMsg && <div className="banner">{statusMsg}</div>}

      <main>
        {selectedActivityId ? (
          <ActivityDetailView
            activityId={selectedActivityId}
            hrProfile={hrProfile}
            onBack={() => setSelectedActivityId(null)}
          />
        ) : tab === "today" ? (
          <TodayView
            activities={activities}
            load={load}
            raceGoals={raceGoals}
            hrProfile={hrProfile}
            onOpenActivity={openActivity}
            onNavigate={navigateTab}
          />
        ) : tab === "activities" ? (
          <ActivitiesView
            activities={activities}
            loadingMore={loadingMore}
            hasMore={hasMoreActivities}
            onLoadMore={handleLoadMoreActivities}
            onSelectActivity={openActivity}
          />
        ) : (
          <ProgressView
            load={load}
            loadDays={loadDays}
            onChangeLoadDays={handleChangeLoadDays}
            raceGoals={raceGoals}
            gear={gear}
            onRefreshGoals={async () => setRaceGoals(await fetchRaceGoals(90))}
            onRefreshGear={async () => setGear(await fetchGear())}
          />
        )}
      </main>
    </div>
  );
}
