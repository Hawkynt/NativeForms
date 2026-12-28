using System.Drawing;
using FastColoredTextBoxNS;

namespace Snippets {
  /// <summary>A style that draws itself.</summary>
  internal sealed class BoxStyle : Style {
    public override void Draw(Graphics gr, Point position, Range range) {
      var size = GetSizeOfRange(range);
      gr.DrawRectangle(Pens.Red, new Rectangle(position, size));
    }
  }
}
