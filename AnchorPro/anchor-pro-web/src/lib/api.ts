// Always use relative paths — Next.js rewrites proxy /api/* to backend
const API_BASE = '';

import { setOfflineData, getOfflineData, enqueueSync, getSyncQueue, dequeueSync } from './db';

/**
 * Flush the offline sync queue
 */
export async function flushSyncQueue() {
  if (typeof navigator !== 'undefined' && !navigator.onLine) return;
  const queue = await getSyncQueue();
  for (const item of queue) {
    try {
      await fetch(item.url, {
        method: item.method,
        headers: item.headers,
        body: item.body ? JSON.stringify(item.body) : undefined,
      });
      await dequeueSync(item.id);
    } catch (err) {
      console.error('Failed to sync offline item', item.id, err);
    }
  }
}

if (typeof window !== 'undefined') {
  window.addEventListener('online', flushSyncQueue);
}

async function apiFetch<T>(path: string): Promise<T> {
  const url = `${API_BASE}${path}`;
  if (typeof navigator !== 'undefined' && !navigator.onLine) {
    const offlineData = await getOfflineData(url);
    if (offlineData) return offlineData as T;
    throw new Error('Offline and no cached data available');
  }

  let res;
  try {
    res = await fetch(url, {
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      cache: 'no-store',
    });
  } catch (err) {
    // Network error (server unreachable)
    const offlineData = await getOfflineData(url);
    if (offlineData) return offlineData as T;
    throw new Error('Server unreachable and no cached data available');
  }
  if (!res.ok) {
    if (res.status === 401 && typeof window !== 'undefined' && !path.includes('/auth/login') && !path.includes('/auth/me')) {
      window.location.href = '/login';
    }
    let errMsg = `API error ${res.status} on ${path}`;
    try {
      const text = await res.text();
      if (text) errMsg = text;
    } catch {}
    throw new Error(errMsg);
  }
  if (res.status === 204) return null as T;
  const text = await res.text();
  if (!text) return null as T;
  const data = JSON.parse(text) as T;
  
  // Cache the response for offline use
  await setOfflineData(url, data);
  
  return data;
}

function sanitizeRequestBody(body: any): any {
  if (!body) return body;
  if (typeof FormData !== 'undefined' && body instanceof FormData) return body;
  
  const clean = (val: any): any => {
    if (val === null || val === undefined) return val;
    if (Array.isArray(val)) return val.map(clean);
    if (typeof val === 'object') {
      const copy: any = {};
      for (const k of Object.keys(val)) {
        const v = val[k];
        if (typeof v === 'string' && v.trim() === '') {
          copy[k] = null;
        } else if (typeof v === 'object') {
          copy[k] = clean(v);
        } else {
          copy[k] = v;
        }
      }
      return copy;
    }
    return val;
  };
  return clean(body);
}

async function apiPost<T>(path: string, body: any): Promise<T> {
  const sanitized = sanitizeRequestBody(body);
  const url = `${API_BASE}${path}`;
  
  if (typeof navigator !== 'undefined' && !navigator.onLine) {
    await enqueueSync(url, 'POST', sanitized, { 'Content-Type': 'application/json' });
    return { id: 'offline-' + Date.now(), _offline: true, ...sanitized } as T;
  }

  let res;
  try {
    res = await fetch(url, {
      method: 'POST',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(sanitized),
    });
  } catch (err) {
    // Network error (server unreachable)
    if (path.includes('/auth/')) {
      throw new Error('Cannot reach server to authenticate.');
    }
    await enqueueSync(url, 'POST', sanitized, { 'Content-Type': 'application/json' });
    return { id: 'offline-' + Date.now(), _offline: true, ...sanitized } as T;
  }
  if (!res.ok) {
    if (res.status === 401 && typeof window !== 'undefined' && !path.includes('/auth/login') && !path.includes('/auth/me')) {
      window.location.href = '/login';
    }
    let errMsg = `POST error ${res.status} on ${path}`;
    try {
      const text = await res.text();
      if (text) errMsg = text;
    } catch {}
    throw new Error(errMsg);
  }
  if (res.status === 204) return null as T;
  const text = await res.text();
  if (!text) return null as T;
  return JSON.parse(text) as T;
}

async function apiPut<T>(path: string, body: any): Promise<T> {
  const sanitized = sanitizeRequestBody(body);
  const url = `${API_BASE}${path}`;

  if (typeof navigator !== 'undefined' && !navigator.onLine) {
    await enqueueSync(url, 'PUT', sanitized, { 'Content-Type': 'application/json' });
    return { _offline: true, ...sanitized } as T;
  }

  let res;
  try {
    res = await fetch(url, {
      method: 'PUT',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(sanitized),
    });
  } catch (err) {
    await enqueueSync(url, 'PUT', sanitized, { 'Content-Type': 'application/json' });
    return { _offline: true, ...sanitized } as T;
  }
  if (!res.ok) {
    if (res.status === 401 && typeof window !== 'undefined' && !path.includes('/auth/login') && !path.includes('/auth/me')) {
      window.location.href = '/login';
    }
    let errMsg = `PUT error ${res.status} on ${path}`;
    try {
      const text = await res.text();
      if (text) errMsg = text;
    } catch {}
    throw new Error(errMsg);
  }
  if (res.status === 204) return {} as T;
  const text = await res.text();
  if (!text) return {} as T;
  return JSON.parse(text) as T;
}

async function apiPatch<T>(path: string, body: any): Promise<T> {
  const sanitized = sanitizeRequestBody(body);
  const url = `${API_BASE}${path}`;
  let res;
  try {
    res = await fetch(url, {
      method: 'PATCH',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(sanitized),
    });
  } catch (err) {
    await enqueueSync(url, 'PATCH', sanitized, { 'Content-Type': 'application/json' });
    return { _offline: true, ...sanitized } as T;
  }
  if (!res.ok) {
    if (res.status === 401 && typeof window !== 'undefined' && !path.includes('/auth/login') && !path.includes('/auth/me')) {
      window.location.href = '/login';
    }
    let errMsg = `PATCH error ${res.status} on ${path}`;
    try {
      const text = await res.text();
      if (text) errMsg = text;
    } catch {}
    throw new Error(errMsg);
  }
  if (res.status === 204) return {} as T;
  const text = await res.text();
  if (!text) return {} as T;
  return JSON.parse(text) as T;
}

async function apiDelete(path: string): Promise<void> {
  const url = `${API_BASE}${path}`;
  if (typeof navigator !== 'undefined' && !navigator.onLine) {
    await enqueueSync(url, 'DELETE', null, { 'Content-Type': 'application/json' });
    return;
  }

  let res;
  try {
    res = await fetch(url, {
      method: 'DELETE',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
    });
  } catch (err) {
    await enqueueSync(url, 'DELETE', null, { 'Content-Type': 'application/json' });
    return;
  }
  if (!res.ok) {
    if (res.status === 401 && typeof window !== 'undefined' && !path.includes('/auth/login') && !path.includes('/auth/me')) {
      window.location.href = '/login';
    }
    let errMsg = `DELETE error ${res.status} on ${path}`;
    try {
      const text = await res.text();
      if (text) errMsg = text;
    } catch {}
    throw new Error(errMsg);
  }
}

// ─── Types ─────────────────────────────────────────────────────────────────────

