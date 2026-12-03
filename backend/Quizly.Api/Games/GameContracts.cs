namespace Quizly.Api.Games;

// Respuestas a los métodos del hub
public record GameCreatedResponse(string Code, string QuizTitle, Guid HostToken);
public record JoinGameResponse(string Code, string QuizTitle, string Nickname);

// Lo que ven los demás de un jugador (sin su ConnectionId)
public record PlayerDto(string Nickname);

// Eventos que el servidor envía a los navegadores
public interface IGameClient
{
    Task PlayersChanged(IReadOnlyList<PlayerDto> players);
    Task GameClosed(string reason);
    Task QuestionStarted(QuestionDto question);
    Task AnswerCountChanged(AnswerCountDto count);
    Task QuestionEnded(QuestionResultsDto results);
    Task YourResult(PlayerResultDto result);
    Task GameEnded(GameEndedDto results);
}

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