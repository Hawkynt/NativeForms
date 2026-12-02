using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>A vertical <see cref="ScrollBar"/>: arrows at the top and bottom ends, the thumb
/// travels along the y-axis.</summary>
public class VScrollBar : ScrollBar {
  /// <inheritdoc/>
  private protected override bool IsVertical => true;

  /// <summary>The Windows Forms default: the system scroll-bar width (17 at 96 dpi) by 80.</summary>
  protected override Size DefaultSize => new(17, 80);
}
