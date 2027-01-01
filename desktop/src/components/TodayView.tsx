import { useEffect, useState } from "react";
import {
  ActivitySummary,
  AthleteHeartRateProfile,
  DailyHealthRow,
  PersonalRecordSummary,
  RaceGoalProgress,
  TrainingLoadPoint,
  computePaceForDistance,
  fetchActivityStreams,
  formatDistanceKm,
  formatDuration,
  formatPace,
  formatShortDuration,
  formatSleepDuration
} from "../api";
import { HR_ZONES_META, HrZoneTime, computeHrZones, getHrZoneMeta } from "../hrZones";
import { PR_DISTANCES } from "./GoalsView";

interface TodayViewProps {
  activities: ActivitySummary[];
  load: TrainingLoadPoint[];
  dailyHealth: DailyHealthRow[];
  raceGoals: RaceGoalProgress[];
  personalRecords: PersonalRecordSummary[];
  hrProfile: AthleteHeartRateProfile | null;
  onOpenActivity: (id: string) => void;
  onNavigate: (tab: "today" | "activities" | "goals" | "progress") => void;
}

function tsbLabel(tsb: number): { text: string; tone: "good" | "neutral" | "warn" } {
  if (tsb >= 5) return { text: "Fresco · listo para competir", tone: "good" };
  if (tsb >= -10) return { text: "Equilibrado · zona óptima", tone: "good" };
  if (tsb >= -25) return { text: "Cargando · fatiga productiva", tone: "neutral" };
  return { text: "Fatiga alta · vigila descarga", tone: "warn" };
}

/**
 * Maps TSB linearly onto 0-10: -40 or less is 0 and +20 or more is 10.
 * The tsbLabel thresholds (-25, -10, +5) land on 2.5, 5 and 7.5.
 */
function freshnessScore(tsb: number): number {
  return Math.max(0, Math.min(10, (tsb + 40) / 6));
}

/**
 * Estimates remaining recovery hours from the latest activity's load (TRIMP or duration),
 * current TSB, and elapsed hours since that session ended.
 */
function estimateRecoveryHours(
  latestActivity: ActivitySummary | null,
  latestLoad: TrainingLoadPoint | null
): number | null {
  if (!latestActivity) return null;
  const baseHours =
    latestActivity.trimp != null && latestActivity.trimp > 0
      ? Math.max(6, Math.min(72, latestActivity.trimp * 0.28))
      : Math.max(6, Math.min(48, (latestActivity.movingSeconds / 3600) * 18));

  const tsbAdjust =
    latestLoad == null
      ? 0
      : latestLoad.tsb < -15
        ? Math.min(8, (-15 - latestLoad.tsb) * 0.35)
        : latestLoad.tsb > 5
          ? -Math.min(4, (latestLoad.tsb - 5) * 0.2)
          : 0;

  const endMs = new Date(latestActivity.startedAt).getTime() + latestActivity.elapsedSeconds * 1000;
  const elapsedHours = Math.max(0, (Date.now() - endMs) / 3_600_000);
  return Math.max(0, Math.round(baseHours + tsbAdjust - elapsedHours));
}

function formatHealthDateSub(isoDate: string): string {
  const datePart = isoDate.slice(0, 10);
  const d = new Date(datePart + "T00:00:00");
  return d.toLocaleDateString("es-ES", { day: "numeric", month: "short" });
}

function startOfWeek(now: Date): Date {
  const daysSinceMonday = (now.getDay() + 6) % 7;
  return new Date(now.getFullYear(), now.getMonth(), now.getDate() - daysSinceMonday);
}

function formatGap(gapSec: number | null): string {
  if (gapSec == null) return "Sin estimación reciente";
  const formatted = formatShortDuration(gapSec);
  return gapSec <= 0 ? `${formatted} por delante del objetivo` : `${formatted} por recortar`;
}

function Countdown({ days }: { days: number }) {
  if (days === 0) {
    return (
      <div className="countdown-box today">
        <strong>Hoy</strong>
      </div>
    );
  }

  const abs = Math.abs(days);
  return (
    <div className="countdown-box">
      {days < 0 && <span>hace</span>}
      <strong>{abs}</strong>
      <span>{abs === 1 ? "día" : "días"}</span>
    </div>
  );
}

