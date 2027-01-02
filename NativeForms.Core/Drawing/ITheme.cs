using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The palette, font and metrics an owner-drawn control uses so it matches the host desktop. Backends
/// populate it from the OS (uxtheme/<c>GetSysColor</c> on Windows, <c>GtkStyleContext</c> on GTK,
/// <c>NSColor</c> on macOS); <see cref="DefaultTheme"/> is the fallback for headless/test use. Painting
/// exclusively through these members is what lets a custom control look native in light or dark mode.
/// A theme is an immutable snapshot: after the desktop changes, the backend raises
/// <see cref="Backends.IPlatformBackend.ThemeChanged"/> and serves a fresh instance.
/// Pixel metrics (<see cref="RowHeight"/>, <see cref="ScrollBarSize"/>) are logical: they are sized
/// for the primary monitor's current scale, so painting them 1:1 there is correct; mapping onto
/// another monitor's scale goes through <see cref="Control.LogicalToDevice(int)"/>.
/// </summary>
public interface ITheme {
  /// <summary>Background of a top-level window.</summary>
  Color WindowBackground { get; }

  /// <summary>Background of a control surface (panels, buttons at rest).</summary>
  Color ControlBackground { get; }

  /// <summary>Primary text color on a control.</summary>
  Color ControlText { get; }

  /// <summary>Text color for disabled elements.</summary>
  Color DisabledText { get; }

  /// <summary>Background of editable/list fields (text boxes, list boxes, grid cells).</summary>
  Color FieldBackground { get; }

  /// <summary>The system accent color (focus, checkmarks, selection tint).</summary>
  Color Accent { get; }

  /// <summary>Background of a selected item.</summary>
  Color SelectionBackground { get; }

  /// <summary>Text color on a selected item.</summary>
  Color SelectionText { get; }

  /// <summary>Border/separator color.</summary>
  Color Border { get; }

  /// <summary>Grid line color for tabular controls.</summary>
  Color GridLine { get; }

  /// <summary>
  /// The thin dark frame colour of the desktop — what Windows calls <c>COLOR_WINDOWFRAME</c>
  /// (<c>SystemColors.WindowFrame</c>), and what a WinForms <c>DataGridView</c> draws its cell lines in.
  /// </summary>
  /// <remarks>Defaults to <see cref="Border"/> moved halfway toward <see cref="ControlText"/>, so a theme
  /// that does not query it still gets a line darker than its borders; in high contrast it is the text
  /// colour.</remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  Color WindowFrame => this.IsHighContrast
      ? this.ControlText
      : Color.FromArgb(0xFF, (this.Border.R + this.ControlText.R) / 2, (this.Border.G + this.ControlText.G) / 2, (this.Border.B + this.ControlText.B) / 2);
#else
  Color WindowFrame { get; }
#endif

  /// <summary>Background of a column/row header.</summary>
  Color HeaderBackground { get; }

  /// <summary>Text color of a header.</summary>
  Color HeaderText { get; }

  /// <summary>
  /// Whether the desktop runs a high-contrast scheme (Windows: <c>SPI_GETHIGHCONTRAST</c>; GTK: a
  /// HighContrast theme name). Owner-drawn chrome that would blend colors should fall back to the
  /// plain palette entries while this is set.
  /// </summary>
  bool IsHighContrast { get; }

  /// <summary>The default UI font.</summary>
  Font DefaultFont { get; }

  /// <summary>The natural height of a list/grid row, in logical pixels (primary-monitor scale).</summary>
  int RowHeight { get; }

  /// <summary>The thickness of a scrollbar, in logical pixels (primary-monitor scale).</summary>
  int ScrollBarSize { get; }

  /// <summary>
  /// The maximum interval, in milliseconds, between two clicks that count as a double-click —
  /// the user's own setting (<c>GetDoubleClickTime</c> on Windows, the
  /// <c>gtk-double-click-time</c> setting on GTK), 500 in the fallback theme.
  /// </summary>
  int DoubleClickTime { get; }

  /// <summary>
  /// The corner radius the desktop rounds a push button to, in logical pixels; 0 for square corners.
  /// </summary>
  /// <remarks>
  /// Queried rather than chosen, and defaulted so a backend that has not been taught it keeps the
  /// square face it drew before. An owner-drawn button face sits next to real ones — the gallery has
  /// a painted button and a widget button side by side on its first page — and a square frame beside
  /// a rounded one is the tell that gives an owner-drawn control away. It is on <see cref="ITheme"/>
  /// rather than in the renderer because the answer belongs to the desktop: GTK reads it from the
  /// button's own style context, so it follows the user's theme rather than a number picked here.
  /// </remarks>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int ButtonCornerRadius => 0;
#else
  int ButtonCornerRadius { get; }
#endif

  /// <summary>
  /// The edge length of a check-box square and a radio-button circle, in pixels at the primary
  /// monitor's scale — what the platform's own glyph measures (on Windows the visual style's part
  /// size at the DPI, or 13 × scale in the classic theme). Painted check boxes, radio buttons and the
  /// check columns of lists, trees and grids size their glyph from it, so a painted twin matches the
  /// widget beside it at any DPI. 14 by default.
  /// </summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  int CheckBoxSize => GlyphRenderer.CheckBoxSize;
#else
  int CheckBoxSize { get; }
#endif
}
