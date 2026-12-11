namespace Quizly.Api.Quizzes;

// ===== Lo que RECIBE la API (crear o editar un quiz) =====

public record QuizRequest(
    string Title,
    string? Description,
    List<QuestionRequest> Questions,
    bool IsPublic = false);

public record QuestionRequest(
    string Text,
    List<OptionRequest> Options,
    int TimeLimitSeconds = 20);

public record OptionRequest(
    string Text,
    bool IsCorrect);

// ===== Lo que DEVUELVE la API =====

// Para la lista de quizzes: solo un resumen
public record QuizSummaryResponse(
    Guid Id,
    string Title,
    string? Description,
    int QuestionCount,
    DateTime CreatedAt,
    bool IsPublic,
    bool IsOfficial,
    bool CanEdit);

// Para ver un quiz completo
public record QuizResponse(
    Guid Id,
    string Title,
    string? Description,
    DateTime CreatedAt,
    List<QuestionResponse> Questions,
    bool IsPublic,
    bool CanEdit);

public record QuestionResponse(
    Guid Id,
    string Text,
    int TimeLimitSeconds,
    List<OptionResponse> Options);

public record OptionResponse(
    Guid Id,
    string Text,
    bool IsCorrect);