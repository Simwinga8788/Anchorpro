'use client';

import React, { useState, useEffect } from 'react';
import Link from 'next/link';
import {
  TrendingUp, DollarSign, FileText, CreditCard, Plus, X, CheckCircle,
  RotateCcw, Send, History, Printer, AlertTriangle, Search, FileMinus, Receipt
} from 'lucide-react';
import { commercialApi, customersApi, financialApi } from '@/lib/api';
import { parseApiError } from '@/lib/equipmentMeta';
import { useAuth } from '@/lib/AuthContext';
import { useDictionary } from '@/lib/DictionaryContext';
import { useToast } from '@/components/ui/ToastProvider';
import ResponsiveTable from '@/components/ResponsiveTable';

export const EXTENDED_QUOTE_STATUS: Record<number, { label: string; badge: string }> = {
  0: { label: 'Draft',                   badge: 'badge-muted' },
  1: { label: 'Issued / Sent',           badge: 'badge-blue' },
  2: { label: 'Accepted',                badge: 'badge-green' },
  3: { label: 'Rejected',                badge: 'badge-rose' },
  4: { label: 'Pending Approval',        badge: 'badge-amber' },
  5: { label: 'Expired',                 badge: 'badge-muted' },
  6: { label: 'Revised',                 badge: 'badge-blue' },
};

export const INVOICE_TYPE_MAP: Record<number, { label: string; badge: string }> = {
  0: { label: 'Standard', badge: 'badge-muted' },
  1: { label: 'Deposit',  badge: 'badge-blue' },
  2: { label: 'Progress', badge: 'badge-amber' },
  3: { label: 'Final',    badge: 'badge-green' },
};

const LINE_CATEGORIES = [
  { value: 0, label: 'Labour' },
  { value: 1, label: 'Spare Parts' },
  { value: 2, label: 'Consumables' },
  { value: 3, label: 'Outsourced Service' },
  { value: 4, label: 'Machining' },
  { value: 5, label: 'Other' },
];

// ═══════════════════════════════════════════════════════════════════════════════
// 1. JOB COSTING & ACCRUAL VS CASH RECONCILIATION TAB
// ═══════════════════════════════════════════════════════════════════════════════

