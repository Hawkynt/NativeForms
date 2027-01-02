using System.Windows.Forms;

namespace RuntimeApi {
  // Walks a tab control's pages by their count.
  public static class Tabs {
    public static string Last(TabControl tabs) => tabs.TabCount == 0 ? "" : tabs.TabPages[tabs.TabCount - 1].Text;
  }
}
