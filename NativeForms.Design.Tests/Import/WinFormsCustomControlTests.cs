using System.Reflection;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#472: controls a project derives from WinForms controls, their designer attributes, and forms that derive from the project's forms.</summary>
[TestFixture]
internal sealed class WinFormsCustomControlTests : ImportFixture {
  private const string RoundButton = """
    using System;
    using System.ComponentModel;
    using System.Windows.Forms;

    namespace Shapes
    {
        /// <summary>A push button with rounded corners.</summary>
        [ToolboxItem(true)]
        [DefaultEvent("Click")]
        [DefaultProperty("CornerRadius")]
        [Designer("System.Windows.Forms.Design.ControlDesigner, System.Design")]
        public class RoundButton : Button
        {
            private int radius = 8;
            public int Clicks, Enters, Paints;

            [Category("Appearance")]
            [Description("The radius of the corners, in pixels.")]
            [DefaultValue(8)]
            public int CornerRadius
            {
                get { return radius; }
                set { radius = value; Invalidate(); }
            }

            [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
            public bool Hovered { get; set; }

            protected override void OnPaint(PaintEventArgs e)
            {
                Paints++;
                base.OnPaint(e);
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                base.OnMouseEnter(e);
                Enters++;
                Hovered = true;
            }

            protected override void OnClick(EventArgs e)
            {
                Clicks++;
                base.OnClick(e);
            }
        }
    }
    """;

