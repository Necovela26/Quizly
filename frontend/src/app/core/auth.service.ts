import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../environments/environment';

// Lo que devuelve /api/auth/login y /api/auth/refresh
interface LoginResponse {
  tokenType: string;
  accessToken: string;
  expiresIn: number;   // segundos
  refreshToken: string;
}

interface Session {
  email: string;
  accessToken: string;
  refreshToken: string;
  expiresAt: number;   // milisegundos (como Date.now())
}

const STORAGE_KEY = 'quizly.session';
const REFRESH_MARGIN_MS = 60_000; // renovamos el token 1 minuto antes de que caduque

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly baseUrl = `${environment.apiUrl}/api/auth`;

  private readonly session = signal<Session | null>(this.loadSession());
  private refreshing: Promise<string | null> | null = null;

  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly email = computed(() => this.session()?.email ?? null);

  async login(email: string, password: string): Promise<void> {
    const response = await firstValueFrom(
      this.http.post<LoginResponse>(`${this.baseUrl}/login`, { email, password }));
    this.saveSession(email, response);
  }

  async register(email: string, password: string): Promise<void> {
    await firstValueFrom(this.http.post(`${this.baseUrl}/register`, { email, password }));
    await this.login(email, password); // tras registrarse, entra directamente
  }

  logout(): void {
    this.clearSession();
    this.router.navigate(['/login']);
  }

  // Devuelve un token válido, renovándolo si está a punto de caducar
  async getValidAccessToken(): Promise<string | null> {
    const session = this.session();
    if (!session) {
      return null;
    }

    if (Date.now() < session.expiresAt - REFRESH_MARGIN_MS) {
      return session.accessToken;
    }

    // Si ya hay una renovación en marcha (varias peticiones a la vez), esperamos a esa
    this.refreshing ??= this.refresh(session).finally(() => (this.refreshing = null));
    return this.refreshing;
  }

  private async refresh(session: Session): Promise<string | null> {
    try {
      const response = await firstValueFrom(
        this.http.post<LoginResponse>(`${this.baseUrl}/refresh`, { refreshToken: session.refreshToken }));
      this.saveSession(session.email, response);
      return response.accessToken;
    } catch {
      // El refresh token también ha caducado o no es válido: sesión terminada
      this.clearSession();
      return null;
    }
  }

  private saveSession(email: string, response: LoginResponse): void {
    const session: Session = {
      email,
      accessToken: response.accessToken,
      refreshToken: response.refreshToken,
      expiresAt: Date.now() + response.expiresIn * 1000,
    };

    this.session.set(session);
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  }

  private clearSession(): void {
    this.session.set(null);
    localStorage.removeItem(STORAGE_KEY);
  }

  private loadSession(): Session | null {
    try {
      const json = localStorage.getItem(STORAGE_KEY);
      return json ? (JSON.parse(json) as Session) : null;
    } catch {
      return null;
    }
  }
}