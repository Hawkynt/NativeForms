using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.ProgressBarRenderer</c>: the bar as the toolkit's
/// <see cref="ThemePart.ProgressTrack"/> and the filled part as its <see cref="ThemePart.ProgressFill"/>, each
/// horizontal or vertical.
/// </summary>
public static class ProgressBarRenderer {
  /// <summary>Always <see langword="true"/>: every backend draws the parts, natively or from the theme.</summary>
  public static bool IsSupported => true;

  /// <summary>The width of one chunk of the fill, as uxtheme's classic progress bar.</summary>
  public static int ChunkThickness => 8;

  /// <summary>The gap between two chunks of the fill.</summary>
  public static int ChunkSpaceThickness => 2;

  /// <summary>Draws the empty horizontal bar.</summary>
  public static void DrawHorizontalBar(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "PROGRESS", 1, 0, bounds);

  /// <summary>Draws the empty vertical bar.</summary>
  public static void DrawVerticalBar(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "PROGRESS", 2, 0, bounds);

  /// <summary>Draws the fill of a horizontal bar into <paramref name="bounds"/>.</summary>
  public static void DrawHorizontalChunks(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "PROGRESS", 3, 0, bounds);

  /// <summary>Draws the fill of a vertical bar into <paramref name="bounds"/>.</summary>
  public static void DrawVerticalChunks(Graphics g, Rectangle bounds) => VisualStyleParts.Draw(g, "PROGRESS", 4, 0, bounds);
}
