import { ActivityStreams, AthleteHeartRateProfile } from "./api";

export interface HrZoneTime {
  label: string;
  floor: number;
  seconds: number;
  pct: number;
  color: string;
}

const LABELS = ["Z1 Recuperación", "Z2 Aeróbico", "Z3 Tempo", "Z4 Umbral", "Z5 Máximo"];
const COLORS = ["#60a5fa", "#34d399", "#fbbf24", "#fb923c", "#f87171"];

/** Time spent in each heart rate zone, or an empty array when the activity has no heart rate data. */
export function computeHrZones(
  streams: ActivityStreams | null,
  hrProfile: AthleteHeartRateProfile | null
): HrZoneTime[] {
  if (!streams || streams.heartRate.length === 0) return [];
  const floors = [
    hrProfile?.zone1Floor ?? 100,
    hrProfile?.zone2Floor ?? 125,
    hrProfile?.zone3Floor ?? 145,
    hrProfile?.zone4Floor ?? 165,
    hrProfile?.zone5Floor ?? 180
  ];
  const counts = [0, 0, 0, 0, 0];
  let total = 0;

  for (let i = 1; i < streams.sampleCount; i++) {
    const hr = streams.heartRate[i];
    const dt = Math.max(0, Math.min(15, (streams.timestamps[i] ?? i) - (streams.timestamps[i - 1] ?? i - 1)));
    if (hr == null || hr <= 0 || dt <= 0) continue;

    let z = 0;
    if (hr >= floors[4]) z = 4;
    else if (hr >= floors[3]) z = 3;
    else if (hr >= floors[2]) z = 2;
    else if (hr >= floors[1]) z = 1;

    counts[z] += dt;
    total += dt;
  }

  if (total === 0) return [];

  return counts.map((seconds, idx) => ({
    label: LABELS[idx],
    floor: floors[idx],
    seconds,
    pct: (seconds / total) * 100,
    color: COLORS[idx]
  }));
}
