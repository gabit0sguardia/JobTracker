# USER-GUIDE — Guía de usuario

Interfaz completamente en español, responsive (computadoras, notebooks, tablets y teléfonos Android) e instalable como PWA.

## 1. Iniciar sesión

Abrí la aplicación e ingresá tu correo y contraseña. El registro público está deshabilitado: el usuario inicial lo crea el administrador mediante la configuración del servidor (ver `docs/DEPLOYMENT.md`). Si olvidás la contraseña, otro administrador puede restablecerla desde la base o se vuelve a definir `Admin__InitialPassword`.

## 2. Dashboard

La pantalla principal muestra indicadores calculados con datos reales: total de ofertas, nuevas de hoy/24 h/7 días, pendientes de revisión, favoritas, postulaciones, entrevistas pendientes, procesos activos, ofertas recibidas, agentes activos y la última búsqueda recibida. Debajo: gráficos de ofertas por día, por tecnología y por portal, más la actividad reciente. Con la base vacía se muestran ceros y estados vacíos, nunca datos ficticios.

## 3. Ofertas laborales

- **Vistas**: tabla, tarjetas o lista compacta (selector arriba a la derecha).
- **Columnas configurables**: botón "Columnas visibles".
- **Filtros combinables**: texto libre, empresa, tecnología, seniority, modalidad, contratación, portal, verificación, compatibilidad, salario; orden por fecha, compatibilidad, salario, empresa, puesto o actualización. La paginación es server-side.
- **Acciones por oferta**: ver detalle, ver publicación original, **Ir a postularme** (abre el enlace real en una pestaña nueva; *no* cambia el estado), favorito, crear seguimiento, archivar/restaurar y eliminar.
- **Nuevas oportunidades** filtra las ofertas sin seguimiento; **Favoritos** y **Archivadas** tienen sus propias entradas de menú.

## 4. Detalle de una oferta

Muestra descripción, requisitos, responsabilidades y beneficios, tecnologías, etiquetas, datos de ubicación/salario/contratación, fechas (publicación, descubrimiento, última verificación), compatibilidad informada y la explicación del agente (si existe), portal y URLs, reclutador, **agentes y fuentes que encontraron la oferta**, y el seguimiento con su historial. Cuando un dato no está disponible se muestra explícitamente. El botón **Editar** abre el formulario completo (marca la oferta como editada manualmente y la protege de sobreescrituras por agentes).

## 5. Tablero Kanban

Columnas de Nueva a Contratado/Rechazadas/Descartadas. Arrastrá y soltá tarjetas para cambiar estados: los cambios se persisten por la API y se registran en el historial. Si falla la actualización, la tarjeta vuelve a su columna original y se muestra un mensaje de error.

## 6. Mis postulaciones

Listado de oportunidades con seguimiento. Cambio de estado inline (con registro en el historial), filtro "Sin respuesta (10+ días)" para detectar procesos estancados (no cambia estados automáticamente), y un modal de detalle con fechas (postulación, contacto, entrevista, próximo seguimiento), pretensión salarial, observaciones, motivo de rechazo, **historial cronológico** y **notas personales**. Una oferta encontrada no es una postulación: el estado "Postulada" lo confirmás vos.

## 7. Calendario

Vista mensual con entrevistas (extraídas de las postulaciones) y recordatorios. Creá recordatorios (título, descripción, fecha, asociados a una postulación), completalos con un clic y eliminálos. Botón **Exportar ICS** descarga los eventos para Google Calendar/Outlook sin depender de servicios externos.

## 8. Agentes externos

Creá un agente por cada aplicación/IA/servicio que enviará ofertas (nombre y proveedor libres). Por agente: métricas (ejecuciones, tasa de éxito, ofertas nuevas, duplicados, errores), gestión de **API Keys** (crear — la clave se muestra una sola vez —, revocar, renovar) y **configuración de integración** lista para copiar: URL del endpoint masivo e individual, headers, ejemplos cURL/Python/JavaScript/C#, y enlace a Swagger. No hay proveedores predefinidos: todos se crean desde cero.

## 9. Historial de búsquedas

Tabla de ejecuciones informadas por los agentes: fecha/hora, agente, estado (completada, parcialmente completada, fallida…), duración, portales consultados y contadores (encontradas/recibidas/nuevas/actualizadas/duplicados/rechazadas) con detalle de errores. Filtros por agente y estado. Una búsqueda sin información no se considera exitosa.

## 10. Importar datos

- **JSON**: pegá el contenido o subí un archivo (también acepta el formato de lote `{"offers":[…]}`). Validá con "Ver vista previa": se muestran registros válidos/inválidos y duplicados confirmados/posibles antes de confirmar la importación.
- **CSV**: subí el archivo, asociá las columnas (mapeo automático inicial), previsualizá y confirmá.
- El **historial de importaciones** registra origen, formato, archivo y resultados.

## 11. Estadísticas

Embudo de selección, evolución de postulaciones (90 días), distribución por estado, seniority, agentes y empresas (top 15), con Recharts y datos reales.

## 12. Configuración

Perfil (nombre, apellido, zona horaria), cambio de contraseña (mínimo 10 caracteres con mayúscula, minúscula y número), tema claro/oscuro, tamaño de página, ordenamiento predeterminado y días para el aviso de postulaciones sin respuesta. Las preferencias se persisten en el servidor y se aplican localmente.

## 13. PWA (instalación en Android)

Abrí el sitio en Chrome → menú ⋮ → **Instalar aplicación**. El ícono se agrega al inicio y la app abre en pantalla completa. Sin conexión se muestra una pantalla informativa; la app no simula operaciones exitosas sin conectividad.

## Atajos y detalles de UX

- Enter en el buscador aplica el filtro; los filtros se reflejan en la URL (compartibles).
- Notificaciones toast para éxito/error; confirmaciones para acciones destructivas; skeletons durante las cargas; validaciones inline en formularios.
- Los botones deshabilitados indican datos faltantes; nunca hay operaciones silenciosas.
