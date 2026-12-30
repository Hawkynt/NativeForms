using System.Windows.Forms;

namespace RuntimeApi {
  // A report list whose columns fit their content once it is filled, the last one reaching the edge.
  public static class ListColumnsFit {
    public static void Fit(ListView list) {
      list.AutoResizeColumns(ColumnHeaderAutoResizeStyle.ColumnContent);
      list.AutoResizeColumn(list.Columns.Count - 1, ColumnHeaderAutoResizeStyle.HeaderSize);
      var first = list.Columns[0];
      first.AutoResize(ColumnHeaderAutoResizeStyle.HeaderSize);
      var copy = (ColumnHeader)first.Clone();
      if (first.ImageList == list.SmallImageList)
        list.Columns.Add(copy);
    }
  }
}
