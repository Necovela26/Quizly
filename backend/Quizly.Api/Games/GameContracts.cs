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
}