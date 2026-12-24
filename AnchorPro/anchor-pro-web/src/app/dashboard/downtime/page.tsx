'use client';

import { useState, useEffect, useCallback, useMemo } from 'react';
import Link from 'next/link';
import {
  Clock, AlertTriangle, CheckCircle2, Search, PauseCircle, X, Info, ExternalLink, RefreshCw
} from 'lucide-react';
import { dashboardApi } from '@/lib/api';
import ResponsiveTable from '@/components/ResponsiveTable';

const RESPONSIBILITY_AREAS: Record<number, string> = {
  0: 'Workshop Operations',
  1: 'Parts & Procurement',
  2: 'Customer Approval',
  3: 'External Subcontractor',
  4: 'Workforce Availability',
  5: 'Safety & Compliance',
  6: 'Equipment Failure',
};

function classifyDowntime(item: any): { label: string; cls: string } {
  // Derived strictly from recorded JobType.Category (1=PreventiveMaintenance, 4=Inspection, 7=Commissioning -> Planned; 2=BreakdownRepair, 3=CorrectiveMaintenance -> Breakdown/Unplanned)
  const cat = item.jobTask?.jobCard?.jobType?.category;
  if (cat === 1 || cat === 4 || cat === 7) return { label: 'Planned Maintenance', cls: 'badge-blue' };
  if (cat === 2 || cat === 3) return { label: 'Unplanned Breakdown', cls: 'badge-rose' };
  if (item.responsibilityArea === 6) return { label: 'Unplanned Breakdown', cls: 'badge-rose' };
  return { label: 'Operational Delay', cls: 'badge-amber' };
}

function fmtDuration(minutes: number | null | undefined, startTime?: string, isActive?: boolean): string {
  let mins = minutes ?? 0;
  if (isActive && startTime) {
    const diff = Math.max(0, Math.round((Date.now() - new Date(startTime).getTime()) / 60000));
    mins = diff;
  }
  if (mins <= 0) return '< 1m';
  const h = Math.floor(mins / 60);
  const m = mins % 60;
  if (h === 0) return `${m}m`;
  if (m === 0) return `${h}h`;
  return `${h}h ${m}m`;
}

function fmtDateTime(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
}