export function JobCostingReconciliationTab() {
  const { currency } = useDictionary();
  const [data, setData] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [days, setDays] = useState(90);
  const [search, setSearch] = useState('');

  const fmt = (n?: number | null) =>
    `${currency} ${(n ?? 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

  const load = async (periodDays: number) => {
    setLoading(true);
    try {
      const to = new Date();
      const from = new Date();
      from.setDate(from.getDate() - periodDays);
      const res = await commercialApi.getFinancialReconciliation(from.toISOString(), to.toISOString());
      setData(res);
    } catch (err) {
      console.error('Failed to load financial reconciliation', err);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(days); }, [days]);

  const rows = (data?.jobProfitability || []).filter((r: any) =>
    !search.trim() ||
    r.jobNumber?.toLowerCase().includes(search.toLowerCase()) ||
    r.equipmentName?.toLowerCase().includes(search.toLowerCase()) ||
    r.customerName?.toLowerCase().includes(search.toLowerCase())
  );

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Header Controls */}
      <div className="card" style={{ padding: '14px 18px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h3 style={{ fontSize: 15, fontWeight: 700, color: 'var(--text-primary)', margin: 0 }}>
            Accrual Revenue, Cash Collections &amp; Workshop Job Costing
          </h3>
          <p style={{ fontSize: 12, color: 'var(--text-muted)', margin: '2px 0 0' }}>
            Separates invoiced accrual revenue, actual cash received, and estimated vs. actual workshop job costs.
          </p>
        </div>
        <div style={{ display: 'flex', gap: 6 }}>
          {[30, 90, 180, 365].map(d => (
            <button key={d} className={`btn btn-sm ${days === d ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setDays(d)}>
              {d}d
            </button>
          ))}
        </div>
      </div>

      {loading ? (
        <div className="card" style={{ padding: 48, textAlign: 'center', color: 'var(--text-secondary)' }}>
          Loading financial reconciliation...
        </div>
      ) : data && (
        <>
          {/* Distinct Financial Pillars — Revenue vs Cash vs Margin */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 14 }}>
            <div className="stat-card">
              <div className="stat-label">Net Invoiced Revenue (Accrual)</div>
              <div className="stat-value" style={{ fontSize: 19, color: 'var(--accent-blue)', fontVariantNumeric: 'tabular-nums', marginTop: 6 }}>
                {fmt(data.netAccrualRevenue)}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 4 }}>
                Gross {fmt(data.grossInvoicedRevenue)} · Credits {fmt(data.creditNotesIssued)}
              </div>
            </div>

            <div className="stat-card">
              <div className="stat-label">Cash Collected (Receipts)</div>
              <div className="stat-value" style={{ fontSize: 19, color: 'var(--accent-emerald)', fontVariantNumeric: 'tabular-nums', marginTop: 6 }}>
                {fmt(data.cashCollectedInPeriod)}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 4 }}>
                Net Cash Flow: <strong style={{ color: data.netCashFlowInPeriod >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' }}>{fmt(data.netCashFlowInPeriod)}</strong>
              </div>
            </div>

            <div className="stat-card">
              <div className="stat-label">Outstanding Receivables</div>
              <div className="stat-value" style={{ fontSize: 19, color: 'var(--accent-amber)', fontVariantNumeric: 'tabular-nums', marginTop: 6 }}>
                {fmt(data.outstandingReceivables)}
              </div>
              <div style={{ fontSize: 11, color: data.overdueReceivables > 0 ? 'var(--accent-rose)' : 'var(--text-muted)', marginTop: 4 }}>
                Overdue: {fmt(data.overdueReceivables)}
              </div>
            </div>

            <div className="stat-card">
              <div className="stat-label">Workshop Gross Contribution</div>
              <div className="stat-value" style={{ fontSize: 19, color: data.totalWorkshopGrossContribution >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)', fontVariantNumeric: 'tabular-nums', marginTop: 6 }}>
                {fmt(data.totalWorkshopGrossContribution)}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 4 }}>
                Actual Costs {fmt(data.totalActualJobCosts)} · Margin {data.workshopGrossMarginPercent}%
              </div>
            </div>
          </div>

          {/* Job Costing & Profitability Table */}
          <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ padding: '14px 16px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
              <div>
                <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Job Costing &amp; Profitability Register ({rows.length})</div>
                <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>Estimated vs. Actual Cost (Labour + Parts + Direct PO + Subcontract + Linked Expenses) vs. Commercial Value</div>
              </div>
              <div style={{ position: 'relative', width: 240 }}>
                <Search size={13} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
                <input className="search-input" style={{ width: '100%', paddingLeft: 30 }} placeholder="Search job, equipment, customer..." value={search} onChange={e => setSearch(e.target.value)} />
              </div>
            </div>

            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Job #</th>
                    <th>Equipment &amp; Customer</th>
                    <th style={{ textAlign: 'right' }}>Quoted</th>
                    <th style={{ textAlign: 'right' }}>Net Invoiced</th>
                    <th style={{ textAlign: 'right' }}>Est. Cost</th>
                    <th style={{ textAlign: 'right' }}>Actual Cost</th>
                    <th style={{ textAlign: 'right' }}>Variance</th>
                    <th style={{ textAlign: 'right' }}>Gross Contrib.</th>
                    <th style={{ textAlign: 'right' }}>Margin</th>
                  </tr>
                </thead>
                <tbody>
                  {rows.length === 0 ? (
                    <tr><td colSpan={9} style={{ textAlign: 'center', padding: 36, color: 'var(--text-muted)' }}>No workshop jobs in this period.</td></tr>
                  ) : rows.map((r: any) => (
                    <tr key={r.jobCardId}>
                      <td>
                        <Link href={`/dashboard/jobs/${r.jobCardId}`} style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                          {r.jobNumber}
                        </Link>
                        <div style={{ fontSize: 10.5, color: 'var(--text-muted)' }}>{r.jobStatus}</div>
                      </td>
                      <td>
                        <div style={{ fontWeight: 600, fontSize: 12.5 }}>{r.equipmentName}</div>
                        <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{r.customerName}</div>
                      </td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>{fmt(r.quotedValue)}</td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 600 }}>
                        {r.isBilled ? fmt(r.netInvoicedValue) : <span style={{ color: 'var(--text-muted)', fontStyle: 'italic' }}>Unbilled</span>}
                      </td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: 'var(--text-secondary)' }}>{fmt(r.totalEstimatedCost)}</td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 600 }}>{fmt(r.totalActualCost)}</td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: r.costVariance > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)', fontWeight: 600 }}>
                        {r.costVariance > 0 ? '+' : ''}{fmt(r.costVariance)}
                      </td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 700, color: r.grossContribution >= 0 ? 'var(--accent-emerald)' : 'var(--accent-rose)' }}>
                        {fmt(r.grossContribution)}
                      </td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>
                        <span className={`badge ${r.grossMarginPercent >= 25 ? 'badge-green' : r.grossMarginPercent >= 0 ? 'badge-amber' : 'badge-rose'}`}>
                          {r.grossMarginPercent}%
                        </span>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </ResponsiveTable>
          </div>
        </>
      )}
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// 2. CREDIT NOTES & CUSTOMER ACCOUNT STATEMENTS TAB
// ═══════════════════════════════════════════════════════════════════════════════

