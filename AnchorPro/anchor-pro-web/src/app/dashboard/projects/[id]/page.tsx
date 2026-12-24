'use client';

import React, { useEffect, useState, useMemo, useCallback } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import {
  ArrowLeft, FolderKanban, Lock, PauseCircle, PlayCircle, Download, Edit2,
  Plus, Layers, Calendar, CheckCircle2, Receipt, AlertTriangle, TrendingUp,
  Briefcase, ShoppingCart, GitBranch, ShieldAlert, FileText, Calculator,
  ArrowUpRight, Clock, Info, RefreshCw
} from 'lucide-react';
import { projectsApi, usersApi, contractsApi } from '@/lib/api';
import { useDictionary } from '@/lib/DictionaryContext';
import { useAuth } from '@/lib/AuthContext';
import { hasPermission } from '@/lib/rbac';
import SlideOver from '@/components/SlideOver';
import Modal from '@/components/Modal';
import ResponsiveTable from '@/components/ResponsiveTable';
import JobCardForm from '@/components/JobCardForm';
import { useToast } from '@/components/ui/ToastProvider';
import { ErrorState, TableSkeleton } from '@/components/ui/PageStates';
import {
  PROJECT_STATUS_META, PROGRESS_METHOD_META, WP_STATUS_META,
  MILESTONE_STATUS_META, HOLD_INITIATOR_META, JOB_STATUS_LABELS,
  fmtDate, fmtDateInput, parseProjectApiError
} from '@/lib/projectMeta';
import {
  ProjectProcurementExpensesTab,
  ProjectChangeBaselinesTab,
  ProjectRisksHoldsTab,
  ProjectDocumentsCloseoutTab,
} from '@/components/projects/ProjectGovernanceTabs';

type ProjectTab =
  | 'overview'
  | 'wbs'
  | 'schedule'
  | 'procurement'
  | 'changes'
  | 'raid'
  | 'documents';

