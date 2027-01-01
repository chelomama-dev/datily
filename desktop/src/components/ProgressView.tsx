import { FormEvent, useMemo, useState } from "react";
import {
  GearItem,
  TrainingLoadPoint,
  createGear,
  deleteGear,
  updateGear
} from "../api";
import { ConfirmDialog } from "./ConfirmDialog";
import { ModalDialog } from "./ModalDialog";

interface ProgressViewProps {
  load: TrainingLoadPoint[];
  loadDays: number;
  onChangeLoadDays: (days: number) => void;
  gear: GearItem[];
  onRefreshGear: () => Promise<void>;
}

export function ProgressView({
  load,
  loadDays,
  onChangeLoadDays,
  gear,
  onRefreshGear
}: ProgressViewProps) {
  const [showGearForm, setShowGearForm] = useState(false);
  const [editingGearId, setEditingGearId] = useState<string | null>(null);
  const [shoeName, setShoeName] = useState("");
  const [shoeBrand, setShoeBrand] = useState("");
  const [shoeMaxKm, setShoeMaxKm] = useState(700);
  const [shoeInitialKm, setShoeInitialKm] = useState(0);
  const [shoeDefault, setShoeDefault] = useState(false);
  const [shoeRetired, setShoeRetired] = useState(false);
  const [gearError, setGearError] = useState("");
  const [savingShoe, setSavingShoe] = useState(false);
  const [gearToDelete, setGearToDelete] = useState<GearItem | null>(null);
  const [deletingGear, setDeletingGear] = useState(false);

  function resetGearForm() {
    setEditingGearId(null);
    setShoeName("");
    setShoeBrand("");
    setShoeMaxKm(700);
    setShoeInitialKm(0);
    setShoeDefault(false);
    setShoeRetired(false);
    setGearError("");
    setShowGearForm(false);
  }

  function openNewGearForm() {
    setEditingGearId(null);
    setShoeName("");
    setShoeBrand("");
    setShoeMaxKm(700);
    setShoeInitialKm(0);
    setShoeDefault(false);
    setShoeRetired(false);
    setGearError("");
    setShowGearForm(true);
  }

  function startEditGear(item: GearItem) {
    setEditingGearId(item.id);
    setShoeName(item.name);
    setShoeBrand(item.brand ?? "");
    setShoeMaxKm(Number(item.max_distance_km));
    setShoeInitialKm(Number(item.initial_distance_km));
    setShoeDefault(item.is_default);
    setShoeRetired(item.retired);
    setGearError("");
    setShowGearForm(true);
  }

  async function handleSaveGear(e: FormEvent) {
    e.preventDefault();
    setGearError("");
    if (!shoeName.trim() || shoeMaxKm <= 0 || shoeInitialKm < 0) {
      setGearError("Introduce un nombre válido, km máximos positivos y km iniciales no negativos.");
      return;
    }
    setSavingShoe(true);
    try {
      if (editingGearId) {
        await updateGear(editingGearId, {
          name: shoeName.trim(),
          brand: shoeBrand.trim() || null,
          maxDistanceKm: shoeMaxKm,
          initialDistanceKm: shoeInitialKm,
          isDefault: shoeDefault,
          retired: shoeRetired
        });
      } else {
        await createGear({
          name: shoeName.trim(),
          brand: shoeBrand.trim() || null,
          maxDistanceKm: shoeMaxKm,
          initialDistanceKm: shoeInitialKm,
          isDefault: shoeDefault
        });
      }
      resetGearForm();
      await onRefreshGear();
    } catch (err) {
      setGearError(err instanceof Error ? err.message : "No se pudieron guardar las zapatillas.");
    } finally {
      setSavingShoe(false);
    }
  }

  async function handleConfirmDeleteGear() {
    if (!gearToDelete) return;
    setDeletingGear(true);
    try {
      await deleteGear(gearToDelete.id);
      if (editingGearId === gearToDelete.id) {
        resetGearForm();
      }
      setGearToDelete(null);
      await onRefreshGear();
    } catch (err) {
      setGearError(err instanceof Error ? err.message : "No se pudieron eliminar las zapatillas.");
      setGearToDelete(null);
    } finally {
      setDeletingGear(false);
    }
  }

  return (
    <div className="stack">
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
            <h2>Zapatillas</h2>
            <p className="muted">Control de kilometraje acumulado con avisos de desgaste.</p>
          </div>
          <button className="btn-secondary" onClick={openNewGearForm}>
            + Añadir zapatillas
          </button>
        </div>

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
                    <span className="row-gap">
                      <strong>{g.name}</strong> {g.brand ? <small className="muted">· {g.brand}</small> : null}
                      {g.is_default && <span className="mini-tag">Por defecto</span>}
                      {g.retired && <span className="mini-tag">Retiradas</span>}
                      {worn && !g.retired && <span className="mini-tag warn">Revisar desgaste</span>}
                    </span>
                    <span className="gear-right">
                      <span>
                        <strong>{Number(g.total_distance_km).toFixed(0)}</strong> / {Number(g.max_distance_km).toFixed(0)} km ({pct.toFixed(0)}%)
                      </span>
                      <span className="gear-actions">
                        <button className="btn-ghost" onClick={() => startEditGear(g)}>
                          Editar
                        </button>
                        <button className="btn-ghost danger" onClick={() => setGearToDelete(g)}>
                          Eliminar
                        </button>
                      </span>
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

      <ModalDialog
        open={showGearForm}
        title={editingGearId ? "Editar zapatillas" : "Añadir zapatillas"}
        subtitle="Controla el desgaste acumulado y marca tu par por defecto."
        busy={savingShoe}
        onClose={resetGearForm}
      >
        <form className="modal-form" onSubmit={handleSaveGear}>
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
                min={1}
                step="any"
                className="input"
                value={shoeMaxKm}
                onChange={(e) => setShoeMaxKm(Number(e.target.value))}
              />
            </label>
            <label>
              <span>Km iniciales</span>
              <input
                type="number"
                min={0}
                step="any"
                className="input"
                value={shoeInitialKm}
                onChange={(e) => setShoeInitialKm(Number(e.target.value))}
              />
            </label>
          </div>
          <div className="row-gap">
            <label className="checkbox-label">
              <input
                type="checkbox"
                checked={shoeDefault}
                onChange={(e) => setShoeDefault(e.target.checked)}
              />
              <span>Asignar por defecto a nuevas carreras</span>
            </label>
            {editingGearId && (
              <label className="checkbox-label">
                <input
                  type="checkbox"
                  checked={shoeRetired}
                  onChange={(e) => setShoeRetired(e.target.checked)}
                />
                <span>Retiradas</span>
              </label>
            )}
          </div>
          {gearError && <p className="text-warn">{gearError}</p>}
          <div className="modal-actions">
            <button type="button" className="btn-secondary" onClick={resetGearForm} disabled={savingShoe}>
              Cancelar
            </button>
            <button type="submit" className="btn-primary" disabled={savingShoe}>
              {savingShoe ? "Guardando..." : editingGearId ? "Guardar cambios" : "Guardar zapatillas"}
            </button>
          </div>
        </form>
      </ModalDialog>

      <ConfirmDialog
        open={gearToDelete !== null}
        title="Eliminar zapatillas"
        message={
          gearToDelete
            ? `¿Seguro que quieres eliminar "${gearToDelete.name}"? Esta acción no se puede deshacer.`
            : ""
        }
        confirmLabel="Eliminar"
        busy={deletingGear}
        onCancel={() => setGearToDelete(null)}
        onConfirm={handleConfirmDeleteGear}
      />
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
