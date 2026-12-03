namespace Quizly.Api.Games;

public static class Scoring
{
    public const int MaxPoints = 1000;

    // Acertar al instante = 1000 puntos
    // Acertar en el último segundo = 500 puntos
    // Fallar = 0 puntos
    public static int Calculate(bool isCorrect, TimeSpan elapsed, TimeSpan timeLimit)
    {
        if (!isCorrect)
            return 0;

        // Qué parte del tiempo se ha gastado: 0 = nada, 1 = todo
        var fractionUsed = Math.Clamp(elapsed / timeLimit, 0, 1);

        return (int)Math.Round(MaxPoints * (1 - fractionUsed / 2));
    }
}