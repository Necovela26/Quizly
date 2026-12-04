using Quizly.Api.Ai;

namespace Quizly.Tests.Ai;

public class GenerateQuizRequestValidatorTests
{
    private static readonly GenerateQuizRequest Valid = new("sumas con llevadas");

    [Fact]
    public void Valid_request_has_no_errors()
    {
        Assert.Empty(GenerateQuizRequestValidator.Validate(Valid));
    }

    [Fact]
    public void Topic_is_required()
    {
        var errors = GenerateQuizRequestValidator.Validate(Valid with { Topic = "  " });

        Assert.Contains("topic", errors.Keys);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(16)]
    public void Question_count_must_be_between_3_and_15(int count)
    {
        var errors = GenerateQuizRequestValidator.Validate(Valid with { QuestionCount = count });

        Assert.Contains("questionCount", errors.Keys);
    }

    [Fact]
    public void Difficulty_must_be_a_known_value()
    {
        var errors = GenerateQuizRequestValidator.Validate(Valid with { Difficulty = "extreme" });

        Assert.Contains("difficulty", errors.Keys);
    }

    [Fact]
    public void Instructions_cannot_be_longer_than_500_characters()
    {
        var errors = GenerateQuizRequestValidator.Validate(Valid with { Instructions = new string('a', 501) });

        Assert.Contains("instructions", errors.Keys);
    }
}