export interface DashboardStats {
  jobsScheduledToday: number;
  jobsInProgress: number;
  jobsCompletedToday: number;
  activeTechnicians: number;
  overdueJobs: number;
  totalJobs: number;
  completedJobs: number;
  activeBreakdownsCount: number;
  recentActivity: RecentJob[];
  jobTypeDistribution: JobTypeStat[];
}

export interface RecentJob {
  jobNumber: string;
  description: string;
  status: string;
  priority: string;
  totalCost: number;
  equipment?: { name: string };
  jobType?: { name: string };
  assignedTechnician?: { userName: string; firstName?: string; lastName?: string };
}

export interface JobTypeStat {
  jobTypeName: string;
  count: number;
}

export interface PerformanceMetrics {
  completedJobsInPeriod: number;
  activeJobsCount: number;
  overdueJobsCount: number;
  avgLeadTimeHours: number;
  onTimeCompletionPercentage: number;
  technicianStats: TechnicianStat[];
  equipmentStats: EquipmentStat[];
  completionTrend: DailyJobTrend[];
  globalDowntime: DowntimeBreakdown[];
}

export interface TechnicianStat {
  technicianName: string;
  jobsCompleted: number;
  totalHoursWorked: number;
  avgJobTimeHours: number;
  utilizationPercentage: number;
}

export interface EquipmentStat {
  equipmentName: string;
  maintenanceJobsCount: number;
  totalMaintenanceHours: number;
  breakdownCount: number;
  mttr_Hours: number;
  mtbf_Hours: number;
  utilizationPercentage: number;
  predictedNextFailure?: string;
}

export interface DailyJobTrend {
  date: string;
  completedCount: number;
}

export interface DowntimeBreakdown {
  category: string;
  occurrenceCount: number;
  totalDurationHours: number;
}

export interface SystemHealth {
  databaseConnection: boolean;
  memoryUsageMB: number;
  uptime: string;
  osVersion: string;
  processorCount: number;
  serverTime: string;
  entityCounts: Record<string, number>;
}

export interface ExecutiveSnapshot {
  revenueMTD: number;
  outstandingInvoices: number;
  grossMarginPercent: number;
  averageMTTR: number;
  highestDowntimeAsset: string;
  technicianUtilization: number;
  activeJobs: number;
  safetyIncidents: number;
  laborCostTotal: number;
  partsCostTotal: number;
  directPurchaseCostTotal: number;
  subcontractingCostTotal: number;
}

export interface DepartmentalSnapshot {
  departmentName: string;
  jobCount: number;
  totalCost: number;
  safetyFlags: number;
  averageResolutionTime: number;
}

// ─── Auth API ── /api/auth ──────────────────────────────────────────────────────
export const authApi = {
  getMe:           ()           => apiFetch<any>('/api/auth/me'),
  login:           (data: any)  => apiPost<any>('/api/auth/login', data),
  logout:          ()           => apiPost<any>('/api/auth/logout', {}),
  forgotPassword:  (data: any)  => apiPost<any>('/api/auth/forgot-password', data),
  resetPassword:   (data: any)  => apiPost<any>('/api/auth/reset-password', data),
};

// ─── Users API ── /api/users ────────────────────────────────────────────────────
export const usersApi = {
  getAll:          ()                   => apiFetch<any[]>('/api/users'),
  getById:         (id: string)         => apiFetch<any>(`/api/users/${id}`),
  getMe:           ()                   => apiFetch<any>('/api/users/me'),
  create:          (data: any)          => apiPost<any>('/api/users', data),
  update:          (id: string, data: any) => apiPut<any>(`/api/users/${id}`, data),
  delete:          (id: string)         => apiDelete(`/api/users/${id}`),
  changePassword:  (id: string, data: any) => apiPost<any>(`/api/users/${id}/change-password`, data),
  deactivate:      (id: string)         => apiPatch<any>(`/api/users/${id}/deactivate`, {}),
  activate:        (id: string)         => apiPatch<any>(`/api/users/${id}/activate`, {}),
};

// ─── Dashboard API ── /api/dashboard (includes legacy aliases for existing pages) ─
export const dashboardApi = {
  // Real dashboard endpoints
  getStats:                    ()                    => apiFetch<DashboardStats>('/api/dashboard/stats'),
  getPerformance:              (days = 30)            => apiFetch<PerformanceMetrics>(`/api/dashboard/performance?days=${days}`),
  getHealth:                   ()                    => apiFetch<SystemHealth>('/api/dashboard/health'),
  getExecutive:                ()                    => apiFetch<ExecutiveSnapshot>('/api/dashboard/executive'),
  getDepartments:              ()                    => apiFetch<DepartmentalSnapshot[]>('/api/dashboard/departments'),
  getEquipmentPerformance:     (id: number, days = 30) => apiFetch<any>(`/api/dashboard/equipment/${id}?days=${days}`),
  // Legacy aliases — delegate to real APIs
  getJobCards:                 ()                    => jobCardsApi.getAll(),
  createJobCard:               (data: any)           => jobCardsApi.create(data),
  getEquipment:                ()                    => referenceDataApi.getEquipment(),
  getJobTypes:                 ()                    => referenceDataApi.getJobTypes(),
  getCustomers:                ()                    => customersApi.getAll(),
  getContracts:                ()                    => referenceDataApi.getContracts(),
  getReferenceDataTechnicians: ()                    => referenceDataApi.getTechnicians(),
  getTechnicians:              ()                    => referenceDataApi.getTechnicians(),
  getPurchaseOrders:           ()                    => procurementApi.getOrders(),
  getSuppliers:                ()                    => procurementApi.getSuppliers(),
  getInventoryItems:           ()                    => inventoryApi.getAll(),
  getAssets:                   ()                    => equipmentApi.getAll(),
  updateJobStatus:             (id: number, status: any) => jobCardsApi.updateStatus(id, status),
  addPartToJob:                (jobCardId: number, inventoryItemId: number, quantity: number) =>
    jobCardsApi.addPart(jobCardId, { inventoryItemId, quantity }),
  updateJobTaskStatus:         (taskId: number, isCompleted: boolean) => jobTasksApi.complete(taskId, isCompleted),
  getAllDowntime:               ()                    => downtimeApi.getAll(),
  reportDowntime:              (data: any)           => downtimeApi.create(data),
  resolveDowntime:             (id: number)          => downtimeApi.update(id, { resolved: true }),
  updateDowntime:              (id: number, data: any) => downtimeApi.update(id, data),
  getDowntimeCategories:       ()                    => referenceDataApi.getDowntimeCategories(),
  getJobTasks:                 (jobId: number)       => jobTasksApi.getByJob(jobId),
  createCustomer:              (data: any)           => customersApi.create(data),
  createAsset:                 (data: any)           => equipmentApi.create(data),
  createInventoryItem:         (data: any)           => inventoryApi.create(data),
  createPurchaseOrder:         (data: any)           => procurementApi.createOrder(data),
  getPendingPartsRequests:     ()                    => jobCardsApi.getPendingPartsRequests(),
};

