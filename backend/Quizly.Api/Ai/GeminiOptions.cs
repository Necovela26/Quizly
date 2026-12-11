namespace Quizly.Api.Ai;

// La sección "Gemini" de la configuración, como una clase
public class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "gemini-3.5-flash";
    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta/";

    // Segundos que esperamos a Gemini en cada intento
    public int TimeoutSeconds { get; set; } = 90;
}