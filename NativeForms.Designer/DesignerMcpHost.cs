using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// <c>nativeforms-designer mcp</c>: serves one form to MCP clients without a window, over stdio or loopback HTTP.
/// Each change a client makes is saved at once, so the files on disk always show the last tool call. Logs go to
/// standard error; in stdio mode standard output carries only the protocol.
/// </summary>
internal static class DesignerMcpHost {
  /// <summary>Serves the form of <paramref name="commandLine"/> until the client disconnects (stdio) or <paramref name="cancellationToken"/> fires.</summary>
  /// <returns>The exit code: 0 when served, 1 when the form could not be opened or the port was taken.</returns>
  public static async Task<int> RunAsync(DesignerCommandLine commandLine, Stream input, Stream output, TextWriter log, CancellationToken cancellationToken = default) {
    ArgumentNullException.ThrowIfNull(commandLine);
    ArgumentNullException.ThrowIfNull(input);
    ArgumentNullException.ThrowIfNull(output);
    ArgumentNullException.ThrowIfNull(log);
    if (commandLine.Mcp == DesignerMcpMode.None || commandLine.File is not { } file) {
      await log.WriteLineAsync("mcp needs the form to serve: nativeforms-designer mcp <MyForm.cs>.");
      return 1;
    }

    DesignerSession session;
    try {
      session = DesignerSession.Open(file, commandLine.Project);
    } catch (DesignerException e) {
      await log.WriteLineAsync(e.Message);
      return 1;
    }

    using var rules = new DesignRuleEngine(session.Commands, settings: DesignRuleSettings.Load(session.Paths.DesignerFile));
    var server = CreateServer(session, rules);
    server.Executed += (_, result) => {
      if (!result.Changed)
        return;

      try {
        session.Save();
      } catch (DesignerException e) {
        log.WriteLine(e.Message);
      }
    };

    if (commandLine.Mcp == DesignerMcpMode.Stdio) {
      await log.WriteLineAsync($"Serving {session.DisplayName} over stdio.");
      try {
        await server.RunAsync(input, output, cancellationToken);
      } catch (OperationCanceledException) {
        // Stopped.
      }

      return 0;
    }

    await using var http = new DesignerMcpHttpServer(server, commandLine.McpPort);
    try {
      http.Start();
    } catch (System.Net.HttpListenerException e) {
      await log.WriteLineAsync($"Port {commandLine.McpPort} cannot be used: {e.Message}");
      return 1;
    }

    await log.WriteLineAsync($"Serving {session.DisplayName} at {http.Endpoint}");
    await log.WriteLineAsync($"Token: {http.Token}");
    await log.WriteLineAsync("Clients send it as a bearer token in the Authorization header. Press Ctrl+C to stop.");
    try {
      await Task.Delay(Timeout.Infinite, cancellationToken);
    } catch (OperationCanceledException) {
      // Stopped.
    }

    return 0;
  }

  /// <summary>The server over a session: its commands, rule findings, project and resource tables.</summary>
  internal static DesignerMcpServer CreateServer(DesignerSession session, DesignRuleEngine? rules) {
    ArgumentNullException.ThrowIfNull(session);
    return new(() => Source(session, rules));
  }

  internal static DesignerMcpSource Source(DesignerSession session, DesignRuleEngine? rules) {
    var folder = Path.GetDirectoryName(session.Paths.CodeFile) ?? ".";
    var name = Path.GetFileNameWithoutExtension(session.Paths.CodeFile);
    return new() {
      Commands = session.Commands,
      ProjectPath = session.Paths.Project,
      Findings = rules is null ? null : () => rules.Findings,
      Resources = DesignerMcpResource.ResxTables(folder, name),
    };
  }
}
