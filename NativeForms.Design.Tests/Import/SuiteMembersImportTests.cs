namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #1030: what the sources of control suites (DockPanelSuite, FastColoredTextBox) use that has another shape in the
/// toolkit: strips handed around as <c>ToolStrip</c>, component containers, fonts that are <c>null</c> or disposed,
/// property grid editors, drop-downs as parents and drag data. Each sample converts and compiles.
/// </summary>
[TestFixture]
internal sealed class SuiteMembersImportTests {
  private const string Usings = """
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.Drawing;
    using System.Linq;
    using System.Windows.Forms;

    """;

  private static WinFormsConversionResult Convert(params (string Name, string Text)[] files) {
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.Name, f => f.Text), referenceDirectory: WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    return result;
  }

  private static (string Code, WinFormsConversionResult Result) Code(string text) {
    var result = Convert(("Code.cs", Usings + text));
    return (result.Files["Code.cs"], result);
  }

  private static MigrationItem Attention(WinFormsConversionResult result, string item)
    => result.Report.Items.Single(i => i.Item == item && i.Outcome == MigrationOutcome.NeedsAttention);

  [Test]
  public void Given_AMethodTakingAToolStrip_When_AMenuAndADropDownGoIn_Then_ItTakesAnyStrip() {
    var (code, result) = Code("""
      public abstract class Theme {
        protected ToolStripRenderer Renderer { get; set; }
        private readonly Dictionary<ToolStrip, KeyValuePair<ToolStripRenderMode, ToolStripRenderer>> _before
          = new Dictionary<ToolStrip, KeyValuePair<ToolStripRenderMode, ToolStripRenderer>>();
        public void ApplyTo(ToolStrip strip) {
          if (strip == null)
            return;
          _before[strip] = new KeyValuePair<ToolStripRenderMode, ToolStripRenderer>(strip.RenderMode, strip.Renderer);
          strip.Renderer = Renderer;
          foreach (var item in strip.Items.OfType<ToolStripDropDownItem>())
            item.Enabled = true;
        }
        public void Restore() {
          foreach (ToolStrip strip in _before.Keys)
            strip.Renderer = _before[strip].Value;
        }
      }
      public class Document : Form {
        public void Apply(Theme theme) {
          theme.ApplyTo(MainMenuStrip);
          theme.ApplyTo(ContextMenuStrip);
          theme.ApplyTo(new ToolStrip());
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("ApplyTo(global::Hawkynt.NativeForms.IToolStrip strip)"));
      Assert.That(code, Does.Contain("foreach (global::Hawkynt.NativeForms.IToolStrip strip in _before.Keys)"));
      Assert.That(code, Does.Contain("theme.ApplyTo(new ToolStrip() {"), "a new strip stays the tool strip it was");
      Assert.That(result.Report.Items.Where(i => i.Item == "ToolStrip").Select(i => i.Outcome), Has.Some.EqualTo(MigrationOutcome.Adjusted));
    }
  }

  [Test]
  public void Given_APublicMethodTakingAToolStrip_When_OnlyOtherProjectsCallIt_Then_ItTakesAnyStrip() {
    var (code, _) = Code("""
      public class Extender {
        private sealed class Known {
          private readonly ToolStrip strip;
          public Known(ToolStrip strip) { this.strip = strip; if (strip is MenuStrip) Count = strip.Items.Count; }
          public int Count;
        }
        private readonly Dictionary<ToolStrip, Known> strips = new Dictionary<ToolStrip, Known>();
        public bool CanExtend(object extendee) { return extendee is ToolStrip; }
        public void SetStyle(ToolStrip strip) {
          if (!strips.ContainsKey(strip))
            strips.Add(strip, new Known(strip));
        }
        public void Place(ToolStrip strip) { strip.LayoutStyle = ToolStripLayoutStyle.Flow; }
        public void Paint(Control control) { control.Invalidate(); }
        public void Paint(ToolStrip strip) { strip.Renderer = null; }
        public void Paint() { Paint(new ToolStrip()); }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("SetStyle(global::Hawkynt.NativeForms.IToolStrip strip)"));
      Assert.That(code, Does.Contain("extendee is global::Hawkynt.NativeForms.IToolStrip"));
      Assert.That(code, Does.Not.Contain("Place(global::Hawkynt.NativeForms.IToolStrip"), "a layout style needs a bar");
      Assert.That(code, Does.Contain("Paint(ToolStrip strip)"), "a wider type would make the call with a tool strip ambiguous");
    }
  }

  [Test]
  public void Given_ARenderer_When_ItAsksWhatStripItPaints_Then_ItCompiles() {
    var (code, result) = Code("""
      public class Look : ToolStripProfessionalRenderer {
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) {
          var drop = e.ToolStrip as ToolStripDropDown;
          if (drop != null)
            return;
          base.OnRenderToolStripBorder(e);
        }
        protected override void OnRenderGrip(ToolStripGripRenderEventArgs e) {
          ToolStrip toolStrip = e.ToolStrip;
          if (toolStrip.RightToLeft != RightToLeft.Yes && !(toolStrip is MenuStrip))
            base.OnRenderGrip(e);
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("global::Hawkynt.NativeForms.ToolStripBase toolStrip = e.ToolStrip"));
      Assert.That(code, Does.Contain("(object)e.ToolStrip as "));
      Assert.That(result.Report.Items.Any(i => i.Item == "ToolStripDropDown" && i.Detail.Contains("never", StringComparison.Ordinal)));
    }
  }

  [Test]
  public void Given_AStripThatStaysAToolStrip_Then_ItsTypeIsLeftAlone() {
    var (code, _) = Code("""
      public class Host : Form {
        private readonly ToolStrip bar = new ToolStrip();
        private void Fill(ToolStrip strip) { strip.Items.Add("One"); }
        public Host() { Fill(bar); Controls.Add(bar); }
      }
      """);

    Assert.That(code, Does.Contain("private readonly ToolStrip bar").And.Contain("Fill(ToolStrip strip)"));
  }

  [Test]
  public void Given_ACustomControlWithItsOwnContainer_Then_TheContainerIsTheToolkits() {
    var (code, _) = Code("""
      public class Pane : Control {
        private IContainer m_components;
        protected IContainer Components { get { return m_components; } }
        private readonly ToolTip m_toolTip;
        public Pane() {
          m_components = new Container();
          m_toolTip = new ToolTip(Components);
        }
        protected override void Dispose(bool disposing) {
          if (disposing) Components.Dispose();
          base.Dispose(disposing);
        }
      }
      """);

    Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.ComponentModel.Container()"));
  }

  [Test]
  public void Given_ADesignedComponent_Then_ItKeepsItsDisposeAndGoesIntoTheFormsContainer() {
    var result = Convert(
      ("Extender.cs", Usings + """
        namespace Suite {
          [ProvideProperty("Style", typeof(Control))]
          public partial class Extender : Component, IExtenderProvider {
            public Extender() { InitializeComponent(); }
            public Extender(IContainer container) { container.Add(this); InitializeComponent(); }
            public bool CanExtend(object extendee) { return extendee is Control; }
            private sealed class Watcher : IComponent {
              public ISite Site { get; set; }
              public event EventHandler Disposed;
              public void Dispose() { if (Site != null && Site.Container != null) Site.Container.Remove(this); Disposed?.Invoke(this, EventArgs.Empty); }
            }
          }
        }
        """),
      ("Extender.Designer.cs", """
        namespace Suite {
          partial class Extender {
            private System.ComponentModel.IContainer components = null;
            protected override void Dispose(bool disposing) {
              if (disposing && (components != null)) { components.Dispose(); }
              base.Dispose(disposing);
            }
            private void InitializeComponent() { components = new System.ComponentModel.Container(); }
          }
        }
        """),
      ("Main.cs", "namespace Suite { public partial class Main : System.Windows.Forms.Form { public Main() { InitializeComponent(); } } }"),
      ("Main.Designer.cs", """
        namespace Suite {
          partial class Main {
            private System.ComponentModel.IContainer components = null;
            protected override void Dispose(bool disposing) {
              if (disposing && (components != null)) { components.Dispose(); }
              base.Dispose(disposing);
            }
            private void InitializeComponent() {
              this.components = new System.ComponentModel.Container();
              this.extender1 = new Suite.Extender(this.components);
              this.Text = "Main";
            }
            private Suite.Extender extender1;
          }
        }
        """));

    using (Assert.EnterMultipleScope()) {
      Assert.That(result.Files["Extender.Designer.cs"], Does.Contain("override void Dispose(bool disposing)").And.Not.Contain("FormClosed"));
      Assert.That(result.Files["Main.Designer.cs"], Does.Contain("FormClosed"));
    }
  }

  [Test]
  public void Given_AContainerOfItsOwn_Then_TheFrameworksStays() {
    var (code, _) = Code("""
      public class Site : ISite {
        public IComponent Component { get { return null; } }
        public IContainer Container { get { return null; } }
        public bool DesignMode { get { return false; } }
        public string Name { get; set; }
        public object GetService(Type type) { return null; }
      }
      """);

    Assert.That(code, Does.Not.Contain("ComponentModel.IContainer Container").Or.Not.Contain("NativeForms.ComponentModel.IContainer"));
  }

  [Test]
  public void Given_AFontThatIsNullUntilFirstUse_Then_ItIsTheEmptyFontUntilThen() {
    var (code, _) = Code("""
      public class Strip : Control {
        private Font m_font;
        private Font m_bold = null;
        public Font Bold {
          get {
            if (m_bold == null) {
              m_font = Font;
              m_bold = new Font(Font, FontStyle.Bold);
            }
            return m_bold;
          }
        }
        public bool Has() { return null != m_bold && !(m_font is null); }
        public void Forget() { if (m_bold != null) { m_bold.Dispose(); m_bold = null; } Take(null); }
        private Font Take(Font font) { return font ?? Font; }
        private Font None() { return null; }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("if (m_bold == default)"));
      Assert.That(code, Does.Contain("m_bold = default;"));
      Assert.That(code, Does.Contain("default != m_bold && !(m_font == default)"));
      Assert.That(code, Does.Contain("Take(default)"));
      Assert.That(code, Does.Contain("return default;"));
    }
  }

  [Test]
  public void Given_AFontInAUsing_Then_ItIsAPlainLocal() {
    var (code, _) = Code("""
      public class Strip : Control {
        public int Wide(string text, bool bold) {
          Size size;
          if (bold)
            using (Font f = new Font(this.Font, FontStyle.Bold)) {
              size = TextRenderer.MeasureText(text, f);
            }
          else
            using (var f = new Font(this.Font, FontStyle.Italic))
              size = TextRenderer.MeasureText(text, f);
          using var g = new Font(this.Font, FontStyle.Bold);
          return size.Width + TextRenderer.MeasureText(text, g).Width;
        }
      }
      """);

    Assert.That(code, Does.Not.Contain("using (").And.Not.Contain("using var"));
  }

  [Test]
  public void Given_AnEditorOfAPropertyGrid_Then_ItIsKeptAsideWithTheReason() {
    var (code, result) = Code("""
      [Editor(typeof(AreasEditor), typeof(System.Drawing.Design.UITypeEditor))]
      public enum Areas { None, Left }
      internal class AreasEditor : System.Drawing.Design.UITypeEditor {
        public override System.Drawing.Design.UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) {
          return System.Drawing.Design.UITypeEditorEditStyle.DropDown;
        }
        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value) {
          var service = (System.Windows.Forms.Design.IWindowsFormsEditorService)provider.GetService(typeof(System.Windows.Forms.Design.IWindowsFormsEditorService));
          return value;
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(code, Does.Not.Contain("[Editor("));
      Assert.That(Attention(result, "AreasEditor").Detail, Does.Contain("reflection").And.Contain("EditValue"));
    }
  }

  [Test]
  public void Given_AFileThatImportsTheEditorNamespaces_Then_TheUsingsGo() {
    var result = Convert(("Code.cs", """
      using System.Drawing.Design;
      using System.Windows.Forms;
      using System.Windows.Forms.Design;
      public class Box : Control { }
      """));

    Assert.That(result.Files["Code.cs"], Does.Not.Contain(".Design;"));
  }

  [Test]
  public void Given_AControlInADropDown_When_TheDropDownIsItsParent_Then_ThePackageKeepsTheLink() {
    var (code, result) = Code("""
      public class Choices : UserControl {
        Popup Menu { get { return Parent as Popup; } }
        public bool Shown() { return Menu.Visible; }
      }
      public class Popup : ToolStripDropDown {
        private readonly Choices list = new Choices();
        public Popup() {
          var host = new ToolStripControlHost(list);
          base.Items.Add(host);
          list.Parent = this;
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("list.DropDownParent = this;"));
      Assert.That(code, Does.Contain("this.DropDownParent as Popup"));
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(result.Report.Items.Where(static m => m.Item == "ToolStripControlHost" && m.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, "a drop-down shows the controls it hosts");
    }
  }

  [Test]
  public void Given_DragData_Then_ItIsReadAsADataObject() {
    var (code, result) = Code("""
      public class Box : Control {
        protected override void OnDragDrop(DragEventArgs e) {
          if (e.Data.GetDataPresent(DataFormats.Text))
            Text = e.Data.GetData(DataFormats.Text).ToString();
          IDataObject data = e.Data;
          base.OnDragDrop(e);
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Contain("e.DataObject.GetDataPresent("));
      Assert.That(result.UsesCompat, Is.True);
    }
  }

  [Test]
  public void Given_EventArgumentsDerivedFromTheFrameworks_Then_TheirBaseCallsCompile() {
    var (code, _) = Code("""
      public class LineEventArgs : PaintEventArgs {
        public LineEventArgs(Graphics gr, Rectangle clip) : base(gr, clip) { }
      }
      public class MarkerEventArgs : MouseEventArgs {
        public MarkerEventArgs(MouseEventArgs args) : base(args.Button, args.Clicks, args.X, args.Y, args.Delta) { }
      }
      """);

    Assert.That(code, Does.Contain("base(gr.Surface, clip)"));
  }

  [Test]
  public void Given_AGridColumnBoundToAFrameworkEnum_Then_TheToolkitsEnumIsNamed() {
    var result = Convert(
      ("Keys.cs", Usings + """
        public class Entry { public Keys Key { get; set; } }
        public partial class KeyForm : Form {
          public KeyForm() { InitializeComponent(); grid.DataSource = new BindingList<Entry>(); }
        }
        """),
      ("Keys.Designer.cs", """
        partial class KeyForm {
          private void InitializeComponent() {
            this.grid = new System.Windows.Forms.DataGridView();
            this.key = new System.Windows.Forms.DataGridViewComboBoxColumn();
            this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.key });
            this.key.DataPropertyName = "Key";
            this.Controls.Add(this.grid);
          }
          private System.Windows.Forms.DataGridView grid;
          private System.Windows.Forms.DataGridViewComboBoxColumn key;
        }
        """));

    Assert.That(result.Files["Keys.Designer.cs"], Does.Contain("typeof(global::Hawkynt.NativeForms.Keys)"));
  }

  [Test]
  public void Given_AContainerWrittenByItsSimpleName_Then_ItIsNotTakenForASuitesType() {
    var result = Convert(
      ("Main.cs", "namespace Demo { public partial class Main : System.Windows.Forms.Form { } }"),
      ("Main.Designer.cs", """
        using System.ComponentModel;
        using Suite;
        namespace Suite { internal class Editor { } }
        namespace Demo {
          partial class Main {
            private IContainer components = null;
            private void InitializeComponent() {
              this.components = new Container();
              this.Text = "Main";
            }
          }
        }
        """));

    Assert.That(result.Report.Items.Where(i => i.Item.Contains("third-party", StringComparison.Ordinal)), Is.Empty);
  }

  [Test]
  public void Given_AConstructorMeasuringWithADeviceContext_Then_TheWholeMeasurementIsKeptAside() {
    var (code, result) = Code("""
      public class NativeStyle {
        private readonly string _face;
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
        public NativeStyle(Control owner, string face) {
          _face = face;
          using (var g = owner.CreateGraphics()) {
            var dc = g.GetHdc();
            SelectObject(dc, IntPtr.Zero);
            g.ReleaseHdc(dc);
          }
        }
      }
      """);

    using (Assert.EnterMultipleScope()) {
      Assert.That(code, Does.Match(@"_face = face;\s*#if WINFORMS_ORIGINAL\s*using \("));
      Assert.That(Attention(result, "NativeStyle").Detail, Does.Contain("Graphics.GetHdc"));
      Assert.That(result.Report.Items.Where(i => i.Detail.StartsWith("Check after", StringComparison.Ordinal)), Is.Empty);
    }
  }
}
