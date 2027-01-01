import { FormEvent, useEffect, useState } from "react";
import {
  ActivitySummary,
  PersonalRecordDistanceKey,
  PersonalRecordSummary,
  RaceGoalProgress,
  computePaceForDistance,
  createRaceGoal,
  deletePersonalRecord,
  deleteRaceGoal,
  fetchActivities,
  formatDistanceKm,
  formatDuration,
  formatPace,
  formatSignedGap,
  formatSignedPaceDiff,
  unlinkRaceGoalActivity,
  updateRaceGoal,
  upsertPersonalRecord
} from "../api";
import { ConfirmDialog } from "./ConfirmDialog";
import { ModalDialog } from "./ModalDialog";

interface GoalsViewProps {
  raceGoals: RaceGoalProgress[];
  personalRecords: PersonalRecordSummary[];
  onRefreshGoals: () => Promise<void>;
  onRefreshPersonalRecords: () => Promise<void>;
  onOpenActivity: (activityId: string) => void;
}

export const PR_DISTANCES: { key: PersonalRecordDistanceKey; label: string; subtitle: string; meters: number }[] = [
  { key: "5k", label: "5K", subtitle: "5 km", meters: 5000 },
  { key: "10k", label: "10K", subtitle: "10 km", meters: 10000 },
  { key: "21k", label: "21K", subtitle: "Media Maratón", meters: 21097.5 },
  { key: "42k", label: "42K", subtitle: "Maratón", meters: 42195 }
];

function parseDecimalKm(input: string): number | null {
  const normalized = input.trim().replace(",", ".");
  if (!normalized) return null;
  const val = Number(normalized);
  return Number.isFinite(val) && val > 0 ? val : null;
}

function parseTimeToSeconds(input: string): number | null {
  const parts = input.trim().split(":").map((p) => Number(p));
  if (parts.some((n) => Number.isNaN(n) || n < 0)) return null;
  if (parts.length === 2) return parts[0] * 60 + parts[1];
  if (parts.length === 3) return parts[0] * 3600 + parts[1] * 60 + parts[2];
  return null;
}

function formatDistanceInputKm(meters: number): string {
  return String(parseFloat((meters / 1000).toFixed(3)));
}

