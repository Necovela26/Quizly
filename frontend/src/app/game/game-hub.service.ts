import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { GameCreated, JoinGameResult, Player } from './game.models';

@Injectable({ providedIn: 'root' })
export class GameHubService {
  private connection?: HubConnection;

  // Estado que llega del servidor en tiempo real
  readonly players = signal<Player[]>([]);
  readonly closedReason = signal<string | null>(null);

  // ===== Métodos del hub (navegador → servidor) =====

  async createGame(quizId: string): Promise<GameCreated> {
    const connection = await this.connect();
    this.resetState();
    return connection.invoke<GameCreated>('CreateGame', quizId);
  }

  async joinGame(code: string, nickname: string): Promise<JoinGameResult> {
    const connection = await this.connect();
    this.resetState();
    return connection.invoke<JoinGameResult>('JoinGame', code, nickname);
  }

  async reconnectHost(code: string, hostToken: string): Promise<GameCreated> {
    const connection = await this.connect();
    this.resetState();
    return connection.invoke<GameCreated>('ReconnectHost', code, hostToken);
}

async closeGame(): Promise<void> {
    if (this.connection?.state === HubConnectionState.Connected) {
        await this.connection.invoke('CloseGame');
    }
}

  async disconnect(): Promise<void> {
    await this.connection?.stop();
    this.connection = undefined;
  }

  // ===== Conexión =====

  private async connect(): Promise<HubConnection> {
    // Si ya hay una conexión abierta, la reutilizamos
    if (this.connection?.state === HubConnectionState.Connected) {
      return this.connection;
    }

    const connection = new HubConnectionBuilder()
      .withUrl(`${environment.apiUrl}/hubs/game`)
      .configureLogging(LogLevel.Warning)
      .build();

    // Eventos del hub (servidor → navegador)
    connection.on('PlayersChanged', (players: Player[]) => this.players.set(players));
    connection.on('GameClosed', (reason: string) => this.closedReason.set(reason));

    connection.onclose(() => {
      if (!this.closedReason()) {
        this.closedReason.set('Se ha perdido la conexión con el servidor.');
      }
    });

    await connection.start();
    this.connection = connection;
    return connection;
  }

  private resetState(): void {
    this.players.set([]);
    this.closedReason.set(null);
  }
}

// Saca el mensaje de un HubException ("Ese apodo ya está en uso…")
export function hubErrorMessage(error: unknown): string {
  const message = error instanceof Error ? error.message : '';
  const marker = 'HubException: ';
  const index = message.indexOf(marker);

  return index >= 0
    ? message.slice(index + marker.length)
    : 'No se ha podido conectar con el servidor. Inténtalo de nuevo.';
}