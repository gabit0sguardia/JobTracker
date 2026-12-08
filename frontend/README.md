# Frontend — JobTracker AI

SPA en React 18 + TypeScript + Vite + Tailwind CSS, PWA instalable, completamente en español.

## Stack

- **Datos**: TanStack Query (cache, reintentos controlados, sin solicitudes duplicadas) + Zustand (sesión y preferencias persistidas)
- **Rutas**: React Router con lazy loading por página (code splitting)
- **Validación**: Zod en formularios (login, carga manual)
- **Gráficos**: Recharts · **Íconos**: Lucide
- **Pruebas**: Vitest + React Testing Library (8 pruebas) · **E2E**: Playwright (`playwright.config.ts`, escenarios de `../docs/` — requieren backend desplegado y credenciales vía `E2E_USER`/`E2E_PASSWORD`)
- **Tema**: claro/oscuro con variables CSS; responsive (móvil, tablet, escritorio)

## Páginas

Dashboard · Ofertas (tabla/tarjetas/lista compacta + filtros combinables + paginación server-side + columnas visibles) · Detalle de oferta (con edición) · Carga manual · Mis postulaciones (con notas e historial) · Kanban (drag & drop con rollback ante errores) · Favoritos · Entrevistas · Calendario (recordatorios + export ICS) · Agentes externos (API Keys + configuración de integración con ejemplos copiables) · Historial de búsquedas · Importación JSON/CSV (vista previa + confirmación) · Estadísticas · Archivadas · Configuración.

## Desarrollo

```bash
cp .env.example .env        # VITE_API_BASE_URL apuntando al backend
npm install
npm run dev                 # http://localhost:5173
npm test                    # Vitest
npm run build               # tsc -b && vite build → dist/
```

## Variables

| Variable | Descripción |
| --- | --- |
| `VITE_API_BASE_URL` | URL pública del backend (ej.: `https://TU-BACKEND.runasp.net`). Sin secretos por diseño. |

## PWA

- `public/manifest.webmanifest` (nombre, íconos, `standalone`, colores).
- `public/sw.js`: cachea **solo** el shell estático; nunca la API ni datos privados; pantalla informativa sin conexión (sin simular operaciones exitosas).
- `public/_redirects`: enrutamiento SPA para Cloudflare Pages (`/* /index.html 200`).
- Instalación: Chrome/Android → menú → *Instalar aplicación*.

## Deploy (Cloudflare Pages)

Root directory `frontend` · build `npm ci && npm run build` · output `dist` · variable `VITE_API_BASE_URL`. Ver `../docs/DEPLOYMENT.md`.
