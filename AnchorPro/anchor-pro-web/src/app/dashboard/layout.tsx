'use client';

import Sidebar from "@/components/Sidebar";
import Topbar from "@/components/Topbar";
import RouteGuard from "@/components/RouteGuard";
import { ErrorBoundary } from "@/components/ErrorBoundary";
import { SidebarProvider, useSidebar } from "@/lib/SidebarContext";
import { usePathname } from "next/navigation";

const pageTitles: Record<string, { title: string; breadcrumb: string }> = {
  '/dashboard':              { title: 'Overview',                 breadcrumb: 'Workspace' },
  '/dashboard/my-jobs':      { title: 'My Work',                  breadcrumb: 'Workspace' },
  '/dashboard/jobs':         { title: 'Job Cards',                breadcrumb: 'Workshop Operations' },
  '/dashboard/planning':     { title: 'Planning & Scheduling',    breadcrumb: 'Workshop Operations' },
  '/dashboard/time-tracking':{ title: 'Labour & Time',            breadcrumb: 'Workshop Operations' },
  '/dashboard/downtime':     { title: 'Equipment Downtime',       breadcrumb: 'Workshop Operations' },
  '/dashboard/safety':       { title: 'Safety & Permits',         breadcrumb: 'Workshop Operations' },
  '/dashboard/assets':       { title: 'Equipment & Fleet',        breadcrumb: 'Assets & Maintenance' },
  '/dashboard/inventory':    { title: 'Inventory & Parts',        breadcrumb: 'Assets & Maintenance' },
  '/dashboard/tools':        { title: 'Tools Registry',           breadcrumb: 'Assets & Maintenance' },
  '/dashboard/procurement':  { title: 'Procurement',              breadcrumb: 'Assets & Maintenance' },
  '/dashboard/customers':    { title: 'Customers',                breadcrumb: 'Commercial & Finance' },
  '/dashboard/contracts':    { title: 'Service Contracts',        breadcrumb: 'Commercial & Finance' },
  '/dashboard/finance':      { title: 'Finance & Job Costing',    breadcrumb: 'Commercial & Finance' },
  '/dashboard/invoices':     { title: 'Invoices & Billing',       breadcrumb: 'Commercial & Finance' },
  '/dashboard/reports':      { title: 'Performance & Reports',    breadcrumb: 'Insights & Reporting' },
  '/dashboard/performance':  { title: 'Performance Metrics',      breadcrumb: 'Insights & Reporting' },
  '/dashboard/intelligence': { title: 'Operational Intelligence', breadcrumb: 'Insights & Reporting' },
  '/dashboard/hr':           { title: 'People & Workforce',       breadcrumb: 'Administration' },
  '/dashboard/roles':        { title: 'Roles & Permissions',      breadcrumb: 'Administration' },
  '/dashboard/settings':     { title: 'Organisation Settings',    breadcrumb: 'Administration' },
};

function DashboardInner({ children }: { children: React.ReactNode }) {
  const pathname = usePathname();
  const { toggleSidebar } = useSidebar();

  const isPrintPage = pathname?.endsWith('/print-quotation') || pathname?.endsWith('/print-invoice') || pathname?.endsWith('/print');

  if (isPrintPage) {
    return (
      <RouteGuard>
        <div className="print-layout-wrapper">
          <ErrorBoundary>
            {children}
          </ErrorBoundary>
        </div>
      </RouteGuard>
    );
  }

  const meta = pageTitles[pathname]
    ?? (pathname?.startsWith('/dashboard/assets/') ? { title: 'Equipment 360° Dossier', breadcrumb: 'Operations' }
    : pathname?.startsWith('/dashboard/jobs/') ? { title: 'Job Card Detail', breadcrumb: 'Operations' }
    : { title: 'Dashboard', breadcrumb: 'Anchor Pro' });

  return (
    <RouteGuard>
      <div className="app-layout">
        <Sidebar />
        <div className="main-content">
          <Topbar
            title={meta.title}
            breadcrumb={meta.breadcrumb}
            onMenuToggle={toggleSidebar}
          />
          <div className="page-content">
            <ErrorBoundary>
              {children}
            </ErrorBoundary>
          </div>
        </div>
      </div>
    </RouteGuard>
  );
}

export default function DashboardLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <SidebarProvider>
      <DashboardInner>{children}</DashboardInner>
    </SidebarProvider>
  );
}
