namespace Quizly.Api.Games;

// Termina las preguntas cuando se les acaba el tiempo
public class QuestionTimer(
    GameManager gameManager,
    GameNotifier notifier,
    ILogger<QuestionTimer> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CheckInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var (session, results) in gameManager.EndExpiredQuestions(DateTime.UtcNow))
            {
                try
                {
                    await notifier.QuestionEnded(session, results);
                }
                catch (Exception ex)
                {
                    // Un fallo al avisar a una partida no debe parar el temporizador de las demás
                    logger.LogError(ex, "Error notifying the end of a question in game {Code}", session.Code);
                }
            }
        }
    }
}