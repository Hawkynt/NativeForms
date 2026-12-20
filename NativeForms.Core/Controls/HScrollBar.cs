using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>A horizontal <see cref="ScrollBar"/>: arrows at the left and right ends, the thumb
/// travels along the x-axis.</summary>
[DesignerCategory("Containers and layout")]
public class HScrollBar : ScrollBar {
  /// <inheritdoc/>
  private protected override bool IsVertical => false;

  /// <summary>The Windows Forms default: 80 by the system scroll-bar height (17 at 96 dpi).</summary>
  protected override Size DefaultSize => new(80, 17);
}
