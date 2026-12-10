import { inject, Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { environment } from '../../environments/environment';
import { AnswerCount, GameCreated, GameEnded, GamePhase, GameQuestion, GameState,
  JoinGameResult, MyAnswer, Player, PlayerResult, QuestionResults, RankingEntry,
} from './game.models';
import { AuthService } from '../core/auth.service';

@Injectable({ providedIn: 'root' })
export class GameHubService {
  private connection?: HubConnection;
  private readonly auth = inject(AuthService);

  // Estado que llega del servidor en tiempo real
  readonly players = signal<Player[]>([]);
  readonly closedReason = signal<string | null>(null);

  // Partida en curso
  readonly phase = signal<GamePhase>('lobby');
  readonly question = signal<GameQuestion | null>(null);
  readonly secondsLeft = signal(0);
  readonly answerCount = signal<AnswerCount | null>(null);
  readonly results = signal<QuestionResults | null>(null);
  readonly myResult = signal<PlayerResult | null>(null);
  readonly finalRanking = signal<RankingEntry[]>([]);
    readonly myAnswer = signal<MyAnswer | null>(null);

  private countdownId?: ReturnType<typeof setInterval>;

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

  async reconnectPlayer(code: string, playerToken: string): Promise<JoinGameResult> {
    const connection = await this.connect();
    this.resetState();
    return connection.invoke<JoinGameResult>('ReconnectPlayer', code, playerToken);
  }

  async closeGame(): Promise<void> {
      if (this.connection?.state === HubConnectionState.Connected) {
          await this.connection.invoke('CloseGame');
      }
  }

  async leaveGame(): Promise<void> {
    if (this.connection?.state === HubConnectionState.Connected) {
      await this.connection.invoke('LeaveGame');
    }
  }

  async startGame(): Promise<void> {
    await this.requireConnection().invoke('StartGame');
  }

  async nextQuestion(): Promise<void> {
    await this.requireConnection().invoke('NextQuestion');
  }

  async submitAnswer(optionIndex: number): Promise<void> {
    const question = this.question();
    if (question) {
      this.myAnswer.set({ questionNumber: question.number, optionIndex });
    }
    await this.requireConnection().invoke('SubmitAnswer', optionIndex);
  }

  async disconnect(): Promise<void> {
    this.stopCountdown();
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
      .withUrl(`${environment.apiUrl}/hubs/game`, {
        // El creador se identifica; los jugadores no tienen token y entran igual
        accessTokenFactory: async () => (await this.auth.getValidAccessToken()) ?? '',
      })
      .configureLogging(LogLevel.Warning)
      .build();

    // Eventos del hub (servidor → navegador)
    connection.on('PlayersChanged', (players: Player[]) => this.players.set(players));
    connection.on('GameClosed', (reason: string) => this.closedReason.set(reason));
    connection.on('QuestionStarted', (question: GameQuestion) => this.onQuestionStarted(question));
    connection.on('AnswerCountChanged', (count: AnswerCount) => this.answerCount.set(count));
    connection.on('GameState', (state: GameState) => this.applyState(state));
    connection.on('QuestionEnded', (results: QuestionResults) => {
      this.stopCountdown();
      this.results.set(results);
      this.phase.set('results');
    });
    connection.on('YourResult', (result: PlayerResult) => this.myResult.set(result));
    connection.on('GameEnded', (ended: GameEnded) => {
      this.finalRanking.set(ended.ranking);
      this.phase.set('finished');
    });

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
    this.stopCountdown();
    this.players.set([]);
    this.closedReason.set(null);
    this.phase.set('lobby');
    this.question.set(null);
    this.secondsLeft.set(0);
    this.answerCount.set(null);
    this.results.set(null);
    this.myResult.set(null);
    this.finalRanking.set([]);
    this.myAnswer.set(null);
  }

    private onQuestionStarted(question: GameQuestion): void {
    this.question.set(question);
    this.results.set(null);
    this.myResult.set(null);
    this.answerCount.set({ answered: 0, total: this.players().length });
    this.phase.set('question');
    this.startCountdown(question.timeLimitSeconds);
  }

    // Rellena todo el estado de golpe (al reconectarse)
  private applyState(state: GameState): void {
    this.players.set(state.players);
    this.question.set(state.question);
    this.answerCount.set(state.answerCount);
    this.results.set(state.results);
    this.myResult.set(state.myResult);
    this.finalRanking.set(state.finalRanking);
    this.myAnswer.set(
      state.question && state.myAnswer !== null
        ? { questionNumber: state.question.number, optionIndex: state.myAnswer }
        : null,
    );
    this.phase.set(state.phase);

    if (state.phase === 'question') {
      this.startCountdown(state.secondsLeft);
    } else {
      this.stopCountdown();
    }
  }

  private startCountdown(seconds: number): void {
    this.stopCountdown();

    const endsAt = Date.now() + seconds * 1000;
    const tick = () => {
      const msLeft = endsAt - Date.now();
      this.secondsLeft.set(Math.max(0, Math.ceil(msLeft / 1000)));
    };

    tick();
    this.countdownId = setInterval(tick, 250);
  }

  private stopCountdown(): void {
    clearInterval(this.countdownId);
    this.countdownId = undefined;
  }

  private requireConnection(): HubConnection {
    if (!this.connection) {
      throw new Error('No hay conexión con el servidor.');
    }
    return this.connection;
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

