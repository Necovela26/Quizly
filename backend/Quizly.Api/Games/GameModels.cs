namespace Quizly.Api.Games;

public enum GameStatus
{
    Lobby,           // esperando jugadores
    QuestionActive,  // pregunta en curso: se aceptan respuestas
    ShowingResults,  // pregunta terminada: se ven los resultados
    Finished         // partida terminada
}

public record Player(string ConnectionId, string Nickname, DateTime JoinedAt, int Score = 0)
{
    // Pase secreto para volver si el jugador recarga el móvil
    public Guid Token { get; init; } = Guid.NewGuid();

    // null = conectado; con valor = desde cuándo está fuera
    public DateTime? DisconnectedAt { get; init; }

    public bool IsConnected => DisconnectedAt is null;
}

// Una pregunta tal y como se juega (copiada del quiz al empezar la partida)
public record GameQuestion(string Text, IReadOnlyList<string> Options, int CorrectIndex, int TimeLimitSeconds);

// Lo que pasa al empezar una pregunta
public record QuestionStart(int Number, int Total, GameQuestion Question);

// La respuesta de un jugador a la pregunta actual
public record PlayerAnswer(int OptionIndex, bool IsCorrect, int Points);

// Cuántos jugadores conectados han respondido ya
public record AnswerReceived(int Answered, int Total)
{
    public bool AllAnswered => Answered >= Total;
}

// Los resultados de una pregunta al terminar
public record QuestionResults(
    int CorrectIndex,
    IReadOnlyList<int> OptionCounts,                    // cuántos eligieron cada opción
    IReadOnlyDictionary<Guid, PlayerAnswer> Answers,    // la respuesta de cada jugador, por su Token
    IReadOnlyList<Player> Ranking,
    bool IsLastQuestion);

// "Foto" del estado de la partida, para quien se reconecta
public record GameSnapshot(
    GameStatus Status,
    IReadOnlyList<Player> Players,
    QuestionStart? CurrentQuestion,
    DateTime? QuestionEndsAt,
    AnswerReceived AnswerCount,
    Player? Me,                       // el jugador que pide la foto (null si es el host)
    PlayerAnswer? MyAnswer,           // su respuesta a la pregunta actual, si ya respondió
    QuestionResults? LastResults,
    IReadOnlyList<Player> FinalRanking);

public record DisconnectResult(GameSession Session, bool WasHost);

public class GameException(string message) : Exception(message);