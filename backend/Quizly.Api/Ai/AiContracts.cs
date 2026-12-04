using Quizly.Api.Quizzes;

namespace Quizly.Api.Ai;

// Lo que envía el editor para generar un quiz
// Lo que envía el editor para generar un quiz
public record GenerateQuizRequest(
    string Topic,
    int QuestionCount = 10,
    string Difficulty = "medium",
    string? Instructions = null);

public static class GenerateQuizRequestValidator
{
    public static readonly string[] Difficulties = ["easy", "medium", "hard"];

    public static Dictionary<string, string[]> Validate(GenerateQuizRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Topic))
            errors["topic"] = ["Escribe de qué quieres el quiz."];
        else if (request.Topic.Length > 200)
            errors["topic"] = ["El tema no puede superar los 200 caracteres."];

        if (request.QuestionCount is < 3 or > 15)
            errors["questionCount"] = ["Elige entre 3 y 15 preguntas."];

        if (!Difficulties.Contains(request.Difficulty))
            errors["difficulty"] = ["Dificultad no válida."];

        if (request.Instructions?.Length > 500)
            errors["instructions"] = ["Las indicaciones no pueden superar los 500 caracteres."];


        return errors;
    }
}

// Cualquier generador de preguntas (Gemini hoy, otro mañana, uno falso en los tests)
public interface IQuestionGenerator
{
    Task<QuizRequest> GenerateAsync(GenerateQuizRequest request, CancellationToken ct);
}

public class QuestionGenerationException(string message, bool isRateLimited = false) : Exception(message)
{
    // true si el proveedor nos ha dicho "has superado el límite de uso"
    public bool IsRateLimited { get; } = isRateLimited;
}