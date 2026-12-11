using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Hawkynt.NativeForms.Design.Tests.Assist;

[TestFixture]
public sealed class DesignerMcpServerTests {
  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, codeBehind: "partial class Editor { }", designerFileName: "Editor.Designer.cs", codeFileName: "Editor.cs");

  private static Dictionary<string, object?> SetText(string value) => new() { ["component"] = "button1", ["property"] = "Text", ["value"] = value };

  private static string Text(CallToolResult result) => string.Concat(result.Content.OfType<TextContentBlock>().Select(t => t.Text));

  // The server on one end of two in-memory pipes, the SDK's client on the other: the stdio transport without a process.
  private sealed class Connection : IAsyncDisposable {
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _run;
    private readonly Stream[] _streams;

    private Connection(McpClient client, Task run, Stream[] streams, CancellationTokenSource stop) {
      this.Client = client;
      _run = run;
      _streams = streams;
      _stop = stop;
    }

    public McpClient Client { get; }

    public static async Task<Connection> OpenAsync(DesignerMcpServer server) {
      var toServer = new AnonymousPipeServerStream(PipeDirection.Out);
      var serverIn = new AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle);
      var toClient = new AnonymousPipeServerStream(PipeDirection.Out);
      var clientIn = new AnonymousPipeClientStream(PipeDirection.In, toClient.ClientSafePipeHandle);
      var stop = new CancellationTokenSource();
      var run = server.RunAsync(serverIn, toClient, stop.Token);
      var client = await McpClient.CreateAsync(new StreamClientTransport(toServer, clientIn, null), new() { ClientInfo = new() { Name = "test-client", Version = "1" } });
      return new(client, run, [toServer, serverIn, toClient, clientIn], stop);
    }

    public async ValueTask DisposeAsync() {
      await this.Client.DisposeAsync();
      await _stop.CancelAsync();
      try {
        await _run;
      } catch (Exception e) when (e is OperationCanceledException or IOException) {
        // Ended.
      }

      foreach (var stream in _streams)
        await stream.DisposeAsync();

      _stop.Dispose();
    }
  }

  [Test]
  public async Task Given_AClient_Then_TheToolsAreTheCommandsWithTheirSchemas() {
    var session = Session();
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(session.Commands));

    var tools = await connection.Client.ListToolsAsync();
    var set = tools.Single(t => t.Name == "property.set");
    Assert.Multiple(() => {
      Assert.That(tools.Select(t => t.Name), Is.EquivalentTo(session.Commands.All.Select(c => c.Name)));
      Assert.That(JsonNode.Parse(set.JsonSchema.GetRawText())!.ToJsonString(), Is.EqualTo(session.Commands.Find("property.set")!.Arguments.ToJsonString()));
      Assert.That(set.Description, Is.EqualTo(session.Commands.Find("property.set")!.Description));
      Assert.That(connection.Client.ServerInfo?.Name, Is.EqualTo("nativeforms-designer"));
    });
  }

  [Test]
  public async Task Given_APropertySetCall_Then_TheDocumentChangesAndOneUndoRevertsIt() {
    var session = Session();
    var before = session.History.Text;
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(session.Commands));

    var result = await connection.Client.CallToolAsync("property.set", SetText("Cancel"));
    Assert.Multiple(() => {
      Assert.That(result.IsError, Is.Not.True, Text(result));
      Assert.That(JsonNode.Parse(Text(result))!["changed"]!.GetValue<bool>());
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
    });

    Assert.That(session.History.Undo());
    Assert.That(session.History.Text, Is.EqualTo(before));
  }

  [Test]
  public async Task Given_InvalidInput_Then_TheResultIsASchemaErrorAndNothingChanges() {
    var session = Session();
    var before = session.History.Text;
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(session.Commands));

    var missing = await connection.Client.CallToolAsync("property.set", new Dictionary<string, object?> { ["component"] = "button1" });
    var unknown = await connection.Client.CallToolAsync("no.such.command", new Dictionary<string, object?>());
    Assert.Multiple(() => {
      Assert.That(missing.IsError, Is.True);
      Assert.That(Text(missing), Does.StartWith("The input does not match the tool's schema:").And.Contain("property"));
      Assert.That(unknown.IsError, Is.True);
      Assert.That(Text(unknown), Is.EqualTo("There is no tool 'no.such.command'."));
      Assert.That(session.History.Text, Is.EqualTo(before));
    });
  }

  [Test]
  public async Task Given_TheResources_Then_TheyListAndRead() {
    var session = Session();
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(() => new DesignerMcpSource {
      Commands = session.Commands,
      ProjectPath = "App.csproj",
      Findings = () => session.Rules.Findings,
      Resources = [new("nativeforms://resources/Editor.resx", "Editor.resx", "application/xml", "The form's resources.", () => "<root />")],
    }));

    var resources = await connection.Client.ListResourcesAsync();
    async Task<string> Read(string uri) => string.Concat((await connection.Client.ReadResourceAsync(uri)).Contents.OfType<TextResourceContents>().Select(c => c.Text));

    var document = JsonNode.Parse(await Read("nativeforms://form/document"))!;
    var project = JsonNode.Parse(await Read("nativeforms://project"))!;
    Assert.Multiple(async () => {
      Assert.That(resources.Select(r => r.Uri), Is.EquivalentTo(new[] {
        "nativeforms://project", "nativeforms://form/document", "nativeforms://form/designer", "nativeforms://form/code",
        "nativeforms://form/diagnostics", "nativeforms://commands", "nativeforms://resources/Editor.resx" }));
      Assert.That(await Read("nativeforms://form/designer"), Is.EqualTo(session.History.Text));
      Assert.That(await Read("nativeforms://form/code"), Is.EqualTo("partial class Editor { }"));
      Assert.That(await Read("nativeforms://resources/Editor.resx"), Is.EqualTo("<root />"));
      Assert.That(document["components"]!.AsArray().Select(c => c!["name"]!.GetValue<string>()), Does.Contain("button1"));
      Assert.That(project["project"]!.GetValue<string>(), Is.EqualTo("App.csproj"));
      Assert.That(project["designerFile"]!.GetValue<string>(), Is.EqualTo("Editor.Designer.cs"));
      Assert.That(JsonNode.Parse(await Read("nativeforms://form/diagnostics")), Is.InstanceOf<JsonArray>());
    });

    Assert.ThrowsAsync<McpProtocolException>(async () => await connection.Client.ReadResourceAsync("nativeforms://nothing"));
  }

  [Test]
  public async Task Given_TheApprovalGate_When_TheUserSkips_Then_NothingChangesAndTheLogNamesTheClient() {
    var session = Session();
    var before = session.History.Text;
    var gate = new AssistantApprovalGate(session.Commands) { Ask = (_, _) => ValueTask.FromResult(AssistantApprovalChoice.Skip) };
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(session.Commands) { Approval = gate });

    var skipped = await connection.Client.CallToolAsync("property.set", SetText("Cancel"));
    gate.Ask = (_, _) => ValueTask.FromResult(AssistantApprovalChoice.Apply);
    var applied = await connection.Client.CallToolAsync("property.set", SetText("Apply"));
    Assert.Multiple(() => {
      Assert.That(skipped.IsError, Is.True);
      Assert.That(Text(skipped), Is.EqualTo("The user declined this change."));
      Assert.That(applied.IsError, Is.Not.True);
      Assert.That(session.History.Text, Is.Not.EqualTo(before).And.Contain("\"Apply\""));
      Assert.That(gate.Activity.Entries.Select(e => (e.Origin, e.Outcome)), Is.EqualTo(new[] { ("MCP: test-client", "declined"), ("MCP: test-client", "applied") }));
    });
  }

  [Test]
  public async Task Given_NoOpenForm_Then_ThereAreNoToolsAndCallsSaySo() {
    await using var connection = await Connection.OpenAsync(new DesignerMcpServer(() => null));
    var tools = await connection.Client.ListToolsAsync();
    var result = await connection.Client.CallToolAsync("property.set", SetText("x"));
    Assert.Multiple(() => {
      Assert.That(tools, Is.Empty);
      Assert.That(Text(result), Is.EqualTo("No form is open in the designer."));
    });
  }

  [Test]
  public async Task Given_AUiContext_Then_CommandsRunOnIt() {
    var session = Session();
    using var context = new SingleThreadContext();
    var server = new DesignerMcpServer(session.Commands) { Context = context };
    int? thread = null;
    server.Executed += (_, _) => thread = Environment.CurrentManagedThreadId;
    await using var connection = await Connection.OpenAsync(server);

    await connection.Client.CallToolAsync("property.set", SetText("Cancel"));
    Assert.That(thread, Is.EqualTo(context.ThreadId));
  }

  // A context that runs posted work on one dedicated thread, as a UI thread does.
  private sealed class SingleThreadContext : SynchronizationContext, IDisposable {
    private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback, object?)> _queue = [];
    private readonly Thread _thread;

    public SingleThreadContext() {
      _thread = new(() => {
        SetSynchronizationContext(this);
        foreach (var (callback, state) in _queue.GetConsumingEnumerable())
          callback(state);
      }) { IsBackground = true };
      _thread.Start();
    }

    public int ThreadId => _thread.ManagedThreadId;

    public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

    public void Dispose() {
      _queue.CompleteAdding();
      _thread.Join();
      _queue.Dispose();
    }
  }
}

