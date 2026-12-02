namespace Quizly.Api.Games;

public enum GameStatus
{
    Lobby,       // esperando jugadores
    InProgress,  // jugando (fase 4)
    Finished     // terminada (fase 4)
}

public record Player(string ConnectionId, string Nickname, DateTime JoinedAt);

// Lo que pasa cuando alguien se desconecta: el hub lo usa para avisar a los demás
public record DisconnectResult(GameSession Session, bool WasHost);

// Error de una regla del juego (código que no existe, apodo repetido…)
public class GameException(string message) : Exception(message);