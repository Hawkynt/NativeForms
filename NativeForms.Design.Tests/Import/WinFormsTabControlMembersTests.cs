namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: the <c>TabControl</c> and <c>TabPages</c> members in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsTabControlMembersTests {
  [Test]
  public void The_tab_control_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Host.cs"] = """
        using System.Windows.Forms;
        class Host : Form {
          readonly TabControl tabs = new TabControl();
          readonly TabPage general = new TabPage();
          readonly TextBox name = new TextBox();
          public void Arrange() {
            if (tabs.TabCount > 1)
              tabs.SelectTab(tabs.TabCount - 1);
            tabs.SelectTab(general);
            tabs.SelectTab("general");
            tabs.DeselectTab(0);
            tabs.TabPages.Insert(0, "files", "Files");
            tabs.TabPages.Insert(1, new TabPage("Help"));
            tabs.TabPages.Add("log", "Log", 2);
            if (tabs.TabPages.ContainsKey("log") && tabs.TabPages.Contains(general))
              tabs.TabPages.RemoveByKey("log");
            tabs.TabPages.RemoveAt(tabs.TabPages.IndexOfKey("files"));
            tabs.TabPages[0] = new TabPage("First");
            var page = TabPage.GetTabPageOfComponent(name);
            if (page != null && tabs.GetControl(0) == page)
              tabs.RemoveAll();
          }
        }
        class Tabs : TabControl {
          protected override string GetToolTipText(object item) => "tip";
          protected override void UpdateTabSelection(bool updateFocus) => base.UpdateTabSelection(updateFocus);
          protected override object[] GetItems() => base.GetItems();
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Host.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Host.cs"]);
  }
}
