using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Serves a <see cref="DesignerMcpServer"/> over the MCP Streamable HTTP transport at
/// <c>http://127.0.0.1:&lt;port&gt;/mcp</c>. It listens on the loopback address only, so no other host can reach it,
/// and every request needs the per-session token as <c>Authorization: Bearer &lt;token&gt;</c>. Requests whose
/// <c>Host</c> or <c>Origin</c> names another host are refused, so a web page cannot reach it through DNS
/// rebinding. Each client gets its own MCP session (<c>Mcp-Session-Id</c>).
/// </summary>
/// <example>
/// <code>
/// await using var http = new DesignerMcpHttpServer(server, port: 8765);
/// http.Start();
/// Console.Error.WriteLine($"{http.Endpoint}  token {http.Token}");
/// </code>
/// </example>
public sealed class DesignerMcpHttpServer : IAsyncDisposable {
  private const string SessionHeader = "Mcp-Session-Id";

  private readonly DesignerMcpServer _server;
  private readonly HttpListener _listener = new();
  private readonly ConcurrentDictionary<string, Session> _sessions = new(StringComparer.Ordinal);
  private readonly CancellationTokenSource _stop = new();
  private readonly byte[] _token;
  private Task? _loop;

  /// <summary>Creates the host; nothing listens until <see cref="Start"/>.</summary>
  /// <param name="server">The server to serve.</param>
  /// <param name="port">The loopback port.</param>
  /// <param name="token">The token clients must send, or <see langword="null"/> for a new random one.</param>
  public DesignerMcpHttpServer(DesignerMcpServer server, int port, string? token = null) {
    ArgumentNullException.ThrowIfNull(server);
    ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
    _server = server;
    this.Port = port;
    this.Token = string.IsNullOrEmpty(token) ? NewToken() : token;
    _token = Encoding.UTF8.GetBytes(this.Token);
    _listener.Prefixes.Add($"http://127.0.0.1:{port}/mcp/");
  }

  /// <summary>The port.</summary>
  public int Port { get; }

  /// <summary>The endpoint clients connect to.</summary>
  public Uri Endpoint => new($"http://127.0.0.1:{this.Port}/mcp");

  /// <summary>The token clients send as <c>Authorization: Bearer &lt;token&gt;</c>.</summary>
  public string Token { get; }

  /// <summary>Whether it listens.</summary>
  public bool IsListening => _listener.IsListening;

  /// <summary>How many MCP sessions are open.</summary>
  public int SessionCount => _sessions.Count;

  /// <summary>A new random token: 32 bytes, base64url.</summary>
  public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

  /// <summary>Starts listening.</summary>
  /// <exception cref="HttpListenerException">The port is taken.</exception>
  public void Start() {
    ObjectDisposedException.ThrowIf(_stop.IsCancellationRequested, this);
    _listener.Start();
    _loop = Task.Run(this.AcceptAsync);
  }

  /// <summary>Stops listening and ends every session.</summary>
  public async ValueTask DisposeAsync() {
    if (_stop.IsCancellationRequested)
      return;

    await _stop.CancelAsync();
    if (_listener.IsListening)
      _listener.Stop();

    _listener.Close();
    if (_loop is { } loop)
      await loop.ConfigureAwait(false);

    foreach (var id in _sessions.Keys.ToList())
      if (_sessions.TryRemove(id, out var session))
        await session.DisposeAsync();

    _stop.Dispose();
  }

