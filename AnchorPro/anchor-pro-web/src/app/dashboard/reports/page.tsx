'use client';

import { useState, useEffect, useCallback } from 'react';
import {
  BarChart3, Download, Wrench, Building2, Users, FileText, DollarSign,
  RefreshCw, Trash2, Play, Plus, Filter, Calendar
} from 'lucide-react';
import { biApi, reportingApi, dashboardApi } from '@/lib/api';
import { useApiData } from '@/lib/useApiData';
import { useToast } from '@/components/ui/ToastProvider';
import ResponsiveTable from '@/components/ResponsiveTable';
import SlideOver from '@/components/SlideOver';

type SuiteId = 'production' | 'equipment' | 'workforce' | 'commercial' | 'financial';

const SUITES: { id: SuiteId; label: string; desc: string; icon: React.ReactNode }[] = [
  { id: 'production', label: 'Workshop Production', desc: 'Backlog, schedule adherence & work orders', icon: <Wrench size={14} /> },
  { id: 'equipment',  label: 'Equipment & Fleet',   desc: 'Breakdowns, availability & maintenance spend', icon: <Building2 size={14} /> },
  { id: 'workforce',  label: 'Workforce & Skills',  desc: 'Labour hours, completed jobs & capacity', icon: <Users size={14} /> },
  { id: 'commercial', label: 'Commercial & Quotes', desc: 'Conversion rate, pipeline & customer revenue', icon: <FileText size={14} /> },
  { id: 'financial',  label: 'Financial & Billing', desc: 'Accrual revenue, cash collected & receivables', icon: <DollarSign size={14} /> },
];

const TONE_COLORS: Record<string, string> = {
  blue: 'var(--accent-blue)',
  green: 'var(--accent-emerald)',
  amber: 'var(--accent-amber)',
  rose: 'var(--accent-rose)',
  muted: 'var(--text-secondary)',
};