function FreshnessCard({ latestLoad }: { latestLoad: TrainingLoadPoint | null }) {
  const [showHelp, setShowHelp] = useState(false);
  const status = latestLoad ? tsbLabel(latestLoad.tsb) : null;

  return (
    <div className="card kpi-card">
      <div className="kpi-label-row">
        <span className="kpi-label">Frescura</span>
        <button
          className="help-btn"
          aria-label="Qué es la frescura y cómo se calcula"
          aria-expanded={showHelp}
          aria-controls="freshness-help"
          onClick={() => setShowHelp((v) => !v)}
        >
          ?
        </button>
      </div>
      <div className="freshness-value">
        <strong className="kpi-value">
          {latestLoad ? freshnessScore(latestLoad.tsb).toFixed(1) : "—"}
          <span className="kpi-unit"> / 10</span>
        </strong>
        {latestLoad && <span className="kpi-sub">TSB {latestLoad.tsb.toFixed(1)}</span>}
      </div>
      {status && <span className={`pill ${status.tone}`}>{status.text}</span>}
      {showHelp && (
        <div className="help-text" id="freshness-help">
          <p>
            Indica lo descansado que llegas hoy: 0 es fatiga máxima y 10, totalmente fresco. Es normal que baje en
            semanas de mucha carga y que suba al descansar antes de una carrera.
          </p>
          <p>
            Cada carrera suma una carga según su duración y tus pulsaciones. Al promedio de carga de unos 42 días (tu
            forma física) se le resta el de unos 7 días (tu fatiga). El resultado es el <strong>TSB</strong>, que se
            pasa a la escala de 0 a 10: −40 o menos es un 0, −10 es un 5 y +20 o más es un 10.
          </p>
          <p>Necesita unas 6 semanas de historial para ser fiable; con menos, sale más baja de lo real.</p>
        </div>
      )}
    </div>
  );
}

interface DayActivityProps {
  activity: ActivitySummary;
  hrProfile: AthleteHeartRateProfile | null;
  onOpen: (id: string) => void;
}

function DayActivity({ activity, hrProfile, onOpen }: DayActivityProps) {
  const precomputedZone = (() => {
    const meta = getHrZoneMeta(activity.primaryHrZone);
    if (!meta || activity.primaryHrZoneSeconds == null || activity.primaryHrZonePct == null) return null;
    return {
      label: meta.label,
      floor: 0,
      seconds: activity.primaryHrZoneSeconds,
      pct: activity.primaryHrZonePct,
      color: meta.color
    } satisfies HrZoneTime;
  })();

  // undefined while loading, null when there is no heart rate data.
  const [topZone, setTopZone] = useState<HrZoneTime | null | undefined>(precomputedZone ?? undefined);

  useEffect(() => {
    if (precomputedZone) {
      setTopZone(precomputedZone);
      return;
    }

    let cancelled = false;
    setTopZone(undefined);
    fetchActivityStreams(activity.id)
      .then((streams) => {
        if (cancelled) return;
        const zones = computeHrZones(streams, hrProfile);
        setTopZone(zones.length > 0 ? zones.reduce((a, b) => (b.seconds > a.seconds ? b : a)) : null);
      })
      .catch(() => {
        if (!cancelled) setTopZone(null);
      });
    return () => {
      cancelled = true;
    };
  }, [activity.id, activity.primaryHrZone, activity.primaryHrZoneSeconds, activity.primaryHrZonePct, hrProfile]);

  return (
    <button className="latest-run" onClick={() => onOpen(activity.id)}>
      <span className="latest-run-head">
        <span>
          <strong>{activity.name}</strong>
          <span className="kpi-sub">
            {new Date(activity.startedAt).toLocaleTimeString("es-ES", { hour: "2-digit", minute: "2-digit" })}
          </span>
        </span>
        <span className="sport-chip">{activity.sportType.replace("_", " ")}</span>
      </span>

      <span className="mini-stats">
        <span>
          <span className="kpi-label">Distancia</span>
          <strong>{(activity.distanceMeters / 1000).toFixed(2)} km</strong>
        </span>
        <span>
          <span className="kpi-label">Tiempo</span>
          <strong>{formatDuration(activity.movingSeconds)}</strong>
        </span>
        <span>
          <span className="kpi-label">Ritmo</span>
          <strong>{formatPace(activity.avgPaceSecPerKm)}</strong>
        </span>
        <span>
          <span className="kpi-label">FC media</span>
          <strong>{activity.avgHr ? `${activity.avgHr} bpm` : "—"}</strong>
        </span>
        <span>
          <span className="kpi-label">Desnivel +</span>
          <strong>{activity.elevationGainMeters != null ? `${Math.round(activity.elevationGainMeters)} m` : "—"}</strong>
        </span>
        <span>
          <span className="kpi-label">Zona principal</span>
          {topZone ? (
            <>
              <strong style={{ color: topZone.color }}>{topZone.label}</strong>
              <span className="kpi-sub">
                {Math.round(topZone.pct)}% · {Math.round(topZone.seconds / 60)} min
              </span>
            </>
          ) : (
            <strong>{topZone === undefined ? "…" : "—"}</strong>
          )}
        </span>
      </span>
    </button>
  );
}

