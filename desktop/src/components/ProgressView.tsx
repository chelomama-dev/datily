import { FormEvent, useMemo, useState } from "react";
import {
  GearItem,
  RaceGoalProgress,
  TrainingLoadPoint,
  createGear,
  createRaceGoal,
  deleteRaceGoal,
  formatDuration,
  formatPace
} from "../api";

interface ProgressViewProps {
  load: TrainingLoadPoint[];
  loadDays: number;
  onChangeLoadDays: (days: number) => void;
  raceGoals: RaceGoalProgress[];
  gear: GearItem[];
  onRefreshGoals: () => Promise<void>;
  onRefreshGear: () => Promise<void>;
}

const PRESET_DISTANCES = [
  { label: "5K", meters: 5000 },
  { label: "10K", meters: 10000 },
  { label: "Media Maratón", meters: 21097.5 },
  { label: "Maratón", meters: 42195 }
];

function parseTimeToSeconds(input: string): number | null {
  const parts = input.trim().split(":").map((p) => Number(p));
  if (parts.some((n) => Number.isNaN(n) || n < 0)) return null;
  if (parts.length === 2) return parts[0] * 60 + parts[1];
  if (parts.length === 3) return parts[0] * 3600 + parts[1] * 60 + parts[2];
  return null;
}

