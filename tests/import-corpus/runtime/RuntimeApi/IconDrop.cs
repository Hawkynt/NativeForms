using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // An icon list whose items are dropped where the mouse lets go.
  public static class IconDrop {
    public static void Drop(ListView list, ListViewItem item, Point screen) {
      var client = list.PointToClient(screen);
      item.Position = new Point(client.X, client.Y);
    }

    public static Point Where(ListViewItem item) => item.Position;
  }
}
