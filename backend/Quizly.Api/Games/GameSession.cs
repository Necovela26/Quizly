namespace Quizly.Api.Games;

public class GameSession(string code, string hostConnectionId, Guid quizId, string quizTitle)
{
    public const int MaxPlayers = 50;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Player> _players = [];

    // Estado del juego
    private IReadOnlyList<GameQuestion> _questions = [];
    private int _currentIndex = -1;
    private DateTime _questionStartedAt;
    private readonly Dictionary<string, PlayerAnswer> _answers = [];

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

    // Cuándo termina la pregunta actual (null si no hay ninguna en curso)
    public DateTime? QuestionEndsAt { get; private set; }

    public bool IsLastQuestion
    {
        get
        {
            lock (_lock)
            {
                return _currentIndex == _questions.Count - 1;
            }
        }
    }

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

    // ===== Juego =====

    public QuestionStart Start(IReadOnlyList<GameQuestion> questions, DateTime now)
    {
        lock (_lock)
        {
            if (Status != GameStatus.Lobby)
                throw new GameException("La partida ya ha empezado.");

            if (_players.Count == 0)
                throw new GameException("Hace falta al menos un jugador para empezar.");

            if (questions.Count == 0)
                throw new GameException("El quiz no tiene preguntas.");

            _questions = questions;
            return StartQuestion(0, now);
        }
    }

    public QuestionStart NextQuestion(DateTime now)
    {
        lock (_lock)
        {
            if (Status != GameStatus.ShowingResults)
                throw new GameException("Todavía no se puede pasar a la siguiente pregunta.");

            if (_currentIndex == _questions.Count - 1)
                throw new GameException("No quedan más preguntas.");

            return StartQuestion(_currentIndex + 1, now);
        }
    }

    public AnswerReceived SubmitAnswer(string connectionId, int optionIndex, DateTime now)
    {
        lock (_lock)
        {
            if (Status != GameStatus.QuestionActive || now > QuestionEndsAt)
                throw new GameException("Se ha acabado el tiempo.");

            if (!_players.TryGetValue(connectionId, out var player))
                throw new GameException("No estás en esta partida.");

            if (_answers.ContainsKey(connectionId))
                throw new GameException("Ya has respondido a esta pregunta.");

            var question = _questions[_currentIndex];

            if (optionIndex < 0 || optionIndex >= question.Options.Count)
                throw new GameException("Respuesta no válida.");

            var isCorrect = optionIndex == question.CorrectIndex;
            var points = Scoring.Calculate(
                isCorrect,
                elapsed: now - _questionStartedAt,
                timeLimit: TimeSpan.FromSeconds(question.TimeLimitSeconds));

            _answers[connectionId] = new PlayerAnswer(optionIndex, isCorrect, points);
            _players[connectionId] = player with { Score = player.Score + points };

            // Solo cuentan las respuestas de los jugadores que siguen conectados
            var answered = _answers.Keys.Count(_players.ContainsKey);
            return new AnswerReceived(answered, _players.Count);
        }
    }

    // Termina la pregunta actual y calcula los resultados.
    // Devuelve null si ya estaba terminada: el temporizador y "han respondido todos"
    // pueden intentar terminarla casi a la vez, y solo debe hacerse una vez.
    public QuestionResults? EndQuestion()
    {
        lock (_lock)
        {
            if (Status != GameStatus.QuestionActive)
                return null;

            Status = GameStatus.ShowingResults;
            QuestionEndsAt = null;

            var question = _questions[_currentIndex];
            var optionCounts = new int[question.Options.Count];
            foreach (var answer in _answers.Values)
                optionCounts[answer.OptionIndex]++;

            return new QuestionResults(
                question.CorrectIndex,
                optionCounts,
                new Dictionary<string, PlayerAnswer>(_answers),
                GetRanking(),
                IsLastQuestion: _currentIndex == _questions.Count - 1);
        }
    }

    public IReadOnlyList<Player> Finish()
    {
        lock (_lock)
        {
            if (Status != GameStatus.ShowingResults || _currentIndex != _questions.Count - 1)
                throw new GameException("La partida todavía no ha terminado.");

            Status = GameStatus.Finished;
            return GetRanking();
        }
    }

    public bool IsQuestionExpired(DateTime now)
    {
        lock (_lock)
        {
            return Status == GameStatus.QuestionActive && now >= QuestionEndsAt;
        }
    }

    // Estos dos métodos se llaman siempre desde dentro de un lock

    private QuestionStart StartQuestion(int index, DateTime now)
    {
        _currentIndex = index;
        _answers.Clear();
        _questionStartedAt = now;

        var question = _questions[index];
        QuestionEndsAt = now.AddSeconds(question.TimeLimitSeconds);
        Status = GameStatus.QuestionActive;

        return new QuestionStart(index + 1, _questions.Count, question);
    }

    // Más puntos primero; si hay empate, quien entró antes
    private List<Player> GetRanking() =>
        _players.Values
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.JoinedAt)
            .ToList();
}