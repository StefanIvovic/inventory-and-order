import { HttpErrorResponse } from '@angular/common/http';

export interface Problem {
  status: number;
  code: string | undefined;
}

export function problemOf(error: unknown): Problem | undefined {
  if (!(error instanceof HttpErrorResponse)) {
    return undefined;
  }

  const body: unknown = error.error;
  const record = typeof body === 'object' && body !== null ? (body as Record<string, unknown>) : {};
  const code = typeof record['code'] === 'string' ? record['code'] : typeof record['type'] === 'string' ? record['type'] : undefined;
  return { status: error.status, code };
}
