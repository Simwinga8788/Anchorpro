'use client';

import '../globals.css';
import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { AuthProvider, useAuth } from '@/lib/AuthContext';
import { useState } from 'react';
import {
  Menu, X, LayoutDashboard, Building2, CreditCard, Layers,
  Settings, ScrollText, ArrowLeft, Globe
} from 'lucide-react';

const PLATFORM_SECTIONS = [
  {
    label: 'Overview',
    items: [
      { href: '/platform', label: 'Platform Overview', icon: LayoutDashboard },
    ],
  },
  {
    label: 'Tenant Governance',
    items: [
      { href: '/platform/tenants',  label: 'Organisations', icon: Building2 },
      { href: '/platform/payments', label: 'Billing & Payments', icon: CreditCard },
    ],
  },
  {
    label: 'Platform Configuration',
    items: [
      { href: '/platform/plans',    label: 'Subscription Plans', icon: Layers },
      { href: '/platform/settings', label: 'Platform Settings',  icon: Settings },
    ],
  },
  {
    label: 'Security & Audit',
    items: [
      { href: '/platform/audit',    label: 'Audit Logs', icon: ScrollText },
    ],
  },
];

function PlatformShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname() || '/platform';
  const { user } = useAuth();
  const [sidebarOpen, setSidebarOpen] = useState(false);

  const email = user?.email || 'Platform Administrator';
  const initials = (user?.firstName?.[0] || user?.email?.[0] || 'P').toUpperCase();

  return (
    <div style={{ display: 'flex', minHeight: '100vh', background: 'var(--bg-primary)' }}>
      {/* Mobile overlay */}
      {sidebarOpen && (
        <div
          onClick={() => setSidebarOpen(false)}
          style={{ position: 'fixed', inset: 0, background: 'rgba(15, 23, 42, 0.45)', zIndex: 49 }}
        />
      )}

      {/* Platform Administration Sidebar (Enterprise Light) */}
      <aside
        className={`platform-sidebar ${sidebarOpen ? 'platform-sidebar-open' : ''}`}
        style={{
          width: 240, minWidth: 240, background: 'var(--sidebar-bg)',
          borderRight: '1px solid var(--border-subtle)',
          display: 'flex', flexDirection: 'column',
          position: 'fixed', top: 0, left: 0, height: '100vh',
          zIndex: 50, transition: 'transform 0.2s ease',
        }}
      >
        <div style={{
          padding: '14px 16px', borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', alignItems: 'center', justifyContent: 'space-between',
        }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <div style={{
              width: 30, height: 30, background: 'var(--accent-blue)',
              borderRadius: 7, display: 'flex', alignItems: 'center', justifyContent: 'center',
              color: '#fff', flexShrink: 0,
            }}>
              <Globe size={15} />
            </div>
            <div>
              <div style={{ fontSize: 13.5, fontWeight: 700, color: 'var(--text-primary)', lineHeight: 1.2 }}>
                Platform Admin
              </div>
              <div style={{ fontSize: 10.5, color: 'var(--accent-blue)', fontWeight: 600, marginTop: 1 }}>
                SaaS Control Plane
              </div>
            </div>
          </div>
          <button
            type="button"
            onClick={() => setSidebarOpen(false)}
            className="platform-sidebar-close"
            style={{ background: 'transparent', border: 'none', cursor: 'pointer', color: 'var(--text-muted)', padding: 4, display: 'none' }}
            aria-label="Close platform sidebar"
          >
            <X size={16} />
          </button>
        </div>

        <nav className="sidebar-scroll" aria-label="Platform administration navigation">
          {PLATFORM_SECTIONS.map((sec) => (
            <div key={sec.label} className="sidebar-section">
              <div className="sidebar-section-label">{sec.label}</div>
              <div className="sidebar-section-items">
                {sec.items.map((item) => {
                  const Icon = item.icon;
                  const active = item.href === '/platform'
                    ? pathname === '/platform'
                    : pathname === item.href || pathname.startsWith(`${item.href}/`);
                  return (
                    <Link
                      key={item.href}
                      href={item.href}
                      onClick={() => setSidebarOpen(false)}
                      className={`sidebar-nav-item ${active ? 'active' : ''}`}
                      aria-current={active ? 'page' : undefined}
                    >
                      <Icon size={15} strokeWidth={1.85} />
                      <span>{item.label}</span>
                    </Link>
                  );
                })}
              </div>
            </div>
          ))}
        </nav>

        <div className="sidebar-footer">
          <Link
            href="/dashboard"
            className="sidebar-nav-item"
            style={{ color: 'var(--text-primary)', fontWeight: 600 }}
          >
            <ArrowLeft size={15} />
            <span>Back to Workspace</span>
          </Link>
        </div>
      </aside>

      {/* Main Content */}
      <div className="platform-main" style={{ marginLeft: 240, flex: 1, minWidth: 0 }}>
        <header style={{
          height: 56, borderBottom: '1px solid var(--border-subtle)',
          display: 'flex', alignItems: 'center', justifyContent: 'space-between',
          padding: '0 24px', position: 'sticky', top: 0,
          background: 'var(--topbar-bg)', backdropFilter: 'blur(12px)', zIndex: 40,
        }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button
              type="button"
              className="platform-hamburger"
              onClick={() => setSidebarOpen(true)}
              style={{
                display: 'none', background: 'transparent', border: 'none',
                cursor: 'pointer', color: 'var(--text-secondary)', padding: 6, borderRadius: 6,
              }}
              aria-label="Open platform sidebar"
            >
              <Menu size={18} />
            </button>
            <span style={{ fontSize: 11.5, fontWeight: 700, color: 'var(--accent-blue)', letterSpacing: '0.05em', textTransform: 'uppercase' }}>
              Platform Administration
            </span>
          </div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <span className="platform-email" style={{ fontSize: 12.5, color: 'var(--text-secondary)', fontWeight: 500 }}>
              {email}
            </span>
            <div className="avatar" style={{ width: 28, height: 28, fontSize: 11 }}>{initials}</div>
          </div>
        </header>
        <div style={{ padding: 24 }}>{children}</div>
      </div>

      <style>{`
        @media (max-width: 768px) {
          .platform-sidebar { transform: translateX(-100%); }
          .platform-sidebar.platform-sidebar-open { transform: translateX(0) !important; }
          .platform-sidebar-close { display: flex !important; }
          .platform-main { margin-left: 0 !important; }
          .platform-hamburger { display: flex !important; }
          .platform-email { display: none; }
        }
      `}</style>
    </div>
  );
}

export default function PlatformLayout({ children }: { children: React.ReactNode }) {
  return (
    <AuthProvider>
      <PlatformShell>{children}</PlatformShell>
    </AuthProvider>
  );
}
