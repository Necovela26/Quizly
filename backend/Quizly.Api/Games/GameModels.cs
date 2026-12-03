namespace Quizly.Api.Games;

public enum GameStatus
{
    Lobby,           // esperando jugadores
    QuestionActive,  // pregunta en curso: se aceptan respuestas
    ShowingResults,  // pregunta terminada: se ven los resultados
    Finished         // partida terminada
}

public record Player(string ConnectionId, string Nickname, DateTime JoinedAt, int Score = 0);

// Una pregunta tal y como se juega (copiada del quiz al empezar la partida)
public record GameQuestion(string Text, IReadOnlyList<string> Options, int CorrectIndex, int TimeLimitSeconds);

// Lo que pasa al empezar una pregunta
public record QuestionStart(int Number, int Total, GameQuestion Question);

// La respuesta de un jugador a la pregunta actual
public record PlayerAnswer(int OptionIndex, bool IsCorrect, int Points);

// Cuántos han respondido ya de cuántos que hay
public record AnswerReceived(int Answered, int Total)
{
    public bool AllAnswered => Answered >= Total;
}

// Los resultados de una pregunta al terminar
public record QuestionResults(
    int CorrectIndex,
    IReadOnlyList<int> OptionCounts,                    // cuántos eligieron cada opción
    IReadOnlyDictionary<string, PlayerAnswer> Answers,  // la respuesta de cada jugador, por ConnectionId
    IReadOnlyList<Player> Ranking,
    bool IsLastQuestion);

public record DisconnectResult(GameSession Session, bool WasHost);

public class GameException(string message) : Exception(message);