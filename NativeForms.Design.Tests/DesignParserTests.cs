namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #110: reading a <c>.Designer.cs</c> into a design document. One equivalence class per statement shape
/// of the readable subset, plus the shapes outside it (opaque UI statements, non-UI statements), the type
/// header of generic forms, and malformed input.
/// </summary>
[TestFixture]
internal sealed class DesignParserTests {
  private static DesignDocument WinForms() => DesignDocument.Parse(Samples.ToCrLf(Samples.WinForms));

  private static DesignStatement Single(DesignDocument doc, string code)
    => doc.Statements.Single(s => s.Text == code);

  [Test]
  public void Given_WinFormsFile_When_Parsed_Then_HasNoDiagnosticsAndFindsInitializeComponent() {
    var doc = WinForms();

    Assert.That(doc.Diagnostics, Is.Empty);
    Assert.That(doc.HasErrors, Is.False);
    Assert.That(doc.HasInitializeComponent, Is.True);
  }

  [Test]
  public void Given_WinFormsFile_When_Parsed_Then_ComponentsAreTheCreatedFieldsInCreationOrder() {
    var doc = WinForms();

    Assert.That(doc.Components.Select(c => c.Name), Is.EqualTo(new[] { "panel1", "button1", "label1", "timer1" }));
    Assert.That(doc.FindComponent("button1")!.TypeName, Is.EqualTo("System.Windows.Forms.Button"));
    Assert.That(doc.FindComponent("timer1")!.CreationArguments, Is.EqualTo("this.components"));
    Assert.That(doc.FindComponent("components"), Is.Null, "the container is not a design component");
  }

  [Test]
  public void Given_WinFormsFile_When_Parsed_Then_ParentsAndChildrenFollowControlsAdd() {
    var doc = WinForms();

    Assert.That(doc.RootComponent.Children.Select(c => c.Name), Is.EqualTo(new[] { "label1", "panel1" }));
    Assert.That(doc.FindComponent("panel1")!.Children.Select(c => c.Name), Is.EqualTo(new[] { "button1" }));
    Assert.That(doc.FindComponent("button1")!.Parent!.Name, Is.EqualTo("panel1"));
    Assert.That(doc.FindComponent("panel1")!.Parent, Is.SameAs(doc.RootComponent));
    Assert.That(doc.FindComponent("timer1")!.Parent, Is.Null, "a component is not a child control");
  }

  [TestCase("this.button1.Text = \"OK\";", DesignValueKind.Literal, "\"OK\"")]
  [TestCase("this.button1.TabIndex = 0;", DesignValueKind.Literal, "0")]
  [TestCase("this.button1.UseVisualStyleBackColor = true;", DesignValueKind.Literal, "true")]
  [TestCase("this.label1.Tag = null;", DesignValueKind.Null, "null")]
  [TestCase("this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;", DesignValueKind.Enum, "System.Windows.Forms.DockStyle.Fill")]
  [TestCase("this.button1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));", DesignValueKind.Enum, "((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)))")]
  [TestCase("this.button1.Location = new System.Drawing.Point(197, 226);", DesignValueKind.Constructed, "new System.Drawing.Point(197, 226)")]
  [TestCase("this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);", DesignValueKind.Constructed, "new System.Drawing.SizeF(6F, 13F)")]
  [TestCase("this.button1.Font = new System.Drawing.Font(\"Segoe UI\", 9F, System.Drawing.FontStyle.Bold);", DesignValueKind.Constructed, "new System.Drawing.Font(\"Segoe UI\", 9F, System.Drawing.FontStyle.Bold)")]
  [TestCase("this.button1.ForeColor = System.Drawing.Color.Red;", DesignValueKind.Color, "System.Drawing.Color.Red")]
  [TestCase("this.button1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(128)))), ((int)(((byte)(0)))));", DesignValueKind.Color, "System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(128)))), ((int)(((byte)(0)))))")]
  [TestCase("this.AcceptButton = this.button1;", DesignValueKind.ComponentReference, "this.button1")]
  public void Given_PropertyAssignment_When_Parsed_Then_ValueIsClassified(string code, DesignValueKind kind, string value) {
    var statement = Single(WinForms(), code);

    Assert.That(statement.Kind, Is.EqualTo(DesignStatementKind.Property));
    Assert.That(statement.Value!.Kind, Is.EqualTo(kind));
    Assert.That(statement.Value.Code, Is.EqualTo(value));
  }

