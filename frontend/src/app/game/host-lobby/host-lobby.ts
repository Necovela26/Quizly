import { Component, OnDestroy, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { GameHubService, hubErrorMessage } from '../game-hub.service';
import { GameCreated } from '../game.models';

@Component({
  selector: 'app-host-lobby',
  imports: [RouterLink],
  templateUrl: './host-lobby.html',
  styleUrl: './host-lobby.scss',
})
export class HostLobby implements OnInit, OnDestroy {
  private readonly gameHub = inject(GameHubService);

  // Llega de la URL /host/:quizId
  readonly quizId = input.required<string>();

  protected readonly game = signal<GameCreated | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly players = this.gameHub.players;
  protected readonly joinUrl = `${location.origin}/play`;

  async ngOnInit(): Promise<void> {
    try {
      this.game.set(await this.gameHub.createGame(this.quizId()));
    } catch (error) {
      this.error.set(hubErrorMessage(error));
    }
  }

  ngOnDestroy(): void {
    // Al salir de la pantalla, el servidor cierra la partida y avisa a los jugadores
    this.gameHub.disconnect();
  }
}