// ─── Job Cards API ── /api/jobcards ────────────────────────────────────────────
export const jobCardsApi = {
  getAll:           (params?: Record<string, string>) => {
    const q = params ? '?' + new URLSearchParams(params).toString() : '';
    return apiFetch<any[]>(`/api/jobcards${q}`);
  },
  getById:          (id: number)          => apiFetch<any>(`/api/jobcards/${id}`),
  getHistory:       (id: number)          => apiFetch<any[]>(`/api/jobcards/${id}/history`),
  getByTechnician:  (techId: string)      => apiFetch<any[]>(`/api/jobcards/technician/${techId}`),
  create:           (data: any)           => apiPost<any>('/api/jobcards', data),
  update:           (id: number, data: any) => apiPut<any>(`/api/jobcards/${id}`, data),
  delete:           (id: number)          => apiDelete(`/api/jobcards/${id}`),
  updateStatus:     (id: number, status: any, opts?: { completionMeterReading?: number; confirmEstimatedBaseline?: boolean }) =>
    apiPatch<any>(`/api/jobcards/${id}/status`, { status, ...(opts || {}) }),
  assign:           (id: number, data: any)   => apiPost<any>(`/api/jobcards/${id}/assign`, data),
  checkConflicts:   (id: number, techId: string, start: string, end: string) =>
    apiFetch<any>(`/api/jobcards/${id}/conflicts?technicianId=${techId}&startDate=${start}&endDate=${end}`),
  addPart:          (id: number, data: any)   => apiPost<any>(`/api/jobcards/${id}/parts`, data),
  removePart:       (jobCardPartId: number)   => apiDelete(`/api/jobcards/parts/${jobCardPartId}`),
  issuePart:        (jobCardPartId: number)   => apiPost<any>(`/api/jobcards/parts/${jobCardPartId}/issue`, {}),
  getPendingPartsRequests: ()                 => apiFetch<any[]>('/api/jobcards/parts/requests'),
  addAttachment:    (id: number, data: any)   => apiPost<any>(`/api/jobcards/${id}/attachments`, data),
  removeAttachment: (attachmentId: number)    => apiDelete(`/api/jobcards/attachments/${attachmentId}`),
};

// ─── Job Tasks API ── /api/jobtasks ────────────────────────────────────────────
export const jobTasksApi = {
  getByJob:    (jobId: number)         => apiFetch<any[]>(`/api/jobtasks/job/${jobId}`),
  getLabourLog:(days = 30)             => apiFetch<any[]>(`/api/jobtasks/labour-log?days=${days}`),
  getById:     (id: number)            => apiFetch<any>(`/api/jobtasks/${id}`),
  create:    (data: any)             => apiPost<any>('/api/jobtasks', data),
  update:    (id: number, data: any) => apiPut<any>(`/api/jobtasks/${id}`, data),
  complete:  (id: number, isCompleted: boolean) => apiPost<any>(`/api/jobtasks/${id}/complete?isCompleted=${isCompleted}`, {}),
  updatePhoto:(id: number, photoPath: string | null) => apiPatch<any>(`/api/jobtasks/${id}/photo`, { photoPath }),
  delete:    (id: number)            => apiDelete(`/api/jobtasks/${id}`),
};

// ─── Equipment API ── /api/equipment ───────────────────────────────────────────
export const equipmentApi = {
  getAll:               ()                              => apiFetch<any[]>('/api/equipment'),
  getRegistry:          (includeDecommissioned = false) => apiFetch<any[]>(`/api/equipment/registry?includeDecommissioned=${includeDecommissioned}`),
  getById:              (id: number)                    => apiFetch<any>(`/api/equipment/${id}`),
  getDossier:           (id: number, period = '90d')    => apiFetch<any>(`/api/equipment/${id}/dossier?period=${period}`),
  getHistory:           (id: number)                    => apiFetch<any[]>(`/api/equipment/${id}/history`),
  create:               (data: any)                     => apiPost<any>('/api/equipment', data),
  update:               (id: number, data: any)         => apiPut<any>(`/api/equipment/${id}`, data),
  delete:               (id: number)                    => apiDelete(`/api/equipment/${id}`),
  decommission:         (id: number, reason: string)    => apiPost<any>(`/api/equipment/${id}/decommission`, { reason }),
  reactivate:           (id: number)                    => apiPost<any>(`/api/equipment/${id}/reactivate`, {}),

  // Audited Meter Readings
  getMeterReadings:     (id: number, limit = 100)       => apiFetch<any[]>(`/api/equipment/${id}/meter-readings?limit=${limit}`),
  recordMeterReading:   (id: number, data: any)         => apiPost<any>(`/api/equipment/${id}/meter-readings`, data),

  // Components & Physical Unit Lineage
  getComponents:        (id: number)                    => apiFetch<any[]>(`/api/equipment/${id}/components`),
  createComponent:      (id: number, data: any)         => apiPost<any>(`/api/equipment/${id}/components`, data),
  seedStandardComponents:(id: number)                   => apiPost<any[]>(`/api/equipment/${id}/components/seed-standard`, {}),
  updateComponent:      (id: number, compId: number, data: any) => apiPut<any>(`/api/equipment/${id}/components/${compId}`, data),
  replaceComponentUnit: (id: number, compId: number, data: any) => apiPost<any>(`/api/equipment/${id}/components/${compId}/replace-unit`, data),
  getComponentHistory:  (id: number, compId: number)    => apiFetch<any[]>(`/api/equipment/${id}/components/${compId}/history`),
  logComponentHistory:  (id: number, compId: number, data: any) => apiPost<any>(`/api/equipment/${id}/components/${compId}/history`, data),
  getUnitHistory:       (unitId: number)                => apiFetch<any[]>(`/api/equipment/component-units/${unitId}/history`),

  // Preventive Maintenance Plans
  getMaintenancePlans:  (id: number)                    => apiFetch<any[]>(`/api/equipment/${id}/maintenance-plans`),
  createMaintenancePlan:(id: number, data: any)         => apiPost<any>(`/api/equipment/${id}/maintenance-plans`, data),
  updateMaintenancePlan:(id: number, planId: number, data: any) => apiPut<any>(`/api/equipment/${id}/maintenance-plans/${planId}`, data),
  toggleMaintenancePlan:(id: number, planId: number, isActive: boolean) => apiPatch<any>(`/api/equipment/${id}/maintenance-plans/${planId}/toggle?isActive=${isActive}`, {}),
  deleteMaintenancePlan:(id: number, planId: number)    => apiDelete(`/api/equipment/${id}/maintenance-plans/${planId}`),
  generateMaintenanceJob:(planId: number)               => apiPost<any>(`/api/equipment/maintenance-plans/${planId}/generate-job`, {}),
};

// ─── Inventory API ── /api/inventory ───────────────────────────────────────────
export const inventoryApi = {
  getAll:       ()                         => apiFetch<any[]>('/api/inventory'),
  getById:      (id: number)               => apiFetch<any>(`/api/inventory/${id}`),
  create:       (data: any)                => apiPost<any>('/api/inventory', data),
  update:       (id: number, data: any)    => apiPut<any>(`/api/inventory/${id}`, data),
  delete:       (id: number)               => apiDelete(`/api/inventory/${id}`),
  adjustStock:  (id: number, data: any)    => apiPost<any>(`/api/inventory/${id}/adjust`, data),
  reserveStock: (id: number, data: any)    => apiPost<any>(`/api/inventory/${id}/reserve`, data),
};

