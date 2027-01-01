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
  elapsedSeconds: number;
  movingSeconds: number;
  distanceMeters: number;
  elevationGainMeters: number | null;
  elevationLossMeters: number | null;
  avgPaceSecPerKm: number | null;
  gapSecPerKm: number | null;
  avgHr: number | null;
  maxHr: number | null;
  avgCadence: number | null;
  avgPowerWatts: number | null;
  calories: number | null;
  trimp: number | null;
  aerobicDecouplingPct: number | null;
  primaryHrZone: number | null;
  primaryHrZoneSeconds: number | null;
  primaryHrZonePct: number | null;
  startLat: number | null;
  startLon: number | null;
}

export interface ActivitiesQuery {
  limit?: number;
  cursor?: string | null;
  search?: string;
  sportType?: string;
  primaryHrZone?: number | null;
  fromDate?: string;
  toDate?: string;
  minDistanceMeters?: number | null;
  maxDistanceMeters?: number | null;
  minAvgHr?: number | null;
  maxAvgHr?: number | null;
  minPaceSecPerKm?: number | null;
  maxPaceSecPerKm?: number | null;
  minElevationGainMeters?: number | null;
  maxElevationGainMeters?: number | null;
}

export interface PagedActivitiesResponse {
  items: ActivitySummary[];
  nextCursor: string | null;
  hasMore: boolean;
  totalCount: number;
}

export interface ActivityLap {
  lapIndex: number;
  distanceMeters: number;
  elapsedSeconds: number;
  avgPaceSecPerKm: number | null;
  avgHr: number | null;
  maxHr: number | null;
  avgCadence: number | null;
  elevationGainMeters: number | null;
}

export interface ActivityBestEffort {
  effortName: string;
  distanceMeters: number;
  elapsedSeconds: number;
  avgHr: number | null;
  achievedAt: string;
}

export interface ActivityDetailResponse {
  activity: ActivitySummary;
  laps: ActivityLap[];
  bestEfforts: ActivityBestEffort[];
}

export interface ActivityStreams {
  sampleCount: number;
  timestamps: number[];
  lat: (number | null)[];
  lon: (number | null)[];
  altitude: (number | null)[];
  distance: (number | null)[];
  speed: (number | null)[];
  heartRate: (number | null)[];
  cadence: (number | null)[];
  power: (number | null)[];
}

export interface GearItem {
  id: string;
  name: string;
  brand: string | null;
  model: string | null;
  max_distance_km: number;
  initial_distance_km: number;
  total_distance_km: number;
  is_default: boolean;
  retired: boolean;
  purchased_at: string | null;
  notes: string | null;
}

export interface CreateGearPayload {
  name: string;
  brand?: string | null;
  model?: string | null;
  maxDistanceKm?: number;
  initialDistanceKm?: number;
  isDefault?: boolean;
  notes?: string | null;
}

export interface UpdateGearPayload extends CreateGearPayload {
  retired?: boolean;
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
  hrv_status: string | null;
  sleep_seconds: number | null;
  sleep_score: number | null;
  body_battery_max: number | null;
  stress_avg: number | null;
  vo2_max: number | null;
}

export interface AthleteHeartRateProfile {
  restingHr: number;
  maxHr: number;
  lactateThresholdHr: number | null;
  zone1Floor: number | null;
  zone2Floor: number | null;
  zone3Floor: number | null;
  zone4Floor: number | null;
  zone5Floor: number | null;
  trainingMethod: string | null;
  sport: string;
}

export interface RacePrediction {
  targetDistanceMeters: number;
  estimatedSeconds: number;
  fastSeconds: number;
  slowSeconds: number;
  targetPaceSecPerKm: number;
  sourceEffortName: string | null;
  sourceDistanceMeters: number | null;
  sourceElapsedSeconds: number | null;
}