  [Test]
  public void Given_PropertyAssignment_When_Parsed_Then_TargetAndMemberAreKnown() {
    var doc = WinForms();

    var onButton = Single(doc, "this.button1.Text = \"OK\";");
    var onRoot = Single(doc, "this.Text = \"Main\";");

    Assert.That((onButton.Target, onButton.Member), Is.EqualTo(("button1", "Text")));
    Assert.That((onRoot.Target, onRoot.Member), Is.EqualTo((DesignDocument.RootName, "Text")));
    Assert.That(doc.FindComponent("button1")!.Properties.Single(p => p.Name == "Text").Value.Code, Is.EqualTo("\"OK\""));
    Assert.That(doc.RootComponent.Properties.Select(p => p.Name), Does.Contain("ClientSize"));
  }

  [TestCase("this.button1.Click += new System.EventHandler(this.button1_Click);", "button1", "Click", "button1_Click")]
  [TestCase("this.timer1.Tick += this.timer1_Tick;", "timer1", "Tick", "timer1_Tick")]
  public void Given_EventWiring_When_Parsed_Then_HandlerIsKnown(string code, string target, string evt, string handler) {
    var doc = WinForms();
    var statement = Single(doc, code);

    Assert.That(statement.Kind, Is.EqualTo(DesignStatementKind.Event));
    Assert.That((statement.Target, statement.Member, statement.Handler), Is.EqualTo((target, evt, handler)));
    Assert.That(doc.FindComponent(target)!.Events.Single().Handler, Is.EqualTo(handler));
  }

  [TestCase("this.components = new System.ComponentModel.Container();", DesignStatementKind.ContainerCreation)]
  [TestCase("this.panel1 = new System.Windows.Forms.Panel();", DesignStatementKind.Creation)]
  [TestCase("this.panel1.SuspendLayout();", DesignStatementKind.Layout)]
  [TestCase("this.ResumeLayout(false);", DesignStatementKind.Layout)]
  [TestCase("this.PerformLayout();", DesignStatementKind.Layout)]
  [TestCase("this.panel1.Controls.Add(this.button1);", DesignStatementKind.ControlsAdd)]
  public void Given_StructuralStatement_When_Parsed_Then_KindIsClassified(string code, DesignStatementKind kind)
    => Assert.That(Single(WinForms(), code).Kind, Is.EqualTo(kind));

