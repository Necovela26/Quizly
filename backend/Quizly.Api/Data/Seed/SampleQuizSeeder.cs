using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Quizly.Api.Domain;

namespace Quizly.Api.Data.Seed;

public static class SampleQuizSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(DbContext context, CancellationToken cancellationToken)
    {
        // Solo si la base de datos está vacía
        if (await context.Set<Quiz>().AnyAsync(cancellationToken))
            return;

        var path = Path.Combine(AppContext.BaseDirectory, "Data", "Seed", "sample-quizzes.json");
        await using var stream = File.OpenRead(path);

        var samples = await JsonSerializer.DeserializeAsync<List<SampleQuiz>>(
            stream, JsonOptions, cancellationToken) ?? [];

        context.Set<Quiz>().AddRange(samples.Select(ToEntity));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static Quiz ToEntity(SampleQuiz sample) => new()
    {
        Title = sample.Title,
        Description = sample.Description,
        IsPublic = true,
        Questions = sample.Questions.Select((question, questionIndex) => new Question
        {
            Text = question.Text,
            Order = questionIndex,
            Options = question.Options.Select((text, optionIndex) => new AnswerOption
            {
                Text = text,
                Order = optionIndex,
                IsCorrect = optionIndex == question.CorrectIndex,
            }).ToList(),
        }).ToList(),
    };

    // Formato del JSON (más sencillo que las entidades)
    private sealed record SampleQuiz(string Title, string? Description, List<SampleQuestion> Questions);
    private sealed record SampleQuestion(string Text, List<string> Options, int CorrectIndex);
}