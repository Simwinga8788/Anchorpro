'use client';

import { useState, useEffect } from 'react';
import { Plus, Trash2, AlertTriangle, ShieldAlert, ArrowRight } from 'lucide-react';
import SlideOver from '@/components/SlideOver';
import {
  COMPONENT_SYSTEM_TYPES, COMPONENT_STATUSES, UNIT_CONDITIONS,
  COMPONENT_EVENT_TYPES, METER_SOURCES, PM_TRIGGER_TYPES,
  EQUIPMENT_CATEGORIES, EQUIPMENT_STATUSES, formatHours
} from '@/lib/equipmentMeta';

// ── 1. Meter Reading / Override / Correction Modal ────────────────────────────
export function MeterReadingModal({
  open, onClose, equipment, isPrivileged, correctingReading, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  equipment: any;
  isPrivileged: boolean;
  correctingReading: any | null;
  onSubmit: (payload: any) => Promise<{ anomaly?: any } | void>;
}) {
  const [mode, setMode] = useState<'standard' | 'replacement' | 'rollover' | 'backdated' | 'correction'>('standard');
  const [rawMeter, setRawMeter] = useState('');
  const [recordedAt, setRecordedAt] = useState('');
  const [source, setSource] = useState(0);
  const [actualCumulative, setActualCumulative] = useState('');
  const [rolloverMax, setRolloverMax] = useState('10000');
  const [overrideReason, setOverrideReason] = useState('');
  const [notes, setNotes] = useState('');
  const [anomalyInfo, setAnomalyInfo] = useState<any>(null);
  const [confirmAnomaly, setConfirmAnomaly] = useState(false);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setAnomalyInfo(null);
    setConfirmAnomaly(false);
    setOverrideReason('');
    setNotes('');
    const nowLocal = new Date(Date.now() - new Date().getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    if (correctingReading) {
      setMode('correction');
      setRawMeter(String(correctingReading.rawMeterReading ?? ''));
      setRecordedAt(correctingReading.recordedAt ? new Date(correctingReading.recordedAt).toISOString().slice(0, 16) : nowLocal);
      setSource(6);
    } else {
      setMode('standard');
      setRawMeter(String(equipment?.latestRawMeterReading ?? equipment?.currentOperatingHours ?? ''));
      setActualCumulative(String(equipment?.currentOperatingHours ?? ''));
      setRecordedAt(nowLocal);
      setSource(0);
    }
  }, [open, correctingReading, equipment]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload: any = {
        rawMeterReading: parseFloat(rawMeter),
        recordedAt: recordedAt ? new Date(recordedAt).toISOString() : undefined,
        source: mode === 'replacement' ? 4 : mode === 'rollover' ? 5 : mode === 'correction' ? 6 : source,
        notes: notes.trim() || null,
        isBackdated: mode === 'backdated',
        isMeterReplacement: mode === 'replacement',
        actualCumulativeHoursAtReplacement: mode === 'replacement' && actualCumulative ? parseFloat(actualCumulative) : undefined,
        isMeterRollover: mode === 'rollover',
        rolloverMaxValue: mode === 'rollover' && rolloverMax ? parseFloat(rolloverMax) : undefined,
        correctsReadingId: mode === 'correction' && correctingReading ? correctingReading.id : undefined,
        overrideReason: overrideReason.trim() || null,
        confirmAnomaly,
      };
      const res = await onSubmit(payload);
      if (res && res.anomaly) {
        setAnomalyInfo(res.anomaly);
        setConfirmAnomaly(true);
      }
    } finally {
      setSaving(false);
    }
  };

  const previewNewOffset = mode === 'replacement' && actualCumulative && rawMeter !== ''
    ? (parseFloat(actualCumulative) - parseFloat(rawMeter)).toFixed(1)
    : null;

  return (
    <SlideOver
      open={open}
      onClose={onClose}
      title={mode === 'correction' ? `Correct Meter Reading #${correctingReading?.id}` : 'Log Operating Hours Reading'}
      subtitle={`Current lifetime: ${formatHours(equipment?.currentOperatingHours, equipment?.meterUnit)} (Gauge: ${equipment?.latestRawMeterReading ?? 0}, Offset: ${equipment?.meterOffsetHours ?? 0})`}
      width={560}
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        {!correctingReading && (
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
            {[
              { id: 'standard', label: 'Standard Reading', priv: false },
              { id: 'replacement', label: 'Meter Replacement', priv: true },
              { id: 'rollover', label: 'Meter Rollover', priv: true },
              { id: 'backdated', label: 'Backdated Entry', priv: true },
            ].map(tab => {
              const disabled = tab.priv && !isPrivileged;
              const active = mode === tab.id;
              return (
                <button
                  key={tab.id}
                  type="button"
                  disabled={disabled}
                  title={disabled ? 'Admin & Supervisor roles only' : undefined}
                  onClick={() => { setMode(tab.id as any); setAnomalyInfo(null); setConfirmAnomaly(false); }}
                  className={`btn btn-sm ${active ? 'btn-primary' : 'btn-secondary'}`}
                >
                  {tab.label}
                </button>
              );
            })}
          </div>
        )}

        {!isPrivileged && !correctingReading && (
          <div style={{ fontSize: 12, color: 'var(--text-tertiary)', display: 'flex', alignItems: 'center', gap: 6 }}>
            <ShieldAlert size={13} /> Meter replacements, rollovers, backdated entries, and corrections require Admin or Supervisor permissions.
          </div>
        )}

        {mode === 'correction' && correctingReading && (
          <div className="alert alert-warning" style={{ fontSize: 12.5 }}>
            <AlertTriangle size={15} style={{ flexShrink: 0 }} />
            <span>
              Original reading #{correctingReading.id} ({correctingReading.rawMeterReading} raw / {correctingReading.cumulativeEquipmentHours} cumulative) will be preserved and marked <strong>Superseded</strong>. Downstream deltas will recalculate automatically.
            </span>
          </div>
        )}

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">
              {mode === 'replacement' ? 'New Gauge Face Reading *' : `Raw Gauge Reading (${equipment?.meterUnit || 'Hours'}) *`}
            </label>
            <input
              type="number"
              step="0.1"
              min={0}
              required
              autoFocus
              className="form-input"
              value={rawMeter}
              onChange={e => setRawMeter(e.target.value)}
            />
            {mode === 'replacement' && (
              <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                Enter 0 for a new zeroed gauge, or the current reading on a used replacement gauge.
              </span>
            )}
          </div>

          <div className="form-field">
            <label className="form-label">Reading Timestamp</label>
            <input
              type="datetime-local"
              className="form-input"
              value={recordedAt}
              onChange={e => setRecordedAt(e.target.value)}
            />
          </div>
        </div>

        {mode === 'replacement' && (
          <div className="form-field">
            <label className="form-label">Actual Machine Cumulative Hours at Swap *</label>
            <input
              type="number"
              step="0.1"
              min={equipment?.currentOperatingHours ?? 0}
              required
              className="form-input"
              value={actualCumulative}
              onChange={e => setActualCumulative(e.target.value)}
            />
            {previewNewOffset !== null && (
              <span style={{ fontSize: 12, color: 'var(--accent-blue)', fontWeight: 500 }}>
                Calculated new meter offset: {previewNewOffset} {equipment?.meterUnit || 'Hours'} (supports zeroed and used gauges without overstating lifetime hours).
              </span>
            )}
          </div>
        )}

        {mode === 'rollover' && (
          <div className="form-field">
            <label className="form-label">Gauge Rollover Maximum *</label>
            <input
              type="number"
              step="1"
              min={1}
              required
              className="form-input"
              value={rolloverMax}
              onChange={e => setRolloverMax(e.target.value)}
              placeholder="e.g. 10000 or 100000"
            />
            <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
              Added to cumulative offset when a 4- or 5-digit gauge wraps back to zero.
            </span>
          </div>
        )}

        {mode === 'standard' && (
          <div className="form-field">
            <label className="form-label">Reading Source</label>
            <select className="form-select" value={source} onChange={e => setSource(Number(e.target.value))}>
              {[0, 1, 2, 3].map(k => (
                <option key={k} value={k}>{METER_SOURCES[k]}</option>
              ))}
            </select>
          </div>
        )}

        {(mode !== 'standard' || anomalyInfo) && (
          <div className="form-field">
            <label className="form-label">Audit Override Reason * (min 10 chars)</label>
            <textarea
              className="form-textarea"
              rows={2}
              required
              minLength={10}
              value={overrideReason}
              onChange={e => setOverrideReason(e.target.value)}
              placeholder="Explain why this replacement, rollover, backdated entry, or anomaly override is required…"
            />
          </div>
        )}

        {anomalyInfo && (
          <div className="alert alert-warning" style={{ flexDirection: 'column', alignItems: 'flex-start', gap: 6 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6, fontWeight: 600 }}>
              <AlertTriangle size={15} /> Plausibility Jump Guard Triggered
            </div>
            <div style={{ fontSize: 12.5 }}>
              Delta (+{anomalyInfo.deltaHours}h) exceeds physical ceiling (~{anomalyInfo.maxPlausibleHours}h over {anomalyInfo.elapsedClockHours}h elapsed).
              {isPrivileged
                ? ' Enter an audit reason above and click Confirm & Record to override.'
                : ' Only an Admin or Supervisor can approve anomalous meter jumps.'}
            </div>
          </div>
        )}

        <div className="form-field">
          <label className="form-label">Notes (Optional)</label>
          <input
            className="form-input"
            value={notes}
            onChange={e => setNotes(e.target.value)}
            placeholder="e.g. Pre-shift walkaround check"
          />
        </div>

        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end', marginTop: 6 }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving || (!!anomalyInfo && !isPrivileged)}>
            {saving ? 'Saving…' : anomalyInfo ? 'Confirm Anomaly & Record' : 'Record Meter Reading'}
          </button>
        </div>
      </form>
    </SlideOver>
  );
}

