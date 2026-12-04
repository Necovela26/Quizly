using Microsoft.AspNetCore.SignalR;

namespace Quizly.Api.Games;

// Envía a las pantallas los eventos del juego.
// Lo usan el hub y los procesos en segundo plano.
public class GameNotifier(IHubContext<GameHub, IGameClient> hubContext)
{
    public Task PlayersChanged(GameSession session) =>
        Group(session).PlayersChanged(GameDtos.Players(session.Players));

    public Task GameClosed(GameSession session, string reason) =>
        Group(session).GameClosed(reason);

    public Task QuestionStarted(GameSession session, QuestionStart start) =>
        Group(session).QuestionStarted(GameDtos.Question(start));

    // Solo al host: los móviles no necesitan saber cuántos han respondido
    public Task AnswerCountChanged(GameSession session, AnswerReceived answer) =>
        hubContext.Clients.Client(session.HostConnectionId).AnswerCountChanged(GameDtos.AnswerCount(answer));

    public async Task QuestionEnded(GameSession session, QuestionResults results)
    {
        await Group(session).QuestionEnded(GameDtos.Results(results));

        // A cada jugador conectado, su propio resultado
        foreach (var player in results.Ranking.Where(p => p.IsConnected))
        {
            await hubContext.Clients.Client(player.ConnectionId)
                .YourResult(GameDtos.PlayerResult(player, results));
        }
    }

    public Task GameEnded(GameSession session, IReadOnlyList<Player> ranking) =>
        Group(session).GameEnded(new GameEndedDto(GameDtos.Ranking(ranking)));

    private IGameClient Group(GameSession session) =>
        hubContext.Clients.Group(GameHub.GroupName(session.Code));
}