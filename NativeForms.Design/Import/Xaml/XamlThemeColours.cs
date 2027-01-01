namespace Hawkynt.NativeForms.Design;

internal sealed partial class XamlResources {
  /// <summary>
  /// The colours of the system and of WPF's and WinUI's Fluent themes, by key without <c>Brush</c>, <c>Color</c> and <c>Key</c>, and the
  /// property of <see cref="Drawing.ITheme"/> with the same purpose. A key that is not here has none; the report names it.
  /// </summary>
  private static readonly Dictionary<string, string> _themeColours = new(StringComparer.Ordinal) {
    ["SystemColors.Control"] = nameof(Drawing.ITheme.ControlBackground),
    ["SystemColors.ControlText"] = nameof(Drawing.ITheme.ControlText),
    ["SystemColors.ControlDark"] = nameof(Drawing.ITheme.Border),
    ["SystemColors.ControlDarkDark"] = nameof(Drawing.ITheme.WindowFrame),
    ["SystemColors.ActiveBorder"] = nameof(Drawing.ITheme.Border),
    ["SystemColors.InactiveBorder"] = nameof(Drawing.ITheme.Border),
    ["SystemColors.GrayText"] = nameof(Drawing.ITheme.DisabledText),
    ["SystemColors.Highlight"] = nameof(Drawing.ITheme.SelectionBackground),
    ["SystemColors.HighlightText"] = nameof(Drawing.ITheme.SelectionText),
    ["SystemColors.HotTrack"] = nameof(Drawing.ITheme.Accent),
    ["SystemColors.Accent"] = nameof(Drawing.ITheme.Accent),
    ["SystemColors.Menu"] = nameof(Drawing.ITheme.ControlBackground),
    ["SystemColors.MenuBar"] = nameof(Drawing.ITheme.ControlBackground),
    ["SystemColors.MenuText"] = nameof(Drawing.ITheme.ControlText),
    // White in the classic look: what fields have, not the face of a window.
    ["SystemColors.Window"] = nameof(Drawing.ITheme.FieldBackground),
    ["SystemColors.WindowText"] = nameof(Drawing.ITheme.ControlText),
    ["SystemColors.WindowFrame"] = nameof(Drawing.ITheme.WindowFrame),

    ["WindowBackground"] = nameof(Drawing.ITheme.WindowBackground),
    ["WindowForeground"] = nameof(Drawing.ITheme.ControlText),
    ["ApplicationPageBackgroundTheme"] = nameof(Drawing.ITheme.WindowBackground),
    ["SolidBackgroundFillColorBase"] = nameof(Drawing.ITheme.WindowBackground),
    ["SolidBackgroundFillColorSecondary"] = nameof(Drawing.ITheme.ControlBackground),
    ["SolidBackgroundFillColorTertiary"] = nameof(Drawing.ITheme.ControlBackground),
    // The spelling is that of the theme.
    ["SolidBackgroundFillColorQuarternary"] = nameof(Drawing.ITheme.FieldBackground),
    ["CardBackgroundFillColorDefault"] = nameof(Drawing.ITheme.ControlBackground),
    ["ControlFillColorDefault"] = nameof(Drawing.ITheme.ControlBackground),
    ["ControlFillColorInputActive"] = nameof(Drawing.ITheme.FieldBackground),
    ["LayerFillColorDefault"] = nameof(Drawing.ITheme.ControlBackground),
    ["TextFillColorPrimary"] = nameof(Drawing.ITheme.ControlText),
    ["TextFillColorSecondary"] = nameof(Drawing.ITheme.ControlText),
    ["TextFillColorTertiary"] = nameof(Drawing.ITheme.DisabledText),
    ["TextFillColorDisabled"] = nameof(Drawing.ITheme.DisabledText),
    ["TextFillColorInverse"] = nameof(Drawing.ITheme.WindowBackground),
    ["TextOnAccentFillColorPrimary"] = nameof(Drawing.ITheme.SelectionText),
    ["TextOnAccentFillColorSecondary"] = nameof(Drawing.ITheme.SelectionText),
    ["TextOnAccentFillColorDefault"] = nameof(Drawing.ITheme.SelectionText),
    ["AccentFillColorDefault"] = nameof(Drawing.ITheme.Accent),
    ["AccentFillColorSecondary"] = nameof(Drawing.ITheme.Accent),
    ["AccentFillColorTertiary"] = nameof(Drawing.ITheme.Accent),
    ["AccentTextFillColorPrimary"] = nameof(Drawing.ITheme.Accent),
    ["SystemAccentColor"] = nameof(Drawing.ITheme.Accent),
    ["ControlStrokeColorDefault"] = nameof(Drawing.ITheme.Border),
    ["ControlStrongStrokeColorDefault"] = nameof(Drawing.ITheme.Border),
    ["CardStrokeColorDefault"] = nameof(Drawing.ITheme.Border),
    ["DividerStrokeColorDefault"] = nameof(Drawing.ITheme.Border),
  };

  /// <summary>The theme's colour a reference stands for: <c>{DynamicResource TextFillColorPrimaryBrush}</c>, <c>{x:Static SystemColors.ControlBrush}</c>.</summary>
  /// <returns>The name of a property of <see cref="Drawing.ITheme"/>, or <see langword="null"/>.</returns>
  internal static string? ThemeColour(XamlObject reference)
    => (reference.Type.Name == "Static" ? reference : IsReference(reference) ? Argument(reference, "ResourceKey") : null) switch {
      XamlObject { Type.Name: "Static" } constant when Argument(constant, "Member") is XamlText member => OfSystem(member.Text),
      XamlText key => OfTheme(key.Text),
      _ => null,
    };

  private static string? OfTheme(string key)
    => _themeColours.GetValueOrDefault(key.EndsWith("Brush", StringComparison.Ordinal) ? key[..^"Brush".Length] : key);

  private static string? OfSystem(string member) {
    var name = member.Split(':')[^1];
    foreach (var end in (ReadOnlySpan<string>)["Key", "Brush", "Color"])
      if (name.EndsWith(end, StringComparison.Ordinal))
        name = name[..^end.Length];
    return name.StartsWith("SystemColors.", StringComparison.Ordinal) ? _themeColours.GetValueOrDefault(name) : null;
  }
}
