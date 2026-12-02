namespace Quizly.Api.Games;

public class GameSession(string code, string hostConnectionId, Guid quizId, string quizTitle)
{
    public const int MaxPlayers = 50;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Player> _players = [];

    public string Code { get; } = code;
    public string HostConnectionId { get; } = hostConnectionId;
    public Guid QuizId { get; } = quizId;
    public string QuizTitle { get; } = quizTitle;
    public GameStatus Status { get; private set; } = GameStatus.Lobby;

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