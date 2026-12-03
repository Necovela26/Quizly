using Microsoft.AspNetCore.SignalR;

namespace Quizly.Api.Games;

// Envía a las pantallas los eventos del juego.
// Lo usan tanto el hub como el temporizador en segundo plano.
public class GameNotifier(IHubContext<GameHub, IGameClient> hubContext)
{
    private const int RankingSize = 5;

    public Task QuestionStarted(GameSession session, QuestionStart start) =>
        Group(session).QuestionStarted(new QuestionDto(
            start.Number,
            start.Total,
            start.Question.Text,
            start.Question.Options,
            start.Question.TimeLimitSeconds));

    // Solo al host: los móviles no necesitan saber cuántos han respondido
    public Task AnswerCountChanged(GameSession session, AnswerReceived answer) =>
        hubContext.Clients.Client(session.HostConnectionId)
            .AnswerCountChanged(new AnswerCountDto(answer.Answered, answer.Total));

    public async Task QuestionEnded(GameSession session, QuestionResults results)
    {
        // A todos: la respuesta correcta y el top 5
        await Group(session).QuestionEnded(new QuestionResultsDto(
            results.CorrectIndex,
            results.OptionCounts,
            ToRanking(results.Ranking.Take(RankingSize)),
            results.IsLastQuestion));

        // A cada jugador: su propio resultado
        for (var i = 0; i < results.Ranking.Count; i++)
        {
            var player = results.Ranking[i];
            results.Answers.TryGetValue(player.ConnectionId, out var answer);

            await hubContext.Clients.Client(player.ConnectionId).YourResult(new PlayerResultDto(
                Answered: answer is not null,
                IsCorrect: answer?.IsCorrect ?? false,
                Points: answer?.Points ?? 0,
                TotalScore: player.Score,
                Position: i + 1));
        }
    }

    public Task GameEnded(GameSession session, IReadOnlyList<Player> ranking) =>
        Group(session).GameEnded(new GameEndedDto(ToRanking(ranking)));

    private IGameClient Group(GameSession session) =>
        hubContext.Clients.Group(GameHub.GroupName(session.Code));

    private static List<RankingEntryDto> ToRanking(IEnumerable<Player> players) =>
        players.Select(p => new RankingEntryDto(p.Nickname, p.Score)).ToList();
}