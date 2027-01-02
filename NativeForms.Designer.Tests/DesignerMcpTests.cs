using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Design;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#250: <c>nativeforms-designer mcp</c> and Tools &gt; Serve over MCP.</summary>
[TestFixture]
internal sealed class DesignerMcpTests {
  private static Dictionary<string, object?> SetText(string value) => new() { ["component"] = "okButton", ["property"] = "Text", ["value"] = value };

  private static int FreePort() {
    using var probe = new TcpListener(IPAddress.Loopback, 0);
    probe.Start();
    return ((IPEndPoint)probe.LocalEndpoint).Port;
  }

  [Test]
  public void Given_Mcp_Then_StdioIsTheDefault()
    => Assert.That(DesignerCommandLine.Parse(["mcp", "MainForm.cs"]), Is.EqualTo(new DesignerCommandLine("MainForm.cs", null, false, null, Mcp: DesignerMcpMode.Stdio)));

  [Test]
  public void Given_McpHttp_Then_ThePortAndProjectAreRead()
    => Assert.That(DesignerCommandLine.Parse(["mcp", "--http", "8765", "MainForm.cs", "--project", "App.csproj"]),
      Is.EqualTo(new DesignerCommandLine("MainForm.cs", "App.csproj", false, null, Mcp: DesignerMcpMode.Http, McpPort: 8765)));

  [TestCase(new[] { "mcp" }, "mcp needs the form")]
  [TestCase(new[] { "mcp", "--http", "MainForm.cs" }, "--http needs a port")]
  [TestCase(new[] { "mcp", "--http", "0", "MainForm.cs" }, "--http needs a port")]
  [TestCase(new[] { "mcp", "--stdio", "--http", "80", "MainForm.cs" }, "either --stdio or --http")]
  [TestCase(new[] { "mcp", "--smoke", "MainForm.cs" }, "--smoke cannot")]
  [TestCase(new[] { "--http", "80", "MainForm.cs" }, "Unknown option '--http'")]
  public void Given_BadMcpArguments_Then_TheyAreRefused(string[] args, string error)
    => Assert.That(DesignerCommandLine.Parse(args).Error, Does.Contain(error));

  [Test]
  public void Given_Mcp_Then_AResxFormIsNotOpenedInTheResourceEditor()
    => Assert.That(DesignerCommandLine.Parse(["mcp", "Strings.resx"]).Resources, Is.False);

  [Test]
  public void Given_TheUsage_Then_TheRedactorLeavesItWhole()   // the designer's console output passes the redactor
    => Assert.That(new SecretRedactor().Redact(DesignerCommandLine.Usage), Is.EqualTo(DesignerCommandLine.Usage));

  [Test]
  public async Task Given_TheHeadlessStdioServer_Then_AChangeIsSavedAndTheResourceTableIsListed() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var resx = ResxDocument.CreateEmpty();
    resx.SetValue("Greeting", "Hello");
    resx.Save(scratch.File("MainForm.resx"));