// ── 2. Add / Edit Component Position Modal ────────────────────────────────────
export function ComponentModal({
  open, onClose, editComp, existingComponents, currentHours, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  editComp: any | null;
  existingComponents: any[];
  currentHours: number;
  onSubmit: (payload: any, editId?: number) => Promise<void>;
}) {
  const [name, setName] = useState('');
  const [posCode, setPosCode] = useState('');
  const [systemType, setSystemType] = useState(0);
  const [parentId, setParentId] = useState('');
  const [expectedLife, setExpectedLife] = useState('');
  const [status, setStatus] = useState(0);
  const [notes, setNotes] = useState('');
  // Initial physical unit (create mode)
  const [unitSerial, setUnitSerial] = useState('');
  const [unitPart, setUnitPart] = useState('');
  const [unitMfg, setUnitMfg] = useState('');
  const [unitModel, setUnitModel] = useState('');
  const [unitPriorHrs, setUnitPriorHrs] = useState('0');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    if (editComp) {
      setName(editComp.name || '');
      setPosCode(editComp.positionCode || '');
      setSystemType(editComp.systemType ?? 0);
      setParentId(editComp.parentComponentId ? String(editComp.parentComponentId) : '');
      setExpectedLife(editComp.expectedLifeHours ? String(editComp.expectedLifeHours) : '');
      setStatus(editComp.status ?? 0);
      setNotes(editComp.notes || '');
    } else {
      setName(''); setPosCode(''); setSystemType(0); setParentId('');
      setExpectedLife('10000'); setStatus(0); setNotes('');
      setUnitSerial(''); setUnitPart(''); setUnitMfg(''); setUnitModel(''); setUnitPriorHrs('0');
    }
  }, [open, editComp]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload: any = {
        name: name.trim(),
        positionCode: posCode.trim() || null,
        systemType,
        parentComponentId: parentId ? parseInt(parentId, 10) : null,
        expectedLifeHours: expectedLife ? parseFloat(expectedLife) : null,
        status,
        notes: notes.trim() || null,
      };
      if (!editComp && (unitSerial.trim() || unitPart.trim() || unitMfg.trim() || unitModel.trim())) {
        payload.installedAtEquipmentHours = currentHours;
        payload.initialUnit = {
          serialNumber: unitSerial.trim() || null,
          partNumber: unitPart.trim() || null,
          manufacturer: unitMfg.trim() || null,
          model: unitModel.trim() || null,
          hoursAtLastInstall: parseFloat(unitPriorHrs) || 0,
        };
      }
      await onSubmit(payload, editComp?.id);
    } finally {
      setSaving(false);
    }
  };

  return (
    <SlideOver
      open={open}
      onClose={onClose}
      title={editComp ? `Edit Position — ${editComp.name}` : 'Add Component Position'}
      subtitle="Define a functional system slot and optional installed physical serialized unit."
      width={560}
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Component Name *</label>
            <input className="form-input" required autoFocus value={name} onChange={e => setName(e.target.value)} placeholder="e.g. Main Hydraulic Pump" />
          </div>
          <div className="form-field">
            <label className="form-label">Position Code</label>
            <input className="form-input" value={posCode} onChange={e => setPosCode(e.target.value)} placeholder="e.g. HYD-P1, ENG-01" />
          </div>
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Major System</label>
            <select className="form-select" value={systemType} onChange={e => setSystemType(Number(e.target.value))}>
              {COMPONENT_SYSTEM_TYPES.map(s => <option key={s.value} value={s.value}>{s.label}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Parent Assembly (Optional)</label>
            <select className="form-select" value={parentId} onChange={e => setParentId(e.target.value)}>
              <option value="">Top-Level System</option>
              {existingComponents.filter(c => c.id !== editComp?.id).map(c => (
                <option key={c.id} value={c.id}>{c.positionCode ? `[${c.positionCode}] ` : ''}{c.name}</option>
              ))}
            </select>
          </div>
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Expected Life / TBO (Hours)</label>
            <input type="number" step="1" min={0} className="form-input" value={expectedLife} onChange={e => setExpectedLife(e.target.value)} placeholder="e.g. 12000" />
          </div>
          <div className="form-field">
            <label className="form-label">Position Status</label>
            <select className="form-select" value={status} onChange={e => setStatus(Number(e.target.value))}>
              {Object.entries(COMPONENT_STATUSES).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
            </select>
          </div>
        </div>

        {!editComp && (
          <>
            <div className="divider" style={{ margin: '4px 0' }} />
            <div style={{ fontSize: 12.5, fontWeight: 600, color: 'var(--text-primary)' }}>
              Installed Physical Unit (Optional — tracks serial &amp; rebuild lineage)
            </div>
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Unit Serial Number</label>
                <input className="form-input" value={unitSerial} onChange={e => setUnitSerial(e.target.value)} placeholder="e.g. C15-SN-99412" />
              </div>
              <div className="form-field">
                <label className="form-label">OEM Part Number</label>
                <input className="form-input" value={unitPart} onChange={e => setUnitPart(e.target.value)} placeholder="e.g. 10R-8455" />
              </div>
            </div>
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Unit Manufacturer</label>
                <input className="form-input" value={unitMfg} onChange={e => setUnitMfg(e.target.value)} placeholder="e.g. Caterpillar / Rexroth" />
              </div>
              <div className="form-field">
                <label className="form-label">Prior Accumulated Hours</label>
                <input type="number" step="0.1" min={0} className="form-input" value={unitPriorHrs} onChange={e => setUnitPriorHrs(e.target.value)} />
              </div>
            </div>
          </>
        )}

        <div className="form-field">
          <label className="form-label">Notes</label>
          <textarea className="form-textarea" rows={2} value={notes} onChange={e => setNotes(e.target.value)} />
        </div>

        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : editComp ? 'Save Position' : 'Add Component'}</button>
        </div>
      </form>
    </SlideOver>
  );
}

// ── 3. Replace Physical Unit Modal ────────────────────────────────────────────
export function ReplaceUnitModal({
  open, onClose, comp, currentHours, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  comp: any | null;
  currentHours: number;
  onSubmit: (compId: number, payload: any) => Promise<void>;
}) {
  const [removedCond, setRemovedCond] = useState(3);
  const [summary, setSummary] = useState('');
  const [findings, setFindings] = useState('');
  const [performedBy, setPerformedBy] = useState('');
  const [cost, setCost] = useState('0');
  const [newSerial, setNewSerial] = useState('');
  const [newPart, setNewPart] = useState('');
  const [newMfg, setNewMfg] = useState('');
  const [newModel, setNewModel] = useState('');
  const [newCondition, setNewCondition] = useState(0);
  const [newPriorHrs, setNewPriorHrs] = useState('0');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open || !comp) return;
    setRemovedCond(3);
    setSummary(`Replaced ${comp.name}`);
    setFindings('');
    setPerformedBy('');
    setCost('0');
    setNewSerial('');
    setNewPart(comp.currentUnit?.partNumber || '');
    setNewMfg(comp.currentUnit?.manufacturer || '');
    setNewModel(comp.currentUnit?.model || '');
    setNewCondition(0);
    setNewPriorHrs('0');
  }, [open, comp]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!comp) return;
    setSaving(true);
    try {
      await onSubmit(comp.id, {
        removedUnitCondition: removedCond,
        equipmentHoursAtEvent: currentHours,
        cost: parseFloat(cost) || 0,
        performedBy: performedBy.trim() || null,
        summary: summary.trim(),
        findings: findings.trim() || null,
        newUnit: {
          serialNumber: newSerial.trim() || null,
          partNumber: newPart.trim() || null,
          manufacturer: newMfg.trim() || null,
          model: newModel.trim() || null,
          condition: newCondition,
          hoursAtLastInstall: parseFloat(newPriorHrs) || 0,
        },
      });
    } finally {
      setSaving(false);
    }
  };

  return (
    <SlideOver
      open={open}
      onClose={onClose}
      title={`Replace Physical Unit — ${comp?.name || ''}`}
      subtitle="Preserves removed unit lineage and installs a tracked replacement unit."
      width={560}
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        {comp?.currentUnit && (
          <div style={{ padding: '10px 12px', borderRadius: 8, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)', fontSize: 12.5 }}>
            <div style={{ fontWeight: 600, color: 'var(--text-primary)', marginBottom: 3 }}>
              Outgoing Unit: {comp.currentUnit.serialNumber || comp.currentUnit.partNumber || `Unit #${comp.currentUnit.id}`}
            </div>
            <div style={{ color: 'var(--text-tertiary)' }}>
              Accumulated life at removal: <strong>{comp.unitAccumulatedHours} h</strong> · Rebuilds: {comp.currentUnit.rebuildCount}
            </div>
          </div>
        )}

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Outgoing Unit Disposition</label>
            <select className="form-select" value={removedCond} onChange={e => setRemovedCond(Number(e.target.value))}>
              {[3, 4, 5].map(k => <option key={k} value={k}>{UNIT_CONDITIONS[k].label}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Direct Standalone Cost (if no Job Card)</label>
            <input type="number" step="0.01" min={0} className="form-input" value={cost} onChange={e => setCost(e.target.value)} />
          </div>
        </div>

        <div className="divider" style={{ margin: '2px 0' }} />
        <div style={{ fontSize: 12.5, fontWeight: 600, color: 'var(--text-primary)', display: 'flex', alignItems: 'center', gap: 6 }}>
          <ArrowRight size={14} style={{ color: 'var(--accent-blue)' }} /> Incoming Replacement Unit
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">New Unit Serial Number *</label>
            <input className="form-input" required value={newSerial} onChange={e => setNewSerial(e.target.value)} placeholder="e.g. C15-REM-2026-04" />
          </div>
          <div className="form-field">
            <label className="form-label">OEM Part Number</label>
            <input className="form-input" value={newPart} onChange={e => setNewPart(e.target.value)} />
          </div>
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Manufacturer</label>
            <input className="form-input" value={newMfg} onChange={e => setNewMfg(e.target.value)} />
          </div>
          <div className="form-field">
            <label className="form-label">Incoming Condition</label>
            <select className="form-select" value={newCondition} onChange={e => setNewCondition(Number(e.target.value))}>
              <option value={0}>New</option>
              <option value={1}>Rebuilt / Remanufactured</option>
            </select>
          </div>
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Prior Unit Hours (0 if new/rebuilt)</label>
            <input type="number" step="0.1" min={0} className="form-input" value={newPriorHrs} onChange={e => setNewPriorHrs(e.target.value)} />
          </div>
          <div className="form-field">
            <label className="form-label">Performed By</label>
            <input className="form-input" value={performedBy} onChange={e => setPerformedBy(e.target.value)} placeholder="Technician or specialist" />
          </div>
        </div>

        <div className="form-field">
          <label className="form-label">Replacement Summary *</label>
          <input className="form-input" required value={summary} onChange={e => setSummary(e.target.value)} />
        </div>

        <div className="form-field">
          <label className="form-label">Inspection / Failure Findings</label>
          <textarea className="form-textarea" rows={2} value={findings} onChange={e => setFindings(e.target.value)} placeholder="Reason for swap, bearing wear, pressure test results…" />
        </div>

        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Recording Swap…' : 'Complete Unit Replacement'}</button>
        </div>
      </form>
    </SlideOver>
  );
}

// ── 4. Log Component Inspection / Repair Event Modal ──────────────────────────
export function ComponentEventModal({
  open, onClose, comp, currentHours, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  comp: any | null;
  currentHours: number;
  onSubmit: (compId: number, payload: any) => Promise<void>;
}) {
  const [eventType, setEventType] = useState(1);
  const [summary, setSummary] = useState('');
  const [findings, setFindings] = useState('');
  const [performedBy, setPerformedBy] = useState('');
  const [cost, setCost] = useState('0');
  const [newStatus, setNewStatus] = useState('');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open || !comp) return;
    setEventType(1);
    setSummary('');
    setFindings('');
    setPerformedBy('');
    setCost('0');
    setNewStatus('');
  }, [open, comp]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!comp) return;
    setSaving(true);
    try {
      await onSubmit(comp.id, {
        eventType,
        equipmentHoursAtEvent: currentHours,
        cost: parseFloat(cost) || 0,
        performedBy: performedBy.trim() || null,
        summary: summary.trim(),
        findings: findings.trim() || null,
        newPositionStatus: newStatus !== '' ? Number(newStatus) : null,
      });
    } finally {
      setSaving(false);
    }
  };

  return (
    <SlideOver
      open={open}
      onClose={onClose}
      title={`Log Component Event — ${comp?.name || ''}`}
      subtitle="Record an inspection, oil sample, service, repair, or overhaul."
      width={520}
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Event Type *</label>
            <select className="form-select" value={eventType} onChange={e => setEventType(Number(e.target.value))}>
              {COMPONENT_EVENT_TYPES.filter(e => e.value !== 5 && e.value !== 6).map(e => (
                <option key={e.value} value={e.value}>{e.label}</option>
              ))}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Update Position Status</label>
            <select className="form-select" value={newStatus} onChange={e => setNewStatus(e.target.value)}>
              <option value="">Keep Current Status</option>
              {Object.entries(COMPONENT_STATUSES).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
            </select>
          </div>
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Performed By</label>
            <input className="form-input" value={performedBy} onChange={e => setPerformedBy(e.target.value)} placeholder="Technician / Lab" />
          </div>
          <div className="form-field">
            <label className="form-label">Direct Standalone Cost</label>
            <input type="number" step="0.01" min={0} className="form-input" value={cost} onChange={e => setCost(e.target.value)} />
          </div>
        </div>

        <div className="form-field">
          <label className="form-label">Summary *</label>
          <input className="form-input" required autoFocus value={summary} onChange={e => setSummary(e.target.value)} placeholder="e.g. SOS oil sample normal, pressure tested 280 bar" />
        </div>

        <div className="form-field">
          <label className="form-label">Detailed Findings</label>
          <textarea className="form-textarea" rows={3} value={findings} onChange={e => setFindings(e.target.value)} />
        </div>

        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : 'Record Event'}</button>
        </div>
      </form>
    </SlideOver>
  );
}

