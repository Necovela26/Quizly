import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { HealthService } from './core/health.service';

type ConnectionState = 'checking' | 'connected' | 'error';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App implements OnInit {
  private readonly healthService = inject(HealthService);
  protected readonly state = signal<ConnectionState>('checking');

  ngOnInit(): void {
    this.healthService.check().subscribe({
      next: () => this.state.set('connected'),
      error: () => this.state.set('error'),
    });
  }
}