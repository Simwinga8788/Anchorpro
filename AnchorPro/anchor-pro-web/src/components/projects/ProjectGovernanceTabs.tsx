'use client';

import React, { useState } from 'react';
import { useRouter } from 'next/navigation';
import {
  ShoppingCart, Receipt, Plus, Trash2, CheckCircle2, XCircle, Send,
  ShieldAlert, PauseCircle, FileText, Lock, Check, AlertTriangle, ArrowUpRight,
  GitBranch, History, Award
} from 'lucide-react';
import { projectsApi, financeApi } from '@/lib/api';
import { useDictionary } from '@/lib/DictionaryContext';
import { useToast } from '@/components/ui/ToastProvider';
import ResponsiveTable from '@/components/ResponsiveTable';
import SlideOver from '@/components/SlideOver';
import {
  CR_TYPE_META, CR_STATUS_META, HOLD_INITIATOR_META,
  RISK_TYPE_META, RISK_PROB_META, RISK_IMPACT_META, RISK_STATUS_META,
  DOC_CATEGORY_META, DOC_APPROVAL_META, fmtDate, parseProjectApiError
} from '@/lib/projectMeta';

interface GovernanceTabProps {
  dossier: any;
  users: any[];
  onRefresh: () => Promise<void>;
  canEdit: boolean;
  canApproveCr: boolean;
  canCloseout: boolean;
}

