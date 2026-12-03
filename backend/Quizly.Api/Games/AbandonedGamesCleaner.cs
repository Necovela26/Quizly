using Microsoft.AspNetCore.SignalR;

namespace Quizly.Api.Games;

// Revisa cada pocos segundos si hay partidas cuyo host no ha vuelto
public class AbandonedGamesCleaner(
    GameManager gameManager,
    IHubContext<GameHub, IGameClient> hubContext,
    ILogger<AbandonedGamesCleaner> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var session in gameManager.CloseAbandonedGames(DateTime.UtcNow))
            {
                logger.LogInformation("Game {Code} closed: the host did not come back", session.Code);

                try
                {
                    await hubContext.Clients
                        .Group(GameHub.GroupName(session.Code))
                        .GameClosed("El anfitrión se ha desconectado y no ha vuelto.");
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error notifying the closing of game {Code}", session.Code);
                }
            }
        }
    }
}