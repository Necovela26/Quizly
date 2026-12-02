namespace Quizly.Api.Domain;

public class Question
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid QuizId { get; set; }
    public required string Text { get; set; }
    public int Order { get; set; }
    public int TimeLimitSeconds { get; set; } = 20;

    public List<AnswerOption> Options { get; set; } = [];
}