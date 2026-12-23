'use client';

import React, { createContext, useContext, useState, useEffect } from 'react';
import { settingsApi } from './api';
import { useAuth } from './AuthContext';

interface DictionaryContextType {
  dict: Record<string, string>;
  t: (key: string, fallback?: string) => string;
  refreshDictionary: () => Promise<void>;
  workspaceName: string;
  currency: string;
  formatMoney: (amount: number | undefined | null) => string;
}

const DictionaryContext = createContext<DictionaryContextType>({
  dict: {},
  t: (key, fallback) => fallback || key,
  refreshDictionary: async () => {},
  workspaceName: 'Anchor Pro',
  currency: 'ZMW',
  formatMoney: (amount) => `ZMW ${(amount ?? 0).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`,
});

export const DictionaryProvider = ({ children }: { children: React.ReactNode }) => {
  const { user } = useAuth();
  const [dict, setDict] = useState<Record<string, string>>({});
  const [workspaceName, setWorkspaceName] = useState<string>('Anchor Pro');
  const [currency, setCurrency] = useState<string>('ZMW');

  const refreshDictionary = async () => {
    if (!user) {
      setDict({});
      setWorkspaceName('Anchor Pro');
      setCurrency('ZMW');
      return;
    }

    try {
      const allSettings = await settingsApi.getAll();
      const newDict: Record<string, string> = {};
      let name = 'Anchor Pro';
      let curr = 'ZMW';

      allSettings.forEach((setting: any) => {
        if (setting.key.startsWith('Dict.')) {
          const termKey = setting.key.replace('Dict.', '');
          newDict[termKey] = setting.value;
        } else if (setting.key === 'Org.Name' && setting.value) {
          name = setting.value;
        } else if (setting.key === 'Org.Currency' && setting.value) {
          curr = setting.value;
        }
      });

      setDict(newDict);
      setWorkspaceName(name);
      setCurrency(curr);
    } catch (e) {
      console.error("Failed to load dictionary settings", e);
    }
  };

  // eslint-disable-next-line react-hooks/set-state-in-effect
  useEffect(() => {
    refreshDictionary();
  }, [user]); // eslint-disable-line react-hooks/exhaustive-deps

  // Translation function
  const t = (key: string, fallback?: string): string => {
    return dict[key] || fallback || key;
  };

  const formatMoney = (amount: number | undefined | null): string => {
    if (amount === null || amount === undefined) return `${currency} 0.00`;
    return `${currency} ${amount.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`;
  };

  return (
    <DictionaryContext.Provider value={{ dict, t, refreshDictionary, workspaceName, currency, formatMoney }}>
      {children}
    </DictionaryContext.Provider>
  );
};

export const useDictionary = () => useContext(DictionaryContext);
