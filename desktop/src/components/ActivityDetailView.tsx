import { FormEvent, useEffect, useMemo, useState } from "react";
import {
  ActivityDetailResponse,
  ActivityStreams,
  AthleteHeartRateProfile,
  PersonalRecordDistanceKey,
  PersonalRecordSummary,
  RaceGoalProgress,
  deletePersonalRecord,
  fetchActivityDetail,
  fetchActivityStreams,
  formatDistanceKm,
  formatDuration,
  formatPace,
  linkRaceGoalActivity,
  unlinkRaceGoalActivity,
  upsertPersonalRecord
} from "../api";
import { computeHrZones } from "../hrZones";
import { ConfirmDialog } from "./ConfirmDialog";
import { PR_DISTANCES } from "./GoalsView";
import { ModalDialog } from "./ModalDialog";

interface ActivityDetailViewProps {
  activityId: string;
  hrProfile: AthleteHeartRateProfile | null;
  raceGoals: RaceGoalProgress[];
  personalRecords: PersonalRecordSummary[];
  onRefreshGoals: () => Promise<void>;
  onRefreshPersonalRecords: () => Promise<void>;
  onNavigateToGoals: () => void;
  onBack: () => void;
}

interface ChartPoint {
  idx: number;
  t: number;
  distKm: number;
  paceSecKm: number | null;
  hr: number | null;
  alt: number | null;
  cadence: number | null;
  lat: number | null;
  lon: number | null;
}

function downsample(streams: ActivityStreams, maxPoints = 320): ChartPoint[] {
  const n = streams.sampleCount;
  if (n === 0) return [];
  const step = Math.max(1, Math.ceil(n / maxPoints));
  const pts: ChartPoint[] = [];

  for (let i = 0; i < n; i += step) {
    const speed = streams.speed[i];
    const paceSecKm = speed != null && speed > 0.8 ? Math.min(720, Math.max(150, 1000 / speed)) : null;
    pts.push({
      idx: i,
      t: streams.timestamps[i] ?? i,
      distKm: (streams.distance[i] ?? 0) / 1000,
      paceSecKm,
      hr: streams.heartRate[i] ?? null,
      alt: streams.altitude[i] ?? null,
      cadence: streams.cadence[i] ?? null,
      lat: streams.lat[i] ?? null,
      lon: streams.lon[i] ?? null
    });
  }
  return pts;
}

function colorForRatio(t: number, invert = false): string {
  const clamped = Math.max(0, Math.min(1, invert ? 1 - t : t));
  // Smooth blue -> emerald -> amber -> red gradient
  const hue = 215 - clamped * 210;
  return `hsl(${hue.toFixed(0)}, 85%, 56%)`;
}

function workoutQualityTag(detail: ActivityDetailResponse, hrProfile: AthleteHeartRateProfile | null): string {
  const { activity } = detail;
  const distKm = activity.distanceMeters / 1000;

  if (hrProfile?.zone2Floor && hrProfile.zone3Floor && activity.avgHr) {
    if (activity.avgHr < hrProfile.zone3Floor) return "Rodaje aeróbico";
    if (hrProfile.zone4Floor && activity.avgHr < hrProfile.zone4Floor) return "Ritmo tempo / Z3";
    return "Esfuerzo intenso / umbral";
  }
  if (distKm >= 18) return "Tirada larga";
  return "Sesión de carrera";
}

