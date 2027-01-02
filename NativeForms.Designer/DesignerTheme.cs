using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's own light and dark themes: a current palette (Fluent-like neutrals, rounded buttons),
/// the accent colour from the desktop or the user's choice, and the desktop theme's fonts and metrics
/// (default font, row height, scroll bar size, double-click time, check box size), so they fit the
/// platform they run on.
/// </summary>
internal sealed class DesignerTheme : ITheme {
  private readonly ITheme _metrics;

  private DesignerTheme(ITheme metrics, bool dark, Color accent) {
    _metrics = metrics;
    this.IsDark = dark;
    this.Accent = Opaque(accent);
    var selection = dark ? Mix(this.Accent, Color.Black, 0.15) : Mix(this.Accent, Color.Black, 0.10);
    this.SelectionBackground = selection;
    this.SelectionText = Contrast(Color.White, selection) >= Contrast(Color.Black, selection) ? Color.White : Color.Black;
    if (dark) {
      this.WindowBackground = Color.FromArgb(0x20, 0x20, 0x20);
      this.ControlBackground = Color.FromArgb(0x2B, 0x2B, 0x2B);
      this.ControlText = Color.FromArgb(0xF3, 0xF3, 0xF3);
      this.DisabledText = Color.FromArgb(0x8A, 0x8A, 0x8A);
      this.FieldBackground = Color.FromArgb(0x1C, 0x1C, 0x1C);
      this.Border = Color.FromArgb(0x4A, 0x4A, 0x4A);
      this.GridLine = Color.FromArgb(0x38, 0x38, 0x38);
      this.HeaderBackground = Color.FromArgb(0x2D, 0x2D, 0x2D);
      this.HeaderText = Color.FromArgb(0xE6, 0xE6, 0xE6);
    } else {
      this.WindowBackground = Color.FromArgb(0xF3, 0xF3, 0xF3);
      this.ControlBackground = Color.FromArgb(0xFB, 0xFB, 0xFB);
      this.ControlText = Color.FromArgb(0x1B, 0x1B, 0x1B);
      this.DisabledText = Color.FromArgb(0x6E, 0x6E, 0x6E);
      this.FieldBackground = Color.White;
      this.Border = Color.FromArgb(0xD1, 0xD1, 0xD1);
      this.GridLine = Color.FromArgb(0xE5, 0xE5, 0xE5);
      this.HeaderBackground = Color.FromArgb(0xEE, 0xEE, 0xEE);
      this.HeaderText = Color.FromArgb(0x1B, 0x1B, 0x1B);
    }
  }

  /// <summary>The light theme on a desktop theme's metrics, with an accent (the desktop's when <see langword="null"/>).</summary>
  public static DesignerTheme Light(ITheme desktop, Color? accent = null) {
    ArgumentNullException.ThrowIfNull(desktop);
    return new(desktop, dark: false, accent ?? desktop.Accent);
  }

  /// <summary>The dark theme on a desktop theme's metrics, with an accent (the desktop's when <see langword="null"/>).</summary>
  public static DesignerTheme Dark(ITheme desktop, Color? accent = null) {
    ArgumentNullException.ThrowIfNull(desktop);
    return new(desktop, dark: true, accent ?? desktop.Accent);
  }

  /// <summary>Whether this is the dark variant.</summary>
  public bool IsDark { get; }

  /// <inheritdoc/>
  public Color WindowBackground { get; }

  /// <inheritdoc/>
  public Color ControlBackground { get; }

  /// <inheritdoc/>
  public Color ControlText { get; }

  /// <inheritdoc/>
  public Color DisabledText { get; }

  /// <inheritdoc/>
  public Color FieldBackground { get; }

  /// <inheritdoc/>
  public Color Accent { get; }

  /// <inheritdoc/>
  public Color SelectionBackground { get; }

  /// <inheritdoc/>
  public Color SelectionText { get; }

  /// <inheritdoc/>
  public Color Border { get; }

  /// <inheritdoc/>
  public Color GridLine { get; }

  /// <inheritdoc/>
  public Color HeaderBackground { get; }

  /// <inheritdoc/>
  public Color HeaderText { get; }

  /// <inheritdoc/>
  public bool IsHighContrast => false;

  /// <inheritdoc/>
  public Font DefaultFont => _metrics.DefaultFont;

  /// <inheritdoc/>
  public int RowHeight => _metrics.RowHeight;

  /// <inheritdoc/>
  public int ScrollBarSize => _metrics.ScrollBarSize;

  /// <inheritdoc/>
  public int DoubleClickTime => _metrics.DoubleClickTime;

  /// <inheritdoc/>
  public int CheckBoxSize => _metrics.CheckBoxSize;

  /// <summary>Rounded buttons, as current desktop styles draw them.</summary>
  public int ButtonCornerRadius => 4;

  /// <summary>The WCAG contrast ratio of two colours (1 to 21).</summary>
  internal static double Contrast(Color a, Color b) {
    var (la, lb) = (Luminance(a), Luminance(b));
    return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
  }

  private static double Luminance(Color c) {
    static double Channel(int v) {
      var s = v / 255.0;
      return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }

    return (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
  }

  private static Color Opaque(Color c) => Color.FromArgb(0xFF, c.R, c.G, c.B);

  private static Color Mix(Color a, Color b, double amount)
    => Color.FromArgb(0xFF, (int)Math.Round(a.R + ((b.R - a.R) * amount)), (int)Math.Round(a.G + ((b.G - a.G) * amount)), (int)Math.Round(a.B + ((b.B - a.B) * amount)));
}
