'use client';

import { useState, useEffect, useCallback, useMemo } from 'react';
import Link from 'next/link';
import {
  Users, Clock, CheckCircle2, Search, ChevronDown, RefreshCw, Wrench,
  PauseCircle, PlayCircle, Info, ExternalLink, ListChecks
} from 'lucide-react';
import { jobCardsApi, jobTasksApi, referenceDataApi, intelligenceApi } from '@/lib/api';
import ResponsiveTable from '@/components/ResponsiveTable';
import { useDictionary } from '@/lib/DictionaryContext';

interface LabourTaskLog {
  taskId: number;
  jobCardId: number;
  jobNumber: string;
  jobDescription: string;
  jobStatus: string;
  equipmentId: number;
  equipmentName: string;
  fleetNumber?: string | null;
  taskName: string;
  taskStatus: string;
  isCompleted: boolean;
  technicianId?: string | null;
  technicianName: string;
  startTime?: string | null;
  endTime?: string | null;
  plannedStartDate?: string | null;
  estimatedDurationMinutes: number;
  loggedDurationMinutes: number;
  pauseCount: number;
  pausedMinutes: number;
  isCurrentlyPaused: boolean;
  lastPausedAt?: string | null;
  lastResumedAt?: string | null;
  delayReason?: string | null;
}

interface Job {
  id: number;
  jobNumber: string;
  description: string;
  status: number;
  scheduledStartDate?: string | null;
  actualStartDate?: string | null;
  actualEndDate?: string | null;
  assignedTechnician?: { id: string; firstName?: string; lastName?: string; userName: string } | null;
  equipment?: { id: number; name: string; fleetNumber?: string };
  estimatedLaborHours?: number;
}

interface Technician {
  id: string;
  firstName?: string;
  lastName?: string;
  userName: string;
}

interface TechSummaryRow {
  id: string;
  name: string;
  jobs: Job[];
  tasks: LabourTaskLog[];
  completedJobs: number;
  inProgressJobs: number;
  scheduledJobs: number;
  loggedMinutes: number;
  estimatedMinutes: number;
  pausedMinutes: number;
  activePausedCount: number;
  utilPct: number | null;
}

function techDisplayName(t?: { firstName?: string; lastName?: string; userName: string } | null) {
  if (!t) return 'Unassigned';
  return `${t.firstName ?? ''} ${t.lastName ?? ''}`.trim() || t.userName;
}

function fmtMins(mins: number | null | undefined): string {
  const m = Math.max(0, Math.round(mins || 0));
  if (m === 0) return '0m';
  const h = Math.floor(m / 60);
  const r = m % 60;
  if (h === 0) return `${r}m`;
  if (r === 0) return `${h}h`;
  return `${h}h ${r}m`;
}

function fmtDateTime(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
}

const JOB_STATUS_BADGE: Record<number, { label: string; cls: string }> = {
  0: { label: 'Unscheduled', cls: 'badge-muted' },
  1: { label: 'Scheduled',   cls: 'badge-amber' },
  2: { label: 'In Progress', cls: 'badge-blue' },
  3: { label: 'Completed',   cls: 'badge-green' },
  4: { label: 'Cancelled',   cls: 'badge-rose' },
  5: { label: 'On Hold',     cls: 'badge-amber' },
};

function taskStatusBadge(status: string, paused: boolean): { label: string; cls: string } {
  if (paused) return { label: 'Paused', cls: 'badge-amber' };
  const s = (status || '').toLowerCase();
  if (s === 'completed') return { label: 'Completed', cls: 'badge-green' };
  if (s === 'inprogress' || s === 'in progress') return { label: 'In Progress', cls: 'badge-blue' };
  if (s === 'blocked') return { label: 'Blocked', cls: 'badge-rose' };
  if (s === 'ready') return { label: 'Ready', cls: 'badge-blue' };
  return { label: 'Pending', cls: 'badge-muted' };
}

const PERIOD_DAYS: Record<string, number> = { '7d': 7, '30d': 30, '90d': 90 };

