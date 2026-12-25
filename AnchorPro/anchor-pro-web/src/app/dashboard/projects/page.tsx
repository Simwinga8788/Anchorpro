'use client';

import React, { useEffect, useState, useMemo } from 'react';
import { useRouter } from 'next/navigation';
import {
  FolderKanban, Plus, Search, AlertTriangle, PauseCircle, CheckCircle2,
  ArrowUpRight, Clock, ShieldAlert, Layers, RefreshCw, Calendar, User
} from 'lucide-react';
import { projectsApi, customersApi, contractsApi, usersApi } from '@/lib/api';
import { useDictionary } from '@/lib/DictionaryContext';
import { useAuth } from '@/lib/AuthContext';
import { hasPermission } from '@/lib/rbac';
import SlideOver from '@/components/SlideOver';
import ResponsiveTable from '@/components/ResponsiveTable';
import { useToast } from '@/components/ui/ToastProvider';
import { TableSkeleton, EmptyState, ErrorState } from '@/components/ui/PageStates';
import {
  PROJECT_STATUS_META, PROGRESS_METHOD_META, fmtDate, parseProjectApiError
} from '@/lib/projectMeta';

interface NewProjectForm {
  projectCode: string;
  name: string;
  customerId: string;
  contractId: string;
  projectManagerId: string;
  progressMethod: number;
  plannedStartDate: string;
  plannedEndDate: string;
  alreadyStarted: boolean;
  actualStartDate: string;
  originalBudget: string;
  contractValue: string;
  description: string;
  scopeStatement: string;
}

const BLANK_FORM: NewProjectForm = {
  projectCode: '',
  name: '',
  customerId: '',
  contractId: '',
  projectManagerId: '',
  progressMethod: 0,
  plannedStartDate: new Date().toISOString().slice(0, 10),
  plannedEndDate: new Date(Date.now() + 90 * 86400000).toISOString().slice(0, 10),
  alreadyStarted: false,
  actualStartDate: '',
  originalBudget: '',
  contractValue: '',
  description: '',
  scopeStatement: '',
};

const STATUS_TABS = [
  { key: 'all', label: 'All Projects' },
  { key: 'Active', label: 'Active' },
  { key: 'Draft', label: 'Draft' },
  { key: 'OnHold', label: 'On Hold' },
  { key: 'Completed', label: 'Completed' },
  { key: 'Closed', label: 'Closed' },
];

