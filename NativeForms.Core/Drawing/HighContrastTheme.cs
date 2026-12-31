using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// A high-contrast theme modelled on Windows' "High Contrast Black": white text on black, a yellow
/// selection and a cyan accent. The base a theme resource names with <c>"basedOn": "highContrast"</c>.
/// A theme that follows the desktop uses the desktop's own high-contrast theme whenever one is active.
/// </summary>
public sealed partial class HighContrastTheme : ITheme {
  /// <summary>The shared instance.</summary>
  public static HighContrastTheme Instance { get; } = new();

  /// <inheritdoc/>
  public Color WindowBackground => Color.Black;

  /// <inheritdoc/>
  public Color ControlBackground => Color.Black;

  /// <inheritdoc/>
  public Color ControlText => Color.White;

  /// <inheritdoc/>
  public Color DisabledText => Color.FromArgb(0xFF, 0x3F, 0xF2, 0x3F);

  /// <inheritdoc/>
  public Color FieldBackground => Color.Black;

  /// <inheritdoc/>
  public Color Accent => Color.FromArgb(0xFF, 0x00, 0xFF, 0xFF);

  /// <inheritdoc/>
  public Color SelectionBackground => Color.FromArgb(0xFF, 0xFF, 0xFF, 0x00);

  /// <inheritdoc/>
  public Color SelectionText => Color.Black;

  /// <inheritdoc/>
  public Color Border => Color.White;

  /// <inheritdoc/>
  public Color GridLine => Color.White;

  /// <inheritdoc/>
  public Color HeaderBackground => Color.Black;

  /// <inheritdoc/>
  public Color HeaderText => Color.White;

  /// <inheritdoc/>
  public bool IsHighContrast => true;

  /// <inheritdoc/>
  public Font DefaultFont { get; } = new("Segoe UI", 9f);

  /// <inheritdoc/>
  public int RowHeight => 22;

  /// <inheritdoc/>
  public int ScrollBarSize => 16;

  /// <inheritdoc/>
  public int DoubleClickTime => 500;

  /// <inheritdoc/>
  /// <remarks>Square, which is what a desktop that does not say otherwise draws.</remarks>
  public int ButtonCornerRadius => 0;
}
