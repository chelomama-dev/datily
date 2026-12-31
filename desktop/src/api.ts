const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5050";

export interface HealthStatus {
  status: string;
  service: string;
  garminConfigured: boolean;
  dbConfigured: boolean;
  storageConfigured?: boolean;
  timestamp: string;
}

export interface ActivitySummary {
  id: string;
  garminActivityId: string;
  name: string;
  sportType: string;
  workoutCategory: string | null;
  startedAt: string;
  movingSeconds: number;
  distanceMeters: number;
  elevationGainMeters: number | null;
  avgPaceSecPerKm: number | null;
  gapSecPerKm: number | null;
  avgHr: number | null;
  trimp: number | null;
  aerobicDecouplingPct: number | null;
}

export interface TrainingLoadPoint {
  date: string;
  daily_trimp: number;
  ctl: number;
  atl: number;
  tsb: number;
}

export interface DailyHealthRow {
  date: string;
  resting_hr: number | null;
  hrv_avg_ms: number | null;
  sleep_score: number | null;
  body_battery_max: number | null;
  stress_avg: number | null;
}

export async function fetchApiHealth(): Promise<HealthStatus> {
  const res = await fetch(`${API_BASE}/health`);
  if (!res.ok) throw new Error(`API HTTP ${res.status}`);
  return res.json();
}

export async function fetchActivities(limit = 20): Promise<ActivitySummary[]> {
  const res = await fetch(`${API_BASE}/api/activities?limit=${limit}`);
  if (!res.ok) throw new Error(`Activities HTTP ${res.status}`);
  return res.json();
}

export async function fetchTrainingLoad(days = 60): Promise<TrainingLoadPoint[]> {
  const res = await fetch(`${API_BASE}/api/training-load?days=${days}`);
  if (!res.ok) throw new Error(`TrainingLoad HTTP ${res.status}`);
  return res.json();
}

export async function fetchDailyHealth(days = 7): Promise<DailyHealthRow[]> {
  const res = await fetch(`${API_BASE}/api/health/daily?days=${days}`);
  if (!res.ok) throw new Error(`DailyHealth HTTP ${res.status}`);
  return res.json();
}

export async function triggerSync(syncSecret?: string): Promise<{ activitiesImported: number; healthDaysUpdated: number; warning?: string }> {
  const headers: Record<string, string> = {};
  if (syncSecret) headers["X-Sync-Secret"] = syncSecret;
  const res = await fetch(`${API_BASE}/api/sync`, { method: "POST", headers });
  if (!res.ok) throw new Error(`Sync HTTP ${res.status}`);
  return res.json();
}

export function formatPace(secPerKm: number | null): string {
  if (!secPerKm || secPerKm <= 0) return "—";
  const mins = Math.floor(secPerKm / 60);
  const secs = Math.round(secPerKm % 60);
  return `${mins}:${secs.toString().padStart(2, "0")} /km`;
}

export function formatDuration(seconds: number): string {
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  const s = seconds % 60;
  return h > 0
    ? `${h}:${m.toString().padStart(2, "0")}:${s.toString().padStart(2, "0")}`
    : `${m}:${s.toString().padStart(2, "0")}`;
}