export function ProgressView({
  load,
  loadDays,
  onChangeLoadDays,
  raceGoals,
  gear,
  onRefreshGoals,
  onRefreshGear
}: ProgressViewProps) {
  const [showGoalForm, setShowGoalForm] = useState(false);
  const [goalName, setGoalName] = useState("");
  const [goalDate, setGoalDate] = useState("");
  const [goalMeters, setGoalMeters] = useState(10000);
  const [goalTimeText, setGoalTimeText] = useState("33:00");
  const [goalPrimary, setGoalPrimary] = useState(true);
  const [goalError, setGoalError] = useState("");
  const [savingGoal, setSavingGoal] = useState(false);

  const [showGearForm, setShowGearForm] = useState(false);
  const [shoeName, setShoeName] = useState("");
  const [shoeBrand, setShoeBrand] = useState("");
  const [shoeMaxKm, setShoeMaxKm] = useState(700);
  const [shoeInitialKm, setShoeInitialKm] = useState(0);
  const [shoeDefault, setShoeDefault] = useState(false);
  const [savingShoe, setSavingShoe] = useState(false);

  async function handleCreateGoal(e: FormEvent) {
    e.preventDefault();
    setGoalError("");
    const secs = parseTimeToSeconds(goalTimeText);
    if (!goalName.trim() || !goalDate || !secs || secs <= 0) {
      setGoalError("Introduce nombre, fecha y tiempo objetivo válido (mm:ss o hh:mm:ss).");
      return;
    }

    setSavingGoal(true);
    try {
      await createRaceGoal({
        name: goalName.trim(),
        raceDate: goalDate,
        distanceMeters: goalMeters,
        targetTimeSeconds: secs,
        isPrimary: goalPrimary
      });
      setGoalName("");
      setShowGoalForm(false);
      await onRefreshGoals();
    } catch (err) {
      setGoalError(err instanceof Error ? err.message : "No se pudo guardar el objetivo.");
    } finally {
      setSavingGoal(false);
    }
  }

  async function handleDeleteGoal(id: string) {
    await deleteRaceGoal(id);
    await onRefreshGoals();
  }

  async function handleCreateGear(e: FormEvent) {
    e.preventDefault();
    if (!shoeName.trim()) return;
    setSavingShoe(true);
    try {
      await createGear({
        name: shoeName.trim(),
        brand: shoeBrand.trim() || null,
        maxDistanceKm: shoeMaxKm,
        initialDistanceKm: shoeInitialKm,
        isDefault: shoeDefault
      });
      setShoeName("");
      setShoeBrand("");
      setShoeInitialKm(0);
      setShowGearForm(false);
      await onRefreshGear();
    } finally {
      setSavingShoe(false);
    }
  }

  return (
    <div className="stack">
      <section className="card">
        <div className="card-header">
          <div>
            <h2>Objetivos de carrera</h2>
            <p className="muted">Marca tus carreras objetivo y compara tu estimación actual con el tiempo buscado.</p>
          </div>
          <button className="btn-primary" onClick={() => setShowGoalForm((v) => !v)}>
            {showGoalForm ? "Cancelar" : "+ Nuevo objetivo"}
          </button>
        </div>

        {showGoalForm && (
          <form className="inline-form" onSubmit={handleCreateGoal}>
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
                <span>Distancia</span>
                <select
                  className="input"
                  value={goalMeters}
                  onChange={(e) => setGoalMeters(Number(e.target.value))}
                >
                  {PRESET_DISTANCES.map((d) => (
                    <option key={d.label} value={d.meters}>{d.label}</option>
                  ))}
                </select>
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
            <div className="form-footer">
              <label className="checkbox-label">
                <input
                  type="checkbox"
                  checked={goalPrimary}
                  onChange={(e) => setGoalPrimary(e.target.checked)}
                />
                <span>Marcar como objetivo principal en Hoy</span>
              </label>
              <button type="submit" className="btn-primary" disabled={savingGoal}>
                {savingGoal ? "Guardando..." : "Guardar objetivo"}
              </button>
            </div>
            {goalError && <p className="text-warn">{goalError}</p>}
          </form>
        )}

        {raceGoals.length === 0 ? (
          <p className="empty">No tienes objetivos creados. Añade tu próxima carrera para ver el progreso.</p>
        ) : (
          <div className="goals-grid">
            {raceGoals.map((item) => {
              const onTrack = item.gapSeconds != null && item.gapSeconds <= 0;
              return (
                <div key={item.goal.id} className={`goal-card ${item.goal.isPrimary ? "primary" : ""}`}>
                  <div className="goal-card-head">
                    <div>
                      <div className="row-gap">
                        <h3>{item.goal.name}</h3>
                        {item.goal.isPrimary && <span className="pill good">Principal</span>}
                      </div>
                      <p className="muted">
                        {(item.goal.distanceMeters / 1000).toFixed(1)} km ·{" "}
                        {new Date(item.goal.raceDate + "T00:00:00").toLocaleDateString()} ·{" "}
                        <strong>{item.daysRemaining === 0
                            ? "Hoy"
                            : item.daysRemaining === 1
                              ? "Falta 1 día"
                              : item.daysRemaining > 1
                                ? `Faltan ${item.daysRemaining} días`
                                : "Pasada"}</strong>
                      </p>
                    </div>
                    <button className="btn-ghost danger" onClick={() => handleDeleteGoal(item.goal.id)}>
                      Eliminar
                    </button>
                  </div>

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
                      <strong className={onTrack ? "text-good" : "text-warn"}>
                        {item.gapSeconds != null
                          ? `${item.gapSeconds > 0 ? "+" : ""}${Math.round(item.gapSeconds)} s`
                          : "—"}
                      </strong>
                      <span className="kpi-sub">
                        {item.gapSecPerKm != null
                          ? `${item.gapSecPerKm > 0 ? "+" : ""}${item.gapSecPerKm.toFixed(1)} s/km`
                          : ""}
                      </span>
                    </div>
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>

      <section className="card">
        <div className="card-header wrap">
          <div>
            <h2>Fitness, Fatiga y Forma (CTL / ATL / TSB)</h2>
            <p className="muted">Evolución de tu carga crónica (42d), aguda (7d) y frescura.</p>
          </div>
          <div className="segmented">
            {[30, 90, 180, 365].map((d) => (
              <button
                key={d}
                className={loadDays === d ? "seg-btn active" : "seg-btn"}
                onClick={() => onChangeLoadDays(d)}
              >
                {d}d
              </button>
            ))}
          </div>
        </div>

        <TrainingLoadChart points={load} />
      </section>

      <section className="card">
        <div className="card-header">
          <div>
            <h2>Zapatillas y material</h2>
            <p className="muted">Control de kilometraje acumulado con avisos de desgaste.</p>
          </div>
          <button className="btn-secondary" onClick={() => setShowGearForm((v) => !v)}>
            {showGearForm ? "Cancelar" : "+ Añadir zapatillas"}
          </button>
        </div>

        {showGearForm && (
          <form className="inline-form" onSubmit={handleCreateGear}>
            <div className="form-grid">
              <label>
                <span>Nombre</span>
                <input
                  className="input"
                  placeholder="Ej. Vaporfly 3"
                  value={shoeName}
                  onChange={(e) => setShoeName(e.target.value)}
                  required
                />
              </label>
              <label>
                <span>Marca</span>
                <input
                  className="input"
                  placeholder="Nike, Asics, Saucony..."
                  value={shoeBrand}
                  onChange={(e) => setShoeBrand(e.target.value)}
                />
              </label>
              <label>
                <span>Km máximos</span>
                <input
                  type="number"
                  className="input"
                  value={shoeMaxKm}
                  onChange={(e) => setShoeMaxKm(Number(e.target.value))}
                />
              </label>
              <label>
                <span>Km iniciales</span>
                <input
                  type="number"
                  className="input"
                  value={shoeInitialKm}
                  onChange={(e) => setShoeInitialKm(Number(e.target.value))}
                />
              </label>
            </div>
            <div className="form-footer">
              <label className="checkbox-label">
                <input
                  type="checkbox"
                  checked={shoeDefault}
                  onChange={(e) => setShoeDefault(e.target.checked)}
                />
                <span>Asignar por defecto a nuevas carreras</span>
              </label>
              <button type="submit" className="btn-primary" disabled={savingShoe}>
                {savingShoe ? "Guardando..." : "Guardar zapatillas"}
              </button>
            </div>
          </form>
        )}

        {gear.length === 0 ? (
          <p className="empty">Todavía no has registrado zapatillas.</p>
        ) : (
          <div className="gear-list">
            {gear.map((g) => {
              const pct = g.max_distance_km > 0 ? Math.min(100, (g.total_distance_km / g.max_distance_km) * 100) : 0;
              const worn = pct >= 85;
              return (
                <div key={g.id} className="gear-row">
                  <div className="zone-meta">
                    <span>
                      <strong>{g.name}</strong> {g.brand ? <small className="muted">· {g.brand}</small> : null}{" "}
                      {g.is_default && <span className="mini-tag">Por defecto</span>}
                      {worn && <span className="mini-tag warn">Revisar desgaste</span>}
                    </span>
                    <span>
                      <strong>{Number(g.total_distance_km).toFixed(0)}</strong> / {Number(g.max_distance_km).toFixed(0)} km ({pct.toFixed(0)}%)
                    </span>
                  </div>
                  <div className="zone-bar-bg">
                    <div
                      className="zone-bar-fill"
                      style={{ width: `${pct}%`, background: worn ? "#f87171" : "#38bdf8" }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>
    </div>
  );
}

function TrainingLoadChart({ points }: { points: TrainingLoadPoint[] }) {
  const [hoverIdx, setHoverIdx] = useState<number | null>(null);

  const width = 820;
  const height = 230;
  const padL = 36;
  const padR = 12;
  const padT = 14;
  const padB = 24;

  const { minVal, maxVal } = useMemo(() => {
    if (points.length === 0) return { minVal: -10, maxVal: 50 };
    const vals = points.flatMap((p) => [p.ctl, p.atl, p.tsb]);
    return {
      minVal: Math.min(-10, Math.floor(Math.min(...vals) - 5)),
      maxVal: Math.max(20, Math.ceil(Math.max(...vals) + 5))
    };
  }, [points]);

  if (points.length < 2) {
    return <p className="empty">Necesitas al menos 2 días de carga para pintar la curva.</p>;
  }

  const innerW = width - padL - padR;
  const innerH = height - padT - padB;
  const span = Math.max(1, maxVal - minVal);

  const xOf = (i: number) => padL + (i / (points.length - 1)) * innerW;
  const yOf = (v: number) => padT + (1 - (v - minVal) / span) * innerH;
  const zeroY = yOf(0);

  const pathFor = (fn: (p: TrainingLoadPoint) => number) =>
    points.map((p, i) => `${i === 0 ? "M" : "L"} ${xOf(i).toFixed(1)} ${yOf(fn(p)).toFixed(1)}`).join(" ");

  const hovered = hoverIdx != null ? points[hoverIdx] : points[points.length - 1];

  return (
    <div>
      <div className="load-legend">
        <span><strong>{hovered.date.slice(0, 10)}</strong></span>
        <span style={{ color: "#38bdf8" }}>● Fitness (CTL): <strong>{hovered.ctl.toFixed(1)}</strong></span>
        <span style={{ color: "#fb923c" }}>● Fatiga (ATL): <strong>{hovered.atl.toFixed(1)}</strong></span>
        <span style={{ color: "#34d399" }}>● Forma (TSB): <strong>{hovered.tsb.toFixed(1)}</strong></span>
        <span className="muted">TRIMP día: {hovered.daily_trimp.toFixed(0)}</span>
      </div>

      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="load-svg"
        onMouseMove={(e) => {
          const rect = e.currentTarget.getBoundingClientRect();
          const relX = (e.clientX - rect.left - (padL / width) * rect.width) / ((innerW / width) * rect.width);
          const idx = Math.max(0, Math.min(points.length - 1, Math.round(relX * (points.length - 1))));
          setHoverIdx(idx);
        }}
        onMouseLeave={() => setHoverIdx(null)}
      >
        <line x1={padL} y1={zeroY} x2={width - padR} y2={zeroY} stroke="#334155" strokeDasharray="4 4" />
        <text x={4} y={zeroY + 4} fill="#64748b" fontSize={10}>0</text>
        <text x={4} y={padT + 8} fill="#64748b" fontSize={10}>{maxVal}</text>
        <text x={4} y={height - padB} fill="#64748b" fontSize={10}>{minVal}</text>

        <path d={pathFor((p) => p.ctl)} fill="none" stroke="#38bdf8" strokeWidth={2.5} />
        <path d={pathFor((p) => p.atl)} fill="none" stroke="#fb923c" strokeWidth={2} />
        <path d={pathFor((p) => p.tsb)} fill="none" stroke="#34d399" strokeWidth={2} />

        {hoverIdx != null && (
          <line
            x1={xOf(hoverIdx)}
            y1={padT}
            x2={xOf(hoverIdx)}
            y2={height - padB}
            stroke="#94a3b8"
            strokeDasharray="3 3"
          />
        )}
      </svg>
    </div>
  );
}
