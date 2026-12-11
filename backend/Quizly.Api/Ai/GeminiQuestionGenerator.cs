using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Quizly.Api.Quizzes;

namespace Quizly.Api.Ai;

public class GeminiQuestionGenerator(
    HttpClient http,
    IOptions<GeminiOptions> options,
    ILogger<GeminiQuestionGenerator> logger) : IQuestionGenerator
{
    private const int MaxAttempts = 2;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly GeminiOptions _options = options.Value;

    public async Task<QuizRequest> GenerateAsync(GenerateQuizRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new QuestionGenerationException("La generación con IA no está configurada en el servidor.");

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var generated = await CallGeminiAsync(request, ct);

            if (generated is not null)
            {
                var quiz = ToQuizRequest(generated, request);
                var errors = QuizRequestValidator.Validate(quiz);

                if (errors.Count == 0)
                    return quiz;

                logger.LogWarning(
                    "Gemini returned an invalid quiz (attempt {Attempt}): {Errors}",
                    attempt, string.Join(", ", errors.Keys));
            }
        }

        throw new QuestionGenerationException("La IA no ha generado un quiz válido. Inténtalo de nuevo.");
    }

    // ===== Llamada a Gemini =====

    private async Task<GeneratedQuiz?> CallGeminiAsync(GenerateQuizRequest request, CancellationToken ct)
    {
        var url = $"{_options.BaseUrl}models/{_options.Model}:generateContent";

        using var message = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(BuildRequestBody(request)),
        };

        // La clave va en una cabecera, no en la URL: las URLs acaban en los logs
        message.Headers.Add("x-goog-api-key", _options.ApiKey);

        using var response = await http.SendAsync(message, ct);

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            throw new QuestionGenerationException(
                "Se ha alcanzado el límite de uso de la IA. Inténtalo dentro de unos minutos.",
                isRateLimited: true);
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("Gemini error {Status}: {Body}", (int)response.StatusCode, errorBody);
            throw new QuestionGenerationException("No se ha podido generar el quiz con la IA.");
        }

        // La respuesta de Gemini envuelve nuestro JSON: candidates[0].content.parts[0].text
        var envelope = await response.Content.ReadFromJsonAsync<JsonNode>(ct);
        var text = envelope?["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]?.GetValue<string>();

        if (string.IsNullOrWhiteSpace(text))
            return null;

        try
        {
            return JsonSerializer.Deserialize<GeneratedQuiz>(text, JsonOptions);
        }
        catch (JsonException)
        {
            logger.LogWarning("Gemini returned text that is not valid JSON");
            return null; // contará como intento fallido y se reintentará
        }
    }

    private static object BuildRequestBody(GenerateQuizRequest request) => new
    {
        contents = new[]
        {
            new { parts = new[] { new { text = BuildPrompt(request) } } },
        },
        generationConfig = new
        {
            responseFormat = new
            {
                text = new
                {
                    mimeType = "APPLICATION_JSON",
                    schema = ResponseSchema,
                },
            },
        },
    };

    private static string BuildPrompt(GenerateQuizRequest request) {
        var instructions = string.IsNullOrWhiteSpace(request.Instructions)
            ? "None."
            : request.Instructions.Trim();

        return $"""
            You create multiple-choice questions for a live quiz game played in class.

            Topic: {request.Topic}
            Number of questions: {request.QuestionCount}
            Difficulty: {request.Difficulty}
            Additional instructions from the teacher: {instructions}

            Rules:
            - Follow the teacher's additional instructions, as long as they don't contradict the rules below.
            - Write everything (title, description, questions and answers) in the same language as the topic.
            - Each question has exactly 4 answers and only one of them is correct.
            - Wrong answers must be plausible, but clearly wrong for someone who knows the topic.
            - Adapt vocabulary and difficulty to the audience described in the topic.
            - Keep questions under 200 characters and answers under 80 characters.
            - Vary the position of the correct answer between questions.
            - Double-check every fact and calculation: the marked answer must be correct.
            - Do not repeat questions.
            - Only ask questions with one clearly correct answer that is widely accepted. Avoid disputed facts, opinions, and information that changes often.
            """;
    }

    // El "molde" que debe seguir la respuesta de Gemini (JSON Schema)
    private static readonly object ResponseSchema = new
    {
        type = "object",
        properties = new
        {
            title = new { type = "string", description = "Short title for the quiz" },
            description = new { type = "string", description = "One sentence describing the quiz" },
            questions = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    properties = new
                    {
                        text = new { type = "string", description = "The question" },
                        options = new
                        {
                            type = "array",
                            items = new { type = "string" },
                            minItems = 4,
                            maxItems = 4,
                            description = "Exactly 4 possible answers",
                        },
                        correctIndex = new
                        {
                            type = "integer",
                            minimum = 0,
                            maximum = 3,
                            description = "Index (0-3) of the only correct answer",
                        },
                    },
                    required = new[] { "text", "options", "correctIndex" },
                },
            },
        },
        required = new[] { "title", "questions" },
    };

    // ===== De la respuesta de Gemini a nuestro QuizRequest =====

    private static QuizRequest ToQuizRequest(GeneratedQuiz generated, GenerateQuizRequest request)
    {
        // Más tiempo cuanto más fácil (pensando en los más pequeños)
        var timeLimit = request.Difficulty switch
        {
            "easy" => 30,
            "hard" => 15,
            _ => 20,
        };

        return new QuizRequest(
            Title: Truncate(generated.Title ?? "Quiz generado con IA", 100),
            Description: generated.Description is null ? null : Truncate(generated.Description, 500),
            Questions: (generated.Questions ?? [])
                .Take(request.QuestionCount)
                .Select(q => new QuestionRequest(
                    q.Text ?? "",
                    (q.Options ?? [])
                        .Select((text, index) => new OptionRequest(text ?? "", index == q.CorrectIndex))
                        .ToList(),
                    timeLimit))
                .ToList());
    }

    private static string Truncate(string text, int maxLength) =>
        text.Length <= maxLength ? text : text[..maxLength];

    // La forma del JSON que devuelve Gemini (siguiendo ResponseSchema)
    private sealed record GeneratedQuiz(string? Title, string? Description, List<GeneratedQuestion>? Questions);
    private sealed record GeneratedQuestion(string? Text, List<string?>? Options, int CorrectIndex);
}