  private async Task AcceptAsync() {
    while (!_stop.IsCancellationRequested) {
      HttpListenerContext context;
      try {
        context = await _listener.GetContextAsync().ConfigureAwait(false);
      } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) {
        return;
      }

      _ = Task.Run(() => this.HandleAsync(context));
    }
  }

  private async Task HandleAsync(HttpListenerContext context) {
    var request = context.Request;
    var response = context.Response;
    try {
      if (Refusal(request, _token) is { } refusal) {
        await RespondAsync(response, refusal.Status, refusal.Message, refusal.Status == HttpStatusCode.Unauthorized);
        return;
      }

      switch (request.HttpMethod) {
        case "POST":
          await this.PostAsync(request, response);
          break;
        case "GET":
          await this.GetAsync(request, response);
          break;
        case "DELETE":
          if (request.Headers[SessionHeader] is { } id && _sessions.TryRemove(id, out var ended)) {
            await ended.DisposeAsync();
            await RespondAsync(response, HttpStatusCode.OK, null);
          } else
            await RespondAsync(response, HttpStatusCode.NotFound, "Unknown session.");

          break;
        default:
          response.AddHeader("Allow", "GET, POST, DELETE");
          await RespondAsync(response, HttpStatusCode.MethodNotAllowed, "Use GET, POST or DELETE.");
          break;
      }
    } catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException or OperationCanceledException) {
      // The client went away.
    } finally {
      try {
        response.Close();
      } catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) {
        // Already closed.
      }
    }
  }

  private async Task PostAsync(HttpListenerRequest request, HttpListenerResponse response) {
    JsonRpcMessage? message;
    try {
      message = await JsonSerializer.DeserializeAsync(request.InputStream, McpJsonUtilities.DefaultOptions.GetTypeInfo<JsonRpcMessage>(), _stop.Token);
    } catch (JsonException e) {
      await RespondAsync(response, HttpStatusCode.BadRequest, "The body is not a JSON-RPC message: " + e.Message);
      return;
    }

    if (message is null) {
      await RespondAsync(response, HttpStatusCode.BadRequest, "The body is empty.");
      return;
    }

    Session? session;
    if (request.Headers[SessionHeader] is { } id) {
      if (!_sessions.TryGetValue(id, out session)) {
        await RespondAsync(response, HttpStatusCode.NotFound, "Unknown session; initialize a new one.");
        return;
      }
    } else if (message is JsonRpcRequest { Method: RequestMethods.Initialize }) {
      session = new(_server.CreateOptions(), _stop.Token);
      _sessions[session.Id] = session;
    } else {
      await RespondAsync(response, HttpStatusCode.BadRequest, $"A request other than initialize needs the {SessionHeader} header.");
      return;
    }

    response.AddHeader(SessionHeader, session.Id);
    response.ContentType = "text/event-stream";
    response.AddHeader("Cache-Control", "no-cache");
    response.SendChunked = true;
    var wrote = await session.Transport.HandlePostRequestAsync(message, response.OutputStream, _stop.Token);
    if (!wrote) {
      response.SendChunked = false;
      response.ContentType = null;
      response.StatusCode = (int)HttpStatusCode.Accepted;
      response.ContentLength64 = 0;
    }
  }

  private async Task GetAsync(HttpListenerRequest request, HttpListenerResponse response) {
    if (request.Headers[SessionHeader] is not { } id || !_sessions.TryGetValue(id, out var session)) {
      await RespondAsync(response, HttpStatusCode.NotFound, "Unknown session.");
      return;
    }

    response.AddHeader(SessionHeader, session.Id);
    response.ContentType = "text/event-stream";
    response.AddHeader("Cache-Control", "no-cache");
    response.SendChunked = true;
    await response.OutputStream.FlushAsync(session.Ending);
    await session.Transport.HandleGetRequestAsync(response.OutputStream, session.Ending);
  }

  // Why a request is refused before it reaches MCP, or null: another host, a foreign web origin, no or a wrong token.
  internal static (HttpStatusCode Status, string Message)? Refusal(HttpListenerRequest request, byte[] token) {
    if (!IsLoopbackHost(request.Url?.Host))
      return (HttpStatusCode.Forbidden, "Only local clients may connect.");

    if (request.Headers["Origin"] is { Length: > 0 } origin && !(Uri.TryCreate(origin, UriKind.Absolute, out var originUri) && IsLoopbackHost(originUri.Host)))
      return (HttpStatusCode.Forbidden, "Requests from web pages of other hosts are refused.");

    var authorization = request.Headers["Authorization"];
    if (authorization is null || !authorization.StartsWith("Bearer ", StringComparison.Ordinal)
        || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(authorization["Bearer ".Length..].Trim()), token))
      return (HttpStatusCode.Unauthorized, "A valid session token is required (Authorization: Bearer <token>).");

    return null;
  }

  private static bool IsLoopbackHost(string? host)
    => host is "localhost" || (host is { } h && IPAddress.TryParse(h.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));

  private static async Task RespondAsync(HttpListenerResponse response, HttpStatusCode status, string? message, bool challenge = false) {
    response.StatusCode = (int)status;
    if (challenge)
      response.AddHeader("WWW-Authenticate", "Bearer");

    if (message is null) {
      response.ContentLength64 = 0;
      return;
    }

    var body = Encoding.UTF8.GetBytes(message);
    response.ContentType = "text/plain; charset=utf-8";
    response.ContentLength64 = body.Length;
    await response.OutputStream.WriteAsync(body);
  }

  // One client's MCP session: its transport and the server running on it.
  private sealed class Session : IAsyncDisposable {
    private readonly CancellationTokenSource _end;
    private readonly McpServer _server;
    private readonly Task _run;

    public Session(McpServerOptions options, CancellationToken stop) {
      _end = CancellationTokenSource.CreateLinkedTokenSource(stop);
      this.Id = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
      this.Transport = new StreamableHttpServerTransport(null) { SessionId = this.Id };
      _server = McpServer.Create(this.Transport, options);
      _run = _server.RunAsync(_end.Token);
    }

    public string Id { get; }

    public StreamableHttpServerTransport Transport { get; }

    public CancellationToken Ending => _end.Token;

    public async ValueTask DisposeAsync() {
      await _end.CancelAsync();
      try {
        await _run.ConfigureAwait(false);
      } catch (OperationCanceledException) {
        // Ended.
      }

      await _server.DisposeAsync();
      await this.Transport.DisposeAsync();
      _end.Dispose();
    }
  }
}
