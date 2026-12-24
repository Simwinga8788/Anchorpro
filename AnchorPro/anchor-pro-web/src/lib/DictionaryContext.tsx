'use client';

import React, { createContext, useContext, useState, useEffect, useCallback } from 'react';
import { settingsApi } from './api';
import { useAuth } from './AuthContext';

export interface OrgSettingsSnapshot {
  workspaceName: string;
  tenantLogoUrl: string;
  address: string;
  contactEmail: string;
  contactPhone: string;
  currency: string;
  defaultTaxRate: number;
  defaultPaymentTermsDays: number;
  paymentTermsLabel: string;
  bankTransferInstructions: string;
  defaultQuoteValidityDays: number;
  defaultLaborBillingRate: number;
  defaultPartsMarkupPercent: number;
  defaultLaborMarkupPercent: number;
  defaultEquipmentBurdenRate: number;
  autoInvoiceOnQuoteAccept: boolean;
  timezone: string;
  dateFormat: string;
}

const INITIAL_ORG_SETTINGS: OrgSettingsSnapshot = {
  workspaceName: 'Anchor Pro',
  tenantLogoUrl: '',
  address: '',
  contactEmail: '',
  contactPhone: '',
  currency: 'ZMW',
  defaultTaxRate: 16,
  defaultPaymentTermsDays: 30,
  paymentTermsLabel: 'Net 30',
  bankTransferInstructions: '',
  defaultQuoteValidityDays: 30,
  defaultLaborBillingRate: 400,
  defaultPartsMarkupPercent: 20,
  defaultLaborMarkupPercent: 10,
  defaultEquipmentBurdenRate: 150,
  autoInvoiceOnQuoteAccept: false,
  timezone: 'Africa/Lusaka',
  dateFormat: 'DD/MM/YYYY',
};

interface DictionaryContextType extends OrgSettingsSnapshot {
  dict: Record<string, string>;
  t: (key: string, fallback?: string) => string;
  refreshDictionary: () => Promise<void>;
  formatMoney: (amount: number | undefined | null, decimals?: number) => string;
  settingsLoaded: boolean;
}

const DictionaryContext = createContext<DictionaryContextType>({
  ...INITIAL_ORG_SETTINGS,
  dict: {},
  t: (key, fallback) => fallback || key,
  refreshDictionary: async () => {},
  formatMoney: (amount, decimals = 2) =>
    `${INITIAL_ORG_SETTINGS.currency} ${(amount ?? 0).toLocaleString(undefined, { minimumFractionDigits: decimals, maximumFractionDigits: decimals })}`,
  settingsLoaded: false,
});

export const DictionaryProvider = ({ children }: { children: React.ReactNode }) => {
  const { user } = useAuth();
  const [dict, setDict] = useState<Record<string, string>>({});
  const [orgSettings, setOrgSettings] = useState<OrgSettingsSnapshot>(INITIAL_ORG_SETTINGS);
  const [settingsLoaded, setSettingsLoaded] = useState(false);

  const refreshDictionary = useCallback(async () => {
    if (!user) {
      setDict({});
      setOrgSettings(INITIAL_ORG_SETTINGS);
      setSettingsLoaded(false);
      return;
    }

    try {
      const [allSettings, profile] = await Promise.all([
        settingsApi.getAll().catch(() => []),
        settingsApi.getOrgProfile().catch(() => null),
      ]);

      const newDict: Record<string, string> = {};
      if (Array.isArray(allSettings)) {
        allSettings.forEach((setting: any) => {
          if (setting.key?.startsWith('Dict.')) {
            newDict[setting.key.replace('Dict.', '')] = setting.value;
          }
        });
      }

      setDict(newDict);
      if (profile) {
        setOrgSettings({
          workspaceName: profile.name || 'Anchor Pro',
          tenantLogoUrl: profile.logoUrl || '',
          address: profile.address || '',
          contactEmail: profile.contactEmail || '',
          contactPhone: profile.contactPhone || '',
          currency: profile.currency || 'ZMW',
          defaultTaxRate: typeof profile.defaultTaxRate === 'number' ? profile.defaultTaxRate : 16,
          defaultPaymentTermsDays: typeof profile.defaultPaymentTermsDays === 'number' ? profile.defaultPaymentTermsDays : 30,
          paymentTermsLabel: profile.paymentTermsLabel || `Net ${profile.defaultPaymentTermsDays || 30}`,
          bankTransferInstructions: profile.bankTransferInstructions || '',
          defaultQuoteValidityDays: typeof profile.defaultQuoteValidityDays === 'number' ? profile.defaultQuoteValidityDays : 30,
          defaultLaborBillingRate: typeof profile.defaultLaborBillingRate === 'number' ? profile.defaultLaborBillingRate : 400,
          defaultPartsMarkupPercent: typeof profile.defaultPartsMarkupPercent === 'number' ? profile.defaultPartsMarkupPercent : 20,
          defaultLaborMarkupPercent: typeof profile.defaultLaborMarkupPercent === 'number' ? profile.defaultLaborMarkupPercent : 10,
          defaultEquipmentBurdenRate: typeof profile.defaultEquipmentBurdenRate === 'number' ? profile.defaultEquipmentBurdenRate : 150,
          autoInvoiceOnQuoteAccept: Boolean(profile.autoInvoiceOnQuoteAccept),
          timezone: profile.timezone || 'Africa/Lusaka',
          dateFormat: profile.dateFormat || 'DD/MM/YYYY',
        });
      }
      setSettingsLoaded(true);
    } catch (e) {
      console.error('Failed to load organisation settings', e);
    }
  }, [user]);

  useEffect(() => {
    refreshDictionary();
  }, [refreshDictionary]);

  const t = useCallback((key: string, fallback?: string): string => {
    return dict[key] || fallback || key;
  }, [dict]);

  const formatMoney = useCallback((amount: number | undefined | null, decimals = 2): string => {
    const val = amount ?? 0;
    return `${orgSettings.currency} ${val.toLocaleString(undefined, {
      minimumFractionDigits: decimals,
      maximumFractionDigits: decimals,
    })}`;
  }, [orgSettings.currency]);

  return (
    <DictionaryContext.Provider value={{ ...orgSettings, dict, t, refreshDictionary, formatMoney, settingsLoaded }}>
      {children}
    </DictionaryContext.Provider>
  );
};

export const useDictionary = () => useContext(DictionaryContext);