export default function ProjectsPortfolioPage() {
  const router = useRouter();
  const { formatMoney } = useDictionary();
  const { user } = useAuth();
  const toast = useToast();

  const canCreate = hasPermission(
    '/dashboard/projects:create_edit',
    user?.allowedRoutes || [],
    user?.isPlatformOwner ?? false
  ) || (user?.roles || []).some(r => ['Admin', 'Supervisor', 'Planner'].includes(r));

  const [portfolio, setPortfolio] = useState<any>(null);
  const [customers, setCustomers] = useState<any[]>([]);
  const [contracts, setContracts] = useState<any[]>([]);
  const [users, setUsers] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [statusFilter, setStatusFilter] = useState('all');
  const [customerFilter, setCustomerFilter] = useState('all');
  const [search, setSearch] = useState('');

  const [drawerOpen, setDrawerOpen] = useState(false);
  const [form, setForm] = useState<NewProjectForm>(BLANK_FORM);
  const [saving, setSaving] = useState(false);

  const loadPortfolio = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const data = await projectsApi.getPortfolio({
        status: statusFilter !== 'all' ? statusFilter : undefined,
        customerId: customerFilter !== 'all' ? Number(customerFilter) : undefined,
      });
      setPortfolio(data);
    } catch (err: any) {
      setLoadError(parseProjectApiError(err));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadPortfolio();
  }, [statusFilter, customerFilter]);

  useEffect(() => {
    Promise.all([
      customersApi.getAll().catch(() => []),
      contractsApi.getAll().catch(() => []),
      usersApi.getAll().catch(() => []),
    ]).then(([c, ct, u]) => {
      setCustomers(Array.isArray(c) ? c : []);
      setContracts(Array.isArray(ct) ? ct : []);
      setUsers(Array.isArray(u) ? u : []);
    });
  }, []);

  const filteredProjects = useMemo(() => {
    const list: any[] = portfolio?.projects || [];
    if (!search.trim()) return list;
    const q = search.trim().toLowerCase();
    return list.filter(p =>
      p.projectCode?.toLowerCase().includes(q) ||
      p.name?.toLowerCase().includes(q) ||
      p.customerName?.toLowerCase().includes(q) ||
      p.projectManagerName?.toLowerCase().includes(q)
    );
  }, [portfolio, search]);

  const customerContracts = useMemo(() => {
    if (!form.customerId) return contracts;
    return contracts.filter(c => String(c.customerId) === String(form.customerId));
  }, [contracts, form.customerId]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!form.name.trim() || !form.customerId) {
      toast.error('Project name and client are required.');
      return;
    }
    setSaving(true);
    try {
      const created = await projectsApi.create({
        projectCode: form.projectCode.trim() || null,
        name: form.name.trim(),
        customerId: Number(form.customerId),
        contractId: form.contractId ? Number(form.contractId) : null,
        projectManagerId: form.projectManagerId || null,
        progressMethod: Number(form.progressMethod),
        plannedStartDate: form.plannedStartDate ? new Date(form.plannedStartDate).toISOString() : null,
        plannedEndDate: form.plannedEndDate ? new Date(form.plannedEndDate).toISOString() : null,
        actualStartDate: form.alreadyStarted && form.actualStartDate ? new Date(form.actualStartDate).toISOString() : null,
        originalBudget: parseFloat(form.originalBudget) || 0,
        contractValue: parseFloat(form.contractValue) || 0,
        description: form.description.trim() || null,
        scopeStatement: form.scopeStatement.trim() || null,
      });
      toast.success(`Project ${created.projectCode} created.`);
      setDrawerOpen(false);
      setForm(BLANK_FORM);
      router.push(`/dashboard/projects/${created.id}`);
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="animate-in">
      {/* Page Header */}
      <div className="page-header" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 16, flexWrap: 'wrap' }}>
        <div>
          <h1 className="page-title" style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <FolderKanban size={22} /> Projects &amp; Program Control
          </h1>
          <p className="page-subtitle">
            Multi-month client projects linking Work Packages, Job Cards, Procurement commitments, Milestones &amp; Commercial Billing
          </p>
        </div>
        <div style={{ display: 'flex', gap: 8, alignItems: 'center' }}>
          <button type="button" className="btn btn-secondary" onClick={loadPortfolio} disabled={loading}>
            <RefreshCw size={14} /> Refresh
          </button>
          {canCreate && (
            <button type="button" className="btn btn-primary" onClick={() => setDrawerOpen(true)}>
              <Plus size={14} /> New Project
            </button>
          )}
        </div>
      </div>

      {/* Portfolio KPI Strip */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 14, marginBottom: 20 }}>
        <div className="stat-card">
          <div className="stat-label">Active / On Hold</div>
          <div className="stat-value" style={{ color: 'var(--accent-blue)' }}>
            {portfolio?.activeProjects ?? 0}
            <span style={{ fontSize: 13, fontWeight: 500, color: 'var(--text-muted)', marginLeft: 8 }}>
              / {portfolio?.onHoldProjects ?? 0} held
            </span>
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            {portfolio?.totalProjects ?? 0} total · {portfolio?.completedOrClosedProjects ?? 0} completed/closed
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Revised Portfolio Budget</div>
          <div className="stat-value">{formatMoney(portfolio?.totalRevisedBudget ?? 0, 0)}</div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Original baseline: {formatMoney(portfolio?.totalOriginalBudget ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Total Cost Exposure</div>
          <div className="stat-value" style={{ color: 'var(--accent-amber)' }}>
            {formatMoney(portfolio?.totalExposure ?? 0, 0)}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Committed {formatMoney(portfolio?.totalCommittedCost ?? 0, 0)} · Actual {formatMoney(portfolio?.totalActualCost ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Invoiced vs. Cash Received</div>
          <div className="stat-value" style={{ color: 'var(--accent-emerald)' }}>
            {formatMoney(portfolio?.totalInvoicedRevenue ?? 0, 0)}
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            Cash collected: {formatMoney(portfolio?.totalCashReceived ?? 0, 0)}
          </div>
        </div>

        <div className="stat-card">
          <div className="stat-label">Projects at Risk</div>
          <div className="stat-value" style={{ color: ((portfolio?.overBudgetProjects ?? 0) + (portfolio?.delayedProjects ?? 0)) > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
            {portfolio?.overBudgetProjects ?? 0} <span style={{ fontSize: 12, fontWeight: 500, color: 'var(--text-muted)' }}>over budget</span>
          </div>
          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
            {portfolio?.delayedProjects ?? 0} past planned end date
          </div>
        </div>
      </div>

      {/* Filters & Portfolio Table */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 16px', display: 'flex', gap: 10, alignItems: 'center',
          justifyContent: 'space-between', borderBottom: '1px solid var(--border-subtle)', flexWrap: 'wrap',
        }}>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            {STATUS_TABS.map(tab => (
              <button
                key={tab.key}
                type="button"
                onClick={() => setStatusFilter(tab.key)}
                className="btn btn-sm"
                style={{
                  background: statusFilter === tab.key ? 'var(--accent-blue)' : 'var(--bg-subtle)',
                  color: statusFilter === tab.key ? '#fff' : 'var(--text-secondary)',
                  border: `1px solid ${statusFilter === tab.key ? 'var(--accent-blue)' : 'var(--border-subtle)'}`,
                }}
              >
                {tab.label}
              </button>
            ))}
          </div>

          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            <div style={{ position: 'relative', minWidth: 220 }}>
              <Search size={13} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
              <input
                className="search-input"
                style={{ width: '100%', paddingLeft: 30 }}
                placeholder="Search code, project, client, PM…"
                value={search}
                onChange={e => setSearch(e.target.value)}
              />
            </div>
            <select
              className="search-input"
              style={{ minWidth: 160 }}
              value={customerFilter}
              onChange={e => setCustomerFilter(e.target.value)}
            >
              <option value="all">All Clients</option>
              {customers.map(c => (
                <option key={c.id} value={c.id}>{c.name}</option>
              ))}
            </select>
          </div>
        </div>

        {loading ? (
          <div style={{ padding: 18 }}>
            <TableSkeleton rows={5} cols={8} />
          </div>
        ) : loadError ? (
          <div style={{ padding: 20 }}>
            <ErrorState message={loadError} onRetry={loadPortfolio} />
          </div>
        ) : filteredProjects.length === 0 ? (
          <EmptyState
            icon={<FolderKanban size={28} />}
            title="No projects match your current filters"
            description="Register a client project to organise multi-month Phases, Work Packages, Job Cards, Procurement commitments, Milestones and Cost Control."
            action={canCreate ? (
              <button type="button" className="btn btn-primary" onClick={() => setDrawerOpen(true)}>
                <Plus size={14} /> New Project
              </button>
            ) : undefined}
          />
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Project</th>
                  <th>Client &amp; PM</th>
                  <th>Status</th>
                  <th>Schedule</th>
                  <th>Weighted Progress</th>
                  <th style={{ textAlign: 'right' }}>Revised Budget</th>
                  <th style={{ textAlign: 'right' }}>Committed / Actual</th>
                  <th style={{ textAlign: 'right' }}>Invoiced / Cash</th>
                  <th style={{ textAlign: 'center' }}>WBS &amp; Jobs</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {filteredProjects.map(p => {
                  const st = PROJECT_STATUS_META[p.status] ?? PROJECT_STATUS_META[0];
                  const method = PROGRESS_METHOD_META[p.progressMethod] ?? PROGRESS_METHOD_META[0];
                  const exposurePct = p.revisedBudget > 0
                    ? Math.min(100, Math.round((p.totalExposure / p.revisedBudget) * 100))
                    : 0;

                  return (
                    <tr
                      key={p.id}
                      style={{ cursor: 'pointer' }}
                      onClick={() => router.push(`/dashboard/projects/${p.id}`)}
                    >
                      <td>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                          <span className="mono" style={{ fontSize: 12, fontWeight: 700, color: 'var(--accent-blue)' }}>
                            {p.projectCode}
                          </span>
                          {p.isBaselined && (
                            <span className="badge badge-muted" style={{ fontSize: 10 }}>BL-{p.currentBaselineNumber}</span>
                          )}
                        </div>
                        <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)', marginTop: 2 }}>
                          {p.name}
                        </div>
                      </td>

                      <td>
                        <div style={{ fontSize: 13, fontWeight: 500, color: 'var(--text-primary)' }}>{p.customerName}</div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)', display: 'flex', alignItems: 'center', gap: 4, marginTop: 2 }}>
                          <User size={11} /> {p.projectManagerName || 'Unassigned PM'}
                          {p.contractNumber && <span>· {p.contractNumber}</span>}
                        </div>
                      </td>

                      <td>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 4, alignItems: 'flex-start' }}>
                          <span className={`badge ${st.badge}`}>{st.label}</span>
                          {p.isCurrentlyOnHold && (
                            <span style={{ fontSize: 10.5, color: 'var(--accent-amber)', display: 'flex', alignItems: 'center', gap: 3 }}>
                              <PauseCircle size={11} /> {p.cumulativeHoldDays}d held
                            </span>
                          )}
                          {p.isOverBudget && (
                            <span style={{ fontSize: 10.5, color: 'var(--accent-rose)', display: 'flex', alignItems: 'center', gap: 3 }}>
                              <AlertTriangle size={11} /> Over Budget
                            </span>
                          )}
                        </div>
                      </td>

                      <td>
                        <div style={{ fontSize: 12, color: 'var(--text-primary)', display: 'flex', alignItems: 'center', gap: 4 }}>
                          <Calendar size={11} color="var(--text-muted)" />
                          {fmtDate(p.plannedStartDate)} → {fmtDate(p.plannedEndDate)}
                        </div>
                        {p.scheduleVarianceDays != null && p.scheduleVarianceDays !== 0 && (
                          <div style={{
                            fontSize: 11,
                            marginTop: 2,
                            color: p.scheduleVarianceDays > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)',
                            fontWeight: 600,
                          }}>
                            {p.scheduleVarianceDays > 0 ? `+${p.scheduleVarianceDays}d vs BL0` : `${p.scheduleVarianceDays}d ahead`}
                          </div>
                        )}
                        {p.isDelayed && (
                          <div style={{ fontSize: 10.5, color: 'var(--accent-rose)', marginTop: 1 }}>Past planned finish</div>
                        )}
                      </td>

                      <td style={{ minWidth: 145 }}>
                        <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12, fontWeight: 600, marginBottom: 4 }}>
                          <span>{Number(p.weightedProgressPercent || 0).toFixed(1)}%</span>
                          <span style={{ fontSize: 10.5, fontWeight: 500, color: 'var(--text-muted)' }}>{method.short}</span>
                        </div>
                        <div style={{ height: 6, background: 'var(--bg-subtle)', borderRadius: 4, overflow: 'hidden' }}>
                          <div style={{
                            width: `${Math.min(100, Math.max(0, Number(p.weightedProgressPercent || 0)))}%`,
                            height: '100%',
                            background: p.status === 2 ? 'var(--accent-amber)' : 'var(--accent-blue)',
                            borderRadius: 4,
                          }} />
                        </div>
                      </td>

                      <td style={{ textAlign: 'right' }}>
                        <div style={{ fontSize: 13, fontWeight: 700, color: 'var(--text-primary)' }}>
                          {formatMoney(p.revisedBudget || 0, 0)}
                        </div>
                        {p.revisedBudget !== p.originalBudget && (
                          <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>
                            Orig: {formatMoney(p.originalBudget || 0, 0)}
                          </div>
                        )}
                      </td>

                      <td style={{ textAlign: 'right' }}>
                        <div style={{ fontSize: 12.5, fontWeight: 600, color: p.isOverBudget ? 'var(--accent-rose)' : 'var(--text-primary)' }}>
                          {formatMoney(p.actualCost || 0, 0)} <span style={{ fontSize: 10.5, fontWeight: 400, color: 'var(--text-muted)' }}>act</span>
                        </div>
                        <div style={{ fontSize: 11, color: 'var(--accent-amber)' }}>
                          {formatMoney(p.committedCost || 0, 0)} comm ({exposurePct}%)
                        </div>
                      </td>

                      <td style={{ textAlign: 'right' }}>
                        <div style={{ fontSize: 12.5, fontWeight: 600, color: 'var(--text-primary)' }}>
                          {formatMoney(p.invoicedRevenue || 0, 0)}
                        </div>
                        <div style={{ fontSize: 11, color: 'var(--accent-emerald)' }}>
                          {formatMoney(p.cashReceived || 0, 0)} cash
                        </div>
                      </td>

                      <td style={{ textAlign: 'center' }}>
                        <div style={{ fontSize: 12, fontWeight: 600, color: 'var(--text-primary)', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 4 }}>
                          <Layers size={11} color="var(--text-muted)" /> {p.phaseCount}P / {p.workPackageCount}WP
                        </div>
                        <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>
                          {p.linkedJobCardsCount} jobs ({p.openJobCardsCount} open)
                          {p.openRisksIssuesCount > 0 && (
                            <span style={{ color: 'var(--accent-rose)', marginLeft: 4 }}>
                              · <ShieldAlert size={10} style={{ display: 'inline', verticalAlign: 'middle' }} /> {p.openRisksIssuesCount}
                            </span>
                          )}
                        </div>
                      </td>

                      <td style={{ textAlign: 'right' }}>
                        <span className="btn btn-ghost btn-sm" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                          Open <ArrowUpRight size={13} />
                        </span>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </ResponsiveTable>
        )}
      </div>

      {/* New Project SlideOver */}
      <SlideOver
        open={drawerOpen}
        onClose={() => setDrawerOpen(false)}
        title="Register New Project"
        subtitle="Create a multi-month project shell linked to a client, optional contract, and baseline budget."
        width={560}
      >
        <form onSubmit={handleCreate} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Project Code <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(auto if blank)</span></label>
              <input
                className="form-input"
                placeholder="e.g. PRJ-2026-0001"
                value={form.projectCode}
                onChange={e => setForm({ ...form, projectCode: e.target.value })}
              />
            </div>
            <div className="form-field">
              <label className="form-label">Progress Method *</label>
              <select
                className="form-select"
                value={form.progressMethod}
                onChange={e => setForm({ ...form, progressMethod: Number(e.target.value) })}
              >
                {Object.entries(PROGRESS_METHOD_META).map(([k, v]) => (
                  <option key={k} value={k}>{v.label}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Project Name *</label>
            <input
              className="form-input"
              required
              placeholder="e.g. Fleet 777D Major Overhaul & Rebuild Programme"
              value={form.name}
              onChange={e => setForm({ ...form, name: e.target.value })}
            />
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Client / Customer *</label>
              <select
                className="form-select"
                required
                value={form.customerId}
                onChange={e => setForm({ ...form, customerId: e.target.value, contractId: '' })}
              >
                <option value="">Select client…</option>
                {customers.map(c => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Service Contract <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(optional)</span></label>
              <select
                className="form-select"
                value={form.contractId}
                onChange={e => setForm({ ...form, contractId: e.target.value })}
              >
                <option value="">No linked contract</option>
                {customerContracts.map(c => (
                  <option key={c.id} value={c.id}>{c.contractNumber || `CTR-${c.id}`} — {c.title}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Project Manager</label>
            <select
              className="form-select"
              value={form.projectManagerId}
              onChange={e => setForm({ ...form, projectManagerId: e.target.value })}
            >
              <option value="">Select project manager…</option>
              {users.map(u => (
                <option key={u.id} value={u.id}>
                  {[u.firstName, u.lastName].filter(Boolean).join(' ') || u.email || u.userName}
                </option>
              ))}
            </select>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Planned Start Date</label>
              <input
                type="date"
                className="form-input"
                value={form.plannedStartDate}
                onChange={e => setForm({ ...form, plannedStartDate: e.target.value })}
              />
            </div>
            <div className="form-field">
              <label className="form-label">Planned End Date</label>
              <input
                type="date"
                className="form-input"
                value={form.plannedEndDate}
                onChange={e => setForm({ ...form, plannedEndDate: e.target.value })}
              />
            </div>
          </div>

          <div style={{ padding: '10px 12px', borderRadius: 8, background: 'var(--bg-subtle)', border: '1px solid var(--border-subtle)', display: 'flex', flexDirection: 'column', gap: 10 }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, fontWeight: 500, cursor: 'pointer' }}>
              <input
                type="checkbox"
                checked={form.alreadyStarted}
                onChange={e => setForm({
                  ...form,
                  alreadyStarted: e.target.checked,
                  actualStartDate: e.target.checked ? (form.actualStartDate || form.plannedStartDate) : '',
                })}
              />
              <span>Already started before today (in-flight project onboarding)</span>
            </label>
            {form.alreadyStarted && (
              <div className="form-field" style={{ margin: 0 }}>
                <label className="form-label">Actual Start Date *</label>
                <input
                  type="date"
                  required
                  className="form-input"
                  value={form.actualStartDate}
                  onChange={e => setForm({ ...form, actualStartDate: e.target.value })}
                />
                <span style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 3 }}>
                  Preserved when Baseline 0 is frozen. Prior spend can be logged as backdated expenses.
                </span>
              </div>
            )}
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Original Cost Budget *</label>
              <input
                type="number"
                step="0.01"
                min="0"
                required
                className="form-input"
                placeholder="0.00"
                value={form.originalBudget}
                onChange={e => setForm({ ...form, originalBudget: e.target.value })}
              />
            </div>
            <div className="form-field">
              <label className="form-label">Contract / Commercial Value</label>
              <input
                type="number"
                step="0.01"
                min="0"
                className="form-input"
                placeholder="0.00"
                value={form.contractValue}
                onChange={e => setForm({ ...form, contractValue: e.target.value })}
              />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Executive Description</label>
            <textarea
              className="form-textarea"
              rows={2}
              placeholder="High-level summary of the project engagement…"
              value={form.description}
              onChange={e => setForm({ ...form, description: e.target.value })}
            />
          </div>

          <div className="form-field">
            <label className="form-label">Scope Statement &amp; Deliverables</label>
            <textarea
              className="form-textarea"
              rows={3}
              placeholder="Define inclusions, exclusions, engineering standards, and acceptance criteria…"
              value={form.scopeStatement}
              onChange={e => setForm({ ...form, scopeStatement: e.target.value })}
            />
          </div>

          <div style={{
            padding: '10px 12px', borderRadius: 8, background: 'var(--bg-subtle)',
            border: '1px solid var(--border-subtle)', fontSize: 12, color: 'var(--text-secondary)',
            display: 'flex', alignItems: 'flex-start', gap: 8,
          }}>
            <Clock size={14} style={{ flexShrink: 0, marginTop: 2, color: 'var(--accent-blue)' }} />
            <span>
              Projects start in <strong>Draft</strong> so you can structure Phases, Work Packages, and Milestones before freezing immutable <strong>Baseline 0</strong>.
            </span>
          </div>

          <div style={{ display: 'flex', gap: 10, marginTop: 8 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setDrawerOpen(false)}>
              Cancel
            </button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>
              {saving ? 'Creating…' : 'Create Project'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}
