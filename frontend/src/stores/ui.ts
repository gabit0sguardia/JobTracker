import { create } from 'zustand';
import { persist } from 'zustand/middleware';

export interface UiPreferences {
  theme: 'light' | 'dark';
  pageSize: number;
  defaultSort: string;
  visibleColumns: string[];
}

interface UiState extends UiPreferences {
  setTheme: (theme: 'light' | 'dark') => void;
  setPageSize: (n: number) => void;
  setDefaultSort: (s: string) => void;
  setVisibleColumns: (cols: string[]) => void;
}

const defaults: UiPreferences = {
  theme: 'light',
  pageSize: 25,
  defaultSort: 'discovered_desc',
  visibleColumns: ['title', 'company', 'seniority', 'technologies', 'location', 'workMode', 'portal', 'status', 'priority', 'discovered'],
};

export const useUiStore = create<UiState>()(
  persist(
    (set) => ({
      ...defaults,
      setTheme: (theme) => set({ theme }),
      setPageSize: (pageSize) => set({ pageSize }),
      setDefaultSort: (defaultSort) => set({ defaultSort }),
      setVisibleColumns: (visibleColumns) => set({ visibleColumns }),
    }),
    { name: 'jobtracker-ui' }
  )
);

export function applyTheme(theme: 'light' | 'dark') {
  document.documentElement.classList.toggle('dark', theme === 'dark');
}
