'use client';

import {
  Search, Plus, Wrench, AlertTriangle, CheckCircle2, DollarSign,
  Download, Upload, FileSpreadsheet, Edit2, Gauge, ArrowUpRight,
  Building2, Filter, RotateCcw, Clock
} from 'lucide-react';
import { useState, useEffect, useRef, useMemo } from 'react';
import { useRouter } from 'next/navigation';
import { equipmentApi, departmentsApi, customersApi } from '@/lib/api';
import SlideOver from '@/components/SlideOver';
import { useDictionary } from '@/lib/DictionaryContext';
import ResponsiveTable from '@/components/ResponsiveTable';
import { useToast } from '@/components/ui/ToastProvider';
import { TableSkeleton, EmptyState, ErrorState } from '@/components/ui/PageStates';
import {
  EQUIPMENT_CATEGORIES, EQUIPMENT_STATUSES, getCategoryLabel,
  getPmBadge, parseApiError, formatHours
} from '@/lib/equipmentMeta';

interface AssetFormState {
  name: string;
  fleetNumber: string;
  category: number;
  serialNumber: string;
  modelNumber: string;
  manufacturer: string;
  registrationNumber: string;
  yearOfManufacture: string;
  location: string;
  departmentId: string;
  customerId: string;
  status: number;
  hourlyRate: string;
  currentOperatingHours: string;
  meterUnit: string;
  scheduledHoursPerDay: string;
  notes: string;
}

const BLANK_FORM: AssetFormState = {
  name: '',
  fleetNumber: '',
  category: 2,
  serialNumber: '',
  modelNumber: '',
  manufacturer: '',
  registrationNumber: '',
  yearOfManufacture: '',
  location: '',
  departmentId: '',
  customerId: '',
  status: 0,
  hourlyRate: '150',
  currentOperatingHours: '0',
  meterUnit: 'Hours',
  scheduledHoursPerDay: '',
  notes: '',
};

