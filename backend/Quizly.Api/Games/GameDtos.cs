namespace Quizly.Api.Games;

// Convierte los datos del juego en lo que se envía a las pantallas.
// Lo usan el notificador (eventos en directo) y el GameState (reconexiones).
public static class GameDtos
{
    private const int TopRankingSize = 5;

    public static List<PlayerDto> Players(IEnumerable<Player> players) =>
        players.Select(p => new PlayerDto(p.Nickname, p.IsConnected)).ToList();

    public static List<RankingEntryDto> Ranking(IEnumerable<Player> players) =>
        players.Select(p => new RankingEntryDto(p.Nickname, p.Score)).ToList();

    public static QuestionDto Question(QuestionStart start) => new(
        start.Number,
        start.Total,
        start.Question.Text,
        start.Question.Options,
        start.Question.TimeLimitSeconds);

    public static AnswerCountDto AnswerCount(AnswerReceived answer) =>
        new(answer.Answered, answer.Total);

    public static QuestionResultsDto Results(QuestionResults results) => new(
        results.CorrectIndex,
        results.OptionCounts,
        Ranking(results.Ranking.Take(TopRankingSize)),
        results.IsLastQuestion);

    public static PlayerResultDto PlayerResult(Player player, QuestionResults results)
    {
        // Buscamos por Token: el ConnectionId puede haber cambiado si se reconectó
        var position = results.Ranking.ToList().FindIndex(p => p.Token == player.Token) + 1;
        results.Answers.TryGetValue(player.Token, out var answer);
        var totalScore = position > 0 ? results.Ranking[position - 1].Score : player.Score;

        return new PlayerResultDto(
            Answered: answer is not null,
            IsCorrect: answer?.IsCorrect ?? false,
            Points: answer?.Points ?? 0,
            TotalScore: totalScore,
            Position: position);
    }

    public static GameStateDto State(GameSnapshot snapshot, DateTime now)
    {
        // Los resultados solo tienen sentido mientras se están mostrando
        var results = snapshot.Status == GameStatus.ShowingResults ? snapshot.LastResults : null;

        return new GameStateDto(
            Phase: snapshot.Status switch
            {
                GameStatus.Lobby => "lobby",
                GameStatus.QuestionActive => "question",
                GameStatus.ShowingResults => "results",
                _ => "finished",
            },
            Players: Players(snapshot.Players),
            Question: snapshot.CurrentQuestion is { } current ? Question(current) : null,
            SecondsLeft: snapshot.QuestionEndsAt is { } endsAt ? Math.Max(0, (endsAt - now).TotalSeconds) : 0,
            AnswerCount: AnswerCount(snapshot.AnswerCount),
            Results: results is not null ? Results(results) : null,
            MyResult: results is not null && snapshot.Me is not null ? PlayerResult(snapshot.Me, results) : null,
            MyAnswer: snapshot.MyAnswer?.OptionIndex,
            FinalRanking: Ranking(snapshot.FinalRanking));
    }
}