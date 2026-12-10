namespace Quizly.Api.Games;

public class GameSession(string code, string hostConnectionId, Guid quizId, string quizTitle)
{
    public const int MaxPlayers = 50;

    // Margen para aceptar respuestas que llegan un poco tarde por la red
    public static readonly TimeSpan AnswerTolerance = TimeSpan.FromMilliseconds(500);

    private readonly Lock _lock = new();

    // Jugadores por ConnectionId (cambia si el jugador se reconecta)
    private readonly Dictionary<string, Player> _players = [];

    // Estado del juego
    private IReadOnlyList<GameQuestion> _questions = [];
    private int _currentIndex = -1;
    private DateTime _questionStartedAt;
    private readonly Dictionary<Guid, PlayerAnswer> _answers = [];  // por Token del jugador
    private QuestionResults? _lastResults;
    private IReadOnlyList<Player> _finalRanking = [];

    public string Code { get; } = code;
    public Guid QuizId { get; } = quizId;
    public string QuizTitle { get; } = quizTitle;
    public GameStatus Status { get; private set; } = GameStatus.Lobby;

    public Guid HostToken { get; } = Guid.NewGuid();
    public string HostConnectionId { get; private set; } = hostConnectionId;
    public DateTime? HostDisconnectedAt { get; private set; }

    public DateTime? QuestionEndsAt { get; private set; }

    public bool IsLastQuestion
    {
        get { lock (_lock) { return IsLast(); } }
    }

    // Todos los jugadores (también los desconectados), en orden de llegada
    public IReadOnlyList<Player> Players
    {
        get { lock (_lock) { return PlayersByJoinOrder(); } }
    }

    // ===== Host =====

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

    // ===== Jugadores =====

    public Player AddPlayer(string connectionId, string nickname)
    {
        lock (_lock)
        {
            if (Status != GameStatus.Lobby)
                throw new GameException("La partida ya ha empezado.");

            if (_players.Count >= MaxPlayers)
                throw new GameException("La partida está completa.");

            // También cuentan los desconectados: su apodo sigue reservado por si vuelven
            var nicknameTaken = _players.Values.Any(p =>
                string.Equals(p.Nickname, nickname, StringComparison.OrdinalIgnoreCase));

            if (nicknameTaken)
                throw new GameException("Ese apodo ya está en uso en esta partida.");

            var player = new Player(connectionId, nickname, DateTime.UtcNow);
            _players[connectionId] = player;
            return player;
        }
    }

    public void MarkPlayerDisconnected(string connectionId, DateTime now)
    {
        lock (_lock)
        {
            if (_players.TryGetValue(connectionId, out var player))
                _players[connectionId] = player with { DisconnectedAt = now };
        }
    }

    public (Player Player, string OldConnectionId) ReconnectPlayer(Guid playerToken, string newConnectionId)
    {
        lock (_lock)
        {
            var player = _players.Values.FirstOrDefault(p => p.Token == playerToken)
                ?? throw new GameException("No se ha podido recuperar tu sitio en la partida.");

            // El jugador cambia de ConnectionId: se mueve a la nueva clave
            _players.Remove(player.ConnectionId);
            var reconnected = player with { ConnectionId = newConnectionId, DisconnectedAt = null };
            _players[newConnectionId] = reconnected;

            return (reconnected, player.ConnectionId);
        }
    }


    // Un jugador sale de la partida a propósito
    public void Leave(string connectionId, DateTime now)
    {
        lock (_lock)
        {
            if (!_players.TryGetValue(connectionId, out var player))
                return;

            if (Status == GameStatus.Lobby)
                _players.Remove(connectionId);  // en la sala de espera desaparece y libera su apodo
            else
                _players[connectionId] = player with { DisconnectedAt = now };  // en partida conserva sus puntos
        }
    }


    // En la sala de espera, quita a los que se desconectaron antes de 'disconnectedBefore'.
    // Durante la partida no se quita a nadie: conservan su puntuación en la clasificación.
    public bool RemoveDisconnectedPlayers(DateTime disconnectedBefore)
    {
        lock (_lock)
        {
            if (Status != GameStatus.Lobby)
                return false;

            var toRemove = _players.Values
                .Where(p => p.DisconnectedAt < disconnectedBefore)
                .Select(p => p.ConnectionId)
                .ToList();

            foreach (var connectionId in toRemove)
                _players.Remove(connectionId);

            return toRemove.Count > 0;
        }
    }

