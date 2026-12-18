using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

[TestFixture]
internal sealed class ReadmeDesignerTests {
  [Test]
  public void The_print_quote_opens_with_live_controls_and_survives_an_edit() {
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    var file = Path.Combine(root!.FullName, "examples", "PrintQuote", "QuoteForm.Designer.cs");
    var window = new DesignerWindow(new SmokePrompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Open(file), Is.True, file);
    var surface = window.Surface!;
    Assert.That(window.Rules!.Findings, Is.Empty);
    Assert.That((surface.Scene.Find("quantity") as NumericUpDown)?.Value, Is.EqualTo(250));
    Assert.That((surface.Scene.Find("paper") as ComboBox)?.SelectedItem, Is.EqualTo("Matte 170 gsm"));
    Assert.That(surface.Scene.Find("total")?.Text, Is.EqualTo("USD 120.00"));
    Assert.That(surface.Scene.Find("copyQuote"), Is.TypeOf<Button>());
    Assert.That(surface.History.Document.Components.Select(c => surface.Scene.Find(c.Name)), Has.None.InstanceOf<DesignPlaceholder>());
    surface.Selection.Set("copyQuote");
    Assert.That(window.InspectorView!.Inspector.SetValue("Text", "Copy estimate"), Is.True);
    Assert.That(surface.Scene.Find("copyQuote")!.Text, Is.EqualTo("Copy estimate"));
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.Scene.Find("copyQuote")!.Text, Is.EqualTo("Copy quote"));
    Assert.That(window.Session!.IsDirty, Is.False);
  }
}
