import { Component, OnDestroy, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { JoinGameResult } from '../game.models';

@Component({
  selector: 'app-join-game',
  imports: [ReactiveFormsModule],
  templateUrl: './join-game.html',
  styleUrl: './join-game.scss',
})
export class JoinGame implements OnDestroy {
  private readonly gameHub = inject(GameHubService);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly joined = signal<JoinGameResult | null>(null);
  protected readonly joining = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly players = this.gameHub.players;
  protected readonly closedReason = this.gameHub.closedReason;

  protected readonly form = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
    nickname: ['', [Validators.required, Validators.maxLength(20)]],
  });

  protected async join(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.joining.set(true);
    this.error.set(null);

    const { code, nickname } = this.form.getRawValue();

    try {
      this.joined.set(await this.gameHub.joinGame(code.trim(), nickname.trim()));
    } catch (error) {
      this.error.set(hubErrorMessage(error));
    } finally {
      this.joining.set(false);
    }
  }

  // Tras cerrarse una partida, vuelve al formulario para unirse a otra
  protected async leave(): Promise<void> {
    await this.gameHub.disconnect();
    this.joined.set(null);
    this.form.controls.code.reset();
  }

  ngOnDestroy(): void {
    this.gameHub.disconnect();
  }
}