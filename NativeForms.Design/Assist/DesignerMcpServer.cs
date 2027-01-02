using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Hawkynt.NativeForms.Design;

/// <summary>A resource the MCP server offers besides the built-in ones (a resource table, a project file).</summary>
/// <param name="Uri">Its URI (<c>nativeforms://resources/Strings.resx</c>).</param>
/// <param name="Name">A short name.</param>
/// <param name="MimeType">The content's MIME type.</param>
/// <param name="Description">What it is, for the client.</param>
/// <param name="Read">Reads its current text, or <see langword="null"/> when it is gone.</param>
public sealed record DesignerMcpResource(string Uri, string Name, string MimeType, string Description, Func<string?> Read) {
  /// <summary>
  /// The resource tables of a form: its <c>.resx</c> file and the culture files next to it (<c>MyForm.resx</c>,
  /// <c>MyForm.de.resx</c>), each as JSON with its entries' names, kinds, values and comments. Binary values are
  /// listed without their bytes.
  /// </summary>
  /// <param name="directory">The form's folder.</param>
  /// <param name="formName">The form's base name (<c>MyForm</c>).</param>
  public static IReadOnlyList<DesignerMcpResource> ResxTables(string directory, string formName) {
    ArgumentNullException.ThrowIfNull(directory);
    ArgumentNullException.ThrowIfNull(formName);
    if (!System.IO.Directory.Exists(directory))
      return [];

    List<DesignerMcpResource> tables = [];
    foreach (var set in ResxCultureSet.Discover(directory).Where(s => string.Equals(s.BaseName, formName, StringComparison.OrdinalIgnoreCase))) {
      List<(string? Culture, string Path)> files = [];
      if (set.NeutralPath is { } neutral)
        files.Add((null, neutral));

      files.AddRange(set.Cultures.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => ((string?)c.Key, c.Value)));
      foreach (var (culture, path) in files) {
        var name = System.IO.Path.GetFileName(path);
        tables.Add(new(DesignerMcpServer.Scheme + "resources/" + name, name, "application/json",
          culture is null ? "The form's neutral resource table." : $"The form's resource table for culture '{culture}'.",
          () => Table(path, culture)));
      }
    }

    return tables;
  }

  private static string? Table(string path, string? culture) {
    if (!System.IO.File.Exists(path))
      return null;

    var document = ResxDocument.Load(path);
    var entries = new JsonArray();
    foreach (var entry in document.Entries)
      entries.Add(new JsonObject {
        ["name"] = entry.Name,
        ["kind"] = entry.Kind.ToString(),
        ["value"] = entry.Kind is ResxValueKind.ByteArray or ResxValueKind.Serialized ? null : entry.Value,
        ["comment"] = entry.Comment,
      });

    return new JsonObject { ["file"] = System.IO.Path.GetFileName(path), ["culture"] = culture, ["entries"] = entries }.ToJsonString();
  }
}

/// <summary>What the MCP server serves: the commands of the open form and what the host adds.</summary>
public sealed class DesignerMcpSource {
  /// <summary>The open form's command layer; the tools are its commands.</summary>
  public required DesignerCommands Commands { get; init; }

  /// <summary>The project file, or <see langword="null"/>.</summary>
  public string? ProjectPath { get; init; }

  /// <summary>The rule findings of the form, or <see langword="null"/> when the host runs no rules.</summary>
  public Func<IReadOnlyList<DesignFinding>>? Findings { get; init; }

  /// <summary>More resources (the form's resource tables).</summary>
  public IReadOnlyList<DesignerMcpResource> Resources { get; init; } = [];
}

/// <summary>
/// The designer as a Model Context Protocol server, on the official MCP C# SDK: one tool per designer command, with
/// the command's argument schema as its input schema, and the open form as resources. Tool calls are validated
/// against the schema, reviewed by <see cref="Approval"/> (the approval gate when the in-app session is served) and
/// run through the command layer, so each change is an undo step. Serve it over stdio with <see cref="RunAsync"/>
/// or over HTTP with <see cref="DesignerMcpHttpServer"/>.
/// </summary>
/// <example>
/// <code>
/// var server = new DesignerMcpServer(() => new DesignerMcpSource { Commands = session.Commands });
/// await server.RunAsync(Console.OpenStandardInput(), Console.OpenStandardOutput(), cancellationToken);
/// </code>
/// </example>
public sealed class DesignerMcpServer {
  /// <summary>The URI scheme of the built-in resources.</summary>
  public const string Scheme = "nativeforms://";

