import { Component, OnDestroy, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { GameCreated } from '../game.models';

const STORAGE_KEY = 'quizly.hostGame';

interface SavedHostGame {
  quizId: string;
  code: string;
  hostToken: string;
}

@Component({
  selector: 'app-host-lobby',
  imports: [RouterLink],
  templateUrl: './host-lobby.html',
  styleUrl: './host-lobby.scss',
})
export class HostLobby implements OnInit, OnDestroy {
  private readonly gameHub = inject(GameHubService);

  readonly quizId = input.required<string>();

  protected readonly game = signal<GameCreated | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly players = this.gameHub.players;
  protected readonly joinUrl = `${location.origin}/play`;

  async ngOnInit(): Promise<void> {
    try {
      this.game.set(await this.startOrResumeGame());
    } catch (error) {
      this.error.set(hubErrorMessage(error));
    }
  }

  ngOnDestroy(): void {
    // Salir de la pantalla dentro de la app = cerrar la partida a propósito.
    // (Al recargar la página, Angular NO ejecuta ngOnDestroy, así que la partida guardada sigue ahí)
    this.clearSavedGame();
    this.gameHub.closeGame().finally(() => this.gameHub.disconnect());
  }

  private async startOrResumeGame(): Promise<GameCreated> {
    const saved = this.loadSavedGame();

    // Si hay una partida guardada de este mismo quiz, intentamos volver a ella
    if (saved && saved.quizId === this.quizId()) {
      try {
        return await this.gameHub.reconnectHost(saved.code, saved.hostToken);
      } catch {
        // La partida ya no existe (por ejemplo, pasaron más de 30 s): creamos otra
        this.clearSavedGame();
      }
    }

    const game = await this.gameHub.createGame(this.quizId());
    this.saveGame(game);
    return game;
  }

  // ===== sessionStorage =====

  private saveGame(game: GameCreated): void {
    const saved: SavedHostGame = { quizId: this.quizId(), code: game.code, hostToken: game.hostToken };
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(saved));
  }

  private loadSavedGame(): SavedHostGame | null {
    try {
      const json = sessionStorage.getItem(STORAGE_KEY);
      return json ? (JSON.parse(json) as SavedHostGame) : null;
    } catch {
      return null; // si el contenido está corrupto, lo ignoramos
    }
  }

  private clearSavedGame(): void {
    sessionStorage.removeItem(STORAGE_KEY);
  }
}