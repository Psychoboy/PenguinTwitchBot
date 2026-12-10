import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { useMutation, useQuery } from '@tanstack/react-query';
import { fetchThemes, updateThemePreference } from '../api/client';
import type { ThemeSummaryDto } from '../api/types';
import {
  applyThemeCssVariables,
  buildMantineTheme,
  ptbCssVariablesResolver,
  syncLocalThemePreference,
} from './themeBridge';

interface PtbThemeContextValue {
  themes: ThemeSummaryDto[];
  activeTheme: ThemeSummaryDto | null;
  activeThemeId: string;
  isDarkMode: boolean;
  isSaving: boolean;
  isPreviewing: boolean;
  setPreviewTheme: (theme: ThemeSummaryDto | null) => void;
  selectTheme: (themeId: string) => void;
  toggleDarkMode: () => void;
}

const PtbThemeContext = createContext<PtbThemeContextValue | null>(null);

export function PtbThemeProvider({ children }: { children: ReactNode }) {
  const initial = typeof window !== 'undefined' ? window.__PTB_INITIAL_THEME__ : undefined;

  const [activeThemeId, setActiveThemeId] = useState<string>(initial?.themeId ?? 'default');
  const [isDarkMode, setIsDarkMode] = useState<boolean>(initial?.isDarkMode ?? true);
  const initialTheme = initial?.theme ?? null;
  const [previewTheme, setPreviewTheme] = useState<ThemeSummaryDto | null>(null);

  const themesQuery = useQuery({
    queryKey: ['themes'],
    queryFn: ({ signal }) => fetchThemes(signal),
    staleTime: 5 * 60 * 1000,
  });

  const themes = useMemo(() => themesQuery.data?.items ?? (initialTheme ? [initialTheme] : []), [
    themesQuery.data?.items,
    initialTheme,
  ]);

  const activeTheme = useMemo(() => {
    const matched = themes.find((t) => t.id.toLowerCase() === activeThemeId.toLowerCase());
    if (matched) return matched;
    if (themes.length > 0) {
      return themes.find((t) => t.isDefault) ?? themes[0];
    }
    return initialTheme;
  }, [themes, activeThemeId, initialTheme]);

  const renderedTheme = previewTheme ?? activeTheme;

  useEffect(() => {
    if (renderedTheme) {
      applyThemeCssVariables(renderedTheme, isDarkMode);
    }
  }, [renderedTheme, isDarkMode]);

  const saveMutation = useMutation({
    mutationFn: updateThemePreference,
    scope: { id: 'theme-preference' },
  });

  const persistPreference = useCallback(
    (nextThemeId: string, nextDarkMode: boolean) => {
      syncLocalThemePreference(nextThemeId, nextDarkMode);
      saveMutation.mutate({ themeId: nextThemeId, isDarkMode: nextDarkMode });
    },
    [saveMutation]
  );

  const selectTheme = useCallback(
    (themeId: string) => {
      setActiveThemeId(themeId);
      persistPreference(themeId, isDarkMode);
    },
    [isDarkMode, persistPreference]
  );

  const toggleDarkMode = useCallback(() => {
    setIsDarkMode((prev) => {
      const next = !prev;
      persistPreference(activeTheme?.id ?? activeThemeId, next);
      return next;
    });
  }, [activeTheme?.id, activeThemeId, persistPreference]);

  const mantineTheme = useMemo(() => buildMantineTheme(renderedTheme, isDarkMode), [renderedTheme, isDarkMode]);

  const contextValue = useMemo<PtbThemeContextValue>(
    () => ({
      themes,
      activeTheme,
      activeThemeId: activeTheme?.id ?? activeThemeId,
      isDarkMode,
      isSaving: saveMutation.isPending,
      isPreviewing: previewTheme !== null,
      setPreviewTheme,
      selectTheme,
      toggleDarkMode,
    }),
    [themes, activeTheme, activeThemeId, isDarkMode, saveMutation.isPending, previewTheme, selectTheme, toggleDarkMode]
  );

  return (
    <PtbThemeContext.Provider value={contextValue}>
      <MantineProvider
        theme={mantineTheme}
        cssVariablesResolver={ptbCssVariablesResolver}
        forceColorScheme={isDarkMode ? 'dark' : 'light'}
      >
        <Notifications position="top-center" />
        {children}
      </MantineProvider>
    </PtbThemeContext.Provider>
  );
}

export function usePtbTheme(): PtbThemeContextValue {
  const ctx = useContext(PtbThemeContext);
  if (!ctx) {
    throw new Error('usePtbTheme must be used within PtbThemeProvider');
  }
  return ctx;
}
