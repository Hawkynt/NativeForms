using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

internal sealed partial class DesignerWindow {
  private bool _startingRename;

  private void HookRename(CodeDocument document) {
    var chord = false;
    var swallow = false;
    document.Editor.KeyDown += (_, e) => {
      if (e.KeyCode is Keys.None or Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
        return;

      var ctrlR = e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.R;
      var start = ctrlR && chord || !e.Control && !e.Shift && !e.Alt && e.KeyCode == Keys.F2;
      chord = ctrlR && !chord;
      swallow = ctrlR;
      if (start || ctrlR)
        e.Handled = true;
      if (start)
        _ = this.StartCodeRenameAsync(document);
    };
    document.Editor.KeyPress += (_, e) => {
      if (swallow && (char.ToUpperInvariant(e.KeyChar) == 'R' || char.IsControl(e.KeyChar)))
        e.Handled = true;
      swallow = false;
    };
  }

  /// <summary>Load the project on demand so the rename sees both current buffers and fresh files on disk.</summary>
  internal async Task<bool> StartCodeRenameAsync(CodeDocument document) {
    if (_startingRename || this.Session is not { } session || document.Editor.ReadOnly ||
        this.BrokenDesignerDocument is not null || _codeDocuments.Any(d => d.Editor.LinkedEditActive || d.RenameServices?.PendingRename.IsCompleted == false))
      return false;

    document.EndRename();
    _startingRename = true;
    var paths = session.Paths;
    var history = session.History;
    var designer = history.Text;
    var code = history.CodeBehind;
    var position = document.Editor.SelectionStart;
    try {
      _status.Text = "Finding references…";
      var project = paths.Project ?? Path.GetDirectoryName(paths.DesignerFile)!;
      var workspace = await Task.Run(() => DesignWorkspace.LoadAsync(project, new() { UseMSBuild = _loadProjectCatalogs }));
      if (this.Session != session || !_codeDocuments.Contains(document) || paths != session.Paths ||
          history.Text != designer || history.CodeBehind != code || document.Editor.SelectionStart != position) {
        workspace.Dispose();
        return false;
      }

      workspace.UpdateText(paths.DesignerFile, designer);
      if (code is not null)
        workspace.UpdateText(paths.CodeFile, code);
      var services = DesignCodeServices.ForRename(document.Editor, workspace, document.FilePath);
      document.RenameServices = services;
      services.Renamed += (_, result) => {
        if (document.RenameServices != services || this.Session != session)
          return;

        document.EndRename();
        try {
          if (!result.Succeeded)
            throw new DesignerException(string.Join(Environment.NewLine, result.Conflicts));
          if (paths != session.Paths || history.Text != designer || history.CodeBehind != code || this.BrokenDesignerDocument is not null)
            throw new DesignerException("The form changed during rename. Please try again.");

          this.ApplyCodeRename(session, result);
        } catch (Exception e) when (IsRenameError(e)) {
          _prompts.ShowError(e.Message);
        } finally {
          this.SyncEditors();
          this.UpdateState();
        }
      };
      if (await services.StartRenameAsync()) {
        _status.Text = "Type the new name. Enter writes the project files. Escape cancels.";
        return true;
      }

      document.EndRename();
      _status.Text = "Choose a symbol declared in the project.";
    } catch (Exception e) when (IsRenameError(e)) {
      document.EndRename();
      _prompts.ShowError(e.Message);
    } finally {
      _startingRename = false;
    }

    return false;
  }

  private static bool IsRenameError(Exception e) => e is DesignerException or IOException or UnauthorizedAccessException
    or InvalidOperationException or ArgumentException or FormatException or System.Xml.XmlException;

  private void ApplyCodeRename(DesignerSession session, DesignRenameResult result) {
    var history = session.History;
    var paths = session.Paths;
    var saved = session.SavedTexts;
    var designer = history.Text;
    var code = history.CodeBehind;
    var editsDesigner = result.Files.TryGetValue(paths.DesignerFile, out var designerResult);
    var editsCode = result.Files.TryGetValue(paths.CodeFile, out var codeResult);
    if (editsDesigner) {
      designer = designerResult!.ReplaceLineEndings(CodeDocument.LineEndingOf(designer));
      var updated = DesignDocument.Parse(designer);
      var name = result.NewName.TrimStart('@');
      if (history.Document.Header.Name == result.OldName && updated.Header.Name == name)
        designer = CodeBehind.RenameFormMetadata(designer, updated.Header, result.OldName);
      else if (history.Document.FindComponent(result.OldName) is not null && updated.FindComponent(name) is not null)
        designer = CodeBehind.Rename(history.Text, history.Document.Header, result.OldName, name, designerExtras: true);
    }
    if (editsCode)
      code = codeResult!.ReplaceLineEndings(CodeDocument.LineEndingOf(code ?? ""));

    var files = new RenameFiles(session, result, designer, code);
    history.ReplaceFiles($"Rename {result.OldName} to {result.NewName}", designer, code, forward => {
      try {
        if (session.HasTranslationEdits)
          throw new DesignerException("Save the pending translations before renaming project files.");
        files.Apply(forward);
      } catch (Exception e) when (IsRenameError(e)) {
        _prompts.ShowError(e.Message);
        return false;
      }

      session.AcceptRename(forward ? files.Paths : paths, forward && editsDesigner ? designer : saved.Designer,
        forward && editsCode ? code : saved.Code);
      foreach (var tab in _codeDocuments)
        tab.FilePath = tab.Kind == CodeDocumentKind.Designer ? session.Paths.DesignerFile : session.Paths.CodeFile;

      _status.Text = forward ? $"Renamed {result.OldName} to {result.NewName}." : $"Restored {result.OldName}.";
      return true;
    });
  }
}