  [Test]
  public void A_button_subclass_derives_from_the_toolkit_button_keeps_its_overrides_and_paints_through_IGraphics() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["RoundButton.cs"] = RoundButton });
    var code = result.Files["RoundButton.cs"].ReplaceLineEndings("\n");

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("public class RoundButton : Button").And.Contain("using Hawkynt.NativeForms;"));
      Assert.That(code, Does.Contain("protected override void OnPaint(PaintEventArgs e)").And.Contain("protected override void OnClick(EventArgs e)"));
      Assert.That(code, Does.Contain("protected virtual void OnMouseEnter(EventArgs e)").And.Not.Contain("base.OnMouseEnter"),
        "the toolkit button has a MouseEnter event, no overridable OnMouseEnter");
      Assert.That(code, Does.Contain("public RoundButton()\n        {\n            this.MouseEnter += (_, e) => this.OnMouseEnter(e);\n        }"), code);
    });

    var button = (Button)Create(result.Files, "Shapes.RoundButton");
    button.PerformClick();
    var surface = new SoftwareBitmapSurface(40, 20, System.Drawing.Color.White);
    DesignRenderer.Paint(surface.Graphics, button, System.Drawing.Point.Empty, 1, System.Drawing.Size.Empty);
    Assert.That((Field<int>(button, "Clicks"), Field<int>(button, "Paints")), Is.EqualTo((1, 1)), "OnClick and OnPaint run on the toolkit button");
  }

  [Test]
  public void Designer_attributes_become_the_ones_the_designer_reads_and_the_rest_is_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["RoundButton.cs"] = RoundButton });
    var code = result.Files["RoundButton.cs"].ReplaceLineEndings("\n");
    var rows = result.Report.Items.Where(i => i.File == "RoundButton.cs").Select(i => $"{i.Line} {i.Item} {i.Outcome}").ToList();

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("[global::Hawkynt.NativeForms.ComponentModel.DesignerDefaultEvent(\"Click\")]\n    public class RoundButton"));
      Assert.That(code, Does.Contain("""
                /// <summary>The radius of the corners, in pixels.</summary>
                [global::Hawkynt.NativeForms.ComponentModel.DesignerCategory("Appearance")]
                [global::Hawkynt.NativeForms.ComponentModel.DesignerDefault(8)]
                public int CornerRadius
        """.ReplaceLineEndings("\n")), code);
      Assert.That(code, Does.Contain("[global::Hawkynt.NativeForms.ComponentModel.DesignerBrowsable(false)]\n        public bool Hovered"), code);
      Assert.That(code, Does.Not.Contain("ToolboxItem").And.Not.Contain("DefaultProperty").And.Not.Contain("[Designer(").And.Not.Contain("Description("));
      Assert.That(rows, Is.SupersetOf(new[] {
        "8 ToolboxItem Adjusted", "9 DefaultEvent Adjusted", "10 DefaultProperty Adjusted", "11 Designer NeedsAttention",
        "17 Category Adjusted", "18 Description Adjusted", "19 DefaultValue Adjusted", "26 Browsable Adjusted", "26 DesignerSerializationVisibility Adjusted",
        "35 OnMouseEnter Adjusted",
      }), string.Join("\n", rows));
    });
  }

  [Test]
  public void A_control_that_paints_itself_becomes_owner_drawn_and_its_layout_override_runs_from_the_layout_event() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Gauge.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;

        namespace Shapes;

        [DefaultEvent("ValueChanged")]
        public class Gauge : Control {
          public int Layouts, Resizes;

          public Gauge() {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            this.DoubleBuffered = true;
            UpdateStyles();
          }

          public event EventHandler ValueChanged;

          protected override System.Drawing.Size DefaultSize => new(120, 16);

          protected override void OnLayout(LayoutEventArgs levent) {
            base.OnLayout(levent);
            ++Layouts;
          }

          protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            ++Resizes;
          }
        }
        """,
    });
    var code = result.Files["Gauge.cs"].ReplaceLineEndings("\n");

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL").And.Not.Contain("SetStyle").And.Not.Contain("DoubleBuffered").And.Not.Contain("UpdateStyles"), code);
      Assert.That(code, Does.Contain("public class Gauge : OwnerDrawnControl {"));
      Assert.That(code, Does.Contain("public Gauge() {\n    this.Layout += (_, e) => this.OnLayout(e);\n"), code);
      Assert.That(code, Does.Contain("protected virtual void OnLayout(LayoutEventArgs levent) {\n    ++Layouts;"), code);
      Assert.That(code, Does.Contain("protected override void OnResize(EventArgs e) {\n    base.OnResize(e);"));
      Assert.That(result.Report.Items.Where(i => i.File == "Gauge.cs").Select(i => $"{i.Line} {i.Item}"),
        Is.SupersetOf(new[] { "8 Control", "12 SetStyle", "13 DoubleBuffered", "14 UpdateStyles", "21 OnLayout" }));
    });

    var gauge = Create(result.Files, "Shapes.Gauge");
    gauge.Size = new(200, 20);
    gauge.PerformLayout();
    Assert.Multiple(() => {
      Assert.That(gauge, Is.InstanceOf<OwnerDrawnControl>());
      Assert.That(Field<int>(gauge, "Layouts"), Is.GreaterThanOrEqualTo(1), "OnLayout runs from the Layout event");
      Assert.That(Field<int>(gauge, "Resizes"), Is.GreaterThanOrEqualTo(1), "OnResize is the toolkit's own override");
    });
  }

  [Test]
  public void Overrides_without_a_toolkit_counterpart_are_kept_under_the_original_symbol_and_reported_with_file_and_line() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["HexBox.cs"] = """
        using System.Windows.Forms;

        namespace Shapes;

        public class HexBox : TextBox {
          protected override CreateParams CreateParams {
            get {
              var parameters = base.CreateParams;
              parameters.Style |= 0x0008;
              return parameters;
            }
          }

          protected override void WndProc(ref Message m) {
            if (m.Msg == 0x0302)
              return;
            base.WndProc(ref m);
          }

          protected override void OnKeyPress(KeyPressEventArgs e) {
            e.Handled = !char.IsControl(e.KeyChar) && !System.Uri.IsHexDigit(e.KeyChar);
            base.OnKeyPress(e);
          }
        }
        """,
    });
    var code = result.Files["HexBox.cs"].ReplaceLineEndings("\n");

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(Guarded(code), Does.Contain("protected override CreateParams CreateParams {").And.Not.Contain("WndProc"));
      Assert.That(code, Does.Contain("protected override void WndProc(ref Message m) {"), "a native control's WndProc is kept");
      Assert.That(("\n" + code).Split("\n#if WINFORMS_ORIGINAL\n").Skip(1).Any(part => part.Split("#endif")[0].Contains("OnKeyPress")), Is.False, "OnKeyPress is the toolkit's");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File}:{i.Line} {i.Item}"),
        Is.EquivalentTo(new[] { "HexBox.cs:6 CreateParams", "HexBox.cs:14 WndProc" }));
    });
  }

  private static WinFormsConversionResult ConvertPad(string wndProc) => WinFormsConverter.Convert(new Dictionary<string, string> {
    ["Pad.cs"] = $$"""
      using System.Windows.Forms;

      namespace Shapes;

      public enum Msgs { WM_LBUTTONDOWN = 0x0201, WM_ERASEBKGND = 0x0014 }

      public class Pad : Control {
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_MOUSEWHEEL = 0x020A;
        public int Seen;

      {{wndProc}}
      }
      """,
  });

  [Test]
  public void A_WndProc_of_an_owner_drawn_control_testing_only_input_messages_is_kept() {
    var result = ConvertPad("""
        protected override void WndProc(ref Message m) {
          switch (m.Msg) {
            case WM_KEYDOWN:
              if ((Keys)(int)m.WParam == Keys.F2) { Seen++; return; }
              break;
            case 0x0202:
              Seen++;
              break;
          }
          if ((Msgs)m.Msg == Msgs.WM_LBUTTONDOWN || m.Msg == WM_MOUSEWHEEL)
            Seen++;
          base.WndProc(ref m);
        }
      """);
    var code = result.Files["Pad.cs"];

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(code, Does.Contain("protected override void WndProc(ref Message m)").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  [TestCase("if (m.Msg == 0x0014) return; base.WndProc(ref m);", "0x0014")]
  [TestCase("if ((Msgs)m.Msg == Msgs.WM_ERASEBKGND) return; base.WndProc(ref m);", "0x0014")]
  [TestCase("switch (m.Msg) { case 0x0084: return; } base.WndProc(ref m);", "0x0084")]
  [TestCase("if (m.Msg >= 0x0200 && m.Msg <= 0x0209) Seen++; base.WndProc(ref m);", "m.Msg")]
  [TestCase("Seen = m.Msg; base.WndProc(ref m);", "m.Msg")]
  [TestCase("if (m.Msg == 0x020E) Seen++; base.WndProc(ref m);", "0x020E")]
  public void A_WndProc_handling_a_message_the_model_lacks_is_reported(string body, string named) {
    var result = ConvertPad($"  protected override void WndProc(ref Message m) {{ {body} }}");
    var code = result.Files["Pad.cs"];

    WinFormsConversionTests.Compile(result.Files);
    var item = result.Report.Items.Single(i => i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.That(item.Item, Is.EqualTo("WndProc"));
    Assert.That(item.Detail, Does.Contain(named));
    Assert.That(Guarded(code), Does.Contain("protected override void WndProc(ref Message m)"));
  }

  [Test]
  public void A_WndProc_of_a_form_handling_a_window_message_is_kept_and_noted_as_Win32_only() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.Windows.Forms;

        namespace App;

        public class Main : Form {
          private const int WM_NCHITTEST = 0x0084;

          protected override void WndProc(ref Message m) {
            if (m.Msg == WM_NCHITTEST) {
              DefWndProc(ref m);
              if ((int)m.Result == 1)
                m.Result = (IntPtr)2;
              return;
            }

            base.WndProc(ref m);
          }
        }
        """,
    });
    var code = result.Files["Main.cs"];

    WinFormsConversionTests.Compile(result.Files);
    var item = result.Report.Items.Single(i => i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("protected override void WndProc(ref Message m)").And.Contain("DefWndProc(ref m);").And.Not.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(item.Item, Is.EqualTo("WndProc"));
      Assert.That(item.Detail, Does.Contain("every message on Win32").And.Contain("0x0084"));
    });
  }

  [Test]
  public void A_WndProc_of_a_native_control_testing_only_input_messages_is_kept_without_a_note() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["NoPaste.cs"] = """
        using System.Windows.Forms;

        namespace App;

        public class NoPaste : TextBox {
          protected override void WndProc(ref Message m) {
            if (m.Msg == 0x0102 && (char)m.WParam == '\u0016')
              return;
            base.WndProc(ref m);
          }
        }
        """,
    });

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["NoPaste.cs"], Does.Contain("protected override void WndProc(ref Message m)").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  [Test]
  public void A_WndProc_of_an_owner_drawn_control_calling_DefWndProc_is_kept() {
    var result = ConvertPad("""
        protected override void WndProc(ref Message m) {
          if (m.Msg == WM_KEYDOWN) {
            DefWndProc(ref m);
            return;
          }
          base.WndProc(ref m);
        }
      """);

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Pad.cs"], Does.Contain("DefWndProc(ref m);").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
  }

  private const string AddressBox = """
    using System;
    using System.ComponentModel;
    using System.Windows.Forms;

    namespace AddressBook;

    [DefaultEvent("AddressChanged")]
    public partial class AddressBox : UserControl {
      public AddressBox() => InitializeComponent();

      public int Loads;

      [Category("Action")]
      public event EventHandler AddressChanged;

      [Category("Data")]
      [Description("The street & house number.")]
      [DefaultValue("")]
      public string Street {
        get => street.Text;
        set { street.Text = value; AddressChanged?.Invoke(this, EventArgs.Empty); }
      }

      private void AddressBox_Load(object sender, EventArgs e) => ++Loads;
    }
    """;

  private const string AddressBoxDesigner = """
    namespace AddressBook;

    partial class AddressBox {
      private void InitializeComponent() {
        this.street = new System.Windows.Forms.TextBox();
        this.SuspendLayout();
        this.street.Location = new System.Drawing.Point(3, 3);
        this.street.Name = "street";
        this.street.Size = new System.Drawing.Size(200, 23);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        this.Controls.Add(this.street);
        this.Name = "AddressBox";
        this.Size = new System.Drawing.Size(210, 30);
        this.Load += new System.EventHandler(this.AddressBox_Load);
        this.ResumeLayout(false);
      }

      private System.Windows.Forms.TextBox street;
    }
    """;

  [Test]
  public async Task A_user_controls_properties_show_in_the_designer_under_their_category_and_its_Load_runs() {
    this.Write("AddressBook.csproj", WinFormsProject);
    this.Write("AddressBox.cs", AddressBox);
    this.Write("AddressBox.Designer.cs", AddressBoxDesigner);

    var import = await this.Import("AddressBook.csproj");
    var catalog = ProjectCatalog.Read(Path.Combine(this.Output, "AddressBook.csproj"));
    var box = catalog.Catalog.Find("AddressBook.AddressBox");

    Assert.That(box, Is.Not.Null, import.Report.ToMarkdown());
    Assert.Multiple(() => {
      Assert.That(box!.FindProperty("Street")!.Category, Is.EqualTo("Data"), "[Category(\"Data\")] lists it under Data");
      Assert.That(box.FindProperty("Street")!.Description, Is.EqualTo("The street & house number."));
      Assert.That(box.FindProperty("Street")!.DefaultValue, Is.EqualTo(""));
      Assert.That(box.FindEvent("AddressChanged")!.Category, Is.EqualTo("Action"));
      Assert.That(box.DefaultEvent, Is.EqualTo("AddressChanged"));
      Assert.That(DesignInspector.DefaultEvent(box), Is.EqualTo("AddressChanged"), "a double-click opens it");
      Assert.That(box.Category, Is.EqualTo(ProjectCatalog.UserControlCategory), "the toolbox lists it with the project's user controls");
      Assert.That(catalog.UserControlFiles, Does.ContainKey("AddressBook.AddressBox"));
    });

    var files = new[] { "AddressBox.cs", "AddressBox.Designer.cs" }.ToDictionary(f => f, this.Read);
    Assert.That(string.Concat(files.Values).ReplaceLineEndings("\n"), Does.Not.Contain("this.Load +=\n#if").And.Not.Contain("#if WINFORMS_ORIGINAL\n        this.Load"), "Load is the toolkit's");
    var form = new Form();
    var control = Create(files, "AddressBook.AddressBox");
    form.Controls.Add(control);
    Assert.That(((UserControl)control).Controls, Has.Count.EqualTo(1));
  }

  private const string BaseForm = """
    namespace Editor;

    public partial class BaseForm : System.Windows.Forms.Form {
      public BaseForm() { InitializeComponent(); }
    }
    """;

  private const string BaseFormDesigner = """
    namespace Editor;

    partial class BaseForm {
      private void InitializeComponent() {
        this.buttons = new System.Windows.Forms.Panel();
        this.okButton = new System.Windows.Forms.Button();
        this.SuspendLayout();
        this.buttons.Controls.Add(this.okButton);
        this.buttons.Dock = System.Windows.Forms.DockStyle.Bottom;
        this.buttons.Name = "buttons";
        this.okButton.Location = new System.Drawing.Point(160, 8);
        this.okButton.Name = "okButton";
        this.okButton.Text = "OK";
        this.okButton.UseVisualStyleBackColor = true;
        this.ClientSize = new System.Drawing.Size(320, 160);
        this.Controls.Add(this.buttons);
        this.Name = "BaseForm";
        this.Text = "Dialog";
        this.ResumeLayout(false);
      }

      private System.Windows.Forms.Panel buttons;
      protected internal System.Windows.Forms.Button okButton;
    }
    """;

  private const string EditForm = """
    namespace Editor;

    public partial class EditForm : BaseForm {
      public EditForm() { InitializeComponent(); }
    }
    """;

  private const string EditFormDesigner = """
    namespace Editor;

    partial class EditForm {
      private void InitializeComponent() {
        this.nameBox = new System.Windows.Forms.TextBox();
        this.SuspendLayout();
        this.okButton.Text = "&Save";
        this.okButton.UseVisualStyleBackColor = false;
        this.nameBox.Location = new System.Drawing.Point(12, 12);
        this.nameBox.Name = "nameBox";
        this.Controls.Add(this.nameBox);
        this.Name = "EditForm";
        this.Text = "Edit name";
        this.ResumeLayout(false);
      }

      private System.Windows.Forms.TextBox nameBox;
    }
    """;

  [Test]
  public void A_derived_form_keeps_the_inherited_controls_and_only_its_own_settings_on_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["BaseForm.cs"] = BaseForm, ["BaseForm.Designer.cs"] = BaseFormDesigner,
      ["EditForm.cs"] = EditForm, ["EditForm.Designer.cs"] = EditFormDesigner,
    });
    var designer = result.Files["EditForm.Designer.cs"].ReplaceLineEndings("\n");

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Forms, Is.EquivalentTo(new[] { "BaseForm.Designer.cs", "EditForm.Designer.cs" }));
      Assert.That(designer, Does.Contain("this.okButton.Text = \"&Save\";"));
      Assert.That(designer, Does.Not.Contain("okButton = new").And.Not.Contain("Button okButton"), "the inherited button is not created again");
      Assert.That(designer, Does.Not.Contain("UseVisualStyleBackColor"), "an inherited control's unsupported member moves as on the base form");
      Assert.That(result.Files["EditForm.cs"].ReplaceLineEndings("\n"), Does.Contain("partial void OnUnsupportedWinFormsMembers() {\n#if WINFORMS_ORIGINAL\n    this.okButton.UseVisualStyleBackColor = false;"));
      Assert.That(result.Report.Items.Where(i => i.File == "EditForm.Designer.cs" && i.Item == "okButton.UseVisualStyleBackColor").Select(i => (i.Line, i.Outcome)),
        Is.EqualTo(new[] { (8, MigrationOutcome.Adjusted) }));
      Assert.That(Guarded(designer), Is.Empty, designer);
    });

    var form = (Form)Create(result.Files, "Editor.EditForm");
    var ok = Field<Button>(form, "okButton");
    Assert.That((form.Text, ok.Text, ok.Parent?.Name), Is.EqualTo(("Edit name", "&Save", "buttons")), "the base builds the button, the derived form changes its text");
  }

  [Test]
  public void A_user_control_derived_from_another_one_is_a_user_control() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["AddressBox.cs"] = AddressBox, ["AddressBox.Designer.cs"] = AddressBoxDesigner,
      ["PostalBox.cs"] = "namespace AddressBook; public partial class PostalBox : AddressBox { public PostalBox() { InitializeComponent(); } }",
      ["PostalBox.Designer.cs"] = """
        namespace AddressBook;
        partial class PostalBox {
          private System.ComponentModel.IContainer components = null;
          protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) components.Dispose();
            base.Dispose(disposing);
          }
          private void InitializeComponent() {
            this.SuspendLayout();
            this.Name = "PostalBox";
            this.ResumeLayout(false);
          }
        }
        """,
    });

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["PostalBox.Designer.cs"], Does.Contain("this.HandleDestroyed += (_, _) => this.DisposeImportedComponents(true);"),
      "it cleans up as a user control does, not when a form closes");
  }

  [Test]
  public void A_font_derived_from_another_font_with_a_style_uses_WithStyle() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Caption.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        namespace Editor;
        public class Caption : Label {
          public void Emphasize(bool on) => Font = new Font(Font, on ? FontStyle.Bold : FontStyle.Regular);
        }
        """,
    });

    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Caption.cs"], Does.Contain("Font = (Font).WithStyle(on ? global::Hawkynt.NativeForms.Drawing.FontStyle.Bold : global::Hawkynt.NativeForms.Drawing.FontStyle.Regular);"));
  }

  /// <summary>The trimmed text kept under <c>#if WINFORMS_ORIGINAL</c>.</summary>
  private static string Guarded(string code)
    => string.Join("\n", ("\n" + code).Split("\n#if WINFORMS_ORIGINAL\n").Skip(1).Select(part => part.Split("#endif")[0].Trim()));

  /// <summary>Compiles converted files against the toolkit and creates a control of one of their types.</summary>
  private static Control Create(IReadOnlyDictionary<string, string> files, string type) {
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    return (Control)Activator.CreateInstance(Assembly.Load(image.ToArray()).GetType(type)!)!;
  }

  private static T Field<T>(object owner, string name) {
    for (var type = owner.GetType(); type is not null; type = type.BaseType)
      if (type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { } field)
        return (T)field.GetValue(owner)!;
    throw new AssertionException($"{owner.GetType()} has no field {name}");
  }
}