export function ActivityDetailView({
  activityId,
  hrProfile,
  raceGoals,
  personalRecords,
  onRefreshGoals,
  onRefreshPersonalRecords,
  onNavigateToGoals,
  onBack
}: ActivityDetailViewProps) {
  const [detail, setDetail] = useState<ActivityDetailResponse | null>(null);
  const [streams, setStreams] = useState<ActivityStreams | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string>("");
  const [mapColorBy, setMapColorBy] = useState<"pace" | "hr">("pace");
  const [hoverIdx, setHoverIdx] = useState<number | null>(null);
  const [selectedGoalId, setSelectedGoalId] = useState<string>("");
  const [linkGoalDialogOpen, setLinkGoalDialogOpen] = useState(false);
  const [unlinkGoalDialogOpen, setUnlinkGoalDialogOpen] = useState(false);
  const [linkingGoal, setLinkingGoal] = useState(false);
  const [goalActionError, setGoalActionError] = useState("");
  const [selectedPrKey, setSelectedPrKey] = useState<PersonalRecordDistanceKey | "">("");
  const [linkPrDialogOpen, setLinkPrDialogOpen] = useState(false);
  const [unlinkPrDialogOpen, setUnlinkPrDialogOpen] = useState(false);
  const [linkingPr, setLinkingPr] = useState(false);
  const [prActionError, setPrActionError] = useState("");

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    setError("");
    setHoverIdx(null);

    Promise.all([fetchActivityDetail(activityId), fetchActivityStreams(activityId)])
      .then(([d, s]) => {
        if (cancelled) return;
        setDetail(d);
        setStreams(s);
      })
      .catch((err) => {
        if (cancelled) return;
        setError(err instanceof Error ? err.message : "No se pudo cargar la actividad.");
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [activityId]);

  const points = useMemo(() => (streams ? downsample(streams, 320) : []), [streams]);

  const gpsPoints = useMemo(
    () => points.filter((p) => p.lat != null && p.lon != null),
    [points]
  );

  const hrZones = useMemo(() => computeHrZones(streams, hrProfile), [streams, hrProfile]);

  const linkedGoals = useMemo(
    () => raceGoals.filter((g) => g.goal.completedActivityId === activityId),
    [raceGoals, activityId]
  );

  const availableGoals = useMemo(
    () => raceGoals.filter((g) => !g.goal.completedActivityId),
    [raceGoals]
  );

  const prByKey = useMemo(
    () => new Map(personalRecords.map((pr) => [pr.distanceKey, pr])),
    [personalRecords]
  );

  const linkedPrs = useMemo(
    () => personalRecords.filter((pr) => pr.activityId === activityId),
    [personalRecords, activityId]
  );

  const availablePrDistances = useMemo(
    () => PR_DISTANCES.filter((d) => !linkedPrs.some((pr) => pr.distanceKey === d.key)),
    [linkedPrs]
  );

  useEffect(() => {
    if (availableGoals.length === 0) {
      setSelectedGoalId("");
    } else if (!availableGoals.some((g) => g.goal.id === selectedGoalId)) {
      setSelectedGoalId(availableGoals[0].goal.id);
    }
  }, [availableGoals, selectedGoalId]);

  useEffect(() => {
    if (availablePrDistances.length === 0) {
      setSelectedPrKey("");
      return;
    }
    if (selectedPrKey && availablePrDistances.some((d) => d.key === selectedPrKey)) {
      return;
    }
    // Preselect the distance closest to the activity's distance.
    const distMeters = detail?.activity.distanceMeters;
    if (distMeters != null && distMeters > 0) {
      const closest = availablePrDistances.reduce((best, curr) =>
        Math.abs(curr.meters - distMeters) < Math.abs(best.meters - distMeters) ? curr : best
      );
      setSelectedPrKey(closest.key);
    } else {
      setSelectedPrKey(availablePrDistances[0].key);
    }
  }, [availablePrDistances, selectedPrKey, detail?.activity.distanceMeters]);

  async function handleLinkPr(e: FormEvent) {
    e.preventDefault();
    if (!selectedPrKey) return;
    setPrActionError("");
    setLinkingPr(true);
    try {
      await upsertPersonalRecord(selectedPrKey, { activityId });
      await onRefreshPersonalRecords();
      setLinkPrDialogOpen(false);
    } catch (err) {
      setPrActionError(err instanceof Error ? err.message : "No se pudo enlazar el mejor tiempo.");
    } finally {
      setLinkingPr(false);
    }
  }

  async function handleConfirmUnlinkPr() {
    if (linkedPrs.length === 0) return;
    setPrActionError("");
    setLinkingPr(true);
    try {
      await Promise.all(linkedPrs.map((pr) => deletePersonalRecord(pr.distanceKey)));
      await onRefreshPersonalRecords();
      setUnlinkPrDialogOpen(false);
    } catch (err) {
      setPrActionError(err instanceof Error ? err.message : "No se pudo desenlazar el mejor tiempo.");
      setUnlinkPrDialogOpen(false);
    } finally {
      setLinkingPr(false);
    }
  }

  async function handleLinkGoal(e: FormEvent) {
    e.preventDefault();
    if (!selectedGoalId) return;
    setGoalActionError("");
    setLinkingGoal(true);
    try {
      await linkRaceGoalActivity(selectedGoalId, activityId);
      await onRefreshGoals();
      setLinkGoalDialogOpen(false);
    } catch (err) {
      setGoalActionError(err instanceof Error ? err.message : "No se pudo enlazar el objetivo.");
    } finally {
      setLinkingGoal(false);
    }
  }

  async function handleConfirmUnlinkGoal() {
    if (linkedGoals.length === 0) return;
    setGoalActionError("");
    setLinkingGoal(true);
    try {
      await Promise.all(linkedGoals.map((item) => unlinkRaceGoalActivity(item.goal.id)));
      await onRefreshGoals();
      setUnlinkGoalDialogOpen(false);
    } catch (err) {
      setGoalActionError(err instanceof Error ? err.message : "No se pudo desenlazar el objetivo.");
      setUnlinkGoalDialogOpen(false);
    } finally {
      setLinkingGoal(false);
    }
  }

  const hoveredPoint = hoverIdx != null && points[hoverIdx] ? points[hoverIdx] : null;

  if (loading) {
    return (
      <section className="card">
        <button className="btn-ghost" onClick={onBack}>← Volver</button>
        <p className="muted" style={{ marginTop: 12 }}>Cargando detalle y streams...</p>
      </section>
    );
  }

  if (error || !detail) {
    return (
      <section className="card">
        <button className="btn-ghost" onClick={onBack}>← Volver</button>
        <p className="text-warn" style={{ marginTop: 12 }}>{error || "Actividad no encontrada."}</p>
      </section>
    );
  }

  const { activity, laps, bestEfforts } = detail;

  const linkedPrLabels = linkedPrs.map((pr) => {
    const distMeta = PR_DISTANCES.find((d) => d.key === pr.distanceKey);
    return distMeta?.label ?? pr.distanceKey;
  });

  const linkedGoalNames = linkedGoals.map((item) => item.goal.name);

  return (
    <div className="stack">
      <section className="card">
        <div className="detail-nav-row">
          <button className="btn-ghost" onClick={onBack}>← Volver a actividades</button>
          <div className="row-gap">
            <button
              type="button"
              className="btn-secondary"
              onClick={() => {
                setGoalActionError("");
                if (linkedGoals.length > 0) {
                  setUnlinkGoalDialogOpen(true);
                } else {
                  setLinkGoalDialogOpen(true);
                }
              }}
            >
              {linkedGoals.length > 0 ? "Desenlazar objetivo" : "Enlazar objetivo"}
            </button>
            <button
              type="button"
              className="btn-secondary"
              onClick={() => {
                setPrActionError("");
                if (linkedPrs.length > 0) {
                  setUnlinkPrDialogOpen(true);
                } else {
                  setLinkPrDialogOpen(true);
                }
              }}
            >
              {linkedPrs.length > 0 ? "Desenlazar mejor tiempo" : "Enlazar mejor tiempo"}
            </button>
          </div>
        </div>

        <div className="detail-top">
          <div>
            <div className="detail-title-row">
              <h2 className="detail-title">{activity.name}</h2>
              {linkedPrs.map((pr) => {
                const distMeta = PR_DISTANCES.find((d) => d.key === pr.distanceKey);
                return (
                  <span key={pr.distanceKey} className="pill good">
                    Record {distMeta?.label ?? pr.distanceKey}
                  </span>
                );
              })}
              {linkedGoals.map((item) => (
                <span key={item.goal.id} className="pill accent">
                  {item.goal.name}
                </span>
              ))}
            </div>
            <p className="muted">
              {new Date(activity.startedAt).toLocaleString(undefined, {
                weekday: "long",
                day: "numeric",
                month: "long",
                year: "numeric",
                hour: "2-digit",
                minute: "2-digit"
              })}
            </p>
          </div>
          <div className="row-gap">
            <span className="pill neutral">{workoutQualityTag(detail, hrProfile)}</span>
            {gpsPoints.length === 0 && <span className="pill warn">Sin GPS / Cinta</span>}
          </div>
        </div>

        <div className="detail-kpis">
          <div>
            <span className="kpi-label">Distancia</span>
            <strong>{(activity.distanceMeters / 1000).toFixed(2)} km</strong>
          </div>
          <div>
            <span className="kpi-label">Tiempo</span>
            <strong>{formatDuration(activity.movingSeconds)}</strong>
          </div>
          <div>
            <span className="kpi-label">Ritmo medio</span>
            <strong>{formatPace(activity.avgPaceSecPerKm)}</strong>
          </div>
          <div>
            <span className="kpi-label">GAP</span>
            <strong>{formatPace(activity.gapSecPerKm)}</strong>
          </div>
          <div>
            <span className="kpi-label">FC Media / Máx</span>
            <strong>
              {activity.avgHr ?? "—"} / {activity.maxHr ?? "—"} bpm
            </strong>
          </div>
          <div>
            <span className="kpi-label">Cadencia</span>
            <strong>{activity.avgCadence ? `${activity.avgCadence} ppm` : "—"}</strong>
          </div>
          <div>
            <span className="kpi-label">Desnivel +</span>
            <strong>{activity.elevationGainMeters != null ? `${Math.round(activity.elevationGainMeters)} m` : "—"}</strong>
          </div>
        </div>
      </section>

      {gpsPoints.length > 1 && (
        <section className="card">
          <div className="card-header">
            <h2>Recorrido GPS</h2>
            <div className="segmented">
              <button
                className={mapColorBy === "pace" ? "seg-btn active" : "seg-btn"}
                onClick={() => setMapColorBy("pace")}
              >
                Color por Ritmo
              </button>
              <button
                className={mapColorBy === "hr" ? "seg-btn active" : "seg-btn"}
                onClick={() => setMapColorBy("hr")}
              >
                Color por FC
              </button>
            </div>
          </div>
          <RouteMapSvg
            points={points}
            colorBy={mapColorBy}
            hoverIdx={hoverIdx}
            onHover={setHoverIdx}
          />
        </section>
      )}

      {points.length > 2 && (
        <section className="card">
          <div className="card-header wrap">
            <h2>Gráficas sincronizadas</h2>
            <div className="hover-readout">
              {hoveredPoint ? (
                <>
                  <span><strong>{hoveredPoint.distKm.toFixed(2)} km</strong> · {formatDuration(hoveredPoint.t)}</span>
                  <span>Ritmo: <strong>{formatPace(hoveredPoint.paceSecKm)}</strong></span>
                  <span>FC: <strong>{hoveredPoint.hr ? `${hoveredPoint.hr} bpm` : "—"}</strong></span>
                  <span>Alt: <strong>{hoveredPoint.alt != null ? `${Math.round(hoveredPoint.alt)} m` : "—"}</strong></span>
                  <span>Cad: <strong>{hoveredPoint.cadence ? `${hoveredPoint.cadence}` : "—"}</strong></span>
                </>
              ) : (
                <span className="muted">Pasa el ratón por las gráficas para sincronizar con el mapa</span>
              )}
            </div>
          </div>

          <div className="charts-stack">
            <SyncTrackChart
              title="Ritmo"
              unit="/km"
              color="#e5b887"
              points={points}
              accessor={(p) => p.paceSecKm}
              invertY
              formatValue={(v) => formatPace(v)}
              hoverIdx={hoverIdx}
              onHover={setHoverIdx}
            />
            <SyncTrackChart
              title="Frecuencia Cardíaca"
              unit="bpm"
              color="#f87171"
              points={points}
              accessor={(p) => p.hr}
              formatValue={(v) => `${Math.round(v)} bpm`}
              hoverIdx={hoverIdx}
              onHover={setHoverIdx}
            />
            <SyncTrackChart
              title="Altitud"
              unit="m"
              color="#34d399"
              points={points}
              accessor={(p) => p.alt}
              filled
              formatValue={(v) => `${Math.round(v)} m`}
              hoverIdx={hoverIdx}
              onHover={setHoverIdx}
            />
            <SyncTrackChart
              title="Cadencia"
              unit="ppm"
              color="#c084fc"
              points={points}
              accessor={(p) => p.cadence}
              formatValue={(v) => `${Math.round(v)} ppm`}
              hoverIdx={hoverIdx}
              onHover={setHoverIdx}
            />
          </div>
        </section>
      )}

      <div className="two-col">
        {hrZones.length > 0 && (
          <section className="card">
            <h2>Distribución por zonas de FC</h2>
            <div className="zones-list">
              {hrZones.map((z) => (
                <div key={z.label} className="zone-row">
                  <div className="zone-meta">
                    <span>{z.label} <small className="muted">(≥{z.floor})</small></span>
                    <span>
                      <strong>{z.pct.toFixed(0)}%</strong> · {formatDuration(Math.round(z.seconds))}
                    </span>
                  </div>
                  <div className="zone-bar-bg">
                    <div className="zone-bar-fill" style={{ width: `${z.pct}%`, background: z.color }} />
                  </div>
                </div>
              ))}
            </div>
          </section>
        )}

        {bestEfforts.length > 0 && (
          <section className="card">
            <h2>Mejores esfuerzos en esta carrera</h2>
            <div className="efforts-grid">
              {bestEfforts.map((be) => (
                <div key={be.effortName} className="effort-tile">
                  <span className="kpi-label">{be.effortName}</span>
                  <strong>{formatDuration(Math.round(be.elapsedSeconds))}</strong>
                  <span className="kpi-sub">
                    {formatPace(be.elapsedSeconds / (be.distanceMeters / 1000))}
                    {be.avgHr ? ` · ${be.avgHr} bpm` : ""}
                  </span>
                </div>
              ))}
            </div>
          </section>
        )}
      </div>

      {laps.length > 0 && (
        <section className="card">
          <h2>Parciales / Laps ({laps.length})</h2>
          <div className="table-wrap">
            <table className="runs-table">
              <thead>
                <tr>
                  <th>#</th>
                  <th>Distancia</th>
                  <th>Tiempo</th>
                  <th>Ritmo</th>
                  <th>FC Media</th>
                  <th>FC Máx</th>
                  <th>Cadencia</th>
                  <th>Desnivel +</th>
                </tr>
              </thead>
              <tbody>
                {laps.map((l) => (
                  <tr key={l.lapIndex}>
                    <td>{l.lapIndex}</td>
                    <td>{(l.distanceMeters / 1000).toFixed(2)} km</td>
                    <td>{formatDuration(Math.round(l.elapsedSeconds))}</td>
                    <td>{formatPace(l.avgPaceSecPerKm)}</td>
                    <td>{l.avgHr ? `${l.avgHr} bpm` : "—"}</td>
                    <td>{l.maxHr ? `${l.maxHr} bpm` : "—"}</td>
                    <td>{l.avgCadence ? `${l.avgCadence} ppm` : "—"}</td>
                    <td>{l.elevationGainMeters != null ? `${Math.round(l.elevationGainMeters)} m` : "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      <ModalDialog
        open={linkGoalDialogOpen}
        title="Enlazar objetivo"
        subtitle="Selecciona un objetivo de carrera para enlazarlo con esta actividad."
        busy={linkingGoal}
        onClose={() => setLinkGoalDialogOpen(false)}
      >
        {availableGoals.length > 0 ? (
          <form className="modal-form" onSubmit={handleLinkGoal}>
            <label className="form-notes-field">
              <span>Objetivo</span>
              <select
                className="input"
                aria-label="Seleccionar objetivo para enlazar"
                value={selectedGoalId}
                onChange={(e) => setSelectedGoalId(e.target.value)}
                disabled={linkingGoal}
              >
                {availableGoals.map((item) => (
                  <option key={item.goal.id} value={item.goal.id}>
                    {item.goal.name} · {formatDistanceKm(item.goal.distanceMeters)} ·{" "}
                    {new Date(item.goal.raceDate + "T00:00:00").toLocaleDateString()} ({formatDuration(item.goal.targetTimeSeconds)})
                  </option>
                ))}
              </select>
            </label>
            {goalActionError && <p className="text-warn">{goalActionError}</p>}
            <div className="modal-actions">
              <button
                type="button"
                className="btn-secondary"
                onClick={() => setLinkGoalDialogOpen(false)}
                disabled={linkingGoal}
              >
                Cancelar
              </button>
              <button type="submit" className="btn-primary" disabled={!selectedGoalId || linkingGoal}>
                {linkingGoal ? "Enlazando..." : "Enlazar objetivo"}
              </button>
            </div>
          </form>
        ) : (
          <div className="modal-form">
            <p className="muted">No tienes objetivos disponibles para enlazar.</p>
            <div className="modal-actions">
              <button
                type="button"
                className="btn-secondary"
                onClick={() => setLinkGoalDialogOpen(false)}
              >
                Cerrar
              </button>
              <button
                type="button"
                className="btn-primary"
                onClick={() => {
                  setLinkGoalDialogOpen(false);
                  onNavigateToGoals();
                }}
              >
                Ir a Objetivos →
              </button>
            </div>
          </div>
        )}
      </ModalDialog>

      <ConfirmDialog
        open={unlinkGoalDialogOpen}
        title="Desenlazar objetivo"
        message={
          linkedGoalNames.length > 0
            ? `¿Seguro que quieres desenlazar esta actividad del objetivo "${linkedGoalNames.join(", ")}"?`
            : ""
        }
        confirmLabel="Desenlazar"
        busy={linkingGoal}
        onCancel={() => setUnlinkGoalDialogOpen(false)}
        onConfirm={handleConfirmUnlinkGoal}
      />

      <ModalDialog
        open={linkPrDialogOpen}
        title="Enlazar mejor tiempo"
        subtitle="Selecciona la distancia para registrar esta actividad como tu mejor marca."
        busy={linkingPr}
        onClose={() => setLinkPrDialogOpen(false)}
      >
        <form className="modal-form" onSubmit={handleLinkPr}>
          <label className="form-notes-field">
            <span>Distancia</span>
            <select
              className="input"
              aria-label="Seleccionar distancia para mejor tiempo"
              value={selectedPrKey}
              onChange={(e) => setSelectedPrKey(e.target.value as PersonalRecordDistanceKey)}
              disabled={linkingPr}
            >
              {availablePrDistances.map((dist) => {
                const existing = prByKey.get(dist.key);
                return (
                  <option key={dist.key} value={dist.key}>
                    {dist.label}
                    {existing ? ` (actual: ${formatDuration(existing.timeSeconds)})` : " (sin marca)"}
                  </option>
                );
              })}
            </select>
          </label>
          {prActionError && <p className="text-warn">{prActionError}</p>}
          <div className="modal-actions">
            <button
              type="button"
              className="btn-secondary"
              onClick={() => setLinkPrDialogOpen(false)}
              disabled={linkingPr}
            >
              Cancelar
            </button>
            <button type="submit" className="btn-primary" disabled={!selectedPrKey || linkingPr}>
              {linkingPr ? "Enlazando..." : "Enlazar mejor tiempo"}
            </button>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={unlinkPrDialogOpen}
        title="Desenlazar mejor tiempo"
        message={
          linkedPrLabels.length > 0
            ? `¿Seguro que quieres desenlazar esta actividad de tu mejor tiempo en ${linkedPrLabels.join(", ")}? Se eliminará la marca asociada.`
            : ""
        }
        confirmLabel="Desenlazar"
        busy={linkingPr}
        onCancel={() => setUnlinkPrDialogOpen(false)}
        onConfirm={handleConfirmUnlinkPr}
      />
    </div>
  );
}

function RouteMapSvg({
  points,
  colorBy,
  hoverIdx,
  onHover
}: {
  points: ChartPoint[];
  colorBy: "pace" | "hr";
  hoverIdx: number | null;
  onHover: (idx: number | null) => void;
}) {
  const width = 820;
  const height = 280;
  const pad = 24;

  const valid = points
    .map((p, index) => ({ p, index }))
    .filter((item) => item.p.lat != null && item.p.lon != null);

  if (valid.length < 2) return null;

  const lats = valid.map((v) => v.p.lat!);
  const lons = valid.map((v) => v.p.lon!);
  const minLat = Math.min(...lats);
  const maxLat = Math.max(...lats);
  const minLon = Math.min(...lons);
  const maxLon = Math.max(...lons);
  const midLatRad = ((minLat + maxLat) / 2) * (Math.PI / 180);
  const lonScale = Math.cos(midLatRad);

  const spanX = Math.max(1e-6, (maxLon - minLon) * lonScale);
  const spanY = Math.max(1e-6, maxLat - minLat);
  const scale = Math.min((width - pad * 2) / spanX, (height - pad * 2) / spanY);
  const offsetX = (width - spanX * scale) / 2;
  const offsetY = (height - spanY * scale) / 2;

  const project = (lat: number, lon: number) => ({
    x: offsetX + (lon - minLon) * lonScale * scale,
    y: height - (offsetY + (lat - minLat) * scale)
  });

  const metricVals = valid
    .map((v) => (colorBy === "pace" ? v.p.paceSecKm : v.p.hr))
    .filter((v): v is number => v != null);
  const minVal = metricVals.length > 0 ? Math.min(...metricVals) : 0;
  const maxVal = metricVals.length > 0 ? Math.max(...metricVals) : 1;
  const valSpan = Math.max(1, maxVal - minVal);

  const projected = valid.map((v) => ({
    ...v,
    ...project(v.p.lat!, v.p.lon!)
  }));

  const hovered = hoverIdx != null ? projected.find((p) => p.index === hoverIdx) : null;
  const start = projected[0];
  const end = projected[projected.length - 1];

  return (
    <div className="map-box">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="route-svg"
        onMouseLeave={() => onHover(null)}
      >
        {projected.slice(1).map((curr, i) => {
          const prev = projected[i];
          const val = colorBy === "pace" ? curr.p.paceSecKm : curr.p.hr;
          const ratio = val != null ? (val - minVal) / valSpan : 0.5;
          // For pace: lower sec/km = faster = hotter color (invert = true)
          const stroke = colorForRatio(ratio, colorBy === "pace");
          return (
            <line
              key={curr.index}
              x1={prev.x}
              y1={prev.y}
              x2={curr.x}
              y2={curr.y}
              stroke={stroke}
              strokeWidth={3.5}
              strokeLinecap="round"
              onMouseEnter={() => onHover(curr.index)}
            />
          );
        })}

        <circle cx={start.x} cy={start.y} r={5.5} fill="#22c55e" stroke="#140b0e" strokeWidth={2} />
        <circle cx={end.x} cy={end.y} r={5.5} fill="#ef4444" stroke="#140b0e" strokeWidth={2} />
        {hovered && (
          <circle cx={hovered.x} cy={hovered.y} r={7} fill="#ffffff" stroke="#a82d56" strokeWidth={3} />
        )}
      </svg>
      <div className="map-legend">
        <span>🟢 Inicio</span>
        <span>🔴 Fin</span>
        <span className="muted">
          {colorBy === "pace"
            ? `Azul más suave (${formatPace(maxVal)}) → Rojo más rápido (${formatPace(minVal)})`
            : `Azul FC baja (${Math.round(minVal)} bpm) → Rojo FC alta (${Math.round(maxVal)} bpm)`}
        </span>
      </div>
    </div>
  );
}

function SyncTrackChart({
  title,
  color,
  points,
  accessor,
  invertY = false,
  filled = false,
  formatValue,
  hoverIdx,
  onHover
}: {
  title: string;
  unit: string;
  color: string;
  points: ChartPoint[];
  accessor: (p: ChartPoint) => number | null;
  invertY?: boolean;
  filled?: boolean;
  formatValue: (v: number) => string;
  hoverIdx: number | null;
  onHover: (idx: number | null) => void;
}) {
  const width = 820;
  const height = 104;
  const padL = 8;
  const padR = 8;
  const padT = 10;
  const padB = 10;

  const values = points.map(accessor);
  const valid = values.filter((v): v is number => v != null);
  if (valid.length < 2) return null;

  const minVal = Math.min(...valid);
  const maxVal = Math.max(...valid);
  const span = Math.max(1e-4, maxVal - minVal);
  const innerW = width - padL - padR;
  const innerH = height - padT - padB;

  const xOf = (i: number) => padL + (i / Math.max(1, points.length - 1)) * innerW;
  const yOf = (v: number) => {
    const norm = (v - minVal) / span;
    const yRatio = invertY ? norm : 1 - norm;
    return padT + yRatio * innerH;
  };

  let d = "";
  let firstX: number | null = null;
  let lastX: number | null = null;

  for (let i = 0; i < points.length; i++) {
    const v = values[i];
    if (v == null) continue;
    const x = xOf(i);
    const y = yOf(v);
    if (firstX == null) {
      firstX = x;
      d += `M ${x.toFixed(1)} ${y.toFixed(1)}`;
    } else {
      d += ` L ${x.toFixed(1)} ${y.toFixed(1)}`;
    }
    lastX = x;
  }

  const areaD =
    filled && firstX != null && lastX != null
      ? `${d} L ${lastX.toFixed(1)} ${(height - padB).toFixed(1)} L ${firstX.toFixed(1)} ${(height - padB).toFixed(1)} Z`
      : null;

  const hoverVal = hoverIdx != null ? values[hoverIdx] : null;
  const hoverX = hoverIdx != null ? xOf(hoverIdx) : null;
  const hoverY = hoverVal != null ? yOf(hoverVal) : null;

  return (
    <div className="track-chart">
      <div className="track-header">
        <strong>{title}</strong>
        <span className="muted">
          {hoverVal != null
            ? formatValue(hoverVal)
            : `${formatValue(invertY ? maxVal : minVal)} – ${formatValue(invertY ? minVal : maxVal)}`}
        </span>
      </div>
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="track-svg"
        onMouseMove={(e) => {
          const rect = e.currentTarget.getBoundingClientRect();
          const relX = (e.clientX - rect.left) / rect.width;
          const idx = Math.max(0, Math.min(points.length - 1, Math.round(relX * (points.length - 1))));
          onHover(idx);
        }}
        onMouseLeave={() => onHover(null)}
      >
        {areaD && <path d={areaD} fill={color} fillOpacity={0.18} />}
        <path d={d} fill="none" stroke={color} strokeWidth={2} />
        {hoverX != null && (
          <line x1={hoverX} y1={0} x2={hoverX} y2={height} stroke="#94a3b8" strokeDasharray="3 3" strokeWidth={1} />
        )}
        {hoverX != null && hoverY != null && (
          <circle cx={hoverX} cy={hoverY} r={4} fill={color} stroke="#140b0e" strokeWidth={1.5} />
        )}
      </svg>
    </div>
  );
}