    // ===== Juego =====

    public QuestionStart Start(IReadOnlyList<GameQuestion> questions, DateTime now)
    {
        lock (_lock)
        {
            if (Status != GameStatus.Lobby)
                throw new GameException("La partida ya ha empezado.");

            if (!_players.Values.Any(p => p.IsConnected))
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

            if (IsLast())
                throw new GameException("No quedan más preguntas.");

            return StartQuestion(_currentIndex + 1, now);
        }
    }

    public AnswerReceived SubmitAnswer(string connectionId, int optionIndex, DateTime now)
    {
        lock (_lock)
        {
            if (Status != GameStatus.QuestionActive || now > QuestionEndsAt + AnswerTolerance)
                throw new GameException("Se ha acabado el tiempo.");

            if (!_players.TryGetValue(connectionId, out var player))
                throw new GameException("No estás en esta partida.");

            if (_answers.ContainsKey(player.Token))
                throw new GameException("Ya has respondido a esta pregunta.");

            var question = _questions[_currentIndex];

            if (optionIndex < 0 || optionIndex >= question.Options.Count)
                throw new GameException("Respuesta no válida.");

            var isCorrect = optionIndex == question.CorrectIndex;
            var points = Scoring.Calculate(
                isCorrect,
                elapsed: now - _questionStartedAt,
                timeLimit: TimeSpan.FromSeconds(question.TimeLimitSeconds));

            _answers[player.Token] = new PlayerAnswer(optionIndex, isCorrect, points);
            _players[connectionId] = player with { Score = player.Score + points };

            return CountAnswers();
        }
    }

    // Devuelve null si ya estaba terminada (el temporizador y "han respondido todos"
    // pueden intentar terminarla casi a la vez, y solo debe hacerse una vez)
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

            _lastResults = new QuestionResults(
                question.CorrectIndex,
                optionCounts,
                new Dictionary<Guid, PlayerAnswer>(_answers),
                GetRanking(),
                IsLastQuestion: IsLast());

            return _lastResults;
        }
    }

    public IReadOnlyList<Player> Finish()
    {
        lock (_lock)
        {
            if (Status != GameStatus.ShowingResults || !IsLast())
                throw new GameException("La partida todavía no ha terminado.");

            Status = GameStatus.Finished;
            _finalRanking = GetRanking();
            return _finalRanking;
        }
    }

    public bool IsQuestionExpired(DateTime now)
    {
        lock (_lock)
        {
            // Esperamos el margen antes de cerrar, para que las respuestas justas puedan llegar
            return Status == GameStatus.QuestionActive && now >= QuestionEndsAt + AnswerTolerance;
        }
    }

    // ===== Foto del estado, para quien se reconecta =====

    public GameSnapshot GetSnapshot(string connectionId)
    {
        lock (_lock)
        {
            _players.TryGetValue(connectionId, out var me);

            PlayerAnswer? myAnswer = null;
            if (me is not null && Status == GameStatus.QuestionActive && _answers.TryGetValue(me.Token, out var answer))
                myAnswer = answer;

            var currentQuestion = _currentIndex >= 0
                ? new QuestionStart(_currentIndex + 1, _questions.Count, _questions[_currentIndex])
                : null;

            return new GameSnapshot(
                Status,
                PlayersByJoinOrder(),
                currentQuestion,
                QuestionEndsAt,
                CountAnswers(),
                me,
                myAnswer,
                _lastResults,
                _finalRanking);
        }
    }

    // ===== Métodos internos (se llaman siempre desde dentro de un lock) =====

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

    // Solo cuentan los jugadores conectados: no esperamos a quien se ha ido
    private AnswerReceived CountAnswers()
    {
        var connected = _players.Values.Where(p => p.IsConnected).ToList();
        var answered = connected.Count(p => _answers.ContainsKey(p.Token));
        return new AnswerReceived(answered, connected.Count);
    }

    private bool IsLast() => _currentIndex == _questions.Count - 1;

    private List<Player> PlayersByJoinOrder() =>
        _players.Values.OrderBy(p => p.JoinedAt).ToList();

    // Más puntos primero; si hay empate, quien entró antes
    private List<Player> GetRanking() =>
        _players.Values
            .OrderByDescending(p => p.Score)
            .ThenBy(p => p.JoinedAt)
            .ToList();

}