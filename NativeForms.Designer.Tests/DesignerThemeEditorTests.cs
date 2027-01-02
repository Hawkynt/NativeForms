using System.Drawing;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#275: the theme editor (entries, contrast warnings, sample board, import, save) and the form preview switcher with the project's themes.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerThemeEditorTests {
  private sealed class Prompts : IDesignerPrompts {
    public string? ThemeFile { get; set; }
    public SaveChoice SaveAnswer { get; set; } = SaveChoice.Discard;
    public List<string> Asked { get; } = [];
    public List<string> Errors { get; } = [];

    public SaveChoice AskSaveChanges(string documentName) {
      this.Asked.Add(documentName);
      return this.SaveAnswer;
    }

    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public string? AskSaveThemeFile(string folder, string fileName) => this.ThemeFile;
    public void ShowError(string message) => this.Errors.Add(message);
  }

  [TearDown]
  public void Restore() {
    Application.StopFollowingSystemTheme();
    Application.Theme = null;
  }

  private static (DesignerWindow Window, Prompts Prompts) Window(ITheme? desktop = null) {
    var prompts = new Prompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: false, desktop: desktop is null ? null : () => desktop);
    return (window, prompts);
  }

  private static string WriteTheme(ScratchFolder scratch, string file, string json) {
    var path = scratch.File(file);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, json);
    return path;
  }

  private const string Harbour = """{ "format": "nftheme", "version": 1, "name": "Harbour", "basedOn": "dark", "colors": { "windowBackground": "#102030", "accent": "#0A84FF" } }""";

  [Test]
  public void The_contrast_ratio_follows_WCAG() {
    Assert.Multiple(() => {
      Assert.That(ThemeContrast.Ratio(Color.Black, Color.White), Is.EqualTo(21).Within(1e-9));
      Assert.That(ThemeContrast.Ratio(Color.White, Color.Black), Is.EqualTo(21).Within(1e-9));
      Assert.That(ThemeContrast.Ratio(Color.Red, Color.Red), Is.EqualTo(1).Within(1e-9));
      Assert.That(ThemeContrast.Ratio(Color.FromArgb(0x76, 0x76, 0x76), Color.White), Is.EqualTo(4.54).Within(0.01), "#767676 is the lightest grey that passes on white");
      Assert.That(ThemeContrast.Ratio(Color.FromArgb(0x77, 0x77, 0x77), Color.White), Is.LessThan(ThemeContrast.Minimum));
      Assert.That(ThemeContrast.Check(DefaultTheme.Instance), Is.Empty, "the light theme passes");
      Assert.That(ThemeContrast.Check(DarkTheme.Instance), Is.Empty, "the dark theme passes");
    });
  }

  [Test]
  public void A_text_background_pair_below_4_5_to_1_is_warned_about_on_both_rows_and_in_the_bar() {
    var (window, _) = Window();
    var editor = window.NewTheme();
    Assert.That(editor.ContrastIssues, Is.Empty);

    editor.SetColor(nameof(ITheme.ControlText), Color.FromArgb(0xAA, 0xAA, 0xAA));
    Assert.Multiple(() => {
      Assert.That(editor.ContrastIssues.Select(i => (i.Text, i.Background)), Has.Member((nameof(ITheme.ControlText), nameof(ITheme.ControlBackground))));
      Assert.That(editor.Row(nameof(ITheme.ControlText)).ErrorText, Does.Contain("below 4.5:1"));
      Assert.That(editor.Row(nameof(ITheme.ControlBackground)).ErrorText, Does.Contain("ControlText on ControlBackground"));
      Assert.That(editor.Row(nameof(ITheme.Accent)).ErrorText, Is.Null.Or.Empty);
      Assert.That(editor.Bar.Title, Does.StartWith("Low contrast"));
      Assert.That(editor.Bar.Height, Is.EqualTo(ThemeEditor.BarHeight));
    });

    editor.SetColor(nameof(ITheme.ControlText), Color.Black);
    Assert.Multiple(() => {
      Assert.That(editor.ContrastIssues, Is.Empty);
      Assert.That(editor.Row(nameof(ITheme.ControlText)).ErrorText, Is.Null.Or.Empty);
      Assert.That(editor.Bar.Height, Is.Zero);
    });
  }

  [Test]
  public void An_accent_change_repaints_the_sample_board_and_the_open_form_preview_live() {
    using var scratch = new ScratchFolder();
    var (window, _) = Window();
    window.Open(scratch.MainForm());
    var editor = window.NewTheme();
    Assert.That(window.SurfaceView!.FormTheme, Is.SameAs(editor.Theme), "a new theme is previewed at once");

    editor.SetColor(nameof(ITheme.Accent), Color.FromArgb(0xE0, 0x10, 0x60));
    Assert.Multiple(() => {
      Assert.That(editor.Board.ThemeOverride!.Accent.ToArgb(), Is.EqualTo(Color.FromArgb(0xE0, 0x10, 0x60).ToArgb()));
      Assert.That(window.SurfaceView!.FormTheme!.Accent.ToArgb(), Is.EqualTo(Color.FromArgb(0xE0, 0x10, 0x60).ToArgb()));
      Assert.That(editor.Pane.Title, Does.EndWith(" *"));
      Assert.That(window.PreviewBox.SelectedItem, Is.EqualTo("My theme (unsaved)"));
    });
  }

  [Test]
  public void The_switcher_lists_the_project_themes_and_the_surface_renders_with_the_one_chosen() {
    using var scratch = new ScratchFolder();
    WriteTheme(scratch, "Themes/Harbour.nftheme", Harbour);
    WriteTheme(scratch, "bin/Debug/Copied.nftheme", Harbour.Replace("Harbour", "Copied"));
    WriteTheme(scratch, "Broken.nftheme", "{ not a theme");
    var (window, _) = Window();
    window.Open(scratch.MainForm());

    Assert.That(window.PreviewChoices.Select(c => c.Label), Is.EqualTo(new[] { "System", "Light", "Dark", "High contrast", "Harbour" }));
    Assert.That(window.Commands["theme.edit"].Enabled, Is.False);

    window.PreviewBox.SelectedIndex = 4;
    Assert.Multiple(() => {
      Assert.That(window.SurfaceView!.FormTheme!.WindowBackground.ToArgb(), Is.EqualTo(Color.FromArgb(0x10, 0x20, 0x30).ToArgb()));
      Assert.That(window.SurfaceView!.FormTheme!.ControlText.ToArgb(), Is.EqualTo(DarkTheme.Instance.ControlText.ToArgb()), "the rest comes from its dark base");
      Assert.That(window.Commands["theme.edit"].Enabled, Is.True);
    });

    window.PreviewBox.SelectedIndex = 3;
    Assert.That(window.SurfaceView!.FormTheme, Is.SameAs(HighContrastTheme.Instance));

    window.PreviewBox.SelectedIndex = 2;
    Assert.Multiple(() => {
      Assert.That(window.SurfaceView!.FormTheme, Is.SameAs(DarkTheme.Instance));
      Assert.That(window.Appearance.Settings.FormPreview, Is.EqualTo(DesignerThemeChoice.Dark), "the built-in ones are the saved setting");
    });

    window.SetFormPreview(DesignerThemeChoice.Light);
    Assert.That(window.PreviewBox.SelectedItem, Is.EqualTo("Light"), "the ribbon's choice shows in the switcher");
  }

  [Test]
  public void Editing_the_previewed_project_theme_repaints_the_form_and_saving_writes_the_file() {
    using var scratch = new ScratchFolder();
    var path = WriteTheme(scratch, "Harbour.nftheme", Harbour);
    var (window, prompts) = Window();
    window.Open(scratch.MainForm());
    window.PreviewBox.SelectedIndex = 4;

    window.Commands["theme.edit"].Execute();
    var editor = window.ThemeEditors.Single();
    Assert.That(editor.FilePath, Is.EqualTo(Path.GetFullPath(path)));
    Assert.That(window.Panes.ActiveContent, Is.SameAs(editor.Pane));

    editor.SetColor(nameof(ITheme.WindowBackground), Color.FromArgb(0x20, 0x30, 0x40));
    Assert.That(window.SurfaceView!.FormTheme!.WindowBackground.ToArgb(), Is.EqualTo(Color.FromArgb(0x20, 0x30, 0x40).ToArgb()));

    editor.SaveButton.PerformClick();
    var saved = ThemeResource.Parse(File.ReadAllText(path));
    Assert.Multiple(() => {
      Assert.That(prompts.Errors, Is.Empty);
      Assert.That(editor.IsDirty, Is.False);
      Assert.That(saved.Name, Is.EqualTo("Harbour"));
      Assert.That(saved.WindowBackground?.ToArgb(), Is.EqualTo(Color.FromArgb(0x20, 0x30, 0x40).ToArgb()));
      Assert.That(saved.ControlText, Is.Null, "only the differences are stated");
    });
  }

  [Test]
  public void A_new_theme_is_saved_where_the_user_says_and_then_offered_by_the_switcher() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = Window();
    window.Open(scratch.MainForm());
    var editor = window.NewTheme();
    editor.Row("Name").Set!("Sunrise");
    prompts.ThemeFile = scratch.File("Sunrise.nftheme");

    Assert.That(window.SaveTheme(editor), Is.True);
    Assert.Multiple(() => {
      Assert.That(File.Exists(prompts.ThemeFile), Is.True);
      Assert.That(editor.Pane.Title, Is.EqualTo("Sunrise.nftheme"));
      Assert.That(window.PreviewChoices.Select(c => c.Label), Has.Member("Sunrise"));
      Assert.That(window.PreviewBox.SelectedItem, Is.EqualTo("Sunrise"));
    });

    prompts.ThemeFile = null;
    var other = window.NewTheme();
    other.SetColor(nameof(ITheme.Accent), Color.Orange);
    Assert.That(window.SaveTheme(other), Is.False, "cancelled");
  }

  [Test]
  public void A_colour_set_back_to_the_base_is_no_override_and_import_takes_the_desktop_theme() {
    var (window, _) = Window(desktop: DarkTheme.Instance);
    var editor = window.NewTheme();
    Assert.That(editor.Resource.BasedOn, Is.EqualTo(ThemeBase.Dark), "a new theme starts from the previewed one: the desktop's dark");

    editor.SetColor(nameof(ITheme.Accent), Color.Orange);
    Assert.That(editor.Resource.Accent, Is.Not.Null);
    editor.SetColor(nameof(ITheme.Accent), DarkTheme.Instance.Accent);
    Assert.That(editor.Resource.Accent, Is.Null);

    editor.Row("BasedOn").Set!("Light");
    Assert.That(editor.Theme.ControlBackground.ToArgb(), Is.EqualTo(DefaultTheme.Instance.ControlBackground.ToArgb()));
    editor.ImportButton.PerformClick();
    Assert.Multiple(() => {
      Assert.That(editor.Theme.ControlBackground.ToArgb(), Is.EqualTo(DarkTheme.Instance.ControlBackground.ToArgb()));
      Assert.That(editor.Resource.Name, Is.EqualTo("My theme"), "the name stays");
    });
  }

  [Test]
  public void The_sample_board_has_one_captioned_sample_of_every_control() {
    var (window, _) = Window();
    var editor = window.NewTheme();
    var cells = editor.Board.Controls.Cast<Control>().ToList();
    Assert.Multiple(() => {
      Assert.That(cells, Has.Count.GreaterThan(40));
      Assert.That(cells.Select(c => c.AccessibleName), Has.Member("Button").And.Member("CheckBox").And.Member("DataGridView").And.Member("CodeTextBox"));
      Assert.That(cells.Select(c => c.AccessibleName), Has.No.Member("Form"));
      Assert.That(cells.All(c => c.Controls.Count == 2), Is.True, "a caption and the sample");
    });
  }

  [Test]
  public void Closing_a_changed_theme_asks_and_opening_a_theme_file_opens_the_editor() {
    using var scratch = new ScratchFolder();
    var path = WriteTheme(scratch, "Harbour.nftheme", Harbour);
    var (window, prompts) = Window();
    Assert.That(window.Open(path), Is.True);
    var editor = window.ThemeEditors.Single();
    Assert.That(window.Open(path), Is.True, "a second open shows the same tab");
    Assert.That(window.ThemeEditors, Has.Count.EqualTo(1));

    editor.SetColor(nameof(ITheme.Accent), Color.Orange);
    prompts.SaveAnswer = SaveChoice.Cancel;
    Assert.That(window.Panes.Close(editor.Pane), Is.False);
    Assert.That(prompts.Asked, Is.EqualTo(new[] { "Harbour.nftheme" }));
    Assert.That(window.ConfirmThemes(), Is.False, "closing the window asks too");

    prompts.SaveAnswer = SaveChoice.Discard;
    Assert.That(window.Panes.Close(editor.Pane), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.ThemeEditors, Is.Empty);
      Assert.That(ThemeResource.Parse(File.ReadAllText(path)).Accent?.ToArgb(), Is.EqualTo(Color.FromArgb(0x0A, 0x84, 0xFF).ToArgb()), "discarded");
    });

    Assert.That(window.Open(scratch.File("Missing.nftheme")), Is.False);
    Assert.That(prompts.Errors.Single(), Does.Contain("Missing.nftheme"));
  }

  [Test]
  public void The_View_tab_has_the_form_theme_group() {
    var (window, _) = Window();
    var group = window.Ribbon.Tabs.Single(t => t.Text == "View").Groups.Single(g => g.Text == "Form theme");
    Assert.That(group.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")), Is.EqualTo(new[] { "New theme", "Edit theme" }));
  }
}
