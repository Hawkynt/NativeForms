using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#267: the Layout tab's Tab order group.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerTabOrderTests {
  private sealed class Prompts : IDesignerPrompts {
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;
    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public void ShowError(string message) { }
  }

  private static DesignerWindow Open(ScratchFolder scratch) {
    var window = new DesignerWindow(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    return window;
  }

  private static bool IsChecked(DesignerWindow window, string id)
    => window.Commands[id].Views.OfType<RibbonToggleButton>().Single().Checked;

  [Test]
  public void The_Layout_tab_has_a_tab_order_group() {
    var window = new DesignerWindow(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    var group = window.Ribbon.Tabs.Single(t => t.Text == "Layout").Groups.Single(g => g.Text == "Tab order");
    Assert.Multiple(() => {
      Assert.That(group.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")), Is.EqualTo(new[] { "Automatic", "After selection", "Set by clicking" }));
      Assert.That(window.Commands["taborder.auto"].Enabled, Is.False, "no form open");
    });
  }

  [Test]
  public void Automatic_numbers_the_form_and_the_overlay_toggles_and_ends_with_Escape() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    // A button dropped at the form's top-left corner sits above okButton, so it comes first.
    Assert.That(window.AddFromToolbox("Button"), Is.EqualTo("button1"));
    window.Commands["taborder.auto"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.Session!.History.Text, Does.Contain("this.okButton.TabIndex = 1;"));
      Assert.That(window.Session.History.UndoDescription, Is.EqualTo("Tab order"));
    });

    window.Surface!.Selection.Set("okButton");
    Assert.That(window.Commands["taborder.after"].Enabled, Is.True);

    window.Commands["taborder.manual"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.Surface.TabOrderMode, Is.True);
      Assert.That(IsChecked(window, "taborder.manual"), Is.True);
      Assert.That(window.StatusText, Does.Contain("Esc ends"));
    });

    window.Surface.KeyDown(Keys.Escape, KeyModifiers.None);
    Assert.Multiple(() => {
      Assert.That(window.Surface.TabOrderMode, Is.False);
      Assert.That(IsChecked(window, "taborder.manual"), Is.False, "the ribbon follows Escape on the surface");
    });
  }
}
