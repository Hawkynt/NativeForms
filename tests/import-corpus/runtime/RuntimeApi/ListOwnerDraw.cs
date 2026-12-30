using System.Windows.Forms;

namespace RuntimeApi {
  // An owner-drawn details list: right-aligned sizes, centred headers, the rest left to the list.
  public static class ListOwnerDraw {
    public static void Hook(ListView list) {
      list.OwnerDraw = true;
      list.DrawColumnHeader += (s, e) => {
        e.DrawBackground();
        e.DrawText(TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
      };
      list.DrawItem += (s, e) => {
        if (list.View != View.Details) {
          e.DrawBackground();
          e.DrawText(TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
      };
      list.DrawSubItem += (s, e) => {
        var flags = TextFormatFlags.VerticalCenter;
        if (e.ColumnIndex > 0 && e.SubItem != null && e.SubItem.Text.EndsWith("KB"))
          flags |= TextFormatFlags.Right;
        e.DrawBackground();
        e.DrawText(flags);
        e.DrawFocusRectangle(e.Bounds);
      };
    }
  }
}
