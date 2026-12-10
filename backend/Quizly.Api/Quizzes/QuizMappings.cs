using Quizly.Api.Domain;

namespace Quizly.Api.Quizzes;

public static class QuizMappings
{
    // ===== Contrato → Entidad =====

    public static Quiz ToEntity(this QuizRequest request) => new()
    {
        Title = request.Title.Trim(),
        Description = NormalizeDescription(request.Description),
        IsPublic = request.IsPublic,
        Questions = request.ToQuestions(),
    };

    public static List<Question> ToQuestions(this QuizRequest request, Guid quizId = default) =>
        request.Questions.Select((question, questionIndex) => new Question
        {
            QuizId = quizId,
            Text = question.Text.Trim(),
            Order = questionIndex,
            TimeLimitSeconds = question.TimeLimitSeconds,
            Options = question.Options.Select((option, optionIndex) => new AnswerOption
            {
                Text = option.Text.Trim(),
                IsCorrect = option.IsCorrect,
                Order = optionIndex,
            }).ToList(),
        }).ToList();

    // ===== Entidad → Contrato =====

    public static QuizResponse ToResponse(this Quiz quiz, string userId) =>
        quiz.ToResponse(quiz.Questions, userId);

    public static QuizResponse ToResponse(this Quiz quiz, IEnumerable<Question> questions, string userId) => new(
        quiz.Id,
        quiz.Title,
        quiz.Description,
        quiz.CreatedAt,
        questions.OrderBy(q => q.Order).Select(q => new QuestionResponse(
            q.Id,
            q.Text,
            q.TimeLimitSeconds,
            q.Options.OrderBy(o => o.Order)
                     .Select(o => new OptionResponse(o.Id, o.Text, o.IsCorrect))
                     .ToList()
        )).ToList(),
        quiz.IsPublic,
        QuizAccess.CanEdit(quiz, userId));

    // Si la descripción viene vacía o con espacios, se guarda como null
    public static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}