export default function ReportsPage() {
  const toast = useToast();
  const [activeTab, setActiveTab] = useState<'bi' | 'scheduled'>('bi');
  const [suite, setSuite] = useState<SuiteId>('production');
  const [days, setDays] = useState(90);
  const [customerId, setCustomerId] = useState('');
  const [equipmentId, setEquipmentId] = useState('');
  const [technicianId, setTechnicianId] = useState('');
  const [statusFilter, setStatusFilter] = useState('');

  const [report, setReport] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [exporting, setExporting] = useState(false);

  const [customers, setCustomers] = useState<any[]>([]);
  const [equipment, setEquipment] = useState<any[]>([]);
  const [technicians, setTechnicians] = useState<any[]>([]);

  // Scheduled Reports (preserved existing functionality)
  const [showScheduleModal, setShowScheduleModal] = useState(false);
  const [savingSchedule, setSavingSchedule] = useState(false);
  const [scheduleForm, setScheduleForm] = useState({
    name: '', type: '0', cronSchedule: '0 8 * * 1', recipients: '', isEnabled: true
  });
  const scheduledReports = useApiData(() => reportingApi.getSchedules());

  useEffect(() => {
    Promise.all([
      dashboardApi.getCustomers().catch(() => []),
      dashboardApi.getAssets().catch(() => []),
      dashboardApi.getTechnicians().catch(() => []),
    ]).then(([c, e, t]) => {
      setCustomers(c || []);
      setEquipment(e || []);
      setTechnicians(t || []);
    });
  }, []);

  const buildFilterParams = useCallback(() => {
    const to = new Date();
    const from = new Date();
    from.setDate(from.getDate() - days);
    const params: Record<string, string> = {
      from: from.toISOString(),
      to: to.toISOString(),
    };
    if (customerId) params.customerId = customerId;
    if (equipmentId) params.equipmentId = equipmentId;
    if (technicianId) params.technicianId = technicianId;
    if (statusFilter !== '') params.status = statusFilter;
    return params;
  }, [days, customerId, equipmentId, technicianId, statusFilter]);

  const loadReport = useCallback(async () => {
    setLoading(true);
    try {
      const data = await biApi.getSuiteReport(suite, buildFilterParams());
      setReport(data);
    } catch (err) {
      console.error('Failed to load BI suite report', err);
    } finally {
      setLoading(false);
    }
  }, [suite, buildFilterParams]);

  useEffect(() => { loadReport(); }, [loadReport]);

  const handleExportCsv = async () => {
    setExporting(true);
    try {
      const url = biApi.exportSuiteCsvUrl(suite, buildFilterParams());
      const res = await fetch(url, { credentials: 'include' });
      if (!res.ok) throw new Error(`Export failed (${res.status})`);
      const blob = await res.blob();
      const objUrl = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = objUrl;
      a.download = `anchorpro-${suite}-report-${new Date().toISOString().slice(0, 10)}.csv`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      URL.revokeObjectURL(objUrl);
      toast.success(`Exported ${suite} report CSV.`);
    } catch (err: any) {
      toast.error(err.message || 'CSV export failed');
    } finally {
      setExporting(false);
    }
  };

  const handleCreateSchedule = async () => {
    setSavingSchedule(true);
    try {
      await reportingApi.createSchedule({
        name: scheduleForm.name,
        type: parseInt(scheduleForm.type, 10),
        cronSchedule: scheduleForm.cronSchedule,
        recipients: scheduleForm.recipients,
        isEnabled: scheduleForm.isEnabled
      });
      setShowScheduleModal(false);
      scheduledReports.refresh();
      setScheduleForm({ name: '', type: '0', cronSchedule: '0 8 * * 1', recipients: '', isEnabled: true });
      toast.success('Scheduled report created.');
    } catch (e: any) {
      toast.error(e.message || 'Failed to create schedule');
    } finally {
      setSavingSchedule(false);
    }
  };

  const handleDeleteSchedule = async (id: number) => {
    if (!confirm('Delete this scheduled report?')) return;
    try {
      await reportingApi.deleteSchedule(id);
      scheduledReports.refresh();
      toast.success('Schedule deleted.');
    } catch (e: any) { toast.error(e.message || 'Failed to delete'); }
  };

  const handleRunNow = async (id: number) => {
    try {
      await reportingApi.runNow(id);
      toast.success('Report triggered. Recipients will receive it shortly.');
    } catch (e: any) { toast.error(e.message || 'Failed to run report'); }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }} className="animate-in">
      {/* ── Header ── */}
      <div className="page-header" style={{ marginBottom: 0 }}>
        <div>
          <h1 className="page-title" style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <BarChart3 size={20} style={{ color: 'var(--accent-blue)' }} /> Reports &amp; Business Intelligence Hub
          </h1>
          <p className="page-subtitle">Unified 5-suite operational, fleet, workforce, commercial &amp; financial reporting from live workshop data</p>
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          {activeTab === 'bi' ? (
            <>
              <button className="btn btn-secondary btn-sm" onClick={loadReport} disabled={loading}>
                <RefreshCw size={13} /> Refresh
              </button>
              <button className="btn btn-primary btn-sm" onClick={handleExportCsv} disabled={exporting || loading}>
                <Download size={13} /> {exporting ? 'Exporting...' : 'Export CSV'}
              </button>
            </>
          ) : (
            <button className="btn btn-primary btn-sm" onClick={() => setShowScheduleModal(true)}>
              <Plus size={13} /> New Email Schedule
            </button>
          )}
        </div>
      </div>

      {/* ── Primary Tabs ── */}
      <div style={{ display: 'flex', gap: 20, borderBottom: '1px solid var(--border-subtle)' }}>
        <button
          onClick={() => setActiveTab('bi')}
          style={{
            padding: '0 0 10px', background: 'none', border: 'none', cursor: 'pointer', fontSize: 13.5, fontWeight: 600,
            color: activeTab === 'bi' ? 'var(--accent-blue)' : 'var(--text-secondary)',
            borderBottom: activeTab === 'bi' ? '2px solid var(--accent-blue)' : '2px solid transparent',
          }}
        >
          5-Suite BI Analytics
        </button>
        <button
          onClick={() => setActiveTab('scheduled')}
          style={{
            padding: '0 0 10px', background: 'none', border: 'none', cursor: 'pointer', fontSize: 13.5, fontWeight: 600,
            color: activeTab === 'scheduled' ? 'var(--accent-blue)' : 'var(--text-secondary)',
            borderBottom: activeTab === 'scheduled' ? '2px solid var(--accent-blue)' : '2px solid transparent',
          }}
        >
          Automated Email Schedules ({(scheduledReports.data || []).length})
        </button>
      </div>

      {activeTab === 'bi' ? (
        <>
          {/* ── 5-Suite Selector Cards ── */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(185px, 1fr))', gap: 10 }}>
            {SUITES.map(s => {
              const active = suite === s.id;
              return (
                <button
                  key={s.id}
                  type="button"
                  onClick={() => setSuite(s.id)}
                  style={{
                    textAlign: 'left', padding: '12px 14px', borderRadius: 10, cursor: 'pointer',
                    background: active ? 'var(--accent-blue-dim)' : 'var(--bg-elevated)',
                    border: `1.5px solid ${active ? 'var(--accent-blue)' : 'var(--border-subtle)'}`,
                    transition: 'all 0.15s',
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', gap: 7, fontWeight: 700, fontSize: 13, color: active ? 'var(--accent-blue)' : 'var(--text-primary)' }}>
                    {s.icon} {s.label}
                  </div>
                  <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 4, lineHeight: 1.35 }}>{s.desc}</div>
                </button>
              );
            })}
          </div>

          {/* ── Global Multi-Dimension Filter Bar ── */}
          <div className="card" style={{ padding: '12px 16px', display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }}>
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 5, fontSize: 12, fontWeight: 600, color: 'var(--text-secondary)' }}>
              <Filter size={13} /> Filters:
            </span>
            <div style={{ display: 'flex', gap: 4 }}>
              {[7, 30, 90, 365].map(d => (
                <button key={d} className={`btn btn-sm ${days === d ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setDays(d)}>
                  {d}d
                </button>
              ))}
            </div>
            <select className="search-input" value={customerId} onChange={e => setCustomerId(e.target.value)}>
              <option value="">All Customers</option>
              {customers.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
            <select className="search-input" value={equipmentId} onChange={e => setEquipmentId(e.target.value)}>
              <option value="">All Equipment</option>
              {equipment.map(eq => <option key={eq.id} value={eq.id}>{eq.fleetNumber ? `${eq.fleetNumber} — ` : ''}{eq.name}</option>)}
            </select>
            <select className="search-input" value={technicianId} onChange={e => setTechnicianId(e.target.value)}>
              <option value="">All Technicians</option>
              {technicians.map(t => <option key={t.id} value={t.id}>{[t.firstName, t.lastName].filter(Boolean).join(' ') || t.userName}</option>)}
            </select>
            {suite === 'production' && (
              <select className="search-input" value={statusFilter} onChange={e => setStatusFilter(e.target.value)}>
                <option value="">All Statuses</option>
                <option value="0">Unscheduled</option>
                <option value="1">Scheduled</option>
                <option value="2">In Progress</option>
                <option value="3">Completed</option>
                <option value="5">On Hold</option>
              </select>
            )}
            {(customerId || equipmentId || technicianId || statusFilter) && (
              <button className="btn btn-ghost btn-sm" onClick={() => { setCustomerId(''); setEquipmentId(''); setTechnicianId(''); setStatusFilter(''); }}>
                Clear
              </button>
            )}
          </div>

          {loading ? (
            <div className="card" style={{ padding: 48, textAlign: 'center', color: 'var(--text-secondary)' }}>
              Generating live {suite} report...
            </div>
          ) : report && (
            <>
              {/* ── Suite KPI Row ── */}
              <div className="stats-grid-4">
                {(report.kpis || []).map((k: any) => (
                  <div key={k.label} className="stat-card">
                    <div className="stat-label">{k.label}</div>
                    <div className="stat-value" style={{ fontSize: 20, color: TONE_COLORS[k.tone] || 'var(--text-primary)', fontVariantNumeric: 'tabular-nums', marginTop: 6 }}>
                      {k.value}
                    </div>
                    {k.subtext && <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 4 }}>{k.subtext}</div>}
                  </div>
                ))}
              </div>

              {/* ── Visual Breakdown Bars ── */}
              {(report.breakdown || []).length > 0 && (
                <div className="card" style={{ padding: 18 }}>
                  <div style={{ fontSize: 13.5, fontWeight: 700, color: 'var(--text-primary)', marginBottom: 12 }}>
                    {report.title} — Distribution Breakdown
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                    {report.breakdown.map((b: any, i: number) => (
                      <div key={i}>
                        <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
                          <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{b.label}</span>
                          <span style={{ color: 'var(--text-secondary)', fontVariantNumeric: 'tabular-nums' }}>{b.displayValue} ({b.percent}%)</span>
                        </div>
                        <div style={{ height: 7, background: 'var(--bg-primary)', borderRadius: 4, overflow: 'hidden' }}>
                          <div style={{ width: `${Math.min(100, Math.max(2, b.percent))}%`, height: '100%', background: 'var(--accent-blue)', borderRadius: 4 }} />
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* ── Detailed Data Table ── */}
              <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
                <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <div style={{ fontSize: 13.5, fontWeight: 700 }}>{report.title} ({(report.rows || []).length} records)</div>
                  <span style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                    {new Date(report.fromDate).toLocaleDateString()} – {new Date(report.toDate).toLocaleDateString()}
                  </span>
                </div>
                <ResponsiveTable>
                  <table className="data-table">
                    <thead>
                      <tr>
                        {(report.columns || []).map((col: string) => <th key={col}>{col}</th>)}
                      </tr>
                    </thead>
                    <tbody>
                      {(report.rows || []).length === 0 ? (
                        <tr><td colSpan={(report.columns || []).length || 1} style={{ textAlign: 'center', padding: 36, color: 'var(--text-muted)' }}>No data recorded for the selected filters.</td></tr>
                      ) : report.rows.map((row: any, rIdx: number) => (
                        <tr key={rIdx}>
                          {(report.columns || []).map((col: string) => {
                            const val = row[col];
                            const isNum = typeof val === 'number';
                            return (
                              <td key={col} style={{ fontVariantNumeric: isNum ? 'tabular-nums' : undefined, fontWeight: col.includes('#') ? 600 : undefined }}>
                                {val === null || val === undefined ? '—' : isNum ? val.toLocaleString(undefined, { maximumFractionDigits: 2 }) : String(val)}
                              </td>
                            );
                          })}
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </ResponsiveTable>
              </div>
            </>
          )}
        </>
      ) : (
        /* ── Preserved Automated Scheduled Reports Tab ── */
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Schedule Name</th>
                  <th>Cron</th>
                  <th>Recipients</th>
                  <th>Status</th>
                  <th style={{ textAlign: 'right' }}>Actions</th>
                </tr>
              </thead>
              <tbody>
                {scheduledReports.loading ? (
                  <tr><td colSpan={5} style={{ textAlign: 'center', padding: 36 }}>Loading schedules...</td></tr>
                ) : (scheduledReports.data || []).length === 0 ? (
                  <tr><td colSpan={5} style={{ textAlign: 'center', padding: 36, color: 'var(--text-muted)' }}>No automated email report schedules configured yet.</td></tr>
                ) : (scheduledReports.data || []).map((sr: any) => (
                  <tr key={sr.id}>
                    <td style={{ fontWeight: 600 }}>{sr.name}</td>
                    <td className="mono">{sr.cronSchedule}</td>
                    <td style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{sr.recipients}</td>
                    <td><span className={`badge ${sr.isEnabled ? 'badge-green' : 'badge-muted'}`}>{sr.isEnabled ? 'Active' : 'Paused'}</span></td>
                    <td style={{ textAlign: 'right' }}>
                      <div style={{ display: 'flex', gap: 6, justifyContent: 'flex-end' }}>
                        <button className="btn btn-secondary btn-sm" onClick={() => handleRunNow(sr.id)}><Play size={12} /> Run</button>
                        <button className="btn btn-ghost btn-sm" style={{ color: 'var(--accent-rose)' }} onClick={() => handleDeleteSchedule(sr.id)}><Trash2 size={12} /></button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </ResponsiveTable>
        </div>
      )}

      {/* Create Schedule SlideOver */}
      <SlideOver open={showScheduleModal} onClose={() => setShowScheduleModal(false)} title="New Automated Report Schedule" subtitle="Send scheduled Excel & HTML briefings via email">
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-field">
            <label className="form-label">Report Name *</label>
            <input className="form-input" placeholder="e.g. Weekly Workshop Operations Brief" value={scheduleForm.name} onChange={e => setScheduleForm(f => ({ ...f, name: e.target.value }))} />
          </div>
          <div className="form-field">
            <label className="form-label">Report Type</label>
            <select className="form-select" value={scheduleForm.type} onChange={e => setScheduleForm(f => ({ ...f, type: e.target.value }))}>
              <option value="0">Monthly Maintenance Summary</option>
              <option value="1">Asset Performance</option>
              <option value="2">Technician Productivity</option>
              <option value="3">Cost Analysis</option>
              <option value="4">Procurement Summary</option>
            </select>
          </div>
          <div className="form-field">
            <label className="form-label">Cron Schedule</label>
            <input className="form-input mono" value={scheduleForm.cronSchedule} onChange={e => setScheduleForm(f => ({ ...f, cronSchedule: e.target.value }))} />
          </div>
          <div className="form-field">
            <label className="form-label">Email Recipients (comma-separated) *</label>
            <input className="form-input" placeholder="ops@workshop.com, finance@workshop.com" value={scheduleForm.recipients} onChange={e => setScheduleForm(f => ({ ...f, recipients: e.target.value }))} />
          </div>
          <div style={{ display: 'flex', gap: 10, marginTop: 10 }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setShowScheduleModal(false)}>Cancel</button>
            <button type="button" className="btn btn-primary" style={{ flex: 1 }} disabled={savingSchedule || !scheduleForm.name || !scheduleForm.recipients} onClick={handleCreateSchedule}>
              {savingSchedule ? 'Saving...' : 'Save Schedule'}
            </button>
          </div>
        </div>
      </SlideOver>
    </div>
  );
}
