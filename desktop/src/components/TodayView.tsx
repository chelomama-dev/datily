import { useEffect, useState } from "react";
import {
  ActivitySummary,
  AthleteHeartRateProfile,
  RaceGoalProgress,
  TrainingLoadPoint,
  fetchActivityStreams,
  formatDuration,
  formatPace
} from "../api";
import { HrZoneTime, computeHrZones } from "../hrZones";

interface TodayViewProps {
  activities: ActivitySummary[];
  load: TrainingLoadPoint[];
  raceGoals: RaceGoalProgress[];
  hrProfile: AthleteHeartRateProfile | null;
  onOpenActivity: (id: string) => void;
  onNavigate: (tab: "today" | "activities" | "progress") => void;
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

function startOfWeek(now: Date): Date {
  const daysSinceMonday = (now.getDay() + 6) % 7;
  return new Date(now.getFullYear(), now.getMonth(), now.getDate() - daysSinceMonday);
}

function formatGap(gapSec: number | null): string {
  if (gapSec == null) return "Sin estimación reciente";
  const abs = Math.abs(Math.round(gapSec));
  const m = Math.floor(abs / 60);
  const s = abs % 60;
  const formatted = m > 0 ? `${m}:${s.toString().padStart(2, "0")}` : `${s}s`;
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
  // undefined while loading, null when there is no heart rate data.
  const [topZone, setTopZone] = useState<HrZoneTime | null | undefined>(undefined);

  useEffect(() => {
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
  }, [activity.id, hrProfile]);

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

export function TodayView({ activities, load, raceGoals, hrProfile, onOpenActivity, onNavigate }: TodayViewProps) {
  const latestLoad = load.length > 0 ? load[load.length - 1] : null;

  const weekStart = startOfWeek(new Date());
  const weekRuns = activities.filter((a) => new Date(a.startedAt) >= weekStart);
  const weekKm = weekRuns.reduce((sum, a) => sum + a.distanceMeters / 1000, 0);

  // Activities arrive newest first; the last training day is shown in chronological order.
  const lastDay = activities.length > 0 ? new Date(activities[0].startedAt) : null;
  const lastDayRuns = activities
    .filter((a) => new Date(a.startedAt).toDateString() === lastDay?.toDateString())
    .reverse();

  const primaryGoal = raceGoals.find((g) => g.goal.isPrimary && g.goal.status === "active")
    ?? raceGoals.find((g) => g.goal.status === "active")
    ?? null;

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

      <div className="two-col">
        <section className="card spotlight-card">
          <div className="card-header">
            <h2>Objetivo principal</h2>
            <button className="btn-ghost" onClick={() => onNavigate("progress")}>
              Gestionar objetivos →
            </button>
          </div>

          {primaryGoal ? (
            <div className="goal-spotlight">
              <div className="goal-spotlight-top">
                <div>
                  <h3 className="goal-title">{primaryGoal.goal.name}</h3>
                  <p className="muted">
                    {(primaryGoal.goal.distanceMeters / 1000).toFixed(1)} km ·{" "}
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
                Aún no has marcado ningún objetivo (por ejemplo, <em>10K Pamplona · 33:00</em>).
              </p>
              <button className="btn-primary" onClick={() => onNavigate("progress")}>
                Crear objetivo de carrera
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
    </div>
  );
}