export function TodayView({
  activities,
  load,
  dailyHealth,
  raceGoals,
  personalRecords,
  hrProfile,
  onOpenActivity,
  onNavigate
}: TodayViewProps) {
  const latestLoad = load.length > 0 ? load[load.length - 1] : null;

  const weekStart = startOfWeek(new Date());
  const weekRuns = activities.filter((a) => new Date(a.startedAt) >= weekStart);
  const weekKm = weekRuns.reduce((sum, a) => sum + a.distanceMeters / 1000, 0);

  // Activities arrive newest first; the last training day is shown in chronological order.
  const latestActivity = activities.length > 0 ? activities[0] : null;
  const lastDay = latestActivity ? new Date(latestActivity.startedAt) : null;
  const lastDayRuns = activities
    .filter((a) => new Date(a.startedAt).toDateString() === lastDay?.toDateString())
    .reverse();

  const latestVo2Row = dailyHealth.find((d) => d.vo2_max != null) ?? null;
  const latestHrvRow = dailyHealth.find((d) => d.hrv_avg_ms != null) ?? null;
  const latestSleepRow = dailyHealth.find((d) => d.sleep_seconds != null && d.sleep_seconds > 0) ?? null;
  const recoveryHours = estimateRecoveryHours(latestActivity, latestLoad);

  const prByKey = new Map(personalRecords.map((pr) => [pr.distanceKey, pr]));

  const zoneFloors = [
    hrProfile?.zone1Floor ?? 100,
    hrProfile?.zone2Floor ?? 125,
    hrProfile?.zone3Floor ?? 145,
    hrProfile?.zone4Floor ?? 165,
    hrProfile?.zone5Floor ?? 180
  ];

  const upcomingGoals = raceGoals.filter(
    (g) => g.goal.status === "active" && g.daysRemaining >= 0 && !g.goal.completedActivityId
  );
  const primaryGoal = upcomingGoals.find((g) => g.goal.isPrimary) ?? upcomingGoals[0] ?? null;

  return (
    <div className="stack">
      <section className="kpi-grid">
        <FreshnessCard latestLoad={latestLoad} />
        <div className="card kpi-card">
          <span className="kpi-label">Volumen esta semana</span>
          <strong className="kpi-value">{weekKm.toFixed(1)} km</strong>
          <span className="kpi-sub">
            {weekRuns.length} {weekRuns.length === 1 ? "sesión" : "sesiones"} desde el lunes
          </span>
        </div>
      </section>

      <section className="card">
        <div className="card-header">
          <div>
            <h2>Salud y recuperación</h2>
            <p className="muted">Últimos indicadores fisiológicos y recuperación estimada.</p>
          </div>
        </div>
        <div className="health-grid">
          <div className="health-tile">
            <span className="kpi-label">VO2 max</span>
            <strong className="kpi-value">
              {latestVo2Row?.vo2_max != null ? latestVo2Row.vo2_max.toFixed(1) : "—"}
            </strong>
            <span className="kpi-sub">
              {latestVo2Row ? `ml/kg/min · ${formatHealthDateSub(latestVo2Row.date)}` : "Sin datos"}
            </span>
          </div>

          <div className="health-tile">
            <span className="kpi-label">Tiempo de recuperación</span>
            <strong className={`kpi-value ${recoveryHours === 0 ? "text-good" : ""}`}>
              {recoveryHours == null ? "—" : recoveryHours === 0 ? "Recuperado" : `${recoveryHours} h`}
            </strong>
            <span className="kpi-sub">
              {recoveryHours == null ? "Sin sesiones recientes" : "Estimado según carga reciente"}
            </span>
          </div>

          {latestHrvRow?.hrv_avg_ms != null && (
            <div className="health-tile">
              <span className="kpi-label">HRV</span>
              <strong className="kpi-value">{Math.round(latestHrvRow.hrv_avg_ms)} ms</strong>
              <span className="kpi-sub">
                {latestHrvRow.hrv_status ? `${latestHrvRow.hrv_status} · ` : ""}
                {formatHealthDateSub(latestHrvRow.date)}
              </span>
            </div>
          )}

          <div className="health-tile">
            <span className="kpi-label">Duración del sueño</span>
            <strong className="kpi-value">{formatSleepDuration(latestSleepRow?.sleep_seconds ?? null)}</strong>
            <span className="kpi-sub">
              {latestSleepRow
                ? `${latestSleepRow.sleep_score != null ? `Nota ${latestSleepRow.sleep_score} · ` : ""}${formatHealthDateSub(latestSleepRow.date)}`
                : "Sin datos"}
            </span>
          </div>
        </div>
      </section>

      <div className="two-col">
        <section className="card spotlight-card">
          <div className="card-header">
            <h2>Objetivo principal</h2>
            <button className="btn-ghost" onClick={() => onNavigate("goals")}>
              Gestionar objetivos →
            </button>
          </div>

          {primaryGoal ? (
            <div className="goal-spotlight">
              <div className="goal-spotlight-top">
                <div>
                  <h3 className="goal-title">{primaryGoal.goal.name}</h3>
                  <p className="muted">
                    {formatDistanceKm(primaryGoal.goal.distanceMeters)} ·{" "}
                    {new Date(primaryGoal.goal.raceDate + "T00:00:00").toLocaleDateString()}
                  </p>
                </div>
                <Countdown days={primaryGoal.daysRemaining} />
              </div>

              <div className="goal-metrics">
                <div>
                  <span className="kpi-label">Objetivo</span>
                  <strong>{formatDuration(primaryGoal.goal.targetTimeSeconds)}</strong>
                  <span className="kpi-sub">{formatPace(primaryGoal.targetPaceSecPerKm)}</span>
                </div>
                <div>
                  <span className="kpi-label">Estimación actual</span>
                  <strong>
                    {primaryGoal.currentEstimate
                      ? formatDuration(Math.round(primaryGoal.currentEstimate.estimatedSeconds))
                      : "—"}
                  </strong>
                  <span className="kpi-sub">
                    {primaryGoal.currentEstimate
                      ? `Rango ${formatDuration(Math.round(primaryGoal.currentEstimate.fastSeconds))} – ${formatDuration(Math.round(primaryGoal.currentEstimate.slowSeconds))}`
                      : "Sin esfuerzos recientes"}
                  </span>
                </div>
                <div>
                  <span className="kpi-label">Brecha</span>
                  <strong className={primaryGoal.gapSeconds != null && primaryGoal.gapSeconds <= 0 ? "text-good" : "text-warn"}>
                    {formatGap(primaryGoal.gapSeconds)}
                  </strong>
                  {primaryGoal.gapSecPerKm != null && (
                    <span className="kpi-sub">
                      {primaryGoal.gapSecPerKm > 0 ? `+${primaryGoal.gapSecPerKm.toFixed(1)}` : primaryGoal.gapSecPerKm.toFixed(1)} s/km
                    </span>
                  )}
                </div>
              </div>
            </div>
          ) : (
            <div className="empty-box">
              <p className="empty">
                No tienes ningún objetivo próximo activo (por ejemplo, <em>10K Pamplona · 33:00</em>).
              </p>
              <button className="btn-primary" onClick={() => onNavigate("goals")}>
                Ir a Objetivos
              </button>
            </div>
          )}
        </section>

        <section className="card">
          <div className="card-header">
            <div>
              <h2>Último día entrenado</h2>
              {lastDay && (
                <p className="muted">
                  {lastDay.toLocaleDateString("es-ES", { weekday: "long", day: "numeric", month: "long" })}
                  {lastDayRuns.length > 1 && ` · ${lastDayRuns.length} actividades`}
                </p>
              )}
            </div>
          </div>

          {lastDayRuns.length > 0 ? (
            <div className="day-activities">
              {lastDayRuns.map((a) => (
                <DayActivity key={a.id} activity={a} hrProfile={hrProfile} onOpen={onOpenActivity} />
              ))}
            </div>
          ) : (
            <p className="empty">No hay carreras importadas todavía.</p>
          )}
        </section>
      </div>

      <div className="two-col">
        <section className="card">
          <div className="card-header">
            <div>
              <h2>Mejores tiempos</h2>
              <p className="muted">Tus marcas en 5K, 10K, 21K y 42K.</p>
            </div>
            <button className="btn-ghost" onClick={() => onNavigate("goals")}>
              Gestionar →
            </button>
          </div>

          <div className="pr-mini-grid">
            {PR_DISTANCES.map((dist) => {
              const pr = prByKey.get(dist.key);
              const pace = pr ? computePaceForDistance(pr.timeSeconds, dist.meters) : null;
              const linked = pr?.linkedActivity ?? null;

              if (linked && pr) {
                return (
                  <button
                    key={dist.key}
                    type="button"
                    className="pr-mini-tile clickable"
                    onClick={() => onOpenActivity(linked.id)}
                  >
                    <div className="pr-mini-head">
                      <span className="kpi-label">{dist.label}</span>
                      <span className="linked-activity-cta">Ver →</span>
                    </div>
                    <strong className="pr-mini-time">{formatDuration(pr.timeSeconds)}</strong>
                    <span className="kpi-sub">{formatPace(pace)}</span>
                    <span className="kpi-sub pr-mini-act">{linked.name}</span>
                  </button>
                );
              }

              return (
                <div key={dist.key} className="pr-mini-tile">
                  <div className="pr-mini-head">
                    <span className="kpi-label">{dist.label}</span>
                    {pr && <span className="mini-tag">Manual</span>}
                  </div>
                  <strong className="pr-mini-time">{pr ? formatDuration(pr.timeSeconds) : "—"}</strong>
                  <span className="kpi-sub">
                    {pr ? formatPace(pace) : "Sin marca"}
                  </span>
                </div>
              );
            })}
          </div>
        </section>

        <section className="card">
          <div className="card-header">
            <div>
              <h2>Zonas de frecuencia cardíaca</h2>
              <p className="muted">
                {hrProfile
                  ? `FC reposo ${hrProfile.restingHr} bpm · FC máx ${hrProfile.maxHr} bpm${hrProfile.lactateThresholdHr ? ` · Umbral ${hrProfile.lactateThresholdHr} bpm` : ""}`
                  : "Umbrales por defecto (sincroniza Garmin para usar tus zonas)"}
              </p>
            </div>
          </div>

          <div className="hr-thresholds-list">
            {HR_ZONES_META.map((meta, idx) => {
              const floor = zoneFloors[idx];
              const ceiling = idx < 4 ? zoneFloors[idx + 1] - 1 : null;
              const rangeText = ceiling != null ? `${floor} – ${ceiling} bpm` : `≥ ${floor} bpm`;
              return (
                <div key={meta.zone} className="hr-threshold-row">
                  <span className="row-gap">
                    <span className="zone-dot" style={{ background: meta.color }} />
                    <strong>{meta.label}</strong>
                  </span>
                  <span className="hr-threshold-range">{rangeText}</span>
                </div>
              );
            })}
          </div>
        </section>
      </div>
    </div>
  );
}