export function GoalsView({
  raceGoals,
  personalRecords,
  onRefreshGoals,
  onRefreshPersonalRecords,
  onOpenActivity
}: GoalsViewProps) {
  // Race Goal dialog state
  const [goalDialogOpen, setGoalDialogOpen] = useState(false);
  const [editingGoal, setEditingGoal] = useState<RaceGoalProgress | null>(null);
  const [goalName, setGoalName] = useState("");
  const [goalDate, setGoalDate] = useState("");
  const [goalDistanceKmText, setGoalDistanceKmText] = useState("10");
  const [goalTimeText, setGoalTimeText] = useState("33:00");
  const [goalPrimary, setGoalPrimary] = useState(true);
  const [goalNotes, setGoalNotes] = useState("");
  const [goalError, setGoalError] = useState("");
  const [savingGoal, setSavingGoal] = useState(false);

  const [actionError, setActionError] = useState("");
  const [unlinkingGoalId, setUnlinkingGoalId] = useState<string | null>(null);
  const [goalToDelete, setGoalToDelete] = useState<RaceGoalProgress | null>(null);
  const [deletingGoal, setDeletingGoal] = useState(false);

  // Personal Record dialog state
  const [prDialogDistance, setPrDialogDistance] = useState<(typeof PR_DISTANCES)[number] | null>(null);
  const [prMode, setPrMode] = useState<"manual" | "activity">("manual");
  const [prTimeText, setPrTimeText] = useState("");
  const [prDate, setPrDate] = useState("");
  const [prNotes, setPrNotes] = useState("");
  const [prSelectedActivityId, setPrSelectedActivityId] = useState<string>("");
  const [prActivitySearch, setPrActivitySearch] = useState("");
  const [prActivityOptions, setPrActivityOptions] = useState<ActivitySummary[]>([]);
  const [prLoadingActivities, setPrLoadingActivities] = useState(false);
  const [prError, setPrError] = useState("");
  const [savingPr, setSavingPr] = useState(false);
  const [prToDelete, setPrToDelete] = useState<{ key: PersonalRecordDistanceKey; label: string } | null>(null);
  const [deletingPr, setDeletingPr] = useState(false);

  const prByKey = new Map(personalRecords.map((pr) => [pr.distanceKey, pr]));

  useEffect(() => {
    if (!prDialogDistance || prMode !== "activity") return;
    let cancelled = false;
    const timer = window.setTimeout(() => {
      setPrLoadingActivities(true);
      fetchActivities({ search: prActivitySearch.trim() || undefined, limit: 25 })
        .then((res) => {
          if (cancelled) return;
          setPrActivityOptions(res.items);
        })
        .catch(() => {
          if (!cancelled) setPrActivityOptions([]);
        })
        .finally(() => {
          if (!cancelled) setPrLoadingActivities(false);
        });
    }, 200);

    return () => {
      cancelled = true;
      window.clearTimeout(timer);
    };
  }, [prDialogDistance, prMode, prActivitySearch]);

  function closeGoalDialog() {
    setGoalDialogOpen(false);
    setEditingGoal(null);
    setGoalError("");
  }

  function openNewGoalDialog() {
    setEditingGoal(null);
    setGoalName("");
    setGoalDate("");
    setGoalDistanceKmText("10");
    setGoalTimeText("33:00");
    setGoalPrimary(
      raceGoals.every((g) => !g.goal.isPrimary || g.daysRemaining < 0 || g.goal.completedActivityId != null)
    );
    setGoalNotes("");
    setGoalError("");
    setGoalDialogOpen(true);
  }

  function openEditGoalDialog(item: RaceGoalProgress) {
    setEditingGoal(item);
    setGoalName(item.goal.name);
    setGoalDate(item.goal.raceDate);
    setGoalDistanceKmText(formatDistanceInputKm(item.goal.distanceMeters));
    setGoalTimeText(formatDuration(item.goal.targetTimeSeconds));
    setGoalPrimary(item.goal.isPrimary);
    setGoalNotes(item.goal.notes ?? "");
    setGoalError("");
    setGoalDialogOpen(true);
  }

  async function handleSaveGoal(e: FormEvent) {
    e.preventDefault();
    setGoalError("");
    const km = parseDecimalKm(goalDistanceKmText);
    const secs = parseTimeToSeconds(goalTimeText);
    if (!goalName.trim() || !goalDate || !km || !secs || secs <= 0) {
      setGoalError("Introduce nombre, fecha, distancia válida en km (ej. 4,7) y tiempo objetivo (mm:ss o hh:mm:ss).");
      return;
    }

    setSavingGoal(true);
    try {
      const distanceMeters = Math.round(km * 1000 * 10) / 10;
      const notes = goalNotes.trim() || null;

      if (editingGoal) {
        await updateRaceGoal(editingGoal.goal.id, {
          name: goalName.trim(),
          raceDate: goalDate,
          distanceMeters,
          targetTimeSeconds: secs,
          isPrimary: goalPrimary,
          status: editingGoal.goal.completedActivityId ? "completed" : editingGoal.goal.status,
          completedActivityId: editingGoal.goal.completedActivityId,
          notes
        });
      } else {
        await createRaceGoal({
          name: goalName.trim(),
          raceDate: goalDate,
          distanceMeters,
          targetTimeSeconds: secs,
          isPrimary: goalPrimary,
          notes
        });
      }
      closeGoalDialog();
      await onRefreshGoals();
    } catch (err) {
      setGoalError(err instanceof Error ? err.message : "No se pudo guardar el objetivo.");
    } finally {
      setSavingGoal(false);
    }
  }

  async function handleUnlinkGoal(goalId: string) {
    setActionError("");
    setUnlinkingGoalId(goalId);
    try {
      await unlinkRaceGoalActivity(goalId);
      await onRefreshGoals();
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "No se pudo desenlazar la actividad.");
    } finally {
      setUnlinkingGoalId(null);
    }
  }

  async function handleConfirmDeleteGoal() {
    if (!goalToDelete) return;
    setActionError("");
    setDeletingGoal(true);
    try {
      await deleteRaceGoal(goalToDelete.goal.id);
      if (editingGoal?.goal.id === goalToDelete.goal.id) {
        closeGoalDialog();
      }
      setGoalToDelete(null);
      await onRefreshGoals();
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "No se pudo eliminar el objetivo.");
      setGoalToDelete(null);
    } finally {
      setDeletingGoal(false);
    }
  }

  function openPrDialog(dist: (typeof PR_DISTANCES)[number]) {
    const existing = prByKey.get(dist.key);
    setPrDialogDistance(dist);
    setPrMode(existing?.activityId ? "activity" : "manual");
    setPrTimeText(existing ? formatDuration(existing.timeSeconds) : "");
    setPrDate(existing?.recordedDate ?? "");
    setPrNotes(existing?.notes ?? "");
    setPrSelectedActivityId(existing?.activityId ?? "");
    setPrActivitySearch("");
    setPrError("");
  }

  function closePrDialog() {
    setPrDialogDistance(null);
    setPrError("");
  }

  async function handleSavePr(e: FormEvent) {
    e.preventDefault();
    if (!prDialogDistance) return;
    setPrError("");

    if (prMode === "activity") {
      if (!prSelectedActivityId) {
        setPrError("Selecciona una actividad para enlazar.");
        return;
      }
    } else {
      const secs = parseTimeToSeconds(prTimeText);
      if (!secs || secs <= 0) {
        setPrError("Introduce un tiempo válido en formato mm:ss o hh:mm:ss.");
        return;
      }
    }

    setSavingPr(true);
    try {
      if (prMode === "activity") {
        await upsertPersonalRecord(prDialogDistance.key, {
          activityId: prSelectedActivityId,
          notes: prNotes.trim() || null
        });
      } else {
        const secs = parseTimeToSeconds(prTimeText)!;
        await upsertPersonalRecord(prDialogDistance.key, {
          timeSeconds: secs,
          recordedDate: prDate || null,
          activityId: null,
          notes: prNotes.trim() || null
        });
      }
      closePrDialog();
      await onRefreshPersonalRecords();
    } catch (err) {
      setPrError(err instanceof Error ? err.message : "No se pudo guardar la marca.");
    } finally {
      setSavingPr(false);
    }
  }

  async function handleConfirmDeletePr() {
    if (!prToDelete) return;
    setDeletingPr(true);
    try {
      await deletePersonalRecord(prToDelete.key);
      setPrToDelete(null);
      await onRefreshPersonalRecords();
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "No se pudo eliminar la marca.");
      setPrToDelete(null);
    } finally {
      setDeletingPr(false);
    }
  }

  return (
    <div className="stack">
      <section className="card">
        <div className="card-header">
          <div>
            <h2>Mejores tiempos</h2>
            <p className="muted">
              Registra tus marcas personales en 5K, 10K, 21K y 42K manualmente o enlazándolas a una actividad.
            </p>
          </div>
        </div>

        <div className="pr-grid">
          {PR_DISTANCES.map((dist) => {
            const pr = prByKey.get(dist.key);
            const pace = pr ? computePaceForDistance(pr.timeSeconds, dist.meters) : null;
            const isLinked = Boolean(pr?.linkedActivity);

            return (
              <div key={dist.key} className="pr-card">
                <div className="pr-card-head">
                  <div>
                    <div className="row-gap">
                      <h3>{dist.label}</h3>
                      {pr && (
                        <span className={`pill ${isLinked ? "good" : "neutral"}`}>
                          {isLinked ? "Enlazada" : "Manual"}
                        </span>
                      )}
                    </div>
                    <span className="kpi-sub">{dist.subtitle}</span>
                  </div>
                  <div className="goal-card-actions">
                    <button className="btn-ghost" onClick={() => openPrDialog(dist)}>
                      {pr ? "Editar" : "+ Añadir"}
                    </button>
                    {pr && (
                      <button
                        className="btn-ghost danger"
                        onClick={() => setPrToDelete({ key: dist.key, label: dist.label })}
                      >
                        Eliminar
                      </button>
                    )}
                  </div>
                </div>

                {pr ? (
                  <div className="pr-card-body">
                    <strong className="pr-time">{formatDuration(pr.timeSeconds)}</strong>
                    <span className="kpi-sub">
                      {formatPace(pace)}
                      {pr.recordedDate
                        ? ` · ${new Date(pr.recordedDate + "T00:00:00").toLocaleDateString()}`
                        : ""}
                    </span>
                    {pr.linkedActivity && (
                      <button
                        type="button"
                        className="pr-activity-link"
                        onClick={() => onOpenActivity(pr.linkedActivity!.id)}
                      >
                        <span>{pr.linkedActivity.name}</span>
                        <span>→</span>
                      </button>
                    )}
                    {pr.notes && <span className="kpi-sub">{pr.notes}</span>}
                  </div>
                ) : (
                  <p className="muted">Sin marca registrada</p>
                )}
              </div>
            );
          })}
        </div>
      </section>

      <section className="card">
        <div className="card-header">
          <div>
            <h2>Objetivos de carrera</h2>
            <p className="muted">
              Crea, edita y consulta tus objetivos. Para enlazar una carrera con un objetivo, ábrela en{" "}
              <strong>Actividades</strong>.
            </p>
          </div>
          <button className="btn-primary" onClick={openNewGoalDialog}>
            + Nuevo objetivo
          </button>
        </div>

        {actionError && <p className="text-warn" style={{ marginBottom: 12 }}>{actionError}</p>}

        {raceGoals.length === 0 ? (
          <p className="empty">No tienes objetivos creados. Añade tu próxima carrera para ver el progreso.</p>
        ) : (
          <div className="goals-grid">
            {raceGoals.map((item) => {
              const linked = item.linkedActivity;
              const isLinked = Boolean(item.goal.completedActivityId);
              // Compute actual pace against the official goal distance, not GPS distance.
              const actualPaceForGoal = linked
                ? computePaceForDistance(linked.movingSeconds, item.goal.distanceMeters)
                : null;
              const timeOnTrack = item.linkedTimeGapSeconds != null && item.linkedTimeGapSeconds <= 0;
              const paceOnTrack = item.linkedPaceGapSecPerKm != null && item.linkedPaceGapSecPerKm <= 0;
              const estimateOnTrack = item.gapSeconds != null && item.gapSeconds <= 0;

              return (
                <div key={item.goal.id} className={`goal-card ${item.goal.isPrimary ? "primary" : ""}`}>
                  <div className="goal-card-head">
                    <div>
                      <div className="row-gap">
                        <h3>{item.goal.name}</h3>
                        {item.goal.isPrimary && <span className="pill good">Principal</span>}
                        {isLinked && <span className="pill neutral">Enlazado</span>}
                      </div>
                      <p className="muted">
                        {formatDistanceKm(item.goal.distanceMeters)} ·{" "}
                        {new Date(item.goal.raceDate + "T00:00:00").toLocaleDateString()} ·{" "}
                        <strong>
                          {isLinked
                            ? "Completada"
                            : item.daysRemaining === 0
                              ? "Hoy"
                              : item.daysRemaining === 1
                                ? "Falta 1 día"
                                : item.daysRemaining > 1
                                  ? `Faltan ${item.daysRemaining} días`
                                  : "Pasada"}
                        </strong>
                      </p>
                    </div>
                    <div className="goal-card-actions">
                      <button className="btn-ghost" onClick={() => openEditGoalDialog(item)}>
                        Editar
                      </button>
                      {isLinked && (
                        <button
                          className="btn-ghost"
                          onClick={() => handleUnlinkGoal(item.goal.id)}
                          disabled={unlinkingGoalId === item.goal.id}
                        >
                          {unlinkingGoalId === item.goal.id ? "Desenlazando..." : "Desenlazar"}
                        </button>
                      )}
                      <button
                        className="btn-ghost danger"
                        disabled={isLinked}
                        title={
                          isLinked
                            ? "Desenlaza la actividad antes de eliminar este objetivo"
                            : "Eliminar objetivo"
                        }
                        onClick={() => setGoalToDelete(item)}
                      >
                        Eliminar
                      </button>
                    </div>
                  </div>

                  {item.goal.notes && <p className="muted">{item.goal.notes}</p>}

                  {linked ? (
                    <>
                      <button
                        type="button"
                        className="linked-activity-banner"
                        onClick={() => onOpenActivity(linked.id)}
                      >
                        <div>
                          <span className="kpi-label">Actividad enlazada</span>
                          <strong>{linked.name}</strong>
                          <span className="kpi-sub">
                            {new Date(linked.startedAt).toLocaleDateString()} ·{" "}
                            {formatDistanceKm(linked.distanceMeters)} GPS
                            {linked.avgHr ? ` · ${linked.avgHr} bpm` : ""}
                          </span>
                        </div>
                        <span className="linked-activity-cta">Ver carrera →</span>
                      </button>

                      <div className="goal-compare-grid">
                        <div className="compare-tile">
                          <span className="kpi-label">Tiempo objetivo</span>
                          <strong className="compare-value">{formatDuration(item.goal.targetTimeSeconds)}</strong>
                          <span className="kpi-sub">{formatPace(item.targetPaceSecPerKm)}</span>
                        </div>
                        <div className="compare-tile">
                          <span className="kpi-label">Tiempo real</span>
                          <strong className="compare-value">{formatDuration(linked.movingSeconds)}</strong>
                          <span className="kpi-sub">
                            {formatPace(actualPaceForGoal)} (sobre {formatDistanceKm(item.goal.distanceMeters)})
                          </span>
                        </div>
                        <div className="compare-tile">
                          <span className="kpi-label">Diferencia tiempo</span>
                          <strong className={`compare-value ${timeOnTrack ? "text-good" : "text-warn"}`}>
                            {formatSignedGap(item.linkedTimeGapSeconds)}
                          </strong>
                          <span className="kpi-sub">
                            {timeOnTrack ? "Objetivo conseguido" : "Por encima del objetivo"}
                          </span>
                        </div>
                        <div className="compare-tile">
                          <span className="kpi-label">Diferencia ritmo</span>
                          <strong className={`compare-value ${paceOnTrack ? "text-good" : "text-warn"}`}>
                            {formatSignedPaceDiff(item.linkedPaceGapSecPerKm)}
                          </strong>
                          <span className="kpi-sub">
                            {formatPace(item.targetPaceSecPerKm)} vs {formatPace(actualPaceForGoal)}
                          </span>
                        </div>
                      </div>
                    </>
                  ) : (
                    <div className="goal-card-metrics">
                      <div>
                        <span className="kpi-label">Objetivo</span>
                        <strong>{formatDuration(item.goal.targetTimeSeconds)}</strong>
                        <span className="kpi-sub">{formatPace(item.targetPaceSecPerKm)}</span>
                      </div>
                      <div>
                        <span className="kpi-label">Estimación</span>
                        <strong>
                          {item.currentEstimate
                            ? formatDuration(Math.round(item.currentEstimate.estimatedSeconds))
                            : "—"}
                        </strong>
                        <span className="kpi-sub">
                          {item.currentEstimate
                            ? `${formatDuration(Math.round(item.currentEstimate.fastSeconds))} – ${formatDuration(Math.round(item.currentEstimate.slowSeconds))}`
                            : "Sin esfuerzos"}
                        </span>
                      </div>
                      <div>
                        <span className="kpi-label">Diferencia</span>
                        <strong className={estimateOnTrack ? "text-good" : "text-warn"}>
                          {formatSignedGap(item.gapSeconds)}
                        </strong>
                        <span className="kpi-sub">
                          {item.gapSecPerKm != null
                            ? `${item.gapSecPerKm > 0 ? "+" : ""}${item.gapSecPerKm.toFixed(1)} s/km`
                            : ""}
                        </span>
                      </div>
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </section>

      <ModalDialog
        open={goalDialogOpen}
        title={editingGoal ? "Editar objetivo" : "Nuevo objetivo de carrera"}
        subtitle="Define la distancia oficial y el tiempo objetivo de tu carrera."
        busy={savingGoal}
        onClose={closeGoalDialog}
      >
        <form className="modal-form" onSubmit={handleSaveGoal}>
          <div className="form-grid">
            <label>
              <span>Nombre</span>
              <input
                className="input"
                placeholder="Ej. 10K Pamplona"
                value={goalName}
                onChange={(e) => setGoalName(e.target.value)}
                required
              />
            </label>
            <label>
              <span>Fecha</span>
              <input
                type="date"
                className="input"
                value={goalDate}
                onChange={(e) => setGoalDate(e.target.value)}
                required
              />
            </label>
            <label>
              <span>Distancia (km)</span>
              <input
                type="text"
                inputMode="decimal"
                className="input"
                placeholder="Ej. 4,7 o 10 o 21,1"
                value={goalDistanceKmText}
                onChange={(e) => setGoalDistanceKmText(e.target.value)}
                required
              />
            </label>
            <label>
              <span>Tiempo objetivo (mm:ss o hh:mm:ss)</span>
              <input
                className="input"
                placeholder="33:00"
                value={goalTimeText}
                onChange={(e) => setGoalTimeText(e.target.value)}
                required
              />
            </label>
          </div>
          <label className="form-notes-field">
            <span>Notas (opcional)</span>
            <input
              className="input"
              placeholder="Estrategia de ritmo, parciales, sensaciones..."
              value={goalNotes}
              onChange={(e) => setGoalNotes(e.target.value)}
            />
          </label>
          <label className="checkbox-label">
            <input
              type="checkbox"
              checked={goalPrimary}
              onChange={(e) => setGoalPrimary(e.target.checked)}
            />
            <span>Marcar como objetivo principal en Hoy</span>
          </label>
          {goalError && <p className="text-warn">{goalError}</p>}
          <div className="modal-actions">
            <button type="button" className="btn-secondary" onClick={closeGoalDialog} disabled={savingGoal}>
              Cancelar
            </button>
            <button type="submit" className="btn-primary" disabled={savingGoal}>
              {savingGoal ? "Guardando..." : editingGoal ? "Guardar cambios" : "Crear objetivo"}
            </button>
          </div>
        </form>
      </ModalDialog>

      <ModalDialog
        open={prDialogDistance !== null}
        title={prDialogDistance ? `Mejor tiempo en ${prDialogDistance.label}` : "Mejor tiempo"}
        subtitle={prDialogDistance ? `${prDialogDistance.subtitle} (${formatDistanceKm(prDialogDistance.meters)})` : undefined}
        busy={savingPr}
        onClose={closePrDialog}
      >
        <form className="modal-form" onSubmit={handleSavePr}>
          <div className="segmented" role="group" aria-label="Modo de registro">
            <button
              type="button"
              className={prMode === "manual" ? "seg-btn active" : "seg-btn"}
              onClick={() => setPrMode("manual")}
            >
              Tiempo manual
            </button>
            <button
              type="button"
              className={prMode === "activity" ? "seg-btn active" : "seg-btn"}
              onClick={() => setPrMode("activity")}
            >
              Enlazar actividad
            </button>
          </div>

          {prMode === "manual" ? (
            <div className="form-grid">
              <label>
                <span>Tiempo (mm:ss o hh:mm:ss)</span>
                <input
                  className="input"
                  placeholder={prDialogDistance?.key === "42k" ? "2:45:00" : "35:00"}
                  value={prTimeText}
                  onChange={(e) => setPrTimeText(e.target.value)}
                  required
                />
              </label>
              <label>
                <span>Fecha (opcional)</span>
                <input
                  type="date"
                  className="input"
                  value={prDate}
                  onChange={(e) => setPrDate(e.target.value)}
                />
              </label>
            </div>
          ) : (
            <div className="stack-sm">
              <label className="form-notes-field">
                <span>Buscar actividad</span>
                <input
                  type="search"
                  className="input"
                  placeholder="Filtra por nombre de carrera..."
                  value={prActivitySearch}
                  onChange={(e) => setPrActivitySearch(e.target.value)}
                />
              </label>
              <div className="activity-picker-list">
                {prLoadingActivities ? (
                  <p className="muted">Cargando actividades...</p>
                ) : prActivityOptions.length === 0 ? (
                  <p className="muted">No se encontraron actividades.</p>
                ) : (
                  prActivityOptions.map((act) => {
                    const selected = prSelectedActivityId === act.id;
                    return (
                      <button
                        key={act.id}
                        type="button"
                        className={selected ? "activity-picker-item selected" : "activity-picker-item"}
                        onClick={() => setPrSelectedActivityId(act.id)}
                      >
                        <div>
                          <strong>{act.name}</strong>
                          <span className="kpi-sub">
                            {new Date(act.startedAt).toLocaleDateString()} · {formatDistanceKm(act.distanceMeters)}
                          </span>
                        </div>
                        <strong>{formatDuration(act.movingSeconds)}</strong>
                      </button>
                    );
                  })
                )}
              </div>
              <p className="muted">El tiempo y la fecha se tomarán automáticamente de la actividad enlazada.</p>
            </div>
          )}

          <label className="form-notes-field">
            <span>Notas (opcional)</span>
            <input
              className="input"
              placeholder="Carrera, circuito, condiciones..."
              value={prNotes}
              onChange={(e) => setPrNotes(e.target.value)}
            />
          </label>

          {prError && <p className="text-warn">{prError}</p>}

          <div className="modal-actions">
            <button type="button" className="btn-secondary" onClick={closePrDialog} disabled={savingPr}>
              Cancelar
            </button>
            <button type="submit" className="btn-primary" disabled={savingPr}>
              {savingPr ? "Guardando..." : "Guardar marca"}
            </button>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={goalToDelete !== null}
        title="Eliminar objetivo"
        message={
          goalToDelete
            ? `¿Seguro que quieres eliminar el objetivo "${goalToDelete.goal.name}"? Esta acción no se puede deshacer.`
            : ""
        }
        confirmLabel="Eliminar"
        busy={deletingGoal}
        onCancel={() => setGoalToDelete(null)}
        onConfirm={handleConfirmDeleteGoal}
      />

      <ConfirmDialog
        open={prToDelete !== null}
        title="Eliminar mejor tiempo"
        message={
          prToDelete
            ? `¿Seguro que quieres eliminar tu mejor tiempo de ${prToDelete.label}?`
            : ""
        }
        confirmLabel="Eliminar"
        busy={deletingPr}
        onCancel={() => setPrToDelete(null)}
        onConfirm={handleConfirmDeletePr}
      />
    </div>
  );
}
