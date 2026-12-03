namespace Quizly.Api.Games;

// ===== Sala de espera =====

public record GameCreatedResponse(string Code, string QuizTitle, Guid HostToken);
public record JoinGameResponse(string Code, string QuizTitle, string Nickname, Guid PlayerToken);

// Lo que ven los demás de un jugador (sin su ConnectionId ni su token)
public record PlayerDto(string Nickname, bool IsConnected);

// ===== Juego =====

// La pregunta que ven todos (¡sin la respuesta correcta!)
public record QuestionDto(int Number, int Total, string Text, IReadOnlyList<string> Options, int TimeLimitSeconds);

public record AnswerCountDto(int Answered, int Total);

public record RankingEntryDto(string Nickname, int Score);

public record QuestionResultsDto(
    int CorrectIndex,
    IReadOnlyList<int> OptionCounts,
    IReadOnlyList<RankingEntryDto> Ranking,
    bool IsLastQuestion);

// El resultado personal de cada jugador
public record PlayerResultDto(bool Answered, bool IsCorrect, int Points, int TotalScore, int Position);

public record GameEndedDto(IReadOnlyList<RankingEntryDto> Ranking);

// Todo lo necesario para que una pantalla que se reconecta sepa en qué punto está la partida
public record GameStateDto(
    string Phase,                                // "lobby" | "question" | "results" | "finished"
    IReadOnlyList<PlayerDto> Players,
    QuestionDto? Question,
    double SecondsLeft,
    AnswerCountDto AnswerCount,
    QuestionResultsDto? Results,
    PlayerResultDto? MyResult,
    int? MyAnswer,                               // opción que eligió el jugador en la pregunta actual
    IReadOnlyList<RankingEntryDto> FinalRanking);

// ===== Eventos que el servidor envía a los navegadores =====

public interface IGameClient
{
    Task PlayersChanged(IReadOnlyList<PlayerDto> players);
    Task GameClosed(string reason);
    Task QuestionStarted(QuestionDto question);
    Task AnswerCountChanged(AnswerCountDto count);
    Task QuestionEnded(QuestionResultsDto results);
    Task YourResult(PlayerResultDto result);
    Task GameEnded(GameEndedDto results);
    Task GameState(GameStateDto state);
}