// ─── Customers API ── /api/customers ───────────────────────────────────────────
export const customersApi = {
  getAll:    ()                        => apiFetch<any[]>('/api/customers'),
  getById:   (id: number)              => apiFetch<any>(`/api/customers/${id}`),
  getFull:   (id: number)              => apiFetch<any>(`/api/customers/${id}/full`),
  getStats:  (id: number)              => apiFetch<any>(`/api/customers/${id}/stats`),
  create:    (data: any)               => apiPost<any>('/api/customers', data),
  update:    (id: number, data: any)   => apiPut<any>(`/api/customers/${id}`, data),
  delete:    (id: number)              => apiDelete(`/api/customers/${id}`),
};

// ─── Contracts API ── /api/contracts ───────────────────────────────────────────
export const contractsApi = {
  getAll:        ()                        => apiFetch<any[]>('/api/contracts'),
  getById:       (id: number)              => apiFetch<any>(`/api/contracts/${id}`),
  getByCustomer: (customerId: number)      => apiFetch<any[]>(`/api/contracts/customer/${customerId}`),
  getSla:        (id: number)              => apiFetch<any>(`/api/contracts/${id}/sla`),
  create:        (data: any)               => apiPost<any>('/api/contracts', data),
  update:        (id: number, data: any)   => apiPut<any>(`/api/contracts/${id}`, data),
  cancel:        (id: number)              => apiPost<any>(`/api/contracts/${id}/cancel`, {}),
};

// ─── Downtime API ── /api/downtime ─────────────────────────────────────────────
export const downtimeApi = {
  getAll:      ()                        => apiFetch<any[]>('/api/downtime'),
  getForTask:  (taskId: number)          => apiFetch<any[]>(`/api/downtime/task/${taskId}`),
  getActive:   (userId: string)          => apiFetch<any>(`/api/downtime/active?userId=${userId}`),
  create:      (data: any)               => apiPost<any>('/api/downtime', data),
  update:      (id: number, data: any)   => apiPut<any>(`/api/downtime/${id}`, data),
  delete:      (id: number)              => apiDelete(`/api/downtime/${id}`),
};

// ─── Financial API ── /api/financial ───────────────────────────────────────────
export const financialApi = {
  getSnapshot:        ()                       => apiFetch<any>('/api/financial/snapshot'),
  getAgingReport:     ()                       => apiFetch<any>('/api/financial/aging-report'),
  getInvoices:        ()                       => apiFetch<any[]>('/api/financial/invoices'),
  getOverdueInvoices: ()                       => apiFetch<any[]>('/api/financial/invoices/overdue'),
  getInvoice:         (id: number)             => apiFetch<any>(`/api/financial/invoices/${id}`),
  getInvoiceByJob:    (jobId: number)          => apiFetch<any>(`/api/financial/invoices/job/${jobId}`),
  createFromJob:      (jobId: number)          => apiPost<any>(`/api/financial/invoices/from-job/${jobId}`, {}),
  createAdHoc:        (data: any)              => apiPost<any>('/api/financial/invoices', data),
  createFromContract: (contractId: number)     => apiPost<any>(`/api/financial/invoices/from-contract/${contractId}`, {}),
  cancelInvoice:      (id: number)             => apiPatch<any>(`/api/financial/invoices/${id}/cancel`, {}),
  updateInvoice:      (id: number, data: any)  => apiPut<any>(`/api/financial/invoices/${id}`, data),
  getPayments:        (invoiceId: number)      => apiFetch<any[]>(`/api/financial/invoices/${invoiceId}/payments`),
  recordPayment:      (data: any)              => apiPost<any>('/api/financial/payments', data),
};

// ─── Procurement API ── /api/procurement ───────────────────────────────────────
export const procurementApi = {
  getOrders:            ()                           => apiFetch<any[]>('/api/procurement/orders'),
  getOrderById:         (id: number)                 => apiFetch<any>(`/api/procurement/orders/${id}`),
  getOrdersByJob:       (jobCardId: number)          => apiFetch<any[]>(`/api/procurement/orders/job/${jobCardId}`),
  createOrder:          (data: any)                  => {
    if (data && data.purchaseOrder) return apiPost<any>('/api/procurement/orders', data);
    const { items = [], ...purchaseOrder } = data || {};
    return apiPost<any>('/api/procurement/orders', { purchaseOrder, items });
  },
  updateOrderStatus:    (id: number, status: any)    => apiPatch<any>(`/api/procurement/orders/${id}/status`, { status }),
  receiveItems:         (id: number, items: any[])   => apiPost<any>(`/api/procurement/orders/${id}/receive`, items),
  getPendingApprovals:  ()                           => apiFetch<any[]>('/api/procurement/orders/pending-approval'),
  approvePO:            (id: number)                 => apiPost<any>(`/api/procurement/orders/${id}/approve`, {}),
  rejectPO:             (id: number, reason: string) => apiPost<any>(`/api/procurement/orders/${id}/reject`, { reason }),
  sendForApproval:      (id: number)                 => apiPost<any>(`/api/procurement/orders/${id}/send-for-approval`, {}),
  getSuppliers:         ()                           => apiFetch<any[]>('/api/procurement/suppliers'),
  getSupplierById:      (id: number)                 => apiFetch<any>(`/api/procurement/suppliers/${id}`),
  createSupplier:       (data: any)                  => apiPost<any>('/api/procurement/suppliers', data),
  updateSupplier:       (id: number, data: any)      => apiPut<any>(`/api/procurement/suppliers/${id}`, data),
  deleteSupplier:       (id: number)                 => apiDelete(`/api/procurement/suppliers/${id}`),

  // Purchase Requisitions
  getRequisitions:             ()                           => apiFetch<any[]>('/api/procurement/requisitions'),
  getPendingRequisitions:      ()                           => apiFetch<any[]>('/api/procurement/requisitions/pending-approval'),
  getRequisitionById:          (id: number)                 => apiFetch<any>(`/api/procurement/requisitions/${id}`),
  getRequisitionsByJob:        (jobCardId: number)          => apiFetch<any[]>(`/api/procurement/requisitions/job/${jobCardId}`),
  createRequisition:           (data: any)                  => apiPost<any>('/api/procurement/requisitions', data),
  approveRequisition:          (id: number)                 => apiPost<any>(`/api/procurement/requisitions/${id}/approve`, {}),
  rejectRequisition:           (id: number, reason: string) => apiPost<any>(`/api/procurement/requisitions/${id}/reject`, { reason }),
  submitRequisition:           (id: number)                 => apiPost<any>(`/api/procurement/requisitions/${id}/submit`, {}),
  convertToPO:                 (id: number, supplierId: number) => apiPost<any>(`/api/procurement/requisitions/${id}/convert-to-po`, { supplierId }),
};

// ─── Safety API ── /api/safety ─────────────────────────────────────────────────
export const safetyApi = {
  getStats:         ()                          => apiFetch<any>('/api/safety/stats'),
  getPermits:       ()                          => apiFetch<any[]>('/api/safety/permits'),
  getPermit:        (id: number)                => apiFetch<any>(`/api/safety/permits/${id}`),
  getPermitByJob:   (jobId: number)             => apiFetch<any>(`/api/safety/permits/job/${jobId}`),
  createPermit:     (data: any)                 => apiPost<any>('/api/safety/permits', data),
  updatePermitStatus:(id: number, data: any)    => apiPatch<any>(`/api/safety/permits/${id}/status`, data),
};

