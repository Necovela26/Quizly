using Quizly.Api.Quizzes;

namespace Quizly.Tests.Quizzes;

public class QuizRequestValidatorTests
{
    // Un quiz válido que usamos como base en todos los tests
    private static QuizRequest ValidQuiz() => new(
        "Sumas con llevadas",
        null,
        [
            new QuestionRequest("27 + 15 = ?",
            [
                new("32", false),
                new("42", true),
                new("41", false),
                new("52", false),
            ]),
        ]);

    [Fact]
    public void Valid_quiz_has_no_errors()
    {
        // Arrange
        var request = ValidQuiz();

        // Act
        var errors = QuizRequestValidator.Validate(request);

        // Assert
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Title_is_required(string title)
    {
        var request = ValidQuiz() with { Title = title };

        var errors = QuizRequestValidator.Validate(request);

        Assert.Contains("title", errors.Keys);
    }

    [Fact]
    public void Quiz_must_have_at_least_one_question()
    {
        var request = ValidQuiz() with { Questions = [] };

        var errors = QuizRequestValidator.Validate(request);

        Assert.Contains("questions", errors.Keys);
    }

    [Fact]
    public void Question_must_have_four_options()
    {
        var request = ValidQuiz() with
        {
            Questions = [new QuestionRequest("2 + 2 = ?", [new("3", false), new("4", true), new("5", false)])],
        };

        var errors = QuizRequestValidator.Validate(request);

        Assert.Contains("questions[0].options", errors.Keys);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Question_must_have_exactly_one_correct_option(int correctCount)
    {
        var options = Enumerable.Range(0, 4)
            .Select(i => new OptionRequest($"Opción {i}", i < correctCount))
            .ToList();
        var request = ValidQuiz() with { Questions = [new QuestionRequest("Pregunta", options)] };

        var errors = QuizRequestValidator.Validate(request);

        Assert.Contains("questions[0].options", errors.Keys);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(121)]
    public void Time_limit_must_be_between_5_and_120_seconds(int seconds)
    {
        var question = ValidQuiz().Questions[0] with { TimeLimitSeconds = seconds };
        var request = ValidQuiz() with { Questions = [question] };

        var errors = QuizRequestValidator.Validate(request);

        Assert.Contains("questions[0].timeLimitSeconds", errors.Keys);
    }
}