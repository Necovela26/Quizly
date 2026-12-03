using Quizly.Api.Games;

namespace Quizly.Tests.Games;

public class GameFlowTests
{
    private readonly GameManager _manager = new();

    // Una hora fija inventada: así los tiempos de cada test son exactos
    private readonly DateTime _start = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static readonly List<GameQuestion> Questions =
    [
        new("27 + 15 = ?", ["32", "42", "41", "52"], CorrectIndex: 1, TimeLimitSeconds: 20),
        new("38 + 46 = ?", ["84", "74", "82", "94"], CorrectIndex: 0, TimeLimitSeconds: 20),
    ];

    // Crea una partida con el host "host" y jugadores "player-0", "player-1"…
    private GameSession CreateGameWithPlayers(params string[] nicknames)
    {
        var session = _manager.CreateGame("host", Guid.NewGuid(), "Sumas con llevadas");

        for (var i = 0; i < nicknames.Length; i++)
            _manager.JoinGame(session.Code, $"player-{i}", nicknames[i]);

        return session;
    }

    private void Answer(string connectionId, int optionIndex, int secondsAfterStart) =>
        _manager.SubmitAnswer(connectionId, optionIndex, _start.AddSeconds(secondsAfterStart));

    // ===== Empezar =====

    [Fact]
    public void Game_cannot_start_without_players()
    {
        var session = CreateGameWithPlayers();

        Assert.Throws<GameException>(() => session.Start(Questions, _start));
    }

    [Fact]
    public void Starting_the_game_starts_the_first_question()
    {
        var session = CreateGameWithPlayers("Alba");

        var start = session.Start(Questions, _start);

        Assert.Equal(1, start.Number);
        Assert.Equal(2, start.Total);
        Assert.Equal(GameStatus.QuestionActive, session.Status);
        Assert.Equal(_start.AddSeconds(20), session.QuestionEndsAt);
    }

    [Fact]
    public void Only_the_host_can_control_the_game()
    {
        CreateGameWithPlayers("Alba");

        Assert.Throws<GameException>(() => _manager.GetHostedGame("player-0"));
    }