export default function ProjectDossierPage() {
  const params = useParams();
  const router = useRouter();
  const projectId = Number(params?.id);
  const { formatMoney } = useDictionary();
  const { user } = useAuth();
  const toast = useToast();

  const roles = user?.roles || [];
  const allowed = user?.allowedRoutes || [];
  const isOwner = user?.isPlatformOwner ?? false;

  const canEdit = hasPermission('/dashboard/projects:create_edit', allowed, isOwner) || roles.some(r => ['Admin', 'Supervisor', 'Planner'].includes(r));
  const canBaseline = hasPermission('/dashboard/projects:baseline_approve', allowed, isOwner) || roles.some(r => ['Admin', 'Finance', 'Supervisor'].includes(r));
  const canApproveCr = hasPermission('/dashboard/projects:approve_change_request', allowed, isOwner) || roles.some(r => ['Admin', 'Finance'].includes(r));
  const canHoldResume = hasPermission('/dashboard/projects:hold_resume', allowed, isOwner) || roles.some(r => ['Admin', 'Supervisor'].includes(r));
  const canCloseout = hasPermission('/dashboard/projects:closeout', allowed, isOwner) || roles.some(r => ['Admin', 'Supervisor'].includes(r));
  const canInvoice = roles.some(r => ['Admin', 'Finance'].includes(r)) || isOwner;

  const [dossier, setDossier] = useState<any>(null);
  const [users, setUsers] = useState<any[]>([]);
  const [contracts, setContracts] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<ProjectTab>('overview');

  // Slide-overs / Modals
  const [editProjectOpen, setEditProjectOpen] = useState(false);
  const [projectForm, setProjectForm] = useState<any>({});
  const [phaseDrawerOpen, setPhaseDrawerOpen] = useState(false);
  const [editingPhase, setEditingPhase] = useState<any>(null);
  const [phaseForm, setPhaseForm] = useState<any>({});
  const [wpDrawerOpen, setWpDrawerOpen] = useState(false);
  const [editingWp, setEditingWp] = useState<any>(null);
  const [wpForm, setWpForm] = useState<any>({});
  const [msDrawerOpen, setMsDrawerOpen] = useState(false);
  const [msForm, setMsForm] = useState<any>({});
  const [holdModalOpen, setHoldModalOpen] = useState(false);
  const [holdForm, setHoldForm] = useState({ initiatedBy: 0, reason: '', cascadeHoldActiveJobCards: true });
  const [resumeModalOpen, setResumeModalOpen] = useState(false);
  const [resumeForm, setResumeForm] = useState({ resumeNotes: '', shiftPlannedScheduleByHoldDays: true, customShiftDays: '', resumeHeldJobCards: true });
  const [etcModalOpen, setEtcModalOpen] = useState(false);
  const [etcForm, setEtcForm] = useState({ manualEstimateToComplete: '', etcOverrideNotes: '' });
  const [newJobContext, setNewJobContext] = useState<{ open: boolean; workPackageId?: number }>({ open: false });
  const [saving, setSaving] = useState(false);

  const loadDossier = useCallback(async () => {
    if (!projectId || Number.isNaN(projectId)) return;
    setError(null);
    try {
      const data = await projectsApi.getDossier(projectId);
      setDossier(data);
    } catch (err: any) {
      setError(parseProjectApiError(err));
    } finally {
      setLoading(false);
    }
  }, [projectId]);

  useEffect(() => {
    loadDossier();
    usersApi.getAll().then(u => setUsers(Array.isArray(u) ? u : [])).catch(() => {});
    contractsApi.getAll().then(c => setContracts(Array.isArray(c) ? c : [])).catch(() => {});
  }, [loadDossier]);

  // ── Actions ─────────────────────────────────────────────────────────────────

  const handleFreezeBaseline = async () => {
    if (!confirm('Freeze immutable Baseline 0 now? After freezing, Original Budget and Baseline Dates are locked and future changes must go through Change Requests.')) return;
    setSaving(true);
    try {
      await projectsApi.freezeBaseline(projectId, { name: 'Baseline 0 (Approved)', reason: 'Initial project baseline approval' });
      toast.success('Immutable Baseline 0 frozen and project activated.');
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const openEditProject = () => {
    setProjectForm({
      name: dossier.name || '',
      description: dossier.description || '',
      scopeStatement: dossier.scopeStatement || '',
      contractId: dossier.contractId ? String(dossier.contractId) : '',
      projectManagerId: dossier.projectManagerId || '',
      progressMethod: dossier.progressMethod ?? 0,
      plannedStartDate: fmtDateInput(dossier.plannedStartDate),
      plannedEndDate: fmtDateInput(dossier.plannedEndDate),
      originalBudget: String(dossier.financials?.originalBudget ?? 0),
      contractValue: String(dossier.financials?.contractValue ?? 0),
      status: dossier.status ?? 0,
    });
    setEditProjectOpen(true);
  };

  const handleUpdateProject = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await projectsApi.update(projectId, {
        name: projectForm.name.trim(),
        description: projectForm.description?.trim() || null,
        scopeStatement: projectForm.scopeStatement?.trim() || null,
        contractId: projectForm.contractId ? Number(projectForm.contractId) : null,
        projectManagerId: projectForm.projectManagerId || null,
        progressMethod: Number(projectForm.progressMethod),
        plannedStartDate: projectForm.plannedStartDate ? new Date(projectForm.plannedStartDate).toISOString() : null,
        plannedEndDate: projectForm.plannedEndDate ? new Date(projectForm.plannedEndDate).toISOString() : null,
        originalBudget: dossier.isBaselined ? null : parseFloat(projectForm.originalBudget) || 0,
        contractValue: dossier.isBaselined ? null : parseFloat(projectForm.contractValue) || 0,
        status: Number(projectForm.status),
      });
      toast.success('Project updated.');
      setEditProjectOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleHoldProject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!holdForm.reason.trim()) return;
    setSaving(true);
    try {
      await projectsApi.holdProject(projectId, {
        initiatedBy: Number(holdForm.initiatedBy),
        reason: holdForm.reason.trim(),
        cascadeHoldActiveJobCards: holdForm.cascadeHoldActiveJobCards,
      });
      toast.success('Project placed On Hold and audit event recorded.');
      setHoldModalOpen(false);
      setHoldForm({ initiatedBy: 0, reason: '', cascadeHoldActiveJobCards: true });
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleResumeProject = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await projectsApi.resumeProject(projectId, {
        resumeNotes: resumeForm.resumeNotes.trim() || undefined,
        shiftPlannedScheduleByHoldDays: resumeForm.shiftPlannedScheduleByHoldDays,
        customShiftDays: resumeForm.customShiftDays !== '' ? parseInt(resumeForm.customShiftDays, 10) : null,
        resumeHeldJobCards: resumeForm.resumeHeldJobCards,
      });
      toast.success('Project resumed. Baseline 0 dates remain preserved.');
      setResumeModalOpen(false);
      setResumeForm({ resumeNotes: '', shiftPlannedScheduleByHoldDays: true, customShiftDays: '', resumeHeldJobCards: true });
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleSaveEtc = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await projectsApi.updateEtcForecast(projectId, {
        manualEstimateToComplete: etcForm.manualEstimateToComplete === '' ? null : parseFloat(etcForm.manualEstimateToComplete),
        etcOverrideNotes: etcForm.etcOverrideNotes.trim() || undefined,
      });
      toast.success('EAC / Estimate-to-Complete forecast updated.');
      setEtcModalOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  // Phase CRUD
  const openNewPhase = () => {
    const seq = (dossier.phases?.length || 0) + 1;
    setEditingPhase(null);
    setPhaseForm({
      code: `P${seq}`,
      name: '',
      description: '',
      sequence: seq,
      dependsOnPhaseId: '',
      plannedStartDate: fmtDateInput(dossier.plannedStartDate),
      plannedEndDate: fmtDateInput(dossier.plannedEndDate),
      originalBudget: '0',
      status: 0,
    });
    setPhaseDrawerOpen(true);
  };

  const openEditPhase = (p: any) => {
    setEditingPhase(p);
    setPhaseForm({
      code: p.code,
      name: p.name,
      description: p.description || '',
      sequence: p.sequence,
      dependsOnPhaseId: p.dependsOnPhaseId ? String(p.dependsOnPhaseId) : '',
      plannedStartDate: fmtDateInput(p.plannedStartDate),
      plannedEndDate: fmtDateInput(p.plannedEndDate),
      originalBudget: String(p.originalBudget ?? 0),
      status: p.status ?? 0,
    });
    setPhaseDrawerOpen(true);
  };

  const handleSavePhase = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        code: phaseForm.code.trim(),
        name: phaseForm.name.trim(),
        description: phaseForm.description?.trim() || null,
        sequence: Number(phaseForm.sequence) || 1,
        dependsOnPhaseId: phaseForm.dependsOnPhaseId ? Number(phaseForm.dependsOnPhaseId) : null,
        plannedStartDate: phaseForm.plannedStartDate ? new Date(phaseForm.plannedStartDate).toISOString() : null,
        plannedEndDate: phaseForm.plannedEndDate ? new Date(phaseForm.plannedEndDate).toISOString() : null,
        originalBudget: parseFloat(phaseForm.originalBudget) || 0,
        status: Number(phaseForm.status),
      };
      if (editingPhase) {
        await projectsApi.updatePhase(editingPhase.id, payload);
        toast.success(`Phase ${payload.code} updated.`);
      } else {
        await projectsApi.createPhase(projectId, payload);
        toast.success(`Phase ${payload.code} added.`);
      }
      setPhaseDrawerOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  // WorkPackage CRUD
  const openNewWp = (phaseId?: number, parentWpId?: number) => {
    const defaultPhaseId = phaseId || dossier.phases?.[0]?.id || '';
    const count = (dossier.workPackages?.length || 0) + 1;
    setEditingWp(null);
    setWpForm({
      projectPhaseId: String(defaultPhaseId),
      parentWorkPackageId: parentWpId ? String(parentWpId) : '',
      code: `WP-${String(count).padStart(2, '0')}`,
      name: '',
      description: '',
      deliverableSummary: '',
      ownerId: '',
      dependsOnWorkPackageId: '',
      plannedHours: '40',
      weightPercent: '',
      budgetLabour: '0',
      budgetMaterials: '0',
      budgetSubcontracting: '0',
      budgetExpenses: '0',
      plannedStartDate: fmtDateInput(dossier.plannedStartDate),
      plannedEndDate: fmtDateInput(dossier.plannedEndDate),
      manualPercentComplete: '',
      status: 0,
    });
    setWpDrawerOpen(true);
  };

  const openEditWp = (wp: any) => {
    setEditingWp(wp);
    setWpForm({
      projectPhaseId: String(wp.projectPhaseId),
      parentWorkPackageId: wp.parentWorkPackageId ? String(wp.parentWorkPackageId) : '',
      code: wp.code,
      name: wp.name,
      description: wp.description || '',
      deliverableSummary: wp.deliverableSummary || '',
      ownerId: wp.ownerId || '',
      dependsOnWorkPackageId: wp.dependsOnWorkPackageId ? String(wp.dependsOnWorkPackageId) : '',
      plannedHours: String(wp.plannedHours ?? 0),
      weightPercent: wp.weightPercent != null ? String(wp.weightPercent) : '',
      budgetLabour: String(wp.originalBudgetLabour ?? 0),
      budgetMaterials: String(wp.originalBudgetMaterials ?? 0),
      budgetSubcontracting: String(wp.originalBudgetSubcontracting ?? 0),
      budgetExpenses: String(wp.originalBudgetExpenses ?? 0),
      plannedStartDate: fmtDateInput(wp.plannedStartDate),
      plannedEndDate: fmtDateInput(wp.plannedEndDate),
      manualPercentComplete: wp.manualPercentComplete != null ? String(wp.manualPercentComplete) : '',
      status: wp.status ?? 0,
    });
    setWpDrawerOpen(true);
  };

  const handleSaveWp = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!wpForm.projectPhaseId) {
      toast.error('Please add a Phase first before creating a Work Package.');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        projectPhaseId: Number(wpForm.projectPhaseId),
        parentWorkPackageId: wpForm.parentWorkPackageId ? Number(wpForm.parentWorkPackageId) : null,
        code: wpForm.code.trim(),
        name: wpForm.name.trim(),
        description: wpForm.description?.trim() || null,
        deliverableSummary: wpForm.deliverableSummary?.trim() || null,
        ownerId: wpForm.ownerId || null,
        dependsOnWorkPackageId: wpForm.dependsOnWorkPackageId ? Number(wpForm.dependsOnWorkPackageId) : null,
        plannedHours: parseFloat(wpForm.plannedHours) || 0,
        weightPercent: wpForm.weightPercent !== '' ? parseFloat(wpForm.weightPercent) : null,
        budgetLabour: parseFloat(wpForm.budgetLabour) || 0,
        budgetMaterials: parseFloat(wpForm.budgetMaterials) || 0,
        budgetSubcontracting: parseFloat(wpForm.budgetSubcontracting) || 0,
        budgetExpenses: parseFloat(wpForm.budgetExpenses) || 0,
        plannedStartDate: wpForm.plannedStartDate ? new Date(wpForm.plannedStartDate).toISOString() : null,
        plannedEndDate: wpForm.plannedEndDate ? new Date(wpForm.plannedEndDate).toISOString() : null,
        manualPercentComplete: wpForm.manualPercentComplete !== '' ? parseFloat(wpForm.manualPercentComplete) : null,
        status: Number(wpForm.status),
      };
      if (editingWp) {
        await projectsApi.updateWorkPackage(editingWp.id, payload);
        toast.success(`Work Package ${payload.code} updated.`);
      } else {
        await projectsApi.createWorkPackage(projectId, payload);
        toast.success(`Work Package ${payload.code} added.`);
      }
      setWpDrawerOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  // Milestones
  const openNewMilestone = () => {
    const seq = (dossier.milestones?.length || 0) + 1;
    setMsForm({
      milestoneCode: `M${seq}`,
      name: '',
      deliverableDescription: '',
      projectPhaseId: dossier.phases?.[0]?.id ? String(dossier.phases[0].id) : '',
      workPackageId: '',
      sequence: seq,
      plannedDate: fmtDateInput(dossier.plannedEndDate) || new Date().toISOString().slice(0, 10),
      isBillable: true,
      billingAmount: '',
      billingPercent: '',
    });
    setMsDrawerOpen(true);
  };

  const handleSaveMilestone = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await projectsApi.createMilestone(projectId, {
        milestoneCode: msForm.milestoneCode.trim(),
        name: msForm.name.trim(),
        deliverableDescription: msForm.deliverableDescription?.trim() || null,
        projectPhaseId: msForm.projectPhaseId ? Number(msForm.projectPhaseId) : null,
        workPackageId: msForm.workPackageId ? Number(msForm.workPackageId) : null,
        sequence: Number(msForm.sequence) || 1,
        plannedDate: new Date(msForm.plannedDate).toISOString(),
        isBillable: msForm.isBillable,
        billingAmount: msForm.isBillable && msForm.billingAmount ? parseFloat(msForm.billingAmount) : null,
        billingPercent: msForm.isBillable && msForm.billingPercent ? parseFloat(msForm.billingPercent) : null,
        status: 0,
      });
      toast.success(`Milestone ${msForm.milestoneCode} added.`);
      setMsDrawerOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleVerifyMilestone = async (ms: any) => {
    const notes = prompt(`Deliverable verification / acceptance notes for ${ms.milestoneCode} (${ms.name}):`, 'Deliverable inspected and accepted.');
    if (notes === null) return;
    try {
      await projectsApi.verifyMilestone(ms.id, { acceptanceNotes: notes });
      toast.success(`Milestone ${ms.milestoneCode} verified and achieved.`);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleGenerateMilestoneInvoice = async (ms: any) => {
    if (!confirm(`Generate Progress Invoice into Finance for verified milestone ${ms.milestoneCode} (${formatMoney(ms.billingAmount || 0, 2)})?`)) return;
    try {
      const inv = await projectsApi.generateMilestoneInvoice(ms.id, {
        notes: `Progress billing for ${dossier.projectCode} — ${ms.milestoneCode}: ${ms.name}`,
      });
      toast.success(`Invoice ${inv.invoiceNumber} generated in Finance.`);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  // Timeline bounds calculation for Schedule tab
  const timelineBounds = useMemo(() => {
    if (!dossier) return null;
    const dates: number[] = [];
    const push = (d?: string | null) => {
      if (d) {
        const ts = new Date(d).getTime();
        if (!Number.isNaN(ts)) dates.push(ts);
      }
    };
    push(dossier.baselineStartDate);
    push(dossier.baselineEndDate);
    push(dossier.plannedStartDate);
    push(dossier.plannedEndDate);
    (dossier.phases || []).forEach((p: any) => {
      push(p.baselineStartDate); push(p.baselineEndDate);
      push(p.plannedStartDate); push(p.plannedEndDate);
    });
    (dossier.workPackages || []).forEach((w: any) => {
      push(w.baselineStartDate); push(w.baselineEndDate);
      push(w.plannedStartDate); push(w.plannedEndDate);
    });
    if (dates.length < 2) return null;
    const min = Math.min(...dates);
    const max = Math.max(...dates);
    const span = Math.max(86400000, max - min);
    return { min, max, span };
  }, [dossier]);

  if (loading) {
    return (
      <div className="animate-in">
        <div className="card-elevated" style={{ padding: 24 }}>
          <TableSkeleton rows={6} cols={5} />
        </div>
      </div>
    );
  }

  if (error || !dossier) {
    return (
      <div className="animate-in">
        <div style={{ marginBottom: 14 }}>
          <Link href="/dashboard/projects" className="btn btn-secondary btn-sm">
            <ArrowLeft size={13} /> Back to Projects
          </Link>
        </div>
        <ErrorState message={error || 'Project not found.'} onRetry={loadDossier} />
      </div>
    );
  }

  const fin = dossier.financials || {};
  const prog = dossier.progress || {};
  const st = PROJECT_STATUS_META[dossier.status] ?? PROJECT_STATUS_META[0];
  const method = PROGRESS_METHOD_META[dossier.progressMethod] ?? PROGRESS_METHOD_META[0];
  const phases: any[] = dossier.phases || [];
  const workPackages: any[] = dossier.workPackages || [];
  const milestones: any[] = dossier.milestones || [];
  const jobCards: any[] = dossier.jobCards || [];

  const tabs: { key: ProjectTab; label: string; icon: React.ReactNode; count?: number }[] = [
    { key: 'overview',    label: 'Overview & Cost Control', icon: <TrendingUp size={13} /> },
    { key: 'wbs',         label: 'Phases & Work Packages',  icon: <Layers size={13} />,       count: workPackages.length },
    { key: 'schedule',    label: 'Schedule & Milestones',   icon: <Calendar size={13} />,     count: milestones.length },
    { key: 'procurement', label: 'Procurement & Expenses',  icon: <ShoppingCart size={13} />, count: (dossier.procurementLines?.length || 0) + (dossier.expenses?.length || 0) },
    { key: 'changes',     label: 'Changes & Baselines',     icon: <GitBranch size={13} />,    count: dossier.changeRequests?.length || 0 },
    { key: 'raid',        label: 'Risks, Issues & Holds',   icon: <ShieldAlert size={13} />,  count: (dossier.risksAndIssues || []).filter((r: any) => r.status < 3).length },
    { key: 'documents',   label: 'Documents & Closeout',    icon: <FileText size={13} />,     count: dossier.documents?.length || 0 },
  ];

  const renderTimelineBar = (start?: string | null, end?: string | null, color = 'var(--accent-blue)', height = 8, top = 0) => {
    if (!timelineBounds || !start || !end) return null;
    const s = new Date(start).getTime();
    const e = new Date(end).getTime();
    if (Number.isNaN(s) || Number.isNaN(e)) return null;
    const leftPct = Math.max(0, Math.min(98, ((s - timelineBounds.min) / timelineBounds.span) * 100));
    const widthPct = Math.max(2, Math.min(100 - leftPct, ((Math.max(e, s + 86400000) - s) / timelineBounds.span) * 100));
    return (
      <div style={{
        position: 'absolute', left: `${leftPct}%`, width: `${widthPct}%`,
        top, height, borderRadius: 4, background: color,
      }} />
    );
  };

  return (
    <div className="animate-in">
      {/* Breadcrumb & Header */}
      <div style={{ marginBottom: 12 }}>
        <Link href="/dashboard/projects" style={{ fontSize: 12.5, color: 'var(--text-muted)', display: 'inline-flex', alignItems: 'center', gap: 5, textDecoration: 'none' }}>
          <ArrowLeft size={13} /> Projects &amp; Program Control
        </Link>
      </div>

      <div className="page-header" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 16, flexWrap: 'wrap', marginBottom: 16 }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: 4 }}>
            <span className="mono" style={{ fontSize: 12.5, fontWeight: 700, color: 'var(--accent-blue)', background: 'rgba(37,99,235,0.08)', padding: '2px 8px', borderRadius: 5 }}>
              {dossier.projectCode}
            </span>
            <span className={`badge ${st.badge}`}>{st.label}</span>
            {dossier.isBaselined ? (
              <span className="badge badge-green" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                <Lock size={10} /> Baseline {dossier.currentBaselineNumber} Active
              </span>
            ) : (
              <span className="badge badge-muted">Unbaselined Draft</span>
            )}
            <span className="badge badge-muted">{method.short}</span>
          </div>
          <h1 className="page-title" style={{ margin: '4px 0' }}>{dossier.name}</h1>
          <p className="page-subtitle" style={{ margin: 0 }}>
            Client: <strong>{dossier.customerName}</strong>
            {dossier.contractNumber ? ` · Contract: ${dossier.contractNumber}` : ''}
            {` · PM: ${dossier.projectManagerName || 'Unassigned'}`}
            {` · Planned: ${fmtDate(dossier.plannedStartDate)} → ${fmtDate(dossier.plannedEndDate)}`}
            {dossier.scheduleVarianceDays ? ` (${dossier.scheduleVarianceDays > 0 ? '+' : ''}${dossier.scheduleVarianceDays}d vs BL0)` : ''}
          </p>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          {!dossier.isBaselined && canBaseline && dossier.status !== 4 && dossier.status !== 5 && (
            <button type="button" className="btn btn-primary btn-sm" onClick={handleFreezeBaseline} disabled={saving}>
              <Lock size={13} /> Freeze Baseline 0
            </button>
          )}
          {dossier.status === 1 && canHoldResume && (
            <button type="button" className="btn btn-secondary btn-sm" style={{ color: 'var(--accent-amber)' }} onClick={() => setHoldModalOpen(true)}>
              <PauseCircle size={13} /> Place On Hold
            </button>
          )}
          {dossier.status === 2 && canHoldResume && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setResumeModalOpen(true)}>
              <PlayCircle size={13} /> Resume Project
            </button>
          )}
          <a
            href={projectsApi.exportCsvUrl(projectId)}
            target="_blank"
            rel="noopener noreferrer"
            className="btn btn-secondary btn-sm"
            style={{ textDecoration: 'none' }}
          >
            <Download size={13} /> Export CSV
          </a>
          {canEdit && dossier.status !== 4 && (
            <button type="button" className="btn btn-secondary btn-sm" onClick={openEditProject}>
              <Edit2 size={13} /> Edit
            </button>
          )}
          <button type="button" className="btn btn-ghost btn-sm" onClick={loadDossier} title="Refresh dossier">
            <RefreshCw size={13} />
          </button>
        </div>
      </div>

      {/* Active Hold Banner */}
      {dossier.activeHold && (
        <div style={{
          marginBottom: 16, padding: '12px 16px', borderRadius: 10,
          background: '#FFFBEB', border: '1px solid #FDE68A',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap',
        }}>
          <div style={{ display: 'flex', alignItems: 'flex-start', gap: 10 }}>
            <PauseCircle size={18} color="#D97706" style={{ flexShrink: 0, marginTop: 2 }} />
            <div>
              <div style={{ fontSize: 13.5, fontWeight: 700, color: '#92400E' }}>
                Project Currently On Hold ({HOLD_INITIATOR_META[dossier.activeHold.initiatedBy]} · {dossier.activeHold.durationDays}d elapsed)
              </div>
              <div style={{ fontSize: 12.5, color: '#B45309', marginTop: 2 }}>
                Reason: {dossier.activeHold.reason} · Held by {dossier.activeHold.heldByName} on {fmtDate(dossier.activeHold.heldAt)} ({dossier.activeHold.cascadeJobCardsHeld} jobs paused)
              </div>
            </div>
          </div>
          {canHoldResume && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setResumeModalOpen(true)}>
              <PlayCircle size={13} /> Resume &amp; Shift Schedule
            </button>
          )}
        </div>
      )}

      {/* 5 Executive KPI Cards */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(215px, 1fr))', gap: 12, marginBottom: 16 }}>
        <div className="stat-card">
          <div className="stat-label">Revised Cost Budget</div>
          <div className="stat-value">{formatMoney(fin.revisedBudget ?? 0, 0)}</div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Original BL0: {formatMoney(fin.originalBudget ?? 0, 0)}
            {fin.approvedChangeOrderBudgetDelta ? ` (${fin.approvedChangeOrderBudgetDelta > 0 ? '+' : ''}${formatMoney(fin.approvedChangeOrderBudgetDelta, 0)} CR)` : ''}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Committed Cost (Open)</div>
          <div className="stat-value" style={{ color: 'var(--accent-amber)' }}>{formatMoney(fin.totalCommittedCost ?? 0, 0)}</div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Open POs {formatMoney(fin.committedPoCost ?? 0, 0)} · Stock Res {formatMoney(fin.committedReservedStockCost ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Actual / Accrued Spend</div>
          <div className="stat-value" style={{ color: (fin.totalExposure ?? 0) > (fin.revisedBudget ?? 0) && (fin.revisedBudget ?? 0) > 0 ? 'var(--accent-rose)' : 'var(--text-primary)' }}>
            {formatMoney(fin.totalActualCost ?? 0, 0)}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Cash Paid Out: {formatMoney(fin.cashDisbursed ?? 0, 0)} · {Number(fin.budgetUtilizationPercent || 0).toFixed(1)}% exposure
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Invoiced vs. Cash Received</div>
          <div className="stat-value" style={{ color: 'var(--accent-emerald)' }}>{formatMoney(fin.netInvoicedRevenue ?? 0, 0)}</div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Cash: {formatMoney(fin.cashReceived ?? 0, 0)} · AR: {formatMoney(fin.outstandingReceivables ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <div className="stat-label">Weighted Progress &amp; EAC</div>
            {canEdit && (
              <button
                type="button"
                className="btn btn-ghost btn-sm"
                style={{ padding: '1px 5px', fontSize: 11 }}
                title="Override Estimate-to-Complete (ETC)"
                onClick={() => {
                  setEtcForm({
                    manualEstimateToComplete: dossier.manualEstimateToComplete != null ? String(dossier.manualEstimateToComplete) : '',
                    etcOverrideNotes: dossier.etcOverrideNotes || '',
                  });
                  setEtcModalOpen(true);
                }}
              >
                <Calculator size={11} /> ETC
              </button>
            )}
          </div>
          <div className="stat-value" style={{ color: 'var(--accent-blue)' }}>
            {Number(prog.weightedProgressPercent || 0).toFixed(1)}%
            <span style={{ fontSize: 12.5, fontWeight: 600, color: 'var(--text-secondary)', marginLeft: 8 }}>
              EAC {formatMoney(fin.forecastAtCompletion ?? 0, 0)}
            </span>
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            {fin.forecastMethod}{fin.costPerformanceIndex != null ? ` · CPI ${Number(fin.costPerformanceIndex).toFixed(2)}` : ''}
          </div>
        </div>
      </div>

      {/* Data Quality / Advisory Warnings (transparent progress & open-job labour estimation notices) */}
      {((prog.dataQualityWarnings && prog.dataQualityWarnings.length > 0) || fin.usesEstimatedOpenJobLabourRate) && (
        <div style={{
          marginBottom: 16, padding: '10px 14px', borderRadius: 8,
          background: 'rgba(37,99,235,0.05)', border: '1px solid rgba(37,99,235,0.2)',
          fontSize: 12, color: 'var(--text-secondary)', display: 'flex', gap: 10, alignItems: 'flex-start',
        }}>
          <Info size={15} color="var(--accent-blue)" style={{ flexShrink: 0, marginTop: 1 }} />
          <div>
            {fin.usesEstimatedOpenJobLabourRate && (
              <div>Open Job Cards are accruing live labour using logged task minutes × technician/default billing rate until job closeout freezes the final snapshot.</div>
            )}
            {(prog.dataQualityWarnings || []).map((w: string, i: number) => (
              <div key={i}>{w}</div>
            ))}
          </div>
        </div>
      )}

      {/* 7-Tab Navigation */}
      <div style={{ display: 'flex', gap: 4, marginBottom: 20, borderBottom: '1px solid var(--border-subtle)', overflowX: 'auto' }}>
        {tabs.map(tab => (
          <button
            key={tab.key}
            type="button"
            onClick={() => setActiveTab(tab.key)}
            style={{
              display: 'inline-flex', alignItems: 'center', gap: 6,
              padding: '10px 14px', background: 'none', border: 'none', cursor: 'pointer',
              fontSize: 13, whiteSpace: 'nowrap',
              color: activeTab === tab.key ? 'var(--accent-blue)' : 'var(--text-secondary)',
              borderBottom: activeTab === tab.key ? '2px solid var(--accent-blue)' : '2px solid transparent',
              fontWeight: activeTab === tab.key ? 600 : 500,
              marginBottom: -1,
            }}
          >
            {tab.icon}
            {tab.label}
            {typeof tab.count === 'number' && tab.count > 0 && (
              <span style={{
                background: activeTab === tab.key ? 'rgba(37,99,235,0.12)' : 'var(--bg-subtle)',
                color: activeTab === tab.key ? 'var(--accent-blue)' : 'var(--text-muted)',
                borderRadius: 10, fontSize: 10.5, fontWeight: 700, padding: '1px 6px',
              }}>
                {tab.count}
              </span>
            )}
          </button>
        ))}
      </div>

      {/* ── TAB 1: OVERVIEW & COST CONTROL ─────────────────────────────────────── */}
      {activeTab === 'overview' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
          {/* Cost Control Breakdown + Commercial Reconciliation */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))', gap: 16 }}>
            {/* Cost Breakdown by Category */}
            <div className="card-elevated" style={{ padding: 18 }}>
              <h3 style={{ fontSize: 14.5, fontWeight: 700, margin: '0 0 12px' }}>Cost Structure (Accrued &amp; Committed)</h3>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8, fontSize: 13 }}>
                {[
                  { label: 'Actual Labour (Job Cards)',        val: fin.actualLabourCost,         color: 'var(--accent-blue)' },
                  { label: 'Actual Inventory Materials Issued',val: fin.actualMaterialsCost,      color: 'var(--accent-amber)' },
                  { label: 'Direct Purchases Received',        val: fin.actualDirectPurchaseCost, color: 'var(--accent-violet)' },
                  { label: 'Subcontracting Received',          val: fin.actualSubcontractingCost, color: 'var(--accent-rose)' },
                  { label: 'Direct & Job-Linked Expenses',     val: fin.actualDirectExpensesCost, color: 'var(--text-primary)' },
                  { label: 'Shared Split Expense Allocations', val: fin.actualAllocatedExpensesCost, color: 'var(--accent-indigo)' },
                ].map(row => (
                  <div key={row.label} style={{ display: 'flex', justifyContent: 'space-between', padding: '7px 10px', borderRadius: 6, background: 'var(--bg-subtle)' }}>
                    <span style={{ color: 'var(--text-secondary)' }}>{row.label}</span>
                    <strong style={{ color: row.val > 0 ? row.color : 'var(--text-muted)' }}>{formatMoney(row.val ?? 0, 2)}</strong>
                  </div>
                ))}
                <div style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 10, marginTop: 4, display: 'flex', justifyContent: 'space-between', fontWeight: 700 }}>
                  <span>Total Actual / Accrued Spend</span>
                  <span>{formatMoney(fin.totalActualCost ?? 0, 2)}</span>
                </div>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, color: 'var(--accent-amber)' }}>
                  <span>+ Open Commitments (POs + Reserved Stock)</span>
                  <strong>{formatMoney(fin.totalCommittedCost ?? 0, 2)}</strong>
                </div>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 13, fontWeight: 700, paddingTop: 6, borderTop: '1px dashed var(--border-subtle)' }}>
                  <span>Total Exposure (Actual + Committed)</span>
                  <span>{formatMoney(fin.totalExposure ?? 0, 2)}</span>
                </div>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, color: (fin.remainingBudget ?? 0) < 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                  <span>Remaining Budget (Revised − Exposure)</span>
                  <strong>{formatMoney(fin.remainingBudget ?? 0, 2)}</strong>
                </div>
              </div>
            </div>

            {/* Commercial Revenue, Cash & Margin Separation */}
            <div className="card-elevated" style={{ padding: 18 }}>
              <h3 style={{ fontSize: 14.5, fontWeight: 700, margin: '0 0 12px' }}>Commercial Revenue, Cash Flow &amp; Margin</h3>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8, fontSize: 13 }}>
                {[
                  { label: 'Contract / Commercial Value',     val: fin.contractValue,           bold: true },
                  { label: 'Gross Invoiced Revenue (Ex-Tax)', val: fin.grossInvoicedRevenue },
                  { label: 'Less: Credit Notes Issued',       val: -(fin.creditNotesIssued || 0) },
                  { label: 'Net Invoiced Revenue',            val: fin.netInvoicedRevenue,      bold: true, color: 'var(--accent-blue)' },
                  { label: 'Cash Received (Customer Payments)',val: fin.cashReceived,           bold: true, color: 'var(--accent-emerald)' },
                  { label: 'Outstanding Receivables (AR)',    val: fin.outstandingReceivables,  color: (fin.outstandingReceivables || 0) > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' },
                  { label: 'Cash Disbursed (Bills & Expenses)',val: fin.cashDisbursed,          color: 'var(--accent-rose)' },
                  { label: 'Net Cash Position (In − Out)',    val: fin.netCashPosition,         bold: true, color: (fin.netCashPosition || 0) >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' },
                ].map(row => (
                  <div key={row.label} style={{ display: 'flex', justifyContent: 'space-between', padding: '7px 10px', borderRadius: 6, background: 'var(--bg-subtle)' }}>
                    <span style={{ color: 'var(--text-secondary)', fontWeight: row.bold ? 600 : 400 }}>{row.label}</span>
                    <strong style={{ color: row.color || 'var(--text-primary)' }}>{formatMoney(row.val ?? 0, 2)}</strong>
                  </div>
                ))}
                <div style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 10, marginTop: 4, display: 'flex', justifyContent: 'space-between', fontWeight: 700 }}>
                  <span>Accrual Gross Margin (Net Invoiced − Actual Cost)</span>
                  <span style={{ color: (fin.accrualGrossMargin ?? 0) >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' }}>
                    {formatMoney(fin.accrualGrossMargin ?? 0, 2)} ({Number(fin.accrualGrossMarginPercent || 0).toFixed(1)}%)
                  </span>
                </div>
              </div>
            </div>
          </div>

          {/* Work Package Cost Control Matrix */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <div>
                <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0 }}>Work Package Cost Control Matrix</h3>
                <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
                  Original vs. Revised Budget, Committed, Actual Spend, Remaining Headroom, and Weighted Progress per Work Package.
                </p>
              </div>
              <button type="button" className="btn btn-secondary btn-sm" onClick={() => setActiveTab('wbs')}>
                Manage WBS <ArrowUpRight size={13} />
              </button>
            </div>
            {workPackages.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
                No Work Packages defined yet. Go to <strong>Phases &amp; Work Packages</strong> to structure this project.
              </div>
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>WBS Code &amp; Package</th>
                      <th>Phase</th>
                      <th style={{ textAlign: 'right' }}>Revised Budget</th>
                      <th style={{ textAlign: 'right' }}>Committed</th>
                      <th style={{ textAlign: 'right' }}>Actual Spend</th>
                      <th style={{ textAlign: 'right' }}>Remaining</th>
                      <th style={{ textAlign: 'right' }}>Hours (Act / Plan)</th>
                      <th>Progress</th>
                    </tr>
                  </thead>
                  <tbody>
                    {workPackages.map(wp => (
                      <tr key={wp.id}>
                        <td>
                          <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', marginRight: 6 }}>{wp.code}</span>
                          <span style={{ fontWeight: 600 }}>{wp.name}</span>
                        </td>
                        <td style={{ fontSize: 12, color: 'var(--text-muted)' }}>{wp.phaseCode}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.revisedTotalBudget ?? 0, 2)}</td>
                        <td style={{ textAlign: 'right', color: wp.committedCost > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' }}>{formatMoney(wp.committedCost ?? 0, 2)}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.actualTotalCost ?? 0, 2)}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600, color: (wp.remainingBudget ?? 0) < 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                          {formatMoney(wp.remainingBudget ?? 0, 2)}
                        </td>
                        <td style={{ textAlign: 'right' }} className="mono">
                          {Number(wp.actualLoggedHours || 0).toFixed(1)} / {Number(wp.plannedHours || 0).toFixed(1)}h
                        </td>
                        <td style={{ minWidth: 120 }}>
                          <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11.5, marginBottom: 3 }}>
                            <strong>{Number(wp.calculatedProgressPercent || 0).toFixed(0)}%</strong>
                            <span style={{ color: 'var(--text-muted)' }}>{wp.progressBasis}</span>
                          </div>
                          <div style={{ height: 5, background: 'var(--bg-subtle)', borderRadius: 3 }}>
                            <div style={{ width: `${Math.min(100, wp.calculatedProgressPercent || 0)}%`, height: '100%', background: 'var(--accent-blue)', borderRadius: 3 }} />
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </ResponsiveTable>
            )}
          </div>

          {/* Linked Invoices & Quotations */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(340px, 1fr))', gap: 16 }}>
            <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
              <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)', fontWeight: 700, fontSize: 14, display: 'flex', justifyContent: 'space-between' }}>
                <span>Linked Project Invoices ({dossier.invoices?.length || 0})</span>
                <Link href="/dashboard/invoices" style={{ fontSize: 12, color: 'var(--accent-blue)' }}>All Invoices →</Link>
              </div>
              {(dossier.invoices || []).length === 0 ? (
                <div style={{ padding: 20, fontSize: 12.5, color: 'var(--text-muted)', textAlign: 'center' }}>No invoices billed against this project yet.</div>
              ) : (
                <table className="data-table">
                  <thead>
                    <tr><th>Invoice</th><th>Type / MS</th><th style={{ textAlign: 'right' }}>Total</th><th style={{ textAlign: 'right' }}>Paid</th><th>Status</th></tr>
                  </thead>
                  <tbody>
                    {dossier.invoices.map((inv: any) => (
                      <tr key={inv.id} style={{ cursor: 'pointer' }} onClick={() => router.push(`/dashboard/invoices/${inv.id}`)}>
                        <td className="mono" style={{ fontWeight: 600, color: 'var(--accent-blue)' }}>{inv.invoiceNumber}</td>
                        <td style={{ fontSize: 12 }}>{inv.invoiceType}{inv.milestoneCode ? ` (${inv.milestoneCode})` : ''}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(inv.total, 2)}</td>
                        <td style={{ textAlign: 'right', color: 'var(--accent-emerald)' }}>{formatMoney(inv.amountPaid, 2)}</td>
                        <td><span className="badge badge-muted">{inv.paymentStatus}</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>

            <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
              <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)', fontWeight: 700, fontSize: 14 }}>
                Project Scope &amp; Quotations ({dossier.quotations?.length || 0})
              </div>
              <div style={{ padding: 16, fontSize: 13 }}>
                <div style={{ color: 'var(--text-muted)', fontSize: 11.5, marginBottom: 4 }}>Scope Statement</div>
                <div style={{ color: 'var(--text-primary)', marginBottom: 14, whiteSpace: 'pre-wrap' }}>
                  {dossier.scopeStatement || dossier.description || 'No formal scope statement recorded yet.'}
                </div>
                {(dossier.quotations || []).length > 0 && (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                    {dossier.quotations.map((q: any) => (
                      <div key={q.id} style={{ display: 'flex', justifyContent: 'space-between', padding: '6px 10px', borderRadius: 6, background: 'var(--bg-subtle)', fontSize: 12 }}>
                        <span><strong>{q.quotationNumber}</strong> v{q.versionNumber} ({q.status})</span>
                        <strong>{formatMoney(q.total, 2)}</strong>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>
      )}

      {/* ── TAB 2: PHASES, WORK PACKAGES & LINKED JOB CARDS (WBS) ─────────────── */}
      {activeTab === 'wbs' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
            <div>
              <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0 }}>Hierarchical Work Breakdown Structure (WBS)</h3>
              <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
                Organise Phases, parent/child Work Packages, dependencies, and linked workshop or non-equipment Job Cards.
              </p>
            </div>
            {canEdit && (
              <div style={{ display: 'flex', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={openNewPhase}>
                  <Plus size={13} /> Add Phase
                </button>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => openNewWp()} disabled={phases.length === 0}>
                  <Plus size={13} /> Add Work Package
                </button>
              </div>
            )}
          </div>

          {phases.length === 0 ? (
            <div className="card-elevated" style={{ padding: 32, textAlign: 'center', color: 'var(--text-muted)' }}>
              <Layers size={28} style={{ margin: '0 auto 8px', opacity: 0.5 }} />
              <div style={{ fontWeight: 600, color: 'var(--text-primary)', marginBottom: 4 }}>No Project Phases Yet</div>
              <div style={{ fontSize: 12.5, marginBottom: 14 }}>Create your first phase (e.g. P1 Disassembly &amp; Inspection) to begin building Work Packages.</div>
              {canEdit && (
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewPhase}>
                  <Plus size={13} /> Add First Phase
                </button>
              )}
            </div>
          ) : (
            phases.map(phase => {
              const phaseWps = workPackages.filter(w => w.projectPhaseId === phase.id);
              const pst = WP_STATUS_META[phase.status] ?? WP_STATUS_META[0];
              return (
                <div key={phase.id} className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
                  <div style={{
                    padding: '12px 16px', background: 'var(--bg-subtle)', borderBottom: '1px solid var(--border-subtle)',
                    display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
                  }}>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                      <span className="mono" style={{ fontWeight: 700, fontSize: 12, color: 'var(--accent-blue)' }}>{phase.code}</span>
                      <span style={{ fontWeight: 700, fontSize: 14 }}>{phase.name}</span>
                      <span className={`badge ${pst.badge}`}>{pst.label}</span>
                      {phase.dependsOnPhaseCode && (
                        <span style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>Depends on {phase.dependsOnPhaseCode}</span>
                      )}
                    </div>
                    <div style={{ display: 'flex', alignItems: 'center', gap: 12, fontSize: 12 }}>
                      <span>{fmtDate(phase.plannedStartDate)} → {fmtDate(phase.plannedEndDate)}</span>
                      <strong>Budget {formatMoney(phase.revisedBudget ?? 0, 0)}</strong>
                      <strong style={{ color: 'var(--accent-blue)' }}>{Number(phase.weightedProgressPercent || 0).toFixed(0)}%</strong>
                      {canEdit && (
                        <>
                          <button type="button" className="btn btn-ghost btn-sm" onClick={() => openEditPhase(phase)}>
                            <Edit2 size={12} />
                          </button>
                          <button type="button" className="btn btn-secondary btn-sm" onClick={() => openNewWp(phase.id)}>
                            <Plus size={12} /> WP
                          </button>
                        </>
                      )}
                    </div>
                  </div>

                  {phaseWps.length === 0 ? (
                    <div style={{ padding: 18, fontSize: 12.5, color: 'var(--text-muted)' }}>No work packages in this phase yet.</div>
                  ) : (
                    <ResponsiveTable>
                      <table className="data-table">
                        <thead>
                          <tr>
                            <th>Work Package</th>
                            <th>Owner &amp; Dep.</th>
                            <th>Planned Window</th>
                            <th style={{ textAlign: 'right' }}>Budget</th>
                            <th style={{ textAlign: 'right' }}>Actual + Comm</th>
                            <th style={{ textAlign: 'center' }}>Jobs</th>
                            <th>Progress</th>
                            <th style={{ textAlign: 'right' }}>Actions</th>
                          </tr>
                        </thead>
                        <tbody>
                          {phaseWps.map(wp => {
                            const wst = WP_STATUS_META[wp.status] ?? WP_STATUS_META[0];
                            const isChild = !!wp.parentWorkPackageId;
                            return (
                              <tr key={wp.id}>
                                <td style={{ paddingLeft: isChild ? 30 : 12 }}>
                                  <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                                    {isChild && <span style={{ color: 'var(--text-muted)' }}>↳</span>}
                                    <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', fontSize: 12 }}>{wp.code}</span>
                                    <span style={{ fontWeight: 600 }}>{wp.name}</span>
                                    <span className={`badge ${wst.badge}`} style={{ fontSize: 10 }}>{wst.label}</span>
                                  </div>
                                  {wp.deliverableSummary && (
                                    <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2 }}>{wp.deliverableSummary}</div>
                                  )}
                                </td>
                                <td style={{ fontSize: 12 }}>
                                  <div>{wp.ownerName || 'Unassigned'}</div>
                                  {wp.dependsOnWorkPackageCode && (
                                    <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>After {wp.dependsOnWorkPackageCode}</div>
                                  )}
                                </td>
                                <td style={{ fontSize: 12 }}>{fmtDate(wp.plannedStartDate)} → {fmtDate(wp.plannedEndDate)}</td>
                                <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.revisedTotalBudget ?? 0, 0)}</td>
                                <td style={{ textAlign: 'right', fontSize: 12 }}>
                                  <div>{formatMoney(wp.actualTotalCost ?? 0, 0)} act</div>
                                  {wp.committedCost > 0 && <div style={{ color: 'var(--accent-amber)' }}>{formatMoney(wp.committedCost, 0)} comm</div>}
                                </td>
                                <td style={{ textAlign: 'center' }} className="mono">{wp.linkedJobCardsCount}</td>
                                <td style={{ fontWeight: 600 }}>{Number(wp.calculatedProgressPercent || 0).toFixed(0)}%</td>
                                <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                                  {canEdit && (
                                    <div style={{ display: 'inline-flex', gap: 4 }}>
                                      <button type="button" className="btn btn-secondary btn-sm" onClick={() => setNewJobContext({ open: true, workPackageId: wp.id })}>
                                        <Plus size={11} /> Job
                                      </button>
                                      {!isChild && (
                                        <button type="button" className="btn btn-ghost btn-sm" title="Add sub-package" onClick={() => openNewWp(phase.id, wp.id)}>
                                          +Sub
                                        </button>
                                      )}
                                      <button type="button" className="btn btn-ghost btn-sm" onClick={() => openEditWp(wp)}>
                                        <Edit2 size={12} />
                                      </button>
                                    </div>
                                  )}
                                </td>
                              </tr>
                            );
                          })}
                        </tbody>
                      </table>
                    </ResponsiveTable>
                  )}
                </div>
              );
            })
          )}

          {/* Linked Job Cards Table */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{
              padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
              display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
            }}>
              <div>
                <h3 style={{ fontSize: 14.5, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
                  <Briefcase size={15} color="var(--accent-blue)" /> Linked Execution Job Cards ({jobCards.length})
                </h3>
                <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
                  Supports both equipment-linked workshop jobs and non-equipment project jobs (fabrication, site mobilisation, commissioning).
                </p>
              </div>
              {canEdit && (
                <button type="button" className="btn btn-primary btn-sm" onClick={() => setNewJobContext({ open: true })}>
                  <Plus size={13} /> New Project Job Card
                </button>
              )}
            </div>

            {jobCards.length === 0 ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
                No Job Cards linked to this project yet.
              </div>
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Job #</th>
                      <th>Work Package</th>
                      <th>Equipment / Scope</th>
                      <th>Status</th>
                      <th style={{ textAlign: 'center' }}>Tasks</th>
                      <th style={{ textAlign: 'right' }}>Hours (Log / Est)</th>
                      <th style={{ textAlign: 'right' }}>Accrued Cost</th>
                      <th></th>
                    </tr>
                  </thead>
                  <tbody>
                    {jobCards.map(j => {
                      const js = JOB_STATUS_LABELS[j.status] ?? JOB_STATUS_LABELS[0];
                      return (
                        <tr key={j.id} style={{ cursor: 'pointer' }} onClick={() => router.push(`/dashboard/jobs/${j.id}`)}>
                          <td className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)' }}>{j.jobNumber}</td>
                          <td>{j.workPackageCode ? <span className="badge badge-blue">{j.workPackageCode}</span> : '—'}</td>
                          <td>
                            <div style={{ fontWeight: 600 }}>{j.equipmentName || 'Non-Equipment Project Job'}</div>
                            <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{j.description}</div>
                          </td>
                          <td><span className={`badge ${js.badge}`}>{js.label}</span></td>
                          <td style={{ textAlign: 'center' }} className="mono">{j.completedTasks}/{j.totalTasks}</td>
                          <td style={{ textAlign: 'right' }} className="mono">{Number(j.loggedHours || 0).toFixed(1)} / {Number(j.estimatedLaborHours || 0).toFixed(1)}h</td>
                          <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(j.accruedCost ?? 0, 2)}</td>
                          <td style={{ textAlign: 'right' }}><ArrowUpRight size={13} color="var(--text-muted)" /></td>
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

      {/* ── TAB 3: SCHEDULE TIMELINE & MILESTONES ──────────────────────────────── */}
      {activeTab === 'schedule' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
          {/* Visual Baseline vs. Planned Timeline */}
          <div className="card-elevated" style={{ padding: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14, flexWrap: 'wrap', gap: 10 }}>
              <div>
                <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0 }}>Baseline vs. Planned Schedule</h3>
                <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
                  {timelineBounds
                    ? `Horizon: ${fmtDate(new Date(timelineBounds.min).toISOString())} → ${fmtDate(new Date(timelineBounds.max).toISOString())}`
                    : 'Set planned start and end dates on your Project, Phases, or Work Packages to render the timeline.'}
                </p>
              </div>
              <div style={{ display: 'flex', gap: 14, fontSize: 11.5, color: 'var(--text-secondary)' }}>
                <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}>
                  <span style={{ width: 12, height: 6, borderRadius: 2, background: '#94a3b8', display: 'inline-block' }} /> Baseline 0
                </span>
                <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}>
                  <span style={{ width: 12, height: 6, borderRadius: 2, background: 'var(--accent-blue)', display: 'inline-block' }} /> Current Planned
                </span>
              </div>
            </div>

            {timelineBounds && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                {[
                  { label: `${dossier.projectCode} (Overall)`, blStart: dossier.baselineStartDate, blEnd: dossier.baselineEndDate, plStart: dossier.plannedStartDate, plEnd: dossier.plannedEndDate, bold: true },
                  ...phases.map(p => ({ label: `${p.code} — ${p.name}`, blStart: p.baselineStartDate, blEnd: p.baselineEndDate, plStart: p.plannedStartDate, plEnd: p.plannedEndDate, bold: true })),
                  ...workPackages.map(w => ({ label: `  ↳ ${w.code} — ${w.name}`, blStart: w.baselineStartDate, blEnd: w.baselineEndDate, plStart: w.plannedStartDate, plEnd: w.plannedEndDate, bold: false })),
                ].map((row, idx) => (
                  <div key={idx} style={{ display: 'grid', gridTemplateColumns: '230px 1fr 140px', gap: 12, alignItems: 'center', fontSize: 12 }}>
                    <div style={{ fontWeight: row.bold ? 600 : 400, whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                      {row.label}
                    </div>
                    <div style={{ position: 'relative', height: 20, background: 'var(--bg-subtle)', borderRadius: 4 }}>
                      {renderTimelineBar(row.blStart, row.blEnd, '#94a3b8', 5, 3)}
                      {renderTimelineBar(row.plStart, row.plEnd, 'var(--accent-blue)', 7, 10)}
                    </div>
                    <div style={{ fontSize: 11, color: 'var(--text-muted)', textAlign: 'right' }}>
                      {fmtDate(row.plEnd)}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* Milestones & Deliverable Progress Billing */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{
              padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
              display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
            }}>
              <div>
                <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0 }}>Project Milestones &amp; Progress Billing</h3>
                <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
                  Verify deliverables to mark milestones Achieved, then generate real Progress Invoices directly into Finance.
                </p>
              </div>
              {canEdit && (
                <button type="button" className="btn btn-primary btn-sm" onClick={openNewMilestone}>
                  <Plus size={13} /> Add Milestone
                </button>
              )}
            </div>

            {milestones.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
                No milestones defined yet.
              </div>
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Code &amp; Deliverable</th>
                      <th>Baseline / Planned</th>
                      <th>Actual / Variance</th>
                      <th>Status</th>
                      <th style={{ textAlign: 'right' }}>Billable Amount</th>
                      <th>Invoice</th>
                      <th style={{ textAlign: 'right' }}>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {milestones.map(ms => {
                      const mst = MILESTONE_STATUS_META[ms.status] ?? MILESTONE_STATUS_META[0];
                      return (
                        <tr key={ms.id}>
                          <td>
                            <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', marginRight: 6 }}>{ms.milestoneCode}</span>
                            <strong>{ms.name}</strong>
                            {ms.deliverableDescription && <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{ms.deliverableDescription}</div>}
                          </td>
                          <td style={{ fontSize: 12 }}>
                            <div>Plan: {fmtDate(ms.plannedDate)}</div>
                            {ms.baselineDate && <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>BL0: {fmtDate(ms.baselineDate)}</div>}
                          </td>
                          <td style={{ fontSize: 12 }}>
                            <div>{fmtDate(ms.actualDate)}</div>
                            {ms.varianceDays != null && ms.varianceDays !== 0 && (
                              <span style={{ fontSize: 11, color: ms.varianceDays > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)', fontWeight: 600 }}>
                                {ms.varianceDays > 0 ? `+${ms.varianceDays}d late` : `${ms.varianceDays}d early`}
                              </span>
                            )}
                          </td>
                          <td><span className={`badge ${mst.badge}`}>{mst.label}</span></td>
                          <td style={{ textAlign: 'right', fontWeight: 600 }}>
                            {ms.isBillable ? formatMoney(ms.billingAmount || 0, 2) : <span style={{ color: 'var(--text-muted)', fontWeight: 400 }}>Non-billable</span>}
                          </td>
                          <td>
                            {ms.linkedInvoiceNumber ? (
                              <Link href={`/dashboard/invoices/${ms.linkedInvoiceId}`} className="mono" style={{ color: 'var(--accent-blue)', fontWeight: 600, fontSize: 12 }}>
                                {ms.linkedInvoiceNumber}
                              </Link>
                            ) : '—'}
                          </td>
                          <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                            <div style={{ display: 'inline-flex', gap: 6 }}>
                              {ms.status < 2 && canHoldResume && (
                                <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleVerifyMilestone(ms)}>
                                  <CheckCircle2 size={12} /> Verify
                                </button>
                              )}
                              {ms.status === 2 && ms.isBillable && !ms.linkedInvoiceId && canInvoice && (
                                <button type="button" className="btn btn-primary btn-sm" onClick={() => handleGenerateMilestoneInvoice(ms)}>
                                  <Receipt size={12} /> Bill Milestone
                                </button>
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
        </div>
      )}

      {/* ── TABS 4–7 (GOVERNANCE & COST CONTROL) ──────────────────────────────── */}
      {activeTab === 'procurement' && (
        <ProjectProcurementExpensesTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}
      {activeTab === 'changes' && (
        <ProjectChangeBaselinesTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}
      {activeTab === 'raid' && (
        <ProjectRisksHoldsTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}
      {activeTab === 'documents' && (
        <ProjectDocumentsCloseoutTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}

      {/* ══ MODALS & SLIDE-OVERS ═══════════════════════════════════════════════ */}

      {/* Edit Project SlideOver */}
      <SlideOver open={editProjectOpen} onClose={() => setEditProjectOpen(false)} title="Edit Project Details" width={520}>
        <form onSubmit={handleUpdateProject} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-field">
            <label className="form-label">Project Name *</label>
            <input className="form-input" required value={projectForm.name || ''} onChange={e => setProjectForm({ ...projectForm, name: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Status</label>
              <select className="form-select" value={projectForm.status ?? 0} onChange={e => setProjectForm({ ...projectForm, status: Number(e.target.value) })}>
                <option value={0}>Draft</option>
                <option value={1}>Active</option>
                <option value={3}>Completed</option>
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Progress Method</label>
              <select className="form-select" value={projectForm.progressMethod ?? 0} onChange={e => setProjectForm({ ...projectForm, progressMethod: Number(e.target.value) })}>
                {Object.entries(PROGRESS_METHOD_META).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Project Manager</label>
              <select className="form-select" value={projectForm.projectManagerId || ''} onChange={e => setProjectForm({ ...projectForm, projectManagerId: e.target.value })}>
                <option value="">Unassigned</option>
                {users.map(u => <option key={u.id} value={u.id}>{[u.firstName, u.lastName].filter(Boolean).join(' ') || u.email}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Service Contract</label>
              <select className="form-select" value={projectForm.contractId || ''} onChange={e => setProjectForm({ ...projectForm, contractId: e.target.value })}>
                <option value="">None</option>
                {contracts.filter(c => c.customerId === dossier.customerId).map(c => <option key={c.id} value={c.id}>{c.contractNumber || `CTR-${c.id}`} — {c.title}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Planned Start</label>
              <input type="date" className="form-input" value={projectForm.plannedStartDate || ''} onChange={e => setProjectForm({ ...projectForm, plannedStartDate: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Planned End</label>
              <input type="date" className="form-input" value={projectForm.plannedEndDate || ''} onChange={e => setProjectForm({ ...projectForm, plannedEndDate: e.target.value })} />
            </div>
          </div>
          {!dossier.isBaselined && (
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Original Cost Budget</label>
                <input type="number" step="0.01" className="form-input" value={projectForm.originalBudget || ''} onChange={e => setProjectForm({ ...projectForm, originalBudget: e.target.value })} />
              </div>
              <div className="form-field">
                <label className="form-label">Contract Value</label>
                <input type="number" step="0.01" className="form-input" value={projectForm.contractValue || ''} onChange={e => setProjectForm({ ...projectForm, contractValue: e.target.value })} />
              </div>
            </div>
          )}
          <div className="form-field">
            <label className="form-label">Scope Statement</label>
            <textarea className="form-textarea" rows={3} value={projectForm.scopeStatement || ''} onChange={e => setProjectForm({ ...projectForm, scopeStatement: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setEditProjectOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save Changes'}</button>
          </div>
        </form>
      </SlideOver>

      {/* Add / Edit Phase SlideOver */}
      <SlideOver open={phaseDrawerOpen} onClose={() => setPhaseDrawerOpen(false)} title={editingPhase ? `Edit Phase ${editingPhase.code}` : 'Add Project Phase'} width={480}>
        <form onSubmit={handleSavePhase} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Phase Code *</label>
              <input className="form-input" required value={phaseForm.code || ''} onChange={e => setPhaseForm({ ...phaseForm, code: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Sequence</label>
              <input type="number" min="1" className="form-input" value={phaseForm.sequence ?? 1} onChange={e => setPhaseForm({ ...phaseForm, sequence: Number(e.target.value) })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Phase Name *</label>
            <input className="form-input" required placeholder="e.g. Phase 1: Disassembly & Diagnostics" value={phaseForm.name || ''} onChange={e => setPhaseForm({ ...phaseForm, name: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Depends On Phase</label>
              <select className="form-select" value={phaseForm.dependsOnPhaseId || ''} onChange={e => setPhaseForm({ ...phaseForm, dependsOnPhaseId: e.target.value })}>
                <option value="">None</option>
                {phases.filter(p => p.id !== editingPhase?.id).map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Status</label>
              <select className="form-select" value={phaseForm.status ?? 0} onChange={e => setPhaseForm({ ...phaseForm, status: Number(e.target.value) })}>
                {Object.entries(WP_STATUS_META).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Planned Start</label>
              <input type="date" className="form-input" value={phaseForm.plannedStartDate || ''} onChange={e => setPhaseForm({ ...phaseForm, plannedStartDate: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Planned End</label>
              <input type="date" className="form-input" value={phaseForm.plannedEndDate || ''} onChange={e => setPhaseForm({ ...phaseForm, plannedEndDate: e.target.value })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Phase Budget Allocation</label>
            <input type="number" step="0.01" className="form-input" value={phaseForm.originalBudget || '0'} onChange={e => setPhaseForm({ ...phaseForm, originalBudget: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setPhaseDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save Phase'}</button>
          </div>
        </form>
      </SlideOver>

      {/* Add / Edit Work Package SlideOver */}
      <SlideOver open={wpDrawerOpen} onClose={() => setWpDrawerOpen(false)} title={editingWp ? `Edit ${editingWp.code}` : 'Add Work Package'} width={540}>
        <form onSubmit={handleSaveWp} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Phase *</label>
              <select className="form-select" required value={wpForm.projectPhaseId || ''} onChange={e => setWpForm({ ...wpForm, projectPhaseId: e.target.value })}>
                <option value="">Select phase…</option>
                {phases.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Parent Package (Sub-WBS)</label>
              <select className="form-select" value={wpForm.parentWorkPackageId || ''} onChange={e => setWpForm({ ...wpForm, parentWorkPackageId: e.target.value })}>
                <option value="">Top-level package</option>
                {workPackages.filter(w => w.id !== editingWp?.id && !w.parentWorkPackageId).map(w => (
                  <option key={w.id} value={w.id}>{w.code} — {w.name}</option>
                ))}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">WBS Code *</label>
              <input className="form-input" required value={wpForm.code || ''} onChange={e => setWpForm({ ...wpForm, code: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Status</label>
              <select className="form-select" value={wpForm.status ?? 0} onChange={e => setWpForm({ ...wpForm, status: Number(e.target.value) })}>
                {Object.entries(WP_STATUS_META).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
              </select>
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Work Package Name *</label>
            <input className="form-input" required placeholder="e.g. Hydraulic Cylinder Refurbishment & Bench Testing" value={wpForm.name || ''} onChange={e => setWpForm({ ...wpForm, name: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Owner / Lead</label>
              <select className="form-select" value={wpForm.ownerId || ''} onChange={e => setWpForm({ ...wpForm, ownerId: e.target.value })}>
                <option value="">Unassigned</option>
                {users.map(u => <option key={u.id} value={u.id}>{[u.firstName, u.lastName].filter(Boolean).join(' ') || u.email}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Predecessor Package</label>
              <select className="form-select" value={wpForm.dependsOnWorkPackageId || ''} onChange={e => setWpForm({ ...wpForm, dependsOnWorkPackageId: e.target.value })}>
                <option value="">None</option>
                {workPackages.filter(w => w.id !== editingWp?.id).map(w => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Planned Hours *</label>
              <input type="number" step="0.5" min="0" className="form-input" value={wpForm.plannedHours || '0'} onChange={e => setWpForm({ ...wpForm, plannedHours: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Manual % Complete <span style={{ fontSize: 10.5, color: 'var(--text-muted)' }}>(if non-job WP)</span></label>
              <input type="number" step="1" min="0" max="100" className="form-input" placeholder="Auto from jobs" value={wpForm.manualPercentComplete || ''} onChange={e => setWpForm({ ...wpForm, manualPercentComplete: e.target.value })} />
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Labour Budget</label>
              <input type="number" step="0.01" className="form-input" value={wpForm.budgetLabour || '0'} onChange={e => setWpForm({ ...wpForm, budgetLabour: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Materials Budget</label>
              <input type="number" step="0.01" className="form-input" value={wpForm.budgetMaterials || '0'} onChange={e => setWpForm({ ...wpForm, budgetMaterials: e.target.value })} />
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Subcontracting Budget</label>
              <input type="number" step="0.01" className="form-input" value={wpForm.budgetSubcontracting || '0'} onChange={e => setWpForm({ ...wpForm, budgetSubcontracting: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Expenses Budget</label>
              <input type="number" step="0.01" className="form-input" value={wpForm.budgetExpenses || '0'} onChange={e => setWpForm({ ...wpForm, budgetExpenses: e.target.value })} />
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Planned Start</label>
              <input type="date" className="form-input" value={wpForm.plannedStartDate || ''} onChange={e => setWpForm({ ...wpForm, plannedStartDate: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Planned End</label>
              <input type="date" className="form-input" value={wpForm.plannedEndDate || ''} onChange={e => setWpForm({ ...wpForm, plannedEndDate: e.target.value })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Deliverable Summary</label>
            <input className="form-input" value={wpForm.deliverableSummary || ''} onChange={e => setWpForm({ ...wpForm, deliverableSummary: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setWpDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save Work Package'}</button>
          </div>
        </form>
      </SlideOver>

      {/* Add Milestone SlideOver */}
      <SlideOver open={msDrawerOpen} onClose={() => setMsDrawerOpen(false)} title="Add Project Milestone" width={480}>
        <form onSubmit={handleSaveMilestone} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Milestone Code *</label>
              <input className="form-input" required value={msForm.milestoneCode || ''} onChange={e => setMsForm({ ...msForm, milestoneCode: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Planned Date *</label>
              <input type="date" required className="form-input" value={msForm.plannedDate || ''} onChange={e => setMsForm({ ...msForm, plannedDate: e.target.value })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Milestone Name *</label>
            <input className="form-input" required placeholder="e.g. Powertrain Bench Test Sign-Off" value={msForm.name || ''} onChange={e => setMsForm({ ...msForm, name: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Phase</label>
              <select className="form-select" value={msForm.projectPhaseId || ''} onChange={e => setMsForm({ ...msForm, projectPhaseId: e.target.value })}>
                <option value="">None</option>
                {phases.map(p => <option key={p.id} value={p.id}>{p.code} — {p.name}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Work Package</label>
              <select className="form-select" value={msForm.workPackageId || ''} onChange={e => setMsForm({ ...msForm, workPackageId: e.target.value })}>
                <option value="">None</option>
                {workPackages.map(w => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}
              </select>
            </div>
          </div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={!!msForm.isBillable} onChange={e => setMsForm({ ...msForm, isBillable: e.target.checked })} />
            <span>Billable Progress Milestone (eligible for direct Invoice generation upon verification)</span>
          </label>
          {msForm.isBillable && (
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Billing Amount (Subtotal) *</label>
                <input type="number" step="0.01" required className="form-input" value={msForm.billingAmount || ''} onChange={e => setMsForm({ ...msForm, billingAmount: e.target.value })} />
              </div>
              <div className="form-field">
                <label className="form-label">% of Contract</label>
                <input type="number" step="0.1" className="form-input" value={msForm.billingPercent || ''} onChange={e => setMsForm({ ...msForm, billingPercent: e.target.value })} />
              </div>
            </div>
          )}
          <div className="form-field">
            <label className="form-label">Deliverable / Acceptance Criteria</label>
            <textarea className="form-textarea" rows={2} value={msForm.deliverableDescription || ''} onChange={e => setMsForm({ ...msForm, deliverableDescription: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setMsDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save Milestone'}</button>
          </div>
        </form>
      </SlideOver>

      {/* Hold Project Modal */}
      <Modal open={holdModalOpen} onClose={() => setHoldModalOpen(false)} title="Place Project On Hold" subtitle="Record an auditable suspension event without losing project history." width={460}>
        <form onSubmit={handleHoldProject} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-field">
            <label className="form-label">Hold Initiated By</label>
            <select className="form-select" value={holdForm.initiatedBy} onChange={e => setHoldForm({ ...holdForm, initiatedBy: Number(e.target.value) })}>
              {Object.entries(HOLD_INITIATOR_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Reason for Hold *</label>
            <textarea className="form-textarea" required rows={3} placeholder="e.g. Client site shutdown awaiting mine access permit" value={holdForm.reason} onChange={e => setHoldForm({ ...holdForm, reason: e.target.value })} />
          </div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={holdForm.cascadeHoldActiveJobCards} onChange={e => setHoldForm({ ...holdForm, cascadeHoldActiveJobCards: e.target.checked })} />
            <span>Cascade hold status to active/scheduled linked Job Cards</span>
          </label>
          <div style={{ display: 'flex', gap: 10, marginTop: 6 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setHoldModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Holding…' : 'Confirm Hold'}</button>
          </div>
        </form>
      </Modal>

      {/* Resume Project Modal */}
      <Modal open={resumeModalOpen} onClose={() => setResumeModalOpen(false)} title="Resume Project" subtitle="Restore project to Active status while keeping Baseline 0 dates intact." width={460}>
        <form onSubmit={handleResumeProject} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-field">
            <label className="form-label">Resume Notes</label>
            <textarea className="form-textarea" rows={2} placeholder="e.g. Client access cleared; resuming assembly schedule" value={resumeForm.resumeNotes} onChange={e => setResumeForm({ ...resumeForm, resumeNotes: e.target.value })} />
          </div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={resumeForm.shiftPlannedScheduleByHoldDays} onChange={e => setResumeForm({ ...resumeForm, shiftPlannedScheduleByHoldDays: e.target.checked })} />
            <span>Shift working Planned End Dates by hold duration (preserves Baseline 0)</span>
          </label>
          <div className="form-field">
            <label className="form-label">Custom Schedule Shift Days <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(optional override)</span></label>
            <input type="number" min="0" className="form-input" placeholder="Auto = elapsed hold days" value={resumeForm.customShiftDays} onChange={e => setResumeForm({ ...resumeForm, customShiftDays: e.target.value })} />
          </div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={resumeForm.resumeHeldJobCards} onChange={e => setResumeForm({ ...resumeForm, resumeHeldJobCards: e.target.checked })} />
            <span>Restore held linked Job Cards back to Scheduled</span>
          </label>
          <div style={{ display: 'flex', gap: 10, marginTop: 6 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setResumeModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Resuming…' : 'Resume Project'}</button>
          </div>
        </form>
      </Modal>

      {/* ETC / EAC Override Modal */}
      <Modal open={etcModalOpen} onClose={() => setEtcModalOpen(false)} title="Estimate-to-Complete (ETC) Forecast Override" subtitle="Leave blank to revert to automatic CPI / Budget-Remaining forecast." width={440}>
        <form onSubmit={handleSaveEtc} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-field">
            <label className="form-label">Manual Estimate-to-Complete (ETC)</label>
            <input type="number" step="0.01" min="0" className="form-input" placeholder="Leave blank for automatic EAC" value={etcForm.manualEstimateToComplete} onChange={e => setEtcForm({ ...etcForm, manualEstimateToComplete: e.target.value })} />
          </div>
          <div className="form-field">
            <label className="form-label">Forecast Basis / PM Notes</label>
            <textarea className="form-textarea" rows={3} placeholder="Document assumptions behind the revised cost-to-complete forecast…" value={etcForm.etcOverrideNotes} onChange={e => setEtcForm({ ...etcForm, etcOverrideNotes: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setEtcModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Update Forecast'}</button>
          </div>
        </form>
      </Modal>

      {/* Create Linked Job Card Modal (reuses existing JobCardForm pre-bound to Project & Work Package) */}
      <Modal
        open={newJobContext.open}
        onClose={() => setNewJobContext({ open: false })}
        title={`New Job Card for ${dossier.projectCode}`}
        subtitle="Creates an authoritative Job Card linked directly to this Project (equipment optional for fabrication/site work)."
        width={650}
      >
        <JobCardForm
          defaultProjectId={dossier.id}
          defaultWorkPackageId={newJobContext.workPackageId}
          defaultCustomerId={dossier.customerId}
          onSuccess={() => {
            setNewJobContext({ open: false });
            loadDossier();
          }}
          onCancel={() => setNewJobContext({ open: false })}
        />
      </Modal>
    </div>
  );
}