[TestFixture]
public sealed class DesignerMcpHttpServerTests {
  private static int FreePort() {
    using var probe = new TcpListener(IPAddress.Loopback, 0);
    probe.Start();
    return ((IPEndPoint)probe.LocalEndpoint).Port;
  }

  private static DesignSession Session() => DesignSession.Open(InspectorSamples.Editor, designerFileName: "Editor.Designer.cs");

  private static StringContent Initialize() => new("""
    {"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"raw","version":"1"}}}
    """, Encoding.UTF8, "application/json");

  private static HttpRequestMessage Post(Uri endpoint, string? token) {
    var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = Initialize() };
    request.Headers.Accept.ParseAdd("application/json");
    request.Headers.Accept.ParseAdd("text/event-stream");
    if (token is not null)
      request.Headers.Authorization = new("Bearer", token);

    return request;
  }

  [Test]
  public async Task Given_TheToken_Then_TheSdkClientListsToolsAndChangesTheForm() {
    var session = Session();
    await using var http = new DesignerMcpHttpServer(new DesignerMcpServer(session.Commands), FreePort());
    http.Start();

    var transport = new HttpClientTransport(new() {
      Endpoint = http.Endpoint,
      TransportMode = HttpTransportMode.StreamableHttp,
      AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + http.Token },
    }, null);
    await using (var client = await McpClient.CreateAsync(transport, new() { ClientInfo = new() { Name = "http-client", Version = "1" } })) {
      var tools = await client.ListToolsAsync();
      var result = await client.CallToolAsync("property.set", new Dictionary<string, object?> { ["component"] = "button1", ["property"] = "Text", ["value"] = "Cancel" });
      Assert.Multiple(() => {
        Assert.That(tools.Select(t => t.Name), Is.EquivalentTo(session.Commands.All.Select(c => c.Name)));
        Assert.That(result.IsError, Is.Not.True);
        Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Cancel\";"));
        Assert.That(http.SessionCount, Is.EqualTo(1));
      });
    }

    Assert.That(http.Endpoint.Host, Is.EqualTo("127.0.0.1"), "loopback only");
  }

  [TestCase(null)]
  [TestCase("wrong-token")]
  public async Task Given_NoOrAWrongToken_Then_TheRequestIsRefused(string? token) {
    await using var http = new DesignerMcpHttpServer(new DesignerMcpServer(Session().Commands), FreePort());
    http.Start();
    using var client = new HttpClient();

    using var response = await client.SendAsync(Post(http.Endpoint, token));
    Assert.Multiple(() => {
      Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
      Assert.That(response.Headers.WwwAuthenticate.ToString(), Is.EqualTo("Bearer"));
      Assert.That(http.SessionCount, Is.Zero, "no session without the token");
    });
  }

  [Test]
  public async Task Given_AForeignOriginOrHost_Then_TheRequestIsRefused() {
    await using var http = new DesignerMcpHttpServer(new DesignerMcpServer(Session().Commands), FreePort());
    http.Start();
    using var client = new HttpClient();

    var fromPage = Post(http.Endpoint, http.Token);
    fromPage.Headers.Add("Origin", "https://attacker.example");
    using var origin = await client.SendAsync(fromPage);

    var rebound = Post(http.Endpoint, http.Token);
    rebound.Headers.Host = "attacker.example";
    using var host = await client.SendAsync(rebound);
    Assert.Multiple(() => {
      Assert.That(origin.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
      Assert.That((int)host.StatusCode, Is.InRange(400, 404), "the listener (no prefix matches) or the host check refuses another Host");
      Assert.That(http.SessionCount, Is.Zero);
    });
  }

  [Test]
  public async Task Given_TheToken_Then_InitializeOpensASessionAndOtherRequestsNeedIt() {
    await using var http = new DesignerMcpHttpServer(new DesignerMcpServer(Session().Commands), FreePort());
    http.Start();
    using var client = new HttpClient();

    using var initialized = await client.SendAsync(Post(http.Endpoint, http.Token));
    var body = await initialized.Content.ReadAsStringAsync();

    var list = new HttpRequestMessage(HttpMethod.Post, http.Endpoint) { Content = new StringContent("""{"jsonrpc":"2.0","id":2,"method":"tools/list"}""", Encoding.UTF8, "application/json") };
    list.Headers.Authorization = new("Bearer", http.Token);
    list.Headers.Accept.ParseAdd("application/json");
    list.Headers.Accept.ParseAdd("text/event-stream");
    using var withoutSession = await client.SendAsync(list);
    Assert.Multiple(() => {
      Assert.That(initialized.StatusCode, Is.EqualTo(HttpStatusCode.OK));
      Assert.That(initialized.Headers.GetValues("Mcp-Session-Id").Single(), Has.Length.EqualTo(32));
      Assert.That(body, Does.Contain("nativeforms-designer"));
      Assert.That(withoutSession.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    });
  }
}
