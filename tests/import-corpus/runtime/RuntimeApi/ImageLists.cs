using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // Image lists filled, read and trimmed at run time through their Images collection.
  public static class ImageLists {
    public static int Fill(ImageList icons, ImageList copy) {
      icons.Images.Add(SystemIcons.Information);
      icons.Images.Add("warning", SystemIcons.Warning);
      Image first = icons.Images[0];
      copy.Images.Add(first);
      copy.Images.Add("first", first);
      copy.Images.Add(first, Color.Magenta);
      copy.Images.AddRange(new Image[] { first, icons.Images["warning"] });
      copy.Images.AddStrip(first);
      copy.Images[0] = icons.Images[1];
      copy.Images.SetKeyName(1, "renamed");
      copy.Images.RemoveByKey("first");
      copy.Images.RemoveAt(0);
      var count = 0;
      foreach (Image image in copy.Images)
        count += image.Width;
      foreach (string key in copy.Images.Keys)
        count += key.Length;
      if (copy.Images.ContainsKey("renamed") && copy.Images.IndexOfKey("renamed") >= 0 && !copy.Images.IsReadOnly && !copy.Images.Empty)
        count += copy.Images.Count;
      copy.Images.Clear();
      return count;
    }
  }
}
