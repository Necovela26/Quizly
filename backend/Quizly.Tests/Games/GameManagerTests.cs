using Quizly.Api.Games;

namespace Quizly.Tests.Games;

public class GameManagerTests
{
    // xUnit crea una instancia nueva de esta clase para cada test,
    // así que cada test empieza con un GameManager vacío
    private readonly GameManager _manager = new();

    private GameSession CreateGame() =>
        _manager.CreateGame("host", Guid.NewGuid(), "Sumas con llevadas");

    // ===== Crear partida =====

    [Fact]
    public void CreateGame_returns_a_six_digit_code()
    {
        var session = CreateGame();

        Assert.Matches(@"^\d{6}$", session.Code);
    }

    [Fact]
    public void Each_game_gets_a_unique_code()
    {
        var codes = Enumerable.Range(0, 500)
            .Select(i => _manager.CreateGame($"host-{i}", Guid.NewGuid(), "Quiz").Code)
            .ToList();

        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    // ===== Unirse =====

    [Fact]
    public void Player_can_join_an_existing_game()
    {
        var session = CreateGame();

        var (joinedSession, player) = _manager.JoinGame(session.Code, "player-1", "Laura");

        Assert.Same(session, joinedSession);
        Assert.Equal("Laura", player.Nickname);
        Assert.Single(session.Players);
    }

    [Fact]
    public void Nickname_is_trimmed()
    {
        var session = CreateGame();

        var (_, player) = _manager.JoinGame(session.Code, "player-1", "  Laura  ");

        Assert.Equal("Laura", player.Nickname);
    }

    [Fact]
    public void Joining_an_unknown_code_fails()
    {
        var exception = Assert.Throws<GameException>(() =>
            _manager.JoinGame("000000", "player-1", "Laura"));

        Assert.Equal("No existe ninguna partida con ese código.", exception.Message);
    }

    [Theory]
    [InlineData("Laura")]
    [InlineData("laura")]
    [InlineData("  LAURA ")]
    public void Nickname_must_be_unique_in_the_game(string secondNickname)
    {
        var session = CreateGame();
        _manager.JoinGame(session.Code, "player-1", "Laura");

        Assert.Throws<GameException>(() =>
            _manager.JoinGame(session.Code, "player-2", secondNickname));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("UnApodoDemasiadoLargoParaElJuego")]
    public void Nickname_must_have_between_1_and_20_characters(string nickname)
    {
        var session = CreateGame();

        Assert.Throws<GameException>(() =>
            _manager.JoinGame(session.Code, "player-1", nickname));
    }

    [Fact]
    public void Same_connection_cannot_join_twice()
    {
        var session = CreateGame();
        _manager.JoinGame(session.Code, "player-1", "Laura");

        Assert.Throws<GameException>(() =>
            _manager.JoinGame(session.Code, "player-1", "Otro apodo"));
    }

    // ===== Desconexiones =====

    [Fact]
    public void Player_disconnecting_is_kept_and_marked_as_disconnected()
    {
        var session = CreateGame();
        _manager.JoinGame(session.Code, "player-1", "Laura");

        var result = _manager.Disconnect("player-1");

        Assert.NotNull(result);
        Assert.False(result.WasHost);
        var player = Assert.Single(session.Players);
        Assert.False(player.IsConnected);
    }

    [Fact]
    public void Players_of_a_closed_game_can_join_another_game()
    {
        var firstGame = CreateGame();
        _manager.JoinGame(firstGame.Code, "player-1", "Laura");
        _manager.CloseGame("host");

        var secondGame = _manager.CreateGame("host-2", Guid.NewGuid(), "Otro quiz");
        var (joinedSession, _) = _manager.JoinGame(secondGame.Code, "player-1", "Laura");

        Assert.Same(secondGame, joinedSession);
    }

    [Fact]
    public void Unknown_connection_disconnecting_returns_null()
    {
        var result = _manager.Disconnect("nobody");

        Assert.Null(result);
    }

    // ===== Concurrencia =====

    [Fact]
    public void Only_one_player_gets_a_nickname_when_many_try_at_once()
    {
        var session = CreateGame();
        var successes = 0;

        // 100 jugadores intentan unirse con el mismo apodo AL MISMO TIEMPO
        Parallel.For(0, 100, i =>
        {
            try
            {
                _manager.JoinGame(session.Code, $"player-{i}", "Laura");
                Interlocked.Increment(ref successes);
            }
            catch (GameException)
            {
                // Lo esperado para todos menos uno
            }
        });

        Assert.Equal(1, successes);
        Assert.Single(session.Players);
    }

    // ===== Desconexión y reconexión del host =====

    [Fact]
    public void Host_disconnecting_keeps_the_game_open_during_the_grace_period()
    {
        var session = CreateGame();

        var result = _manager.Disconnect("host");

        Assert.NotNull(result);
        Assert.True(result.WasHost);
        Assert.NotNull(_manager.GetGame(session.Code));
        Assert.NotNull(session.HostDisconnectedAt);
    }

    [Fact]
    public void Host_can_reconnect_with_the_token()
    {
        var session = CreateGame();
        _manager.JoinGame(session.Code, "player-1", "Laura");
        _manager.Disconnect("host");

        var reconnected = _manager.ReconnectHost(session.Code, session.HostToken, "host-new");

        Assert.Same(session, reconnected);
        Assert.Equal("host-new", session.HostConnectionId);
        Assert.Null(session.HostDisconnectedAt);
        Assert.Single(session.Players); // los jugadores siguen ahí
    }

    [Fact]
    public void Reconnecting_with_a_wrong_token_fails()
    {
        var session = CreateGame();
        _manager.Disconnect("host");

        Assert.Throws<GameException>(() =>
            _manager.ReconnectHost(session.Code, Guid.NewGuid(), "intruder"));
    }

    [Fact]
    public void Reconnecting_to_an_unknown_game_fails()
    {
        Assert.Throws<GameException>(() =>
            _manager.ReconnectHost("000000", Guid.NewGuid(), "host-new"));
    }

    [Fact]
    public void Abandoned_game_is_closed_after_the_grace_period()
    {
        var session = CreateGame();
        _manager.Disconnect("host");
        var now = DateTime.UtcNow;

        // Justo ahora: todavía no ha pasado el tiempo de cortesía
        var closedTooSoon = _manager.CloseAbandonedGames(now);

        // "Viajamos" 31 segundos al futuro
        var closedLater = _manager.CloseAbandonedGames(
            now + GameManager.HostGracePeriod + TimeSpan.FromSeconds(1));

        Assert.Empty(closedTooSoon);
        Assert.Contains(session, closedLater);
        Assert.Null(_manager.GetGame(session.Code));
    }

    [Fact]
    public void Game_is_not_closed_if_the_host_comes_back()
    {
        var session = CreateGame();
        _manager.Disconnect("host");
        _manager.ReconnectHost(session.Code, session.HostToken, "host-new");

        var closed = _manager.CloseAbandonedGames(DateTime.UtcNow + TimeSpan.FromMinutes(5));

        Assert.Empty(closed);
        Assert.NotNull(_manager.GetGame(session.Code));
    }

    [Fact]
    public void Late_disconnect_of_the_old_host_connection_is_ignored()
    {
        var session = CreateGame();

        // La página recargada se conecta ANTES de que el servidor
        // se entere de que la conexión antigua se cerró
        _manager.ReconnectHost(session.Code, session.HostToken, "host-new");
        var lateResult = _manager.Disconnect("host");

        Assert.Null(lateResult);
        Assert.Null(session.HostDisconnectedAt);
        Assert.Equal("host-new", session.HostConnectionId);
    }

    // ===== Cerrar a propósito =====

    [Fact]
    public void Host_can_close_the_game_immediately()
    {
        var session = CreateGame();

        var closed = _manager.CloseGame("host");

        Assert.Same(session, closed);
        Assert.Null(_manager.GetGame(session.Code));
    }

    [Fact]
    public void Only_the_host_can_close_the_game()
    {
        var session = CreateGame();
        _manager.JoinGame(session.Code, "player-1", "Laura");

        var closed = _manager.CloseGame("player-1");

        Assert.Null(closed);
        Assert.NotNull(_manager.GetGame(session.Code));
    }
}