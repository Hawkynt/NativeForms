using System.Windows.Forms;

namespace RuntimeApi {
  // A details list whose columns are built and trimmed at run time.
  public static class ListColumns {
    public static int Build(ListView list) {
      list.Columns.Add("Name", 120, HorizontalAlignment.Left);
      list.Columns.Add("Size", 60);
      list.Columns.Add("type", "Type");
      list.Columns.Add("date", "Date", 90);
      list.Columns.Add("kind", "Kind", 70, HorizontalAlignment.Center, 0);
      list.Columns.Add("tag", "Tag", 50, HorizontalAlignment.Right, "label");
      list.Columns.Insert(0, "First", 40);
      list.Columns.Insert(0, "First", 40, HorizontalAlignment.Right);
      list.Columns.Insert(0, "k", "Key");
      list.Columns.Insert(0, "k2", "Key 2", 30);
      list.Columns.Insert(0, "k3", "Key 3", 30, HorizontalAlignment.Left, 1);
      list.Columns.Insert(0, "k4", "Key 4", 30, HorizontalAlignment.Left, "image");
      var column = list.Columns[0];
      column.Name = "renamed";
      if (list.Columns.ContainsKey("renamed") && column.ListView == list)
        list.Columns.RemoveByKey("type");
      return list.Columns.IndexOfKey("date") + column.Index;
    }
  }
}
