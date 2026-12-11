import { Component, OnDestroy, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { GameCreated } from '../game.models';
import { Podium } from '../podium/podium';
import { toDataURL } from 'qrcode';
import { Router } from '@angular/router';
import { ConfirmService } from '../../core/confirm.service';

const STORAGE_KEY = 'quizly.hostGame';

interface SavedHostGame {
  quizId: string;
  code: string;
  hostToken: string;
}

@Component({
  selector: 'app-host-lobby',
  imports: [RouterLink, Podium],
  templateUrl: './host-lobby.html',
  styleUrl: './host-lobby.scss',
})
export class HostLobby implements OnInit, OnDestroy {
  private readonly gameHub = inject(GameHubService);
  private readonly router = inject(Router);
  private readonly confirmService = inject(ConfirmService);
  readonly quizId = input.required<string>();

  protected readonly game = signal<GameCreated | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly players = this.gameHub.players;
  protected readonly joinUrl = `${location.host}/play`;
  protected readonly qrCode = signal<string | null>(null);

  // ===== Nuevo: estado de la partida =====
  protected readonly phase = this.gameHub.phase;
  protected readonly question = this.gameHub.question;
  protected readonly secondsLeft = this.gameHub.secondsLeft;
  protected readonly answerCount = this.gameHub.answerCount;
  protected readonly results = this.gameHub.results;
  protected readonly finalRanking = this.gameHub.finalRanking;
  protected readonly actionError = signal<string | null>(null);
  protected readonly letters = ['A', 'B', 'C', 'D'];

  async ngOnInit(): Promise<void> {
    try {
      const game = await this.startOrResumeGame();
      this.game.set(game);

      // QR con el enlace directo a la partida (código ya incluido)
      const link = `${location.origin}/play?code=${game.code}`;
      this.qrCode.set(await toDataURL(link, { width: 240, margin: 1 }));
    } catch (error) {
      this.error.set(hubErrorMessage(error));
    }
  }

  ngOnDestroy(): void {
    this.clearSavedGame();
    this.gameHub.closeGame().finally(() => this.gameHub.disconnect());
  }

  // ===== Nuevo: acciones del host =====

  protected startGame(): Promise<void> {
    return this.runAction(() => this.gameHub.startGame());
  }

  protected nextQuestion(): Promise<void> {
    return this.runAction(() => this.gameHub.nextQuestion());
  }

  protected async closeGame(): Promise<void> {
    if (this.players().length > 0) {
      const confirmed = await this.confirmService.confirm({
        title: '¿Cerrar la partida?',
        message: 'Los jugadores que están esperando verán que la partida se ha cerrado.',
        confirmText: 'Cerrar partida',
        danger: true,
      });

      if (!confirmed) {
        return;
      }
    }

    // Al salir de la pantalla, ngOnDestroy cierra la partida en el servidor
    await this.router.navigate(['/quizzes']);
  }

  // Ancho de cada barra de resultados, en proporción a los votos
  protected barWidth(count: number): string {
    const total = this.results()?.optionCounts.reduce((sum, n) => sum + n, 0) ?? 0;
    return total === 0 ? '0%' : `${(count / total) * 100}%`;
  }

  private async runAction(action: () => Promise<void>): Promise<void> {
    this.actionError.set(null);
    try {
      await action();
    } catch (error) {
      this.actionError.set(hubErrorMessage(error));
    }
  }



  private async startOrResumeGame(): Promise<GameCreated> {
    const saved = this.loadSavedGame();

    if (saved && saved.quizId === this.quizId()) {
      try {
        return await this.gameHub.reconnectHost(saved.code, saved.hostToken);
      } catch {
        this.clearSavedGame();
      }
    }

    const game = await this.gameHub.createGame(this.quizId());
    this.saveGame(game);
    return game;
  }

  private saveGame(game: GameCreated): void {
    const saved: SavedHostGame = { quizId: this.quizId(), code: game.code, hostToken: game.hostToken };
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(saved));
  }

  private loadSavedGame(): SavedHostGame | null {
    try {
      const json = sessionStorage.getItem(STORAGE_KEY);
      return json ? (JSON.parse(json) as SavedHostGame) : null;
    } catch {
      return null;
    }
  }

  private clearSavedGame(): void {
    sessionStorage.removeItem(STORAGE_KEY);
  }
}