export default function EquipmentDowntimePage() {
  const [downtime, setDowntime] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | 'active' | 'restored'>('all');
  const [showModal, setShowModal] = useState(false);
  const [categories, setCategories] = useState<any[]>([]);
  const [jobs, setJobs] = useState<any[]>([]);
  const [tasks, setTasks] = useState<any[]>([]);
  const [saving, setSaving] = useState(false);
  const [err, setErr] = useState('');
  const [form, setForm] = useState({
    jobCardId: '',
    jobTaskId: '',
    downtimeCategoryId: '',
    responsibilityArea: '6',
    notes: '',
    startTime: '',
  });

  const load = useCallback(() => {
    setLoading(true);
    Promise.allSettled([
      dashboardApi.getAllDowntime(),
      dashboardApi.getDowntimeCategories(),
      dashboardApi.getJobCards(),
    ]).then(([dt, cats, jbs]) => {
      setDowntime(dt.status === 'fulfilled' && Array.isArray(dt.value) ? dt.value : []);
      setCategories(cats.status === 'fulfilled' && Array.isArray(cats.value) ? cats.value : []);
      setJobs(jbs.status === 'fulfilled' && Array.isArray(jbs.value) ? jbs.value : []);
    }).finally(() => setLoading(false));
  }, []);

  useEffect(() => { load(); }, [load]);

  useEffect(() => {
    if (!form.jobCardId) { setTasks([]); return; }
    dashboardApi.getJobTasks(Number(form.jobCardId))
      .then((t: any[]) => setTasks(Array.isArray(t) ? t : []))
      .catch(() => setTasks([]));
  }, [form.jobCardId]);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return downtime.filter(d => {
      const isActive = !d.endTime;
      if (statusFilter === 'active' && !isActive) return false;
      if (statusFilter === 'restored' && isActive) return false;
      if (!q) return true;
      const eq = d.equipment || d.jobTask?.jobCard?.equipment;
      const area = RESPONSIBILITY_AREAS[d.responsibilityArea] || '';
      return (
        (eq?.name || '').toLowerCase().includes(q) ||
        (eq?.fleetNumber || '').toLowerCase().includes(q) ||
        (d.downtimeCategory?.name || '').toLowerCase().includes(q) ||
        (d.jobTask?.jobCard?.jobNumber || '').toLowerCase().includes(q) ||
        area.toLowerCase().includes(q) ||
        (d.notes || '').toLowerCase().includes(q)
      );
    });
  }, [downtime, search, statusFilter]);

  const activeDowntime = downtime.filter(d => !d.endTime);
  const totalRecordedMinutes = downtime.reduce((acc, cur) => acc + (cur.durationMinutes || 0), 0);
  const restoredToday = downtime.filter(d => d.endTime && new Date(d.endTime).toDateString() === new Date().toDateString()).length;

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!form.downtimeCategoryId) return;

    let jobTaskId = form.jobTaskId ? Number(form.jobTaskId) : null;
    if (!jobTaskId && form.jobCardId) {
      const jobTasks = tasks.length > 0 ? tasks : await dashboardApi.getJobTasks(Number(form.jobCardId)).catch(() => []);
      const first = (jobTasks as any[])[0];
      jobTaskId = first?.id ?? null;
    }
    if (!jobTaskId) {
      setErr('Select an active Job Card with at least one task so the downtime event links to the equipment work order.');
      return;
    }

    const selectedJob = jobs.find(j => String(j.id) === String(form.jobCardId));

    setSaving(true);
    setErr('');
    try {
      await dashboardApi.reportDowntime({
        jobTaskId,
        equipmentId: selectedJob?.equipmentId ?? selectedJob?.equipment?.id ?? null,
        downtimeCategoryId: Number(form.downtimeCategoryId),
        responsibilityArea: Number(form.responsibilityArea),
        notes: form.notes || null,
        startTime: form.startTime ? new Date(form.startTime).toISOString() : new Date().toISOString(),
        durationMinutes: 0,
      });
      setShowModal(false);
      setForm({ jobCardId: '', jobTaskId: '', downtimeCategoryId: '', responsibilityArea: '6', notes: '', startTime: '' });
      load();
    } catch (ex: any) {
      setErr(ex?.message || 'Failed to record equipment downtime');
    } finally {
      setSaving(false);
    }
  }

  async function handleRestore(item: any) {
    try {
      const now = new Date();
      const start = new Date(item.startTime);
      const dur = Math.max(1, Math.round((now.getTime() - start.getTime()) / 60000));
      await dashboardApi.updateDowntime(item.id, {
        id: item.id,
        jobTaskId: item.jobTaskId,
        equipmentId: item.equipmentId,
        downtimeCategoryId: item.downtimeCategoryId,
        responsibilityArea: item.responsibilityArea ?? 0,
        startTime: item.startTime,
        endTime: now.toISOString(),
        durationMinutes: dur,
        notes: item.notes,
      });
      load();
    } catch (ex: any) {
      alert('Failed to mark equipment restored: ' + (ex?.message || 'Unknown error'));
    }
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* Header */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h1 className="page-title" style={{ margin: 0 }}>Equipment Downtime</h1>
          <p className="page-subtitle" style={{ marginTop: 4 }}>
            Operational unavailability log tracking out-of-service equipment, fault categories, responsible areas, and restoration times
          </p>
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          <button type="button" className="btn btn-secondary btn-sm" onClick={load} disabled={loading}>
            <RefreshCw size={13} /> Refresh
          </button>
          <button type="button" className="btn btn-danger-solid btn-sm" onClick={() => setShowModal(true)}>
            <AlertTriangle size={14} /> Log Equipment Downtime
          </button>
        </div>
      </div>

      {/* Scope Clarification Callout */}
      <div style={{
        display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap',
        padding: '10px 14px', borderRadius: 10, background: '#FFFBEB', border: '1px solid #FDE68A',
        color: '#92400E', fontSize: 12.5,
      }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <Info size={15} style={{ color: '#D97706', flexShrink: 0 }} />
          <span>
            <strong>Equipment Unavailability Register:</strong> Tracks time when machines/assets are down or blocked from production. Distinct from technician workshop labour hours.
          </span>
        </div>
        <Link href="/dashboard/time-tracking" style={{ fontSize: 12, fontWeight: 600, color: '#B45309', textDecoration: 'none', whiteSpace: 'nowrap' }}>
          View Labour & Time →
        </Link>
      </div>

      {/* KPI Strip */}
      <div className="stats-grid-4">
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Currently Down / Open</div>
              <div className="stat-value" style={{ color: activeDowntime.length > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }}>
                {loading ? '…' : activeDowntime.length}
              </div>
              <div className="stat-change">active equipment downtime events</div>
            </div>
            <PauseCircle size={18} style={{ color: activeDowntime.length > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Recorded Downtime</div>
              <div className="stat-value" style={{ color: 'var(--accent-amber)' }}>
                {loading ? '…' : fmtDuration(totalRecordedMinutes)}
              </div>
              <div className="stat-change">across {downtime.length} logged event{downtime.length !== 1 ? 's' : ''}</div>
            </div>
            <Clock size={18} style={{ color: 'var(--accent-amber)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Restored Today</div>
              <div className="stat-value" style={{ color: 'var(--accent-emerald)' }}>
                {loading ? '…' : restoredToday}
              </div>
              <div className="stat-change">assets returned to service today</div>
            </div>
            <CheckCircle2 size={18} style={{ color: 'var(--accent-emerald)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Unplanned Breakdowns</div>
              <div className="stat-value">
                {loading ? '…' : downtime.filter(d => classifyDowntime(d).label === 'Unplanned Breakdown').length}
              </div>
              <div className="stat-change">classified from linked work order</div>
            </div>
            <AlertTriangle size={18} style={{ color: 'var(--text-secondary)' }} />
          </div>
        </div>
      </div>

      {/* Downtime Register Table */}
      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div style={{ display: 'flex', gap: 6 }}>
            {([
              { id: 'all', label: `All Events (${downtime.length})` },
              { id: 'active', label: `Currently Down (${activeDowntime.length})` },
              { id: 'restored', label: `Restored (${downtime.length - activeDowntime.length})` },
            ] as const).map(tab => (
              <button
                key={tab.id}
                type="button"
                className={`btn btn-sm ${statusFilter === tab.id ? 'btn-primary' : 'btn-secondary'}`}
                onClick={() => setStatusFilter(tab.id)}
              >
                {tab.label}
              </button>
            ))}
          </div>
          <div style={{ position: 'relative' }}>
            <Search size={13} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
            <input
              className="search-input"
              style={{ width: 250, paddingLeft: 30, height: 32, fontSize: 12.5 }}
              placeholder="Search fleet #, asset, category, job #..."
              value={search}
              onChange={e => setSearch(e.target.value)}
            />
          </div>
        </div>

        <div style={{ overflowX: 'auto' }}>
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Equipment</th>
                  <th>Classification</th>
                  <th>Reason / Category</th>
                  <th>Responsible Area</th>
                  <th>Reported Time</th>
                  <th>Restoration Time</th>
                  <th>Duration</th>
                  <th>Related Job Card</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <tr><td colSpan={9} style={{ textAlign: 'center', padding: 40, color: 'var(--text-muted)' }}>Loading equipment downtime records…</td></tr>
                ) : filtered.length === 0 ? (
                  <tr>
                    <td colSpan={9} style={{ textAlign: 'center', padding: 40, color: 'var(--text-muted)' }}>
                      No equipment downtime events recorded for this filter. Use <strong>Log Equipment Downtime</strong> to record an operational outage or delay.
                    </td>
                  </tr>
                ) : filtered.map((item) => {
                  const isActive = !item.endTime;
                  const eq = item.equipment || item.jobTask?.jobCard?.equipment;
                  const job = item.jobTask?.jobCard;
                  const cls = classifyDowntime(item);
                  const areaName = RESPONSIBILITY_AREAS[item.responsibilityArea] ?? 'Workshop Operations';
                  return (
                    <tr key={item.id}>
                      <td>
                        {eq ? (
                          <Link href={`/dashboard/assets/${eq.id}`} style={{ fontWeight: 600, color: 'var(--text-primary)', textDecoration: 'none' }}>
                            {eq.fleetNumber ? `${eq.fleetNumber} — ` : ''}{eq.name}
                          </Link>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>Unlinked Equipment</span>
                        )}
                        {item.notes && (
                          <div style={{ fontSize: 11.5, color: 'var(--text-muted)', maxWidth: 220, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={item.notes}>
                            {item.notes}
                          </div>
                        )}
                      </td>
                      <td><span className={`badge ${cls.cls}`}>{cls.label}</span></td>
                      <td>
                        <span className="badge badge-muted">{item.downtimeCategory?.name || 'General'}</span>
                      </td>
                      <td style={{ fontSize: 12.5, color: 'var(--text-secondary)' }}>{areaName}</td>
                      <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>{fmtDateTime(item.startTime)}</td>
                      <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>
                        {isActive ? <span style={{ color: 'var(--accent-rose)', fontWeight: 600 }}>Not yet restored</span> : fmtDateTime(item.endTime)}
                      </td>
                      <td style={{ fontWeight: 700, fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap', color: isActive ? 'var(--accent-rose)' : 'var(--text-primary)' }}>
                        {fmtDuration(item.durationMinutes, item.startTime, isActive)}
                      </td>
                      <td>
                        {job ? (
                          <Link href={`/dashboard/jobs/${job.id}`} className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                            #{job.jobNumber} <ExternalLink size={11} />
                          </Link>
                        ) : (
                          <span style={{ color: 'var(--text-muted)' }}>—</span>
                        )}
                        {item.jobTask?.name && (
                          <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{item.jobTask.name}</div>
                        )}
                      </td>
                      <td>
                        {isActive ? (
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                            <span className="badge badge-rose">Down</span>
                            <button type="button" className="btn btn-secondary btn-sm" style={{ fontSize: 11, minHeight: 26, padding: '2px 8px' }} onClick={() => handleRestore(item)}>
                              Mark Restored
                            </button>
                          </div>
                        ) : (
                          <span className="badge badge-green">Restored</span>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </ResponsiveTable>
        </div>
      </div>

      {/* Report Equipment Downtime Modal */}
      {showModal && (
        <div className="modal-overlay" onClick={() => setShowModal(false)}>
          <div className="modal-content" style={{ maxWidth: 500, padding: 24 }} onClick={e => e.stopPropagation()}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16 }}>
              <div>
                <h2 style={{ fontSize: 16, fontWeight: 700, color: 'var(--text-primary)', margin: 0, display: 'flex', alignItems: 'center', gap: 8 }}>
                  <AlertTriangle size={16} style={{ color: 'var(--accent-rose)' }} /> Log Equipment Downtime
                </h2>
                <p style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 2 }}>
                  Record an operational outage or delay linked to an active Job Card
                </p>
              </div>
              <button type="button" className="modal-close" onClick={() => setShowModal(false)}><X size={16} /></button>
            </div>

            <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Related Job Card & Equipment *</label>
                <select
                  className="form-select"
                  value={form.jobCardId}
                  onChange={e => setForm(f => ({ ...f, jobCardId: e.target.value, jobTaskId: '' }))}
                  required
                >
                  <option value="">Select open job card...</option>
                  {jobs.filter(j => j.status === 0 || j.status === 1 || j.status === 2 || j.status === 5).map((j: any) => (
                    <option key={j.id} value={j.id}>
                      #{j.jobNumber} — {j.equipment?.fleetNumber ? `${j.equipment.fleetNumber} · ` : ''}{j.equipment?.name || 'Equipment'}
                    </option>
                  ))}
                </select>
              </div>

              <div className="form-field">
                <label className="form-label">
                  Linked Job Task <span style={{ fontWeight: 400, color: 'var(--text-muted)' }}>(auto-selects first task if blank)</span>
                </label>
                <select className="form-select" value={form.jobTaskId} onChange={e => setForm(f => ({ ...f, jobTaskId: e.target.value }))}>
                  <option value="">
                    {form.jobCardId && tasks.length === 0 ? 'No tasks on this job card' : 'Auto-select first task…'}
                  </option>
                  {tasks.map((tk: any) => (
                    <option key={tk.id} value={tk.id}>{tk.name || tk.description || `Task #${tk.id}`}</option>
                  ))}
                </select>
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                <div className="form-field">
                  <label className="form-label">Reason / Category *</label>
                  <select
                    className="form-select"
                    value={form.downtimeCategoryId}
                    onChange={e => setForm(f => ({ ...f, downtimeCategoryId: e.target.value }))}
                    required
                  >
                    <option value="">Select category…</option>
                    {categories.map((c: any) => <option key={c.id} value={c.id}>{c.name}</option>)}
                  </select>
                </div>

                <div className="form-field">
                  <label className="form-label">Responsible Area *</label>
                  <select
                    className="form-select"
                    value={form.responsibilityArea}
                    onChange={e => setForm(f => ({ ...f, responsibilityArea: e.target.value }))}
                  >
                    {Object.entries(RESPONSIBILITY_AREAS).map(([k, label]) => (
                      <option key={k} value={k}>{label}</option>
                    ))}
                  </select>
                </div>
              </div>

              <div className="form-field">
                <label className="form-label">Reported Start Time <span style={{ fontWeight: 400, color: 'var(--text-muted)' }}>(defaults to now)</span></label>
                <input
                  className="form-input"
                  type="datetime-local"
                  value={form.startTime}
                  onChange={e => setForm(f => ({ ...f, startTime: e.target.value }))}
                />
              </div>

              <div className="form-field">
                <label className="form-label">Event Details / Notes</label>
                <textarea
                  className="form-textarea"
                  rows={3}
                  value={form.notes}
                  onChange={e => setForm(f => ({ ...f, notes: e.target.value }))}
                  placeholder="Describe the fault, parts delay, or reason equipment is out of service…"
                />
              </div>

              {err && <div style={{ color: 'var(--accent-rose)', fontSize: 12.5 }}>{err}</div>}

              <div style={{ display: 'flex', gap: 8, justifyContent: 'flex-end', marginTop: 4 }}>
                <button type="button" className="btn btn-secondary" onClick={() => { setShowModal(false); setErr(''); }}>Cancel</button>
                <button type="submit" className="btn btn-danger-solid" disabled={saving || !form.downtimeCategoryId}>
                  {saving ? 'Logging…' : 'Log Equipment Downtime'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