export default function AssetsPage() {
  const router = useRouter();
  const { t, formatMoney } = useDictionary();
  const toast = useToast();
  const equipLabel = t('Equipment', 'Equipment');

  const [assets, setAssets] = useState<any[]>([]);
  const [departments, setDepartments] = useState<any[]>([]);
  const [customers, setCustomers] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  // Filters
  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('all');
  const [statusFilter, setStatusFilter] = useState('all');
  const [departmentFilter, setDepartmentFilter] = useState('all');
  const [customerFilter, setCustomerFilter] = useState('all');
  const [pmDueOnly, setPmDueOnly] = useState(false);
  const [showDecommissioned, setShowDecommissioned] = useState(false);

  // Drawer
  const [slideMode, setSlideMode] = useState<'create' | 'edit' | null>(null);
  const [editTarget, setEditTarget] = useState<any>(null);
  const [formData, setFormData] = useState<AssetFormState>(BLANK_FORM);
  const [saving, setSaving] = useState(false);

  // Import / Export
  const fileInputRef = useRef<HTMLInputElement>(null);
  const [importing, setImporting] = useState(false);
  const [exporting, setExporting] = useState(false);

  const fetchRegistry = async (includeDecomm = showDecommissioned) => {
    setLoading(true);
    setLoadError(null);
    try {
      const data = await equipmentApi.getRegistry(includeDecomm);
      setAssets(Array.isArray(data) ? data : []);
    } catch (err: any) {
      setLoadError(parseApiError(err).message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchRegistry(showDecommissioned);
  }, [showDecommissioned]);

  useEffect(() => {
    departmentsApi.getAll().then(d => setDepartments(Array.isArray(d) ? d : [])).catch(() => {});
    customersApi.getAll().then(c => setCustomers(Array.isArray(c) ? c : [])).catch(() => {});
  }, []);

  const handleExport = async () => {
    setExporting(true);
    try {
      const res = await fetch('/api/export/equipment/excel', { credentials: 'include' });
      if (!res.ok) throw new Error('Export failed');
      const blob = await res.blob();
      const url = window.URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `equipment-fleet-${new Date().toISOString().slice(0, 10)}.xlsx`;
      document.body.appendChild(a);
      a.click();
      a.remove();
      window.URL.revokeObjectURL(url);
      toast.success('Fleet register exported to Excel.');
    } catch (err: any) {
      toast.error(parseApiError(err).message || 'Export failed');
    } finally {
      setExporting(false);
    }
  };

  const handleImport = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setImporting(true);
    const fd = new FormData();
    fd.append('file', file);
    try {
      const res = await fetch('/api/equipment/import', {
        method: 'POST',
        credentials: 'include',
        body: fd,
      });
      const text = await res.text();
      if (!res.ok) {
        let msg = 'Import failed';
        try { const j = JSON.parse(text); msg = j.message || msg; } catch { if (text) msg = text; }
        throw new Error(msg);
      }
      const data = text ? JSON.parse(text) : {};
      toast.success(data.message || 'Equipment imported successfully.');
      fetchRegistry();
    } catch (err: any) {
      toast.error(parseApiError(err).message || 'Failed to import equipment');
    } finally {
      setImporting(false);
      if (fileInputRef.current) fileInputRef.current.value = '';
    }
  };

  const openCreate = () => {
    setFormData(BLANK_FORM);
    setEditTarget(null);
    setSlideMode('create');
  };

  const openEdit = (asset: any, e?: React.MouseEvent) => {
    if (e) e.stopPropagation();
    setFormData({
      name: asset.name || '',
      fleetNumber: asset.fleetNumber || '',
      category: asset.category ?? 0,
      serialNumber: asset.serialNumber || '',
      modelNumber: asset.modelNumber || '',
      manufacturer: asset.manufacturer || '',
      registrationNumber: asset.registrationNumber || '',
      yearOfManufacture: asset.yearOfManufacture ? String(asset.yearOfManufacture) : '',
      location: asset.location || '',
      departmentId: asset.departmentId ? String(asset.departmentId) : '',
      customerId: asset.customerId ? String(asset.customerId) : '',
      status: asset.status ?? 0,
      hourlyRate: asset.hourlyRate != null ? String(asset.hourlyRate) : '150',
      currentOperatingHours: asset.currentOperatingHours != null ? String(asset.currentOperatingHours) : '0',
      meterUnit: asset.meterUnit || 'Hours',
      scheduledHoursPerDay: asset.scheduledHoursPerDay != null ? String(asset.scheduledHoursPerDay) : '',
      notes: asset.notes || '',
    });
    setEditTarget(asset);
    setSlideMode('edit');
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSaving(true);
    try {
      const payload: any = {
        name: formData.name.trim(),
        fleetNumber: formData.fleetNumber.trim() || null,
        category: Number(formData.category),
        serialNumber: formData.serialNumber.trim(),
        modelNumber: formData.modelNumber.trim() || null,
        manufacturer: formData.manufacturer.trim() || null,
        registrationNumber: formData.registrationNumber.trim() || null,
        yearOfManufacture: formData.yearOfManufacture ? parseInt(formData.yearOfManufacture, 10) : null,
        location: formData.location.trim() || null,
        departmentId: formData.departmentId ? parseInt(formData.departmentId, 10) : null,
        customerId: formData.customerId ? parseInt(formData.customerId, 10) : null,
        status: Number(formData.status),
        hourlyRate: parseFloat(formData.hourlyRate) || 0,
        meterUnit: formData.meterUnit || 'Hours',
        scheduledHoursPerDay: formData.scheduledHoursPerDay ? parseFloat(formData.scheduledHoursPerDay) : null,
        notes: formData.notes.trim() || null,
      };

      if (slideMode === 'edit' && editTarget) {
        await equipmentApi.update(editTarget.id, { id: editTarget.id, ...payload });
        toast.success(`${payload.name} updated.`);
      } else {
        payload.currentOperatingHours = parseFloat(formData.currentOperatingHours) || 0;
        payload.latestRawMeterReading = payload.currentOperatingHours;
        const created = await equipmentApi.create(payload);
        toast.success(`${payload.name} registered in fleet.`);
        if (created?.id) {
          setSlideMode(null);
          await fetchRegistry();
          return;
        }
      }
      setSlideMode(null);
      fetchRegistry();
    } catch (err: any) {
      toast.error(parseApiError(err).message);
    } finally {
      setSaving(false);
    }
  };

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return assets.filter(a => {
      if (q) {
        const hay = [
          a.name, a.fleetNumber, a.serialNumber, a.modelNumber,
          a.manufacturer, a.registrationNumber, a.location, a.customerName
        ].filter(Boolean).join(' ').toLowerCase();
        if (!hay.includes(q)) return false;
      }
      if (categoryFilter !== 'all' && String(a.category) !== categoryFilter) return false;
      if (statusFilter !== 'all' && String(a.status) !== statusFilter) return false;
      if (departmentFilter !== 'all' && String(a.departmentId ?? '') !== departmentFilter) return false;
      if (customerFilter !== 'all' && String(a.customerId ?? '') !== customerFilter) return false;
      if (pmDueOnly && a.pmStatus !== 'Overdue' && a.pmStatus !== 'DueSoon') return false;
      return true;
    });
  }, [assets, search, categoryFilter, statusFilter, departmentFilter, customerFilter, pmDueOnly]);

  const kpis = useMemo(() => {
    const active = assets.filter(a => a.status !== 5);
    const operational = active.filter(a => a.status === 0).length;
    const inWorkshopOrDown = active.filter(a => a.status >= 1 && a.status <= 4).length;
    const pmAttention = active.filter(a => a.pmStatus === 'Overdue' || a.pmStatus === 'DueSoon').length;
    const pmOverdue = active.filter(a => a.pmStatus === 'Overdue').length;
    const finalizedSpend = assets.reduce((s, a) => s + (a.lifetimeFinalizedSpend || 0), 0);
    const openWip = assets.reduce((s, a) => s + (a.openWipCost || 0), 0);
    return {
      totalActive: active.length,
      decommissioned: assets.length - active.length,
      operational,
      operationalPct: active.length > 0 ? Math.round((operational / active.length) * 100) : 0,
      inWorkshopOrDown,
      pmAttention,
      pmOverdue,
      finalizedSpend,
      openWip,
    };
  }, [assets]);

  const hasActiveFilters = search || categoryFilter !== 'all' || statusFilter !== 'all' || departmentFilter !== 'all' || customerFilter !== 'all' || pmDueOnly;

  const resetFilters = () => {
    setSearch('');
    setCategoryFilter('all');
    setStatusFilter('all');
    setDepartmentFilter('all');
    setCustomerFilter('all');
    setPmDueOnly(false);
  };

  return (
    <div>
      {/* Hidden Import File Input */}
      <input
        ref={fileInputRef}
        type="file"
        accept=".csv,.xlsx"
        style={{ display: 'none' }}
        onChange={handleImport}
      />

      {/* Register / Edit Drawer */}
      <SlideOver
        open={!!slideMode}
        onClose={() => setSlideMode(null)}
        title={slideMode === 'edit' ? `Edit Asset — ${editTarget?.name}` : `Register ${equipLabel}`}
        subtitle={slideMode === 'edit'
          ? 'Update fleet identity, ownership, operating schedule, and status.'
          : 'Add heavy equipment or industrial machinery to the fleet register.'}
        width={600}
      >
        <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="form-row">
            <div className="form-field">
              <label className="form-label">{equipLabel} Name *</label>
              <input
                type="text"
                className="form-input"
                required
                autoFocus
                value={formData.name}
                onChange={e => setFormData({ ...formData, name: e.target.value })}
                placeholder="e.g. CAT 745C Articulated Dump Truck"
              />
            </div>
            <div className="form-field">
              <label className="form-label">Fleet Number</label>
              <input
                className="form-input"
                value={formData.fleetNumber}
                onChange={e => setFormData({ ...formData, fleetNumber: e.target.value })}
                placeholder="e.g. ADT-04, EXC-336"
              />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Equipment Category</label>
              <select
                className="form-select"
                value={formData.category}
                onChange={e => setFormData({ ...formData, category: Number(e.target.value) })}
              >
                {EQUIPMENT_CATEGORIES.map(c => (
                  <option key={c.value} value={c.value}>{c.label}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Operational Status</label>
              <select
                className="form-select"
                value={formData.status}
                disabled={editTarget?.status === 5}
                onChange={e => setFormData({ ...formData, status: Number(e.target.value) })}
              >
                {[0, 1, 2, 3, 4].map(code => (
                  <option key={code} value={code}>{EQUIPMENT_STATUSES[code].label}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Manufacturer / OEM</label>
              <input
                className="form-input"
                value={formData.manufacturer}
                onChange={e => setFormData({ ...formData, manufacturer: e.target.value })}
                placeholder="e.g. Caterpillar, Komatsu, Volvo"
              />
            </div>
            <div className="form-field">
              <label className="form-label">Model</label>
              <input
                className="form-input"
                value={formData.modelNumber}
                onChange={e => setFormData({ ...formData, modelNumber: e.target.value })}
                placeholder="e.g. 336D2L, 745C"
              />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Serial Number *</label>
              <input
                className="form-input"
                required
                value={formData.serialNumber}
                onChange={e => setFormData({ ...formData, serialNumber: e.target.value })}
                placeholder="e.g. CAT0336DKJ89012"
              />
            </div>
            <div className="form-field">
              <label className="form-label">Registration / License #</label>
              <input
                className="form-input"
                value={formData.registrationNumber}
                onChange={e => setFormData({ ...formData, registrationNumber: e.target.value })}
                placeholder="Optional road/site reg."
              />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Year of Manufacture</label>
              <input
                type="number"
                min={1950}
                max={2100}
                className="form-input"
                value={formData.yearOfManufacture}
                onChange={e => setFormData({ ...formData, yearOfManufacture: e.target.value })}
                placeholder="e.g. 2021"
              />
            </div>
            <div className="form-field">
              <label className="form-label">Operating Location / Site</label>
              <input
                className="form-input"
                value={formData.location}
                onChange={e => setFormData({ ...formData, location: e.target.value })}
                placeholder="e.g. Pit 3, Workshop Bay B"
              />
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Customer / Equipment Owner</label>
              <select
                className="form-select"
                value={formData.customerId}
                onChange={e => setFormData({ ...formData, customerId: e.target.value })}
              >
                <option value="">Internal / Company Owned</option>
                {customers.map(c => (
                  <option key={c.id} value={c.id}>{c.name}</option>
                ))}
              </select>
            </div>
            <div className="form-field">
              <label className="form-label">Workshop Department</label>
              <select
                className="form-select"
                value={formData.departmentId}
                onChange={e => setFormData({ ...formData, departmentId: e.target.value })}
              >
                <option value="">Unassigned</option>
                {departments.map(d => (
                  <option key={d.id} value={d.id}>{d.name}</option>
                ))}
              </select>
            </div>
          </div>

          <div className="divider" style={{ margin: '4px 0' }} />

          <div className="form-row">
            {slideMode === 'create' ? (
              <div className="form-field">
                <label className="form-label">Initial Operating Hours</label>
                <input
                  type="number"
                  step="0.1"
                  min={0}
                  className="form-input"
                  value={formData.currentOperatingHours}
                  onChange={e => setFormData({ ...formData, currentOperatingHours: e.target.value })}
                />
                <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                  Creates the opening entry in the audited meter ledger.
                </span>
              </div>
            ) : (
              <div className="form-field">
                <label className="form-label">Current Operating Hours</label>
                <input
                  className="form-input"
                  readOnly
                  value={formatHours(editTarget?.currentOperatingHours, editTarget?.meterUnit)}
                  style={{ background: 'var(--bg-secondary)', color: 'var(--text-secondary)', cursor: 'not-allowed' }}
                />
                <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                  Update via the audited Meter Log inside the 360° Dossier.
                </span>
              </div>
            )}

            <div className="form-field">
              <label className="form-label">Meter Unit</label>
              <select
                className="form-select"
                value={formData.meterUnit}
                onChange={e => setFormData({ ...formData, meterUnit: e.target.value })}
              >
                <option value="Hours">Hours (SMR / HMU)</option>
                <option value="Kilometers">Kilometers (Odometer)</option>
              </select>
            </div>
          </div>

          <div className="form-row">
            <div className="form-field">
              <label className="form-label">Scheduled Operating Hours / Day</label>
              <input
                type="number"
                step="0.5"
                min={0.5}
                max={24}
                className="form-input"
                value={formData.scheduledHoursPerDay}
                onChange={e => setFormData({ ...formData, scheduledHoursPerDay: e.target.value })}
                placeholder="Optional (e.g. 16 or 20)"
              />
              <span style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                Enables nominal scheduled availability tracking in dossier.
              </span>
            </div>
            <div className="form-field">
              <label className="form-label">Idle / Downtime Burden Rate (per hr)</label>
              <input
                type="number"
                step="0.01"
                min={0}
                className="form-input"
                value={formData.hourlyRate}
                onChange={e => setFormData({ ...formData, hourlyRate: e.target.value })}
              />
            </div>
          </div>

          <div className="form-field">
            <label className="form-label">Technical / Operational Notes</label>
            <textarea
              className="form-textarea"
              rows={2}
              value={formData.notes}
              onChange={e => setFormData({ ...formData, notes: e.target.value })}
              placeholder="Warranty terms, special tooling requirements, or site notes…"
            />
          </div>

          <div style={{ marginTop: 8, display: 'flex', gap: 10, justifyContent: 'flex-end' }}>
            <button type="button" className="btn btn-secondary" onClick={() => setSlideMode(null)} disabled={saving}>
              Cancel
            </button>
            <button type="submit" className="btn btn-primary" disabled={saving}>
              {saving ? 'Saving…' : slideMode === 'edit' ? 'Save Changes' : `Register ${equipLabel}`}
            </button>
          </div>
        </form>
      </SlideOver>

      {/* Page Header */}
      <div className="page-header">
        <div className="page-header-left">
          <h1 className="page-title">{equipLabel} &amp; Fleet Registry</h1>
          <p className="page-subtitle">
            Manage heavy equipment identity, operating hours, preventive maintenance readiness, and lifecycle maintenance costs.
          </p>
        </div>
        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <button
            className="btn btn-ghost btn-sm"
            onClick={() => { window.location.href = '/api/export/equipment/template'; }}
            title="Download Excel import template"
          >
            <FileSpreadsheet size={14} /> Template
          </button>
          <button
            className="btn btn-secondary btn-sm"
            onClick={() => fileInputRef.current?.click()}
            disabled={importing}
          >
            <Upload size={14} /> {importing ? 'Importing…' : 'Import'}
          </button>
          <button
            className="btn btn-secondary btn-sm"
            onClick={handleExport}
            disabled={exporting}
          >
            <Download size={14} /> {exporting ? 'Exporting…' : 'Export'}
          </button>
          <button className="btn btn-primary" onClick={openCreate}>
            <Plus size={15} /> Register {equipLabel}
          </button>
        </div>
      </div>

      {/* 5-Card Fleet KPI Strip */}
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(185px, 1fr))', gap: 14, marginBottom: 20 }}>
        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Active Fleet</div>
              <div className="stat-value" style={{ marginTop: 6 }}>{kpis.totalActive}</div>
              <div className="stat-change">
                {showDecommissioned && kpis.decommissioned > 0
                  ? `+ ${kpis.decommissioned} decommissioned`
                  : 'Tracked workshop assets'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-blue-dim)', color: 'var(--accent-blue)' }}>
              <Building2 size={16} />
            </div>
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Operational</div>
              <div className="stat-value" style={{ marginTop: 6, color: 'var(--accent-emerald)' }}>{kpis.operational}</div>
              <div className="stat-change">{kpis.operationalPct}% of active fleet</div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-emerald-dim)', color: 'var(--accent-emerald)' }}>
              <CheckCircle2 size={16} />
            </div>
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">In Workshop / Down</div>
              <div className="stat-value" style={{ marginTop: 6, color: kpis.inWorkshopOrDown > 0 ? 'var(--accent-amber)' : 'var(--text-primary)' }}>
                {kpis.inWorkshopOrDown}
              </div>
              <div className="stat-change">Workshop, parts, or overhaul</div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--accent-amber-dim)', color: 'var(--accent-amber)' }}>
              <Wrench size={16} />
            </div>
          </div>
        </div>

        <div className="stat-card" style={{ cursor: kpis.pmAttention > 0 ? 'pointer' : 'default' }} onClick={() => kpis.pmAttention > 0 && setPmDueOnly(v => !v)}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">PM Due / Overdue</div>
              <div className="stat-value" style={{ marginTop: 6, color: kpis.pmOverdue > 0 ? 'var(--accent-rose)' : kpis.pmAttention > 0 ? 'var(--accent-amber)' : 'var(--text-primary)' }}>
                {kpis.pmAttention}
              </div>
              <div className="stat-change">
                {kpis.pmOverdue > 0 ? `${kpis.pmOverdue} overdue · click to filter` : 'All scheduled PMs current'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: kpis.pmOverdue > 0 ? 'var(--accent-rose-dim)' : 'var(--accent-indigo-dim)', color: kpis.pmOverdue > 0 ? 'var(--accent-rose)' : 'var(--accent-indigo)' }}>
              <AlertTriangle size={16} />
            </div>
          </div>
        </div>

        <div className="stat-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start' }}>
            <div>
              <div className="stat-label">Lifetime Maint. Spend</div>
              <div className="stat-value" style={{ marginTop: 6, fontSize: 22 }}>{formatMoney(kpis.finalizedSpend)}</div>
              <div className="stat-change">
                {kpis.openWip > 0 ? `+ ${formatMoney(kpis.openWip)} open WIP` : 'Finalized maintenance ledger'}
              </div>
            </div>
            <div className="stat-icon" style={{ background: 'var(--bg-app)', color: 'var(--text-secondary)' }}>
              <DollarSign size={16} />
            </div>
          </div>
        </div>
      </div>

      {/* Registry Card */}
      <div className="card-elevated" style={{ padding: 0, overflow: 'hidden' }}>
        {/* Multi-Filter Toolbar */}
        <div style={{
          padding: '12px 16px',
          borderBottom: '1px solid var(--border-subtle)',
          display: 'flex',
          flexWrap: 'wrap',
          gap: 10,
          alignItems: 'center',
          background: 'var(--bg-card)',
        }}>
          <div style={{ position: 'relative', flex: '1 1 240px', minWidth: 200 }}>
            <Search size={14} style={{ position: 'absolute', left: 10, top: '50%', transform: 'translateY(-50%)', color: 'var(--text-muted)' }} />
            <input
              className="search-input"
              style={{ width: '100%', paddingLeft: 32 }}
              placeholder="Search fleet #, name, serial, OEM, owner, location…"
              value={search}
              onChange={e => setSearch(e.target.value)}
            />
          </div>

          <select className="form-select" style={{ width: 'auto', minWidth: 155, minHeight: 34, padding: '5px 10px', fontSize: 13 }} value={categoryFilter} onChange={e => setCategoryFilter(e.target.value)}>
            <option value="all">All Categories</option>
            {EQUIPMENT_CATEGORIES.map(c => <option key={c.value} value={String(c.value)}>{c.label}</option>)}
          </select>

          <select className="form-select" style={{ width: 'auto', minWidth: 140, minHeight: 34, padding: '5px 10px', fontSize: 13 }} value={statusFilter} onChange={e => setStatusFilter(e.target.value)}>
            <option value="all">All Statuses</option>
            {Object.entries(EQUIPMENT_STATUSES).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
          </select>

          <select className="form-select" style={{ width: 'auto', minWidth: 145, minHeight: 34, padding: '5px 10px', fontSize: 13 }} value={customerFilter} onChange={e => setCustomerFilter(e.target.value)}>
            <option value="all">All Owners</option>
            {customers.map(c => <option key={c.id} value={String(c.id)}>{c.name}</option>)}
          </select>

          <select className="form-select" style={{ width: 'auto', minWidth: 145, minHeight: 34, padding: '5px 10px', fontSize: 13 }} value={departmentFilter} onChange={e => setDepartmentFilter(e.target.value)}>
            <option value="all">All Departments</option>
            {departments.map(d => <option key={d.id} value={String(d.id)}>{d.name}</option>)}
          </select>

          <button
            type="button"
            className={`btn btn-sm ${pmDueOnly ? 'btn-danger' : 'btn-secondary'}`}
            onClick={() => setPmDueOnly(v => !v)}
          >
            <Clock size={13} /> PM Due Only
          </button>

          <label style={{ display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 12.5, color: 'var(--text-secondary)', cursor: 'pointer', marginLeft: 'auto' }}>
            <input
              type="checkbox"
              checked={showDecommissioned}
              onChange={e => setShowDecommissioned(e.target.checked)}
              style={{ accentColor: 'var(--accent-blue)' }}
            />
            Show Decommissioned
          </label>

          {hasActiveFilters && (
            <button type="button" className="btn btn-ghost btn-sm" onClick={resetFilters}>
              <RotateCcw size={12} /> Clear
            </button>
          )}
        </div>

        {loadError ? (
          <div style={{ padding: 24 }}>
            <ErrorState message={loadError} onRetry={() => fetchRegistry()} />
          </div>
        ) : (
          <ResponsiveTable>
            <table className="data-table">
              <thead>
                <tr>
                  <th>{equipLabel} &amp; Fleet #</th>
                  <th>Category &amp; OEM</th>
                  <th>Owner &amp; Location</th>
                  <th style={{ textAlign: 'right' }}>Operating Hours</th>
                  <th>Status</th>
                  <th>PM Readiness</th>
                  <th style={{ textAlign: 'right' }}>Maint. Spend</th>
                  <th style={{ textAlign: 'right' }}>Actions</th>
                </tr>
              </thead>
              <tbody>
                {loading ? (
                  <TableSkeleton rows={5} cols={8} />
                ) : filtered.length === 0 ? (
                  <tr>
                    <td colSpan={8}>
                      <EmptyState
                        icon={<Wrench size={22} />}
                        title={hasActiveFilters ? 'No matching equipment' : `No ${equipLabel.toLowerCase()}s registered`}
                        description={hasActiveFilters
                          ? 'Adjust your filters or search query to view fleet assets.'
                          : 'Register heavy equipment and workshop assets to track hours, components, preventive maintenance, and lifecycle spend.'}
                        action={hasActiveFilters
                          ? <button className="btn btn-secondary btn-sm" onClick={resetFilters}><Filter size={13} /> Clear Filters</button>
                          : <button className="btn btn-primary btn-sm" onClick={openCreate}><Plus size={14} /> Register {equipLabel}</button>}
                      />
                    </td>
                  </tr>
                ) : filtered.map(asset => {
                  const sc = EQUIPMENT_STATUSES[asset.status] ?? EQUIPMENT_STATUSES[0];
                  const pm = getPmBadge(asset.pmStatus);
                  return (
                    <tr
                      key={asset.id}
                      style={{ cursor: 'pointer', opacity: asset.status === 5 ? 0.68 : 1 }}
                      onClick={() => router.push(`/dashboard/assets/${asset.id}`)}
                    >
                      <td data-label={equipLabel}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                          <div>
                            <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                              {asset.fleetNumber && (
                                <span className="text-mono" style={{
                                  fontSize: 11.5,
                                  padding: '1px 6px',
                                  borderRadius: 4,
                                  background: 'var(--accent-blue-dim)',
                                  color: 'var(--accent-blue)',
                                  border: '1px solid var(--accent-blue-border)',
                                }}>
                                  {asset.fleetNumber}
                                </span>
                              )}
                              <span style={{ fontWeight: 600, color: 'var(--text-primary)' }}>{asset.name}</span>
                            </div>
                            <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)', marginTop: 2 }}>
                              S/N: {asset.serialNumber || '—'}
                              {asset.registrationNumber ? ` · Reg: ${asset.registrationNumber}` : ''}
                              {asset.componentCount > 0 ? ` · ${asset.componentCount} systems` : ''}
                            </div>
                          </div>
                        </div>
                      </td>

                      <td data-label="Category & OEM">
                        <div style={{ fontSize: 13, fontWeight: 500, color: 'var(--text-primary)' }}>
                          {getCategoryLabel(asset.category)}
                        </div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                          {[asset.manufacturer, asset.modelNumber, asset.yearOfManufacture].filter(Boolean).join(' · ') || '—'}
                        </div>
                      </td>

                      <td data-label="Owner & Location">
                        <div style={{ fontSize: 13, color: 'var(--text-primary)', fontWeight: 500 }}>
                          {asset.customerName || 'Internal Fleet'}
                        </div>
                        <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>
                          {[asset.location, asset.departmentName].filter(Boolean).join(' · ') || '—'}
                        </div>
                      </td>

                      <td data-label="Operating Hours" style={{ textAlign: 'right' }}>
                        <div style={{ display: 'inline-flex', alignItems: 'center', gap: 5, fontWeight: 600, fontSize: 13, color: 'var(--text-primary)' }}>
                          <Gauge size={13} style={{ color: 'var(--text-tertiary)' }} />
                          {formatHours(asset.currentOperatingHours, asset.meterUnit)}
                        </div>
                        <div style={{ fontSize: 11, color: 'var(--text-tertiary)' }}>
                          {asset.lastMeterReadingDate
                            ? `Updated ${new Date(asset.lastMeterReadingDate).toLocaleDateString()}`
                            : 'No reading logged'}
                        </div>
                      </td>

                      <td data-label="Status">
                        <span className={`badge ${sc.badge}`}>
                          <span className={`status-dot ${sc.dot}`} />
                          {sc.label}
                        </span>
                        {asset.activeJobsCount > 0 && (
                          <div style={{ fontSize: 11, color: 'var(--accent-blue)', fontWeight: 500, marginTop: 3 }}>
                            {asset.activeJobsCount} active job{asset.activeJobsCount > 1 ? 's' : ''}
                          </div>
                        )}
                      </td>

                      <td data-label="PM Readiness">
                        <span className={`badge ${pm.badge}`}>
                          <span className={`status-dot ${pm.dot}`} />
                          {pm.label}
                        </span>
                        {asset.pmActivePlansCount > 0 && (
                          <div style={{ fontSize: 11, color: 'var(--text-tertiary)', marginTop: 3 }}>
                            {asset.pmOverdueCount > 0
                              ? `${asset.pmOverdueCount} overdue of ${asset.pmActivePlansCount}`
                              : asset.pmDueSoonCount > 0
                                ? `${asset.pmDueSoonCount} due soon of ${asset.pmActivePlansCount}`
                                : `${asset.pmActivePlansCount} active plan${asset.pmActivePlansCount > 1 ? 's' : ''}`}
                          </div>
                        )}
                      </td>

                      <td data-label="Maint. Spend" style={{ textAlign: 'right' }}>
                        <div style={{ fontWeight: 600, fontSize: 13, color: asset.lifetimeFinalizedSpend > 0 ? 'var(--text-primary)' : 'var(--text-muted)' }}>
                          {asset.lifetimeFinalizedSpend > 0 ? formatMoney(asset.lifetimeFinalizedSpend) : '—'}
                        </div>
                        {asset.openWipCost > 0 && (
                          <div style={{ fontSize: 11, color: 'var(--accent-amber)', fontWeight: 500 }}>
                            +{formatMoney(asset.openWipCost)} WIP
                          </div>
                        )}
                      </td>

                      <td data-label="Actions" style={{ textAlign: 'right' }} onClick={e => e.stopPropagation()}>
                        <div style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                          <button
                            className="btn btn-secondary btn-sm"
                            onClick={() => router.push(`/dashboard/assets/${asset.id}`)}
                            title="Open Equipment 360° Dossier"
                          >
                            Dossier <ArrowUpRight size={13} />
                          </button>
                          <button
                            className="icon-btn"
                            onClick={e => openEdit(asset, e)}
                            title="Edit equipment"
                          >
                            <Edit2 size={14} />
                          </button>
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
    </div>
  );
}