// ─── Intelligence API ── /api/intelligence ─────────────────────────────────────
function dateRange(days: number) {
  const end = new Date();
  const start = new Date();
  start.setDate(start.getDate() - days);
  return `startDate=${start.toISOString()}&endDate=${end.toISOString()}`;
}
export const intelligenceApi = {
  getSummary:               ()            => apiFetch<any>('/api/intelligence/summary'),
  getProfitability:         (days = 30)   => apiFetch<any[]>(`/api/intelligence/profitability?${dateRange(days)}`),
  getTechnicianUtilization: (days = 30)   => apiFetch<any[]>(`/api/intelligence/technician-utilization?${dateRange(days)}`),
  getRevenueByCustomer:     (days = 30)   => apiFetch<any[]>(`/api/intelligence/revenue-by-customer?${dateRange(days)}`),
  getAssetPerformance:      (days = 30)   => apiFetch<any[]>(`/api/intelligence/asset-performance?${dateRange(days)}`),
  getInventoryConsumption:  (days = 30)   => apiFetch<any[]>(`/api/intelligence/inventory-consumption?${dateRange(days)}`),
  getSubcontractorDependency:(days = 30)  => apiFetch<any[]>(`/api/intelligence/subcontractor-dependency?${dateRange(days)}`),
  getBottlenecks:           (days = 30)   => apiFetch<any[]>(`/api/intelligence/bottlenecks?${dateRange(days)}`),
  getAdvisories:            (days = 30)   => apiFetch<any>(`/api/intelligence/advisories?days=${days}`),
};

// ─── Reporting API ── /api/reporting ───────────────────────────────────────────
export const reportingApi = {
  getSchedules:    ()                  => apiFetch<any[]>('/api/reporting/schedules'),
  createSchedule:  (data: any)         => apiPost<any>('/api/reporting/schedules', data),
  deleteSchedule:  (id: number)        => apiDelete(`/api/reporting/schedules/${id}`),
  runNow:          (reportId: number)  => apiPost<any>(`/api/reporting/run/${reportId}`, {}),
  previewHtmlUrl:  (type: string, deptId?: number) =>
    `${API_BASE}/api/reporting/preview/html?type=${type}${deptId ? `&departmentId=${deptId}` : ''}`,
  previewExcelUrl: (type: string, deptId?: number) =>
    `${API_BASE}/api/reporting/preview/excel?type=${type}${deptId ? `&departmentId=${deptId}` : ''}`,
};

// ─── Settings API ── /api/settings ─────────────────────────────────────────────
export const settingsApi = {
  getAll:        ()                                      => apiFetch<any[]>('/api/settings'),
  getOrgProfile: ()                                      => apiFetch<any>('/api/settings/org-profile'),
  getByKey:      (key: string)                           => apiFetch<any>(`/api/settings/${key}`),
  upsert:        (key: string, value: string, description?: string, group?: string) =>
    apiPut<any>(`/api/settings/${key}`, { value, description, group }),
  getGlobal:     ()                                      => apiFetch<any[]>('/api/settings/global'),
  getGlobalByKey:(key: string)                           => apiFetch<any>(`/api/settings/global/${key}`),
  upsertGlobal:  (key: string, value: string, description?: string, group?: string) =>
    apiPut<any>(`/api/settings/global/${key}`, { value, description, group }),
  updateMyTenant:(data: any)                             => apiPut<any>('/api/settings/my-tenant', data),
};

// ─── Subscriptions API ── /api/subscriptions ───────────────────────────────────
export const subscriptionsApi = {
  getPlans:          ()                                  => apiFetch<any[]>('/api/subscriptions/plans'),
  getCurrent:        ()                                  => apiFetch<any>('/api/subscriptions/current'),
  getMrrTrend:       ()                                  => apiFetch<any[]>('/api/subscriptions/mrr-trend'),
  upgrade:           (data: any)                         => apiPost<any>('/api/subscriptions/upgrade', data),
  checkFeature:      (featureName: string)               => apiFetch<any>(`/api/subscriptions/features/${featureName}`),
  getHealth:         (subscriptionId: number)            => apiFetch<any>(`/api/subscriptions/health/${subscriptionId}`),
  getRequiringAction:()                                  => apiFetch<any[]>('/api/subscriptions/requiring-action'),
  suspend:           (id: number, data: any)             => apiPost<any>(`/api/subscriptions/${id}/suspend`, data),
  reactivate:        (id: number, data: any)             => apiPost<any>(`/api/subscriptions/${id}/reactivate`, data),
  cancel:            (id: number, data: any)             => apiPost<any>(`/api/subscriptions/${id}/cancel`, data),
  convertTrial:      (id: number, data: any)             => apiPost<any>(`/api/subscriptions/${id}/convert-trial`, data),
  updatePlanPrice:   (id: number, price: number)         => apiPut<any>(`/api/subscriptions/plans/${id}/price`, { price }),
};

// ─── Departments API ── /api/departments ───────────────────────────────────────
export const departmentsApi = {
  getAll:   ()                        => apiFetch<any[]>('/api/departments'),
  getById:  (id: number)              => apiFetch<any>(`/api/departments/${id}`),
  create:   (data: any)               => apiPost<any>('/api/departments', data),
  update:   (id: number, data: any)   => apiPut<any>(`/api/departments/${id}`, data),
  delete:   (id: number)              => apiDelete(`/api/departments/${id}`),
};

// ─── Roles API ── /api/roles ───────────────────────────────────────────────────
export const rolesApi = {
  getAll:   ()                        => apiFetch<any[]>('/api/roles'),
  create:   (data: any)               => apiPost<any>('/api/roles', data),
  update:   (name: string, data: any) => apiPut<any>(`/api/roles/${name}`, data),
  delete:   (name: string)            => apiDelete(`/api/roles/${name}`),
};

// ─── Reference Data API ── /api/referencedata ──────────────────────────────────
export const referenceDataApi = {
  getJobTypes:            ()           => apiFetch<any[]>('/api/referencedata/jobtypes'),
  getDowntimeCategories:  ()           => apiFetch<any[]>('/api/referencedata/downtimecategories'),
  getEquipment:           ()           => apiFetch<any[]>('/api/referencedata/equipment'),
  getCustomers:           ()           => apiFetch<any[]>('/api/referencedata/customers'),
  getContracts:           ()           => apiFetch<any[]>('/api/referencedata/contracts'),
  getTechnicians:         ()           => apiFetch<any[]>('/api/referencedata/technicians'),
  createJobType:          (data: any)  => apiPost<any>('/api/referencedata/jobtypes', data),
  updateJobType:          (id: number, data: any) => apiPut<any>(`/api/referencedata/jobtypes/${id}`, data),
  createDowntimeCategory: (data: any)  => apiPost<any>('/api/referencedata/downtimecategories', data),
  deleteJobType:          (id: number) => apiDelete(`/api/referencedata/jobtypes/${id}`),
  deleteDowntimeCategory: (id: number) => apiDelete(`/api/referencedata/downtimecategories/${id}`),
};