export function CreditNotesAndStatementsTab() {
  const { hasRole } = useAuth();
  const { currency } = useDictionary();
  const toast = useToast();
  const canIssueCredit = hasRole('Admin', 'Finance');

  const [subTab, setSubTab] = useState<'statements' | 'credit-notes'>('statements');
  const [customers, setCustomers] = useState<any[]>([]);
  const [selectedCustomerId, setSelectedCustomerId] = useState('');
  const [statement, setStatement] = useState<any>(null);
  const [stmtLoading, setStmtLoading] = useState(false);

  const [creditNotes, setCreditNotes] = useState<any[]>([]);
  const [invoices, setInvoices] = useState<any[]>([]);
  const [cnLoading, setCnLoading] = useState(true);
  const [showCnModal, setShowCnModal] = useState(false);
  const [savingCn, setSavingCn] = useState(false);
  const [cnForm, setCnForm] = useState({ invoiceId: '', subtotal: '', reason: '' });

  const fmt = (n?: number | null) =>
    `${currency} ${(n ?? 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

  const loadCreditNotes = async () => {
    setCnLoading(true);
    try {
      const [cns, invs] = await Promise.all([
        commercialApi.getCreditNotes(),
        financialApi.getInvoices(),
      ]);
      setCreditNotes(cns || []);
      setInvoices((invs || []).filter((i: any) => i.paymentStatus !== 4));
    } catch (err) {
      console.error(err);
    } finally {
      setCnLoading(false);
    }
  };

  useEffect(() => {
    customersApi.getAll().then(list => {
      setCustomers(list || []);
      if (list && list.length > 0) setSelectedCustomerId(String(list[0].id));
    }).catch(() => {});
    loadCreditNotes();
  }, []);

  useEffect(() => {
    if (!selectedCustomerId) return;
    setStmtLoading(true);
    commercialApi.getCustomerStatement(parseInt(selectedCustomerId))
      .then(setStatement)
      .catch(err => console.error(err))
      .finally(() => setStmtLoading(false));
  }, [selectedCustomerId]);

  const handleIssueCreditNote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cnForm.invoiceId || !cnForm.subtotal || !cnForm.reason.trim()) return;
    setSavingCn(true);
    try {
      const res = await commercialApi.issueCreditNote({
        invoiceId: parseInt(cnForm.invoiceId),
        subtotal: parseFloat(cnForm.subtotal),
        reason: cnForm.reason.trim(),
      });
      setShowCnModal(false);
      setCnForm({ invoiceId: '', subtotal: '', reason: '' });
      toast.success(`Credit Note ${res.creditNoteNumber} issued and applied to invoice.`);
      loadCreditNotes();
      if (selectedCustomerId) {
        commercialApi.getCustomerStatement(parseInt(selectedCustomerId)).then(setStatement).catch(() => {});
      }
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSavingCn(false);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* Sub-tab Switcher */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <div style={{ display: 'flex', gap: 8 }}>
          <button className={`btn btn-sm ${subTab === 'statements' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setSubTab('statements')}>
            <Receipt size={13} /> Customer Account Statements
          </button>
          <button className={`btn btn-sm ${subTab === 'credit-notes' ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setSubTab('credit-notes')}>
            <FileMinus size={13} /> Credit Notes ({creditNotes.length})
          </button>
        </div>
        {canIssueCredit && (
          <button className="btn btn-primary btn-sm" onClick={() => setShowCnModal(true)}>
            <Plus size={13} /> Issue Credit Note
          </button>
        )}
      </div>

      {subTab === 'statements' ? (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          <div className="card" style={{ padding: '14px 18px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
              <label style={{ fontSize: 12.5, fontWeight: 600, color: 'var(--text-secondary)' }}>Customer Account:</label>
              <select className="form-select" style={{ minWidth: 260 }} value={selectedCustomerId} onChange={e => setSelectedCustomerId(e.target.value)}>
                {customers.map(c => <option key={c.id} value={c.id}>{c.name} {c.customerNumber ? `(${c.customerNumber})` : ''}</option>)}
              </select>
            </div>
            <button className="btn btn-secondary btn-sm" onClick={() => window.print()}>
              <Printer size={13} /> Print Statement
            </button>
          </div>

          {stmtLoading ? (
            <div className="card" style={{ padding: 40, textAlign: 'center', color: 'var(--text-secondary)' }}>Loading account statement...</div>
          ) : statement && (
            <>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 12 }}>
                <div className="stat-card"><div className="stat-label">Opening Balance</div><div className="stat-value" style={{ fontSize: 16 }}>{fmt(statement.openingBalance)}</div></div>
                <div className="stat-card"><div className="stat-label">Period Invoiced (Dr)</div><div className="stat-value" style={{ fontSize: 16, color: 'var(--accent-blue)' }}>{fmt(statement.totalDebits)}</div></div>
                <div className="stat-card"><div className="stat-label">Payments &amp; Credits (Cr)</div><div className="stat-value" style={{ fontSize: 16, color: 'var(--accent-emerald)' }}>{fmt(statement.totalCredits)}</div></div>
                <div className="stat-card"><div className="stat-label">Closing Balance Due</div><div className="stat-value" style={{ fontSize: 16, color: statement.closingBalance > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>{fmt(statement.closingBalance)}</div></div>
              </div>

              {/* Aging Strip */}
              <div className="card" style={{ padding: '12px 16px', display: 'flex', gap: 20, flexWrap: 'wrap', alignItems: 'center', fontSize: 12 }}>
                <strong style={{ color: 'var(--text-secondary)', textTransform: 'uppercase', fontSize: 11 }}>AR Aging:</strong>
                <span>0–30d: <strong style={{ fontVariantNumeric: 'tabular-nums' }}>{fmt(statement.agingCurrent)}</strong></span>
                <span>31–60d: <strong style={{ fontVariantNumeric: 'tabular-nums', color: statement.aging31To60 > 0 ? 'var(--accent-amber)' : undefined }}>{fmt(statement.aging31To60)}</strong></span>
                <span>61–90d: <strong style={{ fontVariantNumeric: 'tabular-nums', color: statement.aging61To90 > 0 ? 'var(--accent-rose)' : undefined }}>{fmt(statement.aging61To90)}</strong></span>
                <span>90+d: <strong style={{ fontVariantNumeric: 'tabular-nums', color: statement.aging90Plus > 0 ? 'var(--accent-rose)' : undefined }}>{fmt(statement.aging90Plus)}</strong></span>
              </div>

              <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
                <ResponsiveTable>
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Date</th>
                        <th>Type</th>
                        <th>Reference</th>
                        <th>Description</th>
                        <th style={{ textAlign: 'right' }}>Debit</th>
                        <th style={{ textAlign: 'right' }}>Credit</th>
                        <th style={{ textAlign: 'right' }}>Balance</th>
                      </tr>
                    </thead>
                    <tbody>
                      {(statement.lines || []).length === 0 ? (
                        <tr><td colSpan={7} style={{ textAlign: 'center', padding: 36, color: 'var(--text-muted)' }}>No transactions in this period for {statement.customerName}.</td></tr>
                      ) : statement.lines.map((l: any, idx: number) => (
                        <tr key={idx}>
                          <td style={{ fontSize: 12 }}>{new Date(l.date).toLocaleDateString()}</td>
                          <td>
                            <span className={`badge ${l.documentType === 'Invoice' ? 'badge-blue' : l.documentType === 'Payment' ? 'badge-green' : 'badge-amber'}`}>
                              {l.documentType}
                            </span>
                          </td>
                          <td className="mono" style={{ fontWeight: 600 }}>{l.reference}</td>
                          <td style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{l.description}</td>
                          <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>{l.debit > 0 ? fmt(l.debit) : '—'}</td>
                          <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', color: 'var(--accent-emerald)' }}>{l.credit > 0 ? fmt(l.credit) : '—'}</td>
                          <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 700 }}>{fmt(l.runningBalance)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </ResponsiveTable>
              </div>
            </>
          )}
        </div>
      ) : (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Credit Note #</th>
                  <th>Invoice #</th>
                  <th>Customer</th>
                  <th>Issue Date</th>
                  <th>Reason</th>
                  <th style={{ textAlign: 'right' }}>Total Credited</th>
                  <th>Issued By</th>
                </tr>
              </thead>
              <tbody>
                {cnLoading ? (
                  <tr><td colSpan={7} style={{ textAlign: 'center', padding: 36 }}>Loading credit notes...</td></tr>
                ) : creditNotes.length === 0 ? (
                  <tr><td colSpan={7} style={{ textAlign: 'center', padding: 36, color: 'var(--text-muted)' }}>No credit notes issued yet.</td></tr>
                ) : creditNotes.map(cn => (
                  <tr key={cn.id}>
                    <td className="mono" style={{ fontWeight: 700, color: 'var(--accent-amber)' }}>{cn.creditNoteNumber}</td>
                    <td className="mono">{cn.invoiceNumber}</td>
                    <td style={{ fontWeight: 600 }}>{cn.customerName}</td>
                    <td style={{ fontSize: 12 }}>{new Date(cn.issueDate).toLocaleDateString()}</td>
                    <td style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{cn.reason}</td>
                    <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontWeight: 700, color: 'var(--accent-rose)' }}>-{fmt(cn.total)}</td>
                    <td style={{ fontSize: 12 }}>{cn.issuedBy || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        </div>
      )}

      {/* Modal: Issue Credit Note */}
      {showCnModal && (
        <div className="modal-overlay" onClick={() => setShowCnModal(false)}>
          <div className="modal-content" style={{ maxWidth: 460 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Issue Credit Note</h3>
              <button className="modal-close" onClick={() => setShowCnModal(false)}><X size={16} /></button>
            </div>
            <form onSubmit={handleIssueCreditNote} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Target Invoice *</label>
                <select className="form-select" required value={cnForm.invoiceId} onChange={e => setCnForm(f => ({ ...f, invoiceId: e.target.value }))}>
                  <option value="">Select invoice...</option>
                  {invoices.map(i => (
                    <option key={i.id} value={i.id}>
                      {i.invoiceNumber} — {i.customer?.name || 'Customer'} (Total: {fmt(i.total)}, Bal: {fmt(i.balance)})
                    </option>
                  ))}
                </select>
              </div>
              <div className="form-field">
                <label className="form-label">Credit Subtotal (excl. VAT) *</label>
                <input type="number" step="0.01" min="0.01" required className="form-input" value={cnForm.subtotal} onChange={e => setCnForm(f => ({ ...f, subtotal: e.target.value }))} />
              </div>
              <div className="form-field">
                <label className="form-label">Commercial Reason *</label>
                <textarea className="form-input" rows={2} required value={cnForm.reason} onChange={e => setCnForm(f => ({ ...f, reason: e.target.value }))} placeholder="e.g. Returned spare part / billing adjustment..." />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShowCnModal(false)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={savingCn}>{savingCn ? 'Issuing...' : 'Issue & Apply Credit Note'}</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

// ═══════════════════════════════════════════════════════════════════════════════
// 3. QUOTATION LIFECYCLE, LINE ITEMS & REVISION DRAWER
// ═══════════════════════════════════════════════════════════════════════════════

export function QuotationLifecycleModal({ quotationId, onClose, onChanged }: {
  quotationId: number;
  onClose: () => void;
  onChanged: () => void;
}) {
  const { hasRole } = useAuth();
  const { currency } = useDictionary();
  const toast = useToast();
  const canApproveInternal = hasRole('Admin', 'Supervisor', 'Finance');

  const [detail, setDetail] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);

  const [paymentTerms, setPaymentTerms] = useState('');
  const [conditions, setConditions] = useState('');
  const [discount, setDiscount] = useState('0');
  const [lines, setLines] = useState<Array<{ category: number; description: string; quantity: number; unitPrice: number }>>([]);
  const [revSummary, setRevSummary] = useState('');

  const fmt = (n?: number | null) =>
    `${currency} ${(n ?? 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;

  const load = async () => {
    setLoading(true);
    try {
      const d = await commercialApi.getQuotationDetail(quotationId);
      setDetail(d);
      setPaymentTerms(d.paymentTerms || '50% Deposit on Approval, 50% Prior to Release');
      setConditions(d.commercialConditions || '');
      setDiscount(String(d.discountAmount ?? 0));
      setLines((d.lineItems || []).map((l: any) => ({
        category: l.category ?? 0,
        description: l.description,
        quantity: l.quantity,
        unitPrice: l.unitPrice,
      })));
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [quotationId]);

  const handleSaveCommercial = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    try {
      await commercialApi.updateQuotationCommercial(quotationId, {
        discountAmount: parseFloat(discount) || 0,
        paymentTerms,
        commercialConditions: conditions,
        lineItems: lines.filter(l => l.description.trim()),
      });
      await load();
      onChanged();
      toast.success('Quotation commercial details & line items saved.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleSubmitApproval = async () => {
    setBusy(true);
    try {
      await commercialApi.submitQuotationApproval(quotationId);
      await load();
      onChanged();
      toast.success('Quotation submitted for internal commercial approval.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleInternalApprove = async () => {
    setBusy(true);
    try {
      await commercialApi.approveQuotationInternal(quotationId, { issueToCustomerImmediately: true, notes: 'Approved for customer issue' });
      await load();
      onChanged();
      toast.success('Quotation internally approved and issued to customer.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const handleRevise = async () => {
    setBusy(true);
    try {
      await commercialApi.reviseQuotation(quotationId, { changeSummary: revSummary || 'Commercial revision' });
      setRevSummary('');
      await load();
      onChanged();
      toast.success('New quotation revision created — previous version archived.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setBusy(false);
    }
  };

  const st = EXTENDED_QUOTE_STATUS[detail?.status ?? 0] ?? EXTENDED_QUOTE_STATUS[0];
  const isLocked = detail?.status === 2; // Accepted

  return (
    <div className="modal-overlay" onClick={onClose}>
      <div className="modal-content" style={{ maxWidth: 680, maxHeight: '90vh', overflowY: 'auto' }} onClick={e => e.stopPropagation()}>
        <div className="modal-header">
          <div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
              <h3 className="modal-title">Quotation Lifecycle — {detail?.quotationNumber || `#${quotationId}`}</h3>
              {detail && <span className="badge badge-blue mono">v{detail.versionNumber}</span>}
              {detail && <span className={`badge ${st.badge}`}>{st.label}</span>}
            </div>
            {detail && (
              <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 2 }}>
                Prepared by {detail.preparedByName || '—'}
                {detail.internalApprovedByName ? ` · Approved by ${detail.internalApprovedByName}` : ''}
              </div>
            )}
          </div>
          <button className="modal-close" onClick={onClose}><X size={16} /></button>
        </div>

        <div className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {loading || !detail ? (
            <div style={{ padding: 30, textAlign: 'center', color: 'var(--text-secondary)' }}>Loading quotation details...</div>
          ) : (
            <>
              {/* Workflow Actions Strip */}
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, padding: 12, background: 'var(--bg-primary)', borderRadius: 8, border: '1px solid var(--border-subtle)' }}>
                <div style={{ fontSize: 12.5, fontVariantNumeric: 'tabular-nums' }}>
                  Subtotal: <strong>{fmt(detail.subtotal)}</strong> · Discount: <strong>{fmt(detail.discountAmount)}</strong> · Total: <strong style={{ color: 'var(--accent-blue)' }}>{fmt(detail.total)}</strong>
                </div>
                <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                  {(detail.status === 0 || detail.status === 6) && (
                    <button type="button" className="btn btn-secondary btn-sm" onClick={handleSubmitApproval} disabled={busy}>
                      <Send size={12} /> Submit for Approval
                    </button>
                  )}
                  {canApproveInternal && (detail.status === 0 || detail.status === 4 || detail.status === 6) && (
                    <button type="button" className="btn btn-success btn-sm" onClick={handleInternalApprove} disabled={busy}>
                      <CheckCircle size={12} /> Approve &amp; Issue
                    </button>
                  )}
                  {!isLocked && (
                    <button type="button" className="btn btn-secondary btn-sm" onClick={handleRevise} disabled={busy}>
                      <RotateCcw size={12} /> New Revision (v{detail.versionNumber + 1})
                    </button>
                  )}
                </div>
              </div>

              {/* Commercial Terms & Itemized Lines */}
              <form onSubmit={handleSaveCommercial} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                <div style={{ display: 'grid', gridTemplateColumns: '2fr 1fr', gap: 10 }}>
                  <div className="form-field">
                    <label className="form-label">Payment Terms</label>
                    <input className="form-input" disabled={isLocked} value={paymentTerms} onChange={e => setPaymentTerms(e.target.value)} />
                  </div>
                  <div className="form-field">
                    <label className="form-label">Discount ({currency})</label>
                    <input type="number" step="0.01" min="0" className="form-input" disabled={isLocked} value={discount} onChange={e => setDiscount(e.target.value)} />
                  </div>
                </div>

                <div className="form-field">
                  <label className="form-label">Commercial Conditions &amp; Validity Notes</label>
                  <textarea className="form-input" rows={2} disabled={isLocked} value={conditions} onChange={e => setConditions(e.target.value)} placeholder="Warranty terms, lead times, exclusions..." />
                </div>

                {/* Itemized Line Items */}
                <div>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                    <label className="form-label" style={{ margin: 0 }}>Itemized Breakdown (Optional — Leave empty to keep Custom Markup total)</label>
                    {!isLocked && (
                      <button type="button" className="btn btn-ghost btn-sm" onClick={() => setLines([...lines, { category: 0, description: '', quantity: 1, unitPrice: 0 }])}>
                        <Plus size={12} /> Add Line
                      </button>
                    )}
                  </div>
                  {lines.length > 0 && (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                      {lines.map((ln, idx) => (
                        <div key={idx} style={{ display: 'grid', gridTemplateColumns: '125px 1fr 70px 100px 28px', gap: 6, alignItems: 'center' }}>
                          <select className="form-select" style={{ fontSize: 11.5 }} disabled={isLocked} value={ln.category} onChange={e => {
                            const c = [...lines]; c[idx].category = parseInt(e.target.value); setLines(c);
                          }}>
                            {LINE_CATEGORIES.map(cat => <option key={cat.value} value={cat.value}>{cat.label}</option>)}
                          </select>
                          <input className="form-input" style={{ fontSize: 12 }} disabled={isLocked} placeholder="Description" value={ln.description} onChange={e => {
                            const c = [...lines]; c[idx].description = e.target.value; setLines(c);
                          }} />
                          <input type="number" step="0.1" min="0" className="form-input" style={{ fontSize: 12 }} disabled={isLocked} value={ln.quantity} onChange={e => {
                            const c = [...lines]; c[idx].quantity = parseFloat(e.target.value) || 0; setLines(c);
                          }} />
                          <input type="number" step="0.01" min="0" className="form-input" style={{ fontSize: 12 }} disabled={isLocked} value={ln.unitPrice} onChange={e => {
                            const c = [...lines]; c[idx].unitPrice = parseFloat(e.target.value) || 0; setLines(c);
                          }} />
                          {!isLocked && (
                            <button type="button" className="btn btn-ghost btn-sm" style={{ padding: 2, color: 'var(--accent-rose)' }} onClick={() => setLines(lines.filter((_, i) => i !== idx))}>
                              <X size={13} />
                            </button>
                          )}
                        </div>
                      ))}
                    </div>
                  )}
                </div>

                {!isLocked && (
                  <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                    <button type="submit" className="btn btn-primary btn-sm" disabled={busy}>{busy ? 'Saving...' : 'Save Commercial Terms & Lines'}</button>
                  </div>
                )}
              </form>

              {/* Revision History */}
              {(detail.revisions || []).length > 0 && (
                <div style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 12 }}>
                  <div style={{ fontSize: 12, fontWeight: 700, color: 'var(--text-secondary)', display: 'flex', alignItems: 'center', gap: 6, marginBottom: 8 }}>
                    <History size={13} /> Archived Revision History ({detail.revisions.length})
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                    {detail.revisions.map((rev: any) => (
                      <div key={rev.id} style={{ padding: '8px 12px', background: 'var(--bg-primary)', borderRadius: 6, border: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: 12 }}>
                        <div>
                          <span className="badge badge-muted mono" style={{ marginRight: 8 }}>v{rev.versionNumber}</span>
                          <span style={{ color: 'var(--text-primary)', fontWeight: 500 }}>{rev.changeSummary || 'Snapshot'}</span>
                          <span style={{ color: 'var(--text-muted)', marginLeft: 8 }}>by {rev.revisedBy} · {new Date(rev.revisedAt).toLocaleDateString()}</span>
                        </div>
                        <strong style={{ fontVariantNumeric: 'tabular-nums' }}>{fmt(rev.total)}</strong>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </>
          )}
        </div>
      </div>
    </div>
  );
}
