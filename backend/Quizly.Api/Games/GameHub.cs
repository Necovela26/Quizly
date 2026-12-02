using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Data;

namespace Quizly.Api.Games;

public class GameHub(GameManager gameManager, QuizlyDbContext db) : Hub<IGameClient>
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

        return new GameCreatedResponse(session.Code, session.QuizTitle);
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

    // SignalR lo llama solo cuando alguien se desconecta
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var result = gameManager.Disconnect(Context.ConnectionId);

        if (result is not null)
        {
            var group = Clients.Group(GroupName(result.Session.Code));

            if (result.WasHost)
                await group.GameClosed("El anfitrión ha cerrado la partida.");
            else
                await group.PlayersChanged(ToDtos(result.Session.Players));
        }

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

    private static string GroupName(string code) => $"game-{code}";

    private static List<PlayerDto> ToDtos(IEnumerable<Player> players) =>
        players.Select(p => new PlayerDto(p.Nickname)).ToList();
}