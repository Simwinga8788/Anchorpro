'use client';

import { useState, useEffect, useCallback } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import {
  CalendarDays, ChevronLeft, ChevronRight, Clock, Wrench, RefreshCw,
  Search, User, AlertTriangle, Warehouse, Users, GanttChartSquare,
  ListChecks, ShieldAlert, Package, History, Plus, X, Award, Edit3
} from 'lucide-react';
import { planningApi, workshopApi } from '@/lib/api';
import { parseApiError } from '@/lib/equipmentMeta';
import { useAuth } from '@/lib/AuthContext';
import { useToast } from '@/components/ui/ToastProvider';
import { PRODUCTION_STAGES, MATERIAL_READINESS_BADGES } from '@/components/JobExecutionPanel';
import ResponsiveTable from '@/components/ResponsiveTable';

const STATUS_MAP: Record<number, { label: string; badge: string; color: string }> = {
  0: { label: 'Unscheduled', badge: 'badge-muted', color: '#64748b' },
  1: { label: 'Scheduled',   badge: 'badge-amber', color: '#d97706' },
  2: { label: 'In Progress', badge: 'badge-blue',  color: '#2563eb' },
  3: { label: 'Completed',   badge: 'badge-green', color: '#059669' },
  4: { label: 'Cancelled',   badge: 'badge-rose',  color: '#e11d48' },
  5: { label: 'On Hold',     badge: 'badge-amber', color: '#d97706' },
};

const PRIORITY_COLORS: Record<number, { label: string; color: string; badge: string }> = {
  0: { label: 'Low',      color: '#64748b', badge: 'badge-muted' },
  1: { label: 'Normal',   color: '#2563eb', badge: 'badge-blue' },
  2: { label: 'High',     color: '#d97706', badge: 'badge-amber' },
  3: { label: 'Critical', color: '#e11d48', badge: 'badge-rose' },
};

const PROFICIENCY_LABELS: Record<number, string> = {
  1: 'Apprentice', 2: 'Qualified', 3: 'Senior', 4: 'Lead Specialist',
};

const DAYS = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
const MONTHS = ['January','February','March','April','May','June','July','August','September','October','November','December'];

type PlanView = 'gantt' | 'bays' | 'technicians' | 'calendar' | 'queue';

function addDays(date: Date, delta: number) {
  const d = new Date(date);
  d.setDate(d.getDate() + delta);
  return d;
}

