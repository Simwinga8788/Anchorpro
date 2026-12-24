'use client';

import { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import {
  ShieldCheck, ShieldAlert, Wrench, Users, Package, ClipboardCheck,
  CheckCircle2, AlertTriangle, Clock, Plus, Trash2, Edit3, RotateCcw,
  Lock, Unlock, Award, FileCheck, Truck, Warehouse, X, Layers, GitBranch
} from 'lucide-react';
import { workshopApi } from '@/lib/api';
import { parseApiError } from '@/lib/equipmentMeta';
import { useAuth } from '@/lib/AuthContext';
import { useDictionary } from '@/lib/DictionaryContext';
import { useToast } from '@/components/ui/ToastProvider';

export const PRODUCTION_STAGES: Record<number, { label: string; badge: string }> = {
  0: { label: 'Intake',                     badge: 'badge-muted' },
  1: { label: 'Awaiting Approval',          badge: 'badge-amber' },
  2: { label: 'Awaiting Materials',         badge: 'badge-rose' },
  3: { label: 'Ready for Production',       badge: 'badge-blue' },
  4: { label: 'In Execution',               badge: 'badge-blue' },
  5: { label: 'Awaiting QC Inspection',     badge: 'badge-amber' },
  6: { label: 'Rework Required',            badge: 'badge-rose' },
  7: { label: 'Quality Approved',           badge: 'badge-green' },
  8: { label: 'Ready for Release',          badge: 'badge-green' },
  9: { label: 'Released',                   badge: 'badge-green' },
};

export const MATERIAL_READINESS_BADGES: Record<number, { label: string; badge: string }> = {
  0: { label: 'No Parts Required',      badge: 'badge-muted' },
  1: { label: 'Fully Ready',            badge: 'badge-green' },
  2: { label: 'Partially Ready',        badge: 'badge-amber' },
  3: { label: 'Awaiting Materials',     badge: 'badge-rose' },
  4: { label: 'Blocked by Procurement', badge: 'badge-rose' },
};

const TASK_STATUS_MAP: Record<number, { label: string; badge: string }> = {
  0: { label: 'Pending',     badge: 'badge-muted' },
  1: { label: 'Ready',       badge: 'badge-blue' },
  2: { label: 'In Progress', badge: 'badge-blue' },
  3: { label: 'Blocked',     badge: 'badge-rose' },
  4: { label: 'Completed',   badge: 'badge-green' },
};

const QC_RESULT_MAP: Record<number, { label: string; badge: string }> = {
  0: { label: 'Pending',                   badge: 'badge-muted' },
  1: { label: 'Passed',                    badge: 'badge-green' },
  2: { label: 'Failed — Rework Required',  badge: 'badge-rose' },
  3: { label: 'Conditional Pass',          badge: 'badge-amber' },
};

const DEFAULT_QC_CHECKLIST = [
  { item: 'Fasteners torqued & structural integrity verified', passed: true, notes: '' },
  { item: 'Fluid levels, pressures & leak inspection passed', passed: true, notes: '' },
  { item: 'Operational load / functional bench test completed', passed: true, notes: '' },
  { item: 'Safety guards, covers & warning decals restored', passed: true, notes: '' },
  { item: 'Equipment cleaned & workshop bay housekeeping clear', passed: true, notes: '' },
];

interface Props {
  job: any;
  technicians: any[];
  onRefreshJob: () => Promise<void>;
}

export default function JobExecutionPanel({ job, technicians, onRefreshJob }: Props) {
  const { hasRole } = useAuth();
  const { currency, formatMoney } = useDictionary();
  const toast = useToast();

  const canPlanOrSupervise = hasRole('Admin', 'Supervisor', 'Planner');
  const canSupervise = hasRole('Admin', 'Supervisor');
  const canClearCommercial = hasRole('Admin', 'Supervisor', 'Finance');
  const canManageParts = hasRole('Admin', 'Supervisor', 'Planner', 'Storeman');

  const [exec, setExec] = useState<any>(null);
  const [bays, setBays] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [activeTab, setActiveTab] = useState<'intake' | 'crew' | 'materials' | 'qc'>('intake');
  const [busy, setBusy] = useState(false);

  // Intake edit state
  const [editingIntake, setEditingIntake] = useState(false);
  const [intakeForm, setIntakeForm] = useState({
    reportedFault: '',
    initialInspectionNotes: '',
    diagnosis: '',
    repairScope: '',
    supervisorId: '',
    requiredCompletionDate: '',
    workshopBayId: '',
    requiresSafetyPermit: false,
    productionStage: 0,
  });

  // Crew assignment form
  const [crewForm, setCrewForm] = useState({ technicianId: '', roleOnJob: 'Technician', allocatedHours: '4' });

  // WBS edit modal
  const [editingTask, setEditingTask] = useState<any>(null);
  const [wbsForm, setWbsForm] = useState({
    assignedTechnicianId: '',
    requiredSkill: '',
    dependsOnTaskId: '',
    plannedStartDate: '',
    plannedEndDate: '',
    estimatedDurationMinutes: '30',
    actualDurationMinutes: '',
    taskStatus: 0,
    delayReason: '',
    completionNotes: '',
  });

  // Return part inline modal
  const [returnTarget, setReturnTarget] = useState<any>(null);
  const [returnQty, setReturnQty] = useState('1');

  // QC Inspection modal
  const [showQcModal, setShowQcModal] = useState(false);
  const [qcForm, setQcForm] = useState({
    result: 1,
    defectsSummary: '',
    testResultsNotes: '',
    signOffNow: false,
    checklistItems: DEFAULT_QC_CHECKLIST.map(c => ({ ...c })),
  });

  // Rework modal
  const [showReworkModal, setShowReworkModal] = useState(false);
  const [reworkForm, setReworkForm] = useState({
    description: '',
    rootCause: '',
    assignedTechnicianId: '',
    additionalHours: '0',
    additionalCost: '0',
  });

  // Equipment Release form
  const [showReleaseModal, setShowReleaseModal] = useState(false);
  const [releaseForm, setReleaseForm] = useState({
    receivedByCustomerName: '',
    customerIdNumber: '',
    releaseMeterReading: '',
    releaseNotes: '',
  });

  const loadExecution = useCallback(async () => {
    try {
      const [overview, bayList] = await Promise.all([
        workshopApi.getJobExecution(job.id),
        workshopApi.getBays().catch(() => []),
      ]);
      setExec(overview);
      setBays(bayList || []);
      if (overview && !editingIntake) {
        setIntakeForm({
          reportedFault: overview.reportedFault || '',
          initialInspectionNotes: overview.initialInspectionNotes || '',
          diagnosis: overview.diagnosis || '',
          repairScope: overview.repairScope || '',
          supervisorId: overview.supervisorId || '',
          requiredCompletionDate: overview.requiredCompletionDate ? overview.requiredCompletionDate.slice(0, 10) : '',
          workshopBayId: overview.workshopBayId ? String(overview.workshopBayId) : '',
          requiresSafetyPermit: !!overview.requiresSafetyPermit,
          productionStage: overview.productionStage ?? 0,
        });
      }
    } catch (err) {
      console.error('Failed to load workshop execution overview', err);
    } finally {
      setLoading(false);
    }
  }, [job.id, editingIntake]);

  useEffect(() => {
    loadExecution();
  }, [loadExecution, job.status, job.jobTasks?.length, job.jobCardParts?.length]);

  const refreshAll = async () => {
    await Promise.all([loadExecution(), onRefreshJob()]);
  };

  // ── Handlers ───────────────────────────────────────────────────────────────

  const handleSeedBays = async () => {
    setBusy(true);
    try {
      const seeded = await workshopApi.seedStandardBays();
      setBays(seeded || []);
      toast.success(`Seeded ${(seeded || []).length} standard workshop bays.`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleSaveIntake = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      await workshopApi.updateJobIntake(job.id, {
        reportedFault: intakeForm.reportedFault || null,
        initialInspectionNotes: intakeForm.initialInspectionNotes || null,
        diagnosis: intakeForm.diagnosis || null,
        repairScope: intakeForm.repairScope || null,
        supervisorId: intakeForm.supervisorId || null,
        requiredCompletionDate: intakeForm.requiredCompletionDate ? `${intakeForm.requiredCompletionDate}T17:00:00Z` : null,
        workshopBayId: intakeForm.workshopBayId ? parseInt(intakeForm.workshopBayId) : null,
        requiresSafetyPermit: intakeForm.requiresSafetyPermit,
        productionStage: Number(intakeForm.productionStage),
      });
      setEditingIntake(false);
      await refreshAll();
      toast.success('Workshop intake, scope & bay details updated.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleAddCrew = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!crewForm.technicianId) return;
    setBusy(true);
    try {
      await workshopApi.assignCrew(job.id, {
        technicianId: crewForm.technicianId,
        roleOnJob: crewForm.roleOnJob || 'Technician',
        allocatedHours: parseFloat(crewForm.allocatedHours) || 0,
      });
      setCrewForm({ technicianId: '', roleOnJob: 'Technician', allocatedHours: '4' });
      await refreshAll();
      toast.success('Crew member assigned to job.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleRemoveCrew = async (crewEntryId: number) => {
    setBusy(true);
    try {
      await workshopApi.removeCrew(job.id, crewEntryId);
      await refreshAll();
      toast.success('Crew member removed.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const openWbsModal = (t: any) => {
    setEditingTask(t);
    setWbsForm({
      assignedTechnicianId: t.assignedTechnicianId || '',
      requiredSkill: t.requiredSkill || '',
      dependsOnTaskId: t.dependsOnTaskId ? String(t.dependsOnTaskId) : '',
      plannedStartDate: t.plannedStartDate ? t.plannedStartDate.slice(0, 16) : '',
      plannedEndDate: t.plannedEndDate ? t.plannedEndDate.slice(0, 16) : '',
      estimatedDurationMinutes: String(t.estimatedDurationMinutes ?? 30),
      actualDurationMinutes: t.actualDurationMinutes != null ? String(t.actualDurationMinutes) : '',
      taskStatus: t.taskStatus ?? (t.isCompleted ? 4 : 0),
      delayReason: t.delayReason || '',
      completionNotes: t.completionNotes || '',
    });
  };

  const handleSaveWbs = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingTask) return;
    setBusy(true);
    try {
      await workshopApi.updateTaskWbs(editingTask.id, {
        assignedTechnicianId: wbsForm.assignedTechnicianId || null,
        requiredSkill: wbsForm.requiredSkill || null,
        dependsOnTaskId: wbsForm.dependsOnTaskId ? parseInt(wbsForm.dependsOnTaskId) : null,
        plannedStartDate: wbsForm.plannedStartDate ? new Date(wbsForm.plannedStartDate).toISOString() : null,
        plannedEndDate: wbsForm.plannedEndDate ? new Date(wbsForm.plannedEndDate).toISOString() : null,
        estimatedDurationMinutes: parseInt(wbsForm.estimatedDurationMinutes) || 0,
        actualDurationMinutes: wbsForm.actualDurationMinutes !== '' ? parseInt(wbsForm.actualDurationMinutes) : null,
        taskStatus: Number(wbsForm.taskStatus),
        delayReason: wbsForm.delayReason || null,
        completionNotes: wbsForm.completionNotes || null,
      });
      setEditingTask(null);
      await refreshAll();
      toast.success('WBS activity updated.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleReservePart = async (jobCardPartId: number) => {
    setBusy(true);
    try {
      await workshopApi.reservePart(jobCardPartId);
      await refreshAll();
      toast.success('Inventory stock reserved for this job.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleReleaseReservation = async (jobCardPartId: number) => {
    setBusy(true);
    try {
      await workshopApi.releaseReservation(jobCardPartId);
      await refreshAll();
      toast.success('Stock reservation released back to available stock.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleReturnPart = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!returnTarget) return;
    setBusy(true);
    try {
      await workshopApi.returnPart(returnTarget.jobCardPartId, parseInt(returnQty) || 1);
      setReturnTarget(null);
      setReturnQty('1');
      await refreshAll();
      toast.success('Unused parts returned to inventory and job cost adjusted.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleRecordQc = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      await workshopApi.recordQcInspection(job.id, {
        result: Number(qcForm.result),
        defectsSummary: qcForm.defectsSummary || null,
        testResultsNotes: qcForm.testResultsNotes || null,
        signOffNow: qcForm.signOffNow && canSupervise,
        checklistItems: qcForm.checklistItems,
      });
      setShowQcModal(false);
      setQcForm({
        result: 1,
        defectsSummary: '',
        testResultsNotes: '',
        signOffNow: false,
        checklistItems: DEFAULT_QC_CHECKLIST.map(c => ({ ...c })),
      });
      await refreshAll();
      toast.success('Quality control inspection recorded.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleSignOffQc = async (inspectionId: number) => {
    setBusy(true);
    try {
      await workshopApi.signOffQcInspection(inspectionId);
      await refreshAll();
      toast.success('Supervisor quality sign-off recorded.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleCreateRework = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!reworkForm.description.trim()) return;
    setBusy(true);
    try {
      await workshopApi.createRework(job.id, {
        description: reworkForm.description.trim(),
        rootCause: reworkForm.rootCause || null,
        assignedTechnicianId: reworkForm.assignedTechnicianId || null,
        additionalHours: parseFloat(reworkForm.additionalHours) || 0,
        additionalCost: parseFloat(reworkForm.additionalCost) || 0,
      });
      setShowReworkModal(false);
      setReworkForm({ description: '', rootCause: '', assignedTechnicianId: '', additionalHours: '0', additionalCost: '0' });
      await refreshAll();
      toast.success('Rework record logged — job held from release until resolved.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleResolveRework = async (reworkId: number) => {
    setBusy(true);
    try {
      await workshopApi.resolveRework(reworkId, {});
      await refreshAll();
      toast.success('Rework marked resolved.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleClearCommercial = async (status: number) => {
    setBusy(true);
    try {
      await workshopApi.clearCommercial(job.id, { status });
      await refreshAll();
      toast.success(status === 2 ? 'Commercial clearance approved.' : 'Commercial clearance waived.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleReleaseEquipment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!releaseForm.receivedByCustomerName.trim()) return;
    setBusy(true);
    try {
      const res = await workshopApi.releaseEquipment(job.id, {
        receivedByCustomerName: releaseForm.receivedByCustomerName.trim(),
        customerIdNumber: releaseForm.customerIdNumber || null,
        releaseMeterReading: releaseForm.releaseMeterReading !== '' ? parseFloat(releaseForm.releaseMeterReading) : null,
        releaseNotes: releaseForm.releaseNotes || null,
      });
      setShowReleaseModal(false);
      await refreshAll();
      toast.success(`Equipment released — Gate Pass ${res?.gatePassNumber || ''} issued.`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  if (loading || !exec) {
    return (
      <div className="card-elevated" style={{ padding: 18 }}>
        <div className="loading-skeleton" style={{ height: 48, borderRadius: 8 }} />
      </div>
    );
  }

  const stageInfo = PRODUCTION_STAGES[exec.productionStage] ?? PRODUCTION_STAGES[0];
  const matInfo = MATERIAL_READINESS_BADGES[exec.materialReadiness?.status ?? 0] ?? MATERIAL_READINESS_BADGES[0];
  const gate = exec.safetyGate || {};
  const rel = exec.release || {};
  const wbs = exec.wbsSummary || {};
  const tasksById = new Map<number, any>((job.jobTasks || []).map((t: any) => [t.id, t]));

  const releaseStagesDone = [
    rel.stage1WorkCompleted,
    rel.stage2QualityApproved,
    rel.stage3CommercialCleared,
    rel.stage4EquipmentReleased,
  ].filter(Boolean).length;

  return (
    <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
      {/* ── Operational Telemetry Strip ── */}
      <div style={{
        display: 'grid',
        gridTemplateColumns: 'repeat(auto-fit, minmax(175px, 1fr))',
        gap: 1,
        background: 'var(--border-subtle)',
        borderBottom: '1px solid var(--border-subtle)',
      }}>
        <div style={{ background: 'var(--bg-elevated)', padding: '12px 16px' }}>
          <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.04em' }}>Production Stage</div>
          <div style={{ marginTop: 6 }}>
            <span className={`badge ${stageInfo.badge}`}>{stageInfo.label}</span>
          </div>
        </div>
        <div style={{ background: 'var(--bg-elevated)', padding: '12px 16px' }}>
          <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.04em' }}>Workshop Bay</div>
          <div style={{ marginTop: 6, fontSize: 13, fontWeight: 600, color: exec.workshopBayCode ? 'var(--text-primary)' : 'var(--text-muted)', display: 'flex', alignItems: 'center', gap: 6 }}>
            <Warehouse size={13} style={{ color: 'var(--accent-blue)' }} />
            {exec.workshopBayCode ? `${exec.workshopBayCode} · ${exec.workshopBayName}` : 'Unassigned Bay'}
          </div>
        </div>
        <div style={{ background: 'var(--bg-elevated)', padding: '12px 16px' }}>
          <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.04em' }}>Material Readiness</div>
          <div style={{ marginTop: 6 }}>
            <span className={`badge ${matInfo.badge}`}>{exec.materialReadiness?.statusLabel || matInfo.label}</span>
          </div>
        </div>
        <div style={{ background: 'var(--bg-elevated)', padding: '12px 16px' }}>
          <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.04em' }}>Safety & LOTO Gate</div>
          <div style={{ marginTop: 6 }}>
            {!gate.isRequired ? (
              <span className="badge badge-muted">Standard Risk</span>
            ) : gate.canStartWork ? (
              <span className="badge badge-green"><ShieldCheck size={11} /> PTW Active & Verified</span>
            ) : (
              <span className="badge badge-rose"><ShieldAlert size={11} /> Blocked — PTW Required</span>
            )}
          </div>
        </div>
        <div style={{ background: 'var(--bg-elevated)', padding: '12px 16px' }}>
          <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.04em' }}>4-Stage Release</div>
          <div style={{ marginTop: 6, display: 'flex', alignItems: 'center', gap: 6 }}>
            {rel.gatePassNumber ? (
              <span className="badge badge-green mono">{rel.gatePassNumber}</span>
            ) : (
              <span className="badge badge-blue" style={{ fontVariantNumeric: 'tabular-nums' }}>Stage {releaseStagesDone} / 4</span>
            )}
          </div>
        </div>
      </div>

      {/* ── Workspace Tabs ── */}
      <div style={{
        display: 'flex',
        gap: 4,
        padding: '10px 16px 0',
        borderBottom: '1px solid var(--border-subtle)',
        background: 'var(--bg-primary)',
        flexWrap: 'wrap',
      }}>
        {[
          { id: 'intake',    label: 'Intake, Diagnosis & Bay', icon: <Wrench size={13} /> },
          { id: 'crew',      label: `Crew (${exec.crew?.length || 0}) & WBS`, icon: <Users size={13} /> },
          { id: 'materials', label: `Material Readiness (${exec.materialReadiness?.totalLines || 0})`, icon: <Package size={13} /> },
          { id: 'qc',        label: `QC, Rework & Release (${releaseStagesDone}/4)`, icon: <ClipboardCheck size={13} /> },
        ].map(tab => {
          const active = activeTab === tab.id;
          return (
            <button
              key={tab.id}
              type="button"
              onClick={() => setActiveTab(tab.id as any)}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 6,
                padding: '9px 14px',
                fontSize: 12.5,
                fontWeight: active ? 600 : 500,
                color: active ? 'var(--accent-blue)' : 'var(--text-secondary)',
                background: active ? 'var(--bg-elevated)' : 'transparent',
                border: '1px solid ' + (active ? 'var(--border-subtle)' : 'transparent'),
                borderBottom: active ? '2px solid var(--accent-blue)' : '1px solid transparent',
                borderRadius: '6px 6px 0 0',
                cursor: 'pointer',
                marginBottom: -1,
              }}
            >
              {tab.icon} {tab.label}
            </button>
          );
        })}
      </div>

      {/* ── Tab Body ── */}
      <div style={{ padding: 18 }}>
        {/* TAB 1: INTAKE, DIAGNOSIS, BAY & SAFETY GATE */}
        {activeTab === 'intake' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
              <div>
                <h3 className="card-title" style={{ fontSize: 14 }}>Workshop Intake, Technical Diagnosis & Safety Readiness</h3>
                <p style={{ fontSize: 12, color: 'var(--text-tertiary)', marginTop: 2 }}>
                  Capture reported faults, diagnosis, repair scope, bay allocation, and safety permit gates.
                </p>
              </div>
              <div style={{ display: 'flex', gap: 8 }}>
                {bays.length === 0 && canPlanOrSupervise && (
                  <button type="button" className="btn btn-secondary btn-sm" onClick={handleSeedBays} disabled={busy}>
                    <Warehouse size={13} /> Seed Standard Bays
                  </button>
                )}
                {canPlanOrSupervise && !editingIntake && job.status !== 4 && (
                  <button type="button" className="btn btn-primary btn-sm" onClick={() => setEditingIntake(true)}>
                    <Edit3 size={13} /> Edit Intake & Bay
                  </button>
                )}
              </div>
            </div>

            {editingIntake ? (
              <form onSubmit={handleSaveIntake} style={{ display: 'flex', flexDirection: 'column', gap: 14, background: 'var(--bg-primary)', padding: 16, borderRadius: 8, border: '1px solid var(--border-default)' }}>
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12 }}>
                  <div className="form-field">
                    <label className="form-label">Workshop Bay</label>
                    <select className="form-select" value={intakeForm.workshopBayId} onChange={e => setIntakeForm(f => ({ ...f, workshopBayId: e.target.value }))}>
                      <option value="">Unassigned</option>
                      {bays.map(b => (
                        <option key={b.id} value={b.id}>{b.code} — {b.name} ({b.bayType})</option>
                      ))}
                    </select>
                  </div>
                  <div className="form-field">
                    <label className="form-label">Assigned Supervisor</label>
                    <select className="form-select" value={intakeForm.supervisorId} onChange={e => setIntakeForm(f => ({ ...f, supervisorId: e.target.value }))}>
                      <option value="">Select supervisor...</option>
                      {technicians.map(t => (
                        <option key={t.id} value={t.id}>
                          {[t.firstName, t.lastName].filter(Boolean).join(' ') || t.userName}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div className="form-field">
                    <label className="form-label">Required Completion Date</label>
                    <input type="date" className="form-input" value={intakeForm.requiredCompletionDate} onChange={e => setIntakeForm(f => ({ ...f, requiredCompletionDate: e.target.value }))} />
                  </div>
                  <div className="form-field">
                    <label className="form-label">Production Stage</label>
                    <select className="form-select" value={intakeForm.productionStage} onChange={e => setIntakeForm(f => ({ ...f, productionStage: parseInt(e.target.value) }))}>
                      {Object.entries(PRODUCTION_STAGES).map(([k, v]) => (
                        <option key={k} value={k}>{v.label}</option>
                      ))}
                    </select>
                  </div>
                </div>

                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 12 }}>
                  <div className="form-field">
                    <label className="form-label">Reported Fault / Customer Symptom</label>
                    <textarea className="form-input" rows={2} value={intakeForm.reportedFault} onChange={e => setIntakeForm(f => ({ ...f, reportedFault: e.target.value }))} placeholder="e.g. Hydraulic boom cylinder drifting under load..." />
                  </div>
                  <div className="form-field">
                    <label className="form-label">Initial Inspection Findings</label>
                    <textarea className="form-input" rows={2} value={intakeForm.initialInspectionNotes} onChange={e => setIntakeForm(f => ({ ...f, initialInspectionNotes: e.target.value }))} placeholder="e.g. Rod seal weeping, 185 bar pressure drop..." />
                  </div>
                  <div className="form-field">
                    <label className="form-label">Technical Diagnosis</label>
                    <textarea className="form-input" rows={2} value={intakeForm.diagnosis} onChange={e => setIntakeForm(f => ({ ...f, diagnosis: e.target.value }))} placeholder="Root cause diagnosis..." />
                  </div>
                  <div className="form-field">
                    <label className="form-label">Approved Repair Scope</label>
                    <textarea className="form-input" rows={2} value={intakeForm.repairScope} onChange={e => setIntakeForm(f => ({ ...f, repairScope: e.target.value }))} placeholder="Detailed scope of overhaul/repair..." />
                  </div>
                </div>

                <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, fontWeight: 500, color: 'var(--text-primary)', cursor: 'pointer' }}>
                  <input
                    type="checkbox"
                    checked={intakeForm.requiresSafetyPermit}
                    onChange={e => setIntakeForm(f => ({ ...f, requiresSafetyPermit: e.target.checked }))}
                    style={{ width: 16, height: 16, accentColor: 'var(--accent-blue)' }}
                  />
                  Require active Permit-to-Work (PTW) & LOTO verification before job execution can start
                </label>

                <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                  <button type="button" className="btn btn-secondary btn-sm" onClick={() => setEditingIntake(false)} disabled={busy}>Cancel</button>
                  <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>{busy ? 'Saving...' : 'Save Intake & Scope'}</button>
                </div>
              </form>
            ) : (
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 12 }}>
                {[
                  { label: 'Reported Fault', value: exec.reportedFault },
                  { label: 'Initial Inspection', value: exec.initialInspectionNotes },
                  { label: 'Technical Diagnosis', value: exec.diagnosis },
                  { label: 'Repair Scope', value: exec.repairScope },
                ].map(item => (
                  <div key={item.label} style={{ background: 'var(--bg-primary)', border: '1px solid var(--border-subtle)', borderRadius: 8, padding: 12 }}>
                    <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: '0.03em', marginBottom: 6 }}>{item.label}</div>
                    <div style={{ fontSize: 13, color: item.value ? 'var(--text-primary)' : 'var(--text-muted)', fontStyle: item.value ? 'normal' : 'italic', whiteSpace: 'pre-line', lineHeight: 1.5 }}>
                      {item.value || 'Not yet recorded'}
                    </div>
                  </div>
                ))}
              </div>
            )}

            {/* Safety Gate Banner */}
            {gate.isRequired && (
              <div style={{
                padding: '12px 14px',
                borderRadius: 8,
                border: `1px solid ${gate.canStartWork ? 'var(--accent-emerald)' : 'var(--accent-rose)'}`,
                background: gate.canStartWork ? 'rgba(16,185,129,0.06)' : 'rgba(239,68,68,0.06)',
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
                flexWrap: 'wrap',
                gap: 12,
              }}>
                <div style={{ display: 'flex', alignItems: 'flex-start', gap: 10 }}>
                  {gate.canStartWork ? <ShieldCheck size={18} style={{ color: 'var(--accent-emerald)', marginTop: 1 }} /> : <ShieldAlert size={18} style={{ color: 'var(--accent-rose)', marginTop: 1 }} />}
                  <div>
                    <div style={{ fontSize: 13, fontWeight: 700, color: 'var(--text-primary)' }}>
                      {gate.canStartWork ? 'Safety & LOTO Pre-Start Gate Cleared' : 'Safety & LOTO Pre-Start Gate Active — Execution Blocked'}
                    </div>
                    <div style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 2 }}>
                      {gate.canStartWork
                        ? `Active Permit #${gate.permitId} verified (Isolation, LOTO, Area Secure, PPE & Toolbox Talk complete).`
                        : gate.blockingReason || 'An active Permit-to-Work with LOTO & pre-start checks is required before starting work.'}
                    </div>
                  </div>
                </div>
                <Link href="/dashboard/safety" className="btn btn-secondary btn-sm">
                  Manage Permits (PTW)
                </Link>
              </div>
            )}
          </div>
        )}

        {/* TAB 2: MULTI-TECHNICIAN CREW & WBS TASK CONTROLS */}
        {activeTab === 'crew' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
            {/* Multi-Tech Crew Roster */}
            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
                <h4 style={{ fontSize: 13.5, fontWeight: 700, color: 'var(--text-primary)' }}>Assigned Workshop Crew</h4>
                <span style={{ fontSize: 12, color: 'var(--text-tertiary)', fontVariantNumeric: 'tabular-nums' }}>
                  Total Allocated: {(exec.crew || []).reduce((s: number, c: any) => s + (c.allocatedHours || 0), 0).toFixed(1)} hrs
                </span>
              </div>

              {canPlanOrSupervise && job.status !== 3 && job.status !== 4 && (
                <form onSubmit={handleAddCrew} style={{ display: 'flex', gap: 8, flexWrap: 'wrap', marginBottom: 12, alignItems: 'flex-end', background: 'var(--bg-primary)', padding: 12, borderRadius: 8, border: '1px solid var(--border-subtle)' }}>
                  <div className="form-field" style={{ flex: 2, minWidth: 180 }}>
                    <label className="form-label">Technician</label>
                    <select className="form-select" required value={crewForm.technicianId} onChange={e => setCrewForm(f => ({ ...f, technicianId: e.target.value }))}>
                      <option value="">Select technician...</option>
                      {technicians.map(t => (
                        <option key={t.id} value={t.id}>
                          {[t.firstName, t.lastName].filter(Boolean).join(' ') || t.userName}
                        </option>
                      ))}
                    </select>
                  </div>
                  <div className="form-field" style={{ flex: 1, minWidth: 140 }}>
                    <label className="form-label">Role on Job</label>
                    <select className="form-select" value={crewForm.roleOnJob} onChange={e => setCrewForm(f => ({ ...f, roleOnJob: e.target.value }))}>
                      <option value="Lead">Lead Technician</option>
                      <option value="Technician">Technician</option>
                      <option value="Hydraulics Specialist">Hydraulics Specialist</option>
                      <option value="Auto Electrician">Auto Electrician</option>
                      <option value="Welder / Fabricator">Welder / Fabricator</option>
                      <option value="Assistant">Assistant</option>
                    </select>
                  </div>
                  <div className="form-field" style={{ width: 110 }}>
                    <label className="form-label">Alloc. Hrs</label>
                    <input type="number" step="0.5" min="0" className="form-input" value={crewForm.allocatedHours} onChange={e => setCrewForm(f => ({ ...f, allocatedHours: e.target.value }))} />
                  </div>
                  <button type="submit" className="btn btn-primary btn-sm" disabled={busy || !crewForm.technicianId}>
                    <Plus size={13} /> Assign
                  </button>
                </form>
              )}

              {(exec.crew || []).length === 0 ? (
                <div style={{ fontSize: 12.5, color: 'var(--text-muted)', padding: '10px 0' }}>
                  No additional crew assigned yet (lead technician is shown in Properties).
                </div>
              ) : (
                <div style={{ overflowX: 'auto' }}>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Technician</th>
                      <th>Role on Job</th>
                      <th style={{ textAlign: 'right' }}>Allocated Hours</th>
                      <th style={{ textAlign: 'right' }}>Action</th>
                    </tr>
                  </thead>
                  <tbody>
                    {exec.crew.map((c: any) => (
                      <tr key={c.id}>
                        <td style={{ fontWeight: 600 }}>{c.technicianName}</td>
                        <td><span className="badge badge-blue">{c.roleOnJob}</span></td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 600 }}>{c.allocatedHours} hrs</td>
                        <td style={{ textAlign: 'right' }}>
                          {canPlanOrSupervise && job.status !== 3 && job.status !== 4 && (
                            <button type="button" className="btn btn-ghost btn-sm" style={{ color: 'var(--accent-rose)' }} onClick={() => handleRemoveCrew(c.id)} disabled={busy}>
                              <Trash2 size={13} />
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                </div>
              )}
            </div>

            {/* WBS Activity Breakdown */}
            <div style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 16 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10, flexWrap: 'wrap', gap: 8 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <Layers size={15} style={{ color: 'var(--accent-indigo)' }} />
                  <h4 style={{ fontSize: 13.5, fontWeight: 700, color: 'var(--text-primary)' }}>Work Breakdown Structure (WBS) & Dependencies</h4>
                </div>
                <div style={{ display: 'flex', gap: 12, fontSize: 12, color: 'var(--text-secondary)', fontVariantNumeric: 'tabular-nums' }}>
                  <span>Progress: <strong>{wbs.progressPercent ?? 0}%</strong></span>
                  <span>Planned: <strong>{wbs.totalPlannedMinutes ?? 0}m</strong></span>
                  <span>Actual: <strong>{wbs.totalActualMinutes ?? 0}m</strong></span>
                </div>
              </div>

              {(job.jobTasks || []).length === 0 ? (
                <div style={{ fontSize: 12.5, color: 'var(--text-muted)', padding: '10px 0' }}>
                  Add tasks in the Tasks Checklist below to assign technicians, skills, and task dependencies.
                </div>
              ) : (
                <div style={{ overflowX: 'auto' }}>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>#</th>
                      <th>Activity</th>
                      <th>Technician / Skill</th>
                      <th>Predecessor</th>
                      <th>Est / Actual</th>
                      <th>Status</th>
                      <th style={{ textAlign: 'right' }}>WBS</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(job.jobTasks || []).map((t: any, idx: number) => {
                      const dep = t.dependsOnTaskId ? tasksById.get(t.dependsOnTaskId) : null;
                      const ts = TASK_STATUS_MAP[t.taskStatus ?? (t.isCompleted ? 4 : 0)] ?? TASK_STATUS_MAP[0];
                      const techName = t.assignedTechnician
                        ? [t.assignedTechnician.firstName, t.assignedTechnician.lastName].filter(Boolean).join(' ') || t.assignedTechnician.userName
                        : '—';
                      return (
                        <tr key={t.id}>
                          <td className="mono" style={{ color: 'var(--text-muted)' }}>{t.sequence || idx + 1}</td>
                          <td>
                            <div style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{t.name}</div>
                            {t.delayReason && <div style={{ fontSize: 11, color: 'var(--accent-rose)' }}>Delay: {t.delayReason}</div>}
                          </td>
                          <td>
                            <div style={{ fontSize: 12.5 }}>{techName}</div>
                            {t.requiredSkill && <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{t.requiredSkill}</div>}
                          </td>
                          <td>
                            {dep ? (
                              <span style={{ display: 'inline-flex', alignItems: 'center', gap: 4, fontSize: 11.5, color: dep.isCompleted ? 'var(--accent-emerald)' : 'var(--accent-amber)' }}>
                                <GitBranch size={11} /> {dep.name} {dep.isCompleted ? '✓' : '(pending)'}
                              </span>
                            ) : (
                              <span style={{ color: 'var(--text-muted)', fontSize: 12 }}>None</span>
                            )}
                          </td>
                          <td style={{ fontVariantNumeric: 'tabular-nums', fontSize: 12 }}>
                            {t.estimatedDurationMinutes}m / {t.actualDurationMinutes != null ? `${t.actualDurationMinutes}m` : '—'}
                          </td>
                          <td><span className={`badge ${ts.badge}`}>{ts.label}</span></td>
                          <td style={{ textAlign: 'right' }}>
                            {job.status !== 4 && (
                              <button type="button" className="btn btn-secondary btn-sm" style={{ padding: '3px 8px', fontSize: 11 }} onClick={() => openWbsModal(t)}>
                                Configure
                              </button>
                            )}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
                </div>
              )}
            </div>
          </div>
        )}

        {/* TAB 3: MATERIAL READINESS & RESERVATIONS */}
        {activeTab === 'materials' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(130px, 1fr))', gap: 10 }}>
              {[
                { label: 'Total Lines', value: exec.materialReadiness?.totalLines ?? 0, color: 'var(--text-primary)' },
                { label: 'Issued', value: exec.materialReadiness?.issuedLines ?? 0, color: 'var(--accent-emerald)' },
                { label: 'Reserved', value: exec.materialReadiness?.reservedLines ?? 0, color: 'var(--accent-blue)' },
                { label: 'Short / Waiting', value: exec.materialReadiness?.shortLines ?? 0, color: 'var(--accent-rose)' },
                { label: 'Open PRs', value: exec.materialReadiness?.openRequisitionsCount ?? 0, color: 'var(--accent-amber)' },
              ].map(k => (
                <div key={k.label} style={{ background: 'var(--bg-primary)', border: '1px solid var(--border-subtle)', borderRadius: 8, padding: '10px 12px' }}>
                  <div style={{ fontSize: 11, color: 'var(--text-muted)', fontWeight: 600 }}>{k.label}</div>
                  <div style={{ fontSize: 18, fontWeight: 700, color: k.color, fontVariantNumeric: 'tabular-nums', marginTop: 2 }}>{k.value}</div>
                </div>
              ))}
            </div>

            {(exec.materialReadiness?.lines || []).length === 0 ? (
              <div style={{ fontSize: 12.5, color: 'var(--text-muted)', padding: '16px 0', textAlign: 'center' }}>
                No inventory parts attached to this job yet. Add parts in the Components section below to reserve stock.
              </div>
            ) : (
              <div style={{ overflowX: 'auto' }}>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Part</th>
                    <th style={{ textAlign: 'right' }}>Req</th>
                    <th style={{ textAlign: 'right' }}>Reserved</th>
                    <th style={{ textAlign: 'right' }}>Returned</th>
                    <th style={{ textAlign: 'right' }}>Avail Stock</th>
                    <th>Readiness</th>
                    <th style={{ textAlign: 'right' }}>Stock Control</th>
                  </tr>
                </thead>
                <tbody>
                  {exec.materialReadiness.lines.map((line: any) => {
                    const lineBadge =
                      line.lineStatus === 'Issued' ? 'badge-green' :
                      line.lineStatus === 'Reserved' ? 'badge-blue' :
                      line.lineStatus === 'InStock' ? 'badge-amber' : 'badge-rose';
                    return (
                      <tr key={line.jobCardPartId}>
                        <td>
                          <div style={{ fontWeight: 600 }}>{line.partName}</div>
                          <div className="mono" style={{ fontSize: 11, color: 'var(--text-muted)' }}>{line.partNumber}</div>
                        </td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 600 }}>{line.quantityRequired}</td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: 'var(--accent-blue)' }}>{line.quantityReserved}</td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: 'var(--text-muted)' }}>{line.quantityReturned}</td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>{line.stockAvailable} / {line.stockOnHand}</td>
                        <td><span className={`badge ${lineBadge}`}>{line.lineStatus}</span></td>
                        <td style={{ textAlign: 'right' }}>
                          <div style={{ display: 'flex', gap: 6, justifyContent: 'flex-end' }}>
                            {canManageParts && !line.isIssued && line.quantityReserved < line.quantityRequired && (
                              <button type="button" className="btn btn-primary btn-sm" style={{ padding: '3px 8px', fontSize: 11 }} onClick={() => handleReservePart(line.jobCardPartId)} disabled={busy}>
                                <Lock size={11} /> Reserve
                              </button>
                            )}
                            {canManageParts && !line.isIssued && line.quantityReserved > 0 && (
                              <button type="button" className="btn btn-secondary btn-sm" style={{ padding: '3px 8px', fontSize: 11 }} onClick={() => handleReleaseReservation(line.jobCardPartId)} disabled={busy}>
                                <Unlock size={11} /> Release
                              </button>
                            )}
                            {canSupervise && line.isIssued && line.quantityRequired > 0 && (
                              <button type="button" className="btn btn-secondary btn-sm" style={{ padding: '3px 8px', fontSize: 11 }} onClick={() => { setReturnTarget(line); setReturnQty('1'); }} disabled={busy}>
                                <RotateCcw size={11} /> Return
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
              </div>
            )}
          </div>
        )}

        {/* TAB 4: QUALITY CONTROL, REWORK & 4-STAGE RELEASE */}
        {activeTab === 'qc' && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
            {/* 4-Stage Release Stepper */}
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(175px, 1fr))', gap: 10 }}>
              {[
                {
                  step: '1. Work Completion',
                  done: rel.stage1WorkCompleted,
                  detail: rel.workCompletedAt ? `Done ${new Date(rel.workCompletedAt).toLocaleDateString()}` : 'Complete all tasks & close work',
                  icon: <CheckCircle2 size={15} />,
                },
                {
                  step: '2. Quality Approval',
                  done: rel.stage2QualityApproved,
                  detail: rel.stage2QualityApproved
                    ? `Signed off ${rel.qualityApprovedAt ? new Date(rel.qualityApprovedAt).toLocaleDateString() : ''}`
                    : rel.unresolvedReworkCount > 0
                      ? `${rel.unresolvedReworkCount} open rework item(s)`
                      : 'Requires Passed QC + Supervisor Sign-Off',
                  icon: <Award size={15} />,
                },
                {
                  step: '3. Commercial Clearance',
                  done: rel.stage3CommercialCleared,
                  detail: rel.stage3CommercialCleared
                    ? (rel.commercialClearanceStatus === 3 ? 'Waived' : rel.commercialClearanceStatus === 0 ? 'Internal — Not Required' : 'Cleared')
                    : 'Awaiting Finance / Supervisor clearance',
                  icon: <FileCheck size={15} />,
                },
                {
                  step: '4. Equipment Release',
                  done: rel.stage4EquipmentReleased,
                  detail: rel.stage4EquipmentReleased
                    ? `Gate Pass ${rel.gatePassNumber} · ${rel.receivedByCustomerName || ''}`
                    : rel.canReleaseNow ? 'Ready for Gate Pass issuance' : (rel.releaseBlockingReason || 'Pending prior stages'),
                  icon: <Truck size={15} />,
                },
              ].map(st => (
                <div key={st.step} style={{
                  padding: 12,
                  borderRadius: 8,
                  background: st.done ? 'rgba(16,185,129,0.06)' : 'var(--bg-primary)',
                  border: `1px solid ${st.done ? 'var(--accent-emerald)' : 'var(--border-subtle)'}`,
                }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 6, fontSize: 12.5, fontWeight: 700, color: st.done ? 'var(--accent-emerald)' : 'var(--text-primary)' }}>
                    {st.icon} {st.step}
                  </div>
                  <div style={{ fontSize: 11.5, color: 'var(--text-secondary)', marginTop: 4, lineHeight: 1.4 }}>{st.detail}</div>
                </div>
              ))}
            </div>

            {/* Stage Action Bar */}
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, padding: '12px 14px', background: 'var(--bg-primary)', borderRadius: 8, border: '1px solid var(--border-subtle)' }}>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => setShowQcModal(true)} disabled={busy}>
                  <ClipboardCheck size={13} /> Record QC Inspection
                </button>
                {canPlanOrSupervise && (
                  <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShowReworkModal(true)} disabled={busy}>
                    <AlertTriangle size={13} /> Log Rework
                  </button>
                )}
              </div>
              <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
                {canClearCommercial && !rel.stage3CommercialCleared && (
                  <>
                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleClearCommercial(3)} disabled={busy}>
                      Waive Commercial
                    </button>
                    <button type="button" className="btn btn-success btn-sm" onClick={() => handleClearCommercial(2)} disabled={busy}>
                      <FileCheck size={13} /> Approve Commercial Clearance
                    </button>
                  </>
                )}
                {canSupervise && !rel.stage4EquipmentReleased && (
                  <button
                    type="button"
                    className="btn btn-primary btn-sm"
                    disabled={busy || !rel.canReleaseNow}
                    title={rel.releaseBlockingReason || 'Issue Gate Pass & Release Equipment'}
                    onClick={() => setShowReleaseModal(true)}
                  >
                    <Truck size={13} /> Issue Gate Pass & Release
                  </button>
                )}
              </div>
            </div>

            {/* QC Inspections List */}
            <div>
              <h4 style={{ fontSize: 13, fontWeight: 700, color: 'var(--text-primary)', marginBottom: 8 }}>Quality Inspections ({(exec.qualityInspections || []).length})</h4>
              {(exec.qualityInspections || []).length === 0 ? (
                <div style={{ fontSize: 12.5, color: 'var(--text-muted)' }}>No quality inspections recorded yet.</div>
              ) : (
                <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                  {exec.qualityInspections.map((qi: any) => {
                    const rm = QC_RESULT_MAP[qi.result] ?? QC_RESULT_MAP[0];
                    return (
                      <div key={qi.id} style={{ padding: 12, background: 'var(--bg-primary)', border: '1px solid var(--border-subtle)', borderRadius: 8 }}>
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                            <span className={`badge ${rm.badge}`}>{rm.label}</span>
                            <span style={{ fontSize: 12.5, fontWeight: 600 }}>Inspector: {qi.inspectorName}</span>
                            <span style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{new Date(qi.inspectionDate).toLocaleString()}</span>
                          </div>
                          <div>
                            {qi.supervisorSignOffAt ? (
                              <span className="badge badge-green"><CheckCircle2 size={11} /> Signed Off</span>
                            ) : (
                              canSupervise && (qi.result === 1 || qi.result === 3) && (
                                <button type="button" className="btn btn-success btn-sm" style={{ padding: '3px 9px', fontSize: 11 }} onClick={() => handleSignOffQc(qi.id)} disabled={busy}>
                                  Supervisor Sign-Off
                                </button>
                              )
                            )}
                          </div>
                        </div>
                        {qi.defectsSummary && <div style={{ fontSize: 12, color: 'var(--accent-rose)', marginTop: 6 }}>Defects: {qi.defectsSummary}</div>}
                        {qi.testResultsNotes && <div style={{ fontSize: 12, color: 'var(--text-secondary)', marginTop: 4 }}>Notes: {qi.testResultsNotes}</div>}
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            {/* Rework Records */}
            {(exec.reworkRecords || []).length > 0 && (
              <div>
                <h4 style={{ fontSize: 13, fontWeight: 700, color: 'var(--text-primary)', marginBottom: 8 }}>Rework Log ({exec.reworkRecords.length})</h4>
                <div style={{ overflowX: 'auto' }}>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Description & Root Cause</th>
                      <th>Assigned</th>
                      <th style={{ textAlign: 'right' }}>Addl. Hrs / Cost</th>
                      <th>Status</th>
                      <th style={{ textAlign: 'right' }}>Action</th>
                    </tr>
                  </thead>
                  <tbody>
                    {exec.reworkRecords.map((rw: any) => (
                      <tr key={rw.id}>
                        <td>
                          <div style={{ fontWeight: 600 }}>{rw.description}</div>
                          {rw.rootCause && <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>Root Cause: {rw.rootCause}</div>}
                        </td>
                        <td>{rw.assignedTechnicianName || '—'}</td>
                        <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontSize: 12 }}>
                          {rw.additionalHours}h · {formatMoney(rw.additionalCost || 0, 0)}
                        </td>
                        <td>
                          <span className={`badge ${rw.isResolved ? 'badge-green' : 'badge-rose'}`}>
                            {rw.isResolved ? 'Resolved' : 'Open Rework'}
                          </span>
                        </td>
                        <td style={{ textAlign: 'right' }}>
                          {!rw.isResolved && (
                            <button type="button" className="btn btn-success btn-sm" style={{ padding: '3px 8px', fontSize: 11 }} onClick={() => handleResolveRework(rw.id)} disabled={busy}>
                              Mark Resolved
                            </button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
                </div>
              </div>
            )}
          </div>
        )}
      </div>

      {/* ── MODAL: WBS Task Configuration ── */}
      {editingTask && (
        <div className="modal-overlay" onClick={() => setEditingTask(null)}>
          <div className="modal-content" style={{ maxWidth: 520 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <div>
                <h3 className="modal-title">Configure WBS Activity</h3>
                <div style={{ fontSize: 12, color: 'var(--text-tertiary)' }}>{editingTask.name}</div>
              </div>
              <button className="modal-close" onClick={() => setEditingTask(null)}><X size={16} /></button>
            </div>
            <form onSubmit={handleSaveWbs} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Assigned Technician</label>
                  <select className="form-select" value={wbsForm.assignedTechnicianId} onChange={e => setWbsForm(f => ({ ...f, assignedTechnicianId: e.target.value }))}>
                    <option value="">Unassigned</option>
                    {technicians.map(t => (
                      <option key={t.id} value={t.id}>{[t.firstName, t.lastName].filter(Boolean).join(' ') || t.userName}</option>
                    ))}
                  </select>
                </div>
                <div className="form-field">
                  <label className="form-label">Required Skill</label>
                  <input className="form-input" placeholder="e.g. Hydraulics, Engine Rebuild" value={wbsForm.requiredSkill} onChange={e => setWbsForm(f => ({ ...f, requiredSkill: e.target.value }))} />
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Predecessor Task (Dependency)</label>
                  <select className="form-select" value={wbsForm.dependsOnTaskId} onChange={e => setWbsForm(f => ({ ...f, dependsOnTaskId: e.target.value }))}>
                    <option value="">None</option>
                    {(job.jobTasks || []).filter((other: any) => other.id !== editingTask.id).map((other: any) => (
                      <option key={other.id} value={other.id}>#{other.sequence || other.id} — {other.name}</option>
                    ))}
                  </select>
                </div>
                <div className="form-field">
                  <label className="form-label">Task Status</label>
                  <select className="form-select" value={wbsForm.taskStatus} onChange={e => setWbsForm(f => ({ ...f, taskStatus: parseInt(e.target.value) }))}>
                    <option value={0}>Pending</option>
                    <option value={1}>Ready</option>
                    <option value={2}>In Progress</option>
                    <option value={3}>Blocked</option>
                    <option value={4}>Completed</option>
                  </select>
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Planned Start</label>
                  <input type="datetime-local" className="form-input" value={wbsForm.plannedStartDate} onChange={e => setWbsForm(f => ({ ...f, plannedStartDate: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Planned End</label>
                  <input type="datetime-local" className="form-input" value={wbsForm.plannedEndDate} onChange={e => setWbsForm(f => ({ ...f, plannedEndDate: e.target.value }))} />
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Estimated Duration (mins)</label>
                  <input type="number" min="0" className="form-input" value={wbsForm.estimatedDurationMinutes} onChange={e => setWbsForm(f => ({ ...f, estimatedDurationMinutes: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Actual Duration (mins)</label>
                  <input type="number" min="0" className="form-input" value={wbsForm.actualDurationMinutes} onChange={e => setWbsForm(f => ({ ...f, actualDurationMinutes: e.target.value }))} placeholder="Optional" />
                </div>
              </div>
              <div className="form-field">
                <label className="form-label">Delay Reason (if blocked/delayed)</label>
                <input className="form-input" value={wbsForm.delayReason} onChange={e => setWbsForm(f => ({ ...f, delayReason: e.target.value }))} placeholder="e.g. Waiting for cylinder seal kit..." />
              </div>
              <div className="form-field">
                <label className="form-label">Completion Notes</label>
                <textarea className="form-input" rows={2} value={wbsForm.completionNotes} onChange={e => setWbsForm(f => ({ ...f, completionNotes: e.target.value }))} />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 4 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setEditingTask(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>{busy ? 'Saving...' : 'Save WBS'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Return Unused Part ── */}
      {returnTarget && (
        <div className="modal-overlay" onClick={() => setReturnTarget(null)}>
          <div className="modal-content" style={{ maxWidth: 400 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Return Unused Stock</h3>
              <button className="modal-close" onClick={() => setReturnTarget(null)}><X size={16} /></button>
            </div>
            <form onSubmit={handleReturnPart} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div style={{ fontSize: 13 }}>
                Part: <strong>{returnTarget.partName}</strong> (Issued qty: {returnTarget.quantityRequired})
              </div>
              <div className="form-field">
                <label className="form-label">Quantity to Return to Stores *</label>
                <input type="number" min="1" max={returnTarget.quantityRequired} required className="form-input" value={returnQty} onChange={e => setReturnQty(e.target.value)} />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setReturnTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>Confirm Return</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Record QC Inspection ── */}
      {showQcModal && (
        <div className="modal-overlay" onClick={() => setShowQcModal(false)}>
          <div className="modal-content" style={{ maxWidth: 560, maxHeight: '90vh', overflowY: 'auto' }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Quality Control Inspection</h3>
              <button className="modal-close" onClick={() => setShowQcModal(false)}><X size={16} /></button>
            </div>
            <form onSubmit={handleRecordQc} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Inspection Outcome *</label>
                <select className="form-select" value={qcForm.result} onChange={e => setQcForm(f => ({ ...f, result: parseInt(e.target.value) }))}>
                  <option value={1}>Passed</option>
                  <option value={3}>Conditional Pass (with Observations)</option>
                  <option value={2}>Failed — Rework Required</option>
                </select>
              </div>
              <div>
                <div className="form-label" style={{ marginBottom: 6 }}>Inspection Checklist</div>
                <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                  {qcForm.checklistItems.map((ci, idx) => (
                    <label key={idx} style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 12.5, padding: '6px 10px', background: 'var(--bg-primary)', borderRadius: 6, border: '1px solid var(--border-subtle)', cursor: 'pointer' }}>
                      <input
                        type="checkbox"
                        checked={ci.passed}
                        onChange={e => {
                          const next = [...qcForm.checklistItems];
                          next[idx] = { ...next[idx], passed: e.target.checked };
                          setQcForm(f => ({ ...f, checklistItems: next }));
                        }}
                      />
                      <span>{ci.item}</span>
                    </label>
                  ))}
                </div>
              </div>
              <div className="form-field">
                <label className="form-label">Test Results / Commissioning Notes</label>
                <textarea className="form-input" rows={2} value={qcForm.testResultsNotes} onChange={e => setQcForm(f => ({ ...f, testResultsNotes: e.target.value }))} placeholder="Pressure tests, calibration values, road/bench test results..." />
              </div>
              {qcForm.result !== 1 && (
                <div className="form-field">
                  <label className="form-label">Defects / Observations Summary</label>
                  <textarea className="form-input" rows={2} value={qcForm.defectsSummary} onChange={e => setQcForm(f => ({ ...f, defectsSummary: e.target.value }))} placeholder="Detail any defects requiring rework..." />
                </div>
              )}
              {canSupervise && (qcForm.result === 1 || qcForm.result === 3) && (
                <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 12.5, fontWeight: 600, cursor: 'pointer' }}>
                  <input type="checkbox" checked={qcForm.signOffNow} onChange={e => setQcForm(f => ({ ...f, signOffNow: e.target.checked }))} />
                  Apply Supervisor Quality Sign-Off immediately
                </label>
              )}
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShowQcModal(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>{busy ? 'Saving...' : 'Save Inspection'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Log Rework ── */}
      {showReworkModal && (
        <div className="modal-overlay" onClick={() => setShowReworkModal(false)}>
          <div className="modal-content" style={{ maxWidth: 460 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Log Rework Record</h3>
              <button className="modal-close" onClick={() => setShowReworkModal(false)}><X size={16} /></button>
            </div>
            <form onSubmit={handleCreateRework} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Defect / Rework Description *</label>
                <textarea className="form-input" rows={2} required value={reworkForm.description} onChange={e => setReworkForm(f => ({ ...f, description: e.target.value }))} placeholder="Describe the defect requiring rework..." />
              </div>
              <div className="form-field">
                <label className="form-label">Root Cause</label>
                <input className="form-input" value={reworkForm.rootCause} onChange={e => setReworkForm(f => ({ ...f, rootCause: e.target.value }))} placeholder="e.g. Incorrect seal seating" />
              </div>
              <div className="form-field">
                <label className="form-label">Assigned Technician</label>
                <select className="form-select" value={reworkForm.assignedTechnicianId} onChange={e => setReworkForm(f => ({ ...f, assignedTechnicianId: e.target.value }))}>
                  <option value="">Unassigned</option>
                  {technicians.map(t => <option key={t.id} value={t.id}>{[t.firstName, t.lastName].filter(Boolean).join(' ') || t.userName}</option>)}
                </select>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Additional Hours</label>
                  <input type="number" step="0.5" min="0" className="form-input" value={reworkForm.additionalHours} onChange={e => setReworkForm(f => ({ ...f, additionalHours: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Additional Cost ({currency})</label>
                  <input type="number" step="0.01" min="0" className="form-input" value={reworkForm.additionalCost} onChange={e => setReworkForm(f => ({ ...f, additionalCost: e.target.value }))} />
                </div>
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShowReworkModal(false)}>Cancel</button>
                <button type="submit" className="btn btn-danger btn-sm" disabled={busy}>{busy ? 'Logging...' : 'Log Rework'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Issue Gate Pass & Release Equipment ── */}
      {showReleaseModal && (
        <div className="modal-overlay" onClick={() => setShowReleaseModal(false)}>
          <div className="modal-content" style={{ maxWidth: 460 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Issue Gate Pass & Release Equipment</h3>
              <button className="modal-close" onClick={() => setShowReleaseModal(false)}><X size={16} /></button>
            </div>
            <form onSubmit={handleReleaseEquipment} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Received By (Customer Representative Name) *</label>
                <input className="form-input" required value={releaseForm.receivedByCustomerName} onChange={e => setReleaseForm(f => ({ ...f, receivedByCustomerName: e.target.value }))} placeholder="Full name of collector / operator" />
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">ID / NRC / Badge No.</label>
                  <input className="form-input" value={releaseForm.customerIdNumber} onChange={e => setReleaseForm(f => ({ ...f, customerIdNumber: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Release Meter Reading</label>
                  <input type="number" step="any" min="0" className="form-input" value={releaseForm.releaseMeterReading} onChange={e => setReleaseForm(f => ({ ...f, releaseMeterReading: e.target.value }))} placeholder="Hours / km" />
                </div>
              </div>
              <div className="form-field">
                <label className="form-label">Handover / Release Notes</label>
                <textarea className="form-input" rows={2} value={releaseForm.releaseNotes} onChange={e => setReleaseForm(f => ({ ...f, releaseNotes: e.target.value }))} placeholder="Keys handed over, condition confirmed..." />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShowReleaseModal(false)}>Cancel</button>
                <button type="submit" className="btn btn-success btn-sm" disabled={busy}>{busy ? 'Issuing Gate Pass...' : 'Confirm Equipment Release'}</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
