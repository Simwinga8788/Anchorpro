'use client';

import { useState, useEffect, useCallback } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import {
  ArrowLeft, Gauge, Wrench, Edit2, Plus, AlertTriangle, CheckCircle2,
  Clock, DollarSign, Layers, Calendar, ShieldAlert, Play, Pause,
  RefreshCw, History, ExternalLink, Archive, RotateCcw, Sparkles,
  Trash2, ChevronDown, ChevronRight, Activity, ClipboardList
} from 'lucide-react';
import { equipmentApi, departmentsApi, customersApi, referenceDataApi, jobCardsApi } from '@/lib/api';
import { useAuth } from '@/lib/AuthContext';
import { useDictionary } from '@/lib/DictionaryContext';
import { useToast } from '@/components/ui/ToastProvider';
import SlideOver from '@/components/SlideOver';
import ResponsiveTable from '@/components/ResponsiveTable';
import { EmptyState, ErrorState, SkeletonBlock } from '@/components/ui/PageStates';
import {
  EQUIPMENT_STATUSES, COMPONENT_STATUSES, UNIT_CONDITIONS, COMPONENT_EVENT_TYPES,
  METER_SOURCES, JOB_TYPE_CATEGORIES, getCategoryLabel, getSystemTypeLabel,
  getPmBadge, parseApiError, formatHours
} from '@/lib/equipmentMeta';
import {
  MeterReadingModal, ComponentModal, ReplaceUnitModal,
  ComponentEventModal, MaintenancePlanModal, EditAssetModal
} from './DossierModals';

const JOB_STATUS_BADGE: Record<number, { label: string; badge: string }> = {
  0: { label: 'Unscheduled', badge: 'badge-muted' },
  1: { label: 'Scheduled',   badge: 'badge-amber' },
  2: { label: 'In Progress', badge: 'badge-blue' },
  3: { label: 'Completed',   badge: 'badge-green' },
  4: { label: 'Cancelled',   badge: 'badge-rose' },
  5: { label: 'On Hold',     badge: 'badge-amber' },
};