export default function PlanningPage() {
  const router = useRouter();
  const { hasRole } = useAuth();
  const toast = useToast();
  const canPlan = hasRole('Admin', 'Supervisor', 'Planner');

  const [view, setView] = useState<PlanView>('gantt');
  const [windowAnchor, setWindowAnchor] = useState(() => {
    const d = new Date();
    d.setHours(0, 0, 0, 0);
    return addDays(d, -1);
  });
  const [windowDays, setWindowDays] = useState(14);
  const [calMonth, setCalMonth] = useState(() => {
    const d = new Date();
    return new Date(d.getFullYear(), d.getMonth(), 1);
  });

  const [overview, setOverview] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [bayFilter, setBayFilter] = useState('');
  const [techFilter, setTechFilter] = useState('');
  const [showConflictsPanel, setShowConflictsPanel] = useState(false);

  // Reschedule modal
  const [rescheduleJob, setRescheduleJob] = useState<any>(null);
  const [resForm, setResForm] = useState({
    scheduledStartDate: '',
    scheduledEndDate: '',
    workshopBayId: '',
    assignedTechnicianId: '',
    estimatedLaborHours: '',
    reason: '',
  });
  const [revisions, setRevisions] = useState<any[]>([]);
  const [saving, setSaving] = useState(false);

  // Add Skill modal
  const [skillTarget, setSkillTarget] = useState<any>(null);
  const [skillForm, setSkillForm] = useState({ skillName: '', proficiencyLevel: '3', certificationNumber: '' });

  // Edit Shift modal
  const [shiftTarget, setShiftTarget] = useState<any>(null);
  const [shiftForm, setShiftForm] = useState({ shiftName: 'Day Shift', workingDaysCsv: 'Mon,Tue,Wed,Thu,Fri', startTime: '07:30', endTime: '16:30', dailyCapacityHours: '8' });

  const loadOverview = useCallback(async () => {
    setLoading(true);
    try {
      const from = windowAnchor.toISOString();
      const to = addDays(windowAnchor, windowDays).toISOString();
      const data = await planningApi.getOverview(from, to);
      setOverview(data);
    } catch (err) {
      console.error('Failed to load production planning overview', err);
    } finally {
      setLoading(false);
    }
  }, [windowAnchor, windowDays]);

  useEffect(() => { loadOverview(); }, [loadOverview]);

  const openRescheduleModal = async (job: any) => {
    setRescheduleJob(job);
    const defaultStart = job.scheduledStartDate
      ? job.scheduledStartDate.slice(0, 16)
      : new Date().toISOString().slice(0, 11) + '08:00';
    const defaultEnd = job.scheduledEndDate
      ? job.scheduledEndDate.slice(0, 16)
      : new Date(Date.now() + 8 * 3600 * 1000).toISOString().slice(0, 11) + '16:00';
    setResForm({
      scheduledStartDate: defaultStart,
      scheduledEndDate: defaultEnd,
      workshopBayId: job.workshopBayId ? String(job.workshopBayId) : '',
      assignedTechnicianId: job.assignedTechnicianId || '',
      estimatedLaborHours: String(job.estimatedLaborHours ?? 4),
      reason: '',
    });
    setRevisions([]);
    try {
      const revs = await planningApi.getRevisions(job.id);
      setRevisions(revs || []);
    } catch {}
  };

  const handleRescheduleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!rescheduleJob) return;
    setSaving(true);
    try {
      await planningApi.rescheduleJob(rescheduleJob.id, {
        scheduledStartDate: resForm.scheduledStartDate ? new Date(resForm.scheduledStartDate).toISOString() : null,
        scheduledEndDate: resForm.scheduledEndDate ? new Date(resForm.scheduledEndDate).toISOString() : null,
        workshopBayId: resForm.workshopBayId ? parseInt(resForm.workshopBayId) : null,
        assignedTechnicianId: resForm.assignedTechnicianId || null,
        estimatedLaborHours: resForm.estimatedLaborHours !== '' ? parseFloat(resForm.estimatedLaborHours) : undefined,
        reason: resForm.reason || 'Schedule adjusted on Production Planner',
      });
      setRescheduleJob(null);
      await loadOverview();
      toast.success(`Rescheduled ${rescheduleJob.jobNumber} and logged revision.`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSaving(false);
    }
  };

  const handleSeedBays = async () => {
    setSaving(true);
    try {
      await workshopApi.seedStandardBays();
      await loadOverview();
      toast.success('Standard workshop bays initialized.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSaving(false);
    }
  };

  const handleAddSkill = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!skillTarget || !skillForm.skillName.trim()) return;
    setSaving(true);
    try {
      await planningApi.upsertSkill({
        technicianId: skillTarget.technicianId,
        skillName: skillForm.skillName.trim(),
        proficiencyLevel: parseInt(skillForm.proficiencyLevel) || 2,
        certificationNumber: skillForm.certificationNumber || null,
      });
      setSkillTarget(null);
      setSkillForm({ skillName: '', proficiencyLevel: '3', certificationNumber: '' });
      await loadOverview();
      toast.success('Technician skill saved.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSaving(false);
    }
  };

  const handleSaveShift = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!shiftTarget) return;
    setSaving(true);
    try {
      await planningApi.upsertShift({
        technicianId: shiftTarget.technicianId,
        shiftName: shiftForm.shiftName,
        workingDaysCsv: shiftForm.workingDaysCsv,
        startTime: shiftForm.startTime,
        endTime: shiftForm.endTime,
        dailyCapacityHours: parseFloat(shiftForm.dailyCapacityHours) || 8,
      });
      setShiftTarget(null);
      await loadOverview();
      toast.success('Technician shift capacity updated.');
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSaving(false);
    }
  };

  const handleCalendarDrop = async (jobId: number, dateStr: string) => {
    const job = (overview?.jobs || []).find((j: any) => j.id === jobId);
    if (!job || !canPlan) return;
    try {
      const start = new Date(`${dateStr}T08:00:00`);
      const durHours = job.estimatedLaborHours > 0 ? job.estimatedLaborHours : 8;
      const end = new Date(start.getTime() + durHours * 3600 * 1000);
      await planningApi.rescheduleJob(jobId, {
        scheduledStartDate: start.toISOString(),
        scheduledEndDate: end.toISOString(),
        workshopBayId: job.workshopBayId ?? null,
        assignedTechnicianId: job.assignedTechnicianId ?? null,
        reason: `Calendar drag-reschedule to ${dateStr}`,
      });
      await loadOverview();
      toast.success(`Scheduled ${job.jobNumber} for ${dateStr}.`);
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    }
  };

  const metrics = overview?.metrics || {};
  const conflicts: any[] = overview?.conflicts || [];
  const bays: any[] = overview?.bays || [];
  const technicians: any[] = overview?.technicians || [];
  const allJobs: any[] = overview?.jobs || [];

  const filteredJobs = allJobs.filter(j => {
    if (bayFilter && String(j.workshopBayId ?? '') !== bayFilter) return false;
    if (techFilter && j.assignedTechnicianId !== techFilter) return false;
    if (search.trim()) {
      const q = search.toLowerCase();
      if (
        !j.jobNumber?.toLowerCase().includes(q) &&
        !j.description?.toLowerCase().includes(q) &&
        !j.equipmentName?.toLowerCase().includes(q) &&
        !(j.customerName || '').toLowerCase().includes(q)
      ) return false;
    }
    return true;
  });

  // Gantt timeline days
  const ganttDays = Array.from({ length: windowDays }, (_, i) => addDays(windowAnchor, i));
  const windowStartMs = windowAnchor.getTime();
  const windowTotalMs = windowDays * 24 * 3600 * 1000;

  // Calendar grid helpers
  const calYear = calMonth.getFullYear();
  const calM = calMonth.getMonth();
  const firstDay = new Date(calYear, calM, 1).getDay();
  const daysInMonth = new Date(calYear, calM + 1, 0).getDate();
  const calCells: (Date | null)[] = [
    ...Array(firstDay).fill(null),
    ...Array.from({ length: daysInMonth }, (_, i) => new Date(calYear, calM, i + 1)),
  ];
  const todayStr = new Date().toISOString().slice(0, 10);

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }} className="animate-in">
      {/* ── Header ── */}
      <div className="page-header" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 12, marginBottom: 0 }}>
        <div>
          <h1 className="page-title">Workshop Production Planning &amp; Control</h1>
          <p className="page-subtitle">Gantt scheduling, workshop bay utilization, technician capacity, and live conflict control</p>
        </div>
        <div style={{ display: 'flex', gap: 8, alignItems: 'center', flexWrap: 'wrap' }}>
          {conflicts.length > 0 && (
            <button
              className="btn btn-sm"
              style={{ background: 'rgba(225,29,72,0.1)', color: 'var(--accent-rose)', border: '1px solid var(--accent-rose)', fontWeight: 600 }}
              onClick={() => setShowConflictsPanel(p => !p)}
            >
              <AlertTriangle size={13} /> {conflicts.length} Conflict{conflicts.length !== 1 ? 's' : ''}
            </button>
          )}
          <button className="btn btn-secondary btn-sm" onClick={loadOverview} disabled={loading}>
            <RefreshCw size={13} /> Refresh
          </button>
        </div>
      </div>

      {/* ── Production Pipeline KPI Strip ── */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(145px, 1fr))', gap: 10 }}>
        {[
          { label: 'Awaiting Planning', value: metrics.awaitingPlanningCount ?? 0, color: 'var(--text-secondary)' },
          { label: 'Ready to Execute',  value: metrics.readyForProductionCount ?? 0, color: 'var(--accent-emerald)' },
          { label: 'In Execution',      value: metrics.inProgressCount ?? 0, color: 'var(--accent-blue)' },
          { label: 'Awaiting Parts',    value: metrics.awaitingPartsCount ?? 0, color: 'var(--accent-amber)' },
          { label: 'QC / Rework',       value: metrics.awaitingQcOrReworkCount ?? 0, color: 'var(--accent-indigo)' },
          { label: 'Overdue Jobs',      value: metrics.overdueCount ?? 0, color: (metrics.overdueCount ?? 0) > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)' },
          { label: 'Backlog Hours',     value: `${metrics.totalBacklogHours ?? 0}h`, color: 'var(--text-primary)' },
        ].map(k => (
          <div key={k.label} className="stat-card" style={{ padding: '12px 14px' }}>
            <div className="stat-label" style={{ fontSize: 10.5 }}>{k.label}</div>
            <div className="stat-value" style={{ fontSize: 20, color: k.color, fontVariantNumeric: 'tabular-nums', marginTop: 4 }}>
              {loading ? '—' : k.value}
            </div>
          </div>
        ))}
      </div>

      {/* ── Active Conflicts Banner / Panel ── */}
      {showConflictsPanel && conflicts.length > 0 && (
        <div className="card" style={{ border: '1px solid var(--accent-rose)', background: 'rgba(225,29,72,0.03)', padding: 14 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 13.5, fontWeight: 700, color: 'var(--accent-rose)' }}>
              <AlertTriangle size={15} /> Active Resource &amp; Readiness Conflicts ({conflicts.length})
            </div>
            <button className="btn btn-ghost btn-sm" onClick={() => setShowConflictsPanel(false)}><X size={14} /></button>
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
            {conflicts.map((c, idx) => (
              <div key={idx} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10, padding: '8px 12px', background: 'var(--bg-elevated)', borderRadius: 6, border: '1px solid var(--border-subtle)', fontSize: 12.5 }}>
                <div>
                  <span className={`badge ${c.severity === 'critical' ? 'badge-rose' : 'badge-amber'}`} style={{ marginRight: 8 }}>{c.code.replace(/_/g, ' ')}</span>
                  <strong>{c.title}</strong> — <span style={{ color: 'var(--text-secondary)' }}>{c.message}</span>
                </div>
                {c.jobCardId && (
                  <Link href={`/dashboard/jobs/${c.jobCardId}`} className="btn btn-secondary btn-sm" style={{ fontSize: 11, whiteSpace: 'nowrap' }}>
                    Open Job
                  </Link>
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      {/* ── View Switcher + Filters ── */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
        <div style={{ display: 'flex', gap: 4, background: 'var(--bg-elevated)', border: '1px solid var(--border-subtle)', borderRadius: 8, padding: 3, flexWrap: 'wrap' }}>
          {[
            { id: 'gantt',       label: 'Gantt Timeline',     icon: <GanttChartSquare size={13} /> },
            { id: 'bays',        label: `Workshop Bays (${bays.length})`, icon: <Warehouse size={13} /> },
            { id: 'technicians', label: `Tech Capacity (${technicians.length})`, icon: <Users size={13} /> },
            { id: 'calendar',    label: 'Calendar',           icon: <CalendarDays size={13} /> },
            { id: 'queue',       label: 'Job Queue & Variance', icon: <ListChecks size={13} /> },
          ].map(tab => (
            <button
              key={tab.id}
              onClick={() => setView(tab.id as PlanView)}
              className={`btn btn-sm ${view === tab.id ? 'btn-primary' : 'btn-ghost'}`}
              style={{ display: 'inline-flex', alignItems: 'center', gap: 5 }}
            >
              {tab.icon} {tab.label}
            </button>
          ))}
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
          <div style={{ position: 'relative', width: 200 }}>
            <Search size={13} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
            <input className="search-input" style={{ width: '100%', paddingLeft: 30 }} placeholder="Search job or asset..." value={search} onChange={e => setSearch(e.target.value)} />
          </div>
          <select className="search-input" value={bayFilter} onChange={e => setBayFilter(e.target.value)}>
            <option value="">All Bays</option>
            {bays.map(b => <option key={b.id} value={b.id}>{b.code} — {b.name}</option>)}
          </select>
          <select className="search-input" value={techFilter} onChange={e => setTechFilter(e.target.value)}>
            <option value="">All Technicians</option>
            {technicians.map(t => <option key={t.technicianId} value={t.technicianId}>{t.technicianName}</option>)}
          </select>
        </div>
      </div>

      {/* ═══════════════════════════════════════════════════════════════════════
          VIEW 1: GANTT TIMELINE
      ═══════════════════════════════════════════════════════════════════════ */}
      {view === 'gantt' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
              <button className="btn btn-secondary btn-sm" onClick={() => setWindowAnchor(d => addDays(d, -7))}><ChevronLeft size={14} /></button>
              <span style={{ fontSize: 13, fontWeight: 700 }}>
                {windowAnchor.toLocaleDateString()} — {addDays(windowAnchor, windowDays - 1).toLocaleDateString()}
              </span>
              <button className="btn btn-secondary btn-sm" onClick={() => setWindowAnchor(d => addDays(d, 7))}><ChevronRight size={14} /></button>
              <button className="btn btn-ghost btn-sm" onClick={() => { const d = new Date(); d.setHours(0,0,0,0); setWindowAnchor(addDays(d, -1)); }}>Today</button>
            </div>
            <div style={{ display: 'flex', gap: 6 }}>
              {[7, 14, 30].map(d => (
                <button key={d} className={`btn btn-sm ${windowDays === d ? 'btn-primary' : 'btn-secondary'}`} onClick={() => setWindowDays(d)}>
                  {d === 7 ? 'Weekly' : d === 14 ? '2 Weeks' : 'Monthly'}
                </button>
              ))}
            </div>
          </div>

          <div style={{ overflowX: 'auto' }}>
            <div style={{ minWidth: 920 }}>
              {/* Timeline Header */}
              <div style={{ display: 'grid', gridTemplateColumns: '260px 1fr', borderBottom: '1px solid var(--border-default)', background: 'var(--bg-primary)' }}>
                <div style={{ padding: '8px 14px', fontSize: 11, fontWeight: 700, color: 'var(--text-muted)', textTransform: 'uppercase', borderRight: '1px solid var(--border-subtle)' }}>
                  Job Card · Asset · Bay
                </div>
                <div style={{ display: 'grid', gridTemplateColumns: `repeat(${windowDays}, 1fr)` }}>
                  {ganttDays.map((d, i) => {
                    const isToday = d.toISOString().slice(0, 10) === todayStr;
                    const isWknd = d.getDay() === 0 || d.getDay() === 6;
                    return (
                      <div key={i} style={{
                        padding: '6px 2px', textAlign: 'center', fontSize: 10.5, fontWeight: isToday ? 800 : 600,
                        color: isToday ? 'var(--accent-blue)' : 'var(--text-muted)',
                        background: isToday ? 'rgba(37,99,235,0.08)' : isWknd ? 'rgba(15,23,42,0.03)' : 'transparent',
                        borderRight: '1px solid var(--border-subtle)',
                      }}>
                        <div>{DAYS[d.getDay()]}</div>
                        <div style={{ fontVariantNumeric: 'tabular-nums' }}>{d.getDate()}/{d.getMonth() + 1}</div>
                      </div>
                    );
                  })}
                </div>
              </div>

              {/* Rows */}
              {filteredJobs.filter(j => j.status !== 4).length === 0 ? (
                <div style={{ padding: 40, textAlign: 'center', color: 'var(--text-muted)' }}>No jobs match your filters.</div>
              ) : filteredJobs.filter(j => j.status !== 4).map(job => {
                const st = STATUS_MAP[job.status] ?? STATUS_MAP[0];
                const mat = MATERIAL_READINESS_BADGES[job.materialReadiness ?? 0] ?? MATERIAL_READINESS_BADGES[0];
                const hasConflict = (job.conflictCodes || []).length > 0;

                let barLeftPct = 0;
                let barWidthPct = 0;
                let showBar = false;
                if (job.scheduledStartDate) {
                  const sMs = new Date(job.scheduledStartDate).getTime();
                  const eMs = job.scheduledEndDate
                    ? new Date(job.scheduledEndDate).getTime()
                    : sMs + Math.max(4, job.estimatedLaborHours || 8) * 3600 * 1000;
                  const clampedS = Math.max(windowStartMs, sMs);
                  const clampedE = Math.min(windowStartMs + windowTotalMs, Math.max(eMs, sMs + 4 * 3600 * 1000));
                  if (clampedE > clampedS) {
                    barLeftPct = ((clampedS - windowStartMs) / windowTotalMs) * 100;
                    barWidthPct = Math.max(4, ((clampedE - clampedS) / windowTotalMs) * 100);
                    showBar = true;
                  }
                }

                return (
                  <div key={job.id} style={{ display: 'grid', gridTemplateColumns: '260px 1fr', borderBottom: '1px solid var(--border-subtle)', alignItems: 'center' }}>
                    <div style={{ padding: '10px 14px', borderRight: '1px solid var(--border-subtle)', display: 'flex', flexDirection: 'column', gap: 3 }}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 6 }}>
                        <Link href={`/dashboard/jobs/${job.id}`} style={{ fontWeight: 700, fontSize: 12.5, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                          {job.jobNumber}
                        </Link>
                        <div style={{ display: 'flex', gap: 4, alignItems: 'center' }}>
                          {hasConflict && <span title={job.conflictCodes.join(', ')}><AlertTriangle size={12} style={{ color: 'var(--accent-rose)' }} /></span>}
                          {canPlan && job.status !== 3 && (
                            <button className="btn btn-ghost btn-sm" style={{ padding: '1px 5px', fontSize: 10.5 }} onClick={() => openRescheduleModal(job)}>
                              Plan
                            </button>
                          )}
                        </div>
                      </div>
                      <div style={{ fontSize: 11.5, fontWeight: 500, color: 'var(--text-primary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                        {job.equipmentName}
                      </div>
                      <div style={{ display: 'flex', gap: 5, alignItems: 'center', flexWrap: 'wrap' }}>
                        <span className={`badge ${st.badge}`} style={{ fontSize: 9.5, padding: '1px 5px' }}>{st.label}</span>
                        {job.workshopBayCode && <span className="mono" style={{ fontSize: 10, color: 'var(--text-muted)' }}>{job.workshopBayCode}</span>}
                        <span className={`badge ${mat.badge}`} style={{ fontSize: 9.5, padding: '1px 5px' }}>{mat.label}</span>
                      </div>
                    </div>

                    <div style={{ position: 'relative', height: 54, background: 'var(--bg-elevated)' }}>
                      {/* Grid lines */}
                      <div style={{ position: 'absolute', inset: 0, display: 'grid', gridTemplateColumns: `repeat(${windowDays}, 1fr)`, pointerEvents: 'none' }}>
                        {ganttDays.map((d, i) => (
                          <div key={i} style={{
                            borderRight: '1px solid var(--border-subtle)',
                            background: d.toISOString().slice(0, 10) === todayStr ? 'rgba(37,99,235,0.04)' : (d.getDay() === 0 || d.getDay() === 6) ? 'rgba(15,23,42,0.02)' : 'transparent',
                          }} />
                        ))}
                      </div>

                      {showBar ? (
                        <div
                          onClick={() => canPlan && job.status !== 3 ? openRescheduleModal(job) : router.push(`/dashboard/jobs/${job.id}`)}
                          title={`${job.jobNumber} · ${job.assignedTechnicianName || 'Unassigned'} · ${job.estimatedLaborHours}h`}
                          style={{
                            position: 'absolute',
                            top: 11,
                            height: 30,
                            left: `${barLeftPct}%`,
                            width: `${barWidthPct}%`,
                            background: hasConflict ? '#e11d48' : st.color,
                            color: '#fff',
                            borderRadius: 6,
                            padding: '0 8px',
                            display: 'flex',
                            alignItems: 'center',
                            justifyContent: 'space-between',
                            fontSize: 11,
                            fontWeight: 600,
                            cursor: 'pointer',
                            overflow: 'hidden',
                            whiteSpace: 'nowrap',
                            boxShadow: '0 1px 3px rgba(0,0,0,0.15)',
                          }}
                        >
                          <span style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>
                            {job.assignedTechnicianName || 'Unassigned'} ({job.progressPercent}%)
                          </span>
                        </div>
                      ) : (
                        <div style={{ position: 'absolute', inset: 0, display: 'flex', alignItems: 'center', paddingLeft: 14, fontSize: 11.5, color: 'var(--text-muted)', fontStyle: 'italic' }}>
                          {job.scheduledStartDate ? 'Scheduled outside current window' : 'Unscheduled — click Plan to allocate bay & dates'}
                        </div>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          VIEW 2: WORKSHOP BAY BOARD
      ═══════════════════════════════════════════════════════════════════════ */}
      {view === 'bays' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {bays.length === 0 ? (
            <div className="card" style={{ padding: 40, textAlign: 'center' }}>
              <Warehouse size={28} style={{ color: 'var(--text-muted)', marginBottom: 8 }} />
              <div style={{ fontSize: 14, fontWeight: 600 }}>No Workshop Bays Configured</div>
              <p style={{ fontSize: 12.5, color: 'var(--text-muted)', margin: '6px 0 14px' }}>Seed the 6 standard heavy-equipment workshop bays to manage bay capacity.</p>
              {canPlan && <button className="btn btn-primary btn-sm" onClick={handleSeedBays} disabled={saving}>Seed Standard Workshop Bays</button>}
            </div>
          ) : (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(320px, 1fr))', gap: 14 }}>
              {bays.map(bay => (
                <div key={bay.id} className="card-elevated" style={{ borderColor: bay.hasCapacityConflict ? 'var(--accent-rose)' : undefined }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', marginBottom: 10 }}>
                    <div>
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                        <span className="badge badge-blue mono">{bay.code}</span>
                        <span style={{ fontWeight: 700, fontSize: 14 }}>{bay.name}</span>
                      </div>
                      <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 3 }}>
                        {bay.bayType} · Capacity: {bay.capacityUnits} unit(s) · Load: {bay.scheduledHoursInWindow}h
                      </div>
                    </div>
                    {bay.hasCapacityConflict ? (
                      <span className="badge badge-rose"><AlertTriangle size={11} /> Overlap</span>
                    ) : (
                      <span className="badge badge-green">{bay.activeJobsCount} active</span>
                    )}
                  </div>

                  {(bay.assignedJobs || []).length === 0 ? (
                    <div style={{ padding: '16px 0', textAlign: 'center', fontSize: 12, color: 'var(--text-muted)', background: 'var(--bg-primary)', borderRadius: 6 }}>
                      Bay currently open
                    </div>
                  ) : (
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      {bay.assignedJobs.map((j: any) => {
                        const st = STATUS_MAP[j.status] ?? STATUS_MAP[0];
                        return (
                          <div key={j.id} style={{ padding: 10, background: 'var(--bg-primary)', borderRadius: 6, border: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                            <div style={{ minWidth: 0 }}>
                              <Link href={`/dashboard/jobs/${j.id}`} style={{ fontWeight: 700, fontSize: 12.5, color: 'var(--accent-blue)', textDecoration: 'none' }}>{j.jobNumber}</Link>
                              <div style={{ fontSize: 12, color: 'var(--text-primary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{j.equipmentName}</div>
                              <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>
                                {j.assignedTechnicianName || 'Unassigned'} · {j.scheduledStartDate ? new Date(j.scheduledStartDate).toLocaleDateString() : 'Unscheduled'}
                              </div>
                            </div>
                            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 4 }}>
                              <span className={`badge ${st.badge}`} style={{ fontSize: 10 }}>{st.label}</span>
                              {canPlan && (
                                <button className="btn btn-ghost btn-sm" style={{ padding: '2px 6px', fontSize: 10.5 }} onClick={() => openRescheduleModal(j)}>Reschedule</button>
                              )}
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          VIEW 3: TECHNICIAN CAPACITY & SKILLS MATRIX
      ═══════════════════════════════════════════════════════════════════════ */}
      {view === 'technicians' && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(340px, 1fr))', gap: 14 }}>
          {technicians.map(tech => (
            <div key={tech.technicianId} className="card-elevated" style={{ borderColor: tech.isOvercommitted ? 'var(--accent-rose)' : undefined }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', marginBottom: 10 }}>
                <div>
                  <div style={{ fontWeight: 700, fontSize: 14 }}>{tech.technicianName}</div>
                  <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2 }}>
                    {tech.shiftName} ({tech.startTime}–{tech.endTime}) · {tech.dailyCapacityHours}h/day
                  </div>
                </div>
                <span className={`badge ${tech.isOvercommitted ? 'badge-rose' : tech.utilizationPercent >= 75 ? 'badge-amber' : 'badge-green'}`} style={{ fontVariantNumeric: 'tabular-nums' }}>
                  {tech.utilizationPercent}% load
                </span>
              </div>

              {/* Capacity Bar */}
              <div style={{ marginBottom: 12 }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 11.5, color: 'var(--text-secondary)', marginBottom: 4, fontVariantNumeric: 'tabular-nums' }}>
                  <span>Scheduled: <strong>{tech.scheduledHours}h</strong> ({tech.activeJobsCount} jobs)</span>
                  <span>Window Cap: <strong>{tech.windowCapacityHours}h</strong></span>
                </div>
                <div style={{ height: 7, background: 'var(--bg-primary)', borderRadius: 4, overflow: 'hidden', border: '1px solid var(--border-subtle)' }}>
                  <div style={{
                    width: `${Math.min(100, tech.utilizationPercent)}%`,
                    height: '100%',
                    background: tech.isOvercommitted ? 'var(--accent-rose)' : tech.utilizationPercent >= 75 ? 'var(--accent-amber)' : 'var(--accent-blue)',
                  }} />
                </div>
              </div>

              {/* Skills */}
              <div style={{ marginBottom: 12 }}>
                <div style={{ fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', marginBottom: 6 }}>Skills &amp; Specializations</div>
                <div style={{ display: 'flex', gap: 5, flexWrap: 'wrap' }}>
                  {(tech.skills || []).length === 0 ? (
                    <span style={{ fontSize: 11.5, color: 'var(--text-muted)', fontStyle: 'italic' }}>No skills recorded yet</span>
                  ) : tech.skills.map((s: any) => (
                    <span key={s.id} className="badge badge-blue" style={{ fontSize: 10.5 }}>
                      <Award size={10} /> {s.skillName} · {PROFICIENCY_LABELS[s.proficiencyLevel] || 'Qualified'}
                    </span>
                  ))}
                </div>
              </div>

              {canPlan && (
                <div style={{ display: 'flex', gap: 8, borderTop: '1px solid var(--border-subtle)', paddingTop: 10 }}>
                  <button className="btn btn-secondary btn-sm" style={{ flex: 1, fontSize: 11.5 }} onClick={() => setSkillTarget(tech)}>
                    <Plus size={12} /> Add Skill
                  </button>
                  <button
                    className="btn btn-secondary btn-sm"
                    style={{ flex: 1, fontSize: 11.5 }}
                    onClick={() => {
                      setShiftTarget(tech);
                      setShiftForm({
                        shiftName: tech.shiftName,
                        workingDaysCsv: tech.workingDaysCsv,
                        startTime: tech.startTime,
                        endTime: tech.endTime,
                        dailyCapacityHours: String(tech.dailyCapacityHours),
                      });
                    }}
                  >
                    <Edit3 size={12} /> Edit Shift
                  </button>
                </div>
              )}
            </div>
          ))}
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          VIEW 4: MONTHLY DRAG-AND-DROP CALENDAR
      ═══════════════════════════════════════════════════════════════════════ */}
      {view === 'calendar' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', padding: '12px 18px', borderBottom: '1px solid var(--border-subtle)' }}>
            <button className="btn btn-ghost btn-sm" onClick={() => setCalMonth(new Date(calYear, calM - 1, 1))}><ChevronLeft size={16} /></button>
            <h2 style={{ fontSize: 15, fontWeight: 700 }}>{MONTHS[calM]} {calYear}</h2>
            <button className="btn btn-ghost btn-sm" onClick={() => setCalMonth(new Date(calYear, calM + 1, 1))}><ChevronRight size={16} /></button>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(7, minmax(0, 1fr))', background: 'var(--bg-primary)', borderBottom: '1px solid var(--border-subtle)' }}>
            {DAYS.map(d => (
              <div key={d} style={{ padding: '8px 0', textAlign: 'center', fontSize: 11, fontWeight: 700, color: 'var(--text-muted)', textTransform: 'uppercase' }}>{d}</div>
            ))}
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(7, minmax(0, 1fr))' }}>
            {calCells.map((date, idx) => {
              if (!date) return <div key={`e-${idx}`} style={{ minHeight: 95, borderRight: '1px solid var(--border-subtle)', borderBottom: '1px solid var(--border-subtle)', background: 'var(--bg-primary)', opacity: 0.5 }} />;
              const key = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
              const dayJobs = filteredJobs.filter(j => j.scheduledStartDate && j.scheduledStartDate.slice(0, 10) === key);
              const isToday = key === todayStr;
              return (
                <div
                  key={key}
                  onDragOver={e => e.preventDefault()}
                  onDrop={e => {
                    const jid = e.dataTransfer.getData('text/plain');
                    if (jid) handleCalendarDrop(Number(jid), key);
                  }}
                  style={{
                    minHeight: 95, padding: 6, borderRight: '1px solid var(--border-subtle)', borderBottom: '1px solid var(--border-subtle)',
                    background: isToday ? 'rgba(37,99,235,0.05)' : 'var(--bg-elevated)',
                  }}
                >
                  <div style={{ fontSize: 11.5, fontWeight: isToday ? 800 : 600, color: isToday ? 'var(--accent-blue)' : 'var(--text-secondary)', marginBottom: 4 }}>
                    {date.getDate()}
                  </div>
                  {dayJobs.slice(0, 3).map(j => {
                    const pc = PRIORITY_COLORS[j.priority] ?? PRIORITY_COLORS[1];
                    return (
                      <div
                        key={j.id}
                        draggable={canPlan}
                        onDragStart={e => e.dataTransfer.setData('text/plain', String(j.id))}
                        onClick={() => openRescheduleModal(j)}
                        style={{
                          fontSize: 10.5, padding: '3px 6px', marginBottom: 3, borderRadius: 4, cursor: 'pointer',
                          background: 'var(--bg-primary)', border: '1px solid var(--border-subtle)', borderLeft: `3px solid ${pc.color}`,
                          overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap',
                        }}
                      >
                        <strong>{j.jobNumber}</strong> {j.workshopBayCode ? `· ${j.workshopBayCode}` : ''}
                      </div>
                    );
                  })}
                  {dayJobs.length > 3 && <div style={{ fontSize: 10, color: 'var(--text-muted)' }}>+{dayJobs.length - 3} more</div>}
                </div>
              );
            })}
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════
          VIEW 5: PRODUCTION JOB QUEUE & PLANNED VS ACTUAL VARIANCE
      ═══════════════════════════════════════════════════════════════════════ */}
      {view === 'queue' && (
        <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Job Card</th>
                  <th>Equipment &amp; Bay</th>
                  <th>Technician / Crew</th>
                  <th>Material &amp; Safety</th>
                  <th>Planned Dates</th>
                  <th style={{ textAlign: 'right' }}>Est / Logged Hrs</th>
                  <th>Variance</th>
                  <th style={{ textAlign: 'right' }}>Actions</th>
                </tr>
              </thead>
              <tbody>
                {filteredJobs.map(j => {
                  const st = STATUS_MAP[j.status] ?? STATUS_MAP[0];
                  const mat = MATERIAL_READINESS_BADGES[j.materialReadiness ?? 0] ?? MATERIAL_READINESS_BADGES[0];
                  return (
                    <tr key={j.id}>
                      <td>
                        <Link href={`/dashboard/jobs/${j.id}`} style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>{j.jobNumber}</Link>
                        <div style={{ marginTop: 2 }}><span className={`badge ${st.badge}`} style={{ fontSize: 10 }}>{st.label}</span></div>
                      </td>
                      <td>
                        <div style={{ fontWeight: 600, fontSize: 12.5 }}>{j.equipmentName}</div>
                        <div className="mono" style={{ fontSize: 11, color: 'var(--text-muted)' }}>{j.workshopBayCode || 'No Bay Assigned'}</div>
                      </td>
                      <td>
                        <div style={{ fontSize: 12.5 }}>{j.assignedTechnicianName || <span style={{ color: 'var(--text-muted)', fontStyle: 'italic' }}>Unassigned</span>}</div>
                        {j.crewNames?.length > 0 && <div style={{ fontSize: 10.5, color: 'var(--text-muted)' }}>+{j.crewNames.length} crew</div>}
                      </td>
                      <td>
                        <div style={{ display: 'flex', flexDirection: 'column', gap: 3, alignItems: 'flex-start' }}>
                          <span className={`badge ${mat.badge}`} style={{ fontSize: 10 }}>{mat.label}</span>
                          {j.requiresSafetyPermit && (
                            <span className={`badge ${j.safetyGateCleared ? 'badge-green' : 'badge-rose'}`} style={{ fontSize: 10 }}>
                              {j.safetyGateCleared ? 'PTW Cleared' : 'PTW Blocked'}
                            </span>
                          )}
                        </div>
                      </td>
                      <td style={{ fontSize: 11.5 }}>
                        {j.scheduledStartDate ? (
                          <>
                            <div>{new Date(j.scheduledStartDate).toLocaleDateString()}</div>
                            <div style={{ color: j.isOverdue ? 'var(--accent-rose)' : 'var(--text-muted)' }}>
                              → {j.scheduledEndDate ? new Date(j.scheduledEndDate).toLocaleDateString() : '—'}
                            </div>
                          </>
                        ) : <span style={{ color: 'var(--text-muted)', fontStyle: 'italic' }}>Unscheduled</span>}
                      </td>
                      <td style={{ textAlign: 'right', fontVariantNumeric: 'tabular-nums', fontSize: 12 }}>
                        {j.estimatedLaborHours}h / <strong>{j.actualLoggedHours}h</strong>
                      </td>
                      <td style={{ fontSize: 11.5, fontVariantNumeric: 'tabular-nums' }}>
                        {j.endVarianceHours != null ? (
                          <span style={{ color: j.endVarianceHours > 0 ? 'var(--accent-rose)' : 'var(--accent-emerald)', fontWeight: 600 }}>
                            {j.endVarianceHours > 0 ? `+${j.endVarianceHours}h late` : `${j.endVarianceHours}h early`}
                          </span>
                        ) : j.isOverdue ? (
                          <span className="badge badge-rose" style={{ fontSize: 10 }}>Overdue</span>
                        ) : '—'}
                      </td>
                      <td style={{ textAlign: 'right' }}>
                        {canPlan && j.status !== 3 && j.status !== 4 && (
                          <button className="btn btn-secondary btn-sm" style={{ fontSize: 11 }} onClick={() => openRescheduleModal(j)}>
                            Reschedule
                          </button>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </ResponsiveTable>
        </div>
      )}

      {/* ── MODAL: Reschedule Job & View Revision Audit Trail ── */}
      {rescheduleJob && (
        <div className="modal-overlay" onClick={() => setRescheduleJob(null)}>
          <div className="modal-content" style={{ maxWidth: 560, maxHeight: '90vh', overflowY: 'auto' }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <div>
                <h3 className="modal-title">Plan / Reschedule {rescheduleJob.jobNumber}</h3>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>{rescheduleJob.equipmentName}</div>
              </div>
              <button className="modal-close" onClick={() => setRescheduleJob(null)}><X size={16} /></button>
            </div>
            <form onSubmit={handleRescheduleSubmit} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Scheduled Start *</label>
                  <input type="datetime-local" className="form-input" required value={resForm.scheduledStartDate} onChange={e => setResForm(f => ({ ...f, scheduledStartDate: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Scheduled End *</label>
                  <input type="datetime-local" className="form-input" required value={resForm.scheduledEndDate} onChange={e => setResForm(f => ({ ...f, scheduledEndDate: e.target.value }))} />
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Workshop Bay</label>
                  <select className="form-select" value={resForm.workshopBayId} onChange={e => setResForm(f => ({ ...f, workshopBayId: e.target.value }))}>
                    <option value="">Unassigned Bay</option>
                    {bays.map(b => <option key={b.id} value={b.id}>{b.code} — {b.name}</option>)}
                  </select>
                </div>
                <div className="form-field">
                  <label className="form-label">Lead Technician</label>
                  <select className="form-select" value={resForm.assignedTechnicianId} onChange={e => setResForm(f => ({ ...f, assignedTechnicianId: e.target.value }))}>
                    <option value="">Unassigned</option>
                    {technicians.map(t => <option key={t.technicianId} value={t.technicianId}>{t.technicianName}</option>)}
                  </select>
                </div>
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '140px 1fr', gap: 10 }}>
                <div className="form-field">
                  <label className="form-label">Est. Labour Hrs</label>
                  <input type="number" step="0.5" min="0" className="form-input" value={resForm.estimatedLaborHours} onChange={e => setResForm(f => ({ ...f, estimatedLaborHours: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Revision Reason</label>
                  <input className="form-input" placeholder="e.g. Prioritized breakdown / bay swap" value={resForm.reason} onChange={e => setResForm(f => ({ ...f, reason: e.target.value }))} />
                </div>
              </div>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8, marginTop: 4 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setRescheduleJob(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={saving}>{saving ? 'Saving...' : 'Save Schedule Revision'}</button>
              </div>

              {revisions.length > 0 && (
                <div style={{ borderTop: '1px solid var(--border-subtle)', paddingTop: 12, marginTop: 6 }}>
                  <div style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-secondary)', display: 'flex', alignItems: 'center', gap: 6, marginBottom: 6 }}>
                    <History size={13} /> Schedule Revision History ({revisions.length})
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 6, maxHeight: 150, overflowY: 'auto' }}>
                    {revisions.map(r => (
                      <div key={r.id} style={{ padding: '6px 10px', background: 'var(--bg-primary)', borderRadius: 6, fontSize: 11.5, border: '1px solid var(--border-subtle)' }}>
                        <div style={{ fontWeight: 600 }}>{r.reason}</div>
                        <div style={{ color: 'var(--text-muted)' }}>
                          {r.newStart ? new Date(r.newStart).toLocaleString() : 'Unscheduled'} · by {r.revisedBy} on {new Date(r.revisedAt).toLocaleDateString()}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Add Technician Skill ── */}
      {skillTarget && (
        <div className="modal-overlay" onClick={() => setSkillTarget(null)}>
          <div className="modal-content" style={{ maxWidth: 420 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Add Skill — {skillTarget.technicianName}</h3>
              <button className="modal-close" onClick={() => setSkillTarget(null)}><X size={16} /></button>
            </div>
            <form onSubmit={handleAddSkill} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Skill / Specialization *</label>
                <input className="form-input" required placeholder="e.g. Caterpillar Hydraulic Systems" value={skillForm.skillName} onChange={e => setSkillForm(f => ({ ...f, skillName: e.target.value }))} />
              </div>
              <div className="form-field">
                <label className="form-label">Proficiency Level</label>
                <select className="form-select" value={skillForm.proficiencyLevel} onChange={e => setSkillForm(f => ({ ...f, proficiencyLevel: e.target.value }))}>
                  <option value="1">1 — Apprentice</option>
                  <option value="2">2 — Qualified</option>
                  <option value="3">3 — Senior</option>
                  <option value="4">4 — Lead Specialist</option>
                </select>
              </div>
              <div className="form-field">
                <label className="form-label">Certification Number (optional)</label>
                <input className="form-input" placeholder="e.g. OEM-HYD-2026" value={skillForm.certificationNumber} onChange={e => setSkillForm(f => ({ ...f, certificationNumber: e.target.value }))} />
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setSkillTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={saving}>Save Skill</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── MODAL: Edit Technician Shift Capacity ── */}
      {shiftTarget && (
        <div className="modal-overlay" onClick={() => setShiftTarget(null)}>
          <div className="modal-content" style={{ maxWidth: 440 }} onClick={e => e.stopPropagation()}>
            <div className="modal-header">
              <h3 className="modal-title">Shift Capacity — {shiftTarget.technicianName}</h3>
              <button className="modal-close" onClick={() => setShiftTarget(null)}><X size={16} /></button>
            </div>
            <form onSubmit={handleSaveShift} className="modal-body" style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
              <div className="form-field">
                <label className="form-label">Shift Name</label>
                <input className="form-input" required value={shiftForm.shiftName} onChange={e => setShiftForm(f => ({ ...f, shiftName: e.target.value }))} />
              </div>
              <div className="form-field">
                <label className="form-label">Working Days (CSV)</label>
                <input className="form-input" required value={shiftForm.workingDaysCsv} onChange={e => setShiftForm(f => ({ ...f, workingDaysCsv: e.target.value }))} placeholder="Mon,Tue,Wed,Thu,Fri" />
              </div>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: 8 }}>
                <div className="form-field">
                  <label className="form-label">Start</label>
                  <input className="form-input" value={shiftForm.startTime} onChange={e => setShiftForm(f => ({ ...f, startTime: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">End</label>
                  <input className="form-input" value={shiftForm.endTime} onChange={e => setShiftForm(f => ({ ...f, endTime: e.target.value }))} />
                </div>
                <div className="form-field">
                  <label className="form-label">Hrs/Day</label>
                  <input type="number" step="0.5" min="1" max="24" className="form-input" value={shiftForm.dailyCapacityHours} onChange={e => setShiftForm(f => ({ ...f, dailyCapacityHours: e.target.value }))} />
                </div>
              </div>
              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 8 }}>
                <button type="button" className="btn btn-secondary btn-sm" onClick={() => setShiftTarget(null)}>Cancel</button>
                <button type="submit" className="btn btn-primary btn-sm" disabled={saving}>Save Shift</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
