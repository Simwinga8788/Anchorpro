'use client';

import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import {
  LayoutDashboard, Briefcase, FolderKanban, ClipboardList, CalendarRange, Clock, PauseCircle,
  ShieldCheck, Truck, Package, Wrench, ShoppingCart, Building2, FileText,
  Landmark, Receipt, BarChart3, Activity, Sparkles, Users, Shield, Settings,
  Globe, ChevronDown, LogOut, User, X
} from 'lucide-react';
import { useAuth } from '@/lib/AuthContext';
import { useDictionary } from '@/lib/DictionaryContext';
import { canAccess } from '@/lib/rbac';
import { useSidebar } from '@/lib/SidebarContext';
import { useState, useEffect } from 'react';
import { adminAccessApi } from '@/lib/api';

interface NavItem {
  href: string;
  label: string;
  icon: React.ComponentType<{ size?: number; strokeWidth?: number }>;
  dictKey?: string;
}

interface NavSection {
  id: string;
  label: string;
  defaultOpen?: boolean;
  items: NavItem[];
}

/**
 * Enterprise Workshop Navigation Architecture.
 * Maps strictly to implemented routes — never introduces dead/placeholder links.
 * Preventive Maintenance & Components are housed within each asset's 360° Dossier (/dashboard/assets/[id]).
 */
const NAV_SECTIONS: NavSection[] = [
  {
    id: 'workspace',
    label: 'Workspace',
    defaultOpen: true,
    items: [
      { href: '/dashboard',            label: 'Overview',               icon: LayoutDashboard },
      { href: '/dashboard/my-jobs',    label: 'My Work',                icon: Briefcase },
    ],
  },
  {
    id: 'operations',
    label: 'Workshop Operations',
    defaultOpen: true,
    items: [
      { href: '/dashboard/projects',      label: 'Projects',               icon: FolderKanban },
      { href: '/dashboard/jobs',          label: 'Job Cards',              icon: ClipboardList, dictKey: 'Job Cards' },
      { href: '/dashboard/planning',      label: 'Planning & Scheduling',  icon: CalendarRange },
      { href: '/dashboard/time-tracking', label: 'Labour & Time',          icon: Clock },
      { href: '/dashboard/downtime',      label: 'Equipment Downtime',     icon: PauseCircle },
      { href: '/dashboard/safety',        label: 'Safety & Permits',       icon: ShieldCheck },
    ],
  },
  {
    id: 'assets',
    label: 'Assets & Maintenance',
    defaultOpen: true,
    items: [
      { href: '/dashboard/assets',        label: 'Equipment & Fleet',      icon: Truck },
      { href: '/dashboard/inventory',     label: 'Inventory & Parts',      icon: Package, dictKey: 'Inventory & Parts' },
      { href: '/dashboard/tools',         label: 'Tools Registry',         icon: Wrench },
      { href: '/dashboard/procurement',   label: 'Procurement',            icon: ShoppingCart },
    ],
  },
  {
    id: 'commercial',
    label: 'Commercial & Finance',
    defaultOpen: true,
    items: [
      { href: '/dashboard/customers',     label: 'Customers',              icon: Building2 },
      { href: '/dashboard/contracts',     label: 'Service Contracts',      icon: FileText },
      { href: '/dashboard/finance',       label: 'Finance & Job Costing',  icon: Landmark },
      { href: '/dashboard/invoices',      label: 'Invoices & Billing',     icon: Receipt },
    ],
  },
  {
    id: 'insights',
    label: 'Insights & Reporting',
    defaultOpen: true,
    items: [
      { href: '/dashboard/reports',       label: 'Performance & Reports',  icon: BarChart3 },
      { href: '/dashboard/performance',   label: 'Performance Metrics',    icon: Activity },
      { href: '/dashboard/intelligence',  label: 'Operational Intelligence', icon: Sparkles },
    ],
  },
  {
    id: 'administration',
    label: 'Administration',
    defaultOpen: true,
    items: [
      { href: '/dashboard/hr',            label: 'People & Workforce',     icon: Users },
      { href: '/dashboard/roles',         label: 'Roles & Permissions',    icon: Shield },
      { href: '/dashboard/settings',      label: 'Organisation Settings',  icon: Settings },
    ],
  },
];

const COLLAPSE_STORAGE_KEY = 'anchor-sidebar-collapsed-v2';

function isRouteActive(pathname: string, href: string): boolean {
  if (href === '/dashboard') return pathname === '/dashboard';
  return pathname === href || pathname.startsWith(`${href}/`);
}