  [Test]
  public void Given_HandFormattedFile_When_Parsed_Then_EveryShapeIsClassified() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.HandFormatted));

    Assert.That(doc.Diagnostics, Is.Empty);
    Assert.That(doc.Components.Select(c => c.Name), Is.EqualTo(new[] { "ok", "list" }));
    Assert.That(doc.Statements.Select(s => s.Kind), Is.EqualTo(new[] {
      DesignStatementKind.Creation,
      DesignStatementKind.Creation,
      DesignStatementKind.Property,
      DesignStatementKind.Property,
      DesignStatementKind.Event,
      DesignStatementKind.Opaque,      // ok.Tag = Strings.Ok;  - targets a component, value not modelled
      DesignStatementKind.ItemsAddRange,
      DesignStatementKind.Opaque,      // the loop touches a component
      DesignStatementKind.Foreign,     // LoadSettings(); touches none
      DesignStatementKind.Opaque,      // a lambda handler is not a method group
      DesignStatementKind.ControlsAddRange,
    }));
    Assert.That(doc.RootComponent.Children.Select(c => c.Name), Is.EqualTo(new[] { "ok", "list" }));
  }

  [Test]
  public void Given_OpaqueAssignment_When_Parsed_Then_TargetAndMemberAreStillKnownForReadOnlyDisplay() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.HandFormatted));
    var opaque = doc.Statements.Single(s => s.Text == "ok.Tag = Strings.Ok;");

    Assert.That((opaque.Kind, opaque.Target, opaque.Member, opaque.Value), Is.EqualTo((DesignStatementKind.Opaque, "ok", "Tag", (DesignValue?)null)));
  }

  [Test]
  public void Given_ItemsAddRange_When_Parsed_Then_ArgumentsAreKept() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.HandFormatted));
    var items = doc.Statements.Single(s => s.Kind == DesignStatementKind.ItemsAddRange);

    Assert.That((items.Target, items.Member), Is.EqualTo(("list", "Items")));
    Assert.That(items.Arguments, Is.EqualTo(new[] { "\"a\"", "\"b\"" }));
  }

  [TestCase("_cache = new();")]
  [TestCase("this._count = 1;")]
  [TestCase("Logger.Log(\"x\");")]
  [TestCase("this.LoadSettings();")]
  [TestCase("var x = 1;")]
  public void Given_NonUiStatement_When_Parsed_Then_ItIsForeign(string code) {
    var doc = DesignDocument.Parse($$"""
      partial class F {
        private void InitializeComponent() {
          this.ok = new Button();
          {{code}}
        }
        private Button ok;
        private object _cache;
        private int _count;
      }
      """);

    Assert.That(doc.Statements.Single(s => s.Text == code).Kind, Is.EqualTo(DesignStatementKind.Foreign));
    Assert.That(doc.Components.Select(c => c.Name), Is.EqualTo(new[] { "ok" }));
  }

  // The shape the WinForms designer writes for charts: elements in locals, points in locals of those (#1098).
  private const string LocalObjects = """
    partial class F {
      private void InitializeComponent() {
        Charting.ChartArea area1 = new Charting.ChartArea();
        Charting.ChartSeries series1 = new Charting.ChartSeries();
        Charting.ChartPoint point1 = new Charting.ChartPoint(1, 2);
        var log = new Logger();
        var count = 1;
        this.chart1 = new Charting.Chart();
        area1.Name = "Area";
        area1.StripLines.Add(MakeLine());
        this.chart1.ChartAreas.Add(area1);
        series1.Points.Add(point1);
        this.chart1.Series.Add(series1);
        log.Write("x");
        this.chart1.Tag = count;
      }
      private Charting.Chart chart1;
    }
    """;

  [Test]
  public void Given_ObjectsInLocalsThatEndInAComponent_When_Parsed_Then_TheyAreItsInitialization() {
    var doc = DesignDocument.Parse(LocalObjects);
    string[] Of(DesignStatementKind kind) => [.. doc.Statements.Where(s => s.Kind == kind).Select(s => s.Text)];

    Assert.Multiple(() => {
      Assert.That(Of(DesignStatementKind.Foreign), Is.EqualTo(new[] { "var log = new Logger();", "var count = 1;", "log.Write(\"x\");" }));
      Assert.That(Of(DesignStatementKind.Opaque), Does.Contain("Charting.ChartPoint point1 = new Charting.ChartPoint(1, 2);").And.Contain("series1.Points.Add(point1);")
        .And.Contain("area1.StripLines.Add(MakeLine());"));
      Assert.That(doc.Write(), Is.EqualTo(LocalObjects));
    });
  }

  [TestCase("this.ok.Text = Strings.Ok;", "ok")]
  [TestCase("this.grid.Columns.Add(MakeColumn());", "grid")]
  [TestCase("this.ok.Click += (s, e) => Close();", "ok")]
  [TestCase("this.ok.Click -= this.OnOk;", "ok")]
  [TestCase("this.ok = new Button { Text = \"x\" };", "ok")]
  [TestCase("if (Flag) this.ok.Visible = false;", null)]
  public void Given_UiStatementOutsideTheSubset_When_Parsed_Then_ItIsOpaque(string code, string? target) {
    var doc = DesignDocument.Parse($$"""
      partial class F {
        private void InitializeComponent() {
          this.ok = new Button();
          this.grid = new DataGridView();
          {{code}}
        }
        private Button ok;
        private DataGridView grid;
      }
      """);
    var statement = doc.Statements.Last();

    Assert.That(statement.Text, Is.EqualTo(code));
    Assert.That(statement.Kind, Is.EqualTo(DesignStatementKind.Opaque));
    Assert.That(statement.Target, Is.EqualTo(target));
  }

  [Test]
  public void Given_EnumTypeResolver_When_Parsed_Then_ItDecidesWhichDottedNamesAreEnumValues() {
    const string text = "partial class F {\n  private void InitializeComponent() {\n    this.ok = new Button();\n    this.ok.Tag = Strings.Ok;\n    this.ok.Dock = DockStyle.Fill;\n  }\n  private Button ok;\n}\n";

    var byDefault = DesignDocument.Parse(text);
    var custom = DesignDocument.Parse(text, name => name == "Strings");

    Assert.That(byDefault.Statements.Skip(1).Select(s => s.Kind), Is.EqualTo(new[] { DesignStatementKind.Opaque, DesignStatementKind.Property }));
    Assert.That(custom.Statements.Skip(1).Select(s => s.Kind), Is.EqualTo(new[] { DesignStatementKind.Property, DesignStatementKind.Opaque }));
  }

  [Test]
  public void Given_ComponentsAdd_When_Parsed_Then_ItIsClassified() {
    var doc = DesignDocument.Parse("""
      partial class F {
        private void InitializeComponent() {
          this.components = new Container();
          this.timer1 = new Timer();
          this.components.Add(this.timer1);
        }
        private IContainer components;
        private Timer timer1;
      }
      """);
    var add = doc.Statements.Last();

    Assert.That((add.Kind, add.Arguments.Single()), Is.EqualTo((DesignStatementKind.ComponentsAdd, "timer1")));
  }

  [Test]
  public void Given_CollectionExpressionAddRange_When_Parsed_Then_ChildrenAreKnown() {
    var doc = DesignDocument.Parse("""
      partial class F {
        private void InitializeComponent() {
          this.a = new Button();
          this.b = new Button();
          this.Controls.AddRange([this.a, this.b]);
        }
        private Button a;
        private Button b;
      }
      """);

    Assert.That(doc.RootComponent.Children.Select(c => c.Name), Is.EqualTo(new[] { "a", "b" }));
  }

  [Test]
  public void Given_GenericFormWithOnlyAPrivateParametrizedConstructor_When_Parsed_Then_HeaderIsPreservedAndRootIsForm() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Generic));

    Assert.That(doc.RootType, Is.EqualTo("Form"));
    Assert.That(doc.Header.Name, Is.EqualTo("Picker"));
    Assert.That(doc.Header.TypeParameters, Is.EqualTo("<T>"));
    Assert.That(doc.Header.Constraints, Is.EqualTo("where T : class, new()"));
    Assert.That(doc.Header.Modifiers, Is.EqualTo("public sealed partial"));
    Assert.That(doc.Header.Attributes, Is.EqualTo("[System.Obsolete(\"legacy\")]"));
    Assert.That(doc.Header.BaseType, Is.EqualTo("Form"));
    Assert.That(doc.Header.Namespace, Is.EqualTo("Sample"));
    Assert.That(doc.FindComponent("ok")!.Properties.Single().Value.Code, Is.EqualTo("\"Pick\""));
  }

  [TestCase("partial class U : UserControl { private void InitializeComponent() { } }", "UserControl")]
  [TestCase("partial class U : Hawkynt.NativeForms.UserControl { private void InitializeComponent() { } }", "UserControl")]
  [TestCase("partial class U : Form, IDisposable { private void InitializeComponent() { } }", "Form")]
  [TestCase("partial class U { private void InitializeComponent() { } }", "Form")]
  public void Given_BaseList_When_Parsed_Then_RootTypeIsTheToolkitBase(string text, string root)
    => Assert.That(DesignDocument.Parse(text).RootType, Is.EqualTo(root));

  [Test]
  public void Given_NestedType_When_Parsed_Then_ContainingTypesAreRecorded() {
    var doc = DesignDocument.Parse("""
      namespace N {
        partial class Outer {
          partial class Inner {
            private void InitializeComponent() { }
          }
        }
      }
      """);

    Assert.That(doc.Header.Name, Is.EqualTo("Inner"));
    Assert.That(doc.Header.ContainingTypes, Is.EqualTo(new[] { "partial class Outer" }));
    Assert.That(doc.Header.Namespace, Is.EqualTo("N"));
  }

  [Test]
  public void Given_MalformedInput_When_Parsed_Then_DiagnosticsCarryLineAndColumnInsteadOfThrowing() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Malformed));

    Assert.That(doc.HasErrors, Is.True);
    Assert.That(doc.Diagnostics, Is.Not.Empty);
    Assert.That(doc.Diagnostics.All(d => d.Line >= 1 && d.Column >= 1), Is.True);
    Assert.That(doc.Diagnostics.Select(d => d.Line), Does.Contain(5));
  }

  [Test]
  public void Given_MalformedInput_When_Written_Then_SavingIsBlocked()
    => Assert.That(() => DesignDocument.Parse(Samples.ToLf(Samples.Malformed)).Write(), Throws.InvalidOperationException);

  [TestCase("")]
  [TestCase("namespace N;")]
  [TestCase("interface I { }")]
  public void Given_NoClass_When_Parsed_Then_AnErrorDiagnosticIsReported(string text) {
    var doc = DesignDocument.Parse(text);

    Assert.That(doc.HasErrors, Is.True);
    Assert.That(doc.Diagnostics.Single().Id, Is.EqualTo("NFD001"));
  }

  [Test]
  public void Given_ExpressionBodiedInitializeComponent_When_Parsed_Then_AnErrorDiagnosticIsReported() {
    var doc = DesignDocument.Parse("partial class F { private void InitializeComponent() => Setup(); }");

    Assert.That(doc.HasErrors, Is.True);
    Assert.That(doc.Diagnostics.Single().Id, Is.EqualTo("NFD002"));
    Assert.That((doc.Diagnostics.Single().Line, doc.Diagnostics.Single().Column), Is.EqualTo((1, 19)));
  }

  [Test]
  public void Given_Null_When_Parsed_Then_Throws()
    => Assert.That(() => DesignDocument.Parse(null!), Throws.ArgumentNullException);

  [Test]
  public void Given_UnicodeAndVerbatimNames_When_Parsed_Then_NamesAreTheUnescapedIdentifiers() {
    var doc = DesignDocument.Parse("""
      partial class F {
        private void InitializeComponent() {
          this.@class = new Button();
          this.knöpfchen = new Button();
          this.@class.Text = "c";
          this.Controls.Add(this.@class);
          this.Controls.Add(this.knöpfchen);
        }
        private Button @class;
        private Button knöpfchen;
      }
      """);

    Assert.That(doc.Components.Select(c => c.Name), Is.EqualTo(new[] { "class", "knöpfchen" }));
    Assert.That(doc.FindComponent("class")!.Properties.Single().Name, Is.EqualTo("Text"));
    Assert.That(doc.RootComponent.Children.Count, Is.EqualTo(2));
  }

  [Test]
  public void Given_NestedContainersFiveDeep_When_Parsed_Then_TheParentChainIsFiveLong() {
    var doc = DesignDocument.Parse(Samples.Nested(5));
    var depth = 0;
    for (var c = doc.FindComponent("button1")!.Parent; c is not null && c.Name != DesignDocument.RootName; c = c.Parent)
      ++depth;

    Assert.That(depth, Is.EqualTo(5));
  }

  [Test]
  public void Given_EmptyInitializeComponent_When_Parsed_Then_TheDocumentIsEmpty() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Empty));

    Assert.That(doc.HasInitializeComponent, Is.True);
    Assert.That(doc.Statements, Is.Empty);
    Assert.That(doc.Components, Is.Empty);
  }

  [Test]
  public void Given_MissingInitializeComponent_When_Parsed_Then_TheDocumentIsEmptyAndHasNoErrors() {
    var doc = DesignDocument.Parse(Samples.ToLf(Samples.Missing));

    Assert.That(doc.HasInitializeComponent, Is.False);
    Assert.That(doc.HasErrors, Is.False);
    Assert.That(doc.Statements, Is.Empty);
  }

  [TestCase("partial class U { private void InitializeComponent() { } }", "UserControl", "UserControl")]
  [TestCase("partial class U { private void InitializeComponent() { } }", "Form", "Form")]
  [TestCase("partial class U { private void InitializeComponent() { } }", null, "Form")]
  [TestCase("partial class U { private void InitializeComponent() { } }", "Panel", "Form")]
  [TestCase("partial class U : Form { private void InitializeComponent() { } }", "UserControl", "Form")]
  [TestCase("partial class U : UserControl { private void InitializeComponent() { } }", "Form", "UserControl")]
  public void Given_ARootTypeFromTheCodeBehind_When_Parsed_Then_ItAppliesOnlyWithoutABaseList(string text, string? fallback, string root)
    => Assert.That(DesignDocument.Parse(text, rootType: fallback).RootType, Is.EqualTo(root));

  [Test]
  public void Given_LayoutCallsWithoutThis_When_Parsed_Then_TheyAreTheFormsLayoutCalls() {
    var doc = DesignDocument.Parse("""
      partial class F {
        private void InitializeComponent() {
          ok = new Button();
          SuspendLayout();
          Controls.Add(ok);
          ResumeLayout(false);
          PerformLayout();
        }
        private Button ok;
      }
      """);
    var layout = doc.Statements.Where(s => s.Kind == DesignStatementKind.Layout).ToList();
    Assert.Multiple(() => {
      Assert.That(layout.Select(s => (s.Target, s.Member)), Is.EqualTo(new[] {
        (DesignDocument.RootName, "SuspendLayout"), (DesignDocument.RootName, "ResumeLayout"), (DesignDocument.RootName, "PerformLayout") }));
      Assert.That(layout[1].Arguments, Is.EqualTo(new[] { "false" }));
      Assert.That(doc.Statements.Select(s => s.Kind), Has.None.EqualTo(DesignStatementKind.Foreign));
    });
  }
}