  private const string ProjectUri = Scheme + "project";
  private const string DocumentUri = Scheme + "form/document";
  private const string DesignerUri = Scheme + "form/designer";
  private const string CodeUri = Scheme + "form/code";
  private const string DiagnosticsUri = Scheme + "form/diagnostics";
  private const string CommandsUri = Scheme + "commands";

  private readonly Func<DesignerMcpSource?> _source;
  private readonly SemaphoreSlim _serial = new(1, 1);

  /// <summary>Serves what <paramref name="source"/> returns at each request (the open form, or <see langword="null"/> when none is).</summary>
  public DesignerMcpServer(Func<DesignerMcpSource?> source) {
    ArgumentNullException.ThrowIfNull(source);
    _source = source;
  }

  /// <summary>Serves one form's commands.</summary>
  public DesignerMcpServer(DesignerCommands commands) : this(() => new DesignerMcpSource { Commands = commands }) => ArgumentNullException.ThrowIfNull(commands);

  /// <summary>Reviews each tool call before it runs; <see cref="AssistantApprovals.RunAll"/> by default (headless).</summary>
  public IAssistantApproval Approval { get; set; } = AssistantApprovals.RunAll;

  /// <summary>
  /// Where commands run: the UI thread's context when the in-app session is served, or <see langword="null"/> to
  /// run them on the calling thread (headless).
  /// </summary>
  public SynchronizationContext? Context { get; set; }

  /// <summary>The version the server reports.</summary>
  public string Version { get; set; } = "1.0";

  /// <summary>Raised after a tool call ran a command (headless hosts save then).</summary>
  public event EventHandler<DesignerCommandResult>? Executed;

  /// <summary>Serves one client over a pair of streams (stdio) until it disconnects or <paramref name="cancellationToken"/> fires.</summary>
  public async Task RunAsync(Stream input, Stream output, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(input);
    ArgumentNullException.ThrowIfNull(output);
    await using var transport = new StreamServerTransport(input, output, "nativeforms-designer");
    await using var server = McpServer.Create(transport, this.CreateOptions());
    await server.RunAsync(cancellationToken);
  }

  /// <summary>The SDK options with this server's handlers: what a transport host passes to <see cref="McpServer.Create"/>.</summary>
  public McpServerOptions CreateOptions() => new() {
    ServerInfo = new() { Name = "nativeforms-designer", Title = "NativeForms Designer", Version = this.Version },
    ServerInstructions = "Tools are the NativeForms designer's commands: each changes the open form as one undoable step. "
      + "Read nativeforms://form/document for the components and their properties before changing them.",
    Capabilities = new() { Tools = new() { ListChanged = false }, Resources = new() { ListChanged = false } },
    Handlers = new() {
      ListToolsHandler = (_, _) => ValueTask.FromResult(this.ListTools()),
      CallToolHandler = (context, cancellationToken) => this.CallToolAsync(context.Params, context.Server.ClientInfo?.Name, cancellationToken),
      ListResourcesHandler = (_, _) => ValueTask.FromResult(this.ListResources()),
      ReadResourceHandler = (context, _) => ValueTask.FromResult(this.ReadResource(context.Params?.Uri)),
    },
  };

  private DesignerMcpSource Source => _source() ?? throw new McpProtocolException("No form is open in the designer.", McpErrorCode.InvalidRequest);

  #region Tools

  private ListToolsResult ListTools() {
    var source = _source();
    return new() {
      Tools = source is null ? [] : [.. source.Commands.All.OrderBy(c => c.Name, StringComparer.Ordinal).Select(c => new Tool {
        Name = c.Name,
        Title = c.Title,
        Description = c.Description,
        InputSchema = Element(c.Arguments),
      })],
    };
  }

