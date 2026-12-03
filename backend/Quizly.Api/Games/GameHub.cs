using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;

namespace Quizly.Api.Games;

public class GameHub(GameManager gameManager, QuizlyDbContext db, GameNotifier notifier) : Hub<IGameClient>
{
    // El host crea una partida a partir de un quiz
    public async Task<GameCreatedResponse> CreateGame(Guid quizId)
    {
        var quiz = await db.Quizzes
            .AsNoTracking()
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

    // Un jugador se une con el código y su apodo
    public async Task<JoinGameResponse> JoinGame(string code, string nickname)
    {
        var (session, player) = RunGameAction(() =>
            gameManager.JoinGame(code, Context.ConnectionId, nickname));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));

        // Avisamos a todos los de la partida (host incluido) de la nueva lista
        await Clients.Group(GroupName(session.Code)).PlayersChanged(ToDtos(session.Players));

        return new JoinGameResponse(session.Code, session.QuizTitle, player.Nickname);
    }

    // El host vuelve tras recargar la página
    public async Task<GameCreatedResponse> ReconnectHost(string code, Guid hostToken)
    {
        var session = RunGameAction(() =>
            gameManager.ReconnectHost(code, hostToken, Context.ConnectionId));

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(session.Code));

        // Le enviamos la lista actual de jugadores, que ha podido cambiar mientras estaba fuera
        await Clients.Caller.PlayersChanged(ToDtos(session.Players));

        return new GameCreatedResponse(session.Code, session.QuizTitle, session.HostToken);
    }

    // El host cierra la partida a propósito
    public async Task CloseGame()
    {
        var session = gameManager.CloseGame(Context.ConnectionId);

        if (session is not null)
            await Clients.Group(GroupName(session.Code)).GameClosed("El anfitrión ha cerrado la partida.");
    }

    // ===== Juego =====

    // El host empieza la partida
    public async Task StartGame()
    {
        var session = RunGameAction(() => gameManager.GetHostedGame(Context.ConnectionId));
        var questions = await LoadQuestions(session.QuizId);

        var start = RunGameAction(() => session.Start(questions, DateTime.UtcNow));
        await notifier.QuestionStarted(session, start);
    }

    // El host pasa a la siguiente pregunta (o termina la partida si era la última)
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

    // Un jugador responde
    public async Task SubmitAnswer(int optionIndex)
    {
        var (session, answer) = RunGameAction(() =>
            gameManager.SubmitAnswer(Context.ConnectionId, optionIndex, DateTime.UtcNow));

        await notifier.AnswerCountChanged(session, answer);

        // Si ya han respondido todos, no hace falta esperar a que acabe el tiempo
        if (answer.AllAnswered)
        {
            var results = session.EndQuestion();
            if (results is not null)
                await notifier.QuestionEnded(session, results);
        }
    }

    // Copia las preguntas del quiz para jugarlas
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

    // SignalR lo llama solo cuando alguien se desconecta
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var result = gameManager.Disconnect(Context.ConnectionId);

        // Si se va un jugador, avisamos de la nueva lista.
        // Si se va el host, no hacemos nada: tiene 30 segundos para volver.
        if (result is { WasHost: false })
            await Clients.Group(GroupName(result.Session.Code)).PlayersChanged(ToDtos(result.Session.Players));

        await base.OnDisconnectedAsync(exception);
    }

    // Convierte los errores del juego en errores que le llegan al navegador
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

    private static List<PlayerDto> ToDtos(IEnumerable<Player> players) =>
        players.Select(p => new PlayerDto(p.Nickname)).ToList();
}