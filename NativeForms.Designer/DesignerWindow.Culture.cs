using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer;

internal sealed partial class DesignerWindow {
  private FormViews? _defaultViews;
  private readonly List<ToolStripItemCollection> _cultureLists = [];
  private readonly ToolStripDropDownButton _cultureMenu = new("Default") { Visible = false, ToolTipText = "Form language" };

  public ToolStripDropDownButton CulturePicker => _cultureMenu;
  public Label CultureBanner { get; } = new() {
    Dock = DockStyle.Top, Height = 26, Visible = false, BackColor = Color.FromArgb(255, 236, 178), ForeColor = Color.FromArgb(69, 45, 0),
  };
  public string Culture { get; private set; } = "";

  private void InitializeCultures(DesignerSession session) {
    this.Culture = "";
    foreach (var list in _cultureLists.Append(_cultureMenu.DropDownItems))
      list.Clear();
    Add("");
    try {
      var path = DesignLocalization.ResourcePathOf(session.Paths.DesignerFile);
      if (File.Exists(path))
        foreach (var culture in ResxCultureSet.Of(path).Cultures.Keys.Order(StringComparer.OrdinalIgnoreCase))
          Add(culture);
    } catch (Exception error) when (error is IOException or UnauthorizedAccessException) {
      _prompts.ShowError($"Could not list form languages. {error.Message}");
    }
    _cultureMenu.Visible = _cultureMenu.DropDownItems.Count > 1;
    this.UpdateCultureChoices();

    void Add(string name) {
      foreach (var list in _cultureLists.Append(_cultureMenu.DropDownItems)) {
        var item = new ToolStripMenuItem(name.Length == 0 ? "Default" : name) { Tag = name };
        item.Click += (_, _) => this.SelectCulture(name);
        list.Add(item);
      }
    }
  }

  private void UpdateCultureChoices() {
    _cultureMenu.Text = this.Culture.Length == 0 ? "Default" : this.Culture;
    foreach (var list in _cultureLists.Append(_cultureMenu.DropDownItems))
      foreach (var entry in list.OfType<ToolStripMenuItem>())
        entry.Checked = Equals(entry.Tag, this.Culture);
    this.CultureBanner.Text = $"  Editing {this.Culture}   ·   Switch to Default for code and structure";
    this.CultureBanner.Visible = this.Culture.Length != 0;
  }

  public bool SelectCulture(string culture, bool activateSurface = true) {
    if (this.Session is not { } session || _defaultViews is null)
      return false;
    if (culture == this.Culture)
      return true;
    if (culture.Length != 0 && !_cultureMenu.DropDownItems.Any(i => Equals(i.Tag, culture)))
      return false;
    try {
      var selected = this.Surface?.Selection.Primary;
      var views = culture.Length == 0 ? _defaultViews
        : this.CreateViews(session, DesignCulture.Create(session.History, session.FormResources, culture));
      this.Culture = culture;
      this.BindViews(session, views);
      if (selected is not null && this.Surface!.Scene.Contains(selected))
        this.Surface.Selection.Set(selected);
      if (activateSurface)
        this.ViewDesigner();
      this.ShowFindings();
      this.RefreshVision();
      this.UpdateState();
      return true;
    } catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or FormatException or InvalidOperationException) {
      _prompts.ShowError($"Could not show {culture}. {error.Message}");
      return false;
    } finally {
      this.UpdateCultureChoices();
    }
  }
}

/// <summary>Check the actual translated caption and font against the space inside the control.</summary>
internal sealed class TranslationOverflowRule(string culture)
  : DesignRule("NFD2320", "Translated text may be clipped", "Localization", DesignRuleSeverity.Warning) {
  public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
    var control = context.ControlOf(component.Name);
    if (control is not (Button or CheckBox or RadioButton or Label { AutoSize: false }) || string.IsNullOrEmpty(control.Text))
      yield break;
    var width = control.Width - control.Padding.Horizontal - (control is Button ? 12 : control is Label ? 0 : 20);
    var height = control.Height - control.Padding.Vertical;
    var caption = control.Text;
    Size measured;
    try {
      measured = BackendRegistry.Resolve().MeasureText(caption, control.Font);
    } catch (PlatformNotSupportedException) {
      using var bitmap = new SoftwareBitmapSurface(1, 1, Color.White);
      measured = bitmap.Graphics.MeasureText(caption, control.Font);
    }
    if (measured.Width > width || measured.Height > height)
      yield return this.Finding(component, "Text", $"The {culture} caption may be clipped. Allow {measured.Width} × {measured.Height} pixels for the text.");
  }
}
