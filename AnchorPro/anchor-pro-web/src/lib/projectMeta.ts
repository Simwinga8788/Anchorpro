/**
 * Shared metadata, status badges, and formatting helpers for Phase 7 Project Management.
 */

export const PROJECT_STATUS_META: Record<number, { label: string; badge: string; color: string }> = {
  0: { label: 'Draft',     badge: 'badge-muted', color: '#64748b' },
  1: { label: 'Active',    badge: 'badge-blue',  color: '#2563eb' },
  2: { label: 'On Hold',   badge: 'badge-amber', color: '#d97706' },
  3: { label: 'Completed', badge: 'badge-green', color: '#059669' },
  4: { label: 'Closed',    badge: 'badge-green', color: '#047857' },
  5: { label: 'Cancelled', badge: 'badge-rose',  color: '#e11d48' },
};

export const PROGRESS_METHOD_META: Record<number, { label: string; short: string; desc: string }> = {
  0: { label: 'Planned Hours Weighted', short: 'Hours Weighted', desc: 'Weights Work Packages by planned labour hours (default workshop method)' },
  1: { label: 'Budget Cost Weighted (EV)', short: 'Earned Value', desc: 'Weights Work Packages by revised cost budget (Earned Value)' },
  2: { label: 'Manual Package Weight', short: 'Manual Weights', desc: 'Uses explicit percentage weights configured per Work Package' },
};

export const WP_STATUS_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Not Started', badge: 'badge-muted' },
  1: { label: 'In Progress', badge: 'badge-blue'  },
  2: { label: 'On Hold',     badge: 'badge-amber' },
  3: { label: 'Completed',   badge: 'badge-green' },
  4: { label: 'Cancelled',   badge: 'badge-rose'  },
};

export const MILESTONE_STATUS_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Pending',                badge: 'badge-muted' },
  1: { label: 'Ready for Verification', badge: 'badge-amber' },
  2: { label: 'Achieved',               badge: 'badge-green' },
  3: { label: 'Missed',                 badge: 'badge-rose'  },
  4: { label: 'Waived',                 badge: 'badge-muted' },
};

export const CR_TYPE_META: Record<number, string> = {
  0: 'Scope',
  1: 'Budget',
  2: 'Schedule',
  3: 'Combined',
};

export const CR_STATUS_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Draft',            badge: 'badge-muted' },
  1: { label: 'Pending Approval', badge: 'badge-amber' },
  2: { label: 'Approved',         badge: 'badge-green' },
  3: { label: 'Rejected',         badge: 'badge-rose'  },
  4: { label: 'Withdrawn',        badge: 'badge-muted' },
};

export const HOLD_INITIATOR_META: Record<number, string> = {
  0: 'Client',
  1: 'Internal',
  2: 'Supply Chain',
  3: 'Regulatory / Safety',
  4: 'Force Majeure',
};

export const RISK_TYPE_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Risk',  badge: 'badge-amber' },
  1: { label: 'Issue', badge: 'badge-rose'  },
};

export const RISK_PROB_META: Record<number, string> = { 1: 'Low', 2: 'Medium', 3: 'High' };
export const RISK_IMPACT_META: Record<number, string> = { 1: 'Low', 2: 'Medium', 3: 'High', 4: 'Critical' };
export const RISK_STATUS_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Open',       badge: 'badge-rose'  },
  1: { label: 'Mitigating', badge: 'badge-amber' },
  2: { label: 'Escalated',  badge: 'badge-rose'  },
  3: { label: 'Resolved',   badge: 'badge-green' },
  4: { label: 'Closed',     badge: 'badge-muted' },
};

export const DOC_CATEGORY_META: Record<number, string> = {
  0: 'Scope of Work (SOW)',
  1: 'Engineering Drawing',
  2: 'Specification',
  3: 'Client Approval',
  4: 'Change Order',
  5: 'Inspection Certificate',
  6: 'Handover Pack',
  7: 'Other',
};

export const DOC_APPROVAL_META: Record<number, { label: string; badge: string }> = {
  0: { label: 'Draft',      badge: 'badge-muted' },
  1: { label: 'Submitted',  badge: 'badge-amber' },
  2: { label: 'Approved',   badge: 'badge-green' },
  3: { label: 'Superseded', badge: 'badge-muted' },
};

export const JOB_STATUS_LABELS: Record<number, { label: string; badge: string }> = {
  0: { label: 'Unscheduled', badge: 'badge-muted' },
  1: { label: 'Scheduled',   badge: 'badge-amber' },
  2: { label: 'In Progress', badge: 'badge-blue'  },
  3: { label: 'Completed',   badge: 'badge-green' },
  4: { label: 'Cancelled',   badge: 'badge-rose'  },
  5: { label: 'On Hold',     badge: 'badge-amber' },
};

export function fmtDate(iso?: string | null): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
}

export function fmtDateInput(iso?: string | null): string {
  if (!iso) return '';
  return iso.slice(0, 10);
}

export function parseProjectApiError(err: any): string {
  if (!err) return 'An unexpected error occurred.';
  if (typeof err === 'string') return err;
  const raw = err.message || '';
  try {
    const parsed = JSON.parse(raw);
    if (parsed?.message) return parsed.message;
  } catch {
    // Plain text
  }
  return raw || 'Operation failed.';
}
