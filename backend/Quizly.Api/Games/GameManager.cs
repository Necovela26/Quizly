using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Quizly.Api.Games;

public class GameManager
{
    public const int MaxNicknameLength = 20;
    public static readonly TimeSpan HostGracePeriod = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan PlayerGracePeriod = TimeSpan.FromSeconds(30);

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
        if (!_connections.TryRemove(connectionId, out var code))
            return null;

        if (!_games.TryGetValue(code, out var session))
            return null;

        if (session.HostConnectionId == connectionId)
        {
            // No cerramos todavía: le damos tiempo al host para volver
            session.MarkHostDisconnected(DateTime.UtcNow);
            return new DisconnectResult(session, WasHost: true);
        }

        // Si se va un jugador, no se le borra: se le marca, por si vuelve
        session.MarkPlayerDisconnected(connectionId, DateTime.UtcNow);
        return new DisconnectResult(session, WasHost: false);
    }

    public GameSession ReconnectHost(string code, Guid hostToken, string connectionId)
    {
        if (_connections.ContainsKey(connectionId))
            throw new GameException("Ya estás en una partida.");

        // Mismo mensaje si no existe o si el token no coincide: no damos pistas
        if (!_games.TryGetValue(code?.Trim() ?? "", out var session) || session.HostToken != hostToken)
            throw new GameException("No se ha podido recuperar la partida.");

        // Si el servidor aún no se había enterado de que la conexión antigua se cortó,
        // la "soltamos" ya, para que al enterarse no marque al host como desconectado
        _connections.TryRemove(session.HostConnectionId, out _);

        session.ReconnectHost(connectionId);
        _connections[connectionId] = session.Code;

        return session;
    }

    public (GameSession Session, Player Player) ReconnectPlayer(string code, Guid playerToken, string connectionId)
    {
        if (_connections.ContainsKey(connectionId))
            throw new GameException("Ya estás en una partida.");

        if (!_games.TryGetValue(code?.Trim() ?? "", out var session))
            throw new GameException("No se ha podido recuperar tu sitio en la partida.");

        var (player, oldConnectionId) = session.ReconnectPlayer(playerToken, connectionId);

        // Igual que con el host: si el servidor aún no se había enterado de que la conexión
        // antigua se cortó, la soltamos ya para que su desconexión tardía no haga nada
        _connections.TryRemove(oldConnectionId, out _);
        _connections[connectionId] = session.Code;

        return (session, player);
    }

    // Quita de las salas de espera a los jugadores que no han vuelto a tiempo
    public IReadOnlyList<GameSession> RemoveAbandonedPlayers(DateTime now)
    {
        var changed = new List<GameSession>();

        foreach (var session in _games.Values)
        {
            if (session.RemoveDisconnectedPlayers(now - PlayerGracePeriod))
                changed.Add(session);
        }

        return changed;
    }

    // El host cierra la partida a propósito: se cierra al momento
    public GameSession? CloseGame(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var code)
            || !_games.TryGetValue(code, out var session)
            || session.HostConnectionId != connectionId)
        {
            return null; // no es el host de ninguna partida
        }

        RemoveGame(session);
        return session;
    }

    // Un jugador sale de la partida a propósito (el host usa CloseGame)
    public GameSession? LeaveGame(string connectionId)
    {
        if (!_connections.TryGetValue(connectionId, out var code)
            || !_games.TryGetValue(code, out var session)
            || session.HostConnectionId == connectionId)
        {
            return null;
        }

        _connections.TryRemove(connectionId, out _);
        session.Leave(connectionId, DateTime.UtcNow);
        return session;
    }

    // Cierra las partidas cuyo host lleva fuera más del tiempo de cortesía
    public IReadOnlyList<GameSession> CloseAbandonedGames(DateTime now)
    {
        var closed = new List<GameSession>();

        foreach (var session in _games.Values)
        {
            if (session.HostDisconnectedAt is { } since && now - since >= HostGracePeriod)
            {
                RemoveGame(session);
                closed.Add(session);
            }
        }

        return closed;
    }

    // ===== Juego =====

    // Devuelve la partida de la que esta conexión es host (o error si no lo es)
    public GameSession GetHostedGame(string connectionId)
    {
        if (_connections.TryGetValue(connectionId, out var code)
            && _games.TryGetValue(code, out var session)
            && session.HostConnectionId == connectionId)
        {
            return session;
        }

        throw new GameException("Solo el anfitrión puede hacer esto.");
    }

    public (GameSession Session, AnswerReceived Answer) SubmitAnswer(string connectionId, int optionIndex, DateTime now)
    {
        if (!_connections.TryGetValue(connectionId, out var code)
            || !_games.TryGetValue(code, out var session))
        {
            throw new GameException("No estás en ninguna partida.");
        }

        var answer = session.SubmitAnswer(connectionId, optionIndex, now);
        return (session, answer);
    }

    // Termina las preguntas a las que se les ha acabado el tiempo
    public IReadOnlyList<(GameSession Session, QuestionResults Results)> EndExpiredQuestions(DateTime now)
    {
        var ended = new List<(GameSession, QuestionResults)>();

        foreach (var session in _games.Values)
        {
            if (!session.IsQuestionExpired(now))
                continue;

            // Puede devolver null si justo acaban de responder todos y ya se terminó
            var results = session.EndQuestion();
            if (results is not null)
                ended.Add((session, results));
        }

        return ended;
    }

    private void RemoveGame(GameSession session)
    {
        _games.TryRemove(session.Code, out _);
        _connections.TryRemove(session.HostConnectionId, out _);

        foreach (var player in session.Players)
            _connections.TryRemove(player.ConnectionId, out _);
    }

    public GameSession? GetGame(string code) => _games.GetValueOrDefault(code);

    private static string GenerateCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
}