using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Quizly.Api.Ai;

namespace Quizly.Tests.Ai;

public class GeminiQuestionGeneratorTests
{
    private static readonly GenerateQuizRequest Request =
        new("sumas con llevadas", QuestionCount: 3, Difficulty: "easy", Instructions: "Only two-digit numbers");

    // ===== Ayudantes =====

    private static GeminiQuestionGenerator CreateGenerator(StubHttpHandler handler, string apiKey = "test-key") =>
        new(
            new HttpClient(handler),
            Options.Create(new GeminiOptions { ApiKey = apiKey, Model = "test-model" }),
            NullLogger<GeminiQuestionGenerator>.Instance);

    // Envuelve un quiz igual que lo hace Gemini: candidates[0].content.parts[0].text
    private static HttpResponseMessage GeminiReturns(string text) => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text } } } } },
        }),
    };

    private static HttpResponseMessage GeminiReturns(object quiz) =>
        GeminiReturns(JsonSerializer.Serialize(quiz));

    private static object Question(string text, int correctIndex, int optionCount = 4) => new
    {
        text,
        options = Enumerable.Range(1, optionCount).Select(i => $"Opción {i}").ToArray(),
        correctIndex,
    };

    private static object Quiz(int questionCount, int optionCount = 4) => new
    {
        title = "Sumas con llevadas",
        description = "Repaso de sumas",
        questions = Enumerable.Range(1, questionCount)
            .Select(i => Question($"Pregunta {i}", correctIndex: 1, optionCount))
            .ToArray(),
    };

    // ===== Respuesta correcta =====

    [Fact]
    public async Task Builds_a_quiz_draft_from_the_Gemini_response()
    {
        var handler = new StubHttpHandler(GeminiReturns(Quiz(questionCount: 3)));

        var quiz = await CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None);

        Assert.Equal("Sumas con llevadas", quiz.Title);
        Assert.Equal(3, quiz.Questions.Count);

        var first = quiz.Questions[0];
        Assert.Equal(4, first.Options.Count);
        Assert.True(first.Options[1].IsCorrect);            // correctIndex = 1
        Assert.Single(first.Options, o => o.IsCorrect);
        Assert.Equal(30, first.TimeLimitSeconds);           // "easy" = 30 segundos
    }

    [Fact]
    public async Task Sends_the_key_in_a_header_and_the_topic_in_the_prompt()
    {
        var handler = new StubHttpHandler(GeminiReturns(Quiz(questionCount: 3)));

        await CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None);

        Assert.Equal("test-key", handler.ApiKeys[0]);
        Assert.Contains("models/test-model:generateContent", handler.Urls[0]!.ToString());
        Assert.DoesNotContain("test-key", handler.Urls[0]!.ToString());  // la clave nunca en la URL
        Assert.Contains("Only two-digit numbers", handler.Bodies[0]);
    }

    [Fact]
    public async Task Takes_only_the_requested_number_of_questions()
    {
        var handler = new StubHttpHandler(GeminiReturns(Quiz(questionCount: 5)));

        var quiz = await CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None);

        Assert.Equal(3, quiz.Questions.Count);
    }

    // ===== Respuestas no válidas =====

    [Fact]
    public async Task Retries_when_the_first_response_is_invalid()
    {
        var handler = new StubHttpHandler(
            GeminiReturns(Quiz(questionCount: 3, optionCount: 3)),  // 3 opciones: no válido
            GeminiReturns(Quiz(questionCount: 3)));                 // correcto

        var quiz = await CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None);

        Assert.Equal(3, quiz.Questions.Count);
        Assert.Equal(2, handler.Urls.Count);  // ha hecho dos llamadas
    }

    [Fact]
    public async Task Text_that_is_not_json_counts_as_a_failed_attempt()
    {
        var handler = new StubHttpHandler(
            GeminiReturns("Lo siento, no puedo ayudarte con eso."),
            GeminiReturns(Quiz(questionCount: 3)));

        var quiz = await CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None);

        Assert.Equal(3, quiz.Questions.Count);
    }

    [Fact]
    public async Task Gives_up_after_two_invalid_responses()
    {
        var handler = new StubHttpHandler(
            GeminiReturns(Quiz(questionCount: 3, optionCount: 2)),
            GeminiReturns(Quiz(questionCount: 3, optionCount: 2)));

        await Assert.ThrowsAsync<QuestionGenerationException>(() =>
            CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None));

        Assert.Equal(2, handler.Urls.Count);
    }

    // ===== Errores =====

    [Fact]
    public async Task Rate_limit_from_Gemini_is_reported()
    {
        var handler = new StubHttpHandler(new HttpResponseMessage(HttpStatusCode.TooManyRequests));

        var exception = await Assert.ThrowsAsync<QuestionGenerationException>(() =>
            CreateGenerator(handler).GenerateAsync(Request, CancellationToken.None));

        Assert.True(exception.IsRateLimited);
    }

    [Fact]
    public async Task Missing_api_key_fails_without_calling_Gemini()
    {
        var handler = new StubHttpHandler();

        await Assert.ThrowsAsync<QuestionGenerationException>(() =>
            CreateGenerator(handler, apiKey: "").GenerateAsync(Request, CancellationToken.None));

        Assert.Empty(handler.Urls);
    }
}