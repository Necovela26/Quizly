namespace Quizly.Api.Games;

// Cada pocos segundos:
// - cierra las partidas cuyo host no ha vuelto
// - quita de las salas de espera a los jugadores que no han vuelto
public class AbandonedGamesCleaner(
    GameManager gameManager,
    GameNotifier notifier,
    ILogger<AbandonedGamesCleaner> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = DateTime.UtcNow;

            foreach (var session in gameManager.CloseAbandonedGames(now))
            {
                logger.LogInformation("Game {Code} closed: the host did not come back", session.Code);
                await NotifySafely(session, () =>
                    notifier.GameClosed(session, "El anfitrión se ha desconectado y no ha vuelto."));
            }

            foreach (var session in gameManager.RemoveAbandonedPlayers(now))
            {
                await NotifySafely(session, () => notifier.PlayersChanged(session));
            }
        }
    }

    // Un fallo al avisar a una partida no debe parar el proceso para las demás
    private async Task NotifySafely(GameSession session, Func<Task> notify)
    {
        try
        {
            await notify();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error notifying game {Code}", session.Code);
        }
    }
}