// ─── Tenants API ── /api/tenants ───────────────────────────────────────────────
export const tenantsApi = {
  getAll:      ()                        => apiFetch<any[]>('/api/tenants'),
  getById:     (id: number)              => apiFetch<any>(`/api/tenants/${id}`),
  getUsers:    (id: number)              => apiFetch<any[]>(`/api/tenants/${id}/users`),
  create:      (data: any)               => apiPost<any>('/api/tenants', data),
  update:      (id: number, data: any)   => apiPut<any>(`/api/tenants/${id}`, data),
  deactivate:  (id: number)              => apiPatch<any>(`/api/tenants/${id}/deactivate`, {}),
  activate:    (id: number)              => apiPatch<any>(`/api/tenants/${id}/activate`, {}),
  assignPlan:  (id: number, data: any)   => apiPost<any>(`/api/tenants/${id}/assign-plan`, data),
};

// ─── Admin Access API ── /api/admin-access ─────────────────────────────────────
export const adminAccessApi = {
  impersonate:      (tenantId: number)  => apiPost<any>(`/api/admin-access/impersonate/${tenantId}`, {}),
  exitImpersonation:()                  => apiPost<any>('/api/admin-access/exit-impersonation', {}),
  getStatus:        ()                  => apiFetch<any>('/api/admin-access/impersonation-status'),
  getTenants:       ()                  => apiFetch<any[]>('/api/admin-access/tenants'),
};

// ─── Alerts API ── /api/alerts ─────────────────────────────────────────────────
export const alertsApi = {
  getAll:        (params?: Record<string, string>) => {
    const q = params ? '?' + new URLSearchParams(params).toString() : '';
    return apiFetch<any[]>(`/api/alerts${q}`);
  },
  getUnreadCount:()                  => apiFetch<number>('/api/alerts/unread-count'),
  markAsRead:    (id: number)        => apiPatch<any>(`/api/alerts/${id}/read`, {}),
  dismissAll:    ()                  => apiPatch<any>('/api/alerts/dismiss-all', {}),
  create:        (data: any)         => apiPost<any>('/api/alerts', data),
};

// ─── Audit Log API ── /api/audit-log ───────────────────────────────────────────
export const auditLogApi = {
  getLogs:      (params?: Record<string, string>) => {
    const q = params ? '?' + new URLSearchParams(params).toString() : '';
    return apiFetch<any>(`/api/audit-log${q}`);
  },
  getSecurityLogs: (days = 90) => apiFetch<any>(`/api/audit-log/security?days=${days}`),
};

// ─── Tools API ── /api/tools ───────────────────────────────────────────────────
export const toolsApi = {
  getAll:        ()                        => apiFetch<any[]>('/api/tools'),
  getAvailable:  ()                        => apiFetch<any[]>('/api/tools/available'),
  getIssued:     ()                        => apiFetch<any[]>('/api/tools/issued'),
  getHistory:    (id: number)              => apiFetch<any[]>(`/api/tools/${id}/history`),
  receiveTool:   (data: any)               => apiPost<any>('/api/tools/receive', data),
  issueTool:     (data: any)               => apiPost<any>('/api/tools/issue', data),
  returnTool:    (data: any)               => apiPost<any>('/api/tools/return', data),
  // Tool Requests
  createRequest: (data: any)               => apiPost<any>('/api/tools/requests', data),
  getPendingRequests: ()                   => apiFetch<any[]>('/api/tools/requests'),
  getMyRequests: ()                        => apiFetch<any[]>('/api/tools/requests/my'),
  rejectRequest: (id: number)              => apiPost<any>(`/api/tools/requests/${id}/reject`, {}),
  updateTool:    (id: number, data: any)   => apiPut<any>(`/api/tools/${id}`, data),
  deleteTool:    (id: number)              => apiDelete(`/api/tools/${id}`),
};

// ─── Upload API ── /api/upload ─────────────────────────────────────────────────
export const uploadApi = {
  upload:               (file: File, folder = 'general') => {
    const form = new FormData();
    form.append('file', file);
    return fetch(`${API_BASE}/api/upload?folder=${encodeURIComponent(folder)}`, { method: 'POST', credentials: 'include', body: form })
      .then(async r => {
        if (r.ok) return r.json();
        const txt = await r.text().catch(() => '');
        return Promise.reject(new Error(txt || `Upload error ${r.status}`));
      });
  },
  uploadJobAttachment:  (jobId: number, file: File) => {
    const form = new FormData();
    form.append('file', file);
    return fetch(`${API_BASE}/api/upload/job/${jobId}`, { method: 'POST', credentials: 'include', body: form })
      .then(r => r.ok ? r.json() : Promise.reject(new Error(`Upload error ${r.status}`)));
  },
  deleteJobAttachment:  (jobId: number, attachmentId: number) =>
    apiDelete(`/api/upload/job/${jobId}/attachments/${attachmentId}`),
};

// ─── Export API ── /api/export ─────────────────────────────────────────────────
export const exportApi = {
  jobsCsvUrl:         () => `${API_BASE}/api/export/jobs/csv`,
  performanceExcelUrl:(days = 30) => `${API_BASE}/api/export/performance/excel?days=${days}`,
};

// ─── Platform admin alias (uses real admin-access + tenants APIs) ──────────────
export const platformApi = {
  getTenants:         ()            => adminAccessApi.getTenants(),
  impersonate:        (id: number)  => adminAccessApi.impersonate(id),
  exitImpersonation:  ()            => adminAccessApi.exitImpersonation(),
  getStatus:          ()            => adminAccessApi.getStatus(),
  getHealth:          ()            => dashboardApi.getHealth(),
  suspendTenant:      (id: number)  => tenantsApi.deactivate(id),
  activateTenant:     (id: number)  => tenantsApi.activate(id),
  getPlans:           ()            => subscriptionsApi.getPlans(),
  getSettings:        ()            => settingsApi.getAll(),
  updateSetting:      (key: string, value: string) => settingsApi.upsert(key, value),
};

// ─── Team API alias (delegates to usersApi) ───────────────────────────────────
export const teamApi = {
  getAll:     ()                   => usersApi.getAll(),
  invite:     (data: any)          => usersApi.create(data),
  update:     (id: string, data: any) => usersApi.update(id, data),
  deactivate: (id: string)         => usersApi.deactivate(id),
  reactivate: (id: string)         => usersApi.activate(id),
  remove:     (id: string)         => usersApi.delete(id),
};

// ─── Quotations API ── /api/quotations ─────────────────────────────────────────
export const quotationsApi = {
  getAll:        ()                    => apiFetch<any[]>('/api/quotations'),
  getById:       (id: number)          => apiFetch<any>(`/api/quotations/${id}`),
  getByJob:      (jobId: number)       => apiFetch<any>(`/api/quotations/job/${jobId}`),
  createFromJob: (jobId: number)       => apiPost<any>(`/api/quotations/from-job/${jobId}`, {}),
  createAdHoc:   (data: any)           => apiPost<any>('/api/quotations', data),
  update:        (id: number, subtotal: number, notes: string) => apiPut<any>(`/api/quotations/${id}`, { subtotal, notes }),
  accept:        (id: number)          => apiPost<any>(`/api/quotations/${id}/accept`, {}),
  reject:        (id: number, reason: string) => apiPost<any>(`/api/quotations/${id}/reject`, { reason }),
};

