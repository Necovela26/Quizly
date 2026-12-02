using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Quizly.Api.Games;

public class GameManager
{
    public const int MaxNicknameLength = 20;

    // código de partida → partida
    private readonly ConcurrentDictionary<string, GameSession> _games = new();

    // ConnectionId → código de la partida en la que está
    private readonly ConcurrentDictionary<string, string> _connections = new();

    public GameSession CreateGame(string hostConnectionId, Guid quizId, string quizTitle)
    {
        if (_connections.ContainsKey(hostConnectionId))
            throw new GameException("Ya estás en una partida.");

        // Generamos códigos hasta encontrar uno libre (casi siempre a la primera)
        while (true)
        {
            var code = GenerateCode();
            var session = new GameSession(code, hostConnectionId, quizId, quizTitle);

            if (_games.TryAdd(code, session))
            {
                _connections[hostConnectionId] = code;
                return session;
            }
        }
    }

    public (GameSession Session, Player Player) JoinGame(string code, string connectionId, string nickname)
    {
        if (_connections.ContainsKey(connectionId))
            throw new GameException("Ya estás en una partida.");

        var cleanNickname = nickname?.Trim() ?? "";
        if (cleanNickname.Length is < 1 or > MaxNicknameLength)
            throw new GameException($"El apodo debe tener entre 1 y {MaxNicknameLength} caracteres.");

        if (!_games.TryGetValue(code?.Trim() ?? "", out var session))
            throw new GameException("No existe ninguna partida con ese código.");

        var player = session.AddPlayer(connectionId, cleanNickname);
        _connections[connectionId] = session.Code;

        return (session, player);
    }

    public DisconnectResult? Disconnect(string connectionId)
    {
        // Si la conexión no estaba en ninguna partida, no hay nada que hacer
        if (!_connections.TryRemove(connectionId, out var code))
            return null;

        if (!_games.TryGetValue(code, out var session))
            return null;

        // Si se va el host, se cierra la partida entera
        if (session.HostConnectionId == connectionId)
        {
            _games.TryRemove(code, out _);

            foreach (var player in session.Players)
                _connections.TryRemove(player.ConnectionId, out _);

            return new DisconnectResult(session, WasHost: true);
        }

        // Si se va un jugador, solo se le quita de la lista
        session.RemovePlayer(connectionId);
        return new DisconnectResult(session, WasHost: false);
    }

    public GameSession? GetGame(string code) => _games.GetValueOrDefault(code);

    private static string GenerateCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}