'use client';

import { useState, useEffect, useMemo } from 'react';
import Link from 'next/link';
import {
  TrendingUp, DollarSign, Users, RefreshCw, AlertTriangle, CheckCircle2,
  ShieldCheck, Sparkles, Clock, Calendar, Wrench, Copy, Check, Printer,
  ArrowRight, Layers, BarChart3, AlertCircle, Info
} from 'lucide-react';
import { intelligenceApi } from '@/lib/api';
import { useDictionary } from '@/lib/DictionaryContext';

function ProgressBar({ value, color = 'var(--accent-blue)' }: { value: number; color?: string }) {
  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
      <div style={{ flex: 1, height: 6, borderRadius: 99, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)', overflow: 'hidden' }}>
        <div style={{
          width: `${Math.min(Math.max(value, 0), 100)}%`,
          height: '100%', borderRadius: 99, background: color, transition: 'width 0.45s ease',
        }} />
      </div>
      <span style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-secondary)', minWidth: 38, textAlign: 'right', fontVariantNumeric: 'tabular-nums' }}>
        {value.toFixed(0)}%
      </span>
    </div>
  );
}

const SEV_META: Record<string, { label: string; color: string; bg: string; border: string }> = {
  critical: { label: 'Critical', color: '#B91C1C', bg: '#FEF2F2', border: '#FECACA' },
  high:     { label: 'High',     color: '#B45309', bg: '#FFFBEB', border: '#FDE68A' },
  medium:   { label: 'Medium',   color: '#1D4ED8', bg: '#EFF6FF', border: '#BFDBFE' },
  info:     { label: 'Advisory', color: '#475569', bg: '#F8FAFC', border: '#E2E8F0' },
  'on-track': { label: 'On Track', color: '#047857', bg: '#ECFDF5', border: '#A7F3D0' },
};

const TONE_BORDER: Record<string, string> = {
  good:   '#10B981',
  warn:   '#F59E0B',
  danger: '#EF4444',
  info:   '#2563EB',
};

const CATEGORIES = [
  'All',
  'Bottlenecks',
  'Schedule & Capacity',
  'Delay Risk',
  'Fleet Reliability',
  'Cost Variance',
  'Commercial',
];

