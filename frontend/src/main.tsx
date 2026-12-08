import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import App from './App';
import { ToastProvider } from '@/components/ui';
import { useAuthStore } from '@/stores/auth';
import { api } from '@/services/api';
import './index.css';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      retry: 1,
      refetchOnWindowFocus: false,
      staleTime: 30_000,
    },
    mutations: { retry: 0 },
  },
});

// Refresh silencioso al arrancar: el access token vive solo en memoria, así que tras una
// recarga se recupera la sesión con el refresh token (cookie HttpOnly o respaldo local).
if (useAuthStore.getState().refreshToken) {
  api('/api/v1/auth/me').catch(() => {
    /* sesión no recuperable: el store ya quedó cerrado por el cliente HTTP */
  });
}

// Service Worker (PWA): solo en producción, sin cachear la API.
if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  window.addEventListener('load', () => {
    navigator.serviceWorker.register('/sw.js').catch(() => {
      /* La app funciona igualmente sin SW. */
    });
  });
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <App />
      </ToastProvider>
    </QueryClientProvider>
  </StrictMode>
);
