using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #110 S1: a save moves what is not UI initialization out of the <c>.Designer.cs</c> into the code-behind:
/// foreign members, a customized <c>Dispose</c> and foreign statements (into
/// <c>OnComponentsInitialized()</c>), byte-preserving for the rest, undoable and idempotent.
/// </summary>
[TestFixture]
internal sealed class DesignRelocationTests {
  /// <summary>A form with a component, a foreign statement, a helper method, a plain field and a customized Dispose.</summary>
  private static readonly string Mixed = Samples.ToLf("""
    using System;
    using Hawkynt.NativeForms;

    namespace Sample;

    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        /// <summary>Releases the cache too.</summary>
        protected void Dispose(bool disposing)
        {
            if (disposing)
                _count = 0;
        }

        private void InitializeComponent()
        {
            this.button1 = new Button();
            this.SuspendLayout();
            //
            // button1
            //
            this.button1.Text = "OK";
            // read the settings first
            LoadSettings(); // keep me
            this.button1.Tag = Strings.Ok;
            this.Controls.Add(this.button1);
            this.ResumeLayout(false);
        }

        // Helper the old designer left here.
        private void LoadSettings()
        {
            _count = 1;
        }

        private int _count;

        private Button button1;
    }

    static class Strings { public const string Ok = "OK"; }
    """);

  private static readonly string MixedCode = Samples.ToLf("""
    namespace Sample;

    public partial class MainForm : Form
    {
        public MainForm()
        {
            InitializeComponent();
        }
    }
    """);

  /// <summary>The WinForms-style designer file with only designer members and a standard Dispose.</summary>
  private static readonly string Standard = Samples.ToLf(Samples.WinForms);

  private static DesignRelocationResult Relocate(string designer) => Relocate(designer, MixedCode);

  private static DesignRelocationResult Relocate(string designer, string? code, string rootType = "Form")
    => DesignRelocation.Relocate(designer, code, rootType);

  private static IEnumerable<DesignRelocationEntry> Kept(DesignRelocationResult r) => r.Entries.Where(e => e.Kind == DesignRelocationKind.Kept);

  // ---- nothing to move --------------------------------------------------------------------------------