function TechExpandableRow({ row }: { row: TechSummaryRow }) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <tr style={{ cursor: 'pointer' }} onClick={() => setOpen(o => !o)}>
        <td>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <div className="avatar" style={{ width: 30, height: 30, fontSize: 11.5 }}>
              {row.name[0]?.toUpperCase() ?? '?'}
            </div>
            <div>
              <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)' }}>{row.name}</div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>
                {row.jobs.length} job{row.jobs.length !== 1 ? 's' : ''} · {row.tasks.length} task{row.tasks.length !== 1 ? 's' : ''}
              </div>
            </div>
          </div>
        </td>
        <td><span className="badge badge-green">{row.completedJobs}</span></td>
        <td><span className="badge badge-blue">{row.inProgressJobs}</span></td>
        <td><span className="badge badge-amber">{row.scheduledJobs}</span></td>
        <td style={{ fontWeight: 700, color: 'var(--text-primary)', fontVariantNumeric: 'tabular-nums' }}>
          {fmtMins(row.loggedMinutes)}
        </td>
        <td style={{ color: 'var(--text-secondary)', fontVariantNumeric: 'tabular-nums' }}>
          {row.estimatedMinutes > 0 ? fmtMins(row.estimatedMinutes) : '—'}
        </td>
        <td style={{ fontVariantNumeric: 'tabular-nums' }}>
          {row.activePausedCount > 0 ? (
            <span className="badge badge-amber">{row.activePausedCount} Paused ({fmtMins(row.pausedMinutes)})</span>
          ) : row.pausedMinutes > 0 ? (
            <span style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{fmtMins(row.pausedMinutes)}</span>
          ) : (
            <span style={{ color: 'var(--text-muted)' }}>None</span>
          )}
        </td>
        <td style={{ fontVariantNumeric: 'tabular-nums', fontWeight: 600, color: 'var(--text-secondary)' }}>
          {row.utilPct !== null ? `${row.utilPct}%` : '—'}
        </td>
        <td>
          <ChevronDown
            size={14}
            style={{
              color: 'var(--text-muted)',
              transition: 'transform 0.16s ease',
              transform: open ? 'rotate(180deg)' : 'rotate(0deg)',
            }}
          />
        </td>
      </tr>

      {open && (
        <tr>
          <td colSpan={9} style={{ background: 'var(--bg-secondary)', padding: 14 }}>
            {row.tasks.length > 0 ? (
              <div style={{ overflowX: 'auto' }}>
                <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-secondary)', marginBottom: 8, textTransform: 'uppercase', letterSpacing: '0.04em' }}>
                  Assigned Workshop Tasks & Labour Logs ({row.tasks.length})
                </div>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Job Card</th>
                      <th>Assigned Task</th>
                      <th>Start Time</th>
                      <th>End Time</th>
                      <th>Paused / Resumed</th>
                      <th>Logged / Est.</th>
                      <th>Task Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    {row.tasks.map((task) => {
                      const sb = taskStatusBadge(task.taskStatus, task.isCurrentlyPaused);
                      return (
                        <tr key={task.taskId}>
                          <td>
                            <Link href={`/dashboard/jobs/${task.jobCardId}`} className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                              #{task.jobNumber}
                            </Link>
                            <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{task.equipmentName}</div>
                          </td>
                          <td style={{ fontWeight: 500, color: 'var(--text-primary)' }}>{task.taskName}</td>
                          <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>{fmtDateTime(task.startTime)}</td>
                          <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>{fmtDateTime(task.endTime)}</td>
                          <td style={{ fontSize: 12 }}>
                            {task.pauseCount > 0 ? (
                              <div>
                                <span style={{ fontWeight: 600, color: task.isCurrentlyPaused ? '#B45309' : 'var(--text-secondary)' }}>
                                  {task.pauseCount} pause{task.pauseCount !== 1 ? 's' : ''} ({fmtMins(task.pausedMinutes)})
                                </span>
                                {task.lastResumedAt && !task.isCurrentlyPaused && (
                                  <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>Resumed {fmtDateTime(task.lastResumedAt)}</div>
                                )}
                              </div>
                            ) : (
                              <span style={{ color: 'var(--text-muted)' }}>—</span>
                            )}
                          </td>
                          <td style={{ fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' }}>
                            <strong>{fmtMins(task.loggedDurationMinutes)}</strong>
                            <span style={{ color: 'var(--text-muted)', fontSize: 11.5 }}>
                              {' '}/ {task.estimatedDurationMinutes > 0 ? fmtMins(task.estimatedDurationMinutes) : '—'}
                            </span>
                          </td>
                          <td><span className={`badge ${sb.cls}`}>{sb.label}</span></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            ) : row.jobs.length > 0 ? (
              <div style={{ overflowX: 'auto' }}>
                <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-secondary)', marginBottom: 8, textTransform: 'uppercase', letterSpacing: '0.04em' }}>
                  Assigned Job Cards ({row.jobs.length} — no task breakdown logged yet)
                </div>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Job Card</th>
                      <th>Description</th>
                      <th>Equipment</th>
                      <th>Status</th>
                      <th>Actual Start</th>
                      <th>Est. Labour</th>
                    </tr>
                  </thead>
                  <tbody>
                    {row.jobs.map((job) => {
                      const jb = JOB_STATUS_BADGE[job.status] ?? JOB_STATUS_BADGE[0];
                      return (
                        <tr key={job.id}>
                          <td>
                            <Link href={`/dashboard/jobs/${job.id}`} className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                              #{job.jobNumber}
                            </Link>
                          </td>
                          <td style={{ maxWidth: 260, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{job.description}</td>
                          <td style={{ color: 'var(--text-secondary)' }}>{job.equipment?.name ?? '—'}</td>
                          <td><span className={`badge ${jb.cls}`}>{jb.label}</span></td>
                          <td style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{fmtDateTime(job.actualStartDate ?? job.scheduledStartDate)}</td>
                          <td style={{ fontWeight: 600, fontVariantNumeric: 'tabular-nums' }}>
                            {job.estimatedLaborHours && job.estimatedLaborHours > 0 ? `${job.estimatedLaborHours}h` : '—'}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            ) : (
              <div style={{ fontSize: 12.5, color: 'var(--text-muted)', textAlign: 'center', padding: '12px 0' }}>
                No jobs or workshop tasks assigned in this period.
              </div>
            )}
          </td>
        </tr>
      )}
    </>
  );
}

export default function LabourAndTimePage() {
  const [jobs, setJobs] = useState<Job[]>([]);
  const [labourLogs, setLabourLogs] = useState<LabourTaskLog[]>([]);
  const [technicians, setTechnicians] = useState<Technician[]>([]);
  const [utilData, setUtilData] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [period, setPeriod] = useState('30d');
  const [viewMode, setViewMode] = useState<'ledger' | 'technicians'>('ledger');
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const { t } = useDictionary();

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const days = PERIOD_DAYS[period] ?? 30;
      const [j, logs, techs, u] = await Promise.all([
        jobCardsApi.getAll(),
        jobTasksApi.getLabourLog(days).catch(() => []),
        referenceDataApi.getTechnicians(),
        intelligenceApi.getTechnicianUtilization(days).catch(() => []),
      ]);
      setJobs(Array.isArray(j) ? j : []);
      setLabourLogs(Array.isArray(logs) ? logs : []);
      setTechnicians(Array.isArray(techs) ? techs : []);
      setUtilData(Array.isArray(u) ? u : []);
    } catch {
      // keep existing state cleanly
    } finally {
      setLoading(false);
    }
  }, [period]);

  useEffect(() => { load(); }, [load]);

  const techRows: TechSummaryRow[] = useMemo(() => {
    return technicians
      .map((tech) => {
        const name = techDisplayName(tech);
        const techJobs = jobs.filter(j => j.assignedTechnician?.id === tech.id);
        const techTasks = labourLogs.filter(l => l.technicianId === tech.id);
        const loggedMinutes = techTasks.reduce((s, l) => s + (l.loggedDurationMinutes || 0), 0);
        const taskEstMins = techTasks.reduce((s, l) => s + (l.estimatedDurationMinutes || 0), 0);
        const jobEstMins = techJobs.reduce((s, j) => s + Math.round((j.estimatedLaborHours || 0) * 60), 0);
        const estimatedMinutes = taskEstMins > 0 ? taskEstMins : jobEstMins;
        const pausedMinutes = techTasks.reduce((s, l) => s + (l.pausedMinutes || 0), 0);
        const activePausedCount = techTasks.filter(l => l.isCurrentlyPaused).length;

        const utilRecord = utilData.find((u: any) =>
          u.technicianId === tech.id ||
          (u.technicianName && name.toLowerCase().includes(String(u.technicianName).toLowerCase()))
        );
        const rawUtil = utilRecord?.utilizationPercent ?? utilRecord?.utilizationPercentage;
        const utilPct = rawUtil !== undefined && rawUtil !== null ? Math.round(Number(rawUtil)) : null;

        return {
          id: tech.id,
          name,
          jobs: techJobs,
          tasks: techTasks,
          completedJobs: techJobs.filter(j => j.status === 3).length,
          inProgressJobs: techJobs.filter(j => j.status === 2).length,
          scheduledJobs: techJobs.filter(j => j.status === 1).length,
          loggedMinutes,
          estimatedMinutes,
          pausedMinutes,
          activePausedCount,
          utilPct,
        };
      })
      .filter(r => !search || r.name.toLowerCase().includes(search.toLowerCase()))
      .sort((a, b) => b.loggedMinutes - a.loggedMinutes || b.jobs.length - a.jobs.length);
  }, [technicians, jobs, labourLogs, utilData, search]);

  const filteredLogs = useMemo(() => {
    const q = search.trim().toLowerCase();
    return labourLogs.filter((l) => {
      if (statusFilter === 'Paused' && !l.isCurrentlyPaused) return false;
      if (statusFilter === 'InProgress' && (l.isCompleted || l.isCurrentlyPaused || l.taskStatus.toLowerCase() !== 'inprogress')) return false;
      if (statusFilter === 'Completed' && !l.isCompleted) return false;
      if (statusFilter === 'Pending' && (l.isCompleted || l.isCurrentlyPaused || l.taskStatus.toLowerCase() === 'inprogress')) return false;
      if (!q) return true;
      return (
        l.technicianName.toLowerCase().includes(q) ||
        l.jobNumber.toLowerCase().includes(q) ||
        l.taskName.toLowerCase().includes(q) ||
        l.equipmentName.toLowerCase().includes(q)
      );
    });
  }, [labourLogs, search, statusFilter]);

  const totalLoggedMinutes = labourLogs.reduce((s, l) => s + (l.loggedDurationMinutes || 0), 0);
  const totalPausedMinutes = labourLogs.reduce((s, l) => s + (l.pausedMinutes || 0), 0);
  const activePausedTasks = labourLogs.filter(l => l.isCurrentlyPaused).length;
  const completedTasksCount = labourLogs.filter(l => l.isCompleted).length;
  const unassignedJobs = jobs.filter(j => !j.assignedTechnician && j.status !== 3 && j.status !== 4);

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* Header */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h1 className="page-title" style={{ margin: 0 }}>Labour & Time</h1>
          <p className="page-subtitle" style={{ marginTop: 4 }}>
            Supervisor visibility into {t('Technicians', 'technician').toLowerCase()} workshop labour hours logged against Job Cards and assigned tasks
          </p>
        </div>
        <div style={{ display: 'flex', gap: 6, alignItems: 'center', flexWrap: 'wrap' }}>
          {Object.keys(PERIOD_DAYS).map(p => (
            <button
              key={p}
              type="button"
              className={`btn btn-sm ${period === p ? 'btn-primary' : 'btn-secondary'}`}
              onClick={() => setPeriod(p)}
            >
              {p}
            </button>
          ))}
          <button type="button" className="btn btn-secondary btn-sm" onClick={load} disabled={loading}>
            <RefreshCw size={13} style={{ animation: loading ? 'spin 1s linear infinite' : 'none' }} /> Refresh
          </button>
        </div>
      </div>

      {/* Scope Clarification Callout */}
      <div style={{
        display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap',
        padding: '10px 14px', borderRadius: 10, background: '#EFF6FF', border: '1px solid #BFDBFE',
        color: '#1E3A8A', fontSize: 12.5,
      }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <Info size={15} style={{ color: '#2563EB', flexShrink: 0 }} />
          <span>
            <strong>Workshop Labour Tracking:</strong> Shows technician labour time recorded directly on Job Card tasks (start, end, pause/resume intervals, and logged duration). Distinct from employee HR attendance and equipment operating hours.
          </span>
        </div>
        <Link href="/dashboard/downtime" style={{ fontSize: 12, fontWeight: 600, color: '#1D4ED8', textDecoration: 'none', whiteSpace: 'nowrap' }}>
          View Equipment Downtime →
        </Link>
      </div>

      {/* KPI Strip */}
      <div className="stats-grid-4">
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Logged Labour Duration</div>
              <div className="stat-value" style={{ color: 'var(--accent-blue)' }}>
                {loading ? '…' : fmtMins(totalLoggedMinutes)}
              </div>
              <div className="stat-change">{labourLogs.length} tracked workshop tasks</div>
            </div>
            <Clock size={18} style={{ color: 'var(--accent-blue)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Tasks Completed</div>
              <div className="stat-value" style={{ color: 'var(--accent-emerald)' }}>
                {loading ? '…' : completedTasksCount}
              </div>
              <div className="stat-change">of {labourLogs.length} tasks in period</div>
            </div>
            <CheckCircle2 size={18} style={{ color: 'var(--accent-emerald)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Paused Work / Delays</div>
              <div className="stat-value" style={{ color: activePausedTasks > 0 ? 'var(--accent-amber)' : 'var(--text-primary)' }}>
                {loading ? '…' : fmtMins(totalPausedMinutes)}
              </div>
              <div className="stat-change">
                {activePausedTasks > 0 ? `${activePausedTasks} task(s) currently paused` : 'No active task pauses'}
              </div>
            </div>
            <PauseCircle size={18} style={{ color: 'var(--accent-amber)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Active {t('Technicians', 'Technicians')}</div>
              <div className="stat-value">
                {loading ? '…' : techRows.filter(r => r.inProgressJobs > 0 || r.tasks.some(tk => !tk.isCompleted)).length}
              </div>
              <div className="stat-change">{technicians.length} total · {unassignedJobs.length} unassigned jobs</div>
            </div>
            <Users size={18} style={{ color: 'var(--text-secondary)' }} />
          </div>
        </div>
      </div>

      {/* View Switcher + Filter Toolbar */}
      <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
        <div style={{
          padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10,
        }}>
          <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
            <button
              type="button"
              className={`btn btn-sm ${viewMode === 'ledger' ? 'btn-primary' : 'btn-secondary'}`}
              onClick={() => setViewMode('ledger')}
            >
              <ListChecks size={13} /> Task Labour Ledger ({labourLogs.length})
            </button>
            <button
              type="button"
              className={`btn btn-sm ${viewMode === 'technicians' ? 'btn-primary' : 'btn-secondary'}`}
              onClick={() => setViewMode('technicians')}
            >
              <Users size={13} /> By Technician ({techRows.length})
            </button>
          </div>

          <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
            {viewMode === 'ledger' && (
              <select
                className="form-select"
                style={{ width: 'auto', minHeight: 32, padding: '4px 10px', fontSize: 12.5 }}
                value={statusFilter}
                onChange={e => setStatusFilter(e.target.value)}
              >
                <option value="All">All Task Statuses</option>
                <option value="InProgress">In Progress</option>
                <option value="Paused">Paused</option>
                <option value="Pending">Pending / Ready</option>
                <option value="Completed">Completed</option>
              </select>
            )}
            <div style={{ position: 'relative' }}>
              <Search size={13} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
              <input
                className="search-input"
                placeholder="Search technician, job #, task..."
                value={search}
                onChange={e => setSearch(e.target.value)}
                style={{ paddingLeft: 30, height: 32, fontSize: 12.5, width: 220 }}
              />
            </div>
          </div>
        </div>

        {loading ? (
          <div style={{ padding: 40, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>Loading workshop labour records…</div>
        ) : viewMode === 'ledger' ? (
          filteredLogs.length === 0 ? (
            <div style={{ padding: 40, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              No task labour logs match the selected period and filter. Labour entries appear automatically as technicians work on Job Card tasks.
            </div>
          ) : (
            <div style={{ overflowX: 'auto' }}>
              <ResponsiveTable>
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Technician</th>
                      <th>Job Card & Asset</th>
                      <th>Assigned Task</th>
                      <th>Start Time</th>
                      <th>End Time</th>
                      <th>Paused / Resumed</th>
                      <th>Logged Duration</th>
                      <th>Task Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    {filteredLogs.map((entry) => {
                      const sb = taskStatusBadge(entry.taskStatus, entry.isCurrentlyPaused);
                      return (
                        <tr key={entry.taskId}>
                          <td style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{entry.technicianName}</td>
                          <td>
                            <Link href={`/dashboard/jobs/${entry.jobCardId}`} style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none', display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                              #{entry.jobNumber} <ExternalLink size={11} />
                            </Link>
                            <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>
                              {entry.fleetNumber ? `${entry.fleetNumber} · ` : ''}{entry.equipmentName}
                            </div>
                          </td>
                          <td style={{ maxWidth: 220 }}>
                            <div style={{ fontWeight: 500, color: 'var(--text-primary)' }}>{entry.taskName}</div>
                            {entry.delayReason && (
                              <div style={{ fontSize: 11, color: '#B45309' }}>Delay: {entry.delayReason}</div>
                            )}
                          </td>
                          <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>{fmtDateTime(entry.startTime)}</td>
                          <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>{fmtDateTime(entry.endTime)}</td>
                          <td style={{ fontSize: 12 }}>
                            {entry.pauseCount > 0 ? (
                              <div>
                                <span style={{ display: 'inline-flex', alignItems: 'center', gap: 4, fontWeight: 600, color: entry.isCurrentlyPaused ? '#B45309' : 'var(--text-secondary)' }}>
                                  {entry.isCurrentlyPaused ? <PauseCircle size={12} /> : <PlayCircle size={12} />}
                                  {entry.pauseCount}× ({fmtMins(entry.pausedMinutes)})
                                </span>
                                {entry.lastResumedAt && !entry.isCurrentlyPaused && (
                                  <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>Resumed {fmtDateTime(entry.lastResumedAt)}</div>
                                )}
                              </div>
                            ) : (
                              <span style={{ color: 'var(--text-muted)' }}>No pauses</span>
                            )}
                          </td>
                          <td style={{ fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' }}>
                            <strong style={{ color: 'var(--text-primary)' }}>{fmtMins(entry.loggedDurationMinutes)}</strong>
                            {entry.estimatedDurationMinutes > 0 && (
                              <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>Est. {fmtMins(entry.estimatedDurationMinutes)}</div>
                            )}
                          </td>
                          <td><span className={`badge ${sb.cls}`}>{sb.label}</span></td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </ResponsiveTable>
            </div>
          )
        ) : techRows.length === 0 ? (
          <div style={{ padding: 40, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
            No technicians found.
          </div>
        ) : (
          <div style={{ overflowX: 'auto' }}>
            <ResponsiveTable>
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Technician (click to inspect tasks)</th>
                    <th>Completed Jobs</th>
                    <th>In Progress</th>
                    <th>Scheduled</th>
                    <th>Logged Labour</th>
                    <th>Est. Labour</th>
                    <th>Paused Time</th>
                    <th>Utilization</th>
                    <th />
                  </tr>
                </thead>
                <tbody>
                  {techRows.map(row => <TechExpandableRow key={row.id} row={row} />)}
                </tbody>
              </table>
            </ResponsiveTable>
          </div>
        )}
      </div>

      {/* Unassigned Backlog Jobs */}
      {unassignedJobs.length > 0 && (
        <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <div>
              <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Unassigned Workshop Jobs ({unassignedJobs.length})</div>
              <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Open job cards without a primary technician assigned for labour execution</div>
            </div>
            <Link href="/dashboard/planning" className="btn btn-secondary btn-sm">Assign in Planner →</Link>
          </div>
          <div style={{ overflowX: 'auto' }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Job Card</th>
                  <th>Description</th>
                  <th>Equipment</th>
                  <th>Status</th>
                  <th>Scheduled Start</th>
                </tr>
              </thead>
              <tbody>
                {unassignedJobs.map(job => {
                  const jb = JOB_STATUS_BADGE[job.status] ?? JOB_STATUS_BADGE[0];
                  return (
                    <tr key={job.id}>
                      <td>
                        <Link href={`/dashboard/jobs/${job.id}`} className="mono" style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                          #{job.jobNumber}
                        </Link>
                      </td>
                      <td style={{ maxWidth: 280, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{job.description}</td>
                      <td style={{ color: 'var(--text-secondary)' }}>{job.equipment?.name ?? '—'}</td>
                      <td><span className={`badge ${jb.cls}`}>{jb.label}</span></td>
                      <td style={{ fontSize: 12, color: 'var(--text-secondary)' }}>{fmtDateTime(job.scheduledStartDate)}</td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      <style>{`@keyframes spin{to{transform:rotate(360deg)}}`}</style>
    </div>
  );
}
