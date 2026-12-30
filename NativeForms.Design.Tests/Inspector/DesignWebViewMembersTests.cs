namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #465: the <see cref="WebView"/> options and events taken over from the Windows Forms <c>WebBrowser</c> reach
/// the designer — listed by the catalog, edited in the property grid, written into <c>InitializeComponent</c>
/// and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignWebViewMembersTests {
  private const string Designer = """
    partial class Reader {
      private void InitializeComponent() {
        this.web = new WebView();
        this.SuspendLayout();
        this.web.Name = "web";
        this.Controls.Add(this.web);
        this.ResumeLayout(false);
      }
      private WebView web;
    }

    """;

  private static readonly string[] _options = ["AllowExternalDrop", "AllowNavigation", "ContextMenuEnabled", "ScriptDialogsEnabled", "ScrollBarsEnabled", "ShortcutsEnabled"];

  [Test]
  public void The_catalog_offers_the_options_and_events() {
    var info = ToolkitCatalog.Catalog.Find("WebView")!;

    Assert.Multiple(() => {
      Assert.That(_options.Where(p => info.FindProperty(p) is null), Is.Empty);
      Assert.That(new[] { "DocumentCompleted", "DownloadStarting", "NewWindow", "ProgressChanged" }.Where(e => info.FindEvent(e) is null), Is.Empty);
    });
  }

  [Test]
  public void Option_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "web");
    Assert.Multiple(() => {
      foreach (var option in _options) {
        Assert.That(inspector.PropertyRows.Row(option).Editor, Is.EqualTo(PropertyGridEditor.Boolean), option);
        Assert.That(inspector.PropertyRows.Row(option).Get(), Is.EqualTo("True"), option + ": the Windows Forms default");
      }

      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("DocumentCompleted").And.Contain("NewWindow").And.Contain("ProgressChanged").And.Contain("DownloadStarting"));
    });

    foreach (var option in _options)
      Assert.That(inspector.SetValue(option, "False"), Is.True, option);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var web = (WebView)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("web")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(written, Does.Contain("this.web.AllowNavigation = false;").And.Contain("this.web.ShortcutsEnabled = false;"), written);
      Assert.That((web.AllowNavigation, web.AllowExternalDrop, web.ContextMenuEnabled, web.ScriptDialogsEnabled, web.ScrollBarsEnabled, web.ShortcutsEnabled),
        Is.EqualTo((false, false, false, false, false, false)));
    });
  }
}
