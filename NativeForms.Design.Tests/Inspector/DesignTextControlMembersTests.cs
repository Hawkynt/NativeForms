namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #444: the text controls' wrapping, scrolling, selection, auto-complete, mask and rich-view members
/// reach the designer — listed by the catalog, edited in the property grid with the right editors,
/// written into <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignTextControlMembersTests {
  private const string Designer = """
    partial class Entry {
      private void InitializeComponent() {
        this.note = new TextBox();
        this.date = new MaskedTextBox();
        this.body = new RichTextBox();
        this.SuspendLayout();
        this.note.Name = "note";
        this.date.Name = "date";
        this.body.Name = "body";
        this.Controls.Add(this.note);
        this.Controls.Add(this.date);
        this.Controls.Add(this.body);
        this.ResumeLayout(false);
      }
      private TextBox note;
      private MaskedTextBox date;
      private RichTextBox body;
    }

    """;

  [TestCase("TextBox", "AutoCompleteMode", "AutoCompleteSource", "HideSelection", "ScrollBars", "ShortcutsEnabled", "WordWrap")]
  [TestCase("MaskedTextBox", "AllowPromptAsInput", "AsciiOnly", "BeepOnError", "CutCopyMaskFormat", "HidePromptOnLeave", "InsertKeyMode", "RejectInputOnFirstFailure", "ResetOnPrompt", "ResetOnSpace", "SkipLiterals", "TextMaskFormat")]
  [TestCase("RichTextBox", "AutoWordSelection", "BulletIndent", "EnableAutoDragDrop", "RightMargin", "ScrollBars", "ShowSelectionMargin")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [TestCase("TextBox", "AcceptsTabChanged", "BorderStyleChanged", "HideSelectionChanged", "ModifiedChanged", "MultilineChanged", "ReadOnlyChanged", "TextAlignChanged")]
  [TestCase("MaskedTextBox", "IsOverwriteModeChanged", "MaskChanged", "TypeValidationCompleted")]
  [TestCase("RichTextBox", "ContentsResized", "HScroll", "VScroll", "Protected", "SelectionChanged")]
  public void The_catalog_offers_the_new_events(string type, params string[] events) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(events.Where(e => info.FindEvent(e) is null), Is.Empty);
  }

  [Test]
  public void Text_box_settings_round_trip_through_the_document() {
    var inspector = InspectorSamples.Inspector(Designer, null, "note");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("ScrollBars").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("ScrollBars").Choices, Is.EqualTo(new[] { "None", "Horizontal", "Vertical", "Both" }));
      Assert.That(inspector.PropertyRows.Row("WordWrap").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("WordWrap").Get(), Is.EqualTo("True"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("HideSelection").Get(), Is.EqualTo("True"), "the Windows Forms default");
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("ModifiedChanged").And.Contain("TextAlignChanged"));
    });

    Assert.That(inspector.SetValue("Multiline", "True"), Is.True);
    Assert.That(inspector.SetValue("ScrollBars", "Vertical"), Is.True);
    Assert.That(inspector.SetValue("WordWrap", "False"), Is.True);
    Assert.That(inspector.SetValue("ShortcutsEnabled", "False"), Is.True);
    Assert.That(inspector.SetValue("AutoCompleteMode", "SuggestAppend"), Is.True);
    Assert.That(inspector.SetValue("AutoCompleteSource", "CustomSource"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var note = (TextBox)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("note")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(
          (note.Multiline, note.ScrollBars, note.WordWrap, note.ShortcutsEnabled, note.AutoCompleteMode, note.AutoCompleteSource),
          Is.EqualTo((true, ScrollBars.Vertical, false, false, AutoCompleteMode.SuggestAppend, AutoCompleteSource.CustomSource)));
    });
  }

  [Test]
  public void Mask_options_round_trip_through_the_document() {
    var inspector = InspectorSamples.Inspector(Designer, null, "date");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("TextMaskFormat").Choices, Is.EqualTo(new[] { "ExcludePromptAndLiterals", "IncludePrompt", "IncludeLiterals", "IncludePromptAndLiterals" }));
      Assert.That(inspector.PropertyRows.Row("TextMaskFormat").Get(), Is.EqualTo("IncludeLiterals"), "the Windows Forms default");
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("TypeValidationCompleted"));
    });

    Assert.That(inspector.SetValue("Mask", "00/00/0000"), Is.True);
    Assert.That(inspector.SetValue("InsertKeyMode", "Overwrite"), Is.True);
    Assert.That(inspector.SetValue("TextMaskFormat", "ExcludePromptAndLiterals"), Is.True);
    Assert.That(inspector.SetValue("HidePromptOnLeave", "True"), Is.True);
    Assert.That(inspector.SetValue("AsciiOnly", "True"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var date = (MaskedTextBox)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("date")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(
          (date.Mask, date.InsertKeyMode, date.TextMaskFormat, date.HidePromptOnLeave, date.AsciiOnly),
          Is.EqualTo(("00/00/0000", InsertKeyMode.Overwrite, MaskFormat.ExcludePromptAndLiterals, true, true)));
    });
  }

  [Test]
  public void Rich_view_settings_round_trip_through_the_document() {
    var inspector = InspectorSamples.Inspector(Designer, null, "body");
    Assert.That(inspector.PropertyRows.Row("ScrollBars").Get(), Is.EqualTo("Both"), "the Windows Forms default");

    Assert.That(inspector.SetValue("ScrollBars", "ForcedVertical"), Is.True);
    Assert.That(inspector.SetValue("RightMargin", "300"), Is.True);
    Assert.That(inspector.SetValue("BulletIndent", "12"), Is.True);
    Assert.That(inspector.SetValue("ShowSelectionMargin", "True"), Is.True);
    Assert.That(inspector.SetValue("EnableAutoDragDrop", "True"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var body = (RichTextBox)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("body")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(
          (body.ScrollBars, body.RightMargin, body.BulletIndent, body.ShowSelectionMargin, body.EnableAutoDragDrop),
          Is.EqualTo((RichTextBoxScrollBars.ForcedVertical, 300, 12, true, true)));
    });
  }

  [Test]
  public void Lines_and_a_custom_completion_list_are_replayed_into_the_preview() {
    var text = Designer.Replace("""this.note.Name = "note";""", """
      this.note.Name = "note";
            this.note.Multiline = true;
            this.note.Lines = new string[] { "first", "second" };
            this.note.AutoCompleteCustomSource.AddRange(new string[] { "apple", "apricot" });
      """, StringComparison.Ordinal);
    var doc = DesignDocument.Parse(text);
    var note = (TextBox)DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("note")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(note.Lines, Is.EqualTo(new[] { "first", "second" }));
      Assert.That(note.AutoCompleteCustomSource, Is.EqualTo(new[] { "apple", "apricot" }));
      Assert.That(doc.Write(), Is.EqualTo(text));
    });
  }
}
