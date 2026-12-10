using Quizly.Api.Games;

namespace Quizly.Tests.Games;

public class PlayerReconnectionTests
{
    private readonly GameManager _manager = new();
    private readonly DateTime _start = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static readonly List<GameQuestion> Questions =
    [
        new("27 + 15 = ?", ["32", "42", "41", "52"], CorrectIndex: 1, TimeLimitSeconds: 20),
        new("38 + 46 = ?", ["84", "74", "82", "94"], CorrectIndex: 0, TimeLimitSeconds: 20),
    ];

    // Partida con dos jugadores: Alba ("player-0") y Bruno ("player-1")
    private (GameSession Session, Player Alba) CreateGame()
    {
        var session = _manager.CreateGame("host", Guid.NewGuid(), "Sumas con llevadas");
        var (_, alba) = _manager.JoinGame(session.Code, "player-0", "Alba");
        _manager.JoinGame(session.Code, "player-1", "Bruno");
        return (session, alba);
    }

    // ===== Reconectar =====

    [Fact]
    public void Player_can_reconnect_and_keeps_the_score()
    {
        var (session, alba) = CreateGame();
        session.Start(Questions, _start);
        _manager.SubmitAnswer("player-0", 1, _start.AddSeconds(2));  // +950
        _manager.Disconnect("player-0");

        var (_, reconnected) = _manager.ReconnectPlayer(session.Code, alba.Token, "player-0-new");

        Assert.Equal("player-0-new", reconnected.ConnectionId);
        Assert.True(reconnected.IsConnected);
        Assert.Equal(950, reconnected.Score);
    }

    [Fact]
    public void Reconnected_player_cannot_answer_the_same_question_again()
    {
        var (session, alba) = CreateGame();
        session.Start(Questions, _start);
        _manager.SubmitAnswer("player-0", 1, _start.AddSeconds(2));
        _manager.Disconnect("player-0");
        _manager.ReconnectPlayer(session.Code, alba.Token, "player-0-new");

        Assert.Throws<GameException>(() =>
            _manager.SubmitAnswer("player-0-new", 0, _start.AddSeconds(3)));
    }

    [Fact]
    public void Reconnecting_with_a_wrong_token_fails()
    {
        var (session, _) = CreateGame();
        _manager.Disconnect("player-0");

        Assert.Throws<GameException>(() =>
            _manager.ReconnectPlayer(session.Code, Guid.NewGuid(), "intruder"));
    }

    [Fact]
    public void Late_disconnect_of_the_old_player_connection_is_ignored()
    {
        var (session, alba) = CreateGame();

        // El móvil recargado se conecta ANTES de que el servidor se entere del corte
        _manager.ReconnectPlayer(session.Code, alba.Token, "player-0-new");
        var lateResult = _manager.Disconnect("player-0");

        Assert.Null(lateResult);
        Assert.All(session.Players, p => Assert.True(p.IsConnected));
    }

    [Fact]
    public void Nickname_of_a_disconnected_player_stays_reserved()
    {
        var (session, _) = CreateGame();
        _manager.Disconnect("player-0");

        Assert.Throws<GameException>(() =>
            _manager.JoinGame(session.Code, "someone-else", "Alba"));
    }

    // ===== Jugadores que no vuelven =====

    [Fact]
    public void Disconnected_player_is_removed_from_the_lobby_after_the_grace_period()
    {
        var (session, _) = CreateGame();
        _manager.Disconnect("player-0");
        var now = DateTime.UtcNow;

        var changedTooSoon = _manager.RemoveAbandonedPlayers(now);
        var changedLater = _manager.RemoveAbandonedPlayers(
            now + GameManager.PlayerGracePeriod + TimeSpan.FromSeconds(1));

        Assert.Empty(changedTooSoon);
        Assert.Contains(session, changedLater);
        var remaining = Assert.Single(session.Players);
        Assert.Equal("Bruno", remaining.Nickname);
    }

    [Fact]
    public void Disconnected_player_is_kept_during_the_game()
    {
        var (session, _) = CreateGame();
        session.Start(Questions, _start);
        _manager.Disconnect("player-0");

        var changed = _manager.RemoveAbandonedPlayers(DateTime.UtcNow + TimeSpan.FromMinutes(5));

        Assert.Empty(changed);
        Assert.Equal(2, session.Players.Count);
    }

    [Fact]
    public void Question_ends_when_all_connected_players_have_answered()
    {
        var (session, _) = CreateGame();
        session.Start(Questions, _start);
        _manager.Disconnect("player-0");  // Alba se va sin responder

        var (_, answer) = _manager.SubmitAnswer("player-1", 1, _start.AddSeconds(2));

        Assert.True(answer.AllAnswered);  // no esperamos a Alba
    }

    // ===== Estado al volver =====

    [Fact]
    public void Reconnected_player_gets_the_current_game_state()
    {
        var (session, alba) = CreateGame();
        session.Start(Questions, _start);
        _manager.SubmitAnswer("player-0", 3, _start.AddSeconds(2));
        _manager.Disconnect("player-0");
        _manager.ReconnectPlayer(session.Code, alba.Token, "player-0-new");

        var snapshot = session.GetSnapshot("player-0-new");
        var state = GameDtos.State(snapshot, now: _start.AddSeconds(5));

        Assert.Equal("question", state.Phase);
        Assert.Equal(1, state.Question!.Number);
        Assert.Equal(3, state.MyAnswer);          // recuerda que eligió la D
        Assert.Equal(15, state.SecondsLeft);      // 20 s de pregunta − 5 s que han pasado
        Assert.Null(state.Question.GetType().GetProperty("CorrectIndex"));  // ¡sin la respuesta correcta!
    }


    // ===== Salir a propósito =====

    [Fact]
    public void Player_leaving_the_lobby_is_removed_and_frees_the_nickname()
    {
        var (session, _) = CreateGame();

        var left = _manager.LeaveGame("player-0");

        Assert.Same(session, left);
        Assert.DoesNotContain(session.Players, p => p.Nickname == "Alba");
        _manager.JoinGame(session.Code, "someone-else", "Alba");  // el apodo ya está libre
    }

    [Fact]
    public void Player_leaving_during_the_game_stays_in_the_ranking()
    {
        var (session, _) = CreateGame();
        session.Start(Questions, _start);

        _manager.LeaveGame("player-0");

        var alba = Assert.Single(session.Players, p => p.Nickname == "Alba");
        Assert.False(alba.IsConnected);
    }
}