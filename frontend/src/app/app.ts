import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { HealthService } from './core/health.service';
import { AuthService } from './core/auth.service';
import { ConfirmDialog } from './core/confirm-dialog/confirm-dialog';

type ConnectionState = 'checking' | 'connected' | 'error';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ConfirmDialog],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App implements OnInit {
  private readonly healthService = inject(HealthService);

  // La plantilla lo usa para mostrar el email y "Cerrar sesión"
  protected readonly auth = inject(AuthService);

  protected readonly state = signal<ConnectionState>('checking');

  ngOnInit(): void {
    this.healthService.check().subscribe({
      next: () => this.state.set('connected'),
      error: () => this.state.set('error'),
    });
  }
}