  [Test]
  public void Given_OnlyDesignerMembers_When_Relocated_Then_NothingChanges() {
    var result = Relocate(Standard, MixedCode);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Is.SameAs(Standard));
      Assert.That(result.CodeBehind, Is.SameAs(MixedCode));
      Assert.That(result.Entries, Is.Empty);
      Assert.That(result.HasMoves, Is.False);
      Assert.That(result.Summary("MainForm.cs"), Is.Empty);
    });
  }

  [Test]
  public void Given_NoCodeBehindAndNothingToMove_When_Relocated_Then_NoFileIsCreated()
    => Assert.That(Relocate(Standard, null).CodeBehind, Is.Null);

  [TestCase("if (disposing && (components != null))\n{\n    components.Dispose();\n}\nbase.Dispose(disposing);")]
  [TestCase("if (disposing && components != null) components.Dispose();\nbase.Dispose(disposing);")]
  [TestCase("if (disposing && this.components is not null) { this.components.Dispose(); }\nbase.Dispose(disposing);")]
  [TestCase("if (disposing)\n{\n    components?.Dispose(); // the container\n}\nbase.Dispose(disposing);")]
  public void Given_AStandardDispose_When_Relocated_Then_ItStays(string body) {
    var designer = Samples.ToLf($$"""
      partial class F
      {
          private System.ComponentModel.IContainer components = null;
          protected override void Dispose(bool disposing)
          {
      {{body}}
          }
          private void InitializeComponent()
          {
          }
      }
      """);

    Assert.That(Relocate(designer, null).HasMoves, Is.False);
  }

  // ---- members ----------------------------------------------------------------------------------------

  [Test]
  public void Given_AHelperMethodAndAPlainField_When_Relocated_Then_BothAreInTheCodeBehindAndNoLongerInTheDesignerFile() {
    var result = Relocate(Mixed);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Does.Not.Contain("private void LoadSettings()"));
      Assert.That(result.DesignerText, Does.Not.Contain("private int _count;"));
      Assert.That(result.CodeBehind, Does.Contain("    // Helper the old designer left here.\n    private void LoadSettings()\n    {\n        _count = 1;\n    }\n"));
      Assert.That(result.CodeBehind, Does.Contain("\n    private int _count;\n"));
      Assert.That(result.DesignerText, Does.Contain("private Button button1;"), "component fields stay");
      Assert.That(result.DesignerText, Does.Contain("private System.ComponentModel.IContainer components = null;"));
    });
  }

  [Test]
  public void Given_ACustomizedDispose_When_Relocated_Then_ItMovesWholeWithItsComment() {
    var result = Relocate(Mixed);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Does.Not.Contain("Dispose"));
      Assert.That(result.CodeBehind, Does.Contain(Samples.ToLf("""
            /// <summary>Releases the cache too.</summary>
            protected void Dispose(bool disposing)
            {
                if (disposing)
                    _count = 0;
            }

        """)));
      Assert.That(result.Entries.Single(e => e.Kind == DesignRelocationKind.Dispose).What, Is.EqualTo("Dispose(bool)"));
    });
  }

  [Test]
  public void Given_OnlyACustomizedDispose_When_Relocated_Then_OnlyItMovesAndTheRestIsByteIdentical() {
    var designer = Samples.ToLf("""
      partial class F
      {
          protected override void Dispose(bool disposing)
          {
              Log("bye");
              base.Dispose(disposing);
          }

          private void InitializeComponent()
          {
              this.Text = "F";
          }
      }
      """);

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Is.EqualTo(Samples.ToLf("""
        partial class F
        {
            private void InitializeComponent()
            {
                this.Text = "F";
            }
        }
        """)));
      Assert.That(result.Entries.Select(e => e.Kind), Is.EqualTo(new[] { DesignRelocationKind.Dispose }));
    });
  }

  [Test]
  public void Given_MovedMembers_When_Relocated_Then_TheDesignerFileOnlyLosesLines() {
    var result = Relocate(Mixed);
    var diff = LineDiff.Of(Mixed, result.DesignerText);

    // Nothing in the designer file is rewritten: lines go, and only the hook's call and declaration come.
    Assert.That(diff.Added, Is.EquivalentTo(new[] { "        this.OnComponentsInitialized();", "    partial void OnComponentsInitialized();" }));
  }

  [Test]
  public void Given_EveryKindOfForeignMember_When_Relocated_Then_EachMovesAndIsReported() {
    var designer = Samples.ToLf("""
      partial class F
      {
          private void InitializeComponent()
          {
          }

          public F(int x) : this() { }
          public string Title { get; set; } = "";
          public event EventHandler? Changed;
          private class Nested { }
          private delegate void D();
          public int this[int i] => i;
          ~F() { }
          private Button notCreated;
      }
      """);

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.Entries.Where(e => e.Kind == DesignRelocationKind.Member).Select(e => e.What), Is.EqualTo(new[] {
        "constructor F(int)", "property Title", "event Changed", "type Nested", "delegate D", "indexer", "finalizer ~F()", "field notCreated",
      }));
      Assert.That(result.DesignerText, Is.EqualTo(Samples.ToLf("""
        partial class F
        {
            private void InitializeComponent()
            {
            }
        }
        """)));
    });
  }

  [Test]
  public void Given_ARegionOfForeignMembers_When_Relocated_Then_TheRegionMovesWhole() {
    var designer = Samples.ToLf("""
      partial class F
      {
          #region Designer
          private void InitializeComponent()
          {
          }
          #endregion

          #region Helpers
          private void A() { }
          private void B() { }
          #endregion
      }
      """);

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Is.EqualTo(Samples.ToLf("""
        partial class F
        {
            #region Designer
            private void InitializeComponent()
            {
            }
            #endregion
        }
        """)));
      Assert.That(result.CodeBehind, Does.Contain("    #region Helpers\n    private void A() { }\n    private void B() { }\n    #endregion\n"));
    });
  }

  [Test]
  public void Given_AMemberInARegionWithKeptMembers_When_Relocated_Then_TheDirectivesStay() {
    var designer = Samples.ToLf("""
      partial class F
      {
          #region Windows Form Designer generated code
          private void Helper() { }

          private void InitializeComponent()
          {
          }
          #endregion
      }
      """);

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Is.EqualTo(Samples.ToLf("""
        partial class F
        {
            #region Windows Form Designer generated code
            private void InitializeComponent()
            {
            }
            #endregion
        }
        """)));
      Assert.That(result.CodeBehind, Does.Not.Contain("#region"));
    });
  }

  [Test]
  public void Given_AVerbatimStringOverSeveralLines_When_Moved_Then_ItsContentIsUnchanged() {
    const string designer = "partial class F\r\n{\r\n    private void InitializeComponent()\r\n    {\r\n    }\r\n\r\n    private const string Sql = @\"select *\r\n    from t\r\n        where x\";\r\n}\r\n";
    var result = Relocate(designer, "partial class F\n{\n\tvoid M() { }\n}\n");

    Assert.That(result.CodeBehind, Does.Contain("\tprivate const string Sql = @\"select *\r\n    from t\r\n        where x\";\n"));
  }

  // ---- statements -------------------------------------------------------------------------------------

  [Test]
  public void Given_AnObjectInALocalForAComponent_When_Relocated_Then_ItStaysWithoutAReport() {
    var result = Relocate("""
      partial class F {
        private void InitializeComponent() {
          var series1 = new ChartSeries();
          var log = new Logger();
          this.chart1 = new Chart();
          series1.Points.Add(new ChartPoint());
          this.chart1.Series.Add(series1);
          log.Write("x");
        }
        private Chart chart1;
      }
      """, null);

    Assert.Multiple(() => {
      Assert.That(result.Entries.Where(e => e.Kind == DesignRelocationKind.Kept), Is.Empty);
      Assert.That(result.DesignerText, Does.Contain("var series1").And.Contain("series1.Points.Add").And.Not.Contain("log"));
      Assert.That(result.CodeBehind, Does.Contain("log.Write").And.Not.Contain("series1"));
    });
  }

  [Test]
  public void Given_AForeignStatement_When_Relocated_Then_ItRunsFromOnComponentsInitializedAndTheOpaqueOneStays() {
    var result = Relocate(Mixed);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Does.Not.Contain("LoadSettings();"));
      Assert.That(result.DesignerText, Does.Contain("this.button1.Tag = Strings.Ok;"));
      Assert.That(result.DesignerText, Does.Contain("        this.ResumeLayout(false);\n        this.OnComponentsInitialized();\n    }\n\n    partial void OnComponentsInitialized();\n"));
      Assert.That(result.CodeBehind, Does.Contain(Samples.ToLf("""
            partial void OnComponentsInitialized()
            {
                // read the settings first
                LoadSettings(); // keep me
            }

        """)));
    });
  }

  [Test]
  public void Given_SeveralForeignStatements_When_Relocated_Then_TheyKeepTheirOrder() {
    var designer = Samples.ToLf("""
      partial class F
      {
          private void InitializeComponent()
          {
              First();
              this.Text = "F";
              _value = 2;
              Third();
          }

          private int _value;
      }
      """);

    var result = Relocate(designer, "partial class F { }");
    var code = result.CodeBehind!;

    Assert.Multiple(() => {
      Assert.That(code.IndexOf("First();", StringComparison.Ordinal), Is.LessThan(code.IndexOf("_value = 2;", StringComparison.Ordinal)));
      Assert.That(code.IndexOf("_value = 2;", StringComparison.Ordinal), Is.LessThan(code.IndexOf("Third();", StringComparison.Ordinal)));
      Assert.That(result.Entries.Where(e => e.Kind == DesignRelocationKind.Statement).Select(e => e.What), Is.EqualTo(new[] { "First();", "_value = 2;", "Third();" }));
      Assert.That(result.Summary("F.cs"), Is.EqualTo("Moved to F.cs: field _value, 3 statements into OnComponentsInitialized()."));
    });
  }

  [Test]
  public void Given_AnExistingOnComponentsInitialized_When_MoreStatementsMove_Then_TheyAreAppendedToIt() {
    var designer = Samples.ToLf("""
      partial class F
      {
          private void InitializeComponent()
          {
              Second();
              this.OnComponentsInitialized();
          }

          partial void OnComponentsInitialized();
      }
      """);
    var code = Samples.ToLf("""
      partial class F
      {
          partial void OnComponentsInitialized()
          {
              First();
          }
      }
      """);

    var result = Relocate(designer, code);

    Assert.Multiple(() => {
      Assert.That(result.CodeBehind, Is.EqualTo(code.Replace("        First();\n", "        First();\n        Second();\n")));
      Assert.That(result.DesignerText, Is.EqualTo(designer.Replace("        Second();\n", "")));
    });
  }

  [Test]
  public void Given_OnlyForeignStatements_When_Relocated_Then_TheBodyKeepsJustTheCall() {
    const string designer = "partial class F\n{\n  private void InitializeComponent()\n  {\n    Log();\n  }\n}\n";

    var result = Relocate(designer, null);

    Assert.That(result.DesignerText, Is.EqualTo("partial class F\n{\n  private void InitializeComponent()\n  {\n    this.OnComponentsInitialized();\n  }\n\n  partial void OnComponentsInitialized();\n}\n"));
  }

  [Test]
  public void Given_AnUnqualifiedFile_When_Relocated_Then_TheCallIsUnqualified() {
    const string designer = "partial class F\n{\n  void InitializeComponent()\n  {\n    b = new Button();\n    b.Text = \"x\";\n    Log();\n  }\n  Button b;\n}\n";

    Assert.That(Relocate(designer, null).DesignerText, Does.Contain("    b.Text = \"x\";\n    OnComponentsInitialized();\n  }"));
  }

  [Test]
  public void Given_AStatementSharingALocalWithAKeptOne_When_Relocated_Then_BothStay() {
    var designer = Samples.ToLf("""
      partial class F
      {
          private void InitializeComponent()
          {
              this.b = new Button();
              var caption = Compute();
              this.b.Text = caption;
              Log();
          }

          private Button b;
      }
      """);

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Does.Contain("var caption = Compute();"));
      Assert.That(result.CodeBehind, Does.Contain("Log();"));
      Assert.That(Kept(result).Single().What, Is.EqualTo("var caption = Compute();"));
    });
  }

  [TestCase("return;")]
  [TestCase("if (Skip()) return;")]
  public void Given_AJump_When_Relocated_Then_ItStays(string jump) {
    var designer = $"partial class F\n{{\n  void InitializeComponent()\n  {{\n    {jump}\n  }}\n}}\n";

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.False);
      Assert.That(result.DesignerText, Is.SameAs(designer));
      Assert.That(Kept(result).Single().Reason, Is.EqualTo("it changes the control flow"));
    });
  }

  // ---- the code-behind --------------------------------------------------------------------------------

  [Test]
  public void Given_NoCodeBehind_When_Relocated_Then_ItIsCreatedWithTheUsingsNamespaceAndPart() {
    var result = Relocate(Mixed, null);

    Assert.That(result.CodeBehind, Does.StartWith("using System;\nusing Hawkynt.NativeForms;\n\nnamespace Sample;\n\npartial class MainForm : Form\n{\n"));
  }

  [Test]
  public void Given_ACodeBehindWithoutTheUsings_When_Relocated_Then_TheMissingOnesAreAdded() {
    var result = Relocate(Mixed, "using System;\n\nnamespace Sample;\n\npartial class MainForm\n{\n}\n");

    Assert.Multiple(() => {
      Assert.That(result.CodeBehind, Does.StartWith("using System;\nusing Hawkynt.NativeForms;\n\nnamespace Sample;\n"));
      Assert.That(result.Entries.Where(e => e.Kind == DesignRelocationKind.Using).Select(e => e.What), Is.EqualTo(new[] { "using Hawkynt.NativeForms;" }));
    });
  }

  [Test]
  public void Given_AGenericFormWithoutAPartInTheCodeBehind_When_Relocated_Then_APartWithTheIdenticalHeaderIsCreatedAndItCompiles() {
    var designer = Samples.ToLf("""
      using Hawkynt.NativeForms;

      namespace Sample
      {
          public partial class Outer
          {
              partial class Picker<T> where T : class, new()
              {
                  private void InitializeComponent()
                  {
                      this.ok = new Button();
                      this.ok.Text = "OK";
                      this.Controls.Add(this.ok);
                      _items = new();
                  }

                  private Button ok;
                  private System.Collections.Generic.List<T> _items;

                  private T Create() => new T();
              }
          }
      }
      """);
    var code = Samples.ToLf("""
      namespace Sample
      {
          public partial class Outer
          {
          }
      }
      """);

    var result = Relocate(designer, code);

    Assert.Multiple(() => {
      Assert.That(result.CodeBehind, Does.Contain("        partial class Picker<T> : Form where T : class, new()\n        {\n"));
      Assert.That(result.CodeBehind, Does.Contain("            private T Create() => new T();\n"));
      AssertCompiles(result.DesignerText, result.CodeBehind!);
    });
  }

  [TestCase("if (disposing)\n{\n    if (components != null)\n    {\n        components.Dispose();\n    }\n}\nbase.Dispose(disposing);", TestName = "VS 2003 nested check")]
  [TestCase("if (disposing) {\n    if (components != null) {\n        components.Dispose();\n    }\n}\nbase.Dispose(disposing);", TestName = "SharpDevelop nested check")]
  [TestCase("if (disposing)\n    if (components != null)\n        components.Dispose();\nbase.Dispose(disposing);", TestName = "Nested check without braces")]
  public void Given_TheDisposeOfAnOlderDesigner_When_Relocated_Then_ItIsTheDesignersOwnAndStays(string body) {
    var designer = $$"""
      partial class Old
      {
          private System.ComponentModel.IContainer components = null;

          protected override void Dispose( bool disposing )
          {
              {{body.Replace("\n", "\n        ", StringComparison.Ordinal)}}
          }

          private void InitializeComponent()
          {
              this.components = new System.ComponentModel.Container();
          }
      }
      """;
    var result = Relocate(designer, null);
    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.False, string.Join("\n", result.Entries));
      Assert.That(result.DesignerText, Is.EqualTo(designer));
    });
  }

  [Test]
  public void Given_TheMixedForm_When_Relocated_Then_BothFilesCompile() {
    var result = Relocate(Mixed, null);

    AssertCompiles(result.DesignerText, result.CodeBehind!);
  }

  [Test]
  public void Given_ACodeBehindThatAlreadyDeclaresTheMember_When_Relocated_Then_ItStaysAndIsReported() {
    const string code = "namespace Sample;\n\npartial class MainForm\n{\n    private void LoadSettings() { }\n}\n";

    var result = Relocate(Mixed, code);

    Assert.Multiple(() => {
      Assert.That(result.DesignerText, Does.Contain("private void LoadSettings()"));
      Assert.That(Kept(result).Single(), Is.EqualTo(new DesignRelocationEntry(DesignRelocationKind.Kept, "method LoadSettings()", "the code-behind already declares it") {
        Line = Mixed.Split('\n').ToList().FindIndex(l => l.Contains("void LoadSettings()", StringComparison.Ordinal)) + 1,
      }));
      Assert.That(result.Summary("MainForm.cs"), Does.EndWith("Kept in the designer file: method LoadSettings() (the code-behind already declares it)."));
    });
  }

  [Test]
  public void Given_ACodeBehindWithItsOwnDispose_When_ACustomizedOneWouldMove_Then_ItStays() {
    const string code = "namespace Sample;\n\npartial class MainForm\n{\n    protected override void Dispose(bool disposing) { }\n}\n";

    Assert.That(Kept(Relocate(Mixed, code)).Select(e => e.What), Does.Contain("Dispose(bool)"));
  }

  [Test]
  public void Given_CrLfFiles_When_Relocated_Then_EveryInsertedLineEndsInCrLf() {
    var result = Relocate(Samples.ToCrLf(Mixed), Samples.ToCrLf(MixedCode));

    Assert.Multiple(() => {
      Assert.That(result.DesignerText.Replace("\r\n", ""), Does.Not.Contain('\n'));
      Assert.That(result.CodeBehind!.Replace("\r\n", ""), Does.Not.Contain('\n'));
      Assert.That(result.DesignerText.Replace("\r\n", "\n"), Is.EqualTo(Relocate(Mixed, MixedCode).DesignerText));
      Assert.That(result.CodeBehind!.Replace("\r\n", "\n"), Is.EqualTo(Relocate(Mixed, MixedCode).CodeBehind));
    });
  }

  [Test]
  public void Given_AnLfDesignerFileAndACrLfCodeBehind_When_Relocated_Then_TheMovedTextTakesTheCodeBehindsLineEnds() {
    var result = Relocate(Mixed, Samples.ToCrLf(MixedCode));

    Assert.That(result.CodeBehind!.Replace("\r\n", ""), Does.Not.Contain('\n'));
  }

  [Test]
  public void Given_ACodeBehindIndentedWithTabs_When_Relocated_Then_TheMovedMembersTakeItsIndentation() {
    var result = Relocate(Mixed, "namespace Sample;\n\npartial class MainForm\n{\n\tvoid M() { }\n}\n");

    Assert.That(result.CodeBehind, Does.Contain("\tprivate void LoadSettings()\n\t{\n\t    _count = 1;\n\t}\n"));
  }

  // ---- idempotence and undo ---------------------------------------------------------------------------

  [Test]
  public void Given_ARelocatedForm_When_RelocatedAgain_Then_NothingMoves() {
    var first = Relocate(Mixed);
    var second = Relocate(first.DesignerText, first.CodeBehind);

    Assert.Multiple(() => {
      Assert.That(second.HasMoves, Is.False);
      Assert.That(second.DesignerText, Is.SameAs(first.DesignerText));
      Assert.That(second.CodeBehind, Is.SameAs(first.CodeBehind));
    });
  }

  [Test]
  public void Given_ARelocatedForm_When_Parsed_Then_TheCallIsNotForeign() {
    var doc = DesignDocument.Parse(Relocate(Mixed).DesignerText);

    Assert.Multiple(() => {
      Assert.That(doc.Statements.Select(s => s.Kind), Does.Not.Contain(DesignStatementKind.Foreign));
      Assert.That(doc.Statements[^1].Kind, Is.EqualTo(DesignStatementKind.ComponentsInitialized));
    });
  }

  [Test]
  public void Given_ARelocatedForm_When_ARootPropertyIsAdded_Then_TheCallStaysLast() {
    const string designer = "partial class F\n{\n  void InitializeComponent()\n  {\n    this.Text = \"F\";\n    this.OnComponentsInitialized();\n  }\n\n  partial void OnComponentsInitialized();\n}\n";
    var doc = DesignDocument.Parse(designer);
    doc.SetProperty(DesignDocument.RootName, "Width", DesignValue.Int(5));
    doc.AddComponent("b", "Button", DesignDocument.RootName);

    var written = doc.Write();

    var call = written.IndexOf("this.OnComponentsInitialized();", StringComparison.Ordinal);
    Assert.Multiple(() => {
      Assert.That(written.IndexOf("this.Width = 5;", StringComparison.Ordinal), Is.InRange(0, call));
      Assert.That(written.IndexOf("this.Controls.Add(this.b);", StringComparison.Ordinal), Is.InRange(0, call));
      Assert.That(written[call..], Does.StartWith("this.OnComponentsInitialized();\n  }"));
    });
  }

  [Test]
  public void Given_AHistory_When_Relocated_Then_OneUndoRestoresBothFiles() {
    var history = new DesignHistory(DesignDocument.Parse(Mixed), codeBehind: MixedCode);

    var result = history.Relocate();

    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.True);
      Assert.That(history.Text, Is.EqualTo(result.DesignerText));
      Assert.That(history.CodeBehind, Is.EqualTo(result.CodeBehind));
      Assert.That(history.UndoDescription, Is.EqualTo("Move code to the code-behind"));
    });

    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(Mixed));
      Assert.That(history.CodeBehind, Is.EqualTo(MixedCode));
      Assert.That(history.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_AHistoryWithNothingToMove_When_Relocated_Then_NoUndoStep() {
    var history = new DesignHistory(DesignDocument.Parse(Standard), codeBehind: MixedCode);

    history.Relocate();

    Assert.That(history.CanUndo, Is.False);
  }

  // ---- malformed input --------------------------------------------------------------------------------

  [Test]
  public void Given_ADesignerFileWithErrors_When_Relocated_Then_ItThrows()
    => Assert.Throws<InvalidOperationException>(() => Relocate("partial class F { void InitializeComponent() { Log( } }", null));

  [Test]
  public void Given_ACodeBehindWithSyntaxErrors_When_Relocated_Then_NothingMoves() {
    const string broken = "partial class MainForm { void M( }";

    var result = Relocate(Mixed, broken);

    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.False);
      Assert.That(result.DesignerText, Is.SameAs(Mixed));
      Assert.That(result.CodeBehind, Is.SameAs(broken));
      Assert.That(Kept(result).Single().Reason, Is.EqualTo("the code-behind has syntax errors"));
    });
  }

  [Test]
  public void Given_ConditionalCompilation_When_Relocated_Then_NothingMoves() {
    const string designer = "partial class F\n{\n  void InitializeComponent()\n  {\n#if DEBUG\n    Log();\n#endif\n  }\n  void Log() { }\n}\n";

    var result = Relocate(designer, null);

    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.False);
      Assert.That(Kept(result).Single().Reason, Is.EqualTo("the class uses conditional compilation"));
    });
  }

  [Test]
  public void Given_ACodeBehindInAnotherFileScopedNamespace_When_Relocated_Then_NothingMovesAndItSaysWhy() {
    var result = Relocate(Mixed, "namespace Other;\n\nclass X { }\n");

    Assert.Multiple(() => {
      Assert.That(result.HasMoves, Is.False);
      Assert.That(Kept(result).Single().Reason, Does.Contain("namespace 'Other'"));
    });
  }

  [Test]
  public void Given_NoClass_When_Relocated_Then_ItThrows()
    => Assert.Throws<InvalidOperationException>(() => Relocate("namespace N;", null));

  [Test]
  public void Given_NullArguments_When_Relocated_Then_TheyAreRefused() {
    Assert.Throws<ArgumentNullException>(() => DesignRelocation.Relocate(null!, null));
    Assert.Throws<ArgumentNullException>(() => DesignRelocation.Relocate(Standard, null, null!));
  }

  private static void AssertCompiles(string designer, string code) {
    var options = new CSharpParseOptions(LanguageVersion.Preview);
    var trees = new[] { CSharpSyntaxTree.ParseText(designer, options), CSharpSyntaxTree.ParseText(code, options) };
    var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
    var references = platform.Append(typeof(Form).Assembly.Location).Select(p => MetadataReference.CreateFromFile(p));
    var compilation = CSharpCompilation.Create("RelocationProbe", trees, references,
      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString());
    Assert.That(errors, Is.Empty);
  }
}
