using System.Collections.Immutable;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Hawkynt.NativeForms.Designer;

/// <summary>Source coordinates refer to the open editor buffer, including unsaved edits.</summary>
internal sealed record CodeDiagnostic(CodeDocument Document, string Severity, string Code, string Message, int Line, int Start, int Length);

internal sealed partial class DesignerWindow {
  private bool _diagnosticsEnabled;
  private CancellationTokenSource? _diagnosticRequest;
  private DesignerSession? _diagnosticSession;
  private DesignWorkspace? _diagnosticWorkspace;
  private CodeDiagnostic[] _diagnostics = [];

  public Task PendingDiagnostics { get; private set; } = Task.CompletedTask;

  public void EnableCodeDiagnostics() {
    if (_diagnosticsEnabled)
      return;
    _diagnosticsEnabled = true;
    this.CodeDocumentOpened += this.OnCodeOpened;
    this.ScheduleDiagnostics();
  }

  public void StopCodeDiagnostics() {
    _diagnosticsEnabled = false;
    this.CodeDocumentOpened -= this.OnCodeOpened;
    this.ScheduleDiagnostics();
    foreach (var icon in _severityIcons.Values)
      icon?.Dispose();
    _severityIcons.Clear();
  }

  private void OnCodeOpened(object? sender, CodeDocument document) => this.ScheduleDiagnostics();

  private void ScheduleDiagnostics() {
    _diagnosticRequest?.Cancel();
    _diagnosticRequest = null;
    if (_diagnostics.Length != 0) {
      foreach (var document in _diagnostics.Select(d => d.Document).Distinct()) {
        document.Editor.RemoveMarkers(static m => m.Tag is CodeDiagnostic);
        document.Editor.RemoveGutterMarkers(static m => m.Tag is CodeDiagnostic);
      }
      _diagnostics = [];
      this.RefreshErrorList();
    }

    var session = _diagnosticsEnabled && _codeDocuments.Count > 0 ? this.Session : null;
    if (_diagnosticSession != session) {
      _diagnosticWorkspace?.Dispose();
      _diagnosticWorkspace = null;
      _diagnosticSession = session;
    }
    if (session is null)
      return;

    _diagnosticRequest = new();
    this.PendingDiagnostics = this.CheckCodeAsync(session, _diagnosticRequest);
  }

  private async Task CheckCodeAsync(DesignerSession session, CancellationTokenSource request) {
    var token = request.Token;
    try {
      await Task.Delay(250, token);
      token.ThrowIfCancellationRequested();
      var paths = session.Paths;
      if (_diagnosticWorkspace is null) {
        var path = paths.Project ?? Path.GetDirectoryName(paths.DesignerFile)!;
        var options = new DesignWorkspaceOptions { UseMSBuild = _loadProjectCatalogs, Debounce = TimeSpan.Zero };
        var workspace = await Task.Run(() => DesignWorkspace.LoadAsync(path, options, token), token);
        if (token.IsCancellationRequested) {
          workspace.Dispose();
          return;
        }
        _diagnosticWorkspace = workspace;
      }

      // Include the other partial even when its tab is closed. It may have unsaved surface edits.
      var documents = _codeDocuments.ToArray();
      var designer = documents.FirstOrDefault(d => d.Kind == CodeDocumentKind.Designer);
      var code = documents.FirstOrDefault(d => d.Kind == CodeDocumentKind.CodeBehind);
      _diagnosticWorkspace.UpdateText(paths.DesignerFile, designer?.Editor.Text ?? CodeDocument.ToEditor(session.History.Text));
      if (code is not null || session.History.CodeBehind is not null)
        _diagnosticWorkspace.UpdateText(paths.CodeFile, code?.Editor.Text ?? CodeDocument.ToEditor(session.History.CodeBehind!));

      var project = _diagnosticWorkspace.Project;
      var results = await Task.Run(() => CollectDiagnosticsAsync(project, documents, token), token);
      token.ThrowIfCancellationRequested();
      _diagnostics = results;
      foreach (var item in results)
        MarkDiagnostic(item);
      this.RefreshErrorList();
    } catch (OperationCanceledException) when (token.IsCancellationRequested) {
      // A newer edit, another form or a closed tab superseded this compilation.
    } catch (Exception error) {
      if (!token.IsCancellationRequested)
        _status.Text = $"Live diagnostics unavailable: {error.Message}";
    } finally {
      if (_diagnosticRequest == request)
        _diagnosticRequest = null;
      request.Dispose();
    }
  }

  internal static async Task<CodeDiagnostic[]> CollectDiagnosticsAsync(Project project, CodeDocument[] documents, CancellationToken token) {
    if (await project.GetCompilationAsync(token).ConfigureAwait(false) is not { } compilation)
      return [];
    var analyzers = project.AnalyzerReferences.SelectMany(r => r.GetAnalyzers(LanguageNames.CSharp)).Distinct().ToImmutableArray();
    var diagnostics = analyzers.IsEmpty
      ? compilation.GetDiagnostics(token)
      : await compilation.WithAnalyzers(analyzers, project.AnalyzerOptions).GetAllDiagnosticsAsync(token).ConfigureAwait(false);

    var items = new List<CodeDiagnostic>();
    foreach (var diagnostic in diagnostics) {
      if (diagnostic.IsSuppressed || diagnostic.Severity == DiagnosticSeverity.Hidden || diagnostic.Location.SourceTree is not { } tree)
        continue;
      if (documents.FirstOrDefault(d => PathsEqual(d.FilePath, tree.FilePath)) is not { } document)
        continue;
      var span = diagnostic.Location.SourceSpan;
      var line = diagnostic.Location.GetLineSpan().StartLinePosition.Line;
      var severity = diagnostic.Severity == DiagnosticSeverity.Info ? "Suggestion" : diagnostic.Severity.ToString();
      items.Add(new(document, severity, diagnostic.Id, diagnostic.GetMessage(CultureInfo.InvariantCulture), line + 1, span.Start, span.Length));
    }
    return [.. items.OrderBy(i => i.Document.Kind).ThenBy(i => i.Start)];
  }

  private static void MarkDiagnostic(CodeDiagnostic item) {
    var editor = item.Document.Editor;
    editor.ShowMarkerMargin = true;
    var (kind, color) = item.Severity switch {
      "Error" => (GutterMarkerKind.Error, Color.Red),
      "Warning" => (GutterMarkerKind.Warning, Color.DarkOrange),
      _ => (GutterMarkerKind.Information, Color.DodgerBlue),
    };
    var marker = editor.AddMarker(item.Start, item.Length);
    var gutter = editor.AddGutterMarker(item.Line - 1, kind);
    marker.Tag = gutter.Tag = item;
    marker.Color = color;
    marker.ToolTipText = gutter.ToolTipText = $"{item.Code}: {item.Message}";
  }
}
