using System.Drawing;

namespace Hawkynt.NativeForms.Design;

/// <summary>The colours of a converted view (#483). A colour of the system is no value: the view takes it from the theme, again whenever that changes.</summary>
internal sealed partial class MarkupView {
  private const string ApplyTheme = "ApplyThemeColors";

  /// <summary>A colour of the view's own, and how it is written: two resources of the same colour are not the same one.</summary>
  private sealed record Shade(string Code);

  /// <summary>The colours each control shows, set on it or on one around it: a <see cref="Shade"/>, or the name of a theme's colour.</summary>
  private readonly Dictionary<string, (object? Back, object? Fore)> _colours = [];
  private readonly List<string> _follows = [];

  /// <summary>
  /// Writes the background and text colour of a control where it would not have them anyway. The toolkit hands both on to
  /// every control within, as Windows Forms does; in WPF a field, list or button keeps its own. A button's face takes only its own.
  /// </summary>
  private void Paint(ViewElement element, string target, string type, string parent) {
    if (!this.Arranges)
      return;

    var around = _colours.GetValueOrDefault(parent);
    if (type == "ShapeBox") {
      // It has no text and shows what is behind it.
      _colours[target] = around;
      return;
    }

    var field = type is "TextBox" or "ComboBox" or "ListBox" or "ListView" or "DataGridView" or "TreeView" or "MonthCalendar" or "DateTimePicker";
    var surface = field || element.IsBox ? "FieldBackground" : "ControlBackground";
    var isButton = type == "Button";
    var back = element.Colour("Background") switch {
      Color { A: 0 } when isButton => new Shade(Name(Color.Transparent)),
      // What is behind it shows. A field without anything around it has the window behind it.
      Color { A: 0 } => around.Back ?? (field ? "ControlBackground" : null),
      // The window's own face.
      "WindowBackground" when target == "this" => null,
      // A text has no background of its own, which its box must not show.
      null when element.IsBox => around.Back ?? "ControlBackground",
      null => field ? surface : isButton ? null : around.Back,
      Color own => new Shade(this.Shared(element, "Color", Name(own), "Background")),
      var own => own,
    };
    var inherits = type is "Form" or "Panel" or "TableLayoutPanel" or "FlowLayoutPanel" or "PictureBox" or "GroupBox" || element is AddedElement || element.Kind is "TextBlock" or "Run";
    var fore = element.Colour("Foreground") switch { null or Color { A: 0 } when element.IsBox => around.Fore ?? "ControlText", null or Color { A: 0 } => inherits ? around.Fore : "ControlText", Color own => new Shade(this.Shared(element, "Color", Name(own), "Foreground")), var own => own };
    _colours[target] = (Set("BackColor", back, isButton ? null : around.Back, surface), Set("ForeColor", fore, around.Fore, element.IsBox ? "FieldText" : "ControlText"));

    object? Set(string property, object? colour, object? inherited, string own) {
      if (colour is null || colour.Equals(inherited) || inherited is null && own.Equals(colour))
        return inherited;
      if (colour is Shade shade)
        this.Emit($"{target}.{property} = {shade.Code};");
      else
        _follows.Add($"{target}.{property} = theme.{colour};");
      return colour;
    }
  }

  private static string Name(Color colour)
    => colour.A == 0 ? "Color.Transparent" : Enum.GetValues<KnownColor>().Select(Color.FromKnownColor).FirstOrDefault(c => !c.IsSystemColor && c.A == 255 && c.ToArgb() == colour.ToArgb()) is { IsEmpty: false } known
      ? $"Color.{known.Name}" : $"Color.FromArgb({colour.R}, {colour.G}, {colour.B})";

  /// <summary>What connects the view to the theme, for <c>InitializeComponent</c>.</summary>
  private string FollowTheme => _follows.Count == 0 ? "" : $"""
        this.Load += this.{ApplyTheme};
        this.Disposed += this.LeaveTheme;

    """;

  /// <summary>The methods that do it. They are no part of <c>InitializeComponent</c>, which only builds the view.</summary>
  private string ThemeMethods => _follows.Count == 0 ? "" : $$"""

      private void {{ApplyTheme}}(object sender, System.EventArgs e) {
        if (sender == this) {
          this.LeaveTheme(sender, e);
          Hawkynt.NativeForms.Application.ThemeChanged += this.{{ApplyTheme}};
          Hawkynt.NativeForms.Application.SystemThemeChanged += this.{{ApplyTheme}};
        }

        var theme = Hawkynt.NativeForms.Application.Theme ?? Hawkynt.NativeForms.Application.SystemTheme;
    {{string.Join("\n", _follows.Select(static f => "    " + f))}}
      }

      private void LeaveTheme(object sender, System.EventArgs e) {
        Hawkynt.NativeForms.Application.ThemeChanged -= this.{{ApplyTheme}};
        Hawkynt.NativeForms.Application.SystemThemeChanged -= this.{{ApplyTheme}};
      }

    """;
}
