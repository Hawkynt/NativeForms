using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

/// <summary>The vision simulation tab (#273).</summary>
internal sealed partial class DesignerWindow {
  private VisionPreview? _vision;

  /// <summary>The vision simulation pane, once it was opened: a tab beside the errors.</summary>
  public VisionPreview? Vision => _vision;

  /// <summary>Opens the vision simulation tab, or brings it to the front, with the form rendered as it is now.</summary>
  public VisionPreview ShowVisionPreview() {
    if (_vision is null) {
      _vision = new(() => this.Surface);
      _vision.ExportRequested += (_, _) => this.ExportVision();
      // Beside the design, not in its well: a form behind another document renders without its controls,
      // and the simulation follows the edits while the form stays in view.
      if (_errorsPane.DockState == DockState.Docked)
        _dock.DockAsTab(_vision.Pane, _errorsPane);
      else
        _dock.Add(_vision.Pane, DockState.Docked, DockEdge.Bottom);
    }

    this.ShowPane(_vision.Pane);
    _vision.Refresh();
    return _vision;
  }

  /// <summary>Saves the vision tab's picture as a PNG, asking where.</summary>
  /// <returns>Whether it was written.</returns>
  public bool ExportVision() {
    if (_vision?.Picture is null || this.Session is not { } session)
      return false;

    var name = Path.GetFileNameWithoutExtension(session.Paths.DesignerFile).Replace(".Designer", "", StringComparison.OrdinalIgnoreCase)
      + "-" + VisionSimulation.CommandName(_vision.Mode) + ".png";
    var path = _prompts.AskSaveImageFile(Path.GetDirectoryName(session.Paths.DesignerFile)!, name);
    if (path is null)
      return false;

    try {
      _vision.Export(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      _prompts.ShowError($"{Path.GetFileName(path)} could not be written: {e.Message}");
      return false;
    }

    _status.Text = "Exported " + Path.GetFileName(path);
    return true;
  }

  /// <summary>Renders the vision tab again when it shows: after an edit, a new form or another preview theme.</summary>
  private void RefreshVision() {
    if (_vision is { } vision && vision.Pane.DockState != DockState.Hidden && _dock.Contents.Contains(vision.Pane))
      vision.Refresh();
  }
}
