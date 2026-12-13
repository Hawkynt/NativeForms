using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>A theme the design surface can show the form in.</summary>
/// <param name="Label">What the switcher shows.</param>
/// <param name="Choice">For the system, light and dark themes: the setting it stands for.</param>
/// <param name="Theme">The theme, for high contrast, a project theme or an edited one.</param>
/// <param name="FilePath">The <c>*.nftheme</c> file of a project theme.</param>
/// <param name="Editor">The theme editor of a theme being edited.</param>
internal sealed record FormPreviewChoice(string Label, DesignerThemeChoice? Choice, ITheme? Theme, string? FilePath, ThemeEditor? Editor);

/// <summary>
/// The form preview switcher above the design surface (system, light, dark, high contrast and the
/// project's <c>*.nftheme</c> themes) and the theme editor documents, whose edits repaint a preview that
/// shows their theme as they happen.
/// </summary>
internal sealed partial class DesignerWindow {
  private readonly ComboBox _previewBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new(176, 4, 220, 24), AccessibleName = "Form preview" };
  private readonly List<ThemeEditor> _themeEditors = [];
  private readonly List<FormPreviewChoice> _previewChoices = [];
  private FormPreviewChoice? _preview;
  private bool _fillingPreview;

  /// <summary>The switcher above the design surface.</summary>
  public ComboBox PreviewBox => _previewBox;

  /// <summary>The themes the switcher offers, in its order.</summary>
  public IReadOnlyList<FormPreviewChoice> PreviewChoices => _previewChoices;

  /// <summary>The open theme editors.</summary>
  public IReadOnlyList<ThemeEditor> ThemeEditors => _themeEditors;

  /// <summary>The theme the design surface shows the form in now.</summary>
  public ITheme PreviewTheme => _preview switch {
    { Editor: { } editor } => editor.Theme,
    { Theme: { } theme } => theme,
    _ => this.Appearance.FormTheme,
  };

  /// <summary>Shows the form in one of <see cref="PreviewChoices"/>.</summary>
  public void SelectPreview(FormPreviewChoice choice) {
    ArgumentNullException.ThrowIfNull(choice);
    if (choice.Choice is { } setting) {
      _preview = null;
      if (this.Appearance.Settings.FormPreview != setting)
        this.SetFormPreview(setting);
    } else
      _preview = choice;

    this.ApplyPreview();
  }

  /// <summary>Opens a theme resource in a theme editor tab (or brings its tab forward) and previews the form in it.</summary>
  /// <returns>The editor, or <see langword="null"/> when the file could not be read; the reason is shown.</returns>
  public ThemeEditor? OpenTheme(string file) {
    ArgumentNullException.ThrowIfNull(file);
    var full = Path.GetFullPath(file);
    if (_themeEditors.FirstOrDefault(e => e.FilePath is { } p && PathsEqual(p, full)) is { } open) {
      this.ShowThemeEditor(open);
      return open;
    }

    ThemeResource resource;
    try {
      using var stream = File.OpenRead(full);
      resource = ThemeResource.Read(stream);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
      _prompts.ShowError($"{Path.GetFileName(full)} could not be opened: {e.Message}");
      return null;
    }

    return this.AddThemeEditor(new(resource, full, this.Catalog, () => this.Appearance.DesktopTheme));
  }

  /// <summary>Starts a new theme from the one the form is previewed in, in a theme editor tab.</summary>
  public ThemeEditor NewTheme() {
    var basedOn = this.PreviewTheme switch {
      DarkTheme => ThemeBase.Dark,
      HighContrastTheme => ThemeBase.HighContrast,
      _ => ThemeBase.Light,
    };
    var resource = ThemeResource.FromTheme(this.PreviewTheme, basedOn);
    resource.Name = UniqueThemeName();
    return this.AddThemeEditor(new(resource, null, this.Catalog, () => this.Appearance.DesktopTheme));

    string UniqueThemeName() {
      for (var i = 1; ; ++i) {
        var name = i == 1 ? "My theme" : $"My theme {i}";
        if (_previewChoices.All(c => c.Label != name) && _themeEditors.All(e => e.Resource.Name != name))
          return name;
      }
    }
  }

  /// <summary>Opens the project theme the form is previewed in, in a theme editor.</summary>
  private void EditPreviewTheme() {
    if (_preview?.FilePath is { } path)
      this.OpenTheme(path);
  }

  /// <summary>Saves a theme editor's theme, asking where before its first save.</summary>
  /// <returns>Whether it was saved.</returns>
  public bool SaveTheme(ThemeEditor editor) {
    ArgumentNullException.ThrowIfNull(editor);
    var path = editor.FilePath ?? _prompts.AskSaveThemeFile(this.ThemeFolder(), editor.FileName);
    if (path is null)
      return false;

    try {
      editor.Save(path);
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      _prompts.ShowError($"{Path.GetFileName(path)} could not be saved: {e.Message}");
      return false;
    }

    _status.Text = "Saved " + editor.FileName;
    this.RefreshPreviewChoices();
    return true;
  }

  private ThemeEditor AddThemeEditor(ThemeEditor editor) {
    _themeEditors.Add(editor);
    editor.Changed += (_, _) => {
      if (ReferenceEquals(_preview?.Editor, editor))
        this.ApplyPreview();
      this.RefreshPreviewChoices();
    };
    editor.SaveRequested += (_, _) => this.SaveTheme(editor);
    _dock.AddDocument(editor.Pane);
    this.RefreshPreviewChoices();
    this.ShowThemeEditor(editor);
    return editor;
  }

  private void ShowThemeEditor(ThemeEditor editor) {
    editor.Pane.Activate();
    if (_previewChoices.FirstOrDefault(c => ReferenceEquals(c.Editor, editor)) is { } choice)
      this.SelectPreview(choice);
  }

  /// <summary>Asks about every theme editor with unsaved changes before the window closes.</summary>
  /// <returns>Whether to go on: each saved or discarded.</returns>
  public bool ConfirmThemes() {
    foreach (var editor in _themeEditors.Where(e => e.IsDirty).ToArray()) {
      var go = _prompts.AskSaveChanges(editor.FileName) switch {
        SaveChoice.Save => this.SaveTheme(editor),
        SaveChoice.Discard => true,
        _ => false,
      };
      if (!go)
        return false;
    }

    return true;
  }

  /// <summary>A theme editor's tab is closing: asks before losing changes.</summary>
  /// <returns>Whether the pane is a theme editor; <paramref name="cancel"/> tells whether it stays.</returns>
  private bool CloseThemeEditor(DockContent pane, out bool cancel) {
    cancel = false;
    if (_themeEditors.FirstOrDefault(e => ReferenceEquals(e.Pane, pane)) is not { } editor)
      return false;

    if (editor.IsDirty) {
      switch (_prompts.AskSaveChanges(editor.FileName)) {
        case SaveChoice.Save when this.SaveTheme(editor):
        case SaveChoice.Discard:
          break;
        default:
          cancel = true;
          return true;
      }
    }

    _themeEditors.Remove(editor);
    if (ReferenceEquals(_preview?.Editor, editor))
      _preview = editor.FilePath is { } path ? new(LabelOf(editor), null, editor.Theme, path, null) : null;

    this.RefreshPreviewChoices();
    this.ApplyPreview();
    return true;
  }

  /// <summary>Where the project's themes are: the project's folder, else the form's, else the working folder.</summary>
  private string ThemeFolder()
    => this.Session is { } session
      ? Path.GetDirectoryName(session.Paths.Project ?? session.Paths.DesignerFile)!
      : Environment.CurrentDirectory;

  /// <summary>The <c>*.nftheme</c> files below a folder, without <c>bin</c>, <c>obj</c> and hidden folders.</summary>
  internal static IReadOnlyList<string> FindThemeFiles(string folder) {
    var found = new List<string>();
    if (!Directory.Exists(folder))
      return found;

    var pending = new Stack<(string Folder, int Depth)>();
    pending.Push((folder, 0));
    while (pending.Count > 0) {
      var (current, depth) = pending.Pop();
      try {
        found.AddRange(Directory.EnumerateFiles(current, "*" + ThemeResource.FileExtension));
        if (depth < 8)
          foreach (var child in Directory.EnumerateDirectories(current)) {
            var name = Path.GetFileName(child);
            if (name is not ("bin" or "obj" or "node_modules") && !name.StartsWith('.'))
              pending.Push((child, depth + 1));
          }
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      }
    }

    found.Sort(StringComparer.OrdinalIgnoreCase);
    return found;
  }

  /// <summary>Fills the switcher: the built-in themes, the project's theme files and the themes being edited.</summary>
  private void RefreshPreviewChoices() {
    _previewChoices.Clear();
    _previewChoices.Add(new("System", DesignerThemeChoice.System, null, null, null));
    _previewChoices.Add(new("Light", DesignerThemeChoice.Light, null, null, null));
    _previewChoices.Add(new("Dark", DesignerThemeChoice.Dark, null, null, null));
    _previewChoices.Add(new("High contrast", null, HighContrastTheme.Instance, null, null));

    IReadOnlyList<string> files = this.Session is null ? [] : FindThemeFiles(this.ThemeFolder());
    foreach (var file in files) {
      if (_themeEditors.FirstOrDefault(e => e.FilePath is { } p && PathsEqual(p, file)) is { } editing) {
        _previewChoices.Add(new(LabelOf(editing), null, null, editing.FilePath, editing));
        continue;
      }

      try {
        using var stream = File.OpenRead(file);
        var resource = ThemeResource.Read(stream);
        _previewChoices.Add(new(resource.Name ?? Path.GetFileNameWithoutExtension(file), null, resource.CreateTheme(this.Appearance.DesktopTheme), file, null));
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException) {
      }
    }

    foreach (var editor in _themeEditors.Where(e => _previewChoices.All(c => !ReferenceEquals(c.Editor, e))))
      _previewChoices.Add(new(LabelOf(editor), null, null, editor.FilePath, editor));

    // The preview follows a project theme by its file, so a reload or an editor closing keeps it.
    if (_preview is { } current)
      _preview = _previewChoices.FirstOrDefault(c => current.Editor is not null && ReferenceEquals(c.Editor, current.Editor))
        ?? _previewChoices.FirstOrDefault(c => current.FilePath is { } p && c.FilePath is { } q && PathsEqual(p, q))
        ?? _previewChoices.FirstOrDefault(c => c.Choice is null && c.Theme is not null && ReferenceEquals(c.Theme, current.Theme))
        ?? current;

    this.ShowPreviewChoice();
  }

  private static string LabelOf(ThemeEditor editor) => (editor.Resource.Name ?? Path.GetFileNameWithoutExtension(editor.FileName)) + (editor.FilePath is null ? " (unsaved)" : "");

  /// <summary>Shows the current preview in the switcher.</summary>
  private void ShowPreviewChoice() {
    _fillingPreview = true;
    try {
      _previewBox.Items.Clear();
      foreach (var choice in _previewChoices)
        _previewBox.Items.Add(choice.Label);

      var index = _preview is { } current
        ? _previewChoices.FindIndex(c => ReferenceEquals(c, current))
        : _previewChoices.FindIndex(c => c.Choice == this.Appearance.Settings.FormPreview);
      _previewBox.SelectedIndex = index;
    } finally {
      _fillingPreview = false;
    }
  }

  private void OnPreviewBoxChanged() {
    if (!_fillingPreview && _previewBox.SelectedIndex is var i && i >= 0 && i < _previewChoices.Count)
      this.SelectPreview(_previewChoices[i]);
  }

  /// <summary>Paints the form in the preview theme and shows the choice in the switcher.</summary>
  private void ApplyPreview() {
    if (this.SurfaceView is { } view)
      view.FormTheme = this.PreviewTheme;

    this.ShowPreviewChoice();
    this.UpdateState();
    this.RefreshVision();
  }
}