export default function Sidebar() {
  const pathname = usePathname() || '/dashboard';
  const router = useRouter();
  const { user, logout, isPlatformOwner } = useAuth();
  const { t, workspaceName, tenantLogoUrl } = useDictionary();
  const { mobileOpen, closeSidebar } = useSidebar();

  const [collapsedGroups, setCollapsedGroups] = useState<Record<string, boolean>>({});
  const [accountMenuOpen, setAccountMenuOpen] = useState(false);
  const [impersonating, setImpersonating] = useState(false);

  // Hydrate collapsed group state safely on client
  useEffect(() => {
    try {
      const saved = localStorage.getItem(COLLAPSE_STORAGE_KEY);
      if (saved) {
        const parsed = JSON.parse(saved);
        if (parsed && typeof parsed === 'object') setCollapsedGroups(parsed);
      }
    } catch {
      // Ignore storage errors
    }
  }, []);

  // Auto-expand the section containing the active route
  useEffect(() => {
    const activeSection = NAV_SECTIONS.find(s => s.items.some(i => isRouteActive(pathname, i.href)));
    if (activeSection) {
      setCollapsedGroups(prev => {
        if (!prev[activeSection.id]) return prev;
        const next = { ...prev, [activeSection.id]: false };
        try { localStorage.setItem(COLLAPSE_STORAGE_KEY, JSON.stringify(next)); } catch {}
        return next;
      });
    }
  }, [pathname]);

  useEffect(() => {
    adminAccessApi.getStatus()
      .then((s: any) => setImpersonating(s?.isImpersonating ?? false))
      .catch(() => {});
  }, []);

  const toggleGroup = (id: string) => {
    setCollapsedGroups(prev => {
      const next = { ...prev, [id]: !prev[id] };
      try { localStorage.setItem(COLLAPSE_STORAGE_KEY, JSON.stringify(next)); } catch {}
      return next;
    });
  };

  const userRoles = user?.roles ?? [];
  const displayName = user
    ? `${user.firstName ?? ''} ${user.lastName ?? ''}`.trim() || user.email
    : 'Loading…';
  const initials = displayName
    .split(' ')
    .filter(Boolean)
    .map(part => part[0])
    .slice(0, 2)
    .join('')
    .toUpperCase() || '?';

  const handleLogout = async () => {
    setAccountMenuOpen(false);
    await logout();
    router.push('/login');
  };

  return (
    <>
      {/* Mobile overlay */}
      <div
        className={`sidebar-overlay ${mobileOpen ? 'visible' : ''}`}
        onClick={closeSidebar}
      />

      <aside className={`sidebar ${mobileOpen ? 'mobile-open' : ''}`} aria-label="Primary navigation">
        {/* ── Brand / Organisation Header ── */}
        <div style={{
          display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10,
          padding: '12px 14px', borderBottom: '1px solid var(--border-subtle)', flexShrink: 0,
        }}>
          <Link
            href="/dashboard"
            onClick={closeSidebar}
            style={{ display: 'flex', alignItems: 'center', gap: 10, minWidth: 0, textDecoration: 'none' }}
          >
            {tenantLogoUrl ? (
              <img
                src={tenantLogoUrl}
                alt={workspaceName}
                style={{ width: 32, height: 32, borderRadius: 7, objectFit: 'contain', border: '1px solid var(--border-subtle)', background: '#fff', flexShrink: 0 }}
              />
            ) : (
              <img
                src="/AnchorPro_logo.png"
                alt="Anchor Pro"
                style={{ height: 32, width: 'auto', maxWidth: 36, objectFit: 'contain', flexShrink: 0 }}
              />
            )}
            <div style={{ minWidth: 0 }}>
              <div className="sidebar-logo-text" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                {workspaceName || 'Anchor Pro'}
              </div>
              <div className="sidebar-logo-sub">Workshop Operations</div>
            </div>
          </Link>

          <button
            type="button"
            onClick={closeSidebar}
            className="sidebar-close-btn"
            style={{
              display: 'none', background: 'transparent', border: 'none',
              cursor: 'pointer', color: 'var(--text-muted)', padding: 4, borderRadius: 6,
            }}
            aria-label="Close sidebar"
          >
            <X size={16} />
          </button>
        </div>

        {/* ── Active Impersonation Banner ── */}
        {impersonating && (
          <div style={{
            margin: '8px 8px 0',
            background: '#FFFBEB',
            border: '1px solid #FDE68A',
            borderRadius: 8,
            padding: '8px 10px',
            display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8,
            flexShrink: 0,
          }}>
            <div style={{ minWidth: 0 }}>
              <div style={{ fontSize: 11, fontWeight: 700, color: '#B45309' }}>Tenant Admin Session</div>
              <div style={{ fontSize: 10.5, color: '#92400E', marginTop: 1 }}>Platform Owner impersonation</div>
            </div>
            <button
              type="button"
              className="btn btn-sm"
              style={{ fontSize: 10.5, minHeight: 24, padding: '2px 8px', background: '#FEF3C7', color: '#92400E', border: '1px solid #F59E0B', flexShrink: 0 }}
              onClick={async () => {
                await adminAccessApi.exitImpersonation();
                window.location.href = '/platform/tenants';
              }}
            >
              Exit
            </button>
          </div>
        )}

        {/* ── Scrollable Organisation Navigation ── */}
        <nav className="sidebar-scroll" aria-label="Workshop modules">
          {NAV_SECTIONS.map((section) => {
            const visibleItems = section.items.filter(item =>
              canAccess(item.href, user?.allowedRoutes || [], isPlatformOwner)
            );
            if (visibleItems.length === 0) return null;

            const isCollapsed = !!collapsedGroups[section.id];

            return (
              <div key={section.id} className="sidebar-section">
                <button
                  type="button"
                  className="sidebar-section-trigger"
                  onClick={() => toggleGroup(section.id)}
                  aria-expanded={!isCollapsed}
                >
                  <span>{section.label}</span>
                  <ChevronDown
                    size={12}
                    strokeWidth={2}
                    className={`sidebar-section-chevron ${isCollapsed ? 'collapsed' : ''}`}
                  />
                </button>

                {!isCollapsed && (
                  <div className="sidebar-section-items">
                    {visibleItems.map((item) => {
                      const Icon = item.icon;
                      const active = isRouteActive(pathname, item.href);
                      let displayLabel = item.dictKey ? t(item.dictKey, item.label) : item.label;
                      if (item.href === '/dashboard/assets') {
                        const eqTerm = t('Equipment', 'Equipment');
                        displayLabel = eqTerm === 'Equipment' ? 'Equipment & Fleet' : `${eqTerm} & Fleet`;
                      }
                      return (
                        <Link
                          key={item.href}
                          href={item.href}
                          onClick={closeSidebar}
                          className={`sidebar-nav-item ${active ? 'active' : ''}`}
                          aria-current={active ? 'page' : undefined}
                        >
                          <Icon size={15} strokeWidth={1.85} />
                          <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                            {displayLabel}
                          </span>
                        </Link>
                      );
                    })}
                  </div>
                )}
              </div>
            );
          })}

          {/* ── Platform Administration (Strictly Separated, PlatformOwner Only) ── */}
          {isPlatformOwner && (
            <div className="sidebar-platform-block">
              <div className="sidebar-section-label">Platform Administration</div>
              <div className="sidebar-section-items">
                <Link
                  href="/platform"
                  onClick={closeSidebar}
                  className={`sidebar-nav-item ${pathname.startsWith('/platform') ? 'active' : ''}`}
                >
                  <Globe size={15} strokeWidth={1.85} />
                  <span>Platform Administration</span>
                </Link>
              </div>
            </div>
          )}
        </nav>

        {/* ── Consistent Account & User Footer ── */}
        <div className="sidebar-footer">
          {accountMenuOpen && (
            <div style={{
              marginBottom: 6, padding: 4, borderRadius: 8,
              background: 'var(--bg-secondary)', border: '1px solid var(--border-subtle)',
              display: 'flex', flexDirection: 'column', gap: 2,
            }}>
              <Link
                href="/dashboard/settings"
                onClick={() => { setAccountMenuOpen(false); closeSidebar(); }}
                className="sidebar-nav-item"
                style={{ fontSize: 12.5, padding: '6px 8px' }}
              >
                <User size={14} strokeWidth={1.85} />
                <span>My Profile & Account</span>
              </Link>
              <button
                type="button"
                onClick={handleLogout}
                className="sidebar-nav-item"
                style={{ fontSize: 12.5, padding: '6px 8px', color: 'var(--accent-rose)' }}
              >
                <LogOut size={14} strokeWidth={1.85} style={{ color: 'var(--accent-rose)' }} />
                <span>Sign out</span>
              </button>
            </div>
          )}

          <button
            type="button"
            className="sidebar-user-btn"
            onClick={() => setAccountMenuOpen(o => !o)}
            aria-expanded={accountMenuOpen}
            aria-label="Account menu"
          >
            <div className="avatar" style={{ width: 28, height: 28, fontSize: 11, flexShrink: 0 }}>
              {initials}
            </div>
            <div style={{ flex: 1, minWidth: 0 }}>
              <div style={{
                fontSize: 13, fontWeight: 600, color: 'var(--text-primary)',
                overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', lineHeight: 1.25,
              }}>
                {displayName}
              </div>
              <div style={{ fontSize: 11, color: 'var(--text-muted)', lineHeight: 1.25 }}>
                {isPlatformOwner ? 'Platform Owner' : (userRoles[0] ?? 'User')}
              </div>
            </div>
            <ChevronDown
              size={13}
              style={{
                color: 'var(--text-muted)', flexShrink: 0,
                transition: 'transform 0.15s ease',
                transform: accountMenuOpen ? 'rotate(180deg)' : 'rotate(0deg)',
              }}
            />
          </button>
        </div>
      </aside>
    </>
  );
}