export default function IntelligencePage() {
  const { formatMoney } = useDictionary();
  const [days, setDays] = useState(30);
  const [activeTab, setActiveTab] = useState<'advisories' | 'forecasts' | 'schedule' | 'analytics'>('advisories');
  const [categoryFilter, setCategoryFilter] = useState('All');
  const [severityFilter, setSeverityFilter] = useState('All');
  const [copied, setCopied] = useState(false);

  const [advisoryReport, setAdvisoryReport] = useState<any>(null);
  const [profitability, setProfitability] = useState<any[]>([]);
  const [utilization, setUtilization] = useState<any[]>([]);
  const [bottlenecks, setBottlenecks] = useState<any[]>([]);
  const [revenueByCustomer, setRevenueByCustomer] = useState<any[]>([]);
  const [assetPerformance, setAssetPerformance] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadData = (period: number) => {
    setLoading(true);
    setError(null);
    Promise.all([
      intelligenceApi.getAdvisories(period).catch(() => null),
      intelligenceApi.getProfitability(period).catch(() => []),
      intelligenceApi.getTechnicianUtilization(period).catch(() => []),
      intelligenceApi.getBottlenecks(period).catch(() => []),
      intelligenceApi.getRevenueByCustomer(period).catch(() => []),
      intelligenceApi.getAssetPerformance(period).catch(() => []),
    ])
      .then(([adv, prof, util, bottl, rev, assetPerf]) => {
        setAdvisoryReport(adv);
        setProfitability(Array.isArray(prof) ? prof : []);
        setUtilization(Array.isArray(util) ? util : []);
        setBottlenecks(Array.isArray(bottl) ? bottl : []);
        setRevenueByCustomer(Array.isArray(rev) ? rev : []);
        setAssetPerformance(
          Array.isArray(assetPerf)
            ? [...assetPerf].sort((a: any, b: any) => (b.totalMaintenanceCost || 0) - (a.totalMaintenanceCost || 0))
            : []
        );
      })
      .catch((e) => setError(e?.message || 'Failed to load operational intelligence'))
      .finally(() => setLoading(false));
  };

  useEffect(() => { loadData(days); }, [days]);

  const advisories: any[] = advisoryReport?.advisories ?? [];
  const scheduleSuggestions: any[] = advisoryReport?.scheduleSuggestions ?? [];
  const forecasts: any[] = advisoryReport?.completionForecasts ?? [];
  const brief = advisoryReport?.executiveBrief;

  const filteredAdvisories = useMemo(() => {
    return advisories.filter((a) => {
      if (categoryFilter !== 'All' && a.category !== categoryFilter) return false;
      if (severityFilter !== 'All' && (a.severity || '').toLowerCase() !== severityFilter.toLowerCase()) return false;
      return true;
    });
  }, [advisories, categoryFilter, severityFilter]);

  const totalRevenue = profitability.reduce((a, c) => a + (c.revenue ?? 0), 0);
  const totalProfit = profitability.reduce((a, c) => a + (c.profit ?? 0), 0);
  const avgMargin = totalRevenue > 0 ? (totalProfit / totalRevenue) * 100 : 0;
  const avgUtil = utilization.length > 0
    ? utilization.reduce((a, t) => a + Number(t.utilizationPercent ?? 0), 0) / utilization.length
    : 0;

  const handleCopyBrief = async () => {
    if (!brief?.plainTextSummary) return;
    try {
      await navigator.clipboard.writeText(brief.plainTextSummary);
      setCopied(true);
      setTimeout(() => setCopied(false), 2200);
    } catch {
      // Fallback ignored
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      {/* ── Header ── */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <Sparkles size={20} style={{ color: 'var(--accent-blue)' }} />
            <h1 className="page-title" style={{ margin: 0 }}>Operational Intelligence & Advisory</h1>
          </div>
          <p className="page-subtitle" style={{ marginTop: 4 }}>
            Bottlenecks · schedule conflicts · completion forecasts · fleet reliability · job cost variance · executive brief
          </p>
        </div>

        <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
          {[7, 14, 30, 90].map((d) => (
            <button
              key={d}
              onClick={() => setDays(d)}
              className={`btn btn-sm ${days === d ? 'btn-primary' : 'btn-secondary'}`}
            >
              {d}d
            </button>
          ))}
          <button className="btn btn-secondary btn-sm" onClick={() => loadData(days)} disabled={loading}>
            <RefreshCw size={13} /> Refresh
          </button>
          {brief?.plainTextSummary && (
            <>
              <button className="btn btn-secondary btn-sm" onClick={handleCopyBrief}>
                {copied ? <Check size={13} /> : <Copy size={13} />} {copied ? 'Copied Brief' : 'Copy Brief'}
              </button>
              <button className="btn btn-secondary btn-sm" onClick={() => window.print()}>
                <Printer size={13} /> Print
              </button>
            </>
          )}
        </div>
      </div>

      {/* ── Read-Only Advisory Governance Strip ── */}
      <div style={{
        display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap',
        padding: '10px 14px', borderRadius: 10,
        background: '#EFF6FF', border: '1px solid #BFDBFE', color: '#1E3A8A', fontSize: 12.5,
      }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <ShieldCheck size={16} style={{ color: '#2563EB', flexShrink: 0 }} />
          <span>
            <strong>Advisory-Only Governance:</strong>{' '}
            {advisoryReport?.governanceNotice ||
              'Operational intelligence is strictly read-only. Approved quotations, schedules, job cards, and financial records are never altered automatically.'}
          </span>
        </div>
        <span style={{ fontSize: 11, fontWeight: 700, padding: '2px 8px', borderRadius: 99, background: '#DBEAFE', color: '#1D4ED8' }}>
          READ-ONLY ADVISORY
        </span>
      </div>

      {error && (
        <div style={{ padding: '12px 16px', borderRadius: 8, background: '#FEF2F2', border: '1px solid #FECACA', color: '#B91C1C', fontSize: 13 }}>
          {error}
        </div>
      )}

      {/* ── KPI Row ── */}
      <div className="stats-grid-4">
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Active Advisories</div>
              <div className="stat-value" style={{ color: (advisoryReport?.criticalCount ?? 0) > 0 ? '#B91C1C' : 'var(--accent-blue)' }}>
                {loading ? '…' : advisoryReport?.totalAdvisories ?? 0}
              </div>
              <div className="stat-change">
                {loading ? 'Evaluating…' : `${advisoryReport?.criticalCount ?? 0} critical · ${advisoryReport?.highCount ?? 0} high`}
              </div>
            </div>
            <AlertTriangle size={20} style={{ color: (advisoryReport?.criticalCount ?? 0) > 0 ? '#DC2626' : 'var(--accent-amber)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Jobs At Delay Risk</div>
              <div className="stat-value" style={{ color: forecasts.some(f => f.riskLevel === 'critical') ? '#B91C1C' : '#B45309' }}>
                {loading ? '…' : forecasts.filter(f => f.riskLevel === 'critical' || f.riskLevel === 'high').length}
              </div>
              <div className="stat-change">
                of {forecasts.length} open jobs forecasted
              </div>
            </div>
            <Clock size={20} style={{ color: 'var(--accent-amber)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Schedule Recommendations</div>
              <div className="stat-value" style={{ color: 'var(--accent-blue)' }}>
                {loading ? '…' : scheduleSuggestions.length}
              </div>
              <div className="stat-change">
                bay & crew re-allocation options
              </div>
            </div>
            <Calendar size={20} style={{ color: 'var(--accent-blue)' }} />
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Completed Period Margin</div>
              <div className="stat-value" style={{ color: avgMargin >= 20 ? '#047857' : '#B45309' }}>
                {loading ? '…' : `${avgMargin.toFixed(1)}%`}
              </div>
              <div className="stat-change">
                {formatMoney(totalRevenue, 0)} rev · {avgUtil.toFixed(0)}% avg util
              </div>
            </div>
            <TrendingUp size={20} style={{ color: 'var(--accent-emerald)' }} />
          </div>
        </div>
      </div>

      {/* ── Executive Management Brief (5 Core Questions) ── */}
      {brief?.questions?.length > 0 && (
        <div className="card" style={{ padding: 18 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14, flexWrap: 'wrap', gap: 8 }}>
            <div>
              <div style={{ fontSize: 15, fontWeight: 700, color: 'var(--text-primary)' }}>
                Executive Management Summary — {brief.tenantName}
              </div>
              <div style={{ fontSize: 12, color: 'var(--text-muted)', marginTop: 2 }}>
                Live operational answers to Anchor Pro&apos;s five core workshop management questions ({brief.periodLabel})
              </div>
            </div>
            <span className="badge badge-blue">Live Data Synthesis</span>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 12 }}>
            {brief.questions.map((q: any) => (
              <div
                key={q.questionNumber}
                style={{
                  padding: '12px 14px',
                  borderRadius: 10,
                  background: 'var(--bg-secondary)',
                  border: '1px solid var(--border-subtle)',
                  borderLeft: `3px solid ${TONE_BORDER[q.tone] || '#2563EB'}`,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 6,
                }}
              >
                <div style={{ fontSize: 11, fontWeight: 700, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: 0.4 }}>
                  Q{q.questionNumber} · {q.question}
                </div>
                <div style={{ fontSize: 14.5, fontWeight: 800, color: 'var(--text-primary)', fontVariantNumeric: 'tabular-nums' }}>
                  {q.headlineMetric}
                </div>
                <div style={{ fontSize: 12.2, color: 'var(--text-secondary)', lineHeight: 1.5 }}>
                  {q.answer}
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* ── Primary Tabs ── */}
      <div style={{ display: 'flex', gap: 4, borderBottom: '1px solid var(--border-subtle)', overflowX: 'auto' }}>
        {[
          { key: 'advisories', label: `Actionable Advisories (${advisories.length})`, icon: AlertCircle },
          { key: 'forecasts',  label: `Completion Forecasts (${forecasts.length})`, icon: Clock },
          { key: 'schedule',   label: `Alternative Schedules (${scheduleSuggestions.length})`, icon: Calendar },
          { key: 'analytics',  label: 'Profitability, Utilization & Fleet Cost', icon: BarChart3 },
        ].map((tab) => {
          const Icon = tab.icon;
          const active = activeTab === tab.key;
          return (
            <button
              key={tab.key}
              type="button"
              onClick={() => setActiveTab(tab.key as any)}
              style={{
                display: 'inline-flex', alignItems: 'center', gap: 6,
                padding: '10px 14px', border: 'none', background: 'transparent', cursor: 'pointer',
                fontSize: 13, fontWeight: active ? 700 : 500, whiteSpace: 'nowrap',
                color: active ? 'var(--accent-blue)' : 'var(--text-secondary)',
                borderBottom: active ? '2px solid var(--accent-blue)' : '2px solid transparent',
                marginBottom: -1,
              }}
            >
              <Icon size={14} /> {tab.label}
            </button>
          );
        })}
      </div>

      {/* ═══════════════════════════════════════════════════════════════════════════
          TAB 1: ACTIONABLE ADVISORIES FEED
      ═══════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'advisories' && (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {/* Filters */}
          <div className="card" style={{ padding: '10px 14px', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10 }}>
            <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
              {CATEGORIES.map((cat) => {
                const count = cat === 'All' ? advisories.length : (advisoryReport?.categoryCounts?.[cat] ?? 0);
                const selected = categoryFilter === cat;
                return (
                  <button
                    key={cat}
                    type="button"
                    onClick={() => setCategoryFilter(cat)}
                    className={`btn btn-sm ${selected ? 'btn-primary' : 'btn-secondary'}`}
                    style={{ fontSize: 12 }}
                  >
                    {cat} ({count})
                  </button>
                );
              })}
            </div>
            <div style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
              <span style={{ fontSize: 11.5, fontWeight: 600, color: 'var(--text-muted)' }}>Severity:</span>
              {['All', 'critical', 'high', 'medium', 'info'].map((sev) => (
                <button
                  key={sev}
                  type="button"
                  onClick={() => setSeverityFilter(sev)}
                  className={`btn btn-sm ${severityFilter === sev ? 'btn-primary' : 'btn-ghost'}`}
                  style={{ fontSize: 11.5, textTransform: 'capitalize' }}
                >
                  {sev}
                </button>
              ))}
            </div>
          </div>

          {loading ? (
            <div className="card" style={{ padding: 36, textAlign: 'center', color: 'var(--text-muted)', fontSize: 13 }}>
              Analyzing live workshop operations, schedules, fleet reliability, and commercial ledger…
            </div>
          ) : filteredAdvisories.length === 0 ? (
            <div className="card" style={{ padding: 40, textAlign: 'center' }}>
              <CheckCircle2 size={28} style={{ color: 'var(--accent-emerald)', margin: '0 auto 10px' }} />
              <div style={{ fontSize: 14, fontWeight: 600, color: 'var(--text-primary)' }}>No advisories match this filter</div>
              <div style={{ fontSize: 12.5, color: 'var(--text-muted)', marginTop: 4 }}>
                Workshop parameters within this scope are operating normally.
              </div>
            </div>
          ) : (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(420px, 1fr))', gap: 12 }}>
              {filteredAdvisories.map((adv) => {
                const sm = SEV_META[(adv.severity || 'medium').toLowerCase()] || SEV_META.medium;
                return (
                  <div
                    key={adv.id}
                    className="card"
                    style={{
                      padding: 16,
                      borderLeft: `4px solid ${sm.color}`,
                      display: 'flex',
                      flexDirection: 'column',
                      justifyContent: 'space-between',
                      gap: 10,
                    }}
                  >
                    <div>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6, flexWrap: 'wrap' }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                          <span style={{
                            fontSize: 10.5, fontWeight: 700, padding: '2px 7px', borderRadius: 99,
                            background: sm.bg, color: sm.color, border: `1px solid ${sm.border}`,
                            textTransform: 'uppercase',
                          }}>
                            {sm.label}
                          </span>
                          <span className="badge badge-muted" style={{ fontSize: 10.5 }}>{adv.category}</span>
                        </div>
                        {adv.metricBadge && (
                          <span style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--text-primary)', fontFamily: 'var(--font-mono)' }}>
                            {adv.metricBadge}
                          </span>
                        )}
                      </div>

                      <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)', marginBottom: 4 }}>
                        {adv.title}
                      </div>
                      <div style={{ fontSize: 12.5, color: 'var(--text-secondary)', lineHeight: 1.5 }}>
                        {adv.summary}
                      </div>
                    </div>

                    <div style={{
                      padding: '9px 12px', borderRadius: 8, background: 'var(--bg-secondary)',
                      border: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between',
                      alignItems: 'center', gap: 10, flexWrap: 'wrap',
                    }}>
                      <div style={{ fontSize: 12, color: 'var(--text-primary)', flex: 1, minWidth: 200 }}>
                        <strong style={{ color: 'var(--accent-blue)' }}>Recommended:</strong> {adv.recommendedAction}
                      </div>
                      <Link href={adv.targetRoute || '/dashboard'} className="btn btn-secondary btn-sm" style={{ flexShrink: 0 }}>
                        {adv.targetLabel || 'Inspect'} <ArrowRight size={12} />
                      </Link>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════════
          TAB 2: COMPLETION FORECASTS & DELAY RISK
      ═══════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'forecasts' && (
        <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <div>
              <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Predicted Job Completion & Delay Risk</div>
              <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
                Calculated from remaining WBS task hours, assigned technician shift capacity, and active stage blockers
              </div>
            </div>
            <span className="badge badge-blue">{forecasts.length} Open Jobs</span>
          </div>
          <div style={{ overflowX: 'auto' }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Job #</th>
                  <th>Equipment & Customer</th>
                  <th>Stage & Crew</th>
                  <th>Progress</th>
                  <th>Remaining</th>
                  <th>Target Date</th>
                  <th>Projected ETA</th>
                  <th>Risk</th>
                  <th>Risk Drivers</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {forecasts.length === 0 ? (
                  <tr><td colSpan={10} style={{ textAlign: 'center', padding: 32, color: 'var(--text-muted)' }}>No open jobs to forecast.</td></tr>
                ) : forecasts.map((f) => {
                  const rm = SEV_META[f.riskLevel] || SEV_META.info;
                  const target = f.requiredCompletionDate || f.scheduledEndDate;
                  return (
                    <tr key={f.jobCardId}>
                      <td style={{ fontWeight: 700, fontFamily: 'var(--font-mono)' }}>#{f.jobNumber}</td>
                      <td>
                        <div style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{f.equipmentName}</div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{f.customerName}</div>
                      </td>
                      <td>
                        <span className="badge badge-muted" style={{ fontSize: 10.5 }}>{f.productionStage}</span>
                        <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2 }}>{f.assignedTechnicianName}</div>
                      </td>
                      <td style={{ minWidth: 115 }}>
                        <ProgressBar value={f.progressPercent} color={f.riskLevel === 'critical' ? '#DC2626' : f.riskLevel === 'high' ? '#D97706' : '#2563EB'} />
                      </td>
                      <td style={{ fontVariantNumeric: 'tabular-nums', fontWeight: 600 }}>{f.remainingHours}h</td>
                      <td style={{ fontSize: 12, color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>
                        {target ? new Date(target).toLocaleDateString() : '—'}
                      </td>
                      <td style={{ fontSize: 12, fontWeight: 700, color: f.projectedSlipHours > 0 ? '#B91C1C' : 'var(--text-primary)', whiteSpace: 'nowrap' }}>
                        {new Date(f.projectedCompletionDate).toLocaleDateString()}
                        {f.projectedSlipHours > 0 && (
                          <div style={{ fontSize: 10.5, fontWeight: 600 }}>+{Math.round(f.projectedSlipHours)}h slip</div>
                        )}
                      </td>
                      <td>
                        <span style={{
                          fontSize: 10.5, fontWeight: 700, padding: '2px 8px', borderRadius: 99,
                          background: rm.bg, color: rm.color, border: `1px solid ${rm.border}`, whiteSpace: 'nowrap',
                        }}>
                          {rm.label}
                        </span>
                      </td>
                      <td style={{ fontSize: 12, color: 'var(--text-secondary)', maxWidth: 240 }}>
                        {(f.riskFactors || []).join(' · ')}
                      </td>
                      <td>
                        <Link href={f.targetRoute} className="btn btn-ghost btn-sm">Open</Link>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════════
          TAB 3: ALTERNATIVE SCHEDULE RECOMMENDATIONS (READ-ONLY)
      ═══════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'schedule' && (
        <div className="card" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ padding: '14px 18px', borderBottom: '1px solid var(--border-subtle)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8 }}>
            <div>
              <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Alternative Production Schedule Suggestions</div>
              <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>
                Advisory bay & skill-matched technician allocations for conflicted or unscheduled jobs — apply manually in the Planning Board
              </div>
            </div>
            <Link href="/dashboard/planning" className="btn btn-primary btn-sm">
              Open Production Planner <ArrowRight size={13} />
            </Link>
          </div>
          <div style={{ overflowX: 'auto' }}>
            <table className="data-table">
              <thead>
                <tr>
                  <th>Job & Asset</th>
                  <th>Detected Issue</th>
                  <th>Current Allocation</th>
                  <th>Suggested Bay</th>
                  <th>Suggested Technician</th>
                  <th>Proposed Window</th>
                  <th>Prerequisites & Rationale</th>
                </tr>
              </thead>
              <tbody>
                {scheduleSuggestions.length === 0 ? (
                  <tr><td colSpan={7} style={{ textAlign: 'center', padding: 32, color: 'var(--text-muted)' }}>No schedule conflicts or unscheduled backlog jobs detected.</td></tr>
                ) : scheduleSuggestions.map((s) => (
                  <tr key={s.jobCardId}>
                    <td>
                      <Link href={`/dashboard/jobs/${s.jobCardId}`} style={{ fontWeight: 700, color: 'var(--accent-blue)', textDecoration: 'none' }}>
                        #{s.jobNumber}
                      </Link>
                      <div style={{ fontSize: 11.5, color: 'var(--text-muted)' }}>{s.equipmentName}</div>
                    </td>
                    <td>
                      <span className="badge badge-amber" style={{ fontSize: 11 }}>{s.issueSummary}</span>
                    </td>
                    <td style={{ fontSize: 12, color: 'var(--text-secondary)' }}>
                      <div>Bay: <strong>{s.currentBayCode || 'None'}</strong></div>
                      <div>Tech: <strong>{s.currentTechnicianName || 'Unassigned'}</strong></div>
                    </td>
                    <td style={{ fontSize: 12.5 }}>
                      <strong style={{ color: '#047857' }}>{s.suggestedBayCode || '—'}</strong>
                      {s.suggestedBayName && <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{s.suggestedBayName}</div>}
                    </td>
                    <td style={{ fontSize: 12.5 }}>
                      <strong style={{ color: 'var(--accent-blue)' }}>{s.suggestedTechnicianName || '—'}</strong>
                      {s.suggestedTechnicianUtilizationPct != null && (
                        <div style={{ fontSize: 11, color: 'var(--text-muted)' }}>{s.suggestedTechnicianUtilizationPct}% shift load</div>
                      )}
                    </td>
                    <td style={{ fontSize: 12, whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums' }}>
                      {new Date(s.suggestedStartUtc).toLocaleDateString()} → {new Date(s.suggestedEndUtc).toLocaleDateString()}
                    </td>
                    <td style={{ fontSize: 12, color: 'var(--text-secondary)', maxWidth: 280 }}>
                      {s.prerequisiteAction && (
                        <div style={{ color: '#B45309', fontWeight: 600, marginBottom: 3 }}>
                          ⚠ {s.prerequisiteAction}
                        </div>
                      )}
                      <div>{s.rationale}</div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* ═══════════════════════════════════════════════════════════════════════════
          TAB 4: PRESERVED ANALYTICS (PROFITABILITY, UTILIZATION, CUSTOMERS, ASSET COST)
      ═══════════════════════════════════════════════════════════════════════════ */}
      {activeTab === 'analytics' && (
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(420px, 1fr))', gap: 16 }}>
          {/* Technician Utilization */}
          <div className="card" style={{ padding: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
              <div>
                <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Technician Utilization</div>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Completed work orders & logged labour efficiency ({days}d)</div>
              </div>
              <Users size={16} style={{ color: 'var(--accent-blue)' }} />
            </div>
            {utilization.length === 0 ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 12.5 }}>No completed job utilization in this window.</div>
            ) : (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                {utilization.slice(0, 8).map((t, i) => (
                  <div key={i}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
                      <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{t.technicianName}</span>
                      <span style={{ color: 'var(--text-muted)' }}>{t.totalJobs} jobs · {(t.hoursWorked ?? 0).toFixed(1)}h</span>
                    </div>
                    <ProgressBar value={Number(t.utilizationPercent ?? 0)} color="#2563EB" />
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* Top Customers */}
          <div className="card" style={{ padding: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
              <div>
                <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Top Customers by Revenue</div>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Completed work revenue concentration ({days}d)</div>
              </div>
              <DollarSign size={16} style={{ color: 'var(--accent-emerald)' }} />
            </div>
            {revenueByCustomer.length === 0 ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 12.5 }}>No completed customer revenue in this window.</div>
            ) : (() => {
              const maxRev = Math.max(...revenueByCustomer.map((c) => c.totalRevenue ?? 0), 1);
              return (
                <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                  {revenueByCustomer.slice(0, 6).map((c, i) => (
                    <div key={i}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
                        <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{c.customerName}</span>
                        <span style={{ fontWeight: 700, color: '#047857', fontVariantNumeric: 'tabular-nums' }}>
                          {formatMoney(c.totalRevenue ?? 0, 0)} ({c.jobCount} jobs)
                        </span>
                      </div>
                      <ProgressBar value={((c.totalRevenue ?? 0) / maxRev) * 100} color="#059669" />
                    </div>
                  ))}
                </div>
              );
            })()}
          </div>

          {/* Asset Maintenance Cost Ranking */}
          <div className="card" style={{ padding: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
              <div>
                <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Asset Maintenance Cost Ranking</div>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Identifies highest-expenditure fleet units & MTTR ({days}d)</div>
              </div>
              <Wrench size={16} style={{ color: 'var(--accent-rose)' }} />
            </div>
            {assetPerformance.length === 0 ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 12.5 }}>No completed asset maintenance in this window.</div>
            ) : (() => {
              const maxCost = Math.max(assetPerformance[0]?.totalMaintenanceCost || 1, 1);
              return (
                <div style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                  {assetPerformance.slice(0, 8).map((a, i) => (
                    <div key={a.equipmentId} style={{ padding: '10px 12px', borderRadius: 8, background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)' }}>
                      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 5 }}>
                        <Link href={`/dashboard/assets/${a.equipmentId}`} style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)', textDecoration: 'none' }}>
                          #{i + 1} {a.equipmentName}
                        </Link>
                        <div style={{ textAlign: 'right' }}>
                          <span style={{ fontSize: 13, fontWeight: 700, color: i === 0 ? '#B91C1C' : 'var(--text-primary)', fontVariantNumeric: 'tabular-nums' }}>
                            {formatMoney(a.totalMaintenanceCost || 0, 0)}
                          </span>
                          <span style={{ fontSize: 11, color: 'var(--text-muted)', marginLeft: 8 }}>
                            {a.failureCount ?? 0} failures · MTTR {(a.mttr ?? a.mTTR ?? 0).toFixed(1)}h
                          </span>
                        </div>
                      </div>
                      <ProgressBar value={((a.totalMaintenanceCost || 0) / maxCost) * 100} color={i === 0 ? '#DC2626' : '#2563EB'} />
                    </div>
                  ))}
                </div>
              );
            })()}
          </div>

          {/* Downtime Bottleneck Breakdown */}
          <div className="card" style={{ padding: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 14 }}>
              <div>
                <div style={{ fontSize: 14, fontWeight: 700, color: 'var(--text-primary)' }}>Downtime Delay Categories</div>
                <div style={{ fontSize: 12, color: 'var(--text-muted)' }}>Share of workshop delay hours by root cause ({days}d)</div>
              </div>
              <Layers size={16} style={{ color: 'var(--accent-amber)' }} />
            </div>
            {bottlenecks.length === 0 ? (
              <div style={{ padding: 24, textAlign: 'center', color: 'var(--text-muted)', fontSize: 12.5 }}>No downtime entries logged in this period.</div>
            ) : (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
                {bottlenecks.slice(0, 8).map((b, i) => (
                  <div key={i}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: 12.5, marginBottom: 4 }}>
                      <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{b.categoryName}</span>
                      <span style={{ color: 'var(--text-muted)' }}>{b.occurrences} events · {b.totalDowntimeHours}h</span>
                    </div>
                    <ProgressBar value={Number(b.percentageOfTotalDowntime ?? 0)} color="#D97706" />
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
