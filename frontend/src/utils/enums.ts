// Traducciones al español de los valores estables (inglés) de la API.
import type { ApplicationStatus, Priority, Seniority, WorkMode, EmploymentType, VerificationStatus, SearchExecutionStatus } from '@/types';

export const applicationStatusLabels: Record<ApplicationStatus, string> = {
  new: 'Nueva',
  pendingReview: 'Pendiente de revisión',
  interested: 'Interesado',
  applied: 'Postulada',
  contacted: 'Contactado',
  hrInterview: 'Entrevista RRHH',
  technicalInterview: 'Entrevista técnica',
  technicalAssessment: 'Prueba técnica',
  offerReceived: 'Oferta recibida',
  hired: 'Contratado',
  rejected: 'Rechazada',
  discarded: 'Descartada',
  noResponse: 'Sin respuesta',
  expired: 'Vencida',
  withdrawn: 'Retirada',
};

export const statusColors: Record<ApplicationStatus, string> = {
  new: 'bg-sky-100 text-sky-800 dark:bg-sky-900/40 dark:text-sky-300',
  pendingReview: 'bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300',
  interested: 'bg-violet-100 text-violet-800 dark:bg-violet-900/40 dark:text-violet-300',
  applied: 'bg-indigo-100 text-indigo-800 dark:bg-indigo-900/40 dark:text-indigo-300',
  contacted: 'bg-blue-100 text-blue-800 dark:bg-blue-900/40 dark:text-blue-300',
  hrInterview: 'bg-cyan-100 text-cyan-800 dark:bg-cyan-900/40 dark:text-cyan-300',
  technicalInterview: 'bg-teal-100 text-teal-800 dark:bg-teal-900/40 dark:text-teal-300',
  technicalAssessment: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-900/40 dark:text-emerald-300',
  offerReceived: 'bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300',
  hired: 'bg-lime-100 text-lime-800 dark:bg-lime-900/40 dark:text-lime-300',
  rejected: 'bg-red-100 text-red-800 dark:bg-red-900/40 dark:text-red-300',
  discarded: 'bg-stone-100 text-stone-800 dark:bg-stone-800/60 dark:text-stone-300',
  noResponse: 'bg-orange-100 text-orange-800 dark:bg-orange-900/40 dark:text-orange-300',
  expired: 'bg-neutral-100 text-neutral-800 dark:bg-neutral-800/60 dark:text-neutral-300',
  withdrawn: 'bg-fuchsia-100 text-fuchsia-800 dark:bg-fuchsia-900/40 dark:text-fuchsia-300',
};

export const priorityLabels: Record<Priority, string> = {
  low: 'Baja', medium: 'Media', high: 'Alta', urgent: 'Urgente',
};

export const seniorityLabels: Record<Seniority, string> = {
  trainee: 'Trainee', junior: 'Junior', semiSenior: 'Semi Senior',
  senior: 'Senior', lead: 'Lead', architect: 'Arquitecto', notSpecified: 'No especificado',
};

export const workModeLabels: Record<WorkMode, string> = {
  remote: 'Remoto', hybrid: 'Híbrido', onSite: 'Presencial', notSpecified: 'No especificado',
};

export const employmentTypeLabels: Record<EmploymentType, string> = {
  fullTime: 'Tiempo completo', partTime: 'Medio tiempo', permanent: 'Permanente',
  contractor: 'Contratista', freelance: 'Freelance', internship: 'Pasantía',
  temporary: 'Temporal', notSpecified: 'No especificado',
};

export const verificationLabels: Record<VerificationStatus, string> = {
  verifiedActive: 'Verificada activa', pendingVerification: 'Pendiente de verificación',
  unreachable: 'Inaccesible', expired: 'Vencida', removed: 'Eliminada',
};

export const executionStatusLabels: Record<SearchExecutionStatus, string> = {
  pending: 'Pendiente', running: 'En curso', completed: 'Completada',
  partiallyCompleted: 'Parcialmente completada', failed: 'Fallida',
};

export const kanbanColumns: ApplicationStatus[] = [
  'new', 'pendingReview', 'interested', 'applied', 'contacted', 'hrInterview',
  'technicalInterview', 'technicalAssessment', 'offerReceived', 'hired', 'rejected', 'discarded',
];

export function enumLabel(map: Record<string, string>, value: string | null | undefined): string {
  if (!value) return 'No disponible';
  return map[value] ?? value;
}
