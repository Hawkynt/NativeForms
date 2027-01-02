namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#231: a localizable form keeps neutral values in code and per-culture values in its culture <c>.resx</c> files.</summary>
[TestFixture]
internal sealed class DesignLocalizationTests {
  private const string Designer = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace App;

    partial class MainForm
    {
        private Button button1;

        private void InitializeComponent()
        {
            this.button1 = new Button();
            this.SuspendLayout();
            // button1
            this.button1.Location = new Point(12, 12);
            this.button1.Text = "Save";
            // MainForm
            this.ClientSize = new Size(320, 120);
            this.Controls.Add(this.button1);
            this.Text = "Main";
            this.ResumeLayout(false);
        }
    }

    """;

  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-loc-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_root);
  }

  [TearDown]
  public void TearDown() {
    try {
      Directory.Delete(_root, recursive: true);
    } catch (IOException) {
    }
  }

  private string DesignerPath => Path.Combine(_root, "MainForm.Designer.cs");

  private DesignLocalization Open(string text = Designer) {
    File.WriteAllText(this.DesignerPath, text);
    return DesignLocalization.Open(DesignDocument.Parse(text), this.DesignerPath);
  }

  [Test]
  public void Given_LocalizableAndAGermanText_When_Saved_Then_TheDeResxHasIt_AndTheNeutralLiteralStaysInCode() {
    var localization = this.Open();

    localization.SetLocalizable(true);
    localization.SetValue("button1", "Text", "de", DesignValue.String("Speichern"));
    localization.Save();
    var code = localization.Document.Write();
    var german = ResxDocument.Load(Path.Combine(_root, "MainForm.de.resx"));
    var neutral = ResxDocument.Load(Path.Combine(_root, "MainForm.resx"));

    Assert.Multiple(() => {
      Assert.That(german.Find("button1.Text")!.Value, Is.EqualTo("Speichern"));
      Assert.That(german.Entries, Has.Count.EqualTo(1), "only what German changes");
      Assert.That(neutral.FindMetadata("$this.Localizable")!.Value, Is.EqualTo("True"));
      Assert.That(neutral.Entries, Is.Empty, "neutral values stay in code");
      Assert.That(code, Does.Contain("this.button1.Text = \"Save\";"));
      Assert.That(code.ReplaceLineEndings("\n"), Does.Contain("        this.Text = \"Main\";\n        this.ApplyCultureResources();\n        this.ResumeLayout(false);"));
      Assert.That(localization.Document.AppliesCultureResources, Is.True);
      Assert.That(DesignDocument.Parse(code).Statements.Single(s => s.Kind == DesignStatementKind.CultureResources).Target, Is.EqualTo(DesignDocument.RootName));
    });
  }

  [Test]
  public void Given_TypedValues_Then_TheyAreStoredAsWinFormsWritesThem_AndReadBack() {
    var localization = this.Open();
    localization.SetLocalizable(true);
    (string Property, DesignValue Value, string Text, string Type)[] cases = [
      ("Size", DesignValue.Size(96, 23), "96, 23", "System.Drawing.Size, System.Drawing"),
      ("Location", DesignValue.Point(-4, 7), "-4, 7", "System.Drawing.Point, System.Drawing"),
      ("Anchor", DesignValue.Enum("AnchorStyles", "Top", "Right"), "Top, Right", "Hawkynt.NativeForms.AnchorStyles, Hawkynt.NativeForms"),
      ("RightToLeft", DesignValue.Enum("RightToLeft", "Yes"), "Yes", "Hawkynt.NativeForms.RightToLeft, Hawkynt.NativeForms"),
      ("AutoSize", DesignValue.Bool(true), "True", "System.Boolean, mscorlib"),
      ("Padding", DesignValue.Parse("new Padding(3, 4, 3, 4)"), "3, 4, 3, 4", "Hawkynt.NativeForms.Padding, Hawkynt.NativeForms"),
      ("Font", DesignValue.Parse("new Font(\"Segoe UI\", 9.75F, FontStyle.Bold | FontStyle.Italic)"), "Segoe UI, 9.75pt, style=Bold, Italic", "Hawkynt.NativeForms.Drawing.Font, Hawkynt.NativeForms"),
    ];

    foreach (var (property, value, _, _) in cases)
      localization.SetValue("button1", property, "de", value);

    Assert.Multiple(() => {
      foreach (var (property, value, text, type) in cases) {
        var entry = localization.Resources.GetEntry("button1." + property, "de")!;
        Assert.That((entry.Value, entry.TypeName), Is.EqualTo((text, type)), property);
        Assert.That(localization.GetValue("button1", property, "de"), Is.EqualTo(value), property + " reads back");
      }
    });
  }

  [Test]
  public void Given_ResxTexts_Then_TheyReadAsTheCodeTheDesignerWrites() {
    (string Text, string? Type, string Code)[] cases = [
      ("Hallo", null, "\"Hallo\""),
      ("42", "System.Int32, mscorlib", "42"),
      ("1.5", "System.Single, mscorlib", "1.5F"),
      ("10, 20, 30, 40", "System.Drawing.Rectangle, System.Drawing", "new Rectangle(10, 20, 30, 40)"),
      ("Red", "System.Drawing.Color, System.Drawing", "Color.Red"),
      ("Control", "System.Drawing.Color, System.Drawing", "SystemColors.Control"),
      ("255, 128, 0", "System.Drawing.Color, System.Drawing", "Color.FromArgb(255, 128, 0)"),
      ("2, 2, 2, 2", "System.Windows.Forms.Padding, System.Windows.Forms", "new Padding(2)"),
      ("Microsoft Sans Serif, 8.25pt", "System.Drawing.Font, System.Drawing", "new Font(\"Microsoft Sans Serif\", 8.25F)"),
      ("Segoe UI, 12px, style=Bold", "System.Drawing.Font, System.Drawing", "new Font(\"Segoe UI\", 9F, FontStyle.Bold)"),
      ("Arial, 1in", "System.Drawing.Font, System.Drawing", "new Font(\"Arial\", 72F)"),
      ("Arial, 300doc", "System.Drawing.Font, System.Drawing", "new Font(\"Arial\", 72F)"),
      ("Top, Bottom, Left", "System.Windows.Forms.AnchorStyles, System.Windows.Forms", "AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left"),
    ];

    Assert.Multiple(() => {
      foreach (var (text, type, code) in cases)
        Assert.That(DesignResourceValue.FromEntry(new ResxEntry("x", text, TypeName: type))?.Code, Is.EqualTo(code), text);

      Assert.That(DesignResourceValue.FromEntry(ResxEntry.Bytes("x", [1, 2])), Is.Null, "a byte array has no code form");
      Assert.That(DesignResourceValue.CanStore(DesignValue.Null), Is.False);
      Assert.That(DesignResourceValue.CanStore(DesignValue.Reference("button1")), Is.False);
    });
  }

  [Test]
  public void Given_AFormThatIsNotLocalizable_When_ACultureValueIsSet_Then_ItIsRefused() {
    var localization = this.Open();

    Assert.Multiple(() => {
      Assert.That(() => localization.SetValue("button1", "Text", "de", DesignValue.String("x")), Throws.InvalidOperationException);
      localization.SetLocalizable(true);
      Assert.That(() => localization.SetValue("button1", "TabIndex", "de", DesignValue.Int(2)), Throws.ArgumentException, "not stored per culture");
      Assert.That(() => localization.SetValue("nothing", "Text", "de", DesignValue.String("x")), Throws.ArgumentException);
      Assert.That(() => localization.SetValue("button1", "Text", "de", DesignValue.Null), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_ARegionalCulture_Then_TheEffectiveValueFallsBackToTheLanguageAndThenToNeutral() {
    var localization = this.Open();
    localization.SetLocalizable(true);
    localization.SetValue("button1", "Text", "de", DesignValue.String("Speichern"));
    localization.SetValue(DesignDocument.RootName, "Text", "de-CH", DesignValue.String("Haupt"));

    Assert.Multiple(() => {
      Assert.That(localization.GetEffectiveValue("button1", "Text", "de-CH"), Is.EqualTo(DesignValue.String("Speichern")));
      Assert.That(localization.GetEffectiveValue(DesignDocument.RootName, "Text", "de-CH"), Is.EqualTo(DesignValue.String("Haupt")));
      Assert.That(localization.GetEffectiveValue("button1", "Location", "de-CH"), Is.EqualTo(DesignValue.Point(12, 12)));
      Assert.That(localization.Resources.GetEntry("$this.Text", "de-CH"), Is.Not.Null, "the form itself is $this");
      Assert.That(localization.Overrides("de").Select(o => (o.Component, o.Property)), Is.EqualTo(new[] { ("button1", "Text") }));
    });
  }

  [Test]
  public void Given_LocalizableOff_Then_TheCallGoes_AndTheCultureFilesStayForLater() {
    var localization = this.Open();
    localization.SetLocalizable(true);
    localization.SetValue("button1", "Text", "de", DesignValue.String("Speichern"));

    localization.SetLocalizable(false);

    Assert.Multiple(() => {
      Assert.That(localization.IsLocalizable, Is.False);
      Assert.That(localization.Resources.Neutral.FindMetadata(DesignLocalization.LocalizableKey)!.Value, Is.EqualTo("False"), "still a form's file");
      Assert.That(localization.Document.AppliesCultureResources, Is.False);
      Assert.That(localization.Document.Write(), Is.EqualTo(Designer), "the code is back to what it was");
      Assert.That(localization.Resources.GetValue("button1.Text", "de"), Is.EqualTo("Speichern"), "kept, not applied");
    });
  }

  [Test]
  public void Given_TheCallUndoneInTheCode_When_Synchronized_Then_TheResxFollows() {
    var localization = this.Open();
    localization.SetLocalizable(true);
    localization.Document.SetAppliesCultureResources(false);

    var removed = localization.Synchronize();
    var untouched = DesignLocalization.Open(DesignDocument.Parse(Designer), this.DesignerPath);
    untouched.Synchronize();

    Assert.Multiple(() => {
      Assert.That(removed, Is.Empty);
      Assert.That(localization.IsLocalizable, Is.False);
      Assert.That(untouched.Save(), Is.Empty, "a form that never was localizable gets no .resx");
    });
  }

  [Test]
  public void Given_NeutralValuesInTheResx_AsWinFormsKeepsThem_Then_TheyMoveIntoTheCode() {
    var localization = this.Open();
    var neutral = ResxDocument.CreateEmpty();
    neutral.Set(ResxEntry.String("button1.Text", "Speichern unter"));
    neutral.Set(new ResxEntry("button1.Location", "20, 30", TypeName: "System.Drawing.Point, System.Drawing"));
    neutral.Set(ResxEntry.String(">>button1.Name", "button1"));
    neutral.Save(Path.Combine(_root, "MainForm.resx"));
    localization = DesignLocalization.Open(localization.Document, this.DesignerPath);

    localization.SetLocalizable(true);
    var code = localization.Document.Write();

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("this.button1.Text = \"Speichern unter\";"));
      Assert.That(code, Does.Contain("this.button1.Location = new Point(20, 30);"));
      Assert.That(localization.Resources.Neutral.Entries.Select(e => e.Name), Is.EqualTo(new[] { ">>button1.Name" }), "rows that are no property stay");
    });
  }

  [Test]
  public void Given_ADeletedOrRenamedComponent_Then_ItsCultureRowsFollow() {
    var localization = this.Open();
    localization.SetLocalizable(true);
    localization.SetValue("button1", "Text", "de", DesignValue.String("Speichern"));
    localization.SetValue("button1", "Size", "fr", DesignValue.Size(90, 23));

    localization.RenameComponent("button1", "saveButton");
    var renamed = localization.Resources.GetEntry("saveButton.Text", "de")?.Value;
    var pruned = localization.Prune();

    Assert.Multiple(() => {
      Assert.That(renamed, Is.EqualTo("Speichern"));
      Assert.That(pruned, Is.EquivalentTo(new[] { "de: saveButton.Text", "fr: saveButton.Size" }), "saveButton is not in the code");
      Assert.That(localization.Resources.GetEntry("button1.Text", "de"), Is.Null);
    });
  }

  [Test]
  public void Given_TheCallOfAParsedFile_Then_ItIsKeptInPlace_AndNewFormValuesGoBeforeIt() {
    var text = Designer.ReplaceLineEndings("\n").Replace("        this.ResumeLayout(false);", "        this.ApplyCultureResources();\n        this.ResumeLayout(false);");
    var document = DesignDocument.Parse(text);

    document.SetProperty(DesignDocument.RootName, "BackColor", DesignValue.Parse("Color.White"));

    Assert.Multiple(() => {
      Assert.That(document.AppliesCultureResources, Is.True);
      Assert.That(document.Statements.Any(s => s.Kind == DesignStatementKind.Foreign), Is.False, "the call is not moved to the code-behind");
      Assert.That(document.Write(), Does.Contain("this.BackColor = Color.White;\n        this.ApplyCultureResources();"));
      Assert.That(DesignRelocation.Relocate(text, null).HasMoves, Is.False);
    });
  }

  [Test]
  public void Given_RowNames_Then_TheyParseIntoComponentAndProperty() {
    Assert.Multiple(() => {
      Assert.That(DesignLocalization.Parse("button1.Text"), Is.EqualTo(("button1", "Text")));
      Assert.That(DesignLocalization.Parse("$this.Text"), Is.EqualTo((DesignDocument.RootName, "Text")));
      Assert.That(DesignLocalization.Parse("button1.FlatAppearance.BorderSize"), Is.EqualTo(("button1", "FlatAppearance.BorderSize")));
      Assert.That(DesignLocalization.Parse(">>button1.Name"), Is.Null);
      Assert.That(DesignLocalization.Parse("Greeting"), Is.Null);
      Assert.That(DesignLocalization.KeyOf(DesignDocument.RootName, "Text"), Is.EqualTo("$this.Text"));
      Assert.That(DesignLocalization.ResourcePathOf("/a/MainForm.Designer.cs"), Is.EqualTo(Path.GetFullPath("/a/MainForm.resx")));
      Assert.That(DesignLocalization.IsLocalizableProperty("FlatAppearance.Text"), Is.True);
      Assert.That(DesignLocalization.IsLocalizableProperty("TabIndex"), Is.False);
    });
  }
}
