using System.Windows.Forms;

namespace RuntimeApi {
  // A folder view filled from keys and icons, its entries found, moved and dropped by key.
  public static class ListItemKeys {
    public static void Fill(ListView list) {
      list.Columns.Add("name", "Name", 160);
      list.Columns.Add("size", "Size", 80);
      list.Items.Add("Readme");
      list.Items.Add("Notes", 1);
      list.Items.Add("Logo", "image");
      list.Items.Add("docs", "Documents", 0);
      list.Items.Add("pics", "Pictures", "folder");
      list.Items.Insert(0, "Top");
      list.Items.Insert(1, "Second", 2);
      list.Items.Insert(2, "Third", "file");
      list.Items.Insert(3, "music", "Music", 0);
      var video = list.Items.Insert(4, "video", "Videos", "folder");
      video.SubItems.Add("4 GB").Name = "size";
    }

    public static string Describe(ListView list) {
      var docs = list.Items["docs"];
      var width = list.Columns["size"]?.Width ?? 0;
      return (docs?.Text ?? "") + width + list.Items.IndexOfKey("pics") + list.Items.ContainsKey("music");
    }

    public static int Drop(ListView list, string key) {
      var found = list.Items.Find(key, true);
      list.Items.RemoveByKey(key);
      return found.Length;
    }
  }
}
