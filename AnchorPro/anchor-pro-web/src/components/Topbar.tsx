'use client';

import { Bell, Search, ChevronDown, Menu, Check, RefreshCw, LogOut, Settings, WifiOff, X, ArrowRight } from 'lucide-react';
import { useState, useRef, useEffect } from 'react';
import { createPortal } from 'react-dom';
import { useRouter } from 'next/navigation';
import { useNotifications } from '@/lib/NotificationsContext';
import { useAuth } from '@/lib/AuthContext';
import { useDictionary } from '@/lib/DictionaryContext';
import { adminAccessApi, biApi } from '@/lib/api';

interface TopbarProps {
  title: string;
  breadcrumb?: string;
  onMenuToggle?: () => void;
}

const notifDotColor: Record<string, string> = {
  error:   'var(--accent-rose)',
  warning: 'var(--accent-amber)',
  success: 'var(--accent-emerald)',
  info:    'var(--accent-blue)',
};

export default function Topbar({ title, breadcrumb, onMenuToggle }: TopbarProps) {
  const router = useRouter();
  const { notifications, unreadCount, markAllRead, markRead, refresh: refreshNotifs } = useNotifications();
  const { user, logout, isPlatformOwner } = useAuth();
  const { t, workspaceName } = useDictionary();
  const [notifOpen, setNotifOpen] = useState(false);
  const [userMenuOpen, setUserMenuOpen] = useState(false);
  const [workspaceMenuOpen, setWorkspaceMenuOpen] = useState(false);
  const [tenants, setTenants] = useState<any[]>([]);
  const [isOffline, setIsOffline] = useState(false);

  // Global Search (Ctrl+K) state
  const [searchOpen, setSearchOpen] = useState(false);
  const [searchQuery, setSearchQuery] = useState('');
  const [searchResults, setSearchResults] = useState<any[]>([]);
  const [searching, setSearching] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);
  const searchInputRef = useRef<HTMLInputElement>(null);

  const navigateToResult = (item: any) => {
    setSearchOpen(false);
    setSearchQuery('');
    setSearchResults([]);
    setActiveIndex(0);
    if (item?.route) router.push(item.route);
  };

  const notifRef = useRef<HTMLDivElement>(null);
  const userRef = useRef<HTMLDivElement>(null);
  const workspaceRef = useRef<HTMLDivElement>(null);

  // Keyboard shortcut Ctrl+K / Cmd+K
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setSearchOpen(true);
        setTimeout(() => searchInputRef.current?.focus(), 40);
      } else if (e.key === 'Escape') {
        setSearchOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  // Debounced live search
  useEffect(() => {
    if (!searchOpen) return;
    const q = searchQuery.trim();
    if (!q) { setSearchResults([]); return; }
    const timer = setTimeout(async () => {
      setSearching(true);
      try {
        const res = await biApi.search(q);
        setSearchResults(res?.results || []);
        setActiveIndex(0);
      } catch {
        setSearchResults([]);
      } finally {
        setSearching(false);
      }
    }, 220);
    return () => clearTimeout(timer);
  }, [searchQuery, searchOpen]);

  // Load tenants for platform owner workspace switcher
  useEffect(() => {
    if (isPlatformOwner) {
      adminAccessApi.getTenants()
        .then(res => setTenants(Array.isArray(res) ? res : []))
        .catch(() => {});
    }

    // Offline detection
    const handleOnline = () => setIsOffline(false);
    const handleOffline = () => setIsOffline(true);
    if (typeof window !== 'undefined') {
      setIsOffline(!navigator.onLine);
      window.addEventListener('online', handleOnline);
      window.addEventListener('offline', handleOffline);
      return () => {
        window.removeEventListener('online', handleOnline);
        window.removeEventListener('offline', handleOffline);
      };
    }
  }, [isPlatformOwner]);

  // Close dropdowns when clicking outside
  useEffect(() => {
    function handleClickOutside(e: MouseEvent) {
      if (notifRef.current && !notifRef.current.contains(e.target as Node)) {
        setNotifOpen(false);
      }
      if (userRef.current && !userRef.current.contains(e.target as Node)) {
        setUserMenuOpen(false);
      }
      if (workspaceRef.current && !workspaceRef.current.contains(e.target as Node)) {
        setWorkspaceMenuOpen(false);
      }
    }
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, []);

  const displayName = user
    ? [user.firstName, user.lastName].filter(Boolean).join(' ') || user.email || 'User'
    : 'User';
  const initials = displayName
    .split(' ')
    .map((w: string) => w[0])
    .slice(0, 2)
    .join('')
    .toUpperCase() || 'U';

  const displayBreadcrumb = workspaceName || 'Anchor Pro';

  return (
    <div className="topbar">
      <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
        {/* Hamburger — visible on mobile only */}
        <button
          className="topbar-hamburger"
          onClick={onMenuToggle}
          aria-label="Toggle sidebar"
        >
          <Menu size={18} />
        </button>

        <div ref={workspaceRef} style={{ position: 'relative', minWidth: 0, flex: 1 }}>
          {displayBreadcrumb && (
            <div 
              style={{ display: 'flex', alignItems: 'center', gap: 4, cursor: isPlatformOwner ? 'pointer' : 'default' }}
              onClick={() => isPlatformOwner && setWorkspaceMenuOpen(prev => !prev)}
            >
              <div className="topbar-breadcrumb">{displayBreadcrumb}</div>
              {isPlatformOwner && <ChevronDown size={12} style={{ color: 'var(--text-muted)', marginTop: -1 }} />}
            </div>
          )}
          
          {workspaceMenuOpen && isPlatformOwner && tenants.length > 0 && (
            <div style={{
              position: 'absolute', top: '100%', left: 0,
              width: 240, background: 'var(--bg-elevated)',
              border: '1px solid var(--border-default)', borderRadius: 'var(--radius-lg)',
              boxShadow: '0 8px 24px rgba(0,0,0,0.24)',
              zIndex: 350, overflow: 'hidden',
              marginTop: 4,
            }}>
              <div style={{ padding: '8px 12px', borderBottom: '1px solid var(--border-subtle)', fontSize: 11, fontWeight: 600, color: 'var(--text-muted)', textTransform: 'uppercase', letterSpacing: 0.5 }}>
                Switch Workspace
              </div>
              <div style={{ maxHeight: 250, overflowY: 'auto', padding: 4 }}>
                {tenants.map(t => {
                  const tName = t.name ?? t.companyName;
                  const isCurrent = tName === workspaceName;
                  return (
                    <button
                      key={t.id}
                      className="btn btn-ghost btn-sm"
                      style={{
                        width: '100%', justifyContent: 'flex-start', padding: '7px 10px', gap: 8,
                        fontSize: 13, color: 'var(--text-primary)', fontWeight: 500,
                        textAlign: 'left', display: 'flex', alignItems: 'center',
                      }}
                      onClick={async () => {
                        setWorkspaceMenuOpen(false);
                        try {
                          await adminAccessApi.impersonate(t.id);
                          window.location.href = '/dashboard';
                        } catch (e) {
                          alert('Failed to switch workspace');
                        }
                      }}
                    >
                      <div style={{
                        width: 8, height: 8, borderRadius: '50%',
                        background: isCurrent ? 'var(--accent-blue)' : 'transparent',
                        border: isCurrent ? 'none' : '1px solid var(--border-default)',
                        flexShrink: 0,
                      }} />
                      <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                        {tName}
                      </span>
                    </button>
                  );
                })}
              </div>
            </div>
          )}
        </div>
      </div>

      <div style={{ display: 'flex', alignItems: 'center', gap: '8px' }}>
        {isOffline && (
          <div style={{
            display: 'flex', alignItems: 'center', gap: 6,
            background: 'var(--accent-amber)', color: '#000',
            padding: '4px 8px', borderRadius: '4px',
            fontSize: 11, fontWeight: 600,
          }}>
            <WifiOff size={12} />
            <span className="hidden sm:inline">Offline Mode</span>
          </div>
        )}

        {/* Global Search Trigger (Ctrl+K) */}
        <div className="topbar-search-wrap" style={{ position: 'relative' }}>
          <button
            type="button"
            onClick={() => { setSearchOpen(true); setTimeout(() => searchInputRef.current?.focus(), 40); }}
            style={{
              display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 10,
              height: 32, minWidth: 210, padding: '0 10px',
              background: 'var(--bg-secondary)', border: '1px solid var(--border-default)',
              borderRadius: 'var(--radius-md)', color: 'var(--text-muted)', fontSize: 12.5,
              cursor: 'pointer',
            }}
          >
            <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
              <Search size={13} /> Search jobs, assets, quotes…
            </span>
            <kbd style={{ fontSize: 10, padding: '1px 5px', borderRadius: 4, border: '1px solid var(--border-default)', background: 'var(--bg-card)', color: 'var(--text-secondary)', fontFamily: 'var(--font-mono)' }}>
              Ctrl K
            </kbd>
          </button>
        </div>

        {/* Global Search Command Palette Modal — portaled to document.body to escape topbar backdrop-filter containing block */}
        {searchOpen && typeof document !== 'undefined' && createPortal(
          <div
            className="modal-overlay"
            onClick={() => setSearchOpen(false)}
            style={{ zIndex: 9999, paddingTop: 72, alignItems: 'flex-start' }}
          >
            <div className="modal-content" style={{ maxWidth: 580, width: '100%', margin: '0 auto' }} onClick={e => e.stopPropagation()}>
              <div style={{ display: 'flex', alignItems: 'center', gap: 10, padding: '12px 16px', borderBottom: '1px solid var(--border-subtle)' }}>
                <Search size={16} style={{ color: 'var(--accent-blue)' }} />
                <input
                  ref={searchInputRef}
                  type="text"
                  value={searchQuery}
                  onChange={e => setSearchQuery(e.target.value)}
                  onKeyDown={e => {
                    if (e.key === 'ArrowDown' && searchResults.length > 0) {
                      e.preventDefault();
                      setActiveIndex(i => (i + 1) % searchResults.length);
                    } else if (e.key === 'ArrowUp' && searchResults.length > 0) {
                      e.preventDefault();
                      setActiveIndex(i => (i - 1 + searchResults.length) % searchResults.length);
                    } else if (e.key === 'Enter' && searchResults.length > 0) {
                      e.preventDefault();
                      navigateToResult(searchResults[activeIndex] ?? searchResults[0]);
                    }
                  }}
                  placeholder={`Search Job #, ${t('Equipment', 'Equipment')}, Fleet #, Customers, Quotes, Invoices...`}
                  style={{ flex: 1, border: 'none', outline: 'none', fontSize: 14, background: 'transparent', color: 'var(--text-primary)' }}
                />
                <button type="button" className="modal-close" onClick={() => setSearchOpen(false)}><X size={15} /></button>
              </div>
              <div style={{ maxHeight: 400, overflowY: 'auto', padding: 10 }}>
                {!searchQuery.trim() ? (
                  <div style={{ padding: '24px 12px', textAlign: 'center', fontSize: 12.5, color: 'var(--text-muted)' }}>
                    Type a job number (e.g. <code>1001</code>), fleet number (e.g. <code>EXC-490</code>), customer name, or invoice number.
                  </div>
                ) : searching ? (
                  <div style={{ padding: '24px 12px', textAlign: 'center', fontSize: 12.5, color: 'var(--text-muted)' }}>Searching workspace...</div>
                ) : searchResults.length === 0 ? (
                  <div style={{ padding: '24px 12px', textAlign: 'center', fontSize: 12.5, color: 'var(--text-muted)' }}>
                    No records matched &ldquo;{searchQuery}&rdquo;.
                  </div>
                ) : (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
                    {searchResults.map((item, idx) => {
                      const isActive = idx === activeIndex;
                      return (
                        <button
                          key={`${item.entityType}-${item.id}-${idx}`}
                          type="button"
                          onClick={() => navigateToResult(item)}
                          onMouseEnter={() => setActiveIndex(idx)}
                          style={{
                            display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12,
                            padding: '9px 12px', borderRadius: 8,
                            border: `1px solid ${isActive ? 'var(--border-default)' : 'transparent'}`,
                            background: isActive ? 'var(--bg-hover)' : 'transparent',
                            textAlign: 'left', cursor: 'pointer', width: '100%',
                          }}
                        >
                          <div style={{ minWidth: 0 }}>
                            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                              <span className="badge badge-blue" style={{ fontSize: 10 }}>{item.entityType}</span>
                              <span style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)' }}>{item.title}</span>
                            </div>
                            <div style={{ fontSize: 11.5, color: 'var(--text-muted)', marginTop: 2, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                              {item.subtitle}
                            </div>
                          </div>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexShrink: 0 }}>
                            {item.badge && <span className="badge badge-muted" style={{ fontSize: 10 }}>{item.badge}</span>}
                            <ArrowRight size={13} style={{ color: 'var(--text-muted)' }} />
                          </div>
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>
            </div>
          </div>,
          document.body
        )}

        {/* Notifications */}
        <div ref={notifRef} style={{ position: 'relative' }}>
          <button
            className="btn btn-ghost btn-sm"
            style={{ position: 'relative', padding: '7px' }}
            onClick={() => setNotifOpen(prev => !prev)}
            aria-label="Notifications"
          >
            <Bell size={15} />
            {unreadCount > 0 && (
              <span style={{
                position: 'absolute', top: '4px', right: '4px',
                width: unreadCount > 9 ? '14px' : '8px',
                height: unreadCount > 9 ? '14px' : '8px',
                borderRadius: '50%',
                background: 'var(--accent-rose)',
                border: '1.5px solid var(--bg-primary)',
                fontSize: '8px',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'center',
                color: 'white',
                fontWeight: 700,
              }}>
                {unreadCount > 9 ? '9+' : (unreadCount > 1 ? unreadCount : '')}
              </span>
            )}
          </button>

          {notifOpen && (
            <div className="notif-drawer">
              <div className="notif-header">
                <span className="notif-title">
                  Notifications
                  {unreadCount > 0 && (
                    <span style={{
                      marginLeft: 8, fontSize: 11, fontWeight: 500,
                      background: 'var(--accent-rose-dim)', color: 'var(--accent-rose)',
                      padding: '1px 6px', borderRadius: 10,
                    }}>
                      {unreadCount} new
                    </span>
                  )}
                </span>
                <div style={{ display: 'flex', gap: 4 }}>
                  <button
                    className="btn btn-ghost btn-sm"
                    style={{ padding: '4px 6px' }}
                    onClick={refreshNotifs}
                    title="Refresh alerts"
                  >
                    <RefreshCw size={11} />
                  </button>
                  {unreadCount > 0 && (
                    <button
                      className="btn btn-ghost btn-sm"
                      style={{ fontSize: 11, padding: '3px 8px', display: 'flex', alignItems: 'center', gap: 4 }}
                      onClick={markAllRead}
                    >
                      <Check size={11} /> Mark all read
                    </button>
                  )}
                </div>
              </div>

              <div className="notif-list">
                {notifications.length === 0 ? (
                  <div className="notif-empty">No notifications</div>
                ) : (
                  notifications.map(n => (
                    <div
                      key={n.id}
                      className={`notif-item ${!n.read ? 'unread' : ''}`}
                      onClick={() => markRead(n.id)}
                    >
                      <span
                        className="notif-dot"
                        style={{ background: !n.read ? notifDotColor[n.type] : 'var(--border-default)' }}
                      />
                      <div className="notif-content">
                        <div className="notif-item-title">{n.title}</div>
                        <div className="notif-item-msg">{n.message}</div>
                        <div className="notif-item-time">{n.time}</div>
                      </div>
                    </div>
                  ))
                )}
              </div>
            </div>
          )}
        </div>

        {/* User menu */}
        <div ref={userRef} style={{ position: 'relative' }}>
          <button
            className="user-chip"
            onClick={() => setUserMenuOpen(prev => !prev)}
          >
            <div className="avatar" style={{ width: '24px', height: '24px', fontSize: '10px' }}>{initials}</div>
            <span className="user-chip-name" style={{ maxWidth: 100, overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', display: 'block' }}>
              {displayName}
            </span>
            <ChevronDown size={12} style={{ color: 'var(--text-muted)' }} />
          </button>

          {userMenuOpen && (
            <div style={{
              position: 'absolute', top: 'calc(100% + 6px)', right: 0,
              width: 200, background: 'var(--bg-elevated)',
              border: '1px solid var(--border-default)', borderRadius: 'var(--radius-lg)',
              boxShadow: '0 8px 24px rgba(0,0,0,0.24)',
              zIndex: 300, overflow: 'hidden',
              animation: 'fadeInUp 0.15s ease forwards',
            }}>
              <div style={{ padding: '12px 14px', borderBottom: '1px solid var(--border-subtle)' }}>
                <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)' }}>{displayName}</div>
                <div style={{ fontSize: 11, color: 'var(--text-muted)', marginTop: 2 }}>{user?.email}</div>
                {user?.roles?.[0] && (
                  <span style={{ marginTop: 6, display: 'inline-block', fontSize: 10, padding: '2px 7px', background: 'var(--accent-blue-dim)', color: 'var(--accent-blue)', borderRadius: 4, fontWeight: 500 }}>
                    {user.roles[0]}
                  </span>
                )}
              </div>
              <div style={{ padding: 6 }}>
                <button
                  className="btn btn-ghost btn-sm"
                  style={{ width: '100%', justifyContent: 'flex-start', padding: '7px 10px', gap: 8 }}
                  onClick={() => { setUserMenuOpen(false); window.location.href = '/dashboard/settings'; }}
                >
                  <Settings size={13} /> Settings
                </button>
                <button
                  className="btn btn-ghost btn-sm"
                  style={{ width: '100%', justifyContent: 'flex-start', padding: '7px 10px', gap: 8, color: 'var(--accent-rose)' }}
                  onClick={() => { setUserMenuOpen(false); logout(); }}
                >
                  <LogOut size={13} /> Sign out
                </button>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
