import { useState } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import { useMutation } from '@tanstack/react-query';
import { z } from 'zod';
import { api } from '@/services/api';
import { useAuthStore } from '@/stores/auth';
import type { LoginResponse } from '@/types';
import { useToast, Spinner } from '@/components/ui';
import { Lock, Mail } from 'lucide-react';

const schema = z.object({
  email: z.string().email('Ingresá un correo válido'),
  password: z.string().min(1, 'La contraseña es obligatoria'),
});

export default function LoginPage() {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [errors, setErrors] = useState<Record<string, string>>({});
  const login = useAuthStore((s) => s.login);
  const navigate = useNavigate();
  const location = useLocation() as { state?: { from?: string } };
  const toast = useToast();

  const mutation = useMutation({
    mutationFn: (body: { email: string; password: string }) =>
      api<LoginResponse>('/api/v1/auth/login', {
        method: 'POST',
        body,
      }),
    onSuccess: (data) => {
      login(data);
      navigate(location.state?.from ?? '/', { replace: true });
    },
    onError: (err: Error) => toast('error', err.message),
  });

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    const parsed = schema.safeParse({ email, password });
    if (!parsed.success) {
      const fieldErrors: Record<string, string> = {};
      for (const issue of parsed.error.issues) fieldErrors[String(issue.path[0])] = issue.message;
      setErrors(fieldErrors);
      return;
    }
    setErrors({});
    mutation.mutate(parsed.data);
  };

  return (
    <div className="flex min-h-screen items-center justify-center bg-surface-2 px-4">
      <div className="card w-full max-w-md p-8">
        <div className="mb-6 flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-brand-600 text-lg font-bold text-white">JT</div>
          <div>
            <h1 className="text-xl font-semibold">JobTracker AI</h1>
            <p className="text-sm text-ink-soft">Iniciá sesión para gestionar tus oportunidades</p>
          </div>
        </div>
        <form onSubmit={submit} className="space-y-4" noValidate>
          <label className="block">
            <span className="mb-1 block text-sm font-medium">Correo electrónico</span>
            <div className="relative">
              <Mail size={15} className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft" />
              <input
                className="input pl-9"
                type="email"
                autoComplete="email"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                placeholder="tu@correo.com"
                aria-invalid={!!errors.email}
              />
            </div>
            {errors.email && <span className="mt-1 block text-xs text-red-600">{errors.email}</span>}
          </label>
          <label className="block">
            <span className="mb-1 block text-sm font-medium">Contraseña</span>
            <div className="relative">
              <Lock size={15} className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-ink-soft" />
              <input
                className="input pl-9"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="••••••••••"
                aria-invalid={!!errors.password}
              />
            </div>
            {errors.password && <span className="mt-1 block text-xs text-red-600">{errors.password}</span>}
          </label>
          <button className="btn-primary w-full justify-center" disabled={mutation.isPending}>
            {mutation.isPending && <Spinner className="text-white" />} Iniciar sesión
          </button>
          <p className="text-center text-xs text-ink-soft">
            El registro público está deshabilitado. El usuario inicial se crea por configuración del servidor.
          </p>
        </form>
      </div>
    </div>
  );
}
