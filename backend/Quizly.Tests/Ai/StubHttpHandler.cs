namespace Quizly.Tests.Ai;

// Un "falso servidor": devuelve las respuestas que le preparamos, en orden,
// y apunta las peticiones que recibe para poder comprobarlas después
internal sealed class StubHttpHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> _responses = new(responses);

    public List<Uri?> Urls { get; } = [];
    public List<string?> ApiKeys { get; } = [];
    public List<string> Bodies { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Urls.Add(request.RequestUri);
        ApiKeys.Add(request.Headers.TryGetValues("x-goog-api-key", out var values) ? values.First() : null);
        Bodies.Add(request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken));

        return _responses.Dequeue();
    }
}