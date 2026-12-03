import { Component, OnDestroy, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { JoinGameResult } from '../game.models';
import { Podium } from '../podium/podium';

interface MyAnswer {
  questionNumber: number;
  optionIndex: number;
}

@Component({
  selector: 'app-join-game',
  imports: [ReactiveFormsModule, Podium],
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

  // ===== Estado de la partida =====
  protected readonly phase = this.gameHub.phase;
  protected readonly question = this.gameHub.question;
  protected readonly secondsLeft = this.gameHub.secondsLeft;
  protected readonly myResult = this.gameHub.myResult;
  protected readonly finalRanking = this.gameHub.finalRanking;
  protected readonly answerError = signal<string | null>(null);
  protected readonly letters = ['A', 'B', 'C', 'D'];

  // Si la partida ya ha terminado, no mostramos "partida cerrada": el podio se queda en pantalla
  protected readonly closedMessage = computed(() =>
    this.phase() === 'finished' ? null : this.gameHub.closedReason(),
  );

  // La respuesta que ha dado el jugador, y a qué pregunta
  private readonly myAnswer = signal<MyAnswer | null>(null);

  // Opción elegida en la pregunta ACTUAL (null si aún no ha respondido)
  protected readonly selectedOption = computed(() => {
    const answer = this.myAnswer();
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

  protected async answer(optionIndex: number): Promise<void> {
    const question = this.question();
    if (!question || this.selectedOption() !== null) {
      return; // no hay pregunta o ya ha respondido
    }

    this.myAnswer.set({ questionNumber: question.number, optionIndex });
    this.answerError.set(null);

    try {
      await this.gameHub.submitAnswer(optionIndex);
    } catch (error) {
      this.answerError.set(hubErrorMessage(error));
    }
  }

  protected async leave(): Promise<void> {
    await this.gameHub.disconnect();
    this.joined.set(null);
    this.myAnswer.set(null);
    this.form.controls.code.reset();
  }

  ngOnDestroy(): void {
    this.gameHub.disconnect();
  }
}