    var toServer = new AnonymousPipeServerStream(PipeDirection.Out);
    var serverIn = new AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle);
    var toClient = new AnonymousPipeServerStream(PipeDirection.Out);
    var clientIn = new AnonymousPipeClientStream(PipeDirection.In, toClient.ClientSafePipeHandle);
    using var log = new StringWriter();
    using var stop = new CancellationTokenSource(TimeSpan.FromMinutes(1));
    var host = DesignerMcpHost.RunAsync(DesignerCommandLine.Parse(["mcp", "--stdio", designer]), serverIn, toClient, log, stop.Token);

    CallToolResult result;
    IList<McpClientResource> resources;
    string table;
    await using (var client = await McpClient.CreateAsync(new StreamClientTransport(toServer, clientIn, null), new() { ClientInfo = new() { Name = "headless-test", Version = "1" } })) {
      result = await client.CallToolAsync("property.set", SetText("Save"));
      resources = await client.ListResourcesAsync();
      table = string.Concat((await client.ReadResourceAsync("nativeforms://resources/MainForm.resx")).Contents.OfType<TextResourceContents>().Select(c => c.Text));
    }

    await toServer.DisposeAsync();
    var exit = await host;
    Assert.Multiple(() => {
      Assert.That(result.IsError, Is.Not.True);
      Assert.That(File.ReadAllText(designer), Does.Contain("this.okButton.Text = \"Save\";"), "saved at once");
      Assert.That(resources.Select(r => r.Uri), Does.Contain("nativeforms://resources/MainForm.resx"));
      Assert.That(JsonNode.Parse(table)!["entries"]![0]!["value"]!.GetValue<string>(), Is.EqualTo("Hello"));
      Assert.That(log.ToString(), Does.Contain("Serving MainForm.Designer.cs over stdio."));
      Assert.That(exit, Is.Zero);
    });

    foreach (var stream in new Stream[] { serverIn, toClient, clientIn })
      await stream.DisposeAsync();
  }

  [Test]
  public async Task Given_AMissingForm_Then_TheHeadlessServerExitsWithAnError() {
    using var log = new StringWriter();
    var exit = await DesignerMcpHost.RunAsync(DesignerCommandLine.Parse(["mcp", "Nowhere/Missing.cs"]), Stream.Null, Stream.Null, log);
    Assert.Multiple(() => {
      Assert.That(exit, Is.EqualTo(1));
      Assert.That(log.ToString(), Is.Not.Empty);
    });
  }

  [Test]
  public async Task Given_ServeOverMcp_When_AClientChangesTheForm_Then_TheChangeWaitsForApprovalAndIsAnUndoStep() {
    using var scratch = new ScratchFolder();
    var window = new DesignerWindow(new NoPrompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    window.Open(scratch.MainForm());
    window.Mcp.Port = FreePort();
    Form? shown = null;
    window.Mcp.ShowWindow = f => shown = f;   // no message loop in this test: the view is answered directly

    await window.ToggleMcpAsync();
    Assert.That(window.ServeMcpMenu.Checked, Is.True);
    var http = window.Mcp.Http!;
    Assert.That(window.StatusText, Does.StartWith("Serving over MCP at " + http.Endpoint));

    var transport = new HttpClientTransport(new() {
      Endpoint = http.Endpoint,
      TransportMode = HttpTransportMode.StreamableHttp,
      AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + http.Token },
    }, null);
    await using (var client = await McpClient.CreateAsync(transport, new() { ClientInfo = new() { Name = "designer-test", Version = "1" } })) {
      var call = client.CallToolAsync("property.set", SetText("Save")).AsTask();
      var waited = 0;
      while (window.Mcp.ApprovalView?.Current is null && waited < 10000) {
        await Task.Delay(20);
        waited += 20;
      }

      var view = window.Mcp.ApprovalView!;
      Assert.That(view.Current!.Origin, Is.EqualTo("MCP: designer-test"));
      Assert.That(shown, Is.Not.Null.And.Property("Text").EqualTo("Approve changes - NativeForms Designer"));
      Assert.That(window.Session!.History.Text, Does.Not.Contain("\"Save\""), "nothing changes before Apply");
      view.Answer(AssistantApprovalChoice.Apply);
      var result = await call;
      Assert.Multiple(() => {
        Assert.That(result.IsError, Is.Not.True);
        Assert.That(window.Session!.History.Text, Does.Contain("this.okButton.Text = \"Save\";"));
        Assert.That(window.Session.IsDirty, Is.True, "in-app changes are not saved behind the user's back");
        Assert.That(window.Mcp.Gate!.Activity.Entries.Single().Origin, Is.EqualTo("MCP: designer-test"));
      });
    }

    window.Surface!.Undo();
    Assert.That(window.Session!.History.Text, Does.Not.Contain("\"Save\""));
    await window.ToggleMcpAsync();
    Assert.Multiple(() => {
      Assert.That(window.Mcp.IsServing, Is.False);
      Assert.That(window.ServeMcpMenu.Checked, Is.False);
    });
  }

  private sealed class NoPrompts : IDesignerPrompts {
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;

    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;

    public string? AskOpenFile() => null;

    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;

    public string? AskSaveAsFile(string current) => null;

    public void ShowError(string message) => Assert.Fail(message);
  }
}
