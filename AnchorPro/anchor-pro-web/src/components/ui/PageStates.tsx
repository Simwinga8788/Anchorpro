'use client';

import React from 'react';
import { AlertCircle, RefreshCw } from 'lucide-react';

export function SkeletonBlock({
  width = '100%',
  height = 16,
  radius = 6,
  style,
}: {
  width?: string | number;
  height?: number;
  radius?: number;
  style?: React.CSSProperties;
}) {
  return (
    <div
      className="loading-skeleton"
      style={{ width, height, borderRadius: radius, ...style }}
      aria-hidden="true"
    />
  );
}

export function TableSkeleton({ rows = 5, cols = 6 }: { rows?: number; cols?: number }) {
  return (
    <>
      {Array.from({ length: rows }).map((_, r) => (
        <tr key={r}>
          {Array.from({ length: cols }).map((__, c) => (
            <td key={c}>
              <SkeletonBlock height={14} width={c === 0 ? '70%' : '85%'} />
            </td>
          ))}
        </tr>
      ))}
    </>
  );
}

export function EmptyState({
  icon,
  title,
  description,
  action,
}: {
  icon: React.ReactNode;
  title: string;
  description?: string;
  action?: React.ReactNode;
}) {
  return (
    <div className="empty-state">
      <div className="empty-state-icon">{icon}</div>
      <h3>{title}</h3>
      {description && <p style={{ maxWidth: 380, marginTop: 4 }}>{description}</p>}
      {action && <div style={{ marginTop: 16 }}>{action}</div>}
    </div>
  );
}

export function ErrorState({
  title = 'Unable to load data',
  message,
  onRetry,
}: {
  title?: string;
  message?: string;
  onRetry?: () => void;
}) {
  return (
    <div className="empty-state" style={{ padding: '40px 20px' }}>
      <div
        className="empty-state-icon"
        style={{ background: 'var(--accent-rose-dim)', borderColor: 'rgba(185,28,28,0.2)', color: 'var(--accent-rose)' }}
      >
        <AlertCircle size={22} />
      </div>
      <h3>{title}</h3>
      {message && <p style={{ maxWidth: 420, marginTop: 4 }}>{message}</p>}
      {onRetry && (
        <button type="button" className="btn btn-secondary btn-sm" style={{ marginTop: 14 }} onClick={onRetry}>
          <RefreshCw size={13} /> Retry
        </button>
      )}
    </div>
  );
}

export type SemanticTone = 'blue' | 'green' | 'amber' | 'rose' | 'violet' | 'teal' | 'indigo' | 'muted';

export function StatusBadge({
  label,
  tone = 'muted',
  dot = true,
}: {
  label: string;
  tone?: SemanticTone;
  dot?: boolean;
}) {
  return (
    <span className={`badge badge-${tone}`}>
      {dot && <span className={`status-dot ${tone}`} />}
      {label}
    </span>
  );
}
