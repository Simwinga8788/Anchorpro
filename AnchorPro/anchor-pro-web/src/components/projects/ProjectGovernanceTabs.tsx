'use client';

import React, { useState, useRef } from 'react';
import { useRouter } from 'next/navigation';
import {
  ShoppingCart, Receipt, Plus, Trash2, CheckCircle2, XCircle, Send,
  ShieldAlert, FileText, Lock, Check, AlertTriangle, ArrowUpRight,
  GitBranch, History, Award, Upload, Download, X, Paperclip
} from 'lucide-react';
import { projectsApi, financeApi, uploadApi } from '@/lib/api';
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

function fmtBytes(bytes?: number): string {
  if (!bytes || bytes <= 0) return '';
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

function SubPillBar({
  items,
  active,
  onChange,
}: {
  items: { key: string; label: string; count?: number }[];
  active: string;
  onChange: (key: string) => void;
}) {
  return (
    <div style={{ display: 'inline-flex', gap: 4, padding: 3, background: 'var(--bg-subtle)', borderRadius: 8, border: '1px solid var(--border-subtle)' }}>
      {items.map(item => (
        <button
          key={item.key}
          type="button"
          onClick={() => onChange(item.key)}
          style={{
            padding: '6px 12px',
            borderRadius: 6,
            border: 'none',
            cursor: 'pointer',
            fontSize: 12.5,
            fontWeight: active === item.key ? 600 : 500,
            background: active === item.key ? '#ffffff' : 'transparent',
            color: active === item.key ? 'var(--text-primary)' : 'var(--text-secondary)',
            boxShadow: active === item.key ? '0 1px 2px rgba(15,23,42,0.08)' : 'none',
            display: 'inline-flex',
            alignItems: 'center',
            gap: 6,
          }}
        >
          {item.label}
          {typeof item.count === 'number' && (
            <span style={{ fontSize: 11, color: 'var(--text-muted)', fontWeight: 600 }}>({item.count})</span>
          )}
        </button>
      ))}
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// COSTS TAB: PURCHASE ORDERS & EXPENSES (WITH CLEAN SUB-SWITCH)
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectProcurementExpensesTab({ dossier, onRefresh, canEdit }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();
  const router = useRouter();

  const [sub, setSub] = useState<'po' | 'expenses'>('po');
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
      toast.success('Shared expense allocated.');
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
    if (!confirm('Remove this shared expense allocation?')) return;
    try {
      await projectsApi.deleteAllocation(allocationId);
      toast.success('Allocation removed.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const poLines: any[] = dossier.procurementLines || [];
  const expenses: any[] = dossier.expenses || [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <SubPillBar
          active={sub}
          onChange={k => setSub(k as any)}
          items={[
            { key: 'po', label: 'Purchase Orders', count: poLines.length },
            { key: 'expenses', label: 'Expenses & Splits', count: expenses.length },
          ]}
        />
        <div style={{ display: 'flex', gap: 8 }}>
          {sub === 'po' ? (
            <button type="button" className="btn btn-secondary btn-sm" onClick={() => router.push('/dashboard/procurement')}>
              Procurement <ArrowUpRight size={13} />
            </button>
          ) : (
            <>
              <button type="button" className="btn btn-secondary btn-sm" onClick={() => router.push('/dashboard/finance')}>
                Finance <ArrowUpRight size={13} />
              </button>
              {canEdit && (
                <button type="button" className="btn btn-primary btn-sm" onClick={openSplitModal}>
                  <Plus size={13} /> Split Expense
                </button>
              )}
            </>
          )}
        </div>
      </div>

      {sub === 'po' ? (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {poLines.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <ShoppingCart size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No Purchase Orders linked to this project yet.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>PO #</th>
                    <th>Supplier</th>
                    <th>Status</th>
                    <th>WP / Job</th>
                    <th>Item</th>
                    <th style={{ textAlign: 'right' }}>Received</th>
                    <th style={{ textAlign: 'right' }}>Committed</th>
                    <th style={{ textAlign: 'right' }}>Accrued</th>
                  </tr>
                </thead>
                <tbody>
                  {poLines.map((line, idx) => (
                    <tr key={`${line.purchaseOrderId}-${idx}`}>
                      <td className="mono" style={{ fontWeight: 600, color: 'var(--accent-blue)' }}>{line.poNumber}</td>
                      <td>{line.supplierName}</td>
                      <td><span className="badge badge-muted">{line.status}</span></td>
                      <td>
                        {line.workPackageCode && <span className="badge badge-blue" style={{ marginRight: 4 }}>{line.workPackageCode}</span>}
                        {line.jobNumber && <span className="mono" style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{line.jobNumber}</span>}
                      </td>
                      <td>{line.description}</td>
                      <td style={{ textAlign: 'right' }} className="mono">{line.quantityReceived}/{line.quantityOrdered}</td>
                      <td style={{ textAlign: 'right', fontWeight: 600, color: line.committedAmount > 0 ? 'var(--accent-amber)' : 'var(--text-muted)' }}>
                        {formatMoney(line.committedAmount, 2)}
                      </td>
                      <td style={{ textAlign: 'right', fontWeight: 600 }}>
                        {formatMoney(line.accruedAmount, 2)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </ResponsiveTable>
          )}
        </div>
      ) : (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {expenses.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <Receipt size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No expenses attributed to this project yet.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Date</th>
                    <th>Type</th>
                    <th>Category</th>
                    <th>Description</th>
                    <th>WP / Job</th>
                    <th style={{ textAlign: 'right' }}>Amount</th>
                    <th></th>
                  </tr>
                </thead>
                <tbody>
                  {expenses.map((exp, idx) => (
                    <tr key={`${exp.expenseId}-${exp.allocationId ?? idx}`}>
                      <td style={{ whiteSpace: 'nowrap' }}>{fmtDate(exp.expenseDate)}</td>
                      <td>
                        <span className={`badge ${exp.attributionType === 'SplitAllocation' ? 'badge-violet' : exp.attributionType === 'JobLinked' ? 'badge-blue' : 'badge-green'}`}>
                          {exp.attributionType === 'SplitAllocation' ? `Split ${exp.allocationPercent}%` : exp.attributionType}
                        </span>
                      </td>
                      <td>{exp.category}</td>
                      <td>{exp.description}</td>
                      <td>
                        {exp.workPackageCode && <span className="badge badge-muted" style={{ marginRight: 4 }}>{exp.workPackageCode}</span>}
                        {exp.jobNumber && <span className="mono" style={{ fontSize: 11.5 }}>{exp.jobNumber}</span>}
                      </td>
                      <td style={{ textAlign: 'right', fontWeight: 700 }}>{formatMoney(exp.attributedAmount, 2)}</td>
                      <td style={{ textAlign: 'right' }}>
                        {canEdit && exp.allocationId && (
                          <button type="button" className="btn btn-ghost btn-sm" style={{ color: 'var(--accent-rose)' }} onClick={() => handleDeleteAllocation(exp.allocationId)}>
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
      )}

      <SlideOver open={allocOpen} onClose={() => setAllocOpen(false)} title="Split Shared Expense" width={460}>
        <form onSubmit={handleSaveAllocation} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-field">
            <label className="form-label">Shared Finance Expense *</label>
            <select
              className="form-select"
              required
              value={allocForm.expenseId}
              onChange={e => {
                const exp = unassignedExpenses.find(x => String(x.id) === e.target.value);
                setAllocForm({ ...allocForm, expenseId: e.target.value, allocatedAmount: exp ? String(exp.amount) : '', allocationPercent: '100' });
              }}
            >
              <option value="">{loadingExp ? 'Loading…' : 'Select expense…'}</option>
              {unassignedExpenses.map(e => (
                <option key={e.id} value={e.id}>{fmtDate(e.expenseDate)} · {e.description} ({formatMoney(e.amount, 2)})</option>
              ))}
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Work Package</label>
            <select className="form-select" value={allocForm.workPackageId} onChange={e => setAllocForm({ ...allocForm, workPackageId: e.target.value })}>
              <option value="">Project-level</option>
              {(dossier.workPackages || []).map((wp: any) => (
                <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>
              ))}
            </select>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Amount *</label>
              <input
                type="number" step="0.01" min="0.01" max={selectedExpense?.amount || undefined} required className="form-input"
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
                type="number" step="0.01" min="0.01" max="100" className="form-input"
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
            <label className="form-label">Notes</label>
            <input className="form-input" value={allocForm.notes} onChange={e => setAllocForm({ ...allocForm, notes: e.target.value })} placeholder="Allocation basis" />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setAllocOpen(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Allocate'}</button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// GOVERNANCE TAB: CHANGE REQUESTS, BASELINES, RISKS/ISSUES & HOLD LOG
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectGovernanceHubTab({ dossier, users, onRefresh, canEdit, canApproveCr }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();

  const [sub, setSub] = useState<'changes' | 'baselines' | 'raid' | 'holds'>('changes');
  const [crDrawer, setCrDrawer] = useState(false);
  const [raidDrawer, setRaidDrawer] = useState(false);
  const [saving, setSaving] = useState(false);

  const [crForm, setCrForm] = useState({
    title: '', workPackageId: '', changeType: 3, description: '',
    labourBudgetDelta: '0', materialsBudgetDelta: '0', subcontractingBudgetDelta: '0',
    expensesBudgetDelta: '0', scheduleImpactDays: '0', revenueImpact: '0',
    clientReference: '', createsNewBaseline: true,
  });

  const [raidForm, setRaidForm] = useState({
    recordType: 0, title: '', workPackageId: '', probability: 2, impact: 2,
    ownerId: '', dueDate: '', costExposureEstimate: '', scheduleExposureDays: '',
    mitigationPlan: '', description: '',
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
      toast.success('Change Request created.');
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
      toast.success('Submitted for approval.');
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const handleApproveCr = async (id: number) => {
    const notes = prompt('Approval notes (optional):');
    if (notes === null) return;
    try {
      await projectsApi.approveChangeRequest(id, { notes: notes.trim() || undefined });
      toast.success('Change Request approved.');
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
      toast.success('Record logged.');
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
        workPackageId: r.workPackageId, code: r.code, recordType: r.recordType,
        title: r.title, description: r.description, probability: r.probability,
        impact: r.impact, mitigationPlan: r.mitigationPlan, ownerId: r.ownerId,
        dueDate: r.dueDate, status: newStatus,
        costExposureEstimate: r.costExposureEstimate, scheduleExposureDays: r.scheduleExposureDays,
      });
      toast.success(`${r.code} updated.`);
      await onRefresh();
    } catch (err: any) {
      toast.error(parseProjectApiError(err));
    }
  };

  const crs: any[] = dossier.changeRequests || [];
  const baselines: any[] = dossier.baselines || [];
  const risks: any[] = dossier.risksAndIssues || [];
  const holds: any[] = dossier.holdEvents || [];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <SubPillBar
          active={sub}
          onChange={k => setSub(k as any)}
          items={[
            { key: 'changes',   label: 'Change Requests', count: crs.length },
            { key: 'baselines', label: 'Baselines',       count: baselines.length },
            { key: 'raid',      label: 'Risks & Issues',  count: risks.length },
            { key: 'holds',     label: 'Hold Log',        count: holds.length },
          ]}
        />
        {sub === 'changes' && canEdit && (
          <button type="button" className="btn btn-primary btn-sm" onClick={() => setCrDrawer(true)}>
            <Plus size={13} /> New Change Request
          </button>
        )}
        {sub === 'raid' && canEdit && (
          <button type="button" className="btn btn-primary btn-sm" onClick={() => setRaidDrawer(true)}>
            <Plus size={13} /> Log Risk / Issue
          </button>
        )}
      </div>

      {sub === 'changes' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {crs.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <GitBranch size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No Change Requests yet.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>CR #</th>
                    <th>Title</th>
                    <th style={{ textAlign: 'right' }}>Cost</th>
                    <th style={{ textAlign: 'right' }}>Revenue</th>
                    <th style={{ textAlign: 'center' }}>Days</th>
                    <th>Status</th>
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
                            {cr.workPackageCode || 'Project-wide'}{cr.clientReference ? ` · ${cr.clientReference}` : ''}
                          </div>
                        </td>
                        <td style={{ textAlign: 'right', fontWeight: 600 }}>{cr.totalCostImpact >= 0 ? '+' : ''}{formatMoney(cr.totalCostImpact, 0)}</td>
                        <td style={{ textAlign: 'right', fontWeight: 600, color: 'var(--accent-emerald)' }}>{cr.revenueImpact >= 0 ? '+' : ''}{formatMoney(cr.revenueImpact, 0)}</td>
                        <td style={{ textAlign: 'center' }} className="mono">{cr.scheduleImpactDays >= 0 ? `+${cr.scheduleImpactDays}d` : `${cr.scheduleImpactDays}d`}</td>
                        <td><span className={`badge ${st.badge}`}>{st.label}</span></td>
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
      )}

      {sub === 'baselines' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {baselines.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <Lock size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              Not baselined yet. Freeze Baseline 0 from the header once your WBS is ready.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Baseline</th>
                    <th>Name</th>
                    <th style={{ textAlign: 'right' }}>Budget</th>
                    <th style={{ textAlign: 'right' }}>Hours</th>
                    <th>Schedule</th>
                    <th>Approved</th>
                  </tr>
                </thead>
                <tbody>
                  {baselines.map(b => (
                    <tr key={b.id}>
                      <td><span className={`badge ${b.baselineNumber === 0 ? 'badge-green' : 'badge-blue'}`}>BL-{b.baselineNumber}</span></td>
                      <td>
                        <div style={{ fontWeight: 600 }}>{b.name}</div>
                        {b.changeNumber && <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>Via {b.changeNumber}</div>}
                      </td>
                      <td style={{ textAlign: 'right', fontWeight: 700 }}>{formatMoney(b.totalBudget, 0)}</td>
                      <td style={{ textAlign: 'right' }} className="mono">{Number(b.totalPlannedHours || 0).toFixed(0)}h</td>
                      <td>{fmtDate(b.plannedStartDate)} – {fmtDate(b.plannedEndDate)}</td>
                      <td style={{ fontSize: 12, color: 'var(--text-muted)' }}>{b.approvedByName} · {fmtDate(b.approvedAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </ResponsiveTable>
          )}
        </div>
      )}

      {sub === 'raid' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {risks.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <ShieldAlert size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No risks or issues logged.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Type</th>
                    <th>Title</th>
                    <th style={{ textAlign: 'center' }}>Score</th>
                    <th style={{ textAlign: 'right' }}>Exposure</th>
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
                          {r.mitigationPlan && <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{r.mitigationPlan}</div>}
                        </td>
                        <td style={{ textAlign: 'center' }}>
                          <span className="mono" style={{ fontWeight: 700, color: sevColor }}>{r.severityScore}</span>
                          <span style={{ fontSize: 11, color: 'var(--text-muted)', marginLeft: 4 }}>({RISK_IMPACT_META[r.impact]})</span>
                        </td>
                        <td style={{ textAlign: 'right', fontSize: 12 }}>
                          {r.costExposureEstimate ? formatMoney(r.costExposureEstimate, 0) : '—'}
                          {r.scheduleExposureDays ? ` · ${r.scheduleExposureDays}d` : ''}
                        </td>
                        <td>
                          {canEdit ? (
                            <select className="search-input" style={{ fontSize: 11.5, padding: '4px 8px' }} value={r.status} onChange={e => handleRaidStatusChange(r, Number(e.target.value))}>
                              {Object.entries(RISK_STATUS_META).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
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
      )}

      {sub === 'holds' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {holds.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <History size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No hold events recorded.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Initiated By</th>
                    <th>Reason</th>
                    <th>Held</th>
                    <th>Resumed</th>
                    <th style={{ textAlign: 'center' }}>Days</th>
                    <th style={{ textAlign: 'center' }}>Shift</th>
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
                      <td style={{ fontSize: 12 }}>{h.resumedAt ? `${fmtDate(h.resumedAt)} · ${h.resumedByName}` : <span className="badge badge-amber">Active</span>}</td>
                      <td style={{ textAlign: 'center' }} className="mono">{h.durationDays}d</td>
                      <td style={{ textAlign: 'center' }} className="mono">+{h.scheduleShiftDaysApplied}d</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </ResponsiveTable>
          )}
        </div>
      )}

      {/* CR SlideOver */}
      <SlideOver open={crDrawer} onClose={() => setCrDrawer(false)} title="New Change Request" width={500}>
        <form onSubmit={handleCreateCr} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-field">
            <label className="form-label">Title *</label>
            <input className="form-input" required value={crForm.title} onChange={e => setCrForm({ ...crForm, title: e.target.value })} placeholder="Variation description" />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Type</label>
              <select className="form-select" value={crForm.changeType} onChange={e => setCrForm({ ...crForm, changeType: Number(e.target.value) })}>
                {Object.entries(CR_TYPE_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Work Package</label>
              <select className="form-select" value={crForm.workPackageId} onChange={e => setCrForm({ ...crForm, workPackageId: e.target.value })}>
                <option value="">Project-wide</option>
                {(dossier.workPackages || []).map((wp: any) => <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Labour Delta</label>
              <input type="number" step="0.01" className="form-input" value={crForm.labourBudgetDelta} onChange={e => setCrForm({ ...crForm, labourBudgetDelta: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Materials Delta</label>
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
              <label className="form-label">Revenue Impact</label>
              <input type="number" step="0.01" className="form-input" value={crForm.revenueImpact} onChange={e => setCrForm({ ...crForm, revenueImpact: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Schedule Days</label>
              <input type="number" className="form-input" value={crForm.scheduleImpactDays} onChange={e => setCrForm({ ...crForm, scheduleImpactDays: e.target.value })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Client Reference</label>
            <input className="form-input" value={crForm.clientReference} onChange={e => setCrForm({ ...crForm, clientReference: e.target.value })} placeholder="Optional PO / VO reference" />
          </div>
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13, cursor: 'pointer' }}>
            <input type="checkbox" checked={crForm.createsNewBaseline} onChange={e => setCrForm({ ...crForm, createsNewBaseline: e.target.checked })} />
            <span>Snapshot new Baseline on approval</span>
          </label>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setCrDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Create'}</button>
          </div>
        </form>
      </SlideOver>

      {/* RAID SlideOver */}
      <SlideOver open={raidDrawer} onClose={() => setRaidDrawer(false)} title="Log Risk or Issue" width={480}>
        <form onSubmit={handleSaveRaid} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Type</label>
              <select className="form-select" value={raidForm.recordType} onChange={e => setRaidForm({ ...raidForm, recordType: Number(e.target.value) })}>
                <option value={0}>Risk</option>
                <option value={1}>Issue</option>
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Work Package</label>
              <select className="form-select" value={raidForm.workPackageId} onChange={e => setRaidForm({ ...raidForm, workPackageId: e.target.value })}>
                <option value="">Project-wide</option>
                {(dossier.workPackages || []).map((wp: any) => <option key={wp.id} value={wp.id}>{wp.code} — {wp.name}</option>)}
              </select>
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Title *</label>
            <input className="form-input" required value={raidForm.title} onChange={e => setRaidForm({ ...raidForm, title: e.target.value })} />
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Probability</label>
              <select className="form-select" value={raidForm.probability} onChange={e => setRaidForm({ ...raidForm, probability: Number(e.target.value) })}>
                {Object.entries(RISK_PROB_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Impact</label>
              <select className="form-select" value={raidForm.impact} onChange={e => setRaidForm({ ...raidForm, impact: Number(e.target.value) })}>
                {Object.entries(RISK_IMPACT_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Cost Exposure</label>
              <input type="number" step="0.01" className="form-input" value={raidForm.costExposureEstimate} onChange={e => setRaidForm({ ...raidForm, costExposureEstimate: e.target.value })} />
            </div>
            <div className="form-field">
              <label className="form-label">Schedule Days</label>
              <input type="number" className="form-input" value={raidForm.scheduleExposureDays} onChange={e => setRaidForm({ ...raidForm, scheduleExposureDays: e.target.value })} />
            </div>
          </div>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Owner</label>
              <select className="form-select" value={raidForm.ownerId} onChange={e => setRaidForm({ ...raidForm, ownerId: e.target.value })}>
                <option value="">Unassigned</option>
                {users.map(u => <option key={u.id} value={u.id}>{[u.firstName, u.lastName].filter(Boolean).join(' ') || u.email}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Due Date</label>
              <input type="date" className="form-input" value={raidForm.dueDate} onChange={e => setRaidForm({ ...raidForm, dueDate: e.target.value })} />
            </div>
          </div>
          <div className="form-field">
            <label className="form-label">Mitigation Plan</label>
            <textarea className="form-textarea" rows={2} value={raidForm.mitigationPlan} onChange={e => setRaidForm({ ...raidForm, mitigationPlan: e.target.value })} />
          </div>
          <div style={{ display: 'flex', gap: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setRaidDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={saving}>{saving ? 'Saving…' : 'Log Record'}</button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// DOCUMENTS & CLOSEOUT TAB (REAL SYSTEM FILE UPLOAD + DOWNLOAD + CLEAN CLOSEOUT)
// ═══════════════════════════════════════════════════════════════════════════════
export function ProjectDocumentsCloseoutTab({ dossier, onRefresh, canEdit, canCloseout }: GovernanceTabProps) {
  const { formatMoney } = useDictionary();
  const toast = useToast();
  const fileInputRef = useRef<HTMLInputElement>(null);

  const [sub, setSub] = useState<'docs' | 'closeout'>('docs');
  const [docDrawer, setDocDrawer] = useState(false);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [dragActive, setDragActive] = useState(false);
  const [savingDoc, setSavingDoc] = useState(false);
  const [docForm, setDocForm] = useState({
    category: 0,
    documentCode: '',
    title: '',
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

  const handlePickFile = (file: File | null) => {
    if (!file) return;
    if (file.size > 25 * 1024 * 1024) {
      toast.error('File exceeds the 25 MB limit.');
      return;
    }
    setSelectedFile(file);
    if (!docForm.title.trim()) {
      const base = file.name.replace(/\.[^/.]+$/, '').replace(/[_-]+/g, ' ');
      setDocForm(prev => ({ ...prev, title: base }));
    }
  };

  const handleAddDoc = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedFile) {
      toast.error('Please choose a file from your computer.');
      return;
    }
    if (!docForm.title.trim()) {
      toast.error('Please enter a document title.');
      return;
    }
    setSavingDoc(true);
    try {
      const uploaded = await uploadApi.upload(selectedFile, `projects/${dossier.id}`);
      await projectsApi.createDocument(dossier.id, {
        category: Number(docForm.category),
        documentCode: docForm.documentCode.trim() || null,
        title: docForm.title.trim(),
        fileName: uploaded.fileName || selectedFile.name,
        filePath: uploaded.filePath,
        contentType: uploaded.contentType || selectedFile.type || 'application/octet-stream',
        fileSizeBytes: uploaded.fileSizeBytes ?? selectedFile.size,
        workPackageId: docForm.workPackageId ? Number(docForm.workPackageId) : null,
        supersedesDocumentId: docForm.supersedesDocumentId ? Number(docForm.supersedesDocumentId) : null,
      });
      toast.success('Document uploaded.');
      setDocDrawer(false);
      setSelectedFile(null);
      setDocForm({ category: 0, documentCode: '', title: '', workPackageId: '', supersedesDocumentId: '' });
      if (fileInputRef.current) fileInputRef.current.value = '';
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
    if (!confirm('Execute formal Project Closeout & Handover?')) return;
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
      toast.success('Project closed.');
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
    { label: 'Work Packages Closed',    ok: (readiness.openWorkPackagesCount ?? 0) === 0, detail: `${readiness.openWorkPackagesCount ?? 0} open` },
    { label: 'Job Cards Closed',        ok: (readiness.openJobCardsCount ?? 0) === 0,     detail: `${readiness.openJobCardsCount ?? 0} open` },
    { label: 'Commitments Reconciled',  ok: (readiness.openCommittedAmount ?? 0) === 0,   detail: formatMoney(readiness.openCommittedAmount ?? 0, 0) },
    { label: 'Critical Issues Cleared', ok: (readiness.openCriticalIssuesCount ?? 0) === 0, detail: `${readiness.openCriticalIssuesCount ?? 0} open` },
    { label: 'Receivables Cleared',     ok: (readiness.outstandingReceivables ?? 0) === 0,  detail: formatMoney(readiness.outstandingReceivables ?? 0, 0) },
    { label: 'Handover Docs Approved',  ok: (readiness.approvedHandoverDocsCount ?? 0) > 0, detail: `${readiness.approvedHandoverDocsCount ?? 0} approved` },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <SubPillBar
          active={sub}
          onChange={k => setSub(k as any)}
          items={[
            { key: 'docs',     label: 'Documents', count: docs.length },
            { key: 'closeout', label: closeout ? 'Closed & Handed Over' : 'Closeout Checklist' },
          ]}
        />
        {sub === 'docs' && canEdit && (
          <button type="button" className="btn btn-primary btn-sm" onClick={() => setDocDrawer(true)}>
            <Upload size={13} /> Upload Document
          </button>
        )}
      </div>

      {sub === 'docs' ? (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          {docs.length === 0 ? (
            <div style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              <FileText size={22} style={{ margin: '0 auto 8px', opacity: 0.45 }} />
              No project documents uploaded yet.
            </div>
          ) : (
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Category</th>
                    <th>Document</th>
                    <th style={{ textAlign: 'center' }}>Ver</th>
                    <th>Status</th>
                    <th style={{ textAlign: 'right' }}>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {docs.map(d => {
                    const st = DOC_APPROVAL_META[d.approvalStatus] ?? DOC_APPROVAL_META[0];
                    const canDownload = d.filePath && d.filePath.startsWith('/uploads/');
                    return (
                      <tr key={d.id}>
                        <td className="mono" style={{ fontWeight: 600 }}>{d.documentCode || `DOC-${d.id}`}</td>
                        <td><span className="badge badge-muted">{DOC_CATEGORY_META[d.category] ?? 'Other'}</span></td>
                        <td>
                          <div style={{ fontWeight: 600 }}>{d.title}</div>
                          <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                            {d.fileName}{d.fileSizeBytes > 0 ? ` · ${fmtBytes(d.fileSizeBytes)}` : ''}
                          </div>
                        </td>
                        <td style={{ textAlign: 'center' }} className="mono">v{d.versionNumber}</td>
                        <td><span className={`badge ${st.badge}`}>{st.label}</span></td>
                        <td style={{ textAlign: 'right', whiteSpace: 'nowrap' }}>
                          <div style={{ display: 'inline-flex', gap: 6 }}>
                            {canDownload && (
                              <a
                                href={d.filePath}
                                target="_blank"
                                rel="noopener noreferrer"
                                className="btn btn-secondary btn-sm"
                                style={{ textDecoration: 'none' }}
                              >
                                <Download size={12} /> Open
                              </a>
                            )}
                            {canEdit && d.approvalStatus !== 2 && d.approvalStatus !== 3 && (
                              <button type="button" className="btn btn-secondary btn-sm" onClick={() => handleApproveDoc(d.id)}>
                                <Check size={12} /> Approve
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
      ) : (
        <div className="card-elevated" style={{ padding: 20 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
            <h3 style={{ fontSize: 15, fontWeight: 700, margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
              <Award size={16} color="var(--accent-emerald)" /> Closeout Readiness
            </h3>
            <span className={`badge ${closeout || readiness.readyForCloseout ? 'badge-green' : 'badge-amber'}`}>
              {closeout ? `Closed ${fmtDate(closeout.closedAt)}` : readiness.readyForCloseout ? 'Ready' : `${(readiness.blockingItems || []).length} Blocking`}
            </span>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 10, marginBottom: 18 }}>
            {gates.map(g => (
              <div key={g.label} style={{
                padding: '10px 12px', borderRadius: 8,
                border: `1px solid ${g.ok ? 'rgba(16,185,129,0.3)' : 'rgba(245,158,11,0.35)'}`,
                background: g.ok ? 'rgba(16,185,129,0.05)' : 'rgba(245,158,11,0.05)',
                display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8,
              }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 7 }}>
                  {g.ok ? <CheckCircle2 size={14} color="var(--accent-emerald)" /> : <AlertTriangle size={14} color="var(--accent-amber)" />}
                  <span style={{ fontSize: 12.5, fontWeight: 600 }}>{g.label}</span>
                </div>
                <span style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{g.detail}</span>
              </div>
            ))}
          </div>

          {closeout ? (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: 14, paddingTop: 14, borderTop: '1px solid var(--border-subtle)', fontSize: 13 }}>
              <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Client Sign-Off</span><strong>{closeout.clientSignOffName || '—'}</strong> ({fmtDate(closeout.clientSignOffDate)})</div>
              <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Warranty</span><strong>{fmtDate(closeout.warrantyStartDate)} – {fmtDate(closeout.warrantyEndDate)}</strong></div>
              <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Punch List</span>{closeout.punchListNotes || 'None'}</div>
              <div><span style={{ color: 'var(--text-muted)', fontSize: 11.5, display: 'block' }}>Lessons Learned</span>{closeout.lessonsLearned || '—'}</div>
            </div>
          ) : canCloseout ? (
            <form onSubmit={handleCloseout} style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 16, display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-row">
                <div className="form-field">
                  <label className="form-label">Client Sign-Off Name *</label>
                  <input className="form-input" required value={closeForm.clientSignOffName} onChange={e => setCloseForm({ ...closeForm, clientSignOffName: e.target.value })} placeholder="Client representative" />
                </div>
                <div className="form-field">
                  <label className="form-label">Sign-Off Date</label>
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
                  <label className="form-label">Punch List Notes</label>
                  <textarea className="form-textarea" rows={2} value={closeForm.punchListNotes} onChange={e => setCloseForm({ ...closeForm, punchListNotes: e.target.value })} />
                </div>
                <div className="form-field">
                  <label className="form-label">Lessons Learned</label>
                  <textarea className="form-textarea" rows={2} value={closeForm.lessonsLearned} onChange={e => setCloseForm({ ...closeForm, lessonsLearned: e.target.value })} />
                </div>
              </div>
              {!readiness.readyForCloseout && (
                <label style={{ display: 'flex', alignItems: 'center', gap: 6, fontSize: 12.5, cursor: 'pointer', color: 'var(--accent-amber)', fontWeight: 600 }}>
                  <input type="checkbox" checked={closeForm.overrideOpenItemsWithJustification} onChange={e => setCloseForm({ ...closeForm, overrideOpenItemsWithJustification: e.target.checked })} />
                  Override open items (requires justification in Punch List Notes)
                </label>
              )}
              <div>
                <button type="submit" className="btn btn-primary" disabled={closing}>
                  <Award size={14} /> {closing ? 'Closing…' : 'Execute Closeout'}
                </button>
              </div>
            </form>
          ) : null}
        </div>
      )}

      {/* Upload Document SlideOver — Real System File Picker */}
      <SlideOver
        open={docDrawer}
        onClose={() => setDocDrawer(false)}
        title="Upload Project Document"
        subtitle="PDF, Word, Excel, PowerPoint, images, CAD, or ZIP up to 25 MB."
        width={480}
      >
        <form onSubmit={handleAddDoc} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {/* File Dropzone / Picker */}
          <div className="form-field">
            <label className="form-label">File *</label>
            <input
              ref={fileInputRef}
              type="file"
              accept=".pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.png,.jpg,.jpeg,.webp,.csv,.txt,.zip,.dwg,.dxf"
              style={{ display: 'none' }}
              onChange={e => handlePickFile(e.target.files?.[0] || null)}
            />
            {selectedFile ? (
              <div style={{
                display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10,
                padding: '12px 14px', borderRadius: 8,
                border: '1px solid var(--accent-blue)', background: 'rgba(37,99,235,0.05)',
              }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10, minWidth: 0 }}>
                  <Paperclip size={16} color="var(--accent-blue)" style={{ flexShrink: 0 }} />
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontSize: 13, fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                      {selectedFile.name}
                    </div>
                    <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{fmtBytes(selectedFile.size)}</div>
                  </div>
                </div>
                <button
                  type="button"
                  className="btn btn-ghost btn-sm"
                  onClick={() => {
                    setSelectedFile(null);
                    if (fileInputRef.current) fileInputRef.current.value = '';
                  }}
                >
                  <X size={14} />
                </button>
              </div>
            ) : (
              <div
                onClick={() => fileInputRef.current?.click()}
                onDragOver={e => { e.preventDefault(); setDragActive(true); }}
                onDragLeave={() => setDragActive(false)}
                onDrop={e => {
                  e.preventDefault();
                  setDragActive(false);
                  handlePickFile(e.dataTransfer.files?.[0] || null);
                }}
                style={{
                  border: `1.5px dashed ${dragActive ? 'var(--accent-blue)' : 'var(--border-default)'}`,
                  background: dragActive ? 'rgba(37,99,235,0.05)' : 'var(--bg-subtle)',
                  borderRadius: 10,
                  padding: '22px 16px',
                  textAlign: 'center',
                  cursor: 'pointer',
                  transition: 'all 0.15s',
                }}
              >
                <Upload size={22} color="var(--accent-blue)" style={{ margin: '0 auto 6px' }} />
                <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)' }}>
                  Click to choose file or drag &amp; drop
                </div>
                <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2 }}>
                  Max 25 MB · Stored securely with version tracking
                </div>
              </div>
            )}
          </div>

          <div className="form-field">
            <label className="form-label">Document Title *</label>
            <input
              className="form-input"
              required
              placeholder="e.g. Commissioning Certificate"
              value={docForm.title}
              onChange={e => setDocForm({ ...docForm, title: e.target.value })}
            />
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Category</label>
              <select className="form-select" value={docForm.category} onChange={e => setDocForm({ ...docForm, category: Number(e.target.value) })}>
                {Object.entries(DOC_CATEGORY_META).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Document Code</label>
              <input className="form-input" placeholder="Auto if blank" value={docForm.documentCode} onChange={e => setDocForm({ ...docForm, documentCode: e.target.value })} />
            </div>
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
              <label className="form-label">Replaces Version</label>
              <select className="form-select" value={docForm.supersedesDocumentId} onChange={e => setDocForm({ ...docForm, supersedesDocumentId: e.target.value })}>
                <option value="">New document (v1)</option>
                {docs.filter(d => d.approvalStatus !== 3).map(d => (
                  <option key={d.id} value={d.id}>{d.documentCode || `DOC-${d.id}`} v{d.versionNumber} — {d.title}</option>
                ))}
              </select>
            </div>
          </div>

          <div style={{ display: 'flex', gap: 10, marginTop: 6 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setDocDrawer(false)}>Cancel</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }} disabled={savingDoc || !selectedFile}>
              {savingDoc ? 'Uploading…' : 'Upload Document'}
            </button>
          </div>
        </form>
      </SlideOver>
    </div>
  );
}
