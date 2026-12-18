using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

[TestFixture]
[NonParallelizable]
internal sealed class DesignerCultureTests {
  private static DesignerWindow Open(ScratchFolder scratch) {
    var path = scratch.MainForm();
    var document = DesignDocument.Parse(File.ReadAllText(path));
    var localization = DesignLocalization.Open(document, path);
    document.SetProperty("okButton", "Size", DesignValue.Size(75, 28));
    localization.SetLocalizable(true);
    localization.SetValue("okButton", "Text", "de", DesignValue.String("Änderungen für dieses Konto übernehmen"));
    localization.SetValue("this", "Text", "de-CH", DesignValue.String("Einstellungen"));
    localization.SetValue("okButton", "Text", "ar", DesignValue.String("حسنا"));
    localization.Save();
    File.WriteAllText(path, document.Write());
    var window = new DesignerWindow(new SmokePrompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Open(path), Is.True);
    return window;
  }

  [Test]
  public void Localized_text_and_size_edits_target_one_resource_file_and_support_undo() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var before = Directory.GetFiles(scratch.Path).ToDictionary(f => f, File.ReadAllBytes);
    Assert.That(window.CulturePicker.DropDownItems.Select(i => i.Text), Is.EquivalentTo(new[] { "Default", "de", "de-CH", "ar" }));
    window.CulturePicker.DropDownItems.Single(i => i.Text == "de").PerformClick();
    Assert.That(window.Culture, Is.EqualTo("de"));
    var surface = window.Surface!;
    Assert.That(surface.Scene.Find("okButton")!.Text, Does.StartWith("Änderungen"));
    Assert.That(window.CultureBanner.Text, Does.Contain("de"));
    Assert.That(window.Rules!.Findings.Any(f => f.Component == "okButton" && f.RuleId == "NFD2320"), Is.True);
    Assert.That(window.ErrorList.Items.Count, Is.Positive);
    Assert.That(window.Session!.IsDirty, Is.False);
    var edit = surface.Commands.Execute("property.set", """{"component":"okButton","property":"Text","value":"Weiter"}""");
    Assert.That(edit.Changed, Is.True, edit.Error);
    Assert.That(window.Session.IsDirty, Is.True);
    Assert.That(window.Rules.Findings.Any(f => f.RuleId == "NFD2320"), Is.False);
    Assert.That(surface.Undo(), Is.True);
    Assert.That(window.Session.IsDirty, Is.False);
    Assert.That(surface.Redo(), Is.True);
    var resize = surface.Commands.Execute("component.resize", """{"changes":[{"component":"okButton","x":14,"y":12,"width":115,"height":30}]}""");
    Assert.That(resize.Changed, Is.True, resize.Error);
    Assert.That(window.Save(), Is.True);
    Assert.That(window.Session.IsDirty, Is.False);
    var resources = ResxDocument.Load(scratch.File("MainForm.de.resx"));
    Assert.That(resources.Find("okButton.Text")!.Value, Is.EqualTo("Weiter"));
    Assert.That(resources.Find("okButton.Size")!.Value, Is.EqualTo("115, 30"));
    foreach (var (file, bytes) in before.Where(p => p.Key != scratch.File("MainForm.de.resx")))
      Assert.That(File.ReadAllBytes(file), Is.EqualTo(bytes), file);
    Assert.That(window.SelectCulture(""), Is.True);
    Assert.That(window.Surface!.Scene.Find("okButton")!.Text, Is.EqualTo("OK"));
  }

  [Test]
  public void Fallback_uses_parent_translations_and_switching_preserves_pending_edits() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    Assert.That(window.SelectCulture("de-CH"), Is.True);
    Assert.That(window.Surface!.Scene.RootText, Is.EqualTo("Einstellungen"));
    Assert.That(window.Surface.Scene.Find("okButton")!.Text, Does.StartWith("Änderungen"));
    Assert.That(window.Surface.Commands.Execute("property.set", """{"component":"okButton","property":"Text","value":"Los"}""").Changed, Is.True);
    Assert.That(window.SelectCulture("de"), Is.True);
    Assert.That(window.Surface.Scene.Find("okButton")!.Text, Does.StartWith("Änderungen"));
    Assert.That(window.SelectCulture("de-CH"), Is.True);
    Assert.That(window.Surface.Scene.Find("okButton")!.Text, Is.EqualTo("Los"));
    Assert.That(window.SelectCulture("bad-culture"), Is.False);
    Assert.That(window.Culture, Is.EqualTo("de-CH"));
    Assert.That(window.Save(), Is.True);
    Assert.That(ResxDocument.Load(scratch.File("MainForm.de-CH.resx")).Find("okButton.Text")!.Value, Is.EqualTo("Los"));
  }

  [Test]
  public void Save_as_copies_pending_and_untouched_cultures_without_modifying_the_source() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var before = File.ReadAllBytes(scratch.File("MainForm.de.resx"));
    Assert.That(window.SelectCulture("de"), Is.True);
    window.Surface!.Selection.Set("okButton");
    Assert.That(window.InspectorView!.Inspector.SetValue("Text", "Weiter"), Is.True);
    Assert.That(window.SaveAs(scratch.File("Copy.cs")), Is.True);
    Assert.That(File.ReadAllBytes(scratch.File("MainForm.de.resx")), Is.EqualTo(before));
    Assert.That(ResxDocument.Load(scratch.File("Copy.de.resx")).Find("okButton.Text")!.Value, Is.EqualTo("Weiter"));
    Assert.That(window.SelectCulture("ar"), Is.True);
    Assert.That(window.Surface.Scene.Find("okButton")!.Text, Is.EqualTo("حسنا"));
  }

  [Test]
  public void Returning_to_an_existing_code_tab_restores_the_default_surface_and_keeps_translation_edits() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var code = window.ViewCode()!;
    Assert.That(window.SelectCulture("de"), Is.True);
    window.Surface!.Selection.Set("okButton");
    Assert.That(window.InspectorView!.Inspector.SetValue("Text", "Weiter"), Is.True);
    code.Pane.Activate();
    Assert.That(window.Culture, Is.Empty);
    Assert.That(window.Panes.ActiveContent, Is.SameAs(code.Pane));
    Assert.That(window.SelectCulture("de"), Is.True);
    Assert.That(window.Surface.Scene.Find("okButton")!.Text, Is.EqualTo("Weiter"));
  }

  [Test]
  public void Existing_satellite_prevents_partial_save_as() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    File.WriteAllText(scratch.File("Copy.de.resx"), "existing");
    Assert.That(window.SaveAs(scratch.File("Copy.cs")), Is.False);
    Assert.That(File.ReadAllText(scratch.File("Copy.de.resx")), Is.EqualTo("existing"));
    Assert.That(Directory.GetFiles(scratch.Path, "Copy.*"), Is.EquivalentTo(new[] { scratch.File("Copy.de.resx") }));
  }

  [Test]
  public void Saving_a_translation_never_overwrites_a_concurrent_resource_edit() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    Assert.That(window.SelectCulture("de"), Is.True);
    window.Surface!.Commands.Execute("property.set", """{"component":"okButton","property":"Text","value":"Los"}""");
    var path = scratch.File("MainForm.de.resx");
    var disk = ResxDocument.Load(path);
    disk.SetValue("okButton.Text", "Andere Änderung");
    disk.Save(path);
    Assert.That(window.Save(), Is.False);
    Assert.That(window.Session!.IsDirty, Is.True);
    Assert.That(ResxDocument.Load(path).Find("okButton.Text")!.Value, Is.EqualTo("Andere Änderung"));
  }

  [Test]
  public void Arabic_mirrors_the_preview_without_writing_the_mirror_into_resources_or_source() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var neutral = window.Session!.History.Text;
    Assert.That(window.SelectCulture("ar"), Is.True);
    var surface = window.Surface!;
    var button = surface.Scene.Find("okButton")!;
    Assert.That(surface.Scene.Root.RightToLeft, Is.EqualTo(RightToLeft.Yes));
    Assert.That(button.Left, Is.EqualTo(12), "Native widgets already mirror logical bounds");
    Assert.That(surface.Scene.BoundsOf("okButton").Left, Is.EqualTo(400 - 12 - button.Width));
    Assert.That(surface.Scene.HitTest(new(333, 21)), Is.EqualTo("okButton"));
    Assert.That(surface.Scene.HitTest(new(34, 21)), Is.EqualTo("this"));
    surface.MouseDown(new(333, 21), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(313, 21));
    surface.MouseUp(new(313, 21));
    Assert.That(surface.Scene.Find("okButton")!.Left, Is.EqualTo(32));
    Assert.That(surface.MoveBy(1, 0, false), Is.True);
    Assert.That(surface.Scene.Find("okButton")!.Left, Is.EqualTo(31));
    surface.Undo();
    surface.Undo();
    Assert.That(window.Session.IsDirty, Is.False);
    Assert.That(surface.Commands.Execute("property.set", """{"component":"okButton","property":"Text","value":"نعم"}""").Changed, Is.True);
    Assert.That(surface.Commands.Execute("property.set", """{"component":"okButton","property":"Enabled","value":false}""").Changed, Is.False);
    Assert.That(window.Session.History.Text, Is.EqualTo(neutral));
    Assert.That(window.Save(), Is.True);
    var resources = ResxDocument.Load(scratch.File("MainForm.ar.resx"));
    Assert.That(resources.Entries.Select(e => e.Name), Is.EquivalentTo(new[] { "okButton.Text" }));
    Assert.That(window.SelectCulture(""), Is.True);
    Assert.That(window.Surface!.Scene.Find("okButton")!.Left, Is.EqualTo(12));
  }
}
