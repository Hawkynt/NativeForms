using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>A text colour that does not stand out enough from the background it is painted on.</summary>
/// <param name="Text">The <see cref="ITheme"/> entry of the text colour.</param>
/// <param name="Background">The <see cref="ITheme"/> entry of the background.</param>
/// <param name="Ratio">Their contrast ratio, 1 to 21.</param>
internal sealed record ContrastIssue(string Text, string Background, double Ratio) {
  /// <inheritdoc/>
  public override string ToString()
    => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{this.Text} on {this.Background}: {this.Ratio:0.0}:1, below {ThemeContrast.Minimum:0.0}:1");
}

/// <summary>
/// The WCAG 2 contrast ratio and the text/background pairs of an <see cref="ITheme"/> it applies to. The
/// relative luminance linearizes each sRGB channel (<c>c / 12.92</c> up to 0.04045, else
/// <c>((c + 0.055) / 1.055)^2.4</c>) and weighs them 0.2126, 0.7152 and 0.0722; the ratio is
/// <c>(lighter + 0.05) / (darker + 0.05)</c>.
/// </summary>
internal static class ThemeContrast {
  /// <summary>The smallest ratio WCAG 2 (AA) allows for normal text.</summary>
  public const double Minimum = 4.5;

  /// <summary>The text colours and the backgrounds the controls paint them on.</summary>
  public static IReadOnlyList<(string Text, Func<ITheme, Color> TextColor, string Background, Func<ITheme, Color> BackgroundColor)> Pairs { get; } = [
    (nameof(ITheme.ControlText), t => t.ControlText, nameof(ITheme.ControlBackground), t => t.ControlBackground),
    (nameof(ITheme.ControlText), t => t.ControlText, nameof(ITheme.WindowBackground), t => t.WindowBackground),
    (nameof(ITheme.ControlText), t => t.ControlText, nameof(ITheme.FieldBackground), t => t.FieldBackground),
    (nameof(ITheme.SelectionText), t => t.SelectionText, nameof(ITheme.SelectionBackground), t => t.SelectionBackground),
    (nameof(ITheme.HeaderText), t => t.HeaderText, nameof(ITheme.HeaderBackground), t => t.HeaderBackground),
  ];

  /// <summary>The relative luminance of a colour, 0 (black) to 1 (white).</summary>
  public static double Luminance(Color color) => (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

  /// <summary>The contrast ratio of two colours, 1 (equal) to 21 (black on white), whichever is lighter.</summary>
  public static double Ratio(Color a, Color b) {
    var la = Luminance(a);
    var lb = Luminance(b);
    return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
  }

  /// <summary>The pairs of a theme below <see cref="Minimum"/>.</summary>
  public static IReadOnlyList<ContrastIssue> Check(ITheme theme) {
    ArgumentNullException.ThrowIfNull(theme);
    var issues = new List<ContrastIssue>();
    foreach (var (text, textColor, background, backgroundColor) in Pairs) {
      var ratio = Ratio(textColor(theme), backgroundColor(theme));
      if (ratio < Minimum)
        issues.Add(new(text, background, ratio));
    }

    return issues;
  }

  private static double Linear(byte channel) {
    var c = channel / 255.0;
    return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
  }
}
