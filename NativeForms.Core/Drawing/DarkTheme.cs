using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// A neutral dark-mode theme, the dark counterpart of <see cref="DefaultTheme"/>: the base a theme
/// resource names with <c>"basedOn": "dark"</c>. Values approximate the Fluent dark palette.
/// </summary>
public sealed partial class DarkTheme : ITheme {
  /// <summary>The shared instance.</summary>
  public static DarkTheme Instance { get; } = new();

  /// <inheritdoc/>
  public Color WindowBackground => Color.FromArgb(0xFF, 0x20, 0x20, 0x20);

  /// <inheritdoc/>
  public Color ControlBackground => Color.FromArgb(0xFF, 0x2B, 0x2B, 0x2B);

  /// <inheritdoc/>
  public Color ControlText => Color.FromArgb(0xFF, 0xF3, 0xF3, 0xF3);

  /// <inheritdoc/>
  public Color DisabledText => Color.FromArgb(0xFF, 0x7A, 0x7A, 0x7A);

  /// <inheritdoc/>
  public Color FieldBackground => Color.FromArgb(0xFF, 0x1C, 0x1C, 0x1C);

  /// <inheritdoc/>
  public Color Accent => Color.FromArgb(0xFF, 0x4C, 0xC2, 0xFF);

  /// <inheritdoc/>
  public Color SelectionBackground => Color.FromArgb(0xFF, 0x00, 0x78, 0xD4);

  /// <inheritdoc/>
  public Color SelectionText => Color.White;

  /// <inheritdoc/>
  public Color Border => Color.FromArgb(0xFF, 0x48, 0x48, 0x48);

  /// <inheritdoc/>
  public Color GridLine => Color.FromArgb(0xFF, 0x38, 0x38, 0x38);

  /// <inheritdoc/>
  public Color HeaderBackground => Color.FromArgb(0xFF, 0x2D, 0x2D, 0x2D);

  /// <inheritdoc/>
  public Color HeaderText => Color.FromArgb(0xFF, 0xE0, 0xE0, 0xE0);

  /// <inheritdoc/>
  public bool IsHighContrast => false;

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
