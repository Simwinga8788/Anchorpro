export const EQUIPMENT_CATEGORIES = [
  { value: 0,  label: 'Other Industrial' },
  { value: 1,  label: 'Articulated Dump Truck' },
  { value: 2,  label: 'Excavator' },
  { value: 3,  label: 'Wheel Loader' },
  { value: 4,  label: 'Bulldozer' },
  { value: 5,  label: 'Motor Grader' },
  { value: 6,  label: 'Drilling Equipment' },
  { value: 7,  label: 'Crane' },
  { value: 8,  label: 'Forklift' },
  { value: 9,  label: 'Generator' },
  { value: 10, label: 'Compressor' },
  { value: 11, label: 'Service Truck' },
] as const;

export const EQUIPMENT_STATUSES: Record<number, { label: string; badge: string; dot: string }> = {
  0: { label: 'Operational',     badge: 'badge-green',  dot: 'green' },
  1: { label: 'In Workshop',     badge: 'badge-blue',   dot: 'blue' },
  2: { label: 'Awaiting Parts',  badge: 'badge-amber',  dot: 'amber' },
  3: { label: 'Under Overhaul',  badge: 'badge-indigo', dot: 'indigo' },
  4: { label: 'Out of Service',  badge: 'badge-rose',   dot: 'rose' },
  5: { label: 'Decommissioned',  badge: 'badge-muted',  dot: 'muted' },
};

export const COMPONENT_SYSTEM_TYPES = [
  { value: 0,  label: 'Engine' },
  { value: 1,  label: 'Transmission' },
  { value: 2,  label: 'Hydraulic System' },
  { value: 3,  label: 'Electrical System' },
  { value: 4,  label: 'Braking System' },
  { value: 5,  label: 'Steering System' },
  { value: 6,  label: 'Suspension' },
  { value: 7,  label: 'Differential' },
  { value: 8,  label: 'Final Drive' },
  { value: 9,  label: 'Undercarriage' },
  { value: 10, label: 'Boom & Attachment' },
  { value: 11, label: 'Cooling System' },
  { value: 12, label: 'Other' },
] as const;

export const COMPONENT_STATUSES: Record<number, { label: string; badge: string; dot: string }> = {
  0: { label: 'Active',           badge: 'badge-green',  dot: 'green' },
  1: { label: 'Needs Inspection', badge: 'badge-amber',  dot: 'amber' },
  2: { label: 'Degraded',         badge: 'badge-rose',   dot: 'rose' },
  3: { label: 'Under Rebuild',    badge: 'badge-indigo', dot: 'indigo' },
  4: { label: 'Empty Slot',       badge: 'badge-muted',  dot: 'muted' },
};

export const UNIT_CONDITIONS: Record<number, { label: string; badge: string }> = {
  0: { label: 'New',                 badge: 'badge-green' },
  1: { label: 'Rebuilt',             badge: 'badge-indigo' },
  2: { label: 'In Service',          badge: 'badge-blue' },
  3: { label: 'Removed for Rebuild', badge: 'badge-amber' },
  4: { label: 'Core Return',         badge: 'badge-muted' },
  5: { label: 'Scrapped',            badge: 'badge-rose' },
};

export const COMPONENT_EVENT_TYPES = [
  { value: 0, label: 'Installed',           badge: 'badge-green' },
  { value: 1, label: 'Inspected',           badge: 'badge-blue' },
  { value: 2, label: 'Serviced',            badge: 'badge-teal' },
  { value: 3, label: 'Repaired',            badge: 'badge-amber' },
  { value: 4, label: 'Overhauled',          badge: 'badge-indigo' },
  { value: 5, label: 'Replaced',            badge: 'badge-violet' },
  { value: 6, label: 'Removed',             badge: 'badge-rose' },
  { value: 7, label: 'Oil Sample Analysis', badge: 'badge-muted' },
] as const;

export const METER_SOURCES: Record<number, string> = {
  0: 'Manual Entry',
  1: 'Job Intake',
  2: 'Job Completion',
  3: 'Inspection',
  4: 'Meter Replacement',
  5: 'Meter Rollover',
  6: 'Correction',
};

export const PM_TRIGGER_TYPES = [
  { value: 0, label: 'Operating Hours' },
  { value: 1, label: 'Calendar Days' },
  { value: 2, label: 'Dual (Whichever First)' },
] as const;

export const JOB_TYPE_CATEGORIES = [
  { value: 0, label: 'General',                badge: 'badge-muted' },
  { value: 1, label: 'Preventive Maintenance', badge: 'badge-teal' },
  { value: 2, label: 'Breakdown Repair',       badge: 'badge-rose' },
  { value: 3, label: 'Corrective Maintenance', badge: 'badge-amber' },
  { value: 4, label: 'Inspection',             badge: 'badge-blue' },
  { value: 5, label: 'Component Overhaul',     badge: 'badge-indigo' },
  { value: 6, label: 'Fabrication & Welding',  badge: 'badge-violet' },
  { value: 7, label: 'Commissioning',          badge: 'badge-green' },
] as const;

export function getCategoryLabel(cat: number | undefined | null): string {
  return EQUIPMENT_CATEGORIES.find(c => c.value === cat)?.label ?? 'Other Industrial';
}

export function getSystemTypeLabel(sys: number | undefined | null): string {
  return COMPONENT_SYSTEM_TYPES.find(s => s.value === sys)?.label ?? 'Other';
}

export function getPmBadge(status: string): { label: string; badge: string; dot: string } {
  switch (status) {
    case 'Overdue':       return { label: 'PM Overdue',    badge: 'badge-rose',  dot: 'rose' };
    case 'DueToday':      return { label: 'Due Today',     badge: 'badge-amber', dot: 'amber' };
    case 'DueSoon':       return { label: 'PM Due Soon',   badge: 'badge-amber', dot: 'amber' };
    case 'ActiveJobOpen': return { label: 'PM Job Open',   badge: 'badge-blue',  dot: 'blue' };
    case 'OnTrack':       return { label: 'PM On Track',   badge: 'badge-green', dot: 'green' };
    case 'Paused':        return { label: 'Paused',        badge: 'badge-muted', dot: 'muted' };
    default:              return { label: 'No PM Plan',    badge: 'badge-muted', dot: 'muted' };
  }
}

export function parseApiError(err: any): { message: string; code?: string; details?: any } {
  const raw = err?.message || String(err || 'An error occurred');
  try {
    const parsed = JSON.parse(raw);
    if (parsed && typeof parsed === 'object') {
      return {
        message: parsed.message || parsed.title || raw,
        code: parsed.code,
        details: parsed.details,
      };
    }
  } catch {
    // Plain text error
  }
  return { message: raw };
}

export function formatHours(val: number | null | undefined, unit = 'Hours'): string {
  if (val === null || val === undefined || Number.isNaN(val)) return '—';
  const suffix = unit.toLowerCase().startsWith('k') ? 'km' : 'h';
  return `${Number(val).toLocaleString(undefined, { maximumFractionDigits: 1 })} ${suffix}`;
}