// ─── HR API ── /api/hr ─────────────────────────────────────────────────────────
export const hrApi = {
  // Employees
  getEmployees:           ()                        => apiFetch<any[]>('/api/hr/employees'),
  getProfile:             (userId: string)          => apiFetch<any>(`/api/hr/employees/${userId}/profile`),
  upsertProfile:          (userId: string, data: any) => apiPut<any>(`/api/hr/employees/${userId}/profile`, data),

  // Employment Contracts
  getAllContracts:         ()                        => apiFetch<any[]>('/api/hr/contracts'),
  getContract:             (id: number)              => apiFetch<any>(`/api/hr/contracts/${id}`),
  getMyContracts:         ()                        => apiFetch<any[]>('/api/hr/contracts/mine'),
  getUserContracts:       (userId: string)          => apiFetch<any[]>(`/api/hr/contracts/user/${userId}`),
  createContract:         (data: any)               => apiPost<any>('/api/hr/contracts', data),
  updateContract:         (id: number, data: any)   => apiPut<any>(`/api/hr/contracts/${id}`, data),

  // Payroll Runs
  getPayrollRuns:         ()                        => apiFetch<any[]>('/api/hr/payroll'),
  getPayrollRun:          (id: number)              => apiFetch<any>(`/api/hr/payroll/${id}`),
  createPayrollRun:       (month: number, year: number) => apiPost<any>('/api/hr/payroll', { month, year }),
  finalisePayrollRun:     (id: number)              => apiPost<any>(`/api/hr/payroll/${id}/finalise`, {}),
  markPayrollRunPaid:     (id: number)              => apiPost<any>(`/api/hr/payroll/${id}/paid`, {}),

  // Payslips
  getPayslips:            (runId: number)           => apiFetch<any[]>(`/api/hr/payroll/${runId}/payslips`),
  getMyPayslip:           (runId: number)           => apiFetch<any>(`/api/hr/payroll/${runId}/payslips/mine`),
  updatePayslip:          (id: number, data: any)   => apiPut<any>(`/api/hr/payroll/payslips/${id}`, data),
};

// ─── Finance API ── /api/finance ───────────────────────────────────────────────
export const financeApi = {
  // Vendor Bills
  getVendorBills:         ()                        => apiFetch<any[]>('/api/finance/vendor-bills'),
  getVendorBillById:      (id: number)              => apiFetch<any>(`/api/finance/vendor-bills/${id}`),
  createVendorBillFromPO: (poId: number)            => apiPost<any>(`/api/finance/vendor-bills/from-po/${poId}`, {}),
  recordVendorBillPayment:(id: number, amount: number) => apiPost<any>(`/api/finance/vendor-bills/${id}/record-payment`, { amount }),

  // Ad-Hoc Expenses
  getExpenses:            ()                        => apiFetch<any[]>('/api/finance/expenses'),
  recordExpense:          (data: any)               => apiPost<any>('/api/finance/expenses', data),

  // Ledger & Reporting
  getLedgerEntries:       (from?: string, to?: string) => {
    const params = new URLSearchParams();
    if (from) params.append('from', from);
    if (to) params.append('to', to);
    const qs = params.toString();
    return apiFetch<any[]>(`/api/finance/ledger${qs ? `?${qs}` : ''}`);
  },
  getProfitAndLoss:       (month: number, year: number) => apiFetch<any>(`/api/finance/profit-and-loss?month=${month}&year=${year}`),
};

// ─── Workshop Execution API (Phase 2) ── /api/workshop ─────────────────────────
export const workshopApi = {
  // Workshop Bays
  getBays:              ()                                          => apiFetch<any[]>('/api/workshop/bays'),
  createBay:            (data: any)                                 => apiPost<any>('/api/workshop/bays', data),
  updateBay:            (id: number, data: any)                     => apiPut<any>(`/api/workshop/bays/${id}`, data),
  seedStandardBays:     ()                                          => apiPost<any[]>('/api/workshop/bays/seed-standard', {}),

  // Job Execution Overview & Intake/Scope
  getJobExecution:      (jobCardId: number)                         => apiFetch<any>(`/api/workshop/jobs/${jobCardId}/execution`),
  updateJobIntake:      (jobCardId: number, data: any)              => apiPut<any>(`/api/workshop/jobs/${jobCardId}/intake`, data),

  // Multi-Technician Crew
  assignCrew:           (jobCardId: number, data: any)              => apiPost<any>(`/api/workshop/jobs/${jobCardId}/crew`, data),
  removeCrew:           (jobCardId: number, crewEntryId: number)    => apiDelete(`/api/workshop/jobs/${jobCardId}/crew/${crewEntryId}`),

  // WBS Task Management
  updateTaskWbs:        (taskId: number, data: any)                 => apiPut<any>(`/api/workshop/tasks/${taskId}/wbs`, data),

  // Material Reservations & Returns
  reservePart:          (jobCardPartId: number)                     => apiPost<any>(`/api/workshop/parts/${jobCardPartId}/reserve`, {}),
  releaseReservation:   (jobCardPartId: number)                     => apiPost<any>(`/api/workshop/parts/${jobCardPartId}/release-reservation`, {}),
  returnPart:           (jobCardPartId: number, quantityToReturn: number) =>
    apiPost<any>(`/api/workshop/parts/${jobCardPartId}/return`, { quantityToReturn }),

  // Quality Control, Rework & 4-Stage Release
  recordQcInspection:   (jobCardId: number, data: any)              => apiPost<any>(`/api/workshop/jobs/${jobCardId}/qc-inspections`, data),
  signOffQcInspection:  (inspectionId: number)                      => apiPost<any>(`/api/workshop/qc-inspections/${inspectionId}/sign-off`, {}),
  createRework:         (jobCardId: number, data: any)              => apiPost<any>(`/api/workshop/jobs/${jobCardId}/rework`, data),
  resolveRework:        (reworkId: number, data: any)               => apiPost<any>(`/api/workshop/rework/${reworkId}/resolve`, data),
  clearCommercial:      (jobCardId: number, data: any)              => apiPost<any>(`/api/workshop/jobs/${jobCardId}/commercial-clearance`, data),
  releaseEquipment:     (jobCardId: number, data: any)              => apiPost<any>(`/api/workshop/jobs/${jobCardId}/release`, data),
};

