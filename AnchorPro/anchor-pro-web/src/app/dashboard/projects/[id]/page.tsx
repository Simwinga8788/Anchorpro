'use client';

import React, { useEffect, useState, useMemo, useCallback } from 'react';
import { useParams, useRouter } from 'next/navigation';
import Link from 'next/link';
import {
  ArrowLeft, Lock, PauseCircle, PlayCircle, Download, Edit2,
  Plus, Layers, Calendar, CheckCircle2, Receipt, TrendingUp,
  Briefcase, ShoppingCart, ShieldAlert, FileText, Calculator,
  ArrowUpRight, FileSpreadsheet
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
  ProjectGovernanceHubTab,
  ProjectDocumentsCloseoutTab,
} from '@/components/projects/ProjectGovernanceTabs';

type ProjectTab = 'overview' | 'work' | 'costs' | 'governance' | 'documents';
type WorkSubTab = 'wbs' | 'jobs' | 'schedule';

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
  const [workSub, setWorkSub] = useState<WorkSubTab>('wbs');
  const [exporting, setExporting] = useState(false);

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

  const handleExportExcel = async () => {
    setExporting(true);
    try {
      const res = await fetch(projectsApi.exportExcelUrl(projectId), { credentials: 'include' });
      if (!res.ok) throw new Error('Export failed');
      const blob = await res.blob();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `${dossier?.projectCode || `project-${projectId}`}-cost-control.xlsx`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.URL.revokeObjectURL(url);
      toast.success('Excel report downloaded.');
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setExporting(false);
    }
  };

  const handleFreezeBaseline = async () => {
    if (!confirm('Freeze Baseline 0? Original budget and dates will be locked, and future changes will require Change Requests.')) return;
    setSaving(true);
    try {
      await projectsApi.freezeBaseline(projectId, { name: 'Baseline 0 (Approved)', reason: 'Initial project baseline approval' });
      toast.success('Baseline 0 frozen and project activated.');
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
      actualStartDate: fmtDateInput(dossier.actualStartDate),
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
        actualStartDate: projectForm.actualStartDate ? new Date(projectForm.actualStartDate).toISOString() : null,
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
      toast.success('Project placed On Hold.');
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
      toast.success('Project resumed.');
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
      toast.success('Forecast updated.');
      setEtcModalOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const openNewPhase = () => {
    const seq = (dossier.phases?.length || 0) + 1;
    setEditingPhase(null);
    setPhaseForm({
      code: `P${seq}`, name: '', description: '', sequence: seq, dependsOnPhaseId: '',
      plannedStartDate: fmtDateInput(dossier.plannedStartDate), plannedEndDate: fmtDateInput(dossier.plannedEndDate),
      actualStartDate: '',
      originalBudget: '0', status: 0,
    });
    setPhaseDrawerOpen(true);
  };

  const openEditPhase = (p: any) => {
    setEditingPhase(p);
    setPhaseForm({
      code: p.code, name: p.name, description: p.description || '', sequence: p.sequence,
      dependsOnPhaseId: p.dependsOnPhaseId ? String(p.dependsOnPhaseId) : '',
      plannedStartDate: fmtDateInput(p.plannedStartDate), plannedEndDate: fmtDateInput(p.plannedEndDate),
      actualStartDate: fmtDateInput(p.actualStartDate),
      originalBudget: String(p.originalBudget ?? 0), status: p.status ?? 0,
    });
    setPhaseDrawerOpen(true);
  };

  const handleSavePhase = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload = {
        code: phaseForm.code.trim(), name: phaseForm.name.trim(), description: phaseForm.description?.trim() || null,
        sequence: Number(phaseForm.sequence) || 1, dependsOnPhaseId: phaseForm.dependsOnPhaseId ? Number(phaseForm.dependsOnPhaseId) : null,
        plannedStartDate: phaseForm.plannedStartDate ? new Date(phaseForm.plannedStartDate).toISOString() : null,
        plannedEndDate: phaseForm.plannedEndDate ? new Date(phaseForm.plannedEndDate).toISOString() : null,
        actualStartDate: phaseForm.actualStartDate ? new Date(phaseForm.actualStartDate).toISOString() : null,
        originalBudget: parseFloat(phaseForm.originalBudget) || 0, status: Number(phaseForm.status),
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

  const openNewWp = (phaseId?: number, parentWpId?: number) => {
    const defaultPhaseId = phaseId || dossier.phases?.[0]?.id || '';
    const count = (dossier.workPackages?.length || 0) + 1;
    setEditingWp(null);
    setWpForm({
      projectPhaseId: String(defaultPhaseId), parentWorkPackageId: parentWpId ? String(parentWpId) : '',
      code: `WP-${String(count).padStart(2, '0')}`, name: '', description: '', deliverableSummary: '',
      ownerId: '', dependsOnWorkPackageId: '', plannedHours: '40', weightPercent: '',
      budgetLabour: '0', budgetMaterials: '0', budgetSubcontracting: '0', budgetExpenses: '0',
      plannedStartDate: fmtDateInput(dossier.plannedStartDate), plannedEndDate: fmtDateInput(dossier.plannedEndDate),
      actualStartDate: '',
      manualPercentComplete: '', status: 0,
    });
    setWpDrawerOpen(true);
  };

  const openEditWp = (wp: any) => {
    setEditingWp(wp);
    setWpForm({
      projectPhaseId: String(wp.projectPhaseId), parentWorkPackageId: wp.parentWorkPackageId ? String(wp.parentWorkPackageId) : '',
      code: wp.code, name: wp.name, description: wp.description || '', deliverableSummary: wp.deliverableSummary || '',
      ownerId: wp.ownerId || '', dependsOnWorkPackageId: wp.dependsOnWorkPackageId ? String(wp.dependsOnWorkPackageId) : '',
      plannedHours: String(wp.plannedHours ?? 0), weightPercent: wp.weightPercent != null ? String(wp.weightPercent) : '',
      budgetLabour: String(wp.originalBudgetLabour ?? 0), budgetMaterials: String(wp.originalBudgetMaterials ?? 0),
      budgetSubcontracting: String(wp.originalBudgetSubcontracting ?? 0), budgetExpenses: String(wp.originalBudgetExpenses ?? 0),
      plannedStartDate: fmtDateInput(wp.plannedStartDate), plannedEndDate: fmtDateInput(wp.plannedEndDate),
      actualStartDate: fmtDateInput(wp.actualStartDate),
      manualPercentComplete: wp.manualPercentComplete != null ? String(wp.manualPercentComplete) : '', status: wp.status ?? 0,
    });
    setWpDrawerOpen(true);
  };

  const handleSaveWp = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!wpForm.projectPhaseId) {
      toast.error('Create a Phase first.');
      return;
    }
    setSaving(true);
    try {
      const payload = {
        projectPhaseId: Number(wpForm.projectPhaseId),
        parentWorkPackageId: wpForm.parentWorkPackageId ? Number(wpForm.parentWorkPackageId) : null,
        code: wpForm.code.trim(), name: wpForm.name.trim(), description: wpForm.description?.trim() || null,
        deliverableSummary: wpForm.deliverableSummary?.trim() || null, ownerId: wpForm.ownerId || null,
        dependsOnWorkPackageId: wpForm.dependsOnWorkPackageId ? Number(wpForm.dependsOnWorkPackageId) : null,
        plannedHours: parseFloat(wpForm.plannedHours) || 0,
        weightPercent: wpForm.weightPercent !== '' ? parseFloat(wpForm.weightPercent) : null,
        budgetLabour: parseFloat(wpForm.budgetLabour) || 0, budgetMaterials: parseFloat(wpForm.budgetMaterials) || 0,
        budgetSubcontracting: parseFloat(wpForm.budgetSubcontracting) || 0, budgetExpenses: parseFloat(wpForm.budgetExpenses) || 0,
        plannedStartDate: wpForm.plannedStartDate ? new Date(wpForm.plannedStartDate).toISOString() : null,
        plannedEndDate: wpForm.plannedEndDate ? new Date(wpForm.plannedEndDate).toISOString() : null,
        actualStartDate: wpForm.actualStartDate ? new Date(wpForm.actualStartDate).toISOString() : null,
        manualPercentComplete: wpForm.manualPercentComplete !== '' ? parseFloat(wpForm.manualPercentComplete) : null,
        status: Number(wpForm.status),
      };
      if (editingWp) {
        await projectsApi.updateWorkPackage(editingWp.id, payload);
        toast.success(`${payload.code} updated.`);
      } else {
        await projectsApi.createWorkPackage(projectId, payload);
        toast.success(`${payload.code} added.`);
      }
      setWpDrawerOpen(false);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const openNewMilestone = () => {
    const seq = (dossier.milestones?.length || 0) + 1;
    setMsForm({
      milestoneCode: `M${seq}`, name: '', deliverableDescription: '',
      projectPhaseId: dossier.phases?.[0]?.id ? String(dossier.phases[0].id) : '', workPackageId: '',
      sequence: seq, plannedDate: fmtDateInput(dossier.plannedEndDate) || new Date().toISOString().slice(0, 10),
      isBillable: true, billingAmount: '', billingPercent: '',
    });
    setMsDrawerOpen(true);
  };

  const handleSaveMilestone = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      await projectsApi.createMilestone(projectId, {
        milestoneCode: msForm.milestoneCode.trim(), name: msForm.name.trim(),
        deliverableDescription: msForm.deliverableDescription?.trim() || null,
        projectPhaseId: msForm.projectPhaseId ? Number(msForm.projectPhaseId) : null,
        workPackageId: msForm.workPackageId ? Number(msForm.workPackageId) : null,
        sequence: Number(msForm.sequence) || 1, plannedDate: new Date(msForm.plannedDate).toISOString(),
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
    const notes = prompt(`Verification notes for ${ms.milestoneCode}:`, 'Deliverable accepted.');
    if (notes === null) return;
    try {
      await projectsApi.verifyMilestone(ms.id, { acceptanceNotes: notes });
      toast.success(`${ms.milestoneCode} verified.`);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleGenerateMilestoneInvoice = async (ms: any) => {
    if (!confirm(`Generate invoice for ${ms.milestoneCode} (${formatMoney(ms.billingAmount || 0, 2)})?`)) return;
    try {
      const inv = await projectsApi.generateMilestoneInvoice(ms.id, { notes: `${dossier.projectCode} — ${ms.milestoneCode}: ${ms.name}` });
      toast.success(`Invoice ${inv.invoiceNumber} created.`);
      await loadDossier();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const timelineBounds = useMemo(() => {
    if (!dossier) return null;
    const dates: number[] = [];
    const push = (d?: string | null) => {
      if (d) { const ts = new Date(d).getTime(); if (!Number.isNaN(ts)) dates.push(ts); }
    };
    push(dossier.baselineStartDate); push(dossier.baselineEndDate);
    push(dossier.plannedStartDate); push(dossier.plannedEndDate);
    (dossier.phases || []).forEach((p: any) => { push(p.baselineStartDate); push(p.baselineEndDate); push(p.plannedStartDate); push(p.plannedEndDate); });
    (dossier.workPackages || []).forEach((w: any) => { push(w.baselineStartDate); push(w.baselineEndDate); push(w.plannedStartDate); push(w.plannedEndDate); });
    if (dates.length < 2) return null;
    const min = Math.min(...dates);
    const max = Math.max(...dates);
    return { min, max, span: Math.max(86400000, max - min) };
  }, [dossier]);

  if (loading) {
    return <div className="animate-in card-elevated" style={{ padding: 24 }}><TableSkeleton rows={6} cols={5} /></div>;
  }

  if (error || !dossier) {
    return (
      <div className="animate-in">
        <div style={{ marginBottom: 14 }}>
          <Link href="/dashboard/projects" className="btn btn-secondary btn-sm"><ArrowLeft size={13} /> Projects</Link>
        </div>
        <ErrorState message={error || 'Project not found.'} onRetry={loadDossier} />
      </div>
    );
  }

  const fin = dossier.financials || {};
  const prog = dossier.progress || {};
  const st = PROJECT_STATUS_META[dossier.status] ?? PROJECT_STATUS_META[0];
  const phases: any[] = dossier.phases || [];
  const workPackages: any[] = dossier.workPackages || [];
  const milestones: any[] = dossier.milestones || [];
  const jobCards: any[] = dossier.jobCards || [];

  const tabs: { key: ProjectTab; label: string; icon: React.ReactNode; count?: number }[] = [
    { key: 'overview',   label: 'Overview',            icon: <TrendingUp size={14} /> },
    { key: 'work',       label: 'Work & Schedule',     icon: <Layers size={14} />,       count: workPackages.length },
    { key: 'costs',      label: 'Costs',               icon: <ShoppingCart size={14} />, count: (dossier.procurementLines?.length || 0) + (dossier.expenses?.length || 0) },
    { key: 'governance', label: 'Changes & Risks',     icon: <ShieldAlert size={14} />,  count: (dossier.changeRequests?.length || 0) + (dossier.risksAndIssues?.length || 0) },
    { key: 'documents',  label: 'Documents & Closeout',icon: <FileText size={14} />,     count: dossier.documents?.length || 0 },
  ];

  const renderTimelineBar = (start?: string | null, end?: string | null, color = 'var(--accent-blue)', height = 7, top = 0) => {
    if (!timelineBounds || !start || !end) return null;
    const s = new Date(start).getTime();
    const e = new Date(end).getTime();
    if (Number.isNaN(s) || Number.isNaN(e)) return null;
    const leftPct = Math.max(0, Math.min(98, ((s - timelineBounds.min) / timelineBounds.span) * 100));
    const widthPct = Math.max(2, Math.min(100 - leftPct, ((Math.max(e, s + 86400000) - s) / timelineBounds.span) * 100));
    return <div style={{ position: 'absolute', left: `${leftPct}%`, width: `${widthPct}%`, top, height, borderRadius: 4, background: color }} />;
  };

  return (
    <div className="animate-in" style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* Clean Header */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 16, flexWrap: 'wrap' }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginBottom: 6, flexWrap: 'wrap' }}>
            <Link href="/dashboard/projects" style={{ fontSize: 12.5, color: 'var(--text-muted)', display: 'inline-flex', alignItems: 'center', gap: 4, textDecoration: 'none' }}>
              <ArrowLeft size={13} /> Projects
            </Link>
            <span style={{ color: 'var(--border-default)' }}>/</span>
            <span className="mono" style={{ fontSize: 12.5, fontWeight: 700, color: 'var(--accent-blue)' }}>{dossier.projectCode}</span>
            <span className={`badge ${st.badge}`}>{st.label}</span>
            {dossier.isBaselined && <span className="badge badge-muted">BL-{dossier.currentBaselineNumber}</span>}
          </div>
          <h1 className="page-title" style={{ margin: 0 }}>{dossier.name}</h1>
          <div style={{ fontSize: 13, color: 'var(--text-secondary)', marginTop: 4 }}>
            {dossier.customerName}
            {dossier.projectManagerName ? ` · ${dossier.projectManagerName}` : ''}
            {` · ${fmtDate(dossier.plannedStartDate)} – ${fmtDate(dossier.plannedEndDate)}`}
            {dossier.actualStartDate ? ` · Started ${fmtDate(dossier.actualStartDate)}` : ''}
            {dossier.scheduleVarianceDays ? (
              <span style={{ marginLeft: 6, fontWeight: 600, color: dossier.scheduleVarianceDays > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                ({dossier.scheduleVarianceDays > 0 ? `+${dossier.scheduleVarianceDays}d` : `${dossier.scheduleVarianceDays}d`})
              </span>
            ) : null}
          </div>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          {!dossier.isBaselined && canBaseline && dossier.status < 4 && (
            <button type="button" className="btn btn-primary btn-sm" onClick={handleFreezeBaseline} disabled={saving}>
              <Lock size={13} /> Freeze Baseline 0
            </button>
          )}
          {dossier.status === 1 && canHoldResume && (
            <button type="button" className="btn btn-secondary btn-sm" onClick={() => setHoldModalOpen(true)}>
              <PauseCircle size={13} /> Hold
            </button>
          )}
          {dossier.status === 2 && canHoldResume && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setResumeModalOpen(true)}>
              <PlayCircle size={13} /> Resume
            </button>
          )}
          <button type="button" className="btn btn-secondary btn-sm" onClick={handleExportExcel} disabled={exporting}>
            <FileSpreadsheet size={13} /> {exporting ? 'Exporting…' : 'Export Excel'}
          </button>
          {canEdit && dossier.status !== 4 && (
            <button type="button" className="btn btn-secondary btn-sm" onClick={openEditProject}>
              <Edit2 size={13} /> Edit
            </button>
          )}
        </div>
      </div>

      {/* Hold Banner (only when actively On Hold) */}
      {dossier.activeHold && (
        <div style={{
          padding: '10px 14px', borderRadius: 8, background: '#FFFBEB', border: '1px solid #FDE68A',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12, flexWrap: 'wrap',
        }}>
          <div style={{ fontSize: 13, color: '#92400E', display: 'flex', alignItems: 'center', gap: 8 }}>
            <PauseCircle size={16} color="#D97706" />
            <span><strong>On Hold ({dossier.activeHold.durationDays}d)</strong> — {dossier.activeHold.reason}</span>
          </div>
          {canHoldResume && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setResumeModalOpen(true)}>
              <PlayCircle size={13} /> Resume Project
            </button>
          )}
        </div>
      )}

      {/* 4 Clean Executive KPI Cards (single crisp row) */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(4, minmax(0, 1fr))', gap: 14 }}>
        <div className="stat-card">
          <div className="stat-label">Revised Budget</div>
          <div className="stat-value">{formatMoney(fin.revisedBudget ?? 0, 0)}</div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
            Original {formatMoney(fin.originalBudget ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Cost Exposure</div>
          <div className="stat-value" style={{ color: (fin.totalExposure ?? 0) > (fin.revisedBudget ?? 0) && (fin.revisedBudget ?? 0) > 0 ? 'var(--accent-rose)' : 'var(--text-primary)' }}>
            {formatMoney(fin.totalExposure ?? 0, 0)}
          </div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
            Actual {formatMoney(fin.totalActualCost ?? 0, 0)} · Comm {formatMoney(fin.totalCommittedCost ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Invoiced vs. Cash</div>
          <div className="stat-value" style={{ color: 'var(--accent-emerald)' }}>
            {formatMoney(fin.netInvoicedRevenue ?? 0, 0)}
          </div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
            Cash {formatMoney(fin.cashReceived ?? 0, 0)} · AR {formatMoney(fin.outstandingReceivables ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <div className="stat-label">Progress &amp; Forecast</div>
            {canEdit && (
              <button
                type="button"
                className="btn btn-ghost btn-sm"
                style={{ padding: '0 4px', fontSize: 11 }}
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
          </div>
          <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 4 }}>
            EAC {formatMoney(fin.forecastAtCompletion ?? 0, 0)}
          </div>
        </div>
      </div>

      {/* 5 Clean Primary Tabs */}
      <div style={{ display: 'flex', gap: 6, borderBottom: '1px solid var(--border-subtle)', overflowX: 'auto' }}>
        {tabs.map(tab => (
          <button
            key={tab.key}
            type="button"
            onClick={() => setActiveTab(tab.key)}
            style={{
              display: 'inline-flex', alignItems: 'center', gap: 7,
              padding: '10px 16px', background: 'none', border: 'none', cursor: 'pointer',
              fontSize: 13.5, whiteSpace: 'nowrap',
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
                borderRadius: 10, fontSize: 11, fontWeight: 700, padding: '1px 7px',
              }}>
                {tab.count}
              </span>
            )}
          </button>
        ))}
      </div>

      {/* ── TAB 1: OVERVIEW ───────────────────────────────────────────────────── */}
      {activeTab === 'overview' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          {/* Work Package Summary Table */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <h3 style={{ fontSize: 14.5, fontWeight: 700, margin: 0 }}>Work Packages</h3>
              <button type="button" className="btn btn-ghost btn-sm" onClick={() => { setActiveTab('work'); setWorkSub('wbs'); }}>
                Manage WBS <ArrowUpRight size={13} />
              </button>
            </div>
            {workPackages.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>No Work Packages yet.</div>
            ) : (
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Work Package</th>
                      <th>Phase</th>
                      <th style={{ textAlign: 'right' }}>Budget</th>
                      <th style={{ textAlign: 'right' }}>Committed</th>
                      <th style={{ textAlign: 'right' }}>Actual</th>
                      <th style={{ textAlign: 'right' }}>Remaining</th>
                      <th style={{ width: 140 }}>Progress</th>
                    </tr>
                  </thead>
                  <tbody>
                    {workPackages.map(wp => (
                      <tr key={wp.id}>
                        <td>
                          <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', marginRight: 8 }}>{wp.code}</span>
                          <span style={{ fontWeight: 600 }}>{wp.name}</span>
                        </td>
                        <td style={{ color: 'var(--text-muted)' }}>{wp.phaseCode}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.revisedTotalBudget ?? 0, 0)}</td>
                        <td style={{ textAlign: 'right', color: wp.committedCost > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' }}>{formatMoney(wp.committedCost ?? 0, 0)}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.actualTotalCost ?? 0, 0)}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600, color: (wp.remainingBudget ?? 0) < 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                          {formatMoney(wp.remainingBudget ?? 0, 0)}
                        </td>
                        <td>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                            <div style={{ flex: 1, height: 6, background: 'var(--bg-subtle)', borderRadius: 3 }}>
                              <div style={{ width: `${Math.min(100, wp.calculatedProgressPercent || 0)}%`, height: '100%', background: 'var(--accent-blue)', borderRadius: 3 }} />
                            </div>
                            <span className="mono" style={{ fontSize: 11.5, width: 34, textAlign: 'right' }}>{Number(wp.calculatedProgressPercent || 0).toFixed(0)}%</span>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </ResponsiveTable>
            )}
          </div>

          {/* 2-Column Financial Snapshot */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: 16 }}>
            <div className="card-elevated" style={{ padding: 18 }}>
              <h3 style={{ fontSize: 14, fontWeight: 700, margin: '0 0 12px' }}>Cost Breakdown</h3>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8, fontSize: 13 }}>
                {[
                  { label: 'Labour',            val: fin.actualLabourCost },
                  { label: 'Inventory Parts',   val: fin.actualMaterialsCost },
                  { label: 'Direct Purchases',  val: fin.actualDirectPurchaseCost },
                  { label: 'Subcontracting',    val: fin.actualSubcontractingCost },
                  { label: 'Expenses & Splits', val: (fin.actualDirectExpensesCost || 0) + (fin.actualAllocatedExpensesCost || 0) },
                ].map(r => (
                  <div key={r.label} style={{ display: 'flex', justifyContent: 'space-between', padding: '6px 0', borderBottom: '1px solid var(--border-subtle)' }}>
                    <span style={{ color: 'var(--text-secondary)' }}>{r.label}</span>
                    <strong>{formatMoney(r.val ?? 0, 2)}</strong>
                  </div>
                ))}
                <div style={{ display: 'flex', justifyContent: 'space-between', paddingTop: 6, fontWeight: 700 }}>
                  <span>Remaining Budget</span>
                  <span style={{ color: (fin.remainingBudget ?? 0) < 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>{formatMoney(fin.remainingBudget ?? 0, 2)}</span>
                </div>
              </div>
            </div>

            <div className="card-elevated" style={{ padding: 18 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 }}>
                <h3 style={{ fontSize: 14, fontWeight: 700, margin: 0 }}>Commercial &amp; Cash</h3>
                <Link href="/dashboard/invoices" style={{ fontSize: 12, color: 'var(--accent-blue)', textDecoration: 'none' }}>Invoices →</Link>
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8, fontSize: 13 }}>
                {[
                  { label: 'Contract Value',    val: fin.contractValue },
                  { label: 'Net Invoiced',      val: fin.netInvoicedRevenue, color: 'var(--accent-blue)' },
                  { label: 'Cash Received',     val: fin.cashReceived,       color: 'var(--accent-emerald)' },
                  { label: 'Cash Paid Out',     val: fin.cashDisbursed },
                  { label: 'Net Cash Position', val: fin.netCashPosition,    color: (fin.netCashPosition ?? 0) >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' },
                ].map(r => (
                  <div key={r.label} style={{ display: 'flex', justifyContent: 'space-between', padding: '6px 0', borderBottom: '1px solid var(--border-subtle)' }}>
                    <span style={{ color: 'var(--text-secondary)' }}>{r.label}</span>
                    <strong style={{ color: r.color || 'var(--text-primary)' }}>{formatMoney(r.val ?? 0, 2)}</strong>
                  </div>
                ))}
                <div style={{ display: 'flex', justifyContent: 'space-between', paddingTop: 6, fontWeight: 700 }}>
                  <span>Gross Margin</span>
                  <span style={{ color: (fin.accrualGrossMargin ?? 0) >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' }}>
                    {formatMoney(fin.accrualGrossMargin ?? 0, 2)} ({Number(fin.accrualGrossMarginPercent || 0).toFixed(1)}%)
                  </span>
                </div>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* ── TAB 2: WORK & SCHEDULE (CLEAN 3-WAY SUB-SWITCH) ───────────────────── */}
      {activeTab === 'work' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
            <div style={{ display: 'inline-flex', gap: 4, padding: 3, background: 'var(--bg-subtle)', borderRadius: 8, border: '1px solid var(--border-subtle)' }}>
              {[
                { key: 'wbs',      label: 'Phases & WBS',  count: workPackages.length },
                { key: 'jobs',     label: 'Job Cards',     count: jobCards.length },
                { key: 'schedule', label: 'Timeline & Milestones', count: milestones.length },
              ].map(item => (
                <button
                  key={item.key}
                  type="button"
                  onClick={() => setWorkSub(item.key as WorkSubTab)}
                  style={{
                    padding: '6px 12px', borderRadius: 6, border: 'none', cursor: 'pointer', fontSize: 12.5,
                    fontWeight: workSub === item.key ? 600 : 500,
                    background: workSub === item.key ? '#ffffff' : 'transparent',
                    color: workSub === item.key ? 'var(--text-primary)' : 'var(--text-secondary)',
                    boxShadow: workSub === item.key ? '0 1px 2px rgba(15,23,42,0.08)' : 'none',
                  }}
                >
                  {item.label} <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>({item.count})</span>
                </button>
              ))}
            </div>

            {canEdit && workSub === 'wbs' && (
              <div style={{ display: 'flex', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={openNewPhase}><Plus size={13} /> Phase</button>
                <button type="button" className="btn btn-primary btn-sm" onClick={() => openNewWp()} disabled={phases.length === 0}><Plus size={13} /> Work Package</button>
              </div>
            )}
            {canEdit && workSub === 'jobs' && (
              <button type="button" className="btn btn-primary btn-sm" onClick={() => setNewJobContext({ open: true })}><Plus size={13} /> New Job Card</button>
            )}
            {canEdit && workSub === 'schedule' && (
              <button type="button" className="btn btn-primary btn-sm" onClick={openNewMilestone}><Plus size={13} /> Milestone</button>
            )}
          </div>

          {/* Sub-view 1: Phases & Work Packages */}
          {workSub === 'wbs' && (
            phases.length === 0 ? (
              <div className="card-elevated" style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
                No phases defined yet. Click <strong>+ Phase</strong> to start structuring the project.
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
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                        <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)' }}>{phase.code}</span>
                        <span style={{ fontWeight: 700 }}>{phase.name}</span>
                        <span className={`badge ${pst.badge}`}>{pst.label}</span>
                      </div>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 12, fontSize: 12.5 }}>
                        <span style={{ color: 'var(--text-muted)' }}>{fmtDate(phase.plannedStartDate)} – {fmtDate(phase.plannedEndDate)}</span>
                        <strong>{formatMoney(phase.revisedBudget ?? 0, 0)}</strong>
                        {canEdit && (
                          <>
                            <button type="button" className="btn btn-ghost btn-sm" onClick={() => openEditPhase(phase)}><Edit2 size={12} /></button>
                            <button type="button" className="btn btn-secondary btn-sm" onClick={() => openNewWp(phase.id)}><Plus size={12} /> WP</button>
                          </>
                        )}
                      </div>
                    </div>
                    {phaseWps.length > 0 && (
                      <ResponsiveTable>
                        <table className="data-table">
                          <thead>
                            <tr>
                              <th>Package</th>
                              <th>Dates</th>
                              <th style={{ textAlign: 'right' }}>Budget</th>
                              <th style={{ textAlign: 'right' }}>Actual</th>
                              <th style={{ textAlign: 'center' }}>Jobs</th>
                              <th>Progress</th>
                              <th></th>
                            </tr>
                          </thead>
                          <tbody>
                            {phaseWps.map(wp => {
                              const wst = WP_STATUS_META[wp.status] ?? WP_STATUS_META[0];
                              const isChild = !!wp.parentWorkPackageId;
                              return (
                                <tr key={wp.id}>
                                  <td style={{ paddingLeft: isChild ? 28 : 12 }}>
                                    {isChild && <span style={{ color: 'var(--text-muted)', marginRight: 6 }}>↳</span>}
                                    <span className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', marginRight: 6 }}>{wp.code}</span>
                                    <span style={{ fontWeight: 600 }}>{wp.name}</span>
                                    <span className={`badge ${wst.badge}`} style={{ marginLeft: 8, fontSize: 10 }}>{wst.label}</span>
                                  </td>
                                  <td style={{ fontSize: 12, color: 'var(--text-muted)' }}>{fmtDate(wp.plannedStartDate)} – {fmtDate(wp.plannedEndDate)}</td>
                                  <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(wp.revisedTotalBudget ?? 0, 0)}</td>
                                  <td style={{ textAlign: 'right' }}>{formatMoney(wp.actualTotalCost ?? 0, 0)}</td>
                                  <td style={{ textAlign: 'center' }} className="mono">{wp.linkedJobCardsCount}</td>
                                  <td style={{ fontWeight: 600 }}>{Number(wp.calculatedProgressPercent || 0).toFixed(0)}%</td>
                                  <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                                    {canEdit && (
                                      <div style={{ display: 'inline-flex', gap: 4 }}>
                                        <button type="button" className="btn btn-secondary btn-sm" onClick={() => setNewJobContext({ open: true, workPackageId: wp.id })}><Plus size={11} /> Job</button>
                                        <button type="button" className="btn btn-ghost btn-sm" onClick={() => openEditWp(wp)}><Edit2 size={12} /></button>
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
            )
          )}

          {/* Sub-view 2: Linked Job Cards */}
          {workSub === 'jobs' && (
            <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
              {jobCards.length === 0 ? (
                <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
                  <Briefcase size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
                  No Job Cards linked to this project yet.
                </div>
              ) : (
                <ResponsiveTable>
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Job #</th>
                        <th>WP</th>
                        <th>Scope / Equipment</th>
                        <th>Status</th>
                        <th style={{ textAlign: 'right' }}>Hours</th>
                        <th style={{ textAlign: 'right' }}>Cost</th>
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
                              <div style={{ fontWeight: 600 }}>{j.equipmentName || 'Project Job'}</div>
                              <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>{j.description}</div>
                            </td>
                            <td><span className={`badge ${js.badge}`}>{js.label}</span></td>
                            <td style={{ textAlign: 'right' }} className="mono">{Number(j.loggedHours || 0).toFixed(1)}/{Number(j.estimatedLaborHours || 0).toFixed(0)}h</td>
                            <td style={{ textAlign: 'right', fontWeight: 600 }}>{formatMoney(j.accruedCost ?? 0, 0)}</td>
                            <td style={{ textAlign: 'right' }}><ArrowUpRight size={13} color="var(--text-muted)" /></td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </ResponsiveTable>
              )}
            </div>
          )}

          {/* Sub-view 3: Timeline & Milestones */}
          {workSub === 'schedule' && (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
              {timelineBounds && (
                <div className="card-elevated" style={{ padding: 18 }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
                    <h3 style={{ fontSize: 14, fontWeight: 700, margin: 0 }}>Schedule Timeline</h3>
                    <div style={{ display: 'flex', gap: 14, fontSize: 11.5, color: 'var(--text-muted)' }}>
                      <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}><span style={{ width: 10, height: 5, background: '#94a3b8', borderRadius: 2 }} /> Baseline</span>
                      <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}><span style={{ width: 10, height: 5, background: 'var(--accent-blue)', borderRadius: 2 }} /> Planned</span>
                    </div>
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                    {[
                      { label: `${dossier.projectCode} (Overall)`, blStart: dossier.baselineStartDate, blEnd: dossier.baselineEndDate, plStart: dossier.plannedStartDate, plEnd: dossier.plannedEndDate, bold: true },
                      ...phases.map(p => ({ label: `${p.code} — ${p.name}`, blStart: p.baselineStartDate, blEnd: p.baselineEndDate, plStart: p.plannedStartDate, plEnd: p.plannedEndDate, bold: true })),
                      ...workPackages.map(w => ({ label: `  ↳ ${w.code} — ${w.name}`, blStart: w.baselineStartDate, blEnd: w.baselineEndDate, plStart: w.plannedStartDate, plEnd: w.plannedEndDate, bold: false })),
                    ].map((row, idx) => (
                      <div key={idx} style={{ display: 'grid', gridTemplateColumns: '210px 1fr 110px', gap: 12, alignItems: 'center', fontSize: 12 }}>
                        <div style={{ fontWeight: row.bold ? 600 : 400, whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>{row.label}</div>
                        <div style={{ position: 'relative', height: 18, background: 'var(--bg-subtle)', borderRadius: 4 }}>
                          {renderTimelineBar(row.blStart, row.blEnd, '#94a3b8', 5, 2)}
                          {renderTimelineBar(row.plStart, row.plEnd, 'var(--accent-blue)', 6, 10)}
                        </div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)', textAlign: 'right' }}>{fmtDate(row.plEnd)}</div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
                <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)', fontWeight: 700, fontSize: 14 }}>Milestones</div>
                {milestones.length === 0 ? (
                  <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>No milestones added yet.</div>
                ) : (
                  <ResponsiveTable>
                    <table className="data-table">
                      <thead>
                        <tr>
                          <th>Milestone</th>
                          <th>Planned</th>
                          <th>Status</th>
                          <th style={{ textAlign: 'right' }}>Billable</th>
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
                              </td>
                              <td style={{ fontSize: 12.5 }}>{fmtDate(ms.plannedDate)}</td>
                              <td><span className={`badge ${mst.badge}`}>{mst.label}</span></td>
                              <td style={{ textAlign: 'right', fontWeight: 600 }}>{ms.isBillable ? formatMoney(ms.billingAmount || 0, 0) : '—'}</td>
                              <td>
                                {ms.linkedInvoiceNumber ? (
                                  <Link href={`/dashboard/invoices/${ms.linkedInvoiceId}`} className="mono" style={{ color: 'var(--accent-blue)', fontWeight: 600 }}>{ms.linkedInvoiceNumber}</Link>
                                ) : '—'}
                              </td>
                              <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                                <div style={{ display: 'inline-flex', gap: 6 }}>
                                  {ms.status < 2 && canHoldResume && (
                                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleVerifyMilestone(ms)}><CheckCircle2 size={12} /> Verify</button>
                                  )}
                                  {ms.status === 2 && ms.isBillable && !ms.linkedInvoiceId && canInvoice && (
                                    <button type="button" className="btn btn-primary btn-sm" onClick={() => handleGenerateMilestoneInvoice(ms)}><Receipt size={12} /> Bill</button>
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
        </div>
      )}

      {/* ── TABS 3–5 ──────────────────────────────────────────────────────────── */}
      {activeTab === 'costs' && (
        <ProjectProcurementExpensesTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}
      {activeTab === 'governance' && (
        <ProjectGovernanceHubTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}
      {activeTab === 'documents' && (
        <ProjectDocumentsCloseoutTab dossier={dossier} users={users} onRefresh={loadDossier} canEdit={canEdit} canApproveCr={canApproveCr} canCloseout={canCloseout} />
      )}

      {/* ══ MODALS & SLIDE-OVERS ═══════════════════════════════════════════════ */}
      <SlideOver open={editProjectOpen} onClose={() => setEditProjectOpen(false)} title="Edit Project" width={500}>
        <form onSubmit={handleUpdateProject} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-field">
            <label className="form-label">Project Name *</label>
            <input className="form-input" required value={projectForm.name || ''} onChange={e => setProjectForm({ ...projectForm, name: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Status</label>
              <select className="form-select" value={projectForm.status ?? 0} onChange={e => setProjectForm({ ...projectForm, status: Number(e.target.value) })}>
                <option value={0}>Draft</option><option value={1}>Active</option><option value={3}>Completed</option>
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
            <div className="form-field"><label className="form-label">Planned Start</label><input type="date" className="form-input" value={projectForm.plannedStartDate || ''} onChange={e => setProjectForm({ ...projectForm, plannedStartDate: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Planned End</label><input type="date" className="form-input" value={projectForm.plannedEndDate || ''} onChange={e => setProjectForm({ ...projectForm, plannedEndDate: e.target.value })} /></div>
          </div>
          <div className="form-field">
            <label className="form-label">Actual Start Date <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(backdate for in-flight projects)</span></label>
            <input type="date" className="form-input" value={projectForm.actualStartDate || ''} onChange={e => setProjectForm({ ...projectForm, actualStartDate: e.target.value })} />
          </div>
          {!dossier.isBaselined && (
            <div className="form-row">
              <div className="form-field"><label className="form-label">Original Budget</label><input type="number" step="0.01" className="form-input" value={projectForm.originalBudget || ''} onChange={e => setProjectForm({ ...projectForm, originalBudget: e.target.value })} /></div>
              <div className="form-field"><label className="form-label">Contract Value</label><input type="number" step="0.01" className="form-input" value={projectForm.contractValue || ''} onChange={e => setProjectForm({ ...projectForm, contractValue: e.target.value })} /></div>
            </div>
          )}
          <div className="form-field"><label className="form-label">Scope Statement</label><textarea className="form-textarea" rows={3} value={projectForm.scopeStatement || ''} onChange={e => setProjectForm({ ...projectForm, scopeStatement: e.target.value })} /></div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setEditProjectOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save'}</button>
          </div>
        </form>
      </SlideOver>

      <SlideOver open={phaseDrawerOpen} onClose={() => setPhaseDrawerOpen(false)} title={editingPhase ? `Edit ${editingPhase.code}` : 'Add Phase'} width={460}>
        <form onSubmit={handleSavePhase} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Code *</label><input className="form-input" required value={phaseForm.code || ''} onChange={e => setPhaseForm({ ...phaseForm, code: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Sequence</label><input type="number" min="1" className="form-input" value={phaseForm.sequence ?? 1} onChange={e => setPhaseForm({ ...phaseForm, sequence: Number(e.target.value) })} /></div>
          </div>
          <div className="form-field"><label className="form-label">Phase Name *</label><input className="form-input" required value={phaseForm.name || ''} onChange={e => setPhaseForm({ ...phaseForm, name: e.target.value })} /></div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Depends On</label>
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
            <div className="form-field"><label className="form-label">Start</label><input type="date" className="form-input" value={phaseForm.plannedStartDate || ''} onChange={e => setPhaseForm({ ...phaseForm, plannedStartDate: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">End</label><input type="date" className="form-input" value={phaseForm.plannedEndDate || ''} onChange={e => setPhaseForm({ ...phaseForm, plannedEndDate: e.target.value })} /></div>
          </div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Actual Start <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(if started)</span></label><input type="date" className="form-input" value={phaseForm.actualStartDate || ''} onChange={e => setPhaseForm({ ...phaseForm, actualStartDate: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Budget</label><input type="number" step="0.01" className="form-input" value={phaseForm.originalBudget || '0'} onChange={e => setPhaseForm({ ...phaseForm, originalBudget: e.target.value })} /></div>
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setPhaseDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save'}</button>
          </div>
        </form>
      </SlideOver>

      <SlideOver open={wpDrawerOpen} onClose={() => setWpDrawerOpen(false)} title={editingWp ? `Edit ${editingWp.code}` : 'Add Work Package'} width={520}>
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
              <label className="form-label">Parent Package</label>
              <select className="form-select" value={wpForm.parentWorkPackageId || ''} onChange={e => setWpForm({ ...wpForm, parentWorkPackageId: e.target.value })}>
                <option value="">Top-level</option>
                {workPackages.filter(w => w.id !== editingWp?.id && !w.parentWorkPackageId).map(w => <option key={w.id} value={w.id}>{w.code} — {w.name}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Code *</label><input className="form-input" required value={wpForm.code || ''} onChange={e => setWpForm({ ...wpForm, code: e.target.value })} /></div>
            <div className="form-field">
              <label className="form-label">Status</label>
              <select className="form-select" value={wpForm.status ?? 0} onChange={e => setWpForm({ ...wpForm, status: Number(e.target.value) })}>
                {Object.entries(WP_STATUS_META).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
              </select>
            </div>
          </div>
          <div className="form-field"><label className="form-label">Name *</label><input className="form-input" required value={wpForm.name || ''} onChange={e => setWpForm({ ...wpForm, name: e.target.value })} /></div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Planned Hours</label><input type="number" step="0.5" className="form-input" value={wpForm.plannedHours || '0'} onChange={e => setWpForm({ ...wpForm, plannedHours: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Manual % Complete</label><input type="number" min="0" max="100" className="form-input" placeholder="Auto" value={wpForm.manualPercentComplete || ''} onChange={e => setWpForm({ ...wpForm, manualPercentComplete: e.target.value })} /></div>
          </div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Labour Budget</label><input type="number" step="0.01" className="form-input" value={wpForm.budgetLabour || '0'} onChange={e => setWpForm({ ...wpForm, budgetLabour: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Materials Budget</label><input type="number" step="0.01" className="form-input" value={wpForm.budgetMaterials || '0'} onChange={e => setWpForm({ ...wpForm, budgetMaterials: e.target.value })} /></div>
          </div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Subcontracting</label><input type="number" step="0.01" className="form-input" value={wpForm.budgetSubcontracting || '0'} onChange={e => setWpForm({ ...wpForm, budgetSubcontracting: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Expenses</label><input type="number" step="0.01" className="form-input" value={wpForm.budgetExpenses || '0'} onChange={e => setWpForm({ ...wpForm, budgetExpenses: e.target.value })} /></div>
          </div>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Start</label><input type="date" className="form-input" value={wpForm.plannedStartDate || ''} onChange={e => setWpForm({ ...wpForm, plannedStartDate: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">End</label><input type="date" className="form-input" value={wpForm.plannedEndDate || ''} onChange={e => setWpForm({ ...wpForm, plannedEndDate: e.target.value })} /></div>
          </div>
          <div className="form-field">
            <label className="form-label">Actual Start Date <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(if already underway)</span></label>
            <input type="date" className="form-input" value={wpForm.actualStartDate || ''} onChange={e => setWpForm({ ...wpForm, actualStartDate: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setWpDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save'}</button>
          </div>
        </form>
      </SlideOver>

      <SlideOver open={msDrawerOpen} onClose={() => setMsDrawerOpen(false)} title="Add Milestone" width={460}>
        <form onSubmit={handleSaveMilestone} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-row">
            <div className="form-field"><label className="form-label">Code *</label><input className="form-input" required value={msForm.milestoneCode || ''} onChange={e => setMsForm({ ...msForm, milestoneCode: e.target.value })} /></div>
            <div className="form-field"><label className="form-label">Planned Date *</label><input type="date" required className="form-input" value={msForm.plannedDate || ''} onChange={e => setMsForm({ ...msForm, plannedDate: e.target.value })} /></div>
          </div>
          <div className="form-field"><label className="form-label">Milestone Name *</label><input className="form-input" required value={msForm.name || ''} onChange={e => setMsForm({ ...msForm, name: e.target.value })} /></div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={!!msForm.isBillable} onChange={e => setMsForm({ ...msForm, isBillable: e.target.checked })} />
            <span>Billable progress milestone</span>
          </label>
          {msForm.isBillable && (
            <div className="form-row">
              <div className="form-field"><label className="form-label">Billing Amount *</label><input type="number" step="0.01" required className="form-input" value={msForm.billingAmount || ''} onChange={e => setMsForm({ ...msForm, billingAmount: e.target.value })} /></div>
              <div className="form-field"><label className="form-label">% of Contract</label><input type="number" step="0.1" className="form-input" value={msForm.billingPercent || ''} onChange={e => setMsForm({ ...msForm, billingPercent: e.target.value })} /></div>
            </div>
          )}
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setMsDrawerOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save'}</button>
          </div>
        </form>
      </SlideOver>

      <Modal open={holdModalOpen} onClose={() => setHoldModalOpen(false)} title="Place Project On Hold" width={440}>
        <form onSubmit={handleHoldProject} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-field">
            <label className="form-label">Initiated By</label>
            <select className="form-select" value={holdForm.initiatedBy} onChange={e => setHoldForm({ ...holdForm, initiatedBy: Number(e.target.value) })}>
              {Object.entries(HOLD_INITIATOR_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </div>
          <div className="form-field"><label className="form-label">Reason *</label><textarea className="form-textarea" required rows={3} value={holdForm.reason} onChange={e => setHoldForm({ ...holdForm, reason: e.target.value })} /></div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={holdForm.cascadeHoldActiveJobCards} onChange={e => setHoldForm({ ...holdForm, cascadeHoldActiveJobCards: e.target.checked })} />
            <span>Pause active linked Job Cards</span>
          </label>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setHoldModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Holding…' : 'Confirm Hold'}</button>
          </div>
        </form>
      </Modal>

      <Modal open={resumeModalOpen} onClose={() => setResumeModalOpen(false)} title="Resume Project" width={440}>
        <form onSubmit={handleResumeProject} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-field"><label className="form-label">Resume Notes</label><textarea className="form-textarea" rows={2} value={resumeForm.resumeNotes} onChange={e => setResumeForm({ ...resumeForm, resumeNotes: e.target.value })} /></div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={resumeForm.shiftPlannedScheduleByHoldDays} onChange={e => setResumeForm({ ...resumeForm, shiftPlannedScheduleByHoldDays: e.target.checked })} />
            <span>Shift working dates by hold days (preserves Baseline 0)</span>
          </label>
          <div className="form-field"><label className="form-label">Custom Shift Days (optional)</label><input type="number" min="0" className="form-input" placeholder="Auto" value={resumeForm.customShiftDays} onChange={e => setResumeForm({ ...resumeForm, customShiftDays: e.target.value })} /></div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={resumeForm.resumeHeldJobCards} onChange={e => setResumeForm({ ...resumeForm, resumeHeldJobCards: e.target.checked })} />
            <span>Restore paused Job Cards</span>
          </label>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setResumeModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Resuming…' : 'Resume'}</button>
          </div>
        </form>
      </Modal>

      <Modal open={etcModalOpen} onClose={() => setEtcModalOpen(false)} title="Override Estimate-to-Complete (ETC)" width={420}>
        <form onSubmit={handleSaveEtc} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-field"><label className="form-label">Manual ETC (blank for automatic)</label><input type="number" step="0.01" min="0" className="form-input" value={etcForm.manualEstimateToComplete} onChange={e => setEtcForm({ ...etcForm, manualEstimateToComplete: e.target.value })} /></div>
          <div className="form-field"><label className="form-label">Notes</label><textarea className="form-textarea" rows={2} value={etcForm.etcOverrideNotes} onChange={e => setEtcForm({ ...etcForm, etcOverrideNotes: e.target.value })} /></div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setEtcModalOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Save'}</button>
          </div>
        </form>
      </Modal>

      <Modal open={newJobContext.open} onClose={() => setNewJobContext({ open: false })} title={`New Job Card — ${dossier.projectCode}`} width={640}>
        <JobCardForm
          defaultProjectId={dossier.id}
          defaultWorkPackageId={newJobContext.workPackageId}
          defaultCustomerId={dossier.customerId}
          onSuccess={() => { setNewJobContext({ open: false }); loadDossier(); }}
          onCancel={() => setNewJobContext({ open: false })}
        />
      </Modal>
    </div>
  );
}
