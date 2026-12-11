import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { HealthService } from './core/health.service';
import { AuthService } from './core/auth.service';
import { ConfirmDialog } from './core/confirm-dialog/confirm-dialog';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ConfirmDialog],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly health = inject(HealthService);
  protected readonly auth = inject(AuthService);

  // Estado de la API: checking, online, waking u offline
  protected readonly serverStatus = this.health.status;

  constructor() {
    // Comprueba la API al abrir la web y, si está dormida, espera a que despierte
    this.health.waitUntilOnline();
  }
}