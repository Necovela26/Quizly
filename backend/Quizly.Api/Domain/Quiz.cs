namespace Quizly.Api.Domain;

public class Quiz
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Title { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Question> Questions { get; set; } = [];

    public string? OwnerId { get; set; }

    public bool IsPublic { get; set; }
}