export default function EquipmentDossierPage() {
  const params = useParams();
  const router = useRouter();
  const id = parseInt(params.id as string, 10);
  const { user, hasRole } = useAuth();
  const { formatMoney } = useDictionary();
  const toast = useToast();

  const isPrivileged = Boolean(
    user?.isPlatformOwner || hasRole('Admin') || hasRole('Supervisor')
  );
  const canPlan = Boolean(isPrivileged || hasRole('Planner'));

  const [period, setPeriod] = useState<'30d' | '90d' | '365d' | 'all'>('90d');
  const [activeTab, setActiveTab] = useState<'overview' | 'components' | 'pm' | 'meters' | 'history'>('overview');
  const [dossier, setDossier] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const [departments, setDepartments] = useState<any[]>([]);
  const [customers, setCustomers] = useState<any[]>([]);
  const [jobTypes, setJobTypes] = useState<any[]>([]);

  // Modal states
  const [showMeterModal, setShowMeterModal] = useState(false);
  const [correctingReading, setCorrectingReading] = useState<any>(null);
  const [showCompModal, setShowCompModal] = useState(false);
  const [editComp, setEditComp] = useState<any>(null);
  const [replaceComp, setReplaceComp] = useState<any>(null);
  const [eventComp, setEventComp] = useState<any>(null);
  const [lineageTarget, setLineageTarget] = useState<{ title: string; subtitle: string; records: any[] } | null>(null);
  const [lineageLoading, setLineageLoading] = useState(false);

  const [showPmModal, setShowPmModal] = useState(false);
  const [editPlan, setEditPlan] = useState<any>(null);
  const [expandedPlanIds, setExpandedPlanIds] = useState<Record<number, boolean>>({});
  const [generatingPlanId, setGeneratingPlanId] = useState<number | null>(null);
  const [seedingSystems, setSeedingSystems] = useState(false);

  const [showEditAsset, setShowEditAsset] = useState(false);
  const [showDecommModal, setShowDecommModal] = useState(false);
  const [decommReason, setDecommReason] = useState('');
  const [decommSaving, setDecommSaving] = useState(false);

  const [showNewJobModal, setShowNewJobModal] = useState(false);
  const [newJobForm, setNewJobForm] = useState({ description: '', jobTypeId: '', priority: 1, estimatedLaborHours: '2' });
  const [creatingJob, setCreatingJob] = useState(false);

  const loadDossier = useCallback(async (p = period) => {
    if (!id || Number.isNaN(id)) return;
    setLoading(true);
    setError(null);
    try {
      const data = await equipmentApi.getDossier(id, p);
      setDossier(data);
    } catch (err: any) {
      setError(parseApiError(err).message);
    } finally {
      setLoading(false);
    }
  }, [id, period]);

  useEffect(() => {
    loadDossier(period);
  }, [loadDossier, period]);

  useEffect(() => {
    departmentsApi.getAll().then(d => setDepartments(Array.isArray(d) ? d : [])).catch(() => {});
    customersApi.getAll().then(c => setCustomers(Array.isArray(c) ? c : [])).catch(() => {});
    referenceDataApi.getJobTypes().then(j => {
      const list = Array.isArray(j) ? j : [];
      setJobTypes(list);
      if (list.length > 0) setNewJobForm(f => ({ ...f, jobTypeId: f.jobTypeId || String(list[0].id) }));
    }).catch(() => {});
  }, []);

  // ── Action Handlers ────────────────────────────────────────────────────────
  const handleRecordMeter = async (payload: any) => {
    try {
      await equipmentApi.recordMeterReading(id, payload);
      toast.success('Meter reading recorded and audited.');
      setShowMeterModal(false);
      setCorrectingReading(null);
      await loadDossier();
    } catch (err: any) {
      const parsed = parseApiError(err);
      if (parsed.code === 'ANOMALY_CONFIRMATION_REQUIRED') {
        return { anomaly: parsed.details || {} };
      }
      toast.error(parsed.message);
    }
  };

  const handleSaveComponent = async (payload: any, editId?: number) => {
    try {
      if (editId) {
        await equipmentApi.updateComponent(id, editId, payload);
        toast.success('Component position updated.');
      } else {
        await equipmentApi.createComponent(id, payload);
        toast.success('Component position registered.');
      }
      setShowCompModal(false);
      setEditComp(null);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleSeedSystems = async () => {
    setSeedingSystems(true);
    try {
      await equipmentApi.seedStandardComponents(id);
      toast.success('Standard heavy-equipment systems added.');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSeedingSystems(false);
    }
  };

  const handleReplaceUnit = async (compId: number, payload: any) => {
    try {
      await equipmentApi.replaceComponentUnit(id, compId, payload);
      toast.success('Component physical unit replaced and lineage logged.');
      setReplaceComp(null);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleLogCompEvent = async (compId: number, payload: any) => {
    try {
      await equipmentApi.logComponentHistory(id, compId, payload);
      toast.success('Component event logged.');
      setEventComp(null);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const openLineage = async (comp: any) => {
    setLineageLoading(true);
    setLineageTarget({
      title: `Lineage — ${comp.positionCode ? `[${comp.positionCode}] ` : ''}${comp.name}`,
      subtitle: comp.currentUnit
        ? `Active Unit: ${comp.currentUnit.serialNumber || comp.currentUnit.partNumber || `#${comp.currentUnit.id}`} (${comp.unitAccumulatedHours}h)`
        : 'Position history records',
      records: [],
    });
    try {
      const records = await equipmentApi.getComponentHistory(id, comp.id);
      setLineageTarget(prev => prev ? { ...prev, records: Array.isArray(records) ? records : [] } : null);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setLineageLoading(false);
    }
  };

  const handleSavePlan = async (payload: any, editId?: number) => {
    try {
      if (editId) {
        await equipmentApi.updateMaintenancePlan(id, editId, payload);
        toast.success('Maintenance plan updated.');
      } else {
        await equipmentApi.createMaintenancePlan(id, payload);
        toast.success('Preventive maintenance plan created.');
      }
      setShowPmModal(false);
      setEditPlan(null);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleGeneratePmJob = async (plan: any) => {
    setGeneratingPlanId(plan.id);
    try {
      const job = await equipmentApi.generateMaintenanceJob(plan.id);
      toast.success(`Maintenance Job Card #${job.jobNumber} generated with checklist tasks.`);
      await loadDossier();
      router.push(`/dashboard/jobs/${job.id}`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setGeneratingPlanId(null);
    }
  };

  const handleTogglePlan = async (plan: any) => {
    try {
      await equipmentApi.toggleMaintenancePlan(id, plan.id, !plan.isActive);
      toast.success(plan.isActive ? 'Plan paused.' : 'Plan resumed.');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleDeletePlan = async (plan: any) => {
    if (!confirm(`Delete maintenance plan "${plan.name}"?`)) return;
    try {
      await equipmentApi.deleteMaintenancePlan(id, plan.id);
      toast.success('Maintenance plan deleted.');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleEditAsset = async (payload: any) => {
    try {
      await equipmentApi.update(id, payload);
      toast.success('Equipment specifications updated.');
      setShowEditAsset(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleDecommission = async (e: React.FormEvent) => {
    e.preventDefault();
    setDecommSaving(true);
    try {
      await equipmentApi.decommission(id, decommReason.trim());
      toast.success('Equipment decommissioned. All historical records preserved.');
      setShowDecommModal(false);
      setDecommReason('');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setDecommSaving(false);
    }
  };

  const handleReactivate = async () => {
    try {
      await equipmentApi.reactivate(id);
      toast.success('Equipment restored to Operational status.');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const handleCreateJob = async (e: React.FormEvent) => {
    e.preventDefault();
    setCreatingJob(true);
    try {
      const created = await jobCardsApi.create({
        equipmentId: id,
        customerId: dossier?.equipment?.customerId || null,
        jobTypeId: parseInt(newJobForm.jobTypeId, 10),
        description: newJobForm.description.trim(),
        priority: Number(newJobForm.priority),
        estimatedLaborHours: parseFloat(newJobForm.estimatedLaborHours) || 2,
      });
      toast.success(`Job Card #${created.jobNumber} created.`);
      setShowNewJobModal(false);
      setNewJobForm(f => ({ ...f, description: '' }));
      router.push(`/dashboard/jobs/${created.id}`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setCreatingJob(false);
    }
  };

  if (loading && !dossier) {
    return (
      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        <SkeletonBlock height={36} width="260px" />
        <SkeletonBlock height={110} />
        <div className="stats-grid-4">
          <SkeletonBlock height={100} />
          <SkeletonBlock height={100} />
          <SkeletonBlock height={100} />
          <SkeletonBlock height={100} />
        </div>
        <SkeletonBlock height={320} />
      </div>
    );
  }

  if (error || !dossier) {
    return (
      <div className="card-elevated">
        <ErrorState message={error || 'Equipment record not found.'} onRetry={() => loadDossier()} />
        <div style={{ textAlign: 'center', marginTop: 12 }}>
          <Link href="/dashboard/assets" className="btn btn-secondary btn-sm">
            <ArrowLeft size={14} /> Back to Equipment Registry
          </Link>
        </div>
      </div>
    );
  }

  const eq = dossier.equipment;
  const kpis = dossier.kpis;
  const spend = kpis.finalizedExpenditure;
  const statusMeta = EQUIPMENT_STATUSES[eq.status] ?? EQUIPMENT_STATUSES[0];
  const isDecommissioned = eq.status === 5;
  const dueOrOverduePlans = (dossier.maintenancePlans || []).filter(
    (p: any) => p.isActive && (p.computedStatus === 'Overdue' || p.computedStatus === 'DueToday' || p.computedStatus === 'DueSoon')
  );

  return (
    <div>
      {/* Modals & Drawers */}
      <MeterReadingModal
        open={showMeterModal}
        onClose={() => { setShowMeterModal(false); setCorrectingReading(null); }}
        equipment={eq}
        isPrivileged={isPrivileged}
        correctingReading={correctingReading}
        onSubmit={handleRecordMeter}
      />

      <ComponentModal
        open={showCompModal}
        onClose={() => { setShowCompModal(false); setEditComp(null); }}
        editComp={editComp}
        existingComponents={dossier.components || []}
        currentHours={eq.currentOperatingHours || 0}
        onSubmit={handleSaveComponent}
      />

      <ReplaceUnitModal
        open={!!replaceComp}
        onClose={() => setReplaceComp(null)}
        comp={replaceComp}
        currentHours={eq.currentOperatingHours || 0}
        onSubmit={handleReplaceUnit}
      />

      <ComponentEventModal
        open={!!eventComp}
        onClose={() => setEventComp(null)}
        comp={eventComp}
        currentHours={eq.currentOperatingHours || 0}
        onSubmit={handleLogCompEvent}
      />

      <MaintenancePlanModal
        open={showPmModal}
        onClose={() => { setShowPmModal(false); setEditPlan(null); }}
        editPlan={editPlan}
        components={dossier.components || []}
        jobTypes={jobTypes}
        currentHours={eq.currentOperatingHours || 0}
        onSubmit={handleSavePlan}
      />

      <EditAssetModal
        open={showEditAsset}
        onClose={() => setShowEditAsset(false)}
        equipment={eq}
        departments={departments}
        customers={customers}
        onSubmit={handleEditAsset}
      />

      {/* Lineage Drawer */}
      <SlideOver
        open={!!lineageTarget}
        onClose={() => setLineageTarget(null)}
        title={lineageTarget?.title || 'Component Lineage'}
        subtitle={lineageTarget?.subtitle}
        width={580}
      >
        {lineageLoading ? (
          <SkeletonBlock height={120} />
        ) : !lineageTarget?.records?.length ? (
          <EmptyState
            icon={<History size={20} />}
            title="No history records yet"
            description="Inspections, overhauls, and physical unit swaps logged against this component will appear here."
          />
        ) : (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {lineageTarget.records.map((rec: any) => {
              const evMeta = COMPONENT_EVENT_TYPES.find(e => e.value === rec.eventType) ?? { label: 'Event', badge: 'badge-muted' };
              return (
                <div key={rec.id} style={{ padding: 14, borderRadius: 8, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6 }}>
                    <span className={`badge ${evMeta.badge}`}>{evMeta.label}</span>
                    <span style={{ fontSize: 12, color: 'var(--text-tertiary)' }}>
                      {new Date(rec.eventDate).toLocaleString()} · Machine @ {rec.equipmentHoursAtEvent}h
                    </span>
                  </div>
                  <div style={{ fontSize: 13.5, fontWeight: 600, color: 'var(--text-primary)' }}>{rec.summary}</div>
                  {rec.findings && <div style={{ fontSize: 12.5, color: 'var(--text-secondary)', marginTop: 4 }}>{rec.findings}</div>}
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12, marginTop: 8, fontSize: 12, color: 'var(--text-tertiary)' }}>
                    {rec.unitSerialNumber && <span>Unit: <strong>{rec.unitSerialNumber}</strong> ({rec.unitHoursAtEvent}h)</span>}
                    {rec.replacedByUnitSerialNumber && <span>→ Installed: <strong>{rec.replacedByUnitSerialNumber}</strong></span>}
                    {rec.performedBy && <span>By: {rec.performedBy}</span>}
                    {rec.cost > 0 && <span>Cost: <strong>{formatMoney(rec.cost)}</strong></span>}
                    {rec.jobNumber && (
                      <Link href={`/dashboard/jobs/${rec.jobCardId}`} style={{ color: 'var(--accent-blue)', fontWeight: 600 }}>
                        Job #{rec.jobNumber}
                      </Link>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </SlideOver>

      {/* Decommission Modal */}
      <SlideOver
        open={showDecommModal}
        onClose={() => setShowDecommModal(false)}
        title={`Decommission — ${eq.name}`}
        subtitle="Pauses active PM schedules while permanently preserving all job cards, meter logs, and component history."
        width={480}
      >
        <form onSubmit={handleDecommission} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="alert alert-warning" style={{ fontSize: 12.5 }}>
            <AlertTriangle size={15} style={{ flexShrink: 0 }} />
            <span>Decommissioned assets remain auditable for financial and maintenance history and can be reactivated later by an Admin or Supervisor.</span>
          </div>
          <div className="form-field">
            <label className="form-label">Decommission Reason * (min 5 chars)</label>
            <textarea
              className="form-textarea"
              rows={3}
              required
              minLength={5}
              value={decommReason}
              onChange={e => setDecommReason(e.target.value)}
              placeholder="e.g. Retired from service — chassis fatigue beyond economical repair"
            />
          </div>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
            <button type="button" className="btn btn-secondary" onClick={() => setShowDecommModal(false)} disabled={decommSaving}>Cancel</button>
            <button type="submit" className="btn btn-danger-solid" disabled={decommSaving}>
              {decommSaving ? 'Decommissioning…' : 'Confirm Decommission'}
            </button>
          </div>
        </form>
      </SlideOver>

      {/* Quick Create Job Card Modal */}
      <SlideOver
        open={showNewJobModal}
        onClose={() => setShowNewJobModal(false)}
        title={`Create Job Card — ${eq.name}`}
        subtitle="Opens a new workshop job card pre-linked to this equipment and owner."
        width={520}
      >
        <form onSubmit={handleCreateJob} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Job Type *</label>
              <select className="form-select" required value={newJobForm.jobTypeId} onChange={e => setNewJobForm({ ...newJobForm, jobTypeId: e.target.value })}>
                {jobTypes.map(jt => <option key={jt.id} value={jt.id}>{jt.name}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Priority</label>
              <select className="form-select" value={newJobForm.priority} onChange={e => setNewJobForm({ ...newJobForm, priority: Number(e.target.value) })}>
                <option value={0}>Low</option>
                <option value={1}>Normal</option>
                <option value={2}>High</option>
                <option value={3}>Critical</option>
              </select>
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Reported Fault / Work Scope *</label>
            <textarea
              className="form-textarea"
              rows={3}
              required
              autoFocus
              value={newJobForm.description}
              onChange={e => setNewJobForm({ ...newJobForm, description: e.target.value })}
              placeholder="Describe the reported fault, inspection findings, or repair scope…"
            />
          </div>
          <div className="form-field">
            <label className="form-label">Estimated Labor Hours</label>
            <input
              type="number"
              step="0.5"
              min={0.5}
              className="form-input"
              value={newJobForm.estimatedLaborHours}
              onChange={e => setNewJobForm({ ...newJobForm, estimatedLaborHours: e.target.value })}
            />
          </div>
          <div style={{ display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
            <button type="button" className="btn btn-secondary" onClick={() => setShowNewJobModal(false)} disabled={creatingJob}>Cancel</button>
            <button type="submit" className="btn btn-primary" disabled={creatingJob}>{creatingJob ? 'Creating…' : 'Create Job Card'}</button>
          </div>
        </form>
      </SlideOver>

      {/* Top Breadcrumb + Period Selector */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap', marginBottom: 14 }}>
        <Link href="/dashboard/assets" style={{ display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 13, fontWeight: 500, color: 'var(--text-secondary)', textDecoration: 'none' }}>
          <ArrowLeft size={14} /> Equipment &amp; Fleet Registry
        </Link>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
          <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
            Timezone: <strong style={{ color: 'var(--text-secondary)' }}>{dossier.tenantTimezone}</strong>
          </span>
          <div style={{ display: 'inline-flex', background: 'var(--bg-card)', border: '1px solid var(--border-subtle)', borderRadius: 6, padding: 2 }}>
            {(['30d', '90d', '365d', 'all'] as const).map(p => (
              <button
                key={p}
                type="button"
                onClick={() => setPeriod(p)}
                style={{
                  border: 'none',
                  borderRadius: 4,
                  padding: '4px 10px',
                  fontSize: 12,
                  fontWeight: period === p ? 600 : 500,
                  cursor: 'pointer',
                  background: period === p ? 'var(--accent-blue)' : 'transparent',
                  color: period === p ? '#fff' : 'var(--text-secondary)',
                }}
              >
                {p === 'all' ? 'All-Time' : p.toUpperCase()}
              </button>
            ))}
          </div>
        </div>
      </div>

      {/* Executive Asset Header Card */}
      <div className="card-elevated" style={{ marginBottom: 18, padding: '18px 22px' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 16, flexWrap: 'wrap' }}>
          <div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
              {eq.fleetNumber && (
                <span className="text-mono" style={{
                  fontSize: 12.5, padding: '2px 8px', borderRadius: 5,
                  background: 'var(--accent-blue-dim)', color: 'var(--accent-blue)',
                  border: '1px solid var(--accent-blue-border)',
                }}>
                  {eq.fleetNumber}
                </span>
              )}
              <h1 style={{ fontSize: 21, fontWeight: 700, color: 'var(--text-primary)', letterSpacing: '-0.02em' }}>
                {eq.name}
              </h1>
              <span className={`badge ${statusMeta.badge}`}>
                <span className={`status-dot ${statusMeta.dot}`} />
                {statusMeta.label}
              </span>
              <span className="badge badge-muted">{getCategoryLabel(eq.category)}</span>
            </div>

            <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px 18px', marginTop: 8, fontSize: 13, color: 'var(--text-secondary)' }}>
              <span><strong>OEM / Model:</strong> {[eq.manufacturer, eq.modelNumber, eq.yearOfManufacture].filter(Boolean).join(' ') || '—'}</span>
              <span><strong>Serial #:</strong> <span className="text-mono" style={{ color: 'var(--text-primary)' }}>{eq.serialNumber}</span></span>
              {eq.registrationNumber && <span><strong>Reg #:</strong> {eq.registrationNumber}</span>}
              <span><strong>Owner:</strong> {eq.customerName || 'Internal Fleet'}</span>
              <span><strong>Location:</strong> {eq.location || '—'}</span>
              {eq.departmentName && <span><strong>Dept:</strong> {eq.departmentName}</span>}
            </div>

            {isDecommissioned && eq.decommissionReason && (
              <div className="alert alert-warning" style={{ marginTop: 12, padding: '8px 12px', fontSize: 12.5 }}>
                <Archive size={14} />
                <span>
                  Decommissioned {eq.decommissionedAt ? new Date(eq.decommissionedAt).toLocaleDateString() : ''}: {eq.decommissionReason}
                </span>
              </div>
            )}
          </div>

          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            {!isDecommissioned && (
              <>
                <button className="btn btn-primary btn-sm" onClick={() => { setCorrectingReading(null); setShowMeterModal(true); }}>
                  <Gauge size={14} /> Log Hours
                </button>
                {canPlan && (
                  <button className="btn btn-secondary btn-sm" onClick={() => setShowNewJobModal(true)}>
                    <Plus size={14} /> New Job Card
                  </button>
                )}
              </>
            )}
            {canPlan && (
              <button className="btn btn-secondary btn-sm" onClick={() => setShowEditAsset(true)}>
                <Edit2 size={14} /> Edit Asset
              </button>
            )}
            {isPrivileged && !isDecommissioned && (
              <button className="btn btn-danger btn-sm" onClick={() => setShowDecommModal(true)}>
                <Archive size={14} /> Decommission
              </button>
            )}
            {isPrivileged && isDecommissioned && (
              <button className="btn btn-success btn-sm" onClick={handleReactivate}>
                <RotateCcw size={14} /> Reactivate
              </button>
            )}
          </div>
        </div>
      </div>

      {/* Transparent Downtime Completeness Notice (when applicable) */}
      {kpis.downtimeCompletenessWarning && (
        <div className="alert alert-warning" style={{ marginBottom: 16, fontSize: 12.5 }}>
          <AlertTriangle size={15} style={{ flexShrink: 0 }} />
          <span>{kpis.downtimeCompletenessWarning}</span>
        </div>
      )}

      {/* 5-Card Executive KPI Strip */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: 14, marginBottom: 20 }}>
        {/* Availability */}
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div style={{ minWidth: 0 }}>
              <div className="stat-label">Calendar Availability (24×7)</div>
              <div className="stat-value" style={{ marginTop: 6, color: kpis.calendarAvailabilityPercent >= 90 ? 'var(--accent-emerald)' : kpis.calendarAvailabilityPercent >= 75 ? 'var(--accent-amber)' : 'var(--accent-rose)' }}>
                {kpis.calendarAvailabilityPercent.toFixed(1)}%
              </div>
              <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                {kpis.scheduledAvailabilityPercent !== null
                  ? <>Scheduled ({kpis.scheduledHoursPerDay}h/d): <strong>{kpis.scheduledAvailabilityPercent.toFixed(1)}%</strong></>
                  : <span style={{ color: 'var(--text-tertiary)' }}>Scheduled avail. not configured</span>}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {kpis.recordedDowntimeHours}h task-scoped downtime logged
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-emerald-dim)', color: 'var(--accent-emerald)' }}>
              <Activity size={16} />
            </div>
          </div>
        </div>

        {/* Operating Hours */}
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Cumulative Operating Hours</div>
              <div className="stat-value" style={{ marginTop: 6 }}>
                {formatHours(eq.currentOperatingHours, eq.meterUnit)}
              </div>
              <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                {eq.meterOffsetHours !== 0
                  ? `Gauge: ${eq.latestRawMeterReading} · Offset: ${eq.meterOffsetHours > 0 ? '+' : ''}${eq.meterOffsetHours}`
                  : `Raw cab gauge: ${eq.latestRawMeterReading}`}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {eq.lastMeterReadingDate ? `Last logged ${new Date(eq.lastMeterReadingDate).toLocaleDateString()}` : 'No readings yet'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-blue-dim)', color: 'var(--accent-blue)' }}>
              <Gauge size={16} />
            </div>
          </div>
        </div>

        {/* Maintenance Spend */}
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Finalized Spend ({period === 'all' ? 'All-Time' : period.toUpperCase()})</div>
              <div className="stat-value" style={{ marginTop: 6, fontSize: 22 }}>
                {formatMoney(spend.total)}
              </div>
              <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                {kpis.wipAccruedCost > 0
                  ? <span style={{ color: 'var(--accent-amber)', fontWeight: 600 }}>Open WIP: {formatMoney(kpis.wipAccruedCost)}</span>
                  : `Lifetime: ${formatMoney(kpis.lifetimeFinalizedExpenditure)}`}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                Cost/hr: {kpis.costPerOperatingHour !== null ? formatMoney(kpis.costPerOperatingHour) : '—'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--bg-app)', color: 'var(--text-secondary)' }}>
              <DollarSign size={16} />
            </div>
          </div>
        </div>

        {/* Reliability: MTTR vs Labour */}
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Reliability (MTTR · N={kpis.mttrSampleSize})</div>
              <div className="stat-value" style={{ marginTop: 6 }}>
                {kpis.mttrElapsedHours !== null ? `${kpis.mttrElapsedHours} h` : '—'}
              </div>
              <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                Mean labour effort: <strong>{kpis.meanLabourHoursPerRepair !== null ? `${kpis.meanLabourHoursPerRepair} h` : '—'}</strong>
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {kpis.breakdownCount} breakdown/corrective job{kpis.breakdownCount === 1 ? '' : 's'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-amber-dim)', color: 'var(--accent-amber)' }}>
              <Wrench size={16} />
            </div>
          </div>
        </div>

        {/* PM Readiness */}
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Preventive Maintenance</div>
              <div className="stat-value" style={{ marginTop: 6, color: kpis.pmOverdueCount > 0 ? 'var(--accent-rose)' : kpis.pmDueSoonCount > 0 ? 'var(--accent-amber)' : 'var(--accent-emerald)' }}>
                {kpis.pmOverdueCount > 0 ? `${kpis.pmOverdueCount} Overdue`
                  : kpis.pmDueSoonCount > 0 ? `${kpis.pmDueSoonCount} Due Soon`
                  : kpis.pmTotalPlans > 0 ? 'On Track' : 'None'}
              </div>
              <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4 }}>
                {kpis.pmTotalPlans} active plan{kpis.pmTotalPlans === 1 ? '' : 's'} · {kpis.activeJobCardsCount} open job{kpis.activeJobCardsCount === 1 ? '' : 's'}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>
                {kpis.componentsTotal} systems ({kpis.componentsNeedsAttention} attention)
              </div>
            </div>
            <div className="stat-icon" style={{ background: kpis.pmOverdueCount > 0 ? 'var(--accent-rose-dim)' : 'var(--accent-indigo-dim)', color: kpis.pmOverdueCount > 0 ? 'var(--accent-rose)' : 'var(--accent-indigo)' }}>
              <Calendar size={16} />
            </div>
          </div>
        </div>
      </div>

      {/* 5 Enterprise Tabs */}
      <div className="ap-tabs">
        {[
          { id: 'overview',   label: 'Overview & Health',       icon: <Activity size={14} /> },
          { id: 'components', label: `Components & Systems (${dossier.components?.length || 0})`, icon: <Layers size={14} /> },
          { id: 'pm',         label: `Preventive Maintenance (${dossier.maintenancePlans?.length || 0})`, icon: <Calendar size={14} /> },
          { id: 'meters',     label: `Operating Hours Log (${dossier.recentMeterReadings?.length || 0})`, icon: <Gauge size={14} /> },
          { id: 'history',    label: `Repair & Downtime (${dossier.recentJobCards?.length || 0})`, icon: <ClipboardList size={14} /> },
        ].map(t => (
          <button
            key={t.id}
            type="button"
            className={`ap-tab ${activeTab === t.id ? 'active' : ''}`}
            onClick={() => setActiveTab(t.id as any)}
          >
            {t.icon} {t.label}
          </button>
        ))}
      </div>

      {/* ═══ TAB 1: OVERVIEW & HEALTH ═══ */}
      {activeTab === 'overview' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          {/* Actionable Due / Overdue PM Strip */}
          {dueOrOverduePlans.length > 0 && (
            <div className="card" style={{ borderColor: '#FECACA', background: '#FFFBFB', padding: 16 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontWeight: 600, color: 'var(--accent-rose)' }}>
                  <AlertTriangle size={16} /> Actionable Preventive Maintenance ({dueOrOverduePlans.length})
                </div>
                <button className="btn btn-ghost btn-sm" onClick={() => setActiveTab('pm')}>View all plans</button>
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                {dueOrOverduePlans.map((plan: any) => {
                  const badge = getPmBadge(plan.computedStatus);
                  return (
                    <div key={plan.id} style={{
                      display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap',
                      padding: '10px 14px', borderRadius: 8, background: '#FFFFFF', border: '1px solid var(--border-subtle)',
                    }}>
                      <div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                          <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{plan.name}</span>
                          <span className={`badge ${badge.badge}`}><span className={`status-dot ${badge.dot}`} />{badge.label}</span>
                          {plan.lastServiceHoursBasis === 1 && <span className="badge badge-amber">Estimated Baseline</span>}
                        </div>
                        <div style={{ fontSize: 12, color: 'var(--text-tertiary)', marginTop: 2 }}>
                          {plan.dueSummary} · Cycle #{plan.cycleNumber} · {plan.checklistItems?.length || 0} checklist tasks
                        </div>
                      </div>
                      {plan.activeJobCardId ? (
                        <Link href={`/dashboard/jobs/${plan.activeJobCardId}`} className="btn btn-secondary btn-sm">
                          Open Job #{plan.activeJobNumber} <ExternalLink size={13} />
                        </Link>
                      ) : canPlan && !isDecommissioned ? (
                        <button
                          className="btn btn-primary btn-sm"
                          disabled={generatingPlanId === plan.id}
                          onClick={() => handleGeneratePmJob(plan)}
                        >
                          <Wrench size={13} /> {generatingPlanId === plan.id ? 'Generating…' : 'Generate Job Card'}
                        </button>
                      ) : null}
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          {/* Two-Column Overview: Expenditure Breakdown + Specs */}
          <div className="stats-grid-2">
            {/* 6-Bucket Finalized Expenditure */}
            <div className="card">
              <div className="section-header">
                <div>
                  <div className="section-title">Maintenance Expenditure Breakdown</div>
                  <div className="section-sub">6 mutually exclusive finalized cost buckets ({period === 'all' ? 'All-Time' : `Last ${period}`})</div>
                </div>
                <span className="badge badge-muted">Double-Count Protected</span>
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                {[
                  { label: 'Internal Labour (Completed Jobs)', value: spend.laborCost },
                  { label: 'Issued Warehouse Parts', value: spend.partsCost },
                  { label: 'Direct Purchase Orders (Received)', value: spend.directPurchaseCost },
                  { label: 'Subcontracting Services (Received)', value: spend.subcontractingCost },
                  { label: 'Job-Linked Operating Expenses', value: spend.jobLinkedExpenses },
                  { label: 'Standalone Component Costs (No Job Card)', value: spend.standaloneComponentCost },
                ].map(row => (
                  <div key={row.label} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', padding: '6px 0', borderBottom: '1px solid var(--border-subtle)', fontSize: 13 }}>
                    <span style={{ color: 'var(--text-secondary)' }}>{row.label}</span>
                    <span style={{ fontWeight: 600, fontVariantNumeric: 'tabular-nums', color: row.value > 0 ? 'var(--text-primary)' : 'var(--text-muted)' }}>
                      {formatMoney(row.value)}
                    </span>
                  </div>
                ))}
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', paddingTop: 8, fontSize: 14, fontWeight: 700 }}>
                  <span>Total Finalized Expenditure</span>
                  <span style={{ color: 'var(--accent-blue)' }}>{formatMoney(spend.total)}</span>
                </div>
                <div style={{ marginTop: 6, padding: '8px 10px', borderRadius: 6, background: 'var(--bg-secondary)', fontSize: 12, color: 'var(--text-secondary)', display: 'flex', justifyContent: 'space-between' }}>
                  <span>Accrued WIP (Open Jobs — Reported Separately)</span>
                  <strong style={{ color: kpis.wipAccruedCost > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' }}>{formatMoney(kpis.wipAccruedCost)}</strong>
                </div>
              </div>
            </div>

            {/* Technical Specifications & Availability Disclosure */}
            <div className="card">
              <div className="section-header">
                <div>
                  <div className="section-title">Asset Profile &amp; Operating Model</div>
                  <div className="section-sub">Specifications, ownership, and availability parameters</div>
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '10px 16px', fontSize: 13 }}>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Fleet Number</div><div style={{ fontWeight: 600 }}>{eq.fleetNumber || '—'}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Serial Number</div><div className="text-mono">{eq.serialNumber}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Manufacturer / Model</div><div style={{ fontWeight: 500 }}>{[eq.manufacturer, eq.modelNumber].filter(Boolean).join(' ') || '—'}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Year / Registration</div><div style={{ fontWeight: 500 }}>{[eq.yearOfManufacture, eq.registrationNumber].filter(Boolean).join(' · ') || '—'}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Equipment Owner</div><div style={{ fontWeight: 500 }}>{eq.customerName || 'Internal Fleet'}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Current Site / Dept</div><div style={{ fontWeight: 500 }}>{[eq.location, eq.departmentName].filter(Boolean).join(' · ') || '—'}</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Downtime Burden Rate</div><div style={{ fontWeight: 600 }}>{formatMoney(eq.hourlyRate)} / hr</div></div>
                <div><div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>Scheduled Operating Hrs</div><div style={{ fontWeight: 600 }}>{eq.scheduledHoursPerDay ? `${eq.scheduledHoursPerDay} h/day` : 'Not configured'}</div></div>
              </div>
              <div style={{ marginTop: 14, padding: '9px 12px', borderRadius: 6, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)', fontSize: 12, color: 'var(--text-secondary)' }}>
                <div><strong>Availability Model:</strong> {kpis.scheduledAvailabilityCaption}</div>
                <div style={{ marginTop: 3, color: 'var(--text-tertiary)' }}>
                  Downtime data scope: Task-scoped downtime logs only ({kpis.recordedDowntimeHours}h across {kpis.calendarPeriodHours.toFixed(0)}h calendar window).
                </div>
              </div>
              {eq.notes && (
                <div style={{ marginTop: 10, fontSize: 12.5, color: 'var(--text-secondary)' }}>
                  <strong>Notes:</strong> {eq.notes}
                </div>
              )}
            </div>
          </div>

          {/* Recent Service Activity */}
          <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <div className="section-title">Recent Workshop Activity</div>
              <button className="btn btn-ghost btn-sm" onClick={() => setActiveTab('history')}>View all history</button>
            </div>
            {!(dossier.recentJobCards?.length) ? (
              <EmptyState icon={<Wrench size={20} />} title="No job cards recorded yet" description="Create a job card or generate one from a preventive maintenance plan." />
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr><th>Job #</th><th>Work Description</th><th>Type</th><th>Status</th><th>Technician</th><th style={{ textAlign: 'right' }}>Total Cost</th></tr>
                  </thead>
                  <tbody>
                    {dossier.recentJobCards.slice(0, 6).map((j: any) => {
                      const jst = JOB_STATUS_BADGE[j.status] ?? { label: 'Unknown', badge: 'badge-muted' };
                      return (
                        <tr key={j.id} style={{ cursor: 'pointer' }} onClick={() => router.push(`/dashboard/jobs/${j.id}`)}>
                          <td className="mono">#{j.jobNumber}</td>
                          <td style={{ fontWeight: 500 }}>{j.description}</td>
                          <td>{j.jobTypeName || '—'}</td>
                          <td><span className={`badge ${jst.badge}`}>{jst.label}</span></td>
                          <td>{j.assignedTechnicianName || 'Unassigned'}</td>
                          <td style={{ textAlign: 'right', fontWeight: 600 }}>{j.totalCost > 0 ? formatMoney(j.totalCost) : '—'}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </ResponsiveTable>
            )}
          </div>
        </div>
      )}

      {/* ═══ TAB 2: COMPONENTS & SYSTEMS ═══ */}
      {activeTab === 'components' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
            <div>
              <div className="section-title">Component Positions &amp; Physical Unit Lineage</div>
              <div className="section-sub">Track major assemblies, serialized physical units, expected TBO life, and full replacement history.</div>
            </div>
            {canPlan && !isDecommissioned && (
              <div style={{ display: 'flex', gap: 8 }}>
                <button className="btn btn-secondary btn-sm" onClick={handleSeedSystems} disabled={seedingSystems}>
                  <Sparkles size={13} /> {seedingSystems ? 'Seeding…' : 'Seed Standard Systems'}
                </button>
                <button className="btn btn-primary btn-sm" onClick={() => { setEditComp(null); setShowCompModal(true); }}>
                  <Plus size={14} /> Add Component
                </button>
              </div>
            )}
          </div>

          {!(dossier.components?.length) ? (
            <EmptyState
              icon={<Layers size={22} />}
              title="No component hierarchy defined"
              description="Seed standard heavy-equipment systems (Engine, Transmission, Hydraulics, Final Drives, etc.) or add custom positions."
              action={canPlan && !isDecommissioned ? (
                <button className="btn btn-primary btn-sm" onClick={handleSeedSystems} disabled={seedingSystems}>
                  <Sparkles size={13} /> Seed Standard Heavy Equipment Systems
                </button>
              ) : undefined}
            />
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Position &amp; System</th>
                    <th>Active Physical Unit</th>
                    <th>Life / TBO Progress</th>
                    <th>Status</th>
                    <th style={{ textAlign: 'right' }}>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {dossier.components.map((c: any) => {
                    const cst = COMPONENT_STATUSES[c.status] ?? COMPONENT_STATUSES[0];
                    const lifePct = c.lifeUsedPercent;
                    const barColor = lifePct != null && lifePct >= 95 ? 'var(--accent-rose)'
                      : lifePct != null && lifePct >= 80 ? 'var(--accent-amber)'
                      : 'var(--accent-blue)';
                    return (
                      <tr key={c.id}>
                        <td data-label="Position">
                          <div style={{ paddingLeft: c.parentComponentId ? 18 : 0 }}>
                            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                              {c.positionCode && (
                                <span className="text-mono" style={{ fontSize: 11, padding: '1px 5px', borderRadius: 4, background: 'var(--bg-app)', color: 'var(--text-secondary)' }}>
                                  {c.positionCode}
                                </span>
                              )}
                              <span style={{ fontWeight: 600 }}>{c.name}</span>
                            </div>
                            <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)', marginTop: 2 }}>
                              {getSystemTypeLabel(c.systemType)}
                              {c.parentComponentName ? ` · Child of ${c.parentComponentName}` : ''}
                            </div>
                          </div>
                        </td>
                        <td data-label="Active Unit">
                          {c.currentUnit ? (
                            <div>
                              <div style={{ fontSize: 13, fontWeight: 600 }}>
                                {c.currentUnit.serialNumber || c.currentUnit.partNumber || `Unit #${c.currentUnit.id}`}
                              </div>
                              <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                                {[c.currentUnit.manufacturer, c.currentUnit.partNumber ? `P/N ${c.currentUnit.partNumber}` : null, c.currentUnit.rebuildCount > 0 ? `${c.currentUnit.rebuildCount} rebuild(s)` : null].filter(Boolean).join(' · ') || UNIT_CONDITIONS[c.currentUnit.condition]?.label}
                              </div>
                            </div>
                          ) : (
                            <span style={{ fontSize: 12.5, color: 'var(--text-muted)' }}>No serialized unit assigned</span>
                          )}
                        </td>
                        <td data-label="Life Progress" style={{ minWidth: 170 }}>
                          <div style={{ fontSize: 12.5, fontWeight: 600 }}>
                            {c.unitAccumulatedHours} h
                            {c.expectedLifeHours ? <span style={{ color: 'var(--text-tertiary)', fontWeight: 400 }}> / {c.expectedLifeHours.toLocaleString()} h</span> : null}
                          </div>
                          {lifePct != null && (
                            <div style={{ marginTop: 5, height: 6, borderRadius: 99, background: 'var(--bg-app)', overflow: 'hidden', width: 150 }}>
                              <div style={{ height: '100%', width: `${Math.min(100, lifePct)}%`, background: barColor, borderRadius: 99 }} />
                            </div>
                          )}
                        </td>
                        <td data-label="Status">
                          <span className={`badge ${cst.badge}`}><span className={`status-dot ${cst.dot}`} />{cst.label}</span>
                        </td>
                        <td data-label="Actions" style={{ textAlign: 'right' }}>
                          <div style={{ display: 'inline-flex', gap: 5, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                            <button className="btn btn-ghost btn-sm" onClick={() => openLineage(c)} title="View lineage timeline">
                              <History size={13} /> Lineage ({c.historyCount})
                            </button>
                            {!isDecommissioned && (
                              <button className="btn btn-secondary btn-sm" onClick={() => setEventComp(c)}>Log Event</button>
                            )}
                            {canPlan && !isDecommissioned && (
                              <>
                                <button className="btn btn-secondary btn-sm" onClick={() => setReplaceComp(c)}>
                                  <RefreshCw size={12} /> Replace Unit
                                </button>
                                <button className="icon-btn" onClick={() => { setEditComp(c); setShowCompModal(true); }} title="Edit component">
                                  <Edit2 size={13} />
                                </button>
                              </>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </ResponsiveTable>
          )}
        </div>
      )}

      {/* ═══ TAB 3: PREVENTIVE MAINTENANCE ═══ */}
      {activeTab === 'pm' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
            <div>
              <div className="section-title">Preventive Maintenance Schedules</div>
              <div className="section-sub">Operating-hour, calendar ({dossier.tenantTimezone}), and dual-trigger plans with 1-click Job Card generation.</div>
            </div>
            {canPlan && !isDecommissioned && (
              <button className="btn btn-primary btn-sm" onClick={() => { setEditPlan(null); setShowPmModal(true); }}>
                <Plus size={14} /> Add PM Plan
              </button>
            )}
          </div>

          {!(dossier.maintenancePlans?.length) ? (
            <div className="card-elevated">
              <EmptyState
                icon={<Calendar size={22} />}
                title="No preventive maintenance plans configured"
                description="Create hour-based (e.g. 250h / 500h / 1000h) or calendar-based service intervals with pre-built task checklists."
                action={canPlan && !isDecommissioned ? (
                  <button className="btn btn-primary btn-sm" onClick={() => { setEditPlan(null); setShowPmModal(true); }}>
                    <Plus size={14} /> Create First PM Plan
                  </button>
                ) : undefined}
              />
            </div>
          ) : dossier.maintenancePlans.map((plan: any) => {
            const pmBadge = getPmBadge(plan.computedStatus);
            const expanded = !!expandedPlanIds[plan.id];
            return (
              <div key={plan.id} className="card" style={{ padding: 18, opacity: plan.isActive ? 1 : 0.72 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 14, flexWrap: 'wrap' }}>
                  <div style={{ flex: 1, minWidth: 260 }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                      <span style={{ fontSize: 15, fontWeight: 700, color: 'var(--text-primary)' }}>{plan.name}</span>
                      <span className={`badge ${pmBadge.badge}`}><span className={`status-dot ${pmBadge.dot}`} />{pmBadge.label}</span>
                      <span className="badge badge-muted">Cycle #{plan.cycleNumber}</span>
                      {plan.lastServiceHoursBasis === 1 && (
                        <span className="badge badge-amber" title="Last completion used confirmed estimated hours">Estimated Baseline</span>
                      )}
                      {plan.componentName && <span className="badge badge-indigo">{plan.componentName}</span>}
                    </div>
                    {plan.description && (
                      <div style={{ fontSize: 13, color: 'var(--text-secondary)', marginTop: 4 }}>{plan.description}</div>
                    )}
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px 18px', marginTop: 10, fontSize: 12.5, color: 'var(--text-secondary)' }}>
                      {plan.intervalHours && <span><strong>Interval:</strong> Every {plan.intervalHours} h</span>}
                      {plan.intervalDays && <span><strong>Calendar:</strong> Every {plan.intervalDays} d</span>}
                      {plan.nextDueHours != null && <span><strong>Next Due Hours:</strong> {plan.nextDueHours} h</span>}
                      {plan.nextDueDate && <span><strong>Next Due Date:</strong> {new Date(plan.nextDueDate).toLocaleDateString()}</span>}
                      <span><strong>Status:</strong> <strong style={{ color: plan.computedStatus === 'Overdue' ? 'var(--accent-rose)' : 'var(--text-primary)' }}>{plan.dueSummary}</strong></span>
                      <span><strong>Est. Labor:</strong> {plan.estimatedLaborHours} h</span>
                    </div>
                  </div>

                  <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
                    {plan.activeJobCardId ? (
                      <Link href={`/dashboard/jobs/${plan.activeJobCardId}`} className="btn btn-secondary btn-sm">
                        Open Active Job #{plan.activeJobNumber} <ExternalLink size={13} />
                      </Link>
                    ) : canPlan && plan.isActive && !isDecommissioned ? (
                      <button
                        className="btn btn-primary btn-sm"
                        disabled={generatingPlanId === plan.id}
                        onClick={() => handleGeneratePmJob(plan)}
                      >
                        <Wrench size={13} /> {generatingPlanId === plan.id ? 'Generating…' : 'Generate Job Card'}
                      </button>
                    ) : null}

                    {canPlan && (
                      <>
                        <button className="btn btn-secondary btn-sm" onClick={() => { setEditPlan(plan); setShowPmModal(true); }}>
                          <Edit2 size={13} /> Edit
                        </button>
                        <button className="btn btn-ghost btn-sm" onClick={() => handleTogglePlan(plan)} title={plan.isActive ? 'Pause plan' : 'Resume plan'}>
                          {plan.isActive ? <><Pause size={13} /> Pause</> : <><Play size={13} /> Resume</>}
                        </button>
                      </>
                    )}
                    {isPrivileged && !plan.activeJobCardId && (
                      <button className="icon-btn" onClick={() => handleDeletePlan(plan)} title="Delete plan">
                        <Trash2 size={14} style={{ color: 'var(--accent-rose)' }} />
                      </button>
                    )}
                  </div>
                </div>

                {/* Collapsible Checklist Preview */}
                {plan.checklistItems?.length > 0 && (
                  <div style={{ marginTop: 12, paddingTop: 10, borderTop: '1px solid var(--border-subtle)' }}>
                    <button
                      type="button"
                      onClick={() => setExpandedPlanIds(prev => ({ ...prev, [plan.id]: !prev[plan.id] }))}
                      style={{ background: 'none', border: 'none', cursor: 'pointer', display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 12.5, fontWeight: 600, color: 'var(--text-secondary)' }}
                    >
                      {expanded ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
                      Checklist Template ({plan.checklistItems.length} task{plan.checklistItems.length === 1 ? '' : 's'})
                    </button>
                    {expanded && (
                      <div style={{ marginTop: 8, display: 'flex', flexDirection: 'column', gap: 6 }}>
                        {plan.checklistItems.map((item: any, i: number) => (
                          <div key={i} style={{ display: 'flex', justifyContent: 'space-between', padding: '7px 10px', borderRadius: 6, background: 'var(--bg-secondary)', fontSize: 12.5 }}>
                            <div>
                              <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{i + 1}. {item.name}</span>
                              {item.instructions && <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>{item.instructions}</div>}
                            </div>
                            <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)', whiteSpace: 'nowrap' }}>{item.estimatedMinutes} min</span>
                          </div>
                        ))}
                      </div>
                    )}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      )}

      {/* ═══ TAB 4: OPERATING HOURS AUDIT LOG ═══ */}
      {activeTab === 'meters' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
            <div>
              <div className="section-title">Audited Operating Hours Ledger</div>
              <div className="section-sub">Append-only chronological record with replacement offsets, rollover protection, and chain-recalculated corrections.</div>
            </div>
            {!isDecommissioned && (
              <button className="btn btn-primary btn-sm" onClick={() => { setCorrectingReading(null); setShowMeterModal(true); }}>
                <Gauge size={14} /> Log Reading
              </button>
            )}
          </div>

          {!(dossier.recentMeterReadings?.length) ? (
            <EmptyState
              icon={<Gauge size={22} />}
              title="No operating-hour readings recorded"
              description="Log the first operating-hour reading to establish the audited baseline and enable PM tracking."
              action={!isDecommissioned ? (
                <button className="btn btn-primary btn-sm" onClick={() => { setCorrectingReading(null); setShowMeterModal(true); }}>
                  <Gauge size={14} /> Log Opening Reading
                </button>
              ) : undefined}
            />
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Timestamp</th>
                    <th style={{ textAlign: 'right' }}>Raw Gauge</th>
                    <th style={{ textAlign: 'right' }}>Offset</th>
                    <th style={{ textAlign: 'right' }}>Cumulative</th>
                    <th style={{ textAlign: 'right' }}>Delta</th>
                    <th>Source &amp; Audit Flags</th>
                    <th>Recorded By</th>
                    {isPrivileged && <th style={{ textAlign: 'right' }}>Action</th>}
                  </tr>
                </thead>
                <tbody>
                  {dossier.recentMeterReadings.map((r: any) => (
                    <tr key={r.id} style={{ opacity: r.isSuperseded ? 0.55 : 1 }}>
                      <td data-label="Timestamp" style={{ whiteSpace: 'nowrap', fontSize: 12.5 }}>
                        {new Date(r.recordedAt).toLocaleString()}
                      </td>
                      <td data-label="Raw Gauge" style={{ textAlign: 'right', fontWeight: 500 }}>{r.rawMeterReading}</td>
                      <td data-label="Offset" style={{ textAlign: 'right', color: r.appliedMeterOffsetHours !== 0 ? 'var(--accent-indigo)' : 'var(--text-muted)' }}>
                        {r.appliedMeterOffsetHours > 0 ? `+${r.appliedMeterOffsetHours}` : r.appliedMeterOffsetHours}
                      </td>
                      <td data-label="Cumulative" style={{ textAlign: 'right', fontWeight: 700, textDecoration: r.isSuperseded ? 'line-through' : 'none' }}>
                        {r.cumulativeEquipmentHours}
                      </td>
                      <td data-label="Delta" style={{ textAlign: 'right', fontWeight: 600, color: r.deltaHours > 0 ? 'var(--accent-emerald)' : 'var(--text-muted)' }}>
                        {r.deltaHours >= 0 ? `+${r.deltaHours}` : r.deltaHours}
                      </td>
                      <td data-label="Source">
                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 4, alignItems: 'center' }}>
                          <span className="badge badge-muted">{METER_SOURCES[r.source] ?? 'Manual'}</span>
                          {r.isSuperseded && <span className="badge badge-rose">Superseded</span>}
                          {r.isBackdated && !r.correctsReadingId && <span className="badge badge-amber">Backdated</span>}
                          {r.isMeterResetOrRollover && <span className="badge badge-indigo">Gauge Reset/Swap</span>}
                          {r.correctsReadingId && <span className="badge badge-blue">Corrects #{r.correctsReadingId}</span>}
                          {r.jobNumber && (
                            <Link href={`/dashboard/jobs/${r.jobCardId}`} className="badge badge-teal" style={{ textDecoration: 'none' }}>
                              Job #{r.jobNumber}
                            </Link>
                          )}
                        </div>
                        {(r.overrideReason || r.notes) && (
                          <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)', marginTop: 3 }}>
                            {r.overrideReason ? `Reason: ${r.overrideReason}` : r.notes}
                          </div>
                        )}
                      </td>
                      <td data-label="Recorded By" style={{ fontSize: 12.5 }}>{r.recordedByName}</td>
                      {isPrivileged && (
                        <td data-label="Action" style={{ textAlign: 'right' }}>
                          {!r.isSuperseded && !isDecommissioned && (
                            <button
                              className="btn btn-ghost btn-sm"
                              onClick={() => { setCorrectingReading(r); setShowMeterModal(true); }}
                            >
                              Correct
                            </button>
                          )}
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </ResponsiveTable>
          )}
        </div>
      )}

      {/* ═══ TAB 5: REPAIR & DOWNTIME HISTORY ═══ */}
      {activeTab === 'history' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <div>
                <div className="section-title">Job Card &amp; Repair History</div>
                <div className="section-sub">Elapsed repair clock (MTTR) shown separately from logged technician labour hours.</div>
              </div>
              {canPlan && !isDecommissioned && (
                <button className="btn btn-primary btn-sm" onClick={() => setShowNewJobModal(true)}>
                  <Plus size={14} /> New Job Card
                </button>
              )}
            </div>
            {!(dossier.recentJobCards?.length) ? (
              <EmptyState icon={<Wrench size={20} />} title="No repair history" description="All job cards linked to this equipment will appear here." />
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Job #</th>
                      <th>Description</th>
                      <th>Type &amp; Category</th>
                      <th>Status</th>
                      <th>Technician</th>
                      <th style={{ textAlign: 'right' }}>Elapsed Clock</th>
                      <th style={{ textAlign: 'right' }}>Labour Hrs</th>
                      <th style={{ textAlign: 'right' }}>Total Cost</th>
                    </tr>
                  </thead>
                  <tbody>
                    {dossier.recentJobCards.map((j: any) => {
                      const jst = JOB_STATUS_BADGE[j.status] ?? { label: 'Unknown', badge: 'badge-muted' };
                      const catMeta = JOB_TYPE_CATEGORIES.find(c => c.value === j.jobTypeCategory);
                      return (
                        <tr key={j.id} style={{ cursor: 'pointer' }} onClick={() => router.push(`/dashboard/jobs/${j.id}`)}>
                          <td className="mono">#{j.jobNumber}</td>
                          <td style={{ fontWeight: 500, maxWidth: 280 }}>{j.description}</td>
                          <td>
                            <div style={{ fontSize: 13 }}>{j.jobTypeName || '—'}</div>
                            {catMeta && <span className={`badge ${catMeta.badge}`} style={{ fontSize: 10, marginTop: 2 }}>{catMeta.label}</span>}
                          </td>
                          <td><span className={`badge ${jst.badge}`}>{jst.label}</span></td>
                          <td>{j.assignedTechnicianName || 'Unassigned'}</td>
                          <td style={{ textAlign: 'right' }}>{j.elapsedRepairHours != null ? `${j.elapsedRepairHours} h` : '—'}</td>
                          <td style={{ textAlign: 'right' }}>{j.loggedLabourHours > 0 ? `${j.loggedLabourHours} h` : '—'}</td>
                          <td style={{ textAlign: 'right', fontWeight: 600 }}>{j.totalCost > 0 ? formatMoney(j.totalCost) : '—'}</td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </ResponsiveTable>
            )}
          </div>

          {/* Downtime Entries */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)' }}>
              <div className="section-title">Task-Scoped Downtime Log</div>
              <div className="section-sub">Downtime events logged against tasks on this equipment&apos;s job cards.</div>
            </div>
            {!(dossier.recentDowntimeEntries?.length) ? (
              <EmptyState icon={<Clock size={20} />} title="No downtime entries logged" description="Downtime pauses recorded during task execution will appear here." />
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr><th>Job #</th><th>Task</th><th>Category</th><th>Started</th><th>Ended</th><th style={{ textAlign: 'right' }}>Duration</th><th>Notes</th></tr>
                  </thead>
                  <tbody>
                    {dossier.recentDowntimeEntries.map((d: any) => (
                      <tr key={d.id}>
                        <td className="mono">#{d.jobNumber || d.jobCardId}</td>
                        <td>{d.taskName || '—'}</td>
                        <td><span className="badge badge-amber">{d.categoryName}</span></td>
                        <td style={{ fontSize: 12.5 }}>{new Date(d.startTime).toLocaleString()}</td>
                        <td style={{ fontSize: 12.5 }}>{d.endTime ? new Date(d.endTime).toLocaleString() : <span className="badge badge-rose">Active</span>}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{(d.durationMinutes / 60).toFixed(1)} h</td>
                        <td style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{d.notes || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </ResponsiveTable>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