    [Fact]
    public void Players_cannot_join_once_the_game_has_started()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        Assert.Throws<GameException>(() => _manager.JoinGame(session.Code, "late-player", "Bruno"));
    }

    // ===== Responder =====

    [Fact]
    public void Faster_correct_answer_gets_more_points()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");
        session.Start(Questions, _start);

        Answer("player-0", optionIndex: 1, secondsAfterStart: 2);   // Alba, correcta y rápida
        Answer("player-1", optionIndex: 1, secondsAfterStart: 10);  // Bruno, correcta y lenta
        var results = session.EndQuestion()!;

        Assert.Equal("Alba", results.Ranking[0].Nickname);
        Assert.Equal(950, results.Ranking[0].Score);
        Assert.Equal("Bruno", results.Ranking[1].Nickname);
        Assert.Equal(750, results.Ranking[1].Score);
    }

    [Fact]
    public void Wrong_answer_gets_no_points()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        Answer("player-0", optionIndex: 0, secondsAfterStart: 1);
        var results = session.EndQuestion()!;

        var token = session.Players[0].Token;
        Assert.False(results.Answers[token].IsCorrect);
        Assert.Equal(0, results.Ranking[0].Score);
    }

    [Fact]
    public void Player_cannot_answer_twice()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");
        session.Start(Questions, _start);
        Answer("player-0", optionIndex: 0, secondsAfterStart: 1);

        Assert.Throws<GameException>(() => Answer("player-0", optionIndex: 1, secondsAfterStart: 2));
    }

    [Fact]
    public void Answer_after_the_time_limit_is_rejected()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        Assert.Throws<GameException>(() => Answer("player-0", optionIndex: 1, secondsAfterStart: 21));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Invalid_option_is_rejected(int optionIndex)
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        Assert.Throws<GameException>(() => Answer("player-0", optionIndex, secondsAfterStart: 1));
    }

    [Fact]
    public void All_answered_is_detected()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");
        session.Start(Questions, _start);

        var (_, first) = _manager.SubmitAnswer("player-0", 1, _start.AddSeconds(1));
        var (_, second) = _manager.SubmitAnswer("player-1", 1, _start.AddSeconds(2));

        Assert.False(first.AllAnswered);
        Assert.True(second.AllAnswered);
    }

    [Fact]
    public void Answers_from_disconnected_players_do_not_count()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");
        session.Start(Questions, _start);

        Answer("player-0", optionIndex: 1, secondsAfterStart: 1);
        _manager.Disconnect("player-0");
        var (_, answer) = _manager.SubmitAnswer("player-1", 1, _start.AddSeconds(2));

        Assert.Equal(1, answer.Answered);
        Assert.Equal(1, answer.Total);
        Assert.True(answer.AllAnswered);
    }

    // ===== Terminar preguntas =====

    [Fact]
    public void Results_include_the_correct_option_and_how_many_chose_each_one()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");
        session.Start(Questions, _start);

        Answer("player-0", optionIndex: 1, secondsAfterStart: 1);
        Answer("player-1", optionIndex: 3, secondsAfterStart: 1);
        var results = session.EndQuestion()!;

        Assert.Equal(1, results.CorrectIndex);
        Assert.Equal([0, 1, 0, 1], results.OptionCounts);
        Assert.False(results.IsLastQuestion);
    }

    [Fact]
    public void Question_ends_only_once()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        var first = session.EndQuestion();
        var second = session.EndQuestion();

        Assert.NotNull(first);
        Assert.Null(second);
    }

    [Fact]
    public void Expired_question_is_ended_by_the_timer_after_the_tolerance()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        // Justo en el límite: aún queda el margen para respuestas que vienen de camino
        var endedAtTheLimit = _manager.EndExpiredQuestions(_start.AddSeconds(20));
        var endedAfterTolerance = _manager.EndExpiredQuestions(
            _start.AddSeconds(20) + GameSession.AnswerTolerance);

        Assert.Empty(endedAtTheLimit);
        Assert.Single(endedAfterTolerance);
        Assert.Equal(GameStatus.ShowingResults, session.Status);
    }

    [Fact]
    public void Answer_slightly_after_the_time_limit_is_accepted()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        // Llega 300 ms tarde (por ejemplo, por la red), dentro del margen
        _manager.SubmitAnswer("player-0", 1, _start.AddSeconds(20.3));
        var results = session.EndQuestion()!;

        Assert.Equal(500, results.Ranking[0].Score);  // cuenta como acierto en el último segundo
    }

    [Fact]
    public void Next_question_cannot_start_while_a_question_is_active()
    {
        var session = CreateGameWithPlayers("Alba");
        session.Start(Questions, _start);

        Assert.Throws<GameException>(() => session.NextQuestion(_start.AddSeconds(5)));
    }

    // ===== Partida completa =====

    [Fact]
    public void Full_game_ends_with_the_final_ranking()
    {
        var session = CreateGameWithPlayers("Alba", "Bruno");

        // Pregunta 1 (empieza en el segundo 0)
        session.Start(Questions, _start);
        Answer("player-0", optionIndex: 1, secondsAfterStart: 2);   // Alba acierta: 950
        Answer("player-1", optionIndex: 0, secondsAfterStart: 3);   // Bruno falla: 0
        session.EndQuestion();

        // Pregunta 2 (empieza en el segundo 30)
        session.NextQuestion(_start.AddSeconds(30));
        Answer("player-0", optionIndex: 1, secondsAfterStart: 31);  // Alba falla: 0
        Answer("player-1", optionIndex: 0, secondsAfterStart: 40);  // Bruno acierta en 10 s: 750
        var lastResults = session.EndQuestion()!;

        var ranking = session.Finish();

        Assert.True(lastResults.IsLastQuestion);
        Assert.Equal(GameStatus.Finished, session.Status);
        Assert.Equal("Alba", ranking[0].Nickname);
        Assert.Equal(950, ranking[0].Score);
        Assert.Equal("Bruno", ranking[1].Nickname);
        Assert.Equal(750, ranking[1].Score);
    }
}