// ── 5. Add / Edit Preventive Maintenance Plan Modal (with Checklist Builder) ─
export function MaintenancePlanModal({
  open, onClose, editPlan, components, jobTypes, currentHours, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  editPlan: any | null;
  components: any[];
  jobTypes: any[];
  currentHours: number;
  onSubmit: (payload: any, editId?: number) => Promise<void>;
}) {
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [componentId, setComponentId] = useState('');
  const [triggerType, setTriggerType] = useState(0);
  const [intervalHours, setIntervalHours] = useState('250');
  const [intervalDays, setIntervalDays] = useState('30');
  const [warnHours, setWarnHours] = useState('25');
  const [warnDays, setWarnDays] = useState('7');
  const [nextDueHours, setNextDueHours] = useState('');
  const [nextDueDate, setNextDueDate] = useState('');
  const [defaultJobTypeId, setDefaultJobTypeId] = useState('');
  const [defaultPriority, setDefaultPriority] = useState(1);
  const [estLaborHours, setEstLaborHours] = useState('4');
  const [checklist, setChecklist] = useState<{ name: string; instructions: string; estimatedMinutes: number }[]>([
    { name: 'Drain and replace engine oil & filters', instructions: 'Verify OEM oil spec and check magnetic plug', estimatedMinutes: 45 },
    { name: 'Inspect hydraulic hoses, fittings & fluid level', instructions: 'Check for leaks under operating pressure', estimatedMinutes: 30 },
  ]);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    if (editPlan) {
      setName(editPlan.name || '');
      setDescription(editPlan.description || '');
      setComponentId(editPlan.equipmentComponentId ? String(editPlan.equipmentComponentId) : '');
      setTriggerType(editPlan.triggerType ?? 0);
      setIntervalHours(editPlan.intervalHours ? String(editPlan.intervalHours) : '250');
      setIntervalDays(editPlan.intervalDays ? String(editPlan.intervalDays) : '30');
      setWarnHours(editPlan.warningThresholdHours != null ? String(editPlan.warningThresholdHours) : '25');
      setWarnDays(editPlan.warningThresholdDays != null ? String(editPlan.warningThresholdDays) : '7');
      setNextDueHours(editPlan.nextDueHours != null ? String(editPlan.nextDueHours) : '');
      setNextDueDate(editPlan.nextDueDate ? new Date(editPlan.nextDueDate).toISOString().slice(0, 10) : '');
      setDefaultJobTypeId(editPlan.defaultJobTypeId ? String(editPlan.defaultJobTypeId) : '');
      setDefaultPriority(editPlan.defaultPriority ?? 1);
      setEstLaborHours(editPlan.estimatedLaborHours ? String(editPlan.estimatedLaborHours) : '4');
      setChecklist(
        Array.isArray(editPlan.checklistItems) && editPlan.checklistItems.length > 0
          ? editPlan.checklistItems.map((c: any) => ({ name: c.name || '', instructions: c.instructions || '', estimatedMinutes: c.estimatedMinutes || 30 }))
          : []
      );
    } else {
      setName('');
      setDescription('');
      setComponentId('');
      setTriggerType(2);
      setIntervalHours('250');
      setIntervalDays('30');
      setWarnHours('25');
      setWarnDays('7');
      setNextDueHours(String(Math.round((currentHours || 0) + 250)));
      setNextDueDate(new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10));
      const pmJt = jobTypes.find(j => j.category === 1);
      setDefaultJobTypeId(pmJt ? String(pmJt.id) : '');
      setDefaultPriority(1);
      setEstLaborHours('4');
      setChecklist([
        { name: 'Engine oil & filter change', instructions: 'Sample oil and replace primary/secondary filters', estimatedMinutes: 45 },
        { name: 'Hydraulic system & hose inspection', instructions: 'Inspect cylinders, lines, and reservoir level', estimatedMinutes: 30 },
        { name: 'Safety, brakes & grease points check', instructions: 'Lubricate all pivot pins and verify service brake pressure', estimatedMinutes: 30 },
      ]);
    }
  }, [open, editPlan, currentHours, jobTypes]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await onSubmit({
        name: name.trim(),
        description: description.trim() || null,
        equipmentComponentId: componentId ? parseInt(componentId, 10) : null,
        triggerType,
        intervalHours: triggerType !== 1 ? parseFloat(intervalHours) : null,
        intervalDays: triggerType !== 0 ? parseInt(intervalDays, 10) : null,
        warningThresholdHours: parseFloat(warnHours) || 0,
        warningThresholdDays: parseInt(warnDays, 10) || 0,
        nextDueHours: triggerType !== 1 && nextDueHours !== '' ? parseFloat(nextDueHours) : null,
        nextDueDate: triggerType !== 0 && nextDueDate ? new Date(nextDueDate + 'T12:00:00Z').toISOString() : null,
        defaultJobTypeId: defaultJobTypeId ? parseInt(defaultJobTypeId, 10) : null,
        defaultPriority,
        estimatedLaborHours: parseFloat(estLaborHours) || 4,
        checklistItems: checklist.filter(c => c.name.trim()),
        isActive: editPlan ? editPlan.isActive : true,
      }, editPlan?.id);
    } finally {
      setSaving(false);
    }
  };

  return (
    <SlideOver
      open={open}
      onClose={onClose}
      title={editPlan ? `Edit PM Plan — ${editPlan.name}` : 'Create Preventive Maintenance Plan'}
      subtitle="Configure operating-hour and/or calendar intervals with pre-built work order checklist tasks."
      width={620}
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Plan Title *</label>
            <input className="form-input" required autoFocus value={name} onChange={e => setName(e.target.value)} placeholder="e.g. 250-Hour PM Service" />
          </div>
          <div className="form-field">
            <label className="form-label">Target System / Component</label>
            <select className="form-select" value={componentId} onChange={e => setComponentId(e.target.value)}>
              <option value="">Whole Machine</option>
              {components.map(c => <option key={c.id} value={c.id}>{c.positionCode ? `[${c.positionCode}] ` : ''}{c.name}</option>)}
            </select>
          </div>
        </div>

        <div className="form-field">
          <label className="form-label">Scope / Description</label>
          <textarea className="form-textarea" rows={2} value={description} onChange={e => setDescription(e.target.value)} placeholder="OEM service scope and required consumables…" />
        </div>

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Trigger Basis</label>
            <select className="form-select" value={triggerType} onChange={e => setTriggerType(Number(e.target.value))}>
              {PM_TRIGGER_TYPES.map(t => <option key={t.value} value={t.value}>{t.label}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Default Job Type</label>
            <select className="form-select" value={defaultJobTypeId} onChange={e => setDefaultJobTypeId(e.target.value)}>
              <option value="">Auto (Tenant PM Default)</option>
              {jobTypes.map(jt => <option key={jt.id} value={jt.id}>{jt.name}</option>)}
            </select>
          </div>
        </div>

        {triggerType !== 1 && (
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Interval (Operating Hours) *</label>
              <input type="number" step="any" min={1} required className="form-input" value={intervalHours} onChange={e => setIntervalHours(e.target.value)} />
            </div>
            <div className="form-field">
              <label className="form-label">Next Due At (Cumulative Hours)</label>
              <input type="number" step="any" min={0} className="form-input" value={nextDueHours} onChange={e => setNextDueHours(e.target.value)} />
            </div>
          </div>
        )}

        {triggerType !== 0 && (
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Interval (Calendar Days) *</label>
              <input type="number" min={1} required className="form-input" value={intervalDays} onChange={e => setIntervalDays(e.target.value)} />
            </div>
            <div className="form-field">
              <label className="form-label">Next Due Date</label>
              <input type="date" className="form-input" value={nextDueDate} onChange={e => setNextDueDate(e.target.value)} />
            </div>
          </div>
        )}

        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Due-Soon Buffer (Hours / Days)</label>
            <div style={{ display: 'flex', gap: 8 }}>
              <input type="number" min={0} className="form-input" value={warnHours} onChange={e => setWarnHours(e.target.value)} placeholder="Hrs" title="Warning hours buffer" />
              <input type="number" min={0} className="form-input" value={warnDays} onChange={e => setWarnDays(e.target.value)} placeholder="Days" title="Warning days buffer" />
            </div>
          </div>
          <div className="form-row" style={{ gap: 8 }}>
            <div className="form-field">
              <label className="form-label">Priority</label>
              <select className="form-select" value={defaultPriority} onChange={e => setDefaultPriority(Number(e.target.value))}>
                <option value={0}>Low</option>
                <option value={1}>Normal</option>
                <option value={2}>High</option>
                <option value={3}>Critical</option>
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Est. Labor (h)</label>
              <input type="number" step="0.5" min={0.5} className="form-input" value={estLaborHours} onChange={e => setEstLaborHours(e.target.value)} />
            </div>
          </div>
        </div>

        <div className="divider" style={{ margin: '2px 0' }} />

        <div>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
            <div>
              <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)' }}>Work Order Checklist Template</div>
              <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Automatically seeded as Job Tasks when a PM Job Card is generated.</div>
            </div>
            <button
              type="button"
              className="btn btn-secondary btn-sm"
              onClick={() => setChecklist([...checklist, { name: '', instructions: '', estimatedMinutes: 30 }])}
            >
              <Plus size={13} /> Add Task
            </button>
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            {checklist.map((item, idx) => (
              <div key={idx} style={{ padding: 10, borderRadius: 8, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)', display: 'flex', flexDirection: 'column', gap: 6 }}>
                <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
                  <span style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-tertiary)', width: 18 }}>#{idx + 1}</span>
                  <input
                    className="form-input"
                    style={{ flex: 1 }}
                    placeholder="Task name (e.g. Replace fuel water separator)"
                    value={item.name}
                    onChange={e => {
                      const next = [...checklist];
                      next[idx].name = e.target.value;
                      setChecklist(next);
                    }}
                  />
                  <input
                    type="number"
                    min={5}
                    className="form-input"
                    style={{ width: 76 }}
                    value={item.estimatedMinutes}
                    title="Estimated minutes"
                    onChange={e => {
                      const next = [...checklist];
                      next[idx].estimatedMinutes = parseInt(e.target.value, 10) || 30;
                      setChecklist(next);
                    }}
                  />
                  <span style={{ fontSize: 11, color: 'var(--text-tertiary)' }}>min</span>
                  <button
                    type="button"
                    className="icon-btn"
                    onClick={() => setChecklist(checklist.filter((_, i) => i !== idx))}
                    title="Remove task"
                  >
                    <Trash2 size={13} style={{ color: 'var(--accent-rose)' }} />
                  </button>
                </div>
                <input
                  className="form-input"
                  style={{ fontSize: 12.5, padding: '6px 10px', minHeight: 30 }}
                  placeholder="Optional technician instructions / torque specs"
                  value={item.instructions}
                  onChange={e => {
                    const next = [...checklist];
                    next[idx].instructions = e.target.value;
                    setChecklist(next);
                  }}
                />
              </div>
            ))}
          </div>
        </div>

        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end', marginTop: 6 }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : editPlan ? 'Save Plan' : 'Create PM Plan'}</button>
        </div>
      </form>
    </SlideOver>
  );
}

