using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// WinForms' <c>DrawText(TextFormatFlags)</c> of the list view's owner-draw arguments (#765): the flags' horizontal and
/// vertical alignment place the text, which is shortened to fit and drawn in the list's font and the state's colour as
/// the arguments' own <c>DrawText</c> does.
/// </summary>
public static class ListViewDrawCompat {
  extension(DrawListViewItemEventArgs e) {
    /// <summary>Draws the item's label placed as <paramref name="flags"/> say.</summary>
    public void DrawText(TextFormatFlags flags) => e.DrawText(Alignment(flags));
  }

  extension(DrawListViewSubItemEventArgs e) {
    /// <summary>Draws the cell's text placed as <paramref name="flags"/> say.</summary>
    public void DrawText(TextFormatFlags flags) => e.DrawText(Alignment(flags));
  }

  extension(DrawListViewColumnHeaderEventArgs e) {
    /// <summary>Draws the header's caption placed as <paramref name="flags"/> say.</summary>
    public void DrawText(TextFormatFlags flags) => e.DrawText(Alignment(flags));
  }

  /// <summary>The placement <paramref name="flags"/> ask for: left, centred or right, and top, middle or bottom.</summary>
  private static ContentAlignment Alignment(TextFormatFlags flags) {
    var column = (flags & TextFormatFlags.Right) != 0 ? 2 : (flags & TextFormatFlags.HorizontalCenter) != 0 ? 1 : 0;
    var row = (flags & TextFormatFlags.Bottom) != 0 ? 2 : (flags & TextFormatFlags.VerticalCenter) != 0 ? 1 : 0;
    return (ContentAlignment)((row * 3) + column);
  }
}