// ═══════════════════════════════════════════════════════════════════════════════
// TAB 4: PROCUREMENT & EXPENSES (ZERO DOUBLE COUNTING + SPLIT ALLOCATIONS)
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectProcurementExpensesTab({ dossier, onRefresh, canEdit }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();
  const router = useRouter();

  const [allocOpen, setAllocOpen] = useState(false);
  const [unassignedExpenses, setUnassignedExpenses] = useState<any[]>([]);
  const [loadingExp, setLoadingExp] = useState(false);
  const [allocForm, setAllocForm] = useState({ expenseId: '', workPackageId: '', allocatedAmount: '', allocationPercent: '', notes: '' });
  const [saving, setSaving] = useState(false);

  const openSplitModal = async () => {
    setAllocOpen(true);
    setLoadingExp(true);
    try {
      const all = await financeApi.getExpenses();
      // Only expenses not directly owned by a JobCard or Project can be split-allocated
      setUnassignedExpenses((all || []).filter((e: any) => !e.jobCardId && !e.projectId));
    } catch {
      setUnassignedExpenses([]);
    } finally {
      setLoadingExp(false);
    }
  };

  const selectedExpense = unassignedExpenses.find(e => String(e.id) === allocForm.expenseId);

  const handleSaveAllocation = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!allocForm.expenseId || !allocForm.allocatedAmount) return;
    setSaving(true);
    try {
      const amt = parseFloat(allocForm.allocatedAmount);
      const pct = allocForm.allocationPercent
        ? parseFloat(allocForm.allocationPercent)
        : (selectedExpense?.amount > 0 ? Math.round((amt / selectedExpense.amount) * 10000) / 100 : 100);
      await projectsApi.createAllocation(dossier.id, {
        expenseId: Number(allocForm.expenseId),
        workPackageId: allocForm.workPackageId ? Number(allocForm.workPackageId) : null,
        allocatedAmount: amt,
        allocationPercent: pct,
        notes: allocForm.notes.trim() || undefined,
      });
      toast.success('Shared expense split allocated to project.');
      setAllocOpen(false);
      setAllocForm({ expenseId: '', workPackageId: '', allocatedAmount: '', allocationPercent: '', notes: '' });
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleDeleteAllocation = async (allocationId: number) => {
    if (!confirm('Remove this shared expense allocation from the project?')) return;
    try {
      await projectsApi.deleteAllocation(allocationId);
      toast.success('Expense allocation removed.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const poLines: any[] = dossier.procurementLines || [];
  const expenses: any[] = dossier.expenses || [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Attributed Purchase Order Lines */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <ShoppingCart size={15} color="var(--accent-blue)" /> Attributed Purchase Orders (Committed vs. Accrued)
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              Excludes Inventory Replenishment POs to prevent double-counting with stock issued on Job Cards. Partial receipts shift exact value from Committed to Accrued.
            </p>
          </div>
          <button type="button" className="btn btn-secondary btn-sm" onClick={() => router.push('/dashboard/procurement')}>
            Open Procurement <ArrowUpRight size={13} />
          </button>
        </div>

        {poLines.length === 0 ? (
          <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No Direct Purchase or Subcontracting PO lines attributed to this project yet.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>PO #</th>
                  <th>Supplier</th>
                  <th>Type / Status</th>
                  <th>WP / Job</th>
                  <th>Line Description</th>
                  <th style={{ textAlign: 'right' }}>Qty Rec / Ord</th>
                  <th style={{ textAlign: 'right' }}>Committed (Open)</th>
                  <th style={{ textAlign: 'right' }}>Accrued (Received)</th>
                </tr>
              </thead>
              <tbody>
                {poLines.map((line, idx) => (
                  <tr key={`${line.purchaseOrderId}-${idx}`}>
                    <td className="mono" style={{ fontWeight: 600, color: 'var(--accent-blue)' }}>{line.poNumber}</td>
                    <td>{line.supplierName}</td>
                    <td>
                      <div style={{ fontSize: 12, fontWeight: 600 }}>{line.poType}</div>
                      <span className="badge badge-muted" style={{ fontSize: 10 }}>{line.status}</span>
                    </td>
                    <td>
                      {line.workPackageCode && <span className="badge badge-blue" style={{ fontSize: 10.5, marginRight: 4 }}>{line.workPackageCode}</span>}
                      {line.jobNumber && <span className="mono" style={{ fontSize: 11, color: 'var(--text-muted)' }}>{line.jobNumber}</span>}
                    </td>
                    <td style={{ maxWidth: 260 }}>{line.description}</td>
                    <td style={{ textAlign: 'right' }} className="mono">{line.quantityReceived} / {line.quantityOrdered}</td>
                    <td style={{ textAlign: 'right', fontWeight: 600, color: line.committedAmount > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' }}>
                      {formatMoney(line.committedAmount, 2)}
                    </td>
                    <td style={{ textAlign: 'right', fontWeight: 600, color: line.accruedAmount > 0 ? 'var(--text-primary)' : 'var(--text-muted)' }}>
                      {formatMoney(line.accruedAmount, 2)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        )}
      </div>

      {/* Attributed Expenses (Direct, Job-Linked, and Shared Split Allocations) */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <Receipt size={15} color="var(--accent-violet)" /> Project &amp; Shared-Allocation Expenses
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              Aggregates authoritative Finance Expenses (Direct, Job-Linked, or Split-Allocated via Cost Allocation). Never duplicates Finance ledger entries.
            </p>
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <button type="button" className="btn btn-secondary btn-sm" onClick={() => router.push('/dashboard/finance')}>
              Open Finance <ArrowUpRight size={13} />
            </button>
            {canEdit && (
              <button type="button" className="btn btn-primary btn-sm" onClick={openSplitModal}>
                <Plus size={13} /> Allocate Shared Expense
              </button>
            )}
          </div>
        </div>

        {expenses.length === 0 ? (
          <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No direct, job-linked, or split-allocated expenses recorded for this project yet.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Attribution</th>
                  <th>Category</th>
                  <th>Description</th>
                  <th>WP / Job</th>
                  <th style={{ textAlign: 'right' }}>Full Expense</th>
                  <th style={{ textAlign: 'right' }}>Attributed Share</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {expenses.map((exp, idx) => (
                  <tr key={`${exp.expenseId}-${exp.allocationId ?? idx}`}>
                    <td style={{ whiteSpace: 'nowrap' }}>{fmtDate(exp.expenseDate)}</td>
                    <td>
                      <span className={`badge ${exp.attributionType === 'SplitAllocation' ? 'badge-violet' : exp.attributionType === 'JobLinked' ? 'badge-blue' : 'badge-green'}`} style={{ fontSize: 10.5 }}>
                        {exp.attributionType === 'SplitAllocation' ? `Split (${exp.allocationPercent}%)` : exp.attributionType}
                      </span>
                    </td>
                    <td>{exp.category}</td>
                    <td>{exp.description}</td>
                    <td>
                      {exp.workPackageCode && <span className="badge badge-muted" style={{ fontSize: 10.5, marginRight: 4 }}>{exp.workPackageCode}</span>}
                      {exp.jobNumber && <span className="mono" style={{ fontSize: 11 }}>{exp.jobNumber}</span>}
                    </td>
                    <td style={{ textAlign: 'right', color: 'var(--text-muted)' }}>{formatMoney(exp.fullExpenseAmount, 2)}</td>
                    <td style={{ textAlign: 'right', fontWeight: 700 }}>{formatMoney(exp.attributedAmount, 2)}</td>
                    <td style={{ textAlign: 'right' }}>
                      {canEdit && exp.allocationId && (
                        <button
                          type="button"
                          className="btn btn-ghost btn-sm"
                          style={{ color: 'var(--accent-rose)' }}
                          title="Remove split allocation"
                          onClick={() => handleDeleteAllocation(exp.allocationId)}
                        >
                          <Trash2 size={13} />
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        )}
      </div>

      {/* Shared Expense Split Allocation SlideOver */}
      <SlideOver
        open={allocOpen}
        onClose={() => setAllocOpen(false)}
        title="Allocate Shared Expense"
        subtitle="Split an unattributed workshop/overhead expense across projects without duplicating the Finance ledger."
        width={480}
      >
        <form onSubmit={handleSaveAllocation} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-field">
            <label className="form-label">Unattributed Finance Expense *</label>
            <select
              className="form-select"
              required
              value={allocForm.expenseId}
              onChange={e => {
                const exp = unassignedExpenses.find(x => String(x.id) === e.target.value);
                setAllocForm({
                  ...allocForm,
                  expenseId: e.target.value,
                  allocatedAmount: exp ? String(exp.amount) : '',
                  allocationPercent: '100',
                });
              }}
            >
              <option value="">{loadingExp ? 'Loading expenses…' : 'Select shared expense…'}</option>
              {unassignedExpenses.map(e => (
                <option key={e.id} value={e.id}>
                  #{e.id} · {fmtDate(e.expenseDate)} · {e.description} ({formatMoney(e.amount, 2)})
                </option>
              ))}
            </select>
            {!loadingExp && unassignedExpenses.length === 0 && (
              <p style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>
                No unattributed expenses found. Record a shared expense (without selecting a Job Card or Project) in Finance first.
              </p>
            )}
          </div>

          <div className="form-field">
            <label className="form-label">Target Work Package <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(optional)</span></label>
            <select
              className="form-select"
              value={allocForm.workPackageId}
              onChange={e => setAllocForm({ ...allocForm, workPackageId: e.target.value })}
            >
              <option value="">Project-level allocation</option>
              {(dossier.workPackages || []).map((wp: any) => (
                <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>
              ))}
            </select>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Allocated Amount *</label>
              <input
                type="number"
                step="0.01"
                min="0.01"
                max={selectedExpense?.amount || undefined}
                required
                className="form-input"
                value={allocForm.allocatedAmount}
                onChange={e => {
                  const val = parseFloat(e.target.value) || 0;
                  const pct = selectedExpense?.amount > 0 ? Math.round((val / selectedExpense.amount) * 10000) / 100 : 0;
                  setAllocForm({ ...allocForm, allocatedAmount: e.target.value, allocationPercent: String(pct) });
                }}
              />
            </div>
            <div className="form-field">
              <label className="form-label">Share (%)</label>
              <input
                type="number"
                step="0.01"
                min="0.01"
                max="100"
                className="form-input"
                value={allocForm.allocationPercent}
                onChange={e => {
                  const pct = parseFloat(e.target.value) || 0;
                  const amt = selectedExpense?.amount > 0 ? Math.round((selectedExpense.amount * pct / 100) * 100) / 100 : 0;
                  setAllocForm({ ...allocForm, allocationPercent: e.target.value, allocatedAmount: selectedExpense ? String(amt) : allocForm.allocatedAmount });
                }}
              />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Allocation Basis / Notes</label>
            <textarea
              className="form-textarea"
              rows={2}
              placeholder="e.g. 50% of heavy crane mobilisation shared with Project B"
              value={allocForm.notes}
              onChange={e => setAllocForm({ ...allocForm, notes: e.target.value })}
            />
          </div>

          <div style={{ display: 'flex', gap: 10, marginTop: 8 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setAllocOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>
              {saving ? 'Allocating…' : 'Save Allocation'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// TAB 5: CHANGE REQUESTS & IMMUTABLE BASELINES
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectChangeBaselinesTab({ dossier, onRefresh, canEdit, canApproveCr }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();

  const [crDrawer, setCrDrawer] = useState(false);
  const [saving, setSaving] = useState(false);
  const [crForm, setCrForm] = useState({
    title: '',
    workPackageId: '',
    changeType: 3,
    description: '',
    labourBudgetDelta: '0',
    materialsBudgetDelta: '0',
    subcontractingBudgetDelta: '0',
    expensesBudgetDelta: '0',
    scheduleImpactDays: '0',
    revenueImpact: '0',
    clientReference: '',
    createsNewBaseline: true,
  });

  const handleCreateCr = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!crForm.title.trim()) return;
    setSaving(true);
    try {
      await projectsApi.createChangeRequest(dossier.id, {
        title: crForm.title.trim(),
        workPackageId: crForm.workPackageId ? Number(crForm.workPackageId) : null,
        changeType: Number(crForm.changeType),
        description: crForm.description.trim() || null,
        labourBudgetDelta: parseFloat(crForm.labourBudgetDelta) || 0,
        materialsBudgetDelta: parseFloat(crForm.materialsBudgetDelta) || 0,
        subcontractingBudgetDelta: parseFloat(crForm.subcontractingBudgetDelta) || 0,
        expensesBudgetDelta: parseFloat(crForm.expensesBudgetDelta) || 0,
        scheduleImpactDays: parseInt(crForm.scheduleImpactDays, 10) || 0,
        revenueImpact: parseFloat(crForm.revenueImpact) || 0,
        clientReference: crForm.clientReference.trim() || null,
        createsNewBaseline: crForm.createsNewBaseline,
      });
      toast.success('Change Request created in Draft.');
      setCrDrawer(false);
      setCrForm({
        title: '', workPackageId: '', changeType: 3, description: '',
        labourBudgetDelta: '0', materialsBudgetDelta: '0', subcontractingBudgetDelta: '0',
        expensesBudgetDelta: '0', scheduleImpactDays: '0', revenueImpact: '0',
        clientReference: '', createsNewBaseline: true,
      });
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleSubmitCr = async (id: number) => {
    try {
      await projectsApi.submitChangeRequest(id);
      toast.success('Change Request submitted for approval.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleApproveCr = async (id: number) => {
    const notes = prompt('Approval notes / commercial reference (optional):');
    if (notes === null) return;
    try {
      await projectsApi.approveChangeRequest(id, { notes: notes.trim() || undefined });
      toast.success('Change Request approved and Revised Budget updated.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleRejectCr = async (id: number) => {
    const notes = prompt('Rejection reason:');
    if (notes === null) return;
    try {
      await projectsApi.rejectChangeRequest(id, { notes: notes.trim() || 'Rejected' });
      toast.success('Change Request rejected.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const crs: any[] = dossier.changeRequests || [];
  const baselines: any[] = dossier.baselines || [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Change Requests */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <GitBranch size={15} color="var(--accent-blue)" /> Change Requests &amp; Variations
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              All post-baseline budget, contract value, and schedule revisions are governed via auditable Change Requests. Original Baseline 0 is never overwritten.
            </p>
          </div>
          {canEdit && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setCrDrawer(true)}>
              <Plus size={13} /> Raise Change Request
            </button>
          )}
        </div>

        {crs.length === 0 ? (
          <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No Change Requests logged yet.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>CR #</th>
                  <th>Title &amp; Scope</th>
                  <th>Type</th>
                  <th style={{ textAlign: 'right' }}>Cost Delta</th>
                  <th style={{ textAlign: 'right' }}>Revenue Delta</th>
                  <th style={{ textAlign: 'center' }}>Schedule</th>
                  <th>Status</th>
                  <th>Requested / Approved</th>
                  <th style={{ textAlign: 'right' }}>Actions</th>
                </tr>
              </thead>
              <tbody>
                {crs.map(cr => {
                  const st = CR_STATUS_META[cr.status] ?? CR_STATUS_META[0];
                  return (
                    <tr key={cr.id}>
                      <td className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)' }}>{cr.changeNumber}</td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{cr.title}</div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                          {cr.workPackageCode ? `WP: ${cr.workPackageCode}` : 'Project-wide'}
                          {cr.clientReference ? ` · Ref: ${cr.clientReference}` : ''}
                        </div>
                      </td>
                      <td><span className="badge badge-muted">{CR_TYPE_META[cr.changeType] ?? 'Combined'}</span></td>
                      <td style={{ textAlign: 'right', fontWeight: 600, color: cr.totalCostImpact > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                        {cr.totalCostImpact >= 0 ? '+' : ''}{formatMoney(cr.totalCostImpact, 2)}
                      </td>
                      <td style={{ textAlign: 'right', fontWeight: 600, color: cr.revenueImpact >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' }}>
                        {cr.revenueImpact >= 0 ? '+' : ''}{formatMoney(cr.revenueImpact, 2)}
                      </td>
                      <td style={{ textAlign: 'center' }} className="mono">
                        {cr.scheduleImpactDays >= 0 ? `+${cr.scheduleImpactDays}d` : `${cr.scheduleImpactDays}d`}
                      </td>
                      <td><span className={`badge ${st.badge}`}>{st.label}</span></td>
                      <td style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                        <div>Req: {cr.requestedByName}</div>
                        {cr.approvedByName && <div>App: {cr.approvedByName} ({fmtDate(cr.approvedAt)})</div>}
                      </td>
                      <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                        {cr.status === 0 && canEdit && (
                          <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleSubmitCr(cr.id)}>
                            <Send size={12} /> Submit
                          </button>
                        )}
                        {cr.status === 1 && canApproveCr && (
                          <div style={{ display: 'inline-flex', gap: 6 }}>
                            <button type="button" className="btn btn-primary btn-sm" onClick={() => handleApproveCr(cr.id)}>
                              <CheckCircle2 size={12} /> Approve
                            </button>
                            <button type="button" className="btn btn-secondary btn-sm" style={{ color: 'var(--accent-rose)' }} onClick={() => handleRejectCr(cr.id)}>
                              <XCircle size={12} /> Reject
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

      {/* Immutable Baseline History */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)' }}>
          <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
            <Lock size={15} color="var(--accent-emerald)" /> Immutable Baseline Snapshots (Baseline 0 → N)
          </h3>
          <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
            Baseline 0 preserves the original approved budget and dates permanently. Subsequent baselines are created automatically when major Change Requests are approved.
          </p>
        </div>

        {baselines.length === 0 ? (
          <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            Project is not baselined yet. Use <strong>Freeze Baseline 0</strong> in the header once your Phases and Work Packages are ready.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Baseline</th>
                  <th>Name &amp; Trigger</th>
                  <th style={{ textAlign: 'right' }}>Total Budget</th>
                  <th style={{ textAlign: 'right' }}>Planned Hours</th>
                  <th>Baseline Schedule</th>
                  <th>Approved By</th>
                </tr>
              </thead>
              <tbody>
                {baselines.map(b => (
                  <tr key={b.id}>
                    <td>
                      <span className={`badge ${b.baselineNumber === 0 ? 'badge-green' : 'badge-blue'}`}>
                        BL-{b.baselineNumber}
                      </span>
                    </td>
                    <td>
                      <div style={{ fontWeight: 600 }}>{b.name}</div>
                      <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                        {b.changeNumber ? `Triggered by ${b.changeNumber}` : (b.reason || 'Original approved baseline')}
                      </div>
                    </td>
                    <td style={{ textAlign: 'right', fontWeight: 700 }}>{formatMoney(b.totalBudget, 2)}</td>
                    <td style={{ textAlign: 'right' }} className="mono">{Number(b.totalPlannedHours || 0).toFixed(1)}h</td>
                    <td>{fmtDate(b.plannedStartDate)} → {fmtDate(b.plannedEndDate)}</td>
                    <td style={{ fontSize: 12 }}>{b.approvedByName} · {fmtDate(b.approvedAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        )}
      </div>

      {/* Create Change Request SlideOver */}
      <SlideOver
        open={crDrawer}
        onClose={() => setCrDrawer(false)}
        title="Raise Project Change Request"
        subtitle="Propose an auditable cost, schedule, or commercial scope variation."
        width={540}
      >
        <form onSubmit={handleCreateCr} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-field">
            <label className="form-label">Title *</label>
            <input
              className="form-input"
              required
              placeholder="e.g. Additional Hydraulic Line Replacement on Dump Truck #3"
              value={crForm.title}
              onChange={e => setCrForm({ ...crForm, title: e.target.value })}
            />
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Change Type</label>
              <select className="form-select" value={crForm.changeType} onChange={e => setCrForm({ ...crForm, changeType: Number(e.target.value) })}>
                {Object.entries(CR_TYPE_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Target Work Package</label>
              <select className="form-select" value={crForm.workPackageId} onChange={e => setCrForm({ ...crForm, workPackageId: e.target.value })}>
                <option value="">Project-wide variation</option>
                {(dossier.workPackages || []).map((wp: any) => (
                  <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Labour Budget Delta</label>
              <input type="number" step="0.01" className="form-input" value={crForm.labourBudgetDelta} onChange={e => setCrForm({ ...crForm, labourBudgetDelta: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Materials Budget Delta</label>
              <input type="number" step="0.01" className="form-input" value={crForm.materialsBudgetDelta} onChange={e => setCrForm({ ...crForm, materialsBudgetDelta: e.target.value })} />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Subcontracting Delta</label>
              <input type="number" step="0.01" className="form-input" value={crForm.subcontractingBudgetDelta} onChange={e => setCrForm({ ...crForm, subcontractingBudgetDelta: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Expenses Delta</label>
              <input type="number" step="0.01" className="form-input" value={crForm.expensesBudgetDelta} onChange={e => setCrForm({ ...crForm, expensesBudgetDelta: e.target.value })} />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Commercial Revenue Impact</label>
              <input type="number" step="0.01" className="form-input" value={crForm.revenueImpact} onChange={e => setCrForm({ ...crForm, revenueImpact: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Schedule Impact (Days)</label>
              <input type="number" className="form-input" value={crForm.scheduleImpactDays} onChange={e => setCrForm({ ...crForm, scheduleImpactDays: e.target.value })} />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Client PO / Variation Reference</label>
            <input className="form-input" placeholder="e.g. VO-CLIENT-2026-14" value={crForm.clientReference} onChange={e => setCrForm({ ...crForm, clientReference: e.target.value })} />
          </div>

          <div className="form-field">
            <label className="form-label">Justification &amp; Technical Details</label>
            <textarea className="form-textarea" rows={3} value={crForm.description} onChange={e => setCrForm({ ...crForm, description: e.target.value })} />
          </div>

          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={crForm.createsNewBaseline} onChange={e => setCrForm({ ...crForm, createsNewBaseline: e.target.checked })} />
            <span>Create a new numbered Baseline snapshot upon approval (preserves Baseline 0)</span>
          </label>

          <div style={{ display: 'flex', gap: 10, marginTop: 8 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setCrDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>
              {saving ? 'Saving…' : 'Create Change Request'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// TAB 6: RISKS, ISSUES & HOLD/RESUME AUDIT TIMELINE
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectRisksHoldsTab({ dossier, users, onRefresh, canEdit }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();

  const [raidDrawer, setRaidDrawer] = useState(false);
  const [saving, setSaving] = useState(false);
  const [raidForm, setRaidForm] = useState({
    recordType: 0,
    title: '',
    workPackageId: '',
    probability: 2,
    impact: 2,
    ownerId: '',
    dueDate: '',
    costExposureEstimate: '',
    scheduleExposureDays: '',
    mitigationPlan: '',
    description: '',
  });

  const handleSaveRaid = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!raidForm.title.trim()) return;
    setSaving(true);
    try {
      await projectsApi.createRiskIssue(dossier.id, {
        recordType: Number(raidForm.recordType),
        title: raidForm.title.trim(),
        workPackageId: raidForm.workPackageId ? Number(raidForm.workPackageId) : null,
        probability: Number(raidForm.probability),
        impact: Number(raidForm.impact),
        ownerId: raidForm.ownerId || null,
        dueDate: raidForm.dueDate ? new Date(raidForm.dueDate).toISOString() : null,
        costExposureEstimate: raidForm.costExposureEstimate ? parseFloat(raidForm.costExposureEstimate) : null,
        scheduleExposureDays: raidForm.scheduleExposureDays ? parseInt(raidForm.scheduleExposureDays, 10) : null,
        mitigationPlan: raidForm.mitigationPlan.trim() || null,
        description: raidForm.description.trim() || null,
        status: 0,
      });
      toast.success('RAID record logged.');
      setRaidDrawer(false);
      setRaidForm({
        recordType: 0, title: '', workPackageId: '', probability: 2, impact: 2,
        ownerId: '', dueDate: '', costExposureEstimate: '', scheduleExposureDays: '',
        mitigationPlan: '', description: '',
      });
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleRaidStatusChange = async (r: any, newStatus: number) => {
    try {
      await projectsApi.updateRiskIssue(r.id, {
        workPackageId: r.workPackageId,
        code: r.code,
        recordType: r.recordType,
        title: r.title,
        description: r.description,
        probability: r.probability,
        impact: r.impact,
        mitigationPlan: r.mitigationPlan,
        ownerId: r.ownerId,
        dueDate: r.dueDate,
        status: newStatus,
        costExposureEstimate: r.costExposureEstimate,
        scheduleExposureDays: r.scheduleExposureDays,
      });
      toast.success(`${r.code} updated to ${RISK_STATUS_META[newStatus]?.label}.`);
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const risks: any[] = dossier.risksAndIssues || [];
  const holds: any[] = dossier.holdEvents || [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* RAID Register */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <ShieldAlert size={15} color="var(--accent-rose)" /> Risks &amp; Issues Register (RAID)
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              Critical open Issues (Impact = Critical) automatically block Project Closeout unless resolved or formally overridden.
            </p>
          </div>
          {canEdit && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setRaidDrawer(true)}>
              <Plus size={13} /> Log Risk / Issue
            </button>
          )}
        </div>

        {risks.length === 0 ? (
          <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No risks or issues logged for this project.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Type</th>
                  <th>Title &amp; Mitigation</th>
                  <th style={{ textAlign: 'center' }}>Severity (P×I)</th>
                  <th style={{ textAlign: 'right' }}>Exposure</th>
                  <th>Owner &amp; Due</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {risks.map(r => {
                  const rt = RISK_TYPE_META[r.recordType] ?? RISK_TYPE_META[0];
                  const st = RISK_STATUS_META[r.status] ?? RISK_STATUS_META[0];
                  const sevColor = r.severityScore >= 8 ? 'var(--accent-rose)' : r.severityScore >= 4 ? 'var(--accent-amber)' : 'var(--accent-emerald)';
                  return (
                    <tr key={r.id}>
                      <td className="mono" style={{ fontWeight: 700 }}>{r.code}</td>
                      <td><span className={`badge ${rt.badge}`}>{rt.label}</span></td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{r.title}</div>
                        {r.mitigationPlan && <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2 }}>{r.mitigationPlan}</div>}
                      </td>
                      <td style={{ textAlign: 'center' }}>
                        <span className="mono" style={{ fontWeight: 700, color: sevColor }}>{r.severityScore}</span>
                        <div style={{ fontSize: 10.5, color: 'var(--text-muted)' }}>
                          {RISK_PROB_META[r.probability]} × {RISK_IMPACT_META[r.impact]}
                        </div>
                      </td>
                      <td style={{ textAlign: 'right', fontSize: 12 }}>
                        {r.costExposureEstimate ? <div>{formatMoney(r.costExposureEstimate, 0)}</div> : null}
                        {r.scheduleExposureDays ? <div style={{ color: 'var(--text-muted)' }}>{r.scheduleExposureDays}d</div> : null}
                        {!r.costExposureEstimate && !r.scheduleExposureDays && '—'}
                      </td>
                      <td style={{ fontSize: 12 }}>
                        <div>{r.ownerName || 'Unassigned'}</div>
                        <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{fmtDate(r.dueDate)}</div>
                      </td>
                      <td>
                        {canEdit ? (
                          <select
                            className="search-input"
                            style={{ fontSize: 11.5, padding: '4px 8px' }}
                            value={r.status}
                            onChange={e => handleRaidStatusChange(r, Number(e.target.value))}
                          >
                            {Object.entries(RISK_STATUS_META).map(([k, v]) => (
                              <option key={k} value={k}>{v.label}</option>
                            ))}
                          </select>
                        ) : (
                          <span className={`badge ${st.badge}`}>{st.label}</span>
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

      {/* Hold / Resume History */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)' }}>
          <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
            <History size={15} color="var(--accent-amber)" /> Hold &amp; Resume Audit Log ({dossier.cumulativeHoldDays || 0} cumulative hold days)
          </h3>
        </div>

        {holds.length === 0 ? (
          <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No project hold events have occurred.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Initiated By</th>
                  <th>Reason</th>
                  <th>Held At / By</th>
                  <th>Resumed At / By</th>
                  <th style={{ textAlign: 'center' }}>Duration</th>
                  <th style={{ textAlign: 'center' }}>Jobs Held</th>
                  <th style={{ textAlign: 'center' }}>Schedule Shift</th>
                </tr>
              </thead>
              <tbody>
                {holds.map(h => (
                  <tr key={h.id}>
                    <td><span className="badge badge-amber">{HOLD_INITIATOR_META[h.initiatedBy] ?? 'Client'}</span></td>
                    <td>
                      <div style={{ fontWeight: 500 }}>{h.reason}</div>
                      {h.resumeNotes && <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>Resume: {h.resumeNotes}</div>}
                    </td>
                    <td style={{ fontSize: 12 }}>{fmtDate(h.heldAt)} · {h.heldByName}</td>
                    <td style={{ fontSize: 12 }}>
                      {h.resumedAt ? `${fmtDate(h.resumedAt)} · ${h.resumedByName}` : <span className="badge badge-amber">Active Hold</span>}
                    </td>
                    <td style={{ textAlign: 'center' }} className="mono">{h.durationDays}d</td>
                    <td style={{ textAlign: 'center' }} className="mono">{h.cascadeJobCardsHeld}</td>
                    <td style={{ textAlign: 'center' }} className="mono">+{h.scheduleShiftDaysApplied}d</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        )}
      </div>

      {/* Add Risk/Issue SlideOver */}
      <SlideOver
        open={raidDrawer}
        onClose={() => setRaidDrawer(false)}
        title="Log Project Risk or Issue"
        subtitle="Track operational, supply chain, safety, or commercial exposure."
        width={500}
      >
        <form onSubmit={handleSaveRaid} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Record Type</label>
              <select className="form-select" value={raidForm.recordType} onChange={e => setRaidForm({ ...raidForm, recordType: Number(e.target.value) })}>
                <option value={0}>Risk (Potential)</option>
                <option value={1}>Issue (Active)</option>
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Work Package</label>
              <select className="form-select" value={raidForm.workPackageId} onChange={e => setRaidForm({ ...raidForm, workPackageId: e.target.value })}>
                <option value="">Project-wide</option>
                {(dossier.workPackages || []).map((wp: any) => (
                  <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Title *</label>
            <input className="form-input" required value={raidForm.title} onChange={e => setRaidForm({ ...raidForm, title: e.target.value })} placeholder="e.g. OEM crankshaft lead-time risk from Johannesburg" />
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Probability</label>
              <select className="form-select" value={raidForm.probability} onChange={e => setRaidForm({ ...raidForm, probability: Number(e.target.value) })}>
                <option value={1}>Low (1)</option>
                <option value={2}>Medium (2)</option>
                <option value={3}>High (3)</option>
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Impact</label>
              <select className="form-select" value={raidForm.impact} onChange={e => setRaidForm({ ...raidForm, impact: Number(e.target.value) })}>
                <option value={1}>Low (1)</option>
                <option value={2}>Medium (2)</option>
                <option value={3}>High (3)</option>
                <option value={4}>Critical (4)</option>
              </select>
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Cost Exposure Estimate</label>
              <input type="number" step="0.01" className="form-input" value={raidForm.costExposureEstimate} onChange={e => setRaidForm({ ...raidForm, costExposureEstimate: e.target.value })} placeholder="0.00" />
            </div>
            <div className="form-field">
              <label className="form-label">Schedule Exposure (Days)</label>
              <input type="number" className="form-input" value={raidForm.scheduleExposureDays} onChange={e => setRaidForm({ ...raidForm, scheduleExposureDays: e.target.value })} placeholder="0" />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Owner</label>
              <select className="form-select" value={raidForm.ownerId} onChange={e => setRaidForm({ ...raidForm, ownerId: e.target.value })}>
                <option value="">Unassigned</option>
                {users.map(u => (
                  <option key={u.id} value={u.id}>{[u.firstName, u.lastName].filter(Boolean).join(' ') || u.email}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Target Resolution Date</label>
              <input type="date" className="form-input" value={raidForm.dueDate} onChange={e => setRaidForm({ ...raidForm, dueDate: e.target.value })} />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Mitigation / Action Plan</label>
            <textarea className="form-textarea" rows={3} value={raidForm.mitigationPlan} onChange={e => setRaidForm({ ...raidForm, mitigationPlan: e.target.value })} />
          </div>

          <div style={{ display: 'flex', gap: 10, marginTop: 8 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setRaidDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>
              {saving ? 'Saving…' : 'Log Record'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// TAB 7: VERSIONED DOCUMENTS & 6-GATE PROJECT CLOSEOUT
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectDocumentsCloseoutTab({ dossier, onRefresh, canEdit, canCloseout }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();

  const [docDrawer, setDocDrawer] = useState(false);
  const [savingDoc, setSavingDoc] = useState(false);
  const [docForm, setDocForm] = useState({
    category: 0,
    documentCode: '',
    title: '',
    fileName: '',
    filePath: '',
    workPackageId: '',
    supersedesDocumentId: '',
  });

  const [closing, setClosing] = useState(false);
  const [closeForm, setCloseForm] = useState({
    openCommitmentsReconciled: true,
    finalInvoicingCompleted: true,
    handoverDocumentsDelivered: true,
    overrideOpenItemsWithJustification: false,
    punchListNotes: '',
    lessonsLearned: '',
    warrantyStartDate: new Date().toISOString().slice(0, 10),
    warrantyEndDate: new Date(Date.now() + 365 * 86400000).toISOString().slice(0, 10),
    clientSignOffName: '',
    clientSignOffDate: new Date().toISOString().slice(0, 10),
  });

  const handleAddDoc = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!docForm.title.trim() || !docForm.fileName.trim()) return;
    setSavingDoc(true);
    try {
      await projectsApi.createDocument(dossier.id, {
        category: Number(docForm.category),
        documentCode: docForm.documentCode.trim() || null,
        title: docForm.title.trim(),
        fileName: docForm.fileName.trim(),
        filePath: docForm.filePath.trim() || `/project-docs/${dossier.projectCode}/${docForm.fileName.trim()}`,
        workPackageId: docForm.workPackageId ? Number(docForm.workPackageId) : null,
        supersedesDocumentId: docForm.supersedesDocumentId ? Number(docForm.supersedesDocumentId) : null,
        contentType: 'application/pdf',
        fileSizeBytes: 0,
      });
      toast.success('Project document registered.');
      setDocDrawer(false);
      setDocForm({ category: 0, documentCode: '', title: '', fileName: '', filePath: '', workPackageId: '', supersedesDocumentId: '' });
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setSavingDoc(false);
    }
  };

  const handleApproveDoc = async (id: number) => {
    try {
      await projectsApi.approveDocument(id);
      toast.success('Document approved.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleCloseout = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!confirm('Execute formal Project Closeout & Handover? Closed projects cannot accept new active changes.')) return;
    setClosing(true);
    try {
      await projectsApi.executeCloseout(dossier.id, {
        openCommitmentsReconciled: closeForm.openCommitmentsReconciled,
        finalInvoicingCompleted: closeForm.finalInvoicingCompleted,
        handoverDocumentsDelivered: closeForm.handoverDocumentsDelivered,
        overrideOpenItemsWithJustification: closeForm.overrideOpenItemsWithJustification,
        punchListNotes: closeForm.punchListNotes.trim() || null,
        lessonsLearned: closeForm.lessonsLearned.trim() || null,
        warrantyStartDate: closeForm.warrantyStartDate ? new Date(closeForm.warrantyStartDate).toISOString() : null,
        warrantyEndDate: closeForm.warrantyEndDate ? new Date(closeForm.warrantyEndDate).toISOString() : null,
        clientSignOffName: closeForm.clientSignOffName.trim() || null,
        clientSignOffDate: closeForm.clientSignOffDate ? new Date(closeForm.clientSignOffDate).toISOString() : null,
      });
      toast.success('Project formally closed and handed over.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    } finally {
      setClosing(false);
    }
  };

  const docs: any[] = dossier.documents || [];
  const readiness = dossier.closeoutReadiness || {};
  const closeout = dossier.closeout;

  const gates = [
    { label: 'All Work Packages Completed / Cancelled', ok: (readiness.openWorkPackagesCount ?? 0) === 0, detail: `${readiness.openWorkPackagesCount ?? 0} open` },
    { label: 'All Linked Job Cards Closed / Dispositioned', ok: (readiness.openJobCardsCount ?? 0) === 0, detail: `${readiness.openJobCardsCount ?? 0} open` },
    { label: 'Open PO Commitments Reconciled', ok: (readiness.openCommittedAmount ?? 0) === 0, detail: `${formatMoney(readiness.openCommittedAmount ?? 0, 2)} remaining` },
    { label: 'No Open Critical Issues', ok: (readiness.openCriticalIssuesCount ?? 0) === 0, detail: `${readiness.openCriticalIssuesCount ?? 0} critical` },
    { label: 'Receivables / Final Billing Reviewed', ok: (readiness.outstandingReceivables ?? 0) === 0, detail: `${formatMoney(readiness.outstandingReceivables ?? 0, 2)} AR` },
    { label: 'Approved Handover / Certificate Docs Logged', ok: (readiness.approvedHandoverDocsCount ?? 0) > 0, detail: `${readiness.approvedHandoverDocsCount ?? 0} approved` },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Documents Register */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <FileText size={15} color="var(--accent-blue)" /> Controlled Project Documents
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              SOWs, engineering drawings, client approvals, inspection certificates, and handover packs with version supersession.
            </p>
          </div>
          {canEdit && (
            <button type="button" className="btn btn-primary btn-sm" onClick={() => setDocDrawer(true)}>
              <Plus size={13} /> Register Document
            </button>
          )}
        </div>

        {docs.length === 0 ? (
          <div style={{ padding: 26, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No project documents registered yet.
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Doc Code</th>
                  <th>Category</th>
                  <th>Title &amp; File</th>
                  <th style={{ textAlign: 'center' }}>Version</th>
                  <th>Approval Status</th>
                  <th>Approved By</th>
                  <th style={{ textAlign: 'right' }}>Action</th>
                </tr>
              </thead>
              <tbody>
                {docs.map(d => {
                  const st = DOC_APPROVAL_META[d.approvalStatus] ?? DOC_APPROVAL_META[0];
                  return (
                    <tr key={d.id}>
                      <td className="mono" style={{ fontWeight: 600 }}>{d.documentCode || `DOC-${d.id}`}</td>
                      <td><span className="badge badge-muted">{DOC_CATEGORY_META[d.category] ?? 'Other'}</span></td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{d.title}</div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{d.fileName}</div>
                      </td>
                      <td style={{ textAlign: 'center' }} className="mono">v{d.versionNumber}</td>
                      <td><span className={`badge ${st.badge}`}>{st.label}</span></td>
                      <td style={{ fontSize: 12 }}>{d.approvedByName ? `${d.approvedByName} (${fmtDate(d.approvedAt)})` : '—'}</td>
                      <td style={{ textAlign: 'right' }}>
                        {canEdit && d.approvalStatus !== 2 && d.approvalStatus !== 3 && (
                          <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleApproveDoc(d.id)}>
                            <Check size={12} /> Approve
                          </button>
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

      {/* 6-Gate Project Closeout & Handover */}
      <div className="card-elevated" style={{ padding: 20 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16, flexWrap: 'wrap', gap: 10 }}>
          <div>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <Award size={16} color="var(--accent-emerald)" /> 6-Gate Project Closeout &amp; Handover
            </h3>
            <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
              Formal operational, commercial, and documentation sign-off before archiving the project.
            </p>
          </div>
          {closeout ? (
            <span className="badge badge-green" style={{ padding: '6px 12px', fontSize: 12 }}>
              Closed {fmtDate(closeout.closedAt)} · Signed by {closeout.clientSignOffName || closeout.internalApprovedByName}
            </span>
          ) : (
            <span className={`badge ${readiness.readyForCloseout ? 'badge-green' : 'badge-amber'}`}>
              {readiness.readyForCloseout ? 'All Gates Ready' : `${(readiness.blockingItems || []).length} Blocking Item(s)`}
            </span>
          )}
        </div>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 10, marginBottom: 18 }}>
          {gates.map(g => (
            <div key={g.label} style={{
              padding: '10px 12px', borderRadius: 8,
              border: `1px solid ${g.ok ? 'rgba(16,185,129,0.35)' : 'rgba(245,158,11,0.4)'}`,
              background: g.ok ? 'rgba(16,185,129,0.06)' : 'rgba(245,158,11,0.06)',
              display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10,
            }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                {g.ok ? <CheckCircle2 size={15} color="var(--accent-emerald)" /> : <AlertTriangle size={15} color="var(--accent-amber)" />}
                <span style={{ fontSize: 12.5, fontWeight: 600 }}>{g.label}</span>
              </div>
              <span style={{ fontSize: 11.5, color: 'var(--text-muted)', whiteSpace: 'nowrap' }}>{g.detail}</span>
            </div>
          ))}
        </div>

        {closeout ? (
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 14, paddingTop: 14, borderTop: '1px solid var(--border-subtle)', fontSize: 13 }}>
            <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Client Sign-Off</span><strong>{closeout.clientSignOffName || '—'}</strong> ({fmtDate(closeout.clientSignOffDate)})</div>
            <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Internal Approval</span><strong>{closeout.internalApprovedByName || '—'}</strong></div>
            <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Warranty Period</span><strong>{fmtDate(closeout.warrantyStartDate)} → {fmtDate(closeout.warrantyEndDate)}</strong></div>
            <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Punch List Notes</span>{closeout.punchListNotes || 'None'}</div>
            <div style={{ gridColumn: '1 / -1' }}><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Lessons Learned</span>{closeout.lessonsLearned || 'None recorded'}</div>
          </div>
        ) : canCloseout ? (
          <form onSubmit={handleCloseout} style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 16, display: 'flex', flexDirection: 'column', gap: 12 }}>
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Client Representative Sign-Off Name *</label>
                <input className="form-input" required value={closeForm.clientSignOffName} onChange={e => setCloseForm({ ...closeForm, clientSignOffName: e.target.value })} placeholder="e.g. Eng. B. Mulenga" />
              </div>
              <div className="form-field">
                <label className="form-label">Client Sign-Off Date</label>
                <input type="date" className="form-input" value={closeForm.clientSignOffDate} onChange={e => setCloseForm({ ...closeForm, clientSignOffDate: e.target.value })} />
              </div>
            </div>
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Warranty Start</label>
                <input type="date" className="form-input" value={closeForm.warrantyStartDate} onChange={e => setCloseForm({ ...closeForm, warrantyStartDate: e.target.value })} />
              </div>
              <div className="form-field">
                <label className="form-label">Warranty End</label>
                <input type="date" className="form-input" value={closeForm.warrantyEndDate} onChange={e => setCloseForm({ ...closeForm, warrantyEndDate: e.target.value })} />
              </div>
            </div>
            <div className="form-row">
              <div className="form-field">
                <label className="form-label">Punch List / Handover Disposition Notes</label>
                <textarea className="form-textarea" rows={2} value={closeForm.punchListNotes} onChange={e => setCloseForm({ ...closeForm, punchListNotes: e.target.value })} />
              </div>
              <div className="form-field">
                <label className="form-label">Lessons Learned</label>
                <textarea className="form-textarea" rows={2} value={closeForm.lessonsLearned} onChange={e => setCloseForm({ ...closeForm, lessonsLearned: e.target.value })} />
              </div>
            </div>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, fontSize: 12.5 }}>
              <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
                <input type="checkbox" checked={closeForm.openCommitmentsReconciled} onChange={e => setCloseForm({ ...closeForm, openCommitmentsReconciled: e.target.checked })} />
                Open Commitments Reconciled
              </label>
              <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
                <input type="checkbox" checked={closeForm.finalInvoicingCompleted} onChange={e => setCloseForm({ ...closeForm, finalInvoicingCompleted: e.target.checked })} />
                Final Invoicing Completed
              </label>
              <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer' }}>
                <input type="checkbox" checked={closeForm.handoverDocumentsDelivered} onChange={e => setCloseForm({ ...closeForm, handoverDocumentsDelivered: e.target.checked })} />
                Handover Pack Delivered
              </label>
              {!readiness.readyForCloseout && (
                <label style={{ display: 'flex', alignItems: 'center', gap: 6, cursor: 'pointer', color: 'var(--accent-amber)', fontWeight: 600 }}>
                  <input type="checkbox" checked={closeForm.overrideOpenItemsWithJustification} onChange={e => setCloseForm({ ...closeForm, overrideOpenItemsWithJustification: e.target.checked })} />
                  Override open closeout items (justification required in Punch List Notes)
                </label>
              )}
            </div>
            <div>
              <button type="submit" className="btn btn-primary" disabled={closing}>
                <Award size={14} /> {closing ? 'Executing Closeout…' : 'Execute Project Closeout & Handover'}
              </button>
            </div>
          </form>
        ) : null}
      </div>

      {/* Add Document SlideOver */}
      <SlideOver
        open={docDrawer}
        onClose={() => setDocDrawer(false)}
        title="Register Controlled Document"
        subtitle="Attach SOWs, engineering drawings, test certificates, or handover packs."
        width={480}
      >
        <form onSubmit={handleAddDoc} style={{ display: 'flex', flexDirection: 'column', gap: 13 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Category</label>
              <select className="form-select" value={docForm.category} onChange={e => setDocForm({ ...docForm, category: Number(e.target.value) })}>
                {Object.entries(DOC_CATEGORY_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Document Code</label>
              <input className="form-input" placeholder="e.g. DOC-SOW-001" value={docForm.documentCode} onChange={e => setDocForm({ ...docForm, documentCode: e.target.value })} />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Document Title *</label>
            <input className="form-input" required placeholder="e.g. Signed Commissioning & Handover Certificate" value={docForm.title} onChange={e => setDocForm({ ...docForm, title: e.target.value })} />
          </div>

          <div className="form-field">
            <label className="form-label">File Name *</label>
            <input className="form-input" required placeholder="e.g. handover-pack-v1.pdf" value={docForm.fileName} onChange={e => setDocForm({ ...docForm, fileName: e.target.value })} />
          </div>

          <div className="form-field">
            <label className="form-label">Storage / Reference Path <span style={{ fontSize: 11, color: 'var(--text-muted)' }}>(optional)</span></label>
            <input className="form-input" placeholder="/uploads/projects/..." value={docForm.filePath} onChange={e => setDocForm({ ...docForm, filePath: e.target.value })} />
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Work Package</label>
              <select className="form-select" value={docForm.workPackageId} onChange={e => setDocForm({ ...docForm, workPackageId: e.target.value })}>
                <option value="">Project-wide</option>
                {(dossier.workPackages || []).map((wp: any) => (
                  <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Supersedes Previous Version</label>
              <select className="form-select" value={docForm.supersedesDocumentId} onChange={e => setDocForm({ ...docForm, supersedesDocumentId: e.target.value })}>
                <option value="">New document (v1)</option>
                {docs.filter(d => d.approvalStatus !== 3).map(d => (
                  <option key={d.id} value={d.id}>{d.documentCode || `DOC-${d.id}`} v{d.versionNumber} — {d.title}</option>
                ))}
              </select>
            </div>
          </div>

          <div style={{ display: 'flex', gap: 10, marginTop: 8 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setDocDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={savingDoc}>
              {savingDoc ? 'Saving…' : 'Register Document'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}