// ── 6. Edit Asset Drawer ──────────────────────────────────────────────────────
export function EditAssetModal({
  open, onClose, equipment, departments, customers, onSubmit,
}: {
  open: boolean;
  onClose: () => void;
  equipment: any;
  departments: any[];
  customers: any[];
  onSubmit: (payload: any) => Promise<void>;
}) {
  const [f, setF] = useState<any>({});
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open || !equipment) return;
    setF({
      name: equipment.name || '',
      fleetNumber: equipment.fleetNumber || '',
      category: equipment.category ?? 0,
      serialNumber: equipment.serialNumber || '',
      modelNumber: equipment.modelNumber || '',
      manufacturer: equipment.manufacturer || '',
      registrationNumber: equipment.registrationNumber || '',
      yearOfManufacture: equipment.yearOfManufacture ? String(equipment.yearOfManufacture) : '',
      location: equipment.location || '',
      departmentId: equipment.departmentId ? String(equipment.departmentId) : '',
      customerId: equipment.customerId ? String(equipment.customerId) : '',
      status: equipment.status ?? 0,
      hourlyRate: equipment.hourlyRate != null ? String(equipment.hourlyRate) : '150',
      meterUnit: equipment.meterUnit || 'Hours',
      scheduledHoursPerDay: equipment.scheduledHoursPerDay != null ? String(equipment.scheduledHoursPerDay) : '',
      notes: equipment.notes || '',
    });
  }, [open, equipment]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await onSubmit({
        id: equipment.id,
        name: f.name.trim(),
        fleetNumber: f.fleetNumber.trim() || null,
        category: Number(f.category),
        serialNumber: f.serialNumber.trim(),
        modelNumber: f.modelNumber.trim() || null,
        manufacturer: f.manufacturer.trim() || null,
        registrationNumber: f.registrationNumber.trim() || null,
        yearOfManufacture: f.yearOfManufacture ? parseInt(f.yearOfManufacture, 10) : null,
        location: f.location.trim() || null,
        departmentId: f.departmentId ? parseInt(f.departmentId, 10) : null,
        customerId: f.customerId ? parseInt(f.customerId, 10) : null,
        status: Number(f.status),
        hourlyRate: parseFloat(f.hourlyRate) || 0,
        meterUnit: f.meterUnit || 'Hours',
        scheduledHoursPerDay: f.scheduledHoursPerDay ? parseFloat(f.scheduledHoursPerDay) : null,
        notes: f.notes.trim() || null,
      });
    } finally {
      setSaving(false);
    }
  };

  return (
    <SlideOver open={open} onClose={onClose} title={`Edit Asset — ${equipment?.name || ''}`} width={580}>
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Name *</label>
            <input className="form-input" required value={f.name || ''} onChange={e => setF({ ...f, name: e.target.value })} />
          </div>
          <div className="form-field">
            <label className="form-label">Fleet Number</label>
            <input className="form-input" value={f.fleetNumber || ''} onChange={e => setF({ ...f, fleetNumber: e.target.value })} />
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Category</label>
            <select className="form-select" value={f.category ?? 0} onChange={e => setF({ ...f, category: Number(e.target.value) })}>
              {EQUIPMENT_CATEGORIES.map(c => <option key={c.value} value={c.value}>{c.label}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Status</label>
            <select className="form-select" disabled={equipment?.status === 5} value={f.status ?? 0} onChange={e => setF({ ...f, status: Number(e.target.value) })}>
              {[0, 1, 2, 3, 4].map(k => <option key={k} value={k}>{EQUIPMENT_STATUSES[k].label}</option>)}
            </select>
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Manufacturer</label>
            <input className="form-input" value={f.manufacturer || ''} onChange={e => setF({ ...f, manufacturer: e.target.value })} />
          </div>
          <div className="form-field">
            <label className="form-label">Model</label>
            <input className="form-input" value={f.modelNumber || ''} onChange={e => setF({ ...f, modelNumber: e.target.value })} />
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Serial Number *</label>
            <input className="form-input" required value={f.serialNumber || ''} onChange={e => setF({ ...f, serialNumber: e.target.value })} />
          </div>
          <div className="form-field">
            <label className="form-label">Registration #</label>
            <input className="form-input" value={f.registrationNumber || ''} onChange={e => setF({ ...f, registrationNumber: e.target.value })} />
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Year of Manufacture</label>
            <input type="number" min={1950} max={2100} className="form-input" value={f.yearOfManufacture || ''} onChange={e => setF({ ...f, yearOfManufacture: e.target.value })} />
          </div>
          <div className="form-field">
            <label className="form-label">Location</label>
            <input className="form-input" value={f.location || ''} onChange={e => setF({ ...f, location: e.target.value })} />
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Owner / Customer</label>
            <select className="form-select" value={f.customerId || ''} onChange={e => setF({ ...f, customerId: e.target.value })}>
              <option value="">Internal / Company Owned</option>
              {customers.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Department</label>
            <select className="form-select" value={f.departmentId || ''} onChange={e => setF({ ...f, departmentId: e.target.value })}>
              <option value="">Unassigned</option>
              {departments.map(d => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          </div>
        </div>
        <div className="form-row">
          <div className="form-field">
            <label className="form-label">Scheduled Operating Hours / Day</label>
            <input type="number" step="0.5" min={0.5} max={24} className="form-input" value={f.scheduledHoursPerDay || ''} onChange={e => setF({ ...f, scheduledHoursPerDay: e.target.value })} placeholder="Optional (1-24)" />
          </div>
          <div className="form-field">
            <label className="form-label">Downtime Burden Rate / hr</label>
            <input type="number" step="0.01" min={0} className="form-input" value={f.hourlyRate || '0'} onChange={e => setF({ ...f, hourlyRate: e.target.value })} />
          </div>
        </div>
        <div className="form-field">
          <label className="form-label">Notes</label>
          <textarea className="form-textarea" rows={2} value={f.notes || ''} onChange={e => setF({ ...f, notes: e.target.value })} />
        </div>
        <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={saving}>Cancel</button>
          <button type="submit" className="btn btn-primary" disabled={saving}>{saving ? 'Saving…' : 'Save Changes'}</button>
        </div>
      </form>
    </SlideOver>
  );
}