// ─── Commercial & Financial Maturity API (Phase 3) ── /api/commercial ──────────
export const commercialApi = {
  // Quotation Lifecycle, Versioning & Approval
  getQuotationDetail:       (id: number)                     => apiFetch<any>(`/api/commercial/quotations/${id}/detail`),
  updateQuotationCommercial:(id: number, data: any)          => apiPut<any>(`/api/commercial/quotations/${id}/commercial-details`, data),
  submitQuotationApproval:  (id: number)                     => apiPost<any>(`/api/commercial/quotations/${id}/submit-approval`, {}),
  approveQuotationInternal: (id: number, data: any)          => apiPost<any>(`/api/commercial/quotations/${id}/approve-internal`, data),
  reviseQuotation:          (id: number, data: any)          => apiPost<any>(`/api/commercial/quotations/${id}/revise`, data),

  // Progressive Billing (Deposit / Progress / Final)
  getJobBilling:            (jobCardId: number)              => apiFetch<any>(`/api/commercial/jobs/${jobCardId}/invoices`),
  createJobInvoice:         (jobCardId: number, data: any)   => apiPost<any>(`/api/commercial/jobs/${jobCardId}/invoices`, data),

  // Credit Notes
  getCreditNotes:           ()                               => apiFetch<any[]>('/api/commercial/credit-notes'),
  issueCreditNote:          (data: any)                      => apiPost<any>('/api/commercial/credit-notes', data),

  // Customer Account Statements & Financial Reconciliation
  getCustomerStatement:     (customerId: number, from?: string, to?: string) => {
    const p = new URLSearchParams();
    if (from) p.append('from', from);
    if (to) p.append('to', to);
    const qs = p.toString();
    return apiFetch<any>(`/api/commercial/customers/${customerId}/statement${qs ? `?${qs}` : ''}`);
  },
  getFinancialReconciliation: (from?: string, to?: string) => {
    const p = new URLSearchParams();
    if (from) p.append('from', from);
    if (to) p.append('to', to);
    const qs = p.toString();
    return apiFetch<any>(`/api/commercial/financial-reconciliation${qs ? `?${qs}` : ''}`);
  },
};

// ─── Production Planning & Capacity API (Phase 4) ── /api/planning ─────────────
export const planningApi = {
  getOverview:    (from?: string, to?: string) => {
    const p = new URLSearchParams();
    if (from) p.append('from', from);
    if (to) p.append('to', to);
    const qs = p.toString();
    return apiFetch<any>(`/api/planning/overview${qs ? `?${qs}` : ''}`);
  },
  rescheduleJob:  (jobCardId: number, data: any) => apiPost<any>(`/api/planning/jobs/${jobCardId}/reschedule`, data),
  getRevisions:   (jobCardId: number)            => apiFetch<any[]>(`/api/planning/jobs/${jobCardId}/revisions`),
  getSkills:      ()                             => apiFetch<any[]>('/api/planning/skills'),
  upsertSkill:    (data: any)                    => apiPost<any>('/api/planning/skills', data),
  deleteSkill:    (skillId: number)              => apiDelete(`/api/planning/skills/${skillId}`),
  upsertShift:    (data: any)                    => apiPut<any>('/api/planning/shifts', data),
};

// ─── Unified 5-Suite BI & Global Search API (Phase 5) ── /api/bi + /api/search ─
export const biApi = {
  search: (q: string) => apiFetch<any>(`/api/search?q=${encodeURIComponent(q)}`),
  getSuiteReport: (suite: string, params?: Record<string, string>) => {
    const p = new URLSearchParams({ suite, ...(params || {}) });
    return apiFetch<any>(`/api/bi/reports?${p.toString()}`);
  },
  exportSuiteCsvUrl: (suite: string, params?: Record<string, string>) => {
    const p = new URLSearchParams({ suite, ...(params || {}) });
    return `${API_BASE}/api/bi/reports/export-csv?${p.toString()}`;
  },
};

// ─── Enterprise Project Management API (Phase 7) ── /api/projects ──────────────
export const projectsApi = {
  // Portfolio & Dossier
  getPortfolio: (params?: { status?: string; customerId?: number; search?: string }) => {
    const p = new URLSearchParams();
    if (params?.status) p.append('status', params.status);
    if (params?.customerId) p.append('customerId', String(params.customerId));
    if (params?.search) p.append('search', params.search);
    const qs = p.toString();
    return apiFetch<any>(`/api/projects${qs ? `?${qs}` : ''}`);
  },
  getLookup: () => apiFetch<any[]>('/api/projects/lookup'),
  getDossier: (id: number) => apiFetch<any>(`/api/projects/${id}/dossier`),
  exportCsvUrl: (id: number) => `${API_BASE}/api/projects/${id}/export-csv`,
  exportExcelUrl: (id: number) => `${API_BASE}/api/projects/${id}/export-excel`,

  // Lifecycle & Baselines
  create: (data: any) => apiPost<any>('/api/projects', data),
  update: (id: number, data: any) => apiPut<any>(`/api/projects/${id}`, data),
  freezeBaseline: (id: number, data?: { name?: string; reason?: string }) =>
    apiPost<any>(`/api/projects/${id}/baseline`, data || {}),
  updateEtcForecast: (id: number, data: { manualEstimateToComplete: number | null; etcOverrideNotes?: string }) =>
    apiPut<any>(`/api/projects/${id}/etc-forecast`, data),

  // Phases & Work Packages
  createPhase: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/phases`, data),
  updatePhase: (phaseId: number, data: any) => apiPut<any>(`/api/projects/phases/${phaseId}`, data),
  createWorkPackage: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/work-packages`, data),
  updateWorkPackage: (wpId: number, data: any) => apiPut<any>(`/api/projects/work-packages/${wpId}`, data),

  // Milestones & Milestone Billing
  createMilestone: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/milestones`, data),
  updateMilestone: (milestoneId: number, data: any) => apiPut<any>(`/api/projects/milestones/${milestoneId}`, data),
  verifyMilestone: (milestoneId: number, data?: { actualDate?: string; acceptanceNotes?: string }) =>
    apiPost<any>(`/api/projects/milestones/${milestoneId}/verify`, data || {}),
  generateMilestoneInvoice: (milestoneId: number, data?: { customSubtotal?: number; notes?: string }) =>
    apiPost<any>(`/api/projects/milestones/${milestoneId}/generate-invoice`, data || {}),

  // Change Requests
  createChangeRequest: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/change-requests`, data),
  submitChangeRequest: (crId: number) => apiPost<any>(`/api/projects/change-requests/${crId}/submit`, {}),
  approveChangeRequest: (crId: number, data?: { notes?: string }) =>
    apiPost<any>(`/api/projects/change-requests/${crId}/approve`, data || {}),
  rejectChangeRequest: (crId: number, data?: { notes?: string }) =>
    apiPost<any>(`/api/projects/change-requests/${crId}/reject`, data || {}),

  // Hold / Resume
  holdProject: (projectId: number, data: { initiatedBy: number; reason: string; cascadeHoldActiveJobCards?: boolean }) =>
    apiPost<any>(`/api/projects/${projectId}/hold`, data),
  resumeProject: (projectId: number, data?: { resumeNotes?: string; shiftPlannedScheduleByHoldDays?: boolean; customShiftDays?: number | null; resumeHeldJobCards?: boolean }) =>
    apiPost<any>(`/api/projects/${projectId}/resume`, data || {}),

  // Risks, Issues & Documents
  createRiskIssue: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/risks-issues`, data),
  updateRiskIssue: (riskIssueId: number, data: any) => apiPut<any>(`/api/projects/risks-issues/${riskIssueId}`, data),
  createDocument: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/documents`, data),
  approveDocument: (documentId: number) => apiPost<any>(`/api/projects/documents/${documentId}/approve`, {}),

  // Split Expense Allocations & Closeout
  createAllocation: (projectId: number, data: { expenseId: number; workPackageId?: number | null; allocatedAmount: number; allocationPercent?: number; notes?: string }) =>
    apiPost<any>(`/api/projects/${projectId}/allocations`, data),
  deleteAllocation: (allocationId: number) => apiDelete(`/api/projects/allocations/${allocationId}`),
  executeCloseout: (projectId: number, data: any) => apiPost<any>(`/api/projects/${projectId}/closeout`, data),
};





