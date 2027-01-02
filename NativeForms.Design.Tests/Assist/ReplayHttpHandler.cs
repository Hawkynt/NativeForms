using System.Net;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests.Assist;

/// <summary>
/// An HTTP handler that answers from recorded responses in order and keeps every request, so provider tests
/// run the real vendor SDK without a network.
/// </summary>
internal sealed class ReplayHttpHandler : HttpMessageHandler {
  private readonly Queue<(HttpStatusCode Status, string MediaType, string Body)> _responses = new();

  public List<(HttpMethod Method, Uri Uri, Dictionary<string, string> Headers, string Body)> Requests { get; } = [];

  public static string Fixture(string name) => File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "Assist", "Fixtures", name));

  public ReplayHttpHandler Respond(string body, string mediaType = "text/event-stream", HttpStatusCode status = HttpStatusCode.OK) {
    _responses.Enqueue((status, mediaType, body));
    return this;
  }

  public ReplayHttpHandler RespondWithFixture(string name) => this.Respond(Fixture(name), name.EndsWith(".json", StringComparison.Ordinal) ? "application/json" : "text/event-stream");

  public HttpClient Client() => new(this);

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
    var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var (name, values) in request.Headers)
      headers[name] = string.Join(",", values);

    var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
    this.Requests.Add((request.Method, request.RequestUri!, headers, body));
    if (!_responses.TryDequeue(out var response))
      throw new InvalidOperationException($"No recorded response left for {request.Method} {request.RequestUri}.");

    return new HttpResponseMessage(response.Status) {
      Content = new StringContent(response.Body, Encoding.UTF8, response.MediaType),
      RequestMessage = request,
    };
  }
}
