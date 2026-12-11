import { Component, OnDestroy, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { JoinGameResult } from '../game.models';
import { Podium } from '../podium/podium';
import { ConfirmService } from '../../core/confirm.service';

const STORAGE_KEY = 'quizly.playerGame';

interface SavedPlayerGame {
  code: string;
  playerToken: string;
}

@Component({
  selector: 'app-join-game',
  imports: [ReactiveFormsModule, Podium],
  templateUrl: './join-game.html',
  styleUrl: './join-game.scss',
})
export class JoinGame implements OnInit, OnDestroy {
  private readonly gameHub = inject(GameHubService);
  private readonly confirmService = inject(ConfirmService);
  private readonly fb = inject(FormBuilder).nonNullable;
  // Llega del enlace /play?code=482915
  readonly code = input<string>();

  protected readonly joined = signal<JoinGameResult | null>(null);
  protected readonly joining = signal(false);
  protected readonly resuming = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly players = this.gameHub.players;

  // ===== Estado de la partida =====
  protected readonly phase = this.gameHub.phase;
  protected readonly question = this.gameHub.question;
  protected readonly secondsLeft = this.gameHub.secondsLeft;
  protected readonly myResult = this.gameHub.myResult;
  protected readonly finalRanking = this.gameHub.finalRanking;
  protected readonly answerError = signal<string | null>(null);
  protected readonly letters = ['A', 'B', 'C', 'D'];

  protected readonly closedMessage = computed(() =>
    this.phase() === 'finished' ? null : this.gameHub.closedReason(),
  );

  // Opción elegida en la pregunta ACTUAL (null si aún no ha respondido)
  protected readonly selectedOption = computed(() => {
    const answer = this.gameHub.myAnswer();
    return answer !== null && answer.questionNumber === this.question()?.number
      ? answer.optionIndex
      : null;
  });

  protected readonly myPosition = computed(() => {
    const nickname = this.joined()?.nickname;
    return this.finalRanking().findIndex(entry => entry.nickname === nickname) + 1;
  });

  protected readonly form = this.fb.group({
    code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
    nickname: ['', [Validators.required, Validators.maxLength(20)]],
  });

  async ngOnInit(): Promise<void> {
    // Si viene un código válido en el enlace, lo dejamos escrito
    const codeFromLink = this.code()?.trim();
    if (codeFromLink && /^\d{6}$/.test(codeFromLink)) {
      this.form.controls.code.setValue(codeFromLink);
    }

    // Si este móvil ya estaba en una partida (por ejemplo, ha recargado), intentamos volver
    const saved = this.loadSavedGame();
    if (!saved) {
      return;
    }

    this.resuming.set(true);
    try {
      this.joined.set(await this.gameHub.reconnectPlayer(saved.code, saved.playerToken));
    } catch {
      this.clearSavedGame();
    } finally {
      this.resuming.set(false);
    }
  }

  protected async join(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.joining.set(true);
    this.error.set(null);

    const { code, nickname } = this.form.getRawValue();

    try {
      const result = await this.gameHub.joinGame(code.trim(), nickname.trim());
      this.joined.set(result);
      this.saveGame(result);
    } catch (error) {
      this.error.set(hubErrorMessage(error));
    } finally {
      this.joining.set(false);
    }
  }

  protected async answer(optionIndex: number): Promise<void> {
    if (!this.question() || this.selectedOption() !== null) {
      return;
    }

    this.answerError.set(null);

    try {
      await this.gameHub.submitAnswer(optionIndex);
    } catch (error) {
      this.answerError.set(hubErrorMessage(error));
    }
  }

  // El botón "Salir de la partida" pide confirmación antes
  protected async confirmLeave(): Promise<void> {
    const inLobby = this.phase() === 'lobby';

    const confirmed = await this.confirmService.confirm({
      title: '¿Salir de la partida?',
      message: inLobby
        ? 'Saldrás de la sala de espera.'
        : 'Conservarás tus puntos en la clasificación, pero no podrás seguir respondiendo.',
      confirmText: 'Salir',
      danger: true,
    });

    if (confirmed) {
      await this.leave();
    }
  }

  protected async leave(): Promise<void> {
    this.clearSavedGame();
    await this.gameHub.leaveGame();
    await this.gameHub.disconnect();
    this.joined.set(null);
    this.form.controls.code.reset();
  }

  ngOnDestroy(): void {
    this.clearSavedGame();
    this.gameHub.leaveGame().finally(() => this.gameHub.disconnect());
  }

  // ===== sessionStorage =====

  private saveGame(result: JoinGameResult): void {
    const saved: SavedPlayerGame = { code: result.code, playerToken: result.playerToken };
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(saved));
  }

  private loadSavedGame(): SavedPlayerGame | null {
    try {
      const json = sessionStorage.getItem(STORAGE_KEY);
      return json ? (JSON.parse(json) as SavedPlayerGame) : null;
    } catch {
      return null;
    }
  }

  private clearSavedGame(): void {
    sessionStorage.removeItem(STORAGE_KEY);
  }
}