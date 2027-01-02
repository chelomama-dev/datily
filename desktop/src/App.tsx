import { useEffect, useState } from "react";
import {
  ActivitySummary,
  AthleteHeartRateProfile,
  DailyHealthRow,
  GearItem,
  HealthStatus,
  PersonalRecordSummary,
  RaceGoalProgress,
  TrainingLoadPoint,
  fetchActivities,
  fetchApiHealth,
  fetchDailyHealth,
  fetchGear,
  fetchHrProfile,
  fetchPersonalRecords,
  fetchRaceGoals,
  fetchTrainingLoad,
  triggerSync
} from "./api";
import { ActivitiesView } from "./components/ActivitiesView";
import { ActivityDetailView } from "./components/ActivityDetailView";
import { GoalsView } from "./components/GoalsView";
import { ProgressView } from "./components/ProgressView";
import { TodayView } from "./components/TodayView";

type Tab = "today" | "activities" | "goals" | "progress";

const RECENT_ACTIVITIES_LIMIT = 30;

export default function App() {
  const [tab, setTab] = useState<Tab>("today");
  const [selectedActivityId, setSelectedActivityId] = useState<string | null>(null);

  const [health, setHealth] = useState<HealthStatus | null>(null);
  const [recentActivities, setRecentActivities] = useState<ActivitySummary[]>([]);
  const [syncVersion, setSyncVersion] = useState(0);

  const [loadDays, setLoadDays] = useState(90);
  const [load, setLoad] = useState<TrainingLoadPoint[]>([]);
  const [dailyHealth, setDailyHealth] = useState<DailyHealthRow[]>([]);
  const [raceGoals, setRaceGoals] = useState<RaceGoalProgress[]>([]);
  const [personalRecords, setPersonalRecords] = useState<PersonalRecordSummary[]>([]);
  const [gear, setGear] = useState<GearItem[]>([]);
  const [hrProfile, setHrProfile] = useState<AthleteHeartRateProfile | null>(null);

  const [syncing, setSyncing] = useState(false);
  const [statusMsg, setStatusMsg] = useState<string>("");

  async function refreshAll(days = loadDays) {
    try {
      const h = await fetchApiHealth();
      setHealth(h);
      if (h.dbConfigured) {
        const [actsPage, tl, healthRows, goals, prs, gearList, profile] = await Promise.all([
          fetchActivities({ limit: RECENT_ACTIVITIES_LIMIT }),
          fetchTrainingLoad(days),
          fetchDailyHealth(30),
          fetchRaceGoals(90),
          fetchPersonalRecords(),
          fetchGear(),
          fetchHrProfile()
        ]);
        setRecentActivities(actsPage.items);
        setLoad(tl);
        setDailyHealth(healthRows);
        setRaceGoals(goals);
        setPersonalRecords(prs);
        setGear(gearList);
        setHrProfile(profile);
        setSyncVersion((v) => v + 1);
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

  const isActivitiesTableView = tab === "activities" && !selectedActivityId;

  return (
    <div className={isActivitiesTableView ? "app-shell app-shell-full" : "app-shell"}>
      <header className="topbar">
        <div className="brand-group">
          <div className="brand-title-wrap">
            <img src="/datily-logo.png" alt="Datily" className="brand-logo" />
            <div>
              <h1>Datily</h1>
              <p className="subtitle">Personal Running Analytics</p>
            </div>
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
              className={tab === "goals" && !selectedActivityId ? "nav-tab active" : "nav-tab"}
              onClick={() => navigateTab("goals")}
            >
              Objetivos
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

      <main className={isActivitiesTableView ? "main-full" : undefined}>
        {selectedActivityId ? (
          <ActivityDetailView
            activityId={selectedActivityId}
            hrProfile={hrProfile}
            raceGoals={raceGoals}
            personalRecords={personalRecords}
            onRefreshGoals={async () => setRaceGoals(await fetchRaceGoals(90))}
            onRefreshPersonalRecords={async () => setPersonalRecords(await fetchPersonalRecords())}
            onNavigateToGoals={() => navigateTab("goals")}
            onBack={() => setSelectedActivityId(null)}
          />
        ) : tab === "today" ? (
          <TodayView
            activities={recentActivities}
            load={load}
            dailyHealth={dailyHealth}
            raceGoals={raceGoals}
            personalRecords={personalRecords}
            hrProfile={hrProfile}
            onOpenActivity={openActivity}
            onNavigate={navigateTab}
          />
        ) : tab === "activities" ? (
          <ActivitiesView
            refreshKey={syncVersion}
            onSelectActivity={openActivity}
          />
        ) : tab === "goals" ? (
          <GoalsView
            raceGoals={raceGoals}
            personalRecords={personalRecords}
            onRefreshGoals={async () => setRaceGoals(await fetchRaceGoals(90))}
            onRefreshPersonalRecords={async () => setPersonalRecords(await fetchPersonalRecords())}
            onOpenActivity={openActivity}
            onNavigateToActivities={() => navigateTab("activities")}
          />
        ) : (
          <ProgressView
            load={load}
            loadDays={loadDays}
            onChangeLoadDays={handleChangeLoadDays}
            gear={gear}
            onRefreshGear={async () => setGear(await fetchGear())}
          />
        )}
      </main>
    </div>
  );
}
