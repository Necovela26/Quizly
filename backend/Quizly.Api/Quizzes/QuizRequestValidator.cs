namespace Quizly.Api.Quizzes;

public static class QuizRequestValidator
{
    public const int MaxQuestions = 50;
    public const int OptionsPerQuestion = 4;

    public static Dictionary<string, string[]> Validate(QuizRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        // Título
        if (string.IsNullOrWhiteSpace(request.Title))
            errors["title"] = ["El título es obligatorio."];
        else if (request.Title.Length > 100)
            errors["title"] = ["El título no puede superar los 100 caracteres."];

        // Descripción (opcional)
        if (request.Description?.Length > 500)
            errors["description"] = ["La descripción no puede superar los 500 caracteres."];

        // Número de preguntas
        var questions = request.Questions ?? [];

        if (questions.Count == 0)
            errors["questions"] = ["El quiz debe tener al menos una pregunta."];
        else if (questions.Count > MaxQuestions)
            errors["questions"] = [$"El quiz no puede tener más de {MaxQuestions} preguntas."];

        // Cada pregunta
        for (var i = 0; i < questions.Count; i++)
            ValidateQuestion(questions[i], $"questions[{i}]", errors);

        return errors;
    }

    private static void ValidateQuestion(QuestionRequest question, string key, Dictionary<string, string[]> errors)
    {
        // Texto de la pregunta
        if (string.IsNullOrWhiteSpace(question.Text))
            errors[$"{key}.text"] = ["La pregunta no puede estar vacía."];
        else if (question.Text.Length > 300)
            errors[$"{key}.text"] = ["La pregunta no puede superar los 300 caracteres."];

        // Tiempo
        if (question.TimeLimitSeconds is < 5 or > 120)
            errors[$"{key}.timeLimitSeconds"] = ["El tiempo debe estar entre 5 y 120 segundos."];

        // Opciones: exactamente 4 y solo una correcta
        var options = question.Options ?? [];

        if (options.Count != OptionsPerQuestion)
            errors[$"{key}.options"] = [$"Cada pregunta debe tener exactamente {OptionsPerQuestion} opciones."];
        else if (options.Count(o => o.IsCorrect) != 1)
            errors[$"{key}.options"] = ["Cada pregunta debe tener exactamente una opción correcta."];

        // Texto de cada opción
        for (var j = 0; j < options.Count; j++)
        {
            if (string.IsNullOrWhiteSpace(options[j].Text))
                errors[$"{key}.options[{j}].text"] = ["La opción no puede estar vacía."];
            else if (options[j].Text.Length > 150)
                errors[$"{key}.options[{j}].text"] = ["La opción no puede superar los 150 caracteres."];
        }
    }
}