  /// <summary>Runs one tool call: validation, review, execution; internal for tests without a transport.</summary>
  internal async ValueTask<CallToolResult> CallToolAsync(CallToolRequestParams? request, string? client, CancellationToken cancellationToken) {
    if (request is null)
      return Error("The call names no tool.");

    var source = _source();
    if (source is null)
      return Error("No form is open in the designer.");

    var commands = source.Commands;
    var command = commands.Find(request.Name);
    if (command is null)
      return Error($"There is no tool '{request.Name}'.");

    var input = new JsonObject();
    if (request.Arguments is { } arguments)
      foreach (var (name, value) in arguments)
        input[name] = JsonNode.Parse(value.GetRawText());

    var errors = DesignerSchema.Validate(command.Arguments, input);
    if (errors.Count > 0)
      return Error("The input does not match the tool's schema: " + string.Join("; ", errors.Select(e => e.ToString())));

    var origin = "MCP: " + (string.IsNullOrWhiteSpace(client) ? "client" : client);
    var call = new ChatToolCall("mcp-" + Guid.NewGuid().ToString("N"), request.Name, input.ToJsonString());
    try {
      return await this.ExecuteAsync(commands, command, input, call, origin, cancellationToken);
    } catch (Exception e) when (e is not OperationCanceledException) {
      // The SDK would answer only "An error occurred"; the client should hear why.
      return Error($"The designer could not run '{command.Name}': {e.Message}");
    }
  }

  private Task<CallToolResult> ExecuteAsync(DesignerCommands commands, DesignerCommand command, JsonObject input, ChatToolCall call, string origin, CancellationToken cancellationToken)
    => this.OnContextAsync(async () => {
      using var scope = DesignerCommandOrigin.Use(origin);
      var decision = await this.Approval.ReviewAsync(new(call, command, input, call.Id), cancellationToken);
      if (decision == AssistantToolDecision.Decline)
        return Error("The user declined this change.");

      DesignerCommandResult result;
      try {
        result = commands.Execute(command.Name, input);
      } catch (DesignerCommandException e) {
        return Error(e.Message);
      }

      if (result.Error is { } error)
        return Error(error);

      this.Executed?.Invoke(this, result);
      return Success(result);
    });

  private static CallToolResult Success(DesignerCommandResult result) {
    var payload = (JsonObject)result.Result.DeepClone();
    List<ContentBlock> content = [];
    if (payload["png"]?.GetValue<string>() is { } png) {
      payload.Remove("png");
      content.Add(ImageContentBlock.FromBytes(Convert.FromBase64String(png), "image/png"));
    }

    var text = new JsonObject { ["changed"] = result.Changed, ["result"] = payload };
    content.Insert(0, new TextContentBlock { Text = text.ToJsonString() });
    return new() { Content = content, StructuredContent = Element(text), IsError = false };
  }

  private static CallToolResult Error(string message) => new() {
    Content = [new TextContentBlock { Text = message }],
    IsError = true,
  };

  #endregion

  #region Resources

  private ListResourcesResult ListResources() {
    var source = _source();
    if (source is null)
      return new() { Resources = [] };

    var commands = source.Commands;
    List<Resource> resources = [
      new() { Uri = ProjectUri, Name = "project", MimeType = "application/json", Description = "The open project and form: files, root type, undo state." },
      new() { Uri = DocumentUri, Name = "document", MimeType = "application/json", Description = "The form's components with their types, parents, properties and events." },
      new() { Uri = DesignerUri, Name = commands.DesignerFileName, MimeType = "text/x-csharp", Description = "The form's .Designer.cs text." },
    ];
    if (commands.History.CodeBehind is not null)
      resources.Add(new() { Uri = CodeUri, Name = commands.CodeFileName, MimeType = "text/x-csharp", Description = "The form's code-behind." });

    resources.Add(new() { Uri = DiagnosticsUri, Name = "diagnostics", MimeType = "application/json", Description = "Problems in the designer file and the design rules' findings." });
    resources.Add(new() { Uri = CommandsUri, Name = "commands", MimeType = "application/json", Description = "The designer commands with their argument and result schemas." });
    resources.AddRange(source.Resources.Select(r => new Resource { Uri = r.Uri, Name = r.Name, MimeType = r.MimeType, Description = r.Description }));
    return new() { Resources = resources };
  }

  /// <summary>Reads one resource; internal for tests without a transport.</summary>
  internal ReadResourceResult ReadResource(string? uri) {
    var source = this.Source;
    var commands = source.Commands;
    var history = commands.History;
    var (mime, text) = uri switch {
      ProjectUri => ("application/json", Project(source).ToJsonString()),
      DocumentUri => ("application/json", Document(history.Document).ToJsonString()),
      DesignerUri => ("text/x-csharp", history.Text),
      CodeUri when history.CodeBehind is { } code => ("text/x-csharp", code),
      DiagnosticsUri => ("application/json", Diagnostics(source).ToJsonString()),
      CommandsUri => ("application/json", commands.Describe().ToJsonString()),
      _ => source.Resources.FirstOrDefault(r => r.Uri == uri) is { } extra && extra.Read() is { } content
        ? (extra.MimeType, content)
        : throw new McpProtocolException($"There is no resource '{uri}'.", McpErrorCode.ResourceNotFound),
    };
    return new() { Contents = [new TextResourceContents { Uri = uri!, MimeType = mime, Text = text }] };
  }

  private static JsonObject Project(DesignerMcpSource source) {
    var commands = source.Commands;
    var history = commands.History;
    return new() {
      ["project"] = source.ProjectPath,
      ["designerFile"] = commands.DesignerFileName,
      ["codeFile"] = history.CodeBehind is null ? null : commands.CodeFileName,
      ["rootType"] = history.Document.RootType,
      ["canUndo"] = history.CanUndo,
      ["canRedo"] = history.CanRedo,
    };
  }

  private static JsonObject Document(DesignDocument document) {
    var components = new JsonArray();
    foreach (var component in document.Components) {
      var properties = new JsonObject();
      foreach (var property in component.Properties)
        properties[property.Name] = property.Value.Code;

      var events = new JsonObject();
      foreach (var e in component.Events)
        events[e.Name] = e.Handler;

      components.Add(new JsonObject {
        ["name"] = component.Name,
        ["type"] = component.TypeName,
        ["parent"] = component.Parent?.Name,
        ["properties"] = properties,
        ["events"] = events,
      });
    }

    return new() { ["rootType"] = document.RootType, ["components"] = components };
  }

  private static JsonArray Diagnostics(DesignerMcpSource source) {
    var list = new JsonArray();
    foreach (var d in source.Commands.History.Document.Diagnostics)
      list.Add(new JsonObject {
        ["source"] = "designer file",
        ["id"] = d.Id,
        ["severity"] = d.IsError ? "error" : "warning",
        ["message"] = d.Message,
        ["line"] = d.Line,
        ["column"] = d.Column,
      });

    foreach (var f in source.Findings?.Invoke() ?? [])
      list.Add(new JsonObject {
        ["source"] = "rule",
        ["id"] = f.RuleId,
        ["severity"] = f.Severity.ToString().ToLowerInvariant(),
        ["component"] = f.Component,
        ["property"] = f.Property,
        ["message"] = f.Message,
      });

    return list;
  }

  #endregion

  // Runs on the UI thread when there is one: commands touch the document the window shows.
  // Without one, calls run one at a time: HTTP clients call concurrently, and the history is not thread-safe.
  private async Task<T> OnContextAsync<T>(Func<Task<T>> work) {
    var context = this.Context;
    if (context is null) {
      await _serial.WaitAsync();
      try {
        return await work();
      } finally {
        _serial.Release();
      }
    }

    if (SynchronizationContext.Current == context)
      return await work();

    var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
    context.Post(async _ => {
      try {
        done.SetResult(await work());
      } catch (Exception e) {
        done.SetException(e);
      }
    }, null);
    return await done.Task;
  }

  private static JsonElement Element(JsonNode node) {
    using var document = JsonDocument.Parse(node.ToJsonString());
    return document.RootElement.Clone();
  }
}
