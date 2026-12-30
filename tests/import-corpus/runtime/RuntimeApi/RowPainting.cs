using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A list box that paints its rows in colours of its own and makes every row as tall as it wants.
  public class StripedList : ListBox {
    public StripedList() {
      DrawMode = DrawMode.OwnerDrawVariable;
    }

    protected override void OnDrawItem(DrawItemEventArgs e) {
      var back = e.Index % 2 == 0 ? Color.Beige : Color.White;
      using (var striped = new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State, Color.Navy, back)) {
        striped.DrawBackground();
        base.OnDrawItem(striped);
      }
    }

    protected override void OnMeasureItem(MeasureItemEventArgs e) {
      var tall = new MeasureItemEventArgs(e.Graphics, e.Index, 24);
      base.OnMeasureItem(tall);
      e.ItemHeight = tall.ItemHeight;
    }
  }

  // A list box that frames each row itself before the toolkit paints it a pixel inside.
  public class FramedList : ListBox {
    protected override void OnDrawItem(DrawItemEventArgs e) {
      e.Graphics.FillRectangle(Brushes.Gainsboro, e.Bounds);
      using (var inner = new DrawItemEventArgs(e.Graphics, e.Font, Rectangle.Inflate(e.Bounds, -1, -1), e.Index, e.State))
        base.OnDrawItem(inner);
    }
  }

  public class PlainRow {
    public static DrawItemEventArgs For(DrawItemEventArgs e) => new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, DrawItemState.None);

    public static MeasureItemEventArgs Measure(MeasureItemEventArgs e) => new MeasureItemEventArgs(e.Graphics, e.Index);
  }
}