export interface RaceGoalSummary {
  id: string;
  name: string;
  raceDate: string;
  distanceMeters: number;
  targetTimeSeconds: number;
  isPrimary: boolean;
  status: string;
  completedActivityId: string | null;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface LinkedActivitySummary {
  id: string;
  name: string;
  startedAt: string;
  distanceMeters: number;
  elapsedSeconds: number;
  movingSeconds: number;
  avgPaceSecPerKm: number | null;
  avgHr: number | null;
}

export interface RaceGoalProgress {
  goal: RaceGoalSummary;
  daysRemaining: number;
  targetPaceSecPerKm: number;
  currentEstimate: RacePrediction | null;
  gapSeconds: number | null;
  gapSecPerKm: number | null;
  linkedActivity: LinkedActivitySummary | null;
  linkedTimeGapSeconds: number | null;
  linkedPaceGapSecPerKm: number | null;
}

export interface CreateRaceGoalPayload {
  name: string;
  raceDate: string;
  distanceMeters: number;
  targetTimeSeconds: number;
  isPrimary?: boolean;
  notes?: string | null;
}

export interface UpdateRaceGoalPayload extends CreateRaceGoalPayload {
  status?: string;
  completedActivityId?: string | null;
}

export type PersonalRecordDistanceKey = "5k" | "10k" | "21k" | "42k";

export interface PersonalRecordSummary {
  distanceKey: PersonalRecordDistanceKey;
  distanceMeters: number;
  timeSeconds: number;
  recordedDate: string | null;
  activityId: string | null;
  notes: string | null;
  updatedAt: string;
  linkedActivity: LinkedActivitySummary | null;
}

export interface UpsertPersonalRecordPayload {
  timeSeconds?: number | null;
  recordedDate?: string | null;
  activityId?: string | null;
  notes?: string | null;
}

export async function fetchApiHealth(): Promise<HealthStatus> {
  const res = await fetch(`${API_BASE}/health`);
  if (!res.ok) throw new Error(`API HTTP ${res.status}`);
  return res.json();
}

export async function fetchActivities(query: ActivitiesQuery = {}): Promise<PagedActivitiesResponse> {
  const params = new URLSearchParams();
  if (query.limit != null) params.set("limit", String(query.limit));
  if (query.cursor) params.set("cursor", query.cursor);
  if (query.search?.trim()) params.set("search", query.search.trim());
  if (query.sportType && query.sportType !== "all") params.set("sportType", query.sportType);
  if (query.primaryHrZone != null) params.set("primaryHrZone", String(query.primaryHrZone));
  if (query.fromDate) params.set("fromDate", query.fromDate);
  if (query.toDate) params.set("toDate", query.toDate);
  if (query.minDistanceMeters != null) params.set("minDistanceMeters", String(query.minDistanceMeters));
  if (query.maxDistanceMeters != null) params.set("maxDistanceMeters", String(query.maxDistanceMeters));
  if (query.minAvgHr != null) params.set("minAvgHr", String(query.minAvgHr));
  if (query.maxAvgHr != null) params.set("maxAvgHr", String(query.maxAvgHr));
  if (query.minPaceSecPerKm != null) params.set("minPaceSecPerKm", String(query.minPaceSecPerKm));
  if (query.maxPaceSecPerKm != null) params.set("maxPaceSecPerKm", String(query.maxPaceSecPerKm));
  if (query.minElevationGainMeters != null) params.set("minElevationGainMeters", String(query.minElevationGainMeters));
  if (query.maxElevationGainMeters != null) params.set("maxElevationGainMeters", String(query.maxElevationGainMeters));

  const qs = params.toString();
  const res = await fetch(`${API_BASE}/api/activities${qs ? `?${qs}` : ""}`);
  if (!res.ok) throw new Error(`Activities HTTP ${res.status}`);
  return res.json();
}

export async function fetchActivityDetail(id: string): Promise<ActivityDetailResponse> {
  const res = await fetch(`${API_BASE}/api/activities/${id}`);
  if (!res.ok) throw new Error(`ActivityDetail HTTP ${res.status}`);
  return res.json();
}

function parseJsonArray<T>(raw: string | T[] | null | undefined): T[] {
  if (!raw) return [];
  if (Array.isArray(raw)) return raw;
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export async function fetchActivityStreams(id: string): Promise<ActivityStreams | null> {
  const res = await fetch(`${API_BASE}/api/activities/${id}/streams`);
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`ActivityStreams HTTP ${res.status}`);
  const raw = await res.json();
  return {
    sampleCount: raw.sample_count ?? 0,
    timestamps: parseJsonArray<number>(raw.timestamps),
    lat: parseJsonArray<number | null>(raw.lat),
    lon: parseJsonArray<number | null>(raw.lon),
    altitude: parseJsonArray<number | null>(raw.altitude),
    distance: parseJsonArray<number | null>(raw.distance),
    speed: parseJsonArray<number | null>(raw.speed),
    heartRate: parseJsonArray<number | null>(raw.heart_rate),
    cadence: parseJsonArray<number | null>(raw.cadence),
    power: parseJsonArray<number | null>(raw.power)
  };
}

export async function fetchGear(): Promise<GearItem[]> {
  const res = await fetch(`${API_BASE}/api/gear`);
  if (!res.ok) throw new Error(`Gear HTTP ${res.status}`);
  return res.json();
}

export async function createGear(payload: CreateGearPayload): Promise<{ id: string }> {
  const res = await fetch(`${API_BASE}/api/gear`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`CreateGear HTTP ${res.status}`);
  return res.json();
}

export async function updateGear(id: string, payload: UpdateGearPayload): Promise<void> {
  const res = await fetch(`${API_BASE}/api/gear/${id}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`UpdateGear HTTP ${res.status}`);
}

export async function deleteGear(id: string): Promise<void> {
  const res = await fetch(`${API_BASE}/api/gear/${id}`, { method: "DELETE" });
  if (!res.ok) throw new Error(`DeleteGear HTTP ${res.status}`);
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

export async function fetchHrProfile(): Promise<AthleteHeartRateProfile | null> {
  const res = await fetch(`${API_BASE}/api/profile/hr-zones`);
  if (res.status === 404) return null;
  if (!res.ok) throw new Error(`HrProfile HTTP ${res.status}`);
  return res.json();
}

export async function fetchRaceGoals(effortWindowDays = 90): Promise<RaceGoalProgress[]> {
  const res = await fetch(`${API_BASE}/api/race-goals?effortWindowDays=${effortWindowDays}`);
  if (!res.ok) throw new Error(`RaceGoals HTTP ${res.status}`);
  return res.json();
}

export async function createRaceGoal(payload: CreateRaceGoalPayload): Promise<{ id: string }> {
  const res = await fetch(`${API_BASE}/api/race-goals`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`CreateRaceGoal HTTP ${res.status}`);
  return res.json();
}

export async function updateRaceGoal(id: string, payload: UpdateRaceGoalPayload): Promise<void> {
  const res = await fetch(`${API_BASE}/api/race-goals/${id}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(`UpdateRaceGoal HTTP ${res.status}`);
}

export async function linkRaceGoalActivity(goalId: string, activityId: string): Promise<void> {
  const res = await fetch(`${API_BASE}/api/race-goals/${goalId}/link`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ activityId })
  });
  if (!res.ok) throw new Error(`LinkRaceGoal HTTP ${res.status}`);
}

