import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { retry, tap, timeout } from 'rxjs';
import { environment } from '../../environments/environment';

export interface HealthResponse {
  status: string;
  database: string;
}

// checking: primera comprobación · online: responde · waking: reintentando · offline: nos rendimos
export type ServerStatus = 'checking' | 'online' | 'waking' | 'offline';

export const HEALTH_RETRY_DELAY_MS = 5_000;   // espera entre intentos
export const HEALTH_MAX_RETRIES = 23;         // 24 intentos en total: unos 2 minutos
const HEALTH_REQUEST_TIMEOUT_MS = 15_000;     // tiempo máximo de cada intento

@Injectable({ providedIn: 'root' })
export class HealthService {
  private readonly http = inject(HttpClient);

  readonly status = signal<ServerStatus>('checking');

  check() {
    return this.http.get<HealthResponse>(`${environment.apiUrl}/api/health`);
  }

  waitUntilOnline(): void {
    this.check()
      .pipe(
        timeout(HEALTH_REQUEST_TIMEOUT_MS),
        // Cada intento fallido nos deja en "despertando"
        tap({ error: () => this.status.set('waking') }),
        retry({ count: HEALTH_MAX_RETRIES, delay: HEALTH_RETRY_DELAY_MS }),
      )
      .subscribe({
        next: () => this.status.set('online'),
        error: () => this.status.set('offline'),
      });
  }
}