using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Quizly.Api.Quizzes;

namespace Quizly.Api.Games;

public class GameHub(GameManager gameManager, QuizlyDbContext db, GameNotifier notifier) : Hub<IGameClient>
{
    // ===== Sala de espera =====

    [Authorize]
    public async Task<GameCreatedResponse> CreateGame(Guid quizId)
    {
        var userId = Context.UserIdentifier!;

        var quiz = await db.Quizzes
            .AsNoTracking()
            .Where(QuizAccess.VisibleTo(userId))
            .Where(q => q.Id == quizId)
            .Select(q => new { q.Id, q.Title })
            .FirstOrDefaultAsync();

        if (quiz is null)
            throw new HubException("El quiz no existe.");

        var session = RunGameAction(() =>
            gameManager.CreateGame(Context.ConnectionId, quiz.Id, quiz.Title));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));

        return new GameCreatedResponse(session.Code, session.QuizTitle, session.HostToken);
    }

    public async Task<JoinGameResponse> JoinGame(string code, string nickname)
    {
        var (session, player) = RunGameAction(() =>
            gameManager.JoinGame(code, Context.ConnectionId, nickname));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));
        await notifier.PlayersChanged(session);

        return new JoinGameResponse(session.Code, session.QuizTitle, player.Nickname, player.Token);
    }

    // ===== Reconexiones =====

    [Authorize]
    public async Task<GameCreatedResponse> ReconnectHost(string code, Guid hostToken)
    {
        var session = RunGameAction(() =>
            gameManager.ReconnectHost(code, hostToken, Context.ConnectionId));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));
        await SendStateToCaller(session);

        return new GameCreatedResponse(session.Code, session.QuizTitle, session.HostToken);
    }

    public async Task<JoinGameResponse> ReconnectPlayer(string code, Guid playerToken)
    {
        var (session, player) = RunGameAction(() =>
            gameManager.ReconnectPlayer(code, playerToken, Context.ConnectionId));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));
        await SendStateToCaller(session);

        // Los demás le vuelven a ver conectado
        await notifier.PlayersChanged(session);

        return new JoinGameResponse(session.Code, session.QuizTitle, player.Nickname, player.Token);
    }

    // ===== Cerrar =====

    public async Task CloseGame()
    {
        var session = gameManager.CloseGame(Context.ConnectionId);

        if (session is not null)
            await notifier.GameClosed(session, "El anfitrión ha cerrado la partida.");
    }

    public async Task LeaveGame()
    {
        var session = gameManager.LeaveGame(Context.ConnectionId);

        if (session is not null)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(session.Code));
            await notifier.PlayersChanged(session);
        }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var result = gameManager.Disconnect(Context.ConnectionId);

        // Si se va un jugador, avisamos (el host le verá atenuado).
        // Si se va el host, no hacemos nada: tiene 30 segundos para volver.
        if (result is { WasHost: false })
            await notifier.PlayersChanged(result.Session);

        await base.OnDisconnectedAsync(exception);
    }

    // ===== Juego =====

    public async Task StartGame()
    {
        var session = RunGameAction(() => gameManager.GetHostedGame(Context.ConnectionId));
        var questions = await LoadQuestions(session.QuizId);

        var start = RunGameAction(() => session.Start(questions, DateTime.UtcNow));
        await notifier.QuestionStarted(session, start);
    }

    public async Task NextQuestion()
    {
        var session = RunGameAction(() => gameManager.GetHostedGame(Context.ConnectionId));

        if (session.IsLastQuestion)
        {
            var ranking = RunGameAction(session.Finish);
            await notifier.GameEnded(session, ranking);
        }
        else
        {
            var start = RunGameAction(() => session.NextQuestion(DateTime.UtcNow));
            await notifier.QuestionStarted(session, start);
        }
    }

    public async Task SubmitAnswer(int optionIndex)
    {
        var (session, answer) = RunGameAction(() =>
            gameManager.SubmitAnswer(Context.ConnectionId, optionIndex, DateTime.UtcNow));

        await notifier.AnswerCountChanged(session, answer);

        if (answer.AllAnswered)
        {
            var results = session.EndQuestion();
            if (results is not null)
                await notifier.QuestionEnded(session, results);
        }
    }

    // ===== Métodos internos =====

    // Envía a quien llama la "foto" completa de la partida
    private Task SendStateToCaller(GameSession session) =>
        Clients.Caller.GameState(GameDtos.State(session.GetSnapshot(Context.ConnectionId), DateTime.UtcNow));

    private async Task<List<GameQuestion>> LoadQuestions(Guid quizId)
    {
        var questions = await db.Questions
            .AsNoTracking()
            .Where(q => q.QuizId == quizId)
            .OrderBy(q => q.Order)
            .Select(q => new
            {
                q.Text,
                q.TimeLimitSeconds,
                Options = q.Options
                    .OrderBy(o => o.Order)
                    .Select(o => new { o.Text, o.IsCorrect })
                    .ToList(),
            })
            .ToListAsync();

        return questions
            .Select(q => new GameQuestion(
                q.Text,
                q.Options.Select(o => o.Text).ToList(),
                q.Options.FindIndex(o => o.IsCorrect),
                q.TimeLimitSeconds))
            .ToList();
    }

    private static T RunGameAction<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (GameException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    public static string GroupName(string code) => $"game-{code}";
}