namespace Quizly.Api.Games;

public class GameSession(string code, string hostConnectionId, Guid quizId, string quizTitle)
{
    public const int MaxPlayers = 50;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Player> _players = [];

    public string Code { get; } = code;
    public Guid QuizId { get; } = quizId;
    public string QuizTitle { get; } = quizTitle;
    public GameStatus Status { get; private set; } = GameStatus.Lobby;

    // Pase secreto del host para poder volver si se desconecta
    public Guid HostToken { get; } = Guid.NewGuid();

    // Cambia cuando el host se reconecta con una conexión nueva
    public string HostConnectionId { get; private set; } = hostConnectionId;

    // null = el host está conectado; con valor = desde cuándo está fuera
    public DateTime? HostDisconnectedAt { get; private set; }

    public void MarkHostDisconnected(DateTime now)
    {
        lock (_lock)
        {
            HostDisconnectedAt = now;
        }
    }

    public void ReconnectHost(string connectionId)
    {
        lock (_lock)
        {
            HostConnectionId = connectionId;
            HostDisconnectedAt = null;
        }
    }

    // Devuelve una copia de la lista, en orden de llegada
    public IReadOnlyList<Player> Players
    {
        get
        {
            lock (_lock)
            {
                return _players.Values.OrderBy(p => p.JoinedAt).ToList();
            }
        }
    }

    public Player AddPlayer(string connectionId, string nickname)
    {
        lock (_lock)
        {
            if (Status != GameStatus.Lobby)
                throw new GameException("La partida ya ha empezado.");

            if (_players.Count >= MaxPlayers)
                throw new GameException("La partida está completa.");

            var nicknameTaken = _players.Values.Any(p =>
                string.Equals(p.Nickname, nickname, StringComparison.OrdinalIgnoreCase));

            if (nicknameTaken)
                throw new GameException("Ese apodo ya está en uso en esta partida.");

            var player = new Player(connectionId, nickname, DateTime.UtcNow);
            _players[connectionId] = player;
            return player;
        }
    }

    public void RemovePlayer(string connectionId)
    {
        lock (_lock)
        {
            _players.Remove(connectionId);
        }
    }
}