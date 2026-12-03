using Quizly.Api.Games;

namespace Quizly.Tests.Games;

public class ScoringTests
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(20);

    [Fact]
    public void Wrong_answer_gets_zero_points()
    {
        var points = Scoring.Calculate(isCorrect: false, TimeSpan.FromSeconds(1), TimeLimit);

        Assert.Equal(0, points);
    }

    [Theory]
    [InlineData(0, 1000)]   // al instante: máximo
    [InlineData(2, 950)]
    [InlineData(10, 750)]   // a mitad de tiempo
    [InlineData(20, 500)]   // en el último segundo: mínimo para un acierto
    [InlineData(25, 500)]   // nunca menos de 500 si aciertas
    [InlineData(-1, 1000)]  // nunca más de 1000
    public void Correct_answer_gets_more_points_the_faster_it_is(double elapsedSeconds, int expectedPoints)
    {
        var points = Scoring.Calculate(isCorrect: true, TimeSpan.FromSeconds(elapsedSeconds), TimeLimit);

        Assert.Equal(expectedPoints, points);
    }
}