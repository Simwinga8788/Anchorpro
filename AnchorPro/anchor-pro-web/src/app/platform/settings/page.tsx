'use client';

import { Save, Globe, Mail, Shield, Database, RefreshCw, CheckCircle2, AlertTriangle, Loader2, Lock } from 'lucide-react';
import { useState, useEffect, useCallback } from 'react';
import { settingsApi } from '@/lib/api';

export default function PlatformSettingsPage() {
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [err, setErr] = useState<string | null>(null);
  const [storedSecrets, setStoredSecrets] = useState<{ smtpPass: boolean; stripeWebhook: boolean }>({
    smtpPass: false,
    stripeWebhook: false,
  });

  const [settings, setSettings] = useState({
    platformName:          'Anchor Pro',
    platformCurrency:      'ZMW',
    supportEmail:          '',
    trialDays:             '14',
    maxTenantsPerNode:     '100',
    defaultPlanId:         '1',
    maintenanceMode:       false,
    emailNotifications:    true,
    allowSelfSignup:       true,
    requireEmailVerify:    false,
    sessionTimeout:        '60',
    failedLoginLimit:      '5',
    jwtExpiryHours:        '24',
    smtpHost:              '',
    smtpPort:              '587',
    smtpUser:              '',
    smtpPass:              '',
    smtpFromName:          'Anchor Pro',
    smtpFromAddress:       '',
    stripePublicKey:       '',
    stripeWebhookSecret:   '',
  });

  const KEY_MAP: Record<string, { key: string; group: string; secret?: boolean }> = {
    platformName:          { key: 'Platform.Name',                   group: 'Platform' },
    platformCurrency:      { key: 'Platform.Currency',               group: 'Platform' },
    supportEmail:          { key: 'Platform.SupportEmail',           group: 'Platform' },
    trialDays:             { key: 'Platform.TrialDays',              group: 'Platform' },
    maxTenantsPerNode:     { key: 'Platform.MaxTenants',             group: 'Platform' },
    defaultPlanId:         { key: 'Platform.DefaultPlanId',          group: 'Platform' },
    maintenanceMode:       { key: 'Platform.MaintenanceMode',        group: 'Platform' },
    emailNotifications:    { key: 'Platform.EmailNotifications',     group: 'Email' },
    allowSelfSignup:       { key: 'Platform.AllowSelfSignup',        group: 'Platform' },
    requireEmailVerify:    { key: 'Platform.RequireEmailVerify',     group: 'Security' },
    sessionTimeout:        { key: 'Security.SessionTimeoutMinutes',  group: 'Security' },
    failedLoginLimit:      { key: 'Security.FailedLoginLimit',       group: 'Security' },
    jwtExpiryHours:        { key: 'Security.JwtExpiryHours',         group: 'Security' },
    smtpHost:              { key: 'Email.SmtpHost',                  group: 'Email' },
    smtpPort:              { key: 'Email.SmtpPort',                  group: 'Email' },
    smtpUser:              { key: 'Email.SmtpUser',                  group: 'Email' },
    smtpPass:              { key: 'Email.SmtpPass',                  group: 'Email', secret: true },
    smtpFromName:          { key: 'Email.FromName',                  group: 'Email' },
    smtpFromAddress:       { key: 'Email.FromAddress',               group: 'Email' },
    stripePublicKey:       { key: 'Stripe.PublicKey',                group: 'Billing' },
    stripeWebhookSecret:   { key: 'Stripe.WebhookSecret',            group: 'Billing', secret: true },
  };

  const load = useCallback(async () => {
    setLoading(true);
    setErr(null);
    try {
      const all = await settingsApi.getGlobal();
      if (Array.isArray(all)) {
        const find = (key: string) => all.find((s: any) => s.key === key);
        const get = (key: string, fallback: string) => find(key)?.value ?? fallback;
        setStoredSecrets({
          smtpPass: Boolean(find('Email.SmtpPass')?.hasValue || find('Smtp_Pass')?.hasValue),
          stripeWebhook: Boolean(find('Stripe.WebhookSecret')?.hasValue),
        });
        setSettings(prev => ({
          platformName:          get('Platform.Name',                 prev.platformName),
          platformCurrency:      get('Platform.Currency',             prev.platformCurrency),
          supportEmail:          get('Platform.SupportEmail',         prev.supportEmail),
          trialDays:             get('Platform.TrialDays',            prev.trialDays),
          maxTenantsPerNode:     get('Platform.MaxTenants',           prev.maxTenantsPerNode),
          defaultPlanId:         get('Platform.DefaultPlanId',        prev.defaultPlanId),
          maintenanceMode:       get('Platform.MaintenanceMode',      'false') === 'true',
          emailNotifications:    get('Platform.EmailNotifications',   'true')  === 'true',
          allowSelfSignup:       get('Platform.AllowSelfSignup',      'true')  === 'true',
          requireEmailVerify:    get('Platform.RequireEmailVerify',   'false') === 'true',
          sessionTimeout:        get('Security.SessionTimeoutMinutes',prev.sessionTimeout),
          failedLoginLimit:      get('Security.FailedLoginLimit',     prev.failedLoginLimit),
          jwtExpiryHours:        get('Security.JwtExpiryHours',       prev.jwtExpiryHours),
          smtpHost:              get('Email.SmtpHost',                get('Smtp_Host', '')),
          smtpPort:              get('Email.SmtpPort',                get('Smtp_Port', '587')),
          smtpUser:              get('Email.SmtpUser',                get('Smtp_User', '')),
          smtpPass:              '', // Secrets are masked server-side and never prefilled
          smtpFromName:          get('Email.FromName',                get('Email_From_Name', 'Anchor Pro')),
          smtpFromAddress:       get('Email.FromAddress',             get('Email_From_Address', '')),
          stripePublicKey:       get('Stripe.PublicKey',              prev.stripePublicKey),
          stripeWebhookSecret:   '', // Masked server-side
        }));
      }
    } catch (e: any) {
      setErr(e?.message || 'Failed to load platform settings');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { load(); }, [load]);

  const handleSave = async () => {
    setSaving(true); setErr(null);
    try {
      const entries = Object.entries(settings) as [string, any][];
      for (const [localKey, value] of entries) {
        const meta = KEY_MAP[localKey];
        if (!meta) continue;
        // Skip empty secret fields so stored secrets are preserved
        if (meta.secret && !String(value || '').trim()) continue;
        await settingsApi.upsertGlobal(meta.key, String(value), '', meta.group);
      }
      setSaved(true);
      await load();
      setTimeout(() => setSaved(false), 3000);
    } catch (e: any) {
      setErr(e?.message || 'Save failed');
    } finally {
      setSaving(false);
    }
  };

  const Toggle = ({ value, onChange }: { value: boolean; onChange: (v: boolean) => void }) => (
    <button type="button" onClick={() => onChange(!value)} style={{
      width: 42, height: 24, borderRadius: 12, border: 'none', cursor: 'pointer',
      background: value ? 'var(--accent-blue)' : 'var(--border-default)',
      position: 'relative', transition: 'background 0.2s', flexShrink: 0,
    }}>
      <div style={{
        width: 18, height: 18, borderRadius: '50%', background: 'white',
        position: 'absolute', top: 3, left: value ? 21 : 3,
        transition: 'left 0.2s', boxShadow: '0 1px 3px rgba(0,0,0,0.25)',
      }} />
    </button>
  );

  const Field = ({ label, sub, children }: { label: string; sub?: string; children: React.ReactNode }) => (
    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', padding: '14px 0', borderBottom: '1px solid var(--border-subtle)', gap: 16, flexWrap: 'wrap' }}>
      <div style={{ flex: 1, minWidth: 220 }}>
        <div style={{ fontSize: 13, fontWeight: 600, color: 'var(--text-primary)', marginBottom: 2 }}>{label}</div>
        {sub && <div style={{ fontSize: 11.5, color: 'var(--text-tertiary)' }}>{sub}</div>}
      </div>
      {children}
    </div>
  );

  if (loading) {
    return (
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 60, gap: 10, color: 'var(--text-muted)' }}>
        <Loader2 size={18} style={{ animation: 'spin 1s linear infinite' }} /> Loading platform settings…
      </div>
    );
  }

  return (
    <div style={{ maxWidth: 960 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', marginBottom: 20, flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h1 className="page-title" style={{ margin: 0 }}>Platform Settings</h1>
          <p className="page-subtitle" style={{ marginTop: 4 }}>
            Global SaaS control-plane settings — distinct from per-organisation workshop settings. Secrets are never returned in plaintext.
          </p>
        </div>
        <button type="button" className="btn btn-secondary btn-sm" onClick={load}>
          <RefreshCw size={13} /> Reload
        </button>
      </div>

      {saved && (
        <div style={{ padding: '10px 14px', borderRadius: 8, background: '#ECFDF5', border: '1px solid #A7F3D0', color: '#047857', fontSize: 13, display: 'flex', alignItems: 'center', gap: 8, marginBottom: 16 }}>
          <CheckCircle2 size={15} /> Platform settings saved and audited.
        </div>
      )}
      {err && (
        <div style={{ padding: '10px 14px', borderRadius: 8, background: '#FEF2F2', border: '1px solid #FECACA', color: '#B91C1C', fontSize: 13, display: 'flex', alignItems: 'center', gap: 8, marginBottom: 16 }}>
          <AlertTriangle size={15} /> {err}
        </div>
      )}

      <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
        {/* General */}
        <div className="card" style={{ padding: '4px 20px 16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '14px 0 4px' }}>
            <Globe size={15} style={{ color: 'var(--accent-blue)' }} />
            <span style={{ fontSize: 12, fontWeight: 700, color: 'var(--accent-blue)', textTransform: 'uppercase', letterSpacing: 0.5 }}>Platform Identity & Provisioning</span>
          </div>
          <Field label="Platform Name" sub="Displayed on landing screens and platform email headers">
            <input className="form-input" style={{ width: 260 }} value={settings.platformName}
              onChange={e => setSettings(s => ({ ...s, platformName: e.target.value }))} />
          </Field>
          <Field label="Platform Billing Currency" sub="3-letter ISO currency code used for SaaS plans and MRR metrics (e.g. ZMW, USD, ZAR)">
            <input className="form-input" style={{ width: 110, textTransform: 'uppercase' }} maxLength={3} value={settings.platformCurrency}
              onChange={e => setSettings(s => ({ ...s, platformCurrency: e.target.value.toUpperCase() }))} />
          </Field>
          <Field label="Support Email" sub="Where tenant support requests are directed">
            <input className="form-input" style={{ width: 260 }} type="email" placeholder="support@example.com" value={settings.supportEmail}
              onChange={e => setSettings(s => ({ ...s, supportEmail: e.target.value }))} />
          </Field>
          <Field label="Default Trial Period (days)" sub="Applied automatically during new organisation provisioning & trial plan assignment">
            <input className="form-input" style={{ width: 110 }} type="number" min="1" max="365" value={settings.trialDays}
              onChange={e => setSettings(s => ({ ...s, trialDays: e.target.value }))} />
          </Field>
          <Field label="Max Organisations per Node" sub="Capacity advisory limit">
            <input className="form-input" style={{ width: 110 }} type="number" min="1" value={settings.maxTenantsPerNode}
              onChange={e => setSettings(s => ({ ...s, maxTenantsPerNode: e.target.value }))} />
          </Field>
          <Field label="Allow Self-Signup" sub="Let organisations register directly without a platform invitation">
            <Toggle value={settings.allowSelfSignup} onChange={v => setSettings(s => ({ ...s, allowSelfSignup: v }))} />
          </Field>
          <Field label="Require Email Verification" sub="New accounts must verify email before signing in">
            <Toggle value={settings.requireEmailVerify} onChange={v => setSettings(s => ({ ...s, requireEmailVerify: v }))} />
          </Field>
        </div>

        {/* Email / SMTP */}
        <div className="card" style={{ padding: '4px 20px 16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '14px 0 4px' }}>
            <Mail size={15} style={{ color: 'var(--accent-blue)' }} />
            <span style={{ fontSize: 12, fontWeight: 700, color: 'var(--accent-blue)', textTransform: 'uppercase', letterSpacing: 0.5 }}>Platform Default Email / SMTP</span>
          </div>
          <Field label="Global Email Delivery" sub="Master switch for outbound platform emails">
            <Toggle value={settings.emailNotifications} onChange={v => setSettings(s => ({ ...s, emailNotifications: v }))} />
          </Field>
          <Field label="SMTP Host" sub="Used as platform fallback when an organisation has not configured its own SMTP">
            <input className="form-input" style={{ width: 260 }} placeholder="smtp.example.com" value={settings.smtpHost}
              onChange={e => setSettings(s => ({ ...s, smtpHost: e.target.value }))} />
          </Field>
          <Field label="SMTP Port" sub="Usually 587 (STARTTLS) or 465 (SSL)">
            <input className="form-input" style={{ width: 110 }} type="number" min="1" max="65535" value={settings.smtpPort}
              onChange={e => setSettings(s => ({ ...s, smtpPort: e.target.value }))} />
          </Field>
          <Field label="SMTP Username" sub="Authentication username">
            <input className="form-input" style={{ width: 260 }} placeholder="user@example.com" value={settings.smtpUser}
              onChange={e => setSettings(s => ({ ...s, smtpUser: e.target.value }))} />
          </Field>
          <Field label="SMTP Password" sub={storedSecrets.smtpPass ? 'Password is stored securely (masked) — leave blank to keep current' : 'Stored encrypted/masked — never exposed in API responses'}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
              {storedSecrets.smtpPass && <span className="badge badge-green" style={{ fontSize: 10 }}><Lock size={10} /> Stored</span>}
              <input className="form-input" style={{ width: 240 }} type="password" placeholder={storedSecrets.smtpPass ? 'Leave blank to keep current' : 'Enter SMTP password'}
                value={settings.smtpPass} onChange={e => setSettings(s => ({ ...s, smtpPass: e.target.value }))} />
            </div>
          </Field>
          <Field label="From Display Name" sub="Sender display name in outbound emails">
            <input className="form-input" style={{ width: 260 }} value={settings.smtpFromName}
              onChange={e => setSettings(s => ({ ...s, smtpFromName: e.target.value }))} />
          </Field>
          <Field label="From Email Address" sub="Sender email address (defaults to SMTP username if blank)">
            <input className="form-input" style={{ width: 260 }} type="email" placeholder="no-reply@example.com" value={settings.smtpFromAddress}
              onChange={e => setSettings(s => ({ ...s, smtpFromAddress: e.target.value }))} />
          </Field>
        </div>

        {/* Billing / Stripe */}
        <div className="card" style={{ padding: '4px 20px 16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '14px 0 4px' }}>
            <Shield size={15} style={{ color: 'var(--accent-emerald)' }} />
            <span style={{ fontSize: 12, fontWeight: 700, color: 'var(--accent-emerald)', textTransform: 'uppercase', letterSpacing: 0.5 }}>Payment Gateway (Stripe)</span>
          </div>
          <Field label="Stripe Publishable Key" sub="pk_live_... or pk_test_...">
            <input className="form-input" style={{ width: 280 }} placeholder="pk_..." value={settings.stripePublicKey}
              onChange={e => setSettings(s => ({ ...s, stripePublicKey: e.target.value }))} />
          </Field>
          <Field label="Stripe Webhook Secret" sub={storedSecrets.stripeWebhook ? 'Secret stored securely — leave blank to keep current' : 'whsec_... used to verify incoming webhooks'}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
              {storedSecrets.stripeWebhook && <span className="badge badge-green" style={{ fontSize: 10 }}><Lock size={10} /> Stored</span>}
              <input className="form-input" style={{ width: 240, fontFamily: 'var(--font-mono)', fontSize: 12 }} type="password"
                placeholder={storedSecrets.stripeWebhook ? 'Leave blank to keep current' : 'whsec_...'}
                value={settings.stripeWebhookSecret}
                onChange={e => setSettings(s => ({ ...s, stripeWebhookSecret: e.target.value }))} />
            </div>
          </Field>
        </div>

        {/* Security & Maintenance */}
        <div className="card" style={{ padding: '4px 20px 16px' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, padding: '14px 0 4px' }}>
            <Database size={15} style={{ color: 'var(--accent-rose)' }} />
            <span style={{ fontSize: 12, fontWeight: 700, color: 'var(--accent-rose)', textTransform: 'uppercase', letterSpacing: 0.5 }}>Security & Maintenance</span>
          </div>
          <Field label="Session Timeout (minutes)" sub="Idle timeout before re-authentication is required">
            <select className="form-select" style={{ width: 170 }} value={settings.sessionTimeout}
              onChange={e => setSettings(s => ({ ...s, sessionTimeout: e.target.value }))}>
              <option value="30">30 minutes</option>
              <option value="60">60 minutes</option>
              <option value="240">4 hours</option>
              <option value="480">8 hours</option>
              <option value="0">Never</option>
            </select>
          </Field>
          <Field label="Failed Login Limit" sub="Lock accounts after consecutive failed attempts">
            <select className="form-select" style={{ width: 170 }} value={settings.failedLoginLimit}
              onChange={e => setSettings(s => ({ ...s, failedLoginLimit: e.target.value }))}>
              <option value="3">3 attempts</option>
              <option value="5">5 attempts</option>
              <option value="10">10 attempts</option>
            </select>
          </Field>
          <Field label="Maintenance Mode" sub="Temporarily restricts tenant access for platform maintenance">
            <Toggle value={settings.maintenanceMode} onChange={v => setSettings(s => ({ ...s, maintenanceMode: v }))} />
          </Field>
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10 }}>
          <button type="button" className="btn btn-secondary" onClick={load} disabled={loading}>Discard Changes</button>
          <button type="button" className="btn btn-primary" onClick={handleSave} disabled={saving}>
            {saving ? <><Loader2 size={14} style={{ animation: 'spin 1s linear infinite' }} /> Saving…</> : <><Save size={14} /> Save Platform Settings</>}
          </button>
        </div>
      </div>

      <style>{`@keyframes spin { to { transform: rotate(360deg) } }`}</style>
    </div>
  );
}