export async function unlinkRaceGoalActivity(goalId: string): Promise<void> {
  const res = await fetch(`${API_BASE}/api/race-goals/${goalId}/link`, { method: "DELETE" });
  if (!res.ok) throw new Error(`UnlinkRaceGoal HTTP ${res.status}`);
}

export async function deleteRaceGoal(id: string): Promise<void> {
  const res = await fetch(`${API_BASE}/api/race-goals/${id}`, { method: "DELETE" });
  if (!res.ok) {
    let detail = `DeleteRaceGoal HTTP ${res.status}`;
    try {
      const body = await res.json();
      if (body?.error) detail = body.error;
    } catch {
      // ignore non-JSON error body
    }
    throw new Error(detail);
  }
}

export async function fetchPersonalRecords(): Promise<PersonalRecordSummary[]> {
  const res = await fetch(`${API_BASE}/api/personal-records`);
  if (!res.ok) throw new Error(`PersonalRecords HTTP ${res.status}`);
  return res.json();
}

export async function upsertPersonalRecord(
  distanceKey: PersonalRecordDistanceKey,
  payload: UpsertPersonalRecordPayload
): Promise<void> {
  const res = await fetch(`${API_BASE}/api/personal-records/${distanceKey}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload)
  });
  if (!res.ok) {
    let detail = `UpsertPersonalRecord HTTP ${res.status}`;
    try {
      const body = await res.json();
      if (body?.error) detail = body.error;
    } catch {
      // ignore
    }
    throw new Error(detail);
  }
}

export async function deletePersonalRecord(distanceKey: PersonalRecordDistanceKey): Promise<void> {
  const res = await fetch(`${API_BASE}/api/personal-records/${distanceKey}`, { method: "DELETE" });
  if (!res.ok) throw new Error(`DeletePersonalRecord HTTP ${res.status}`);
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

export function formatShortDuration(absSeconds: number): string {
  const total = Math.abs(Math.round(absSeconds));
  if (total < 60) return `${total}s`;
  return formatDuration(total);
}

export function formatSignedGap(gapSec: number | null): string {
  if (gapSec == null) return "—";
  const rounded = Math.round(gapSec);
  if (rounded === 0) return "0s";
  const sign = rounded > 0 ? "+" : "-";
  return `${sign}${formatShortDuration(Math.abs(rounded))}`;
}

export function formatSignedPaceDiff(diffSecPerKm: number | null): string {
  if (diffSecPerKm == null) return "—";
  const rounded = Number(diffSecPerKm.toFixed(1));
  if (rounded === 0) return "0.0 s/km";
  return `${rounded > 0 ? "+" : ""}${rounded.toFixed(1)} s/km`;
}

export function formatDistanceKm(meters: number): string {
  return `${parseFloat((meters / 1000).toFixed(2))} km`;
}

export function formatSleepDuration(seconds: number | null): string {
  if (!seconds || seconds <= 0) return "—";
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.round((seconds % 3600) / 60);
  return hours > 0 ? `${hours}h ${minutes.toString().padStart(2, "0")}m` : `${minutes}m`;
}

export function computePaceForDistance(seconds: number, distanceMeters: number): number | null {
  if (seconds <= 0 || distanceMeters <= 0) return null;
  return seconds / (distanceMeters / 1000);
}
