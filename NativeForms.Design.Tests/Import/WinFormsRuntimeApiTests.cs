using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The code-behind runtime API (#471): <c>tests/import-corpus/runtime</c> holds WinForms code-behind that calls
/// the commonly used runtime surface (Application, MessageBox, Invoke, Clipboard, Screen, ...). Its conversion is
/// measured by what it keeps under <c>#if WINFORMS_ORIGINAL</c>, and that measure is a ratchet.
/// </summary>
[TestFixture]
internal sealed class WinFormsRuntimeApiTests {
  private const string Header = """
    # The code-behind runtime API ratchet (#471), checked by WinFormsRuntimeApiTests: what the conversion of
    # tests/import-corpus/runtime keeps under #if WINFORMS_ORIGINAL (guarded) or leaves failing in live code
    # (broken), by the symbol it fails on, with the number of statements using it. A row that grows or appears
    # fails the test; one that shrinks asks for this file to be rewritten with NATIVEFORMS_REGENERATE_DOCS=1,
    # which never writes a regression.

    """;

  private static readonly Lazy<WinFormsConversionResult> Converted = new(() => WinFormsConverter.Convert(Sources(), WinFormsReference.Instance.Folder));

  internal static Dictionary<string, string> Sources() {
    var folder = Path.Combine(RepositoryRoot(), "tests", "import-corpus", "runtime");
    return Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories)
      .ToDictionary(f => Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText, StringComparer.OrdinalIgnoreCase);
  }

  [Test]
  public void The_runtime_sample_is_valid_WinForms_code() {
    var trees = Sources().Select(p => CSharpSyntaxTree.ParseText(p.Value, path: p.Key));
    var compilation = WinFormsReference.Instance.WinForms.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.WindowsApplication));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
  }

  [Test]
  public void The_converted_runtime_sample_compiles_against_the_toolkit() {
    var trees = Converted.Value.Files.Select(p => CSharpSyntaxTree.ParseText(p.Value, path: p.Key));
    var compilation = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    // Program.cs registers the platform backends, which these tests do not reference.
    var errors = compilation.GetDiagnostics()
      .Where(d => d.Severity == DiagnosticSeverity.Error)
      .Where(d => !(d.Id == "CS0234" && d.GetMessage(CultureInfo.InvariantCulture).Contains("Hawkynt.NativeForms.Backends", StringComparison.Ordinal)))
      .Where(d => !(d.Id == "CS0246" && d.GetMessage(CultureInfo.InvariantCulture).Contains("Backend", StringComparison.Ordinal)))
      .ToList();

    Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    Assert.That(Converted.Value.Files.Values, Has.None.Contains("#if WINFORMS_ORIGINAL"), "the runtime sample converts with nothing guarded");
  }

  [Test]
  public void A_guarded_statement_names_the_symbol_it_fails_on() {
    var guarded = GuardedCode.Find(new Dictionary<string, string> {
      ["Main.cs"] = """
        using Hawkynt.NativeForms;
        class Main : Form {
          void Go() {
        #if WINFORMS_ORIGINAL
            Application.NoSuchCall();
        #endif
        #if WINFORMS_ORIGINAL
            var x = NoSuchMember;
        #endif
        #if WINFORMS_ORIGINAL
            NoSuchType.Run();
        #endif
        #if WINFORMS_ORIGINAL
            this.Text = "compiles now";
        #endif
          }
        }
        """,
    });

    Assert.That(guarded.Select(g => $"{g.Line}: {string.Join(", ", g.Symbols)}"),
      Is.EqualTo(new[] { "5: Application.NoSuchCall", "8: Form.NoSuchMember", "11: NoSuchType" }));
    Assert.That(guarded.All(g => g.IsGuarded), Is.True);
  }

  [Test]
  public void The_guarded_runtime_API_does_not_fall_behind_the_baseline() {
    var path = Path.Combine(RepositoryRoot(), "NativeForms.Design.Tests", "Import", "WinFormsRuntimeApi.baseline");
    var guarded = GuardedCode.Find(Converted.Value.Files);
    var current = GuardedCode.Count(guarded);
    current["guarded statements"] = guarded.Count(g => g.IsGuarded);
    current["broken statements"] = guarded.Count(g => !g.IsGuarded);
    var regenerate = Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_DOCS") == "1";
    if (!File.Exists(path) && regenerate)
      File.WriteAllText(path, Write(current));

    Assert.That(File.Exists(path), Is.True, $"{path} is missing; write it with NATIVEFORMS_REGENERATE_DOCS=1.");
    var committed = Read(File.ReadAllText(path));
    var worse = current.Where(r => r.Value > committed.GetValueOrDefault(r.Key)).Select(r => $"{r.Key}: {committed.GetValueOrDefault(r.Key)} → {r.Value}").ToList();
    var better = committed.Where(r => r.Value > current.GetValueOrDefault(r.Key)).Select(r => $"{r.Key}: {r.Value} → {current.GetValueOrDefault(r.Key)}").ToList();

    Assert.That(worse, Is.Empty, "More runtime API is guarded than before:" + Environment.NewLine + string.Join(Environment.NewLine, worse)
      + Environment.NewLine + string.Join(Environment.NewLine, guarded.Select(g => $"{g.File}:{g.Line} {string.Join(", ", g.Symbols)}")));
    if (regenerate && better.Count > 0) {
      File.WriteAllText(path, Write(current));
      return;
    }

    Assert.That(better, Is.Empty, "Less runtime API is guarded; update WinFormsRuntimeApi.baseline with NATIVEFORMS_REGENERATE_DOCS=1:"
      + Environment.NewLine + string.Join(Environment.NewLine, better));
  }

  [TestCase("Keys")]
  [TestCase("MessageBoxButtons")]
  [TestCase("MessageBoxIcon")]
  [TestCase("MessageBoxDefaultButton")]
  [TestCase("MessageBoxOptions")]
  [TestCase("DialogResult")]
  // MouseButtons and CloseReason have values of their own: code converts them by name, never by number.
  public void A_runtime_enum_carries_the_WinForms_values(string name) {
    var source = WinFormsReference.Instance.Source("System.Windows.Forms." + name)!;
    var target = WinFormsReference.Instance.Target(name)!;
    var values = target.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToDictionary(f => f.Name, f => Convert.ToInt64(f.ConstantValue, CultureInfo.InvariantCulture));
    var differing = source.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue && values.ContainsKey(f.Name))
      .Where(f => values[f.Name] != Convert.ToInt64(f.ConstantValue, CultureInfo.InvariantCulture))
      .Select(f => $"{f.Name}: {f.ConstantValue} vs {values[f.Name]}").ToList();

    Assert.That(differing, Is.Empty);
  }

  private static string Converts(string body, string extra = "") {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = $$"""
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        class Main : Form {
          Button button = new Button();
          TextBox box = new TextBox();
          Label label = new Label();
          ToolTip tips = new ToolTip();
          void Go(object sender, EventArgs e) {
        {{body}}
          }
        {{extra}}
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Main.cs"];
    Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
    return code;
  }

  [Test]
  public void Application_members_convert_unguarded() {
    var code = Converts("""
          Application.DoEvents();
          var path = Application.StartupPath + Application.ExecutablePath + Application.ProductName + Application.ProductVersion;
          foreach (Form open in Application.OpenForms) open.Text = path;
          Application.UseWaitCursor = true;
          Application.Idle += Go;
          Application.ApplicationExit += Go;
          Application.ThreadException += (s, t) => label.Text = t.Exception.Message;
          Application.Exit();
      """);
    Assert.That(code, Does.Contain("Application.DoEvents()").And.Contain("Application.UseWaitCursor = true"));
  }

  [Test]
  public void List_item_sub_items_and_the_image_key_constructor_keep_their_WinForms_meaning() {
    var code = Converts("""
          var item = new ListViewItem("Notes", "file");
          var grouped = new ListViewItem("Logo", "image", new ListViewGroup("Pictures")) { Tag = 1 };
          item.SubItems.Add("2 KB");
          label.Text = item.SubItems[1].Text + grouped.SubItems.Count;
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("ListViewItem(\"Notes\") { ImageKey = \"file\" }"), code);
      Assert.That(code, Does.Contain("{ ImageKey = \"image\", Group = new ").And.Contain("Tag = 1 }"), code);
      Assert.That(code, Does.Contain("item.Cells.Add(\"2 KB\")").And.Contain("item.Cells[1].Text").And.Contain("grouped.Cells.Count"), code);
    });
  }

  [Test]
  public void Keyed_list_view_indexers_become_the_lookups() {
    var code = Converts("""
          var list = new ListView();
          list.Items.Add("docs", "Documents", 0);
          list.Columns.Add("size", "Size");
          list.Groups.Add("work", "Work");
          label.Text = list.Items["docs"].Text + list.Columns["size"].Width + list.Items[0].Text + list.Groups["work"].Header;
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("list.Items.ItemByKey(\"docs\").Text").And.Contain("list.Columns.ColumnByKey(\"size\").Width"), code);
      Assert.That(code, Does.Contain("list.Groups.GroupByKey(\"work\").Header"), code);
      Assert.That(code, Does.Contain("list.Items[0].Text"), code);
    });
  }

  [Test]
  public void Draw_and_measure_arguments_made_in_drawing_code_take_the_surface() {
    var code = Converts("""
          label.Text = "";
      """, """
          void Row(object sender, DrawItemEventArgs e) {
            e.Graphics.FillRectangle(Brushes.Beige, e.Bounds);
            using (var framed = new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State, Color.Navy, Color.Beige))
              framed.DrawFocusRectangle();
          }
          void Height(object sender, MeasureItemEventArgs e) {
            var g = e.Graphics;
            g.DrawLine(Pens.Gray, 0, 0, 1, 1);
            e.ItemHeight = new MeasureItemEventArgs(g, e.Index, 24).ItemHeight;
          }
          DrawItemEventArgs Plain(DrawItemEventArgs e) => new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, DrawItemState.None);
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State, Color.Navy, Color.Beige)"), code);
      Assert.That(code, Does.Contain("new MeasureItemEventArgs(g.Surface, e.Index, 24)"), code);
      Assert.That(code, Does.Contain("=> new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index,"), "a handler's e.Graphics is the surface");
    });
  }

  [Test]
  public void Strip_caption_arguments_keep_their_text_format_flags_and_take_the_surface() {
    var code = Converts("""
          label.Text = "";
      """, """
          ToolStripItemTextRenderEventArgs Caption(ToolStripItemTextRenderEventArgs e) {
            e.TextFormat |= TextFormatFlags.EndEllipsis;
            return new ToolStripItemTextRenderEventArgs(e.Graphics, e.Item, e.Text, e.TextRectangle, e.TextColor, e.TextFont, TextFormatFlags.Right);
          }
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("e.TextFormat |= global::Hawkynt.NativeForms.Drawing.TextFormatFlags.EndEllipsis;"), code);
      Assert.That(code, Does.Contain("new ToolStripItemTextRenderEventArgs(e.Graphics, e.Item, e.Text, e.TextRectangle, e.TextColor, e.TextFont, global::Hawkynt.NativeForms.Drawing.TextFormatFlags.Right)"), code);
    });
  }

  [Test]
  public void Image_list_drawing_in_drawing_code_takes_the_surface() {
    var code = Converts("""
          label.Text = "";
      """, """
          ImageList icons = new ImageList();
          void Framed(object sender, PaintEventArgs e) {
            e.Graphics.DrawRectangle(Pens.Gray, 0, 0, 20, 20);
            icons.Draw(e.Graphics, 2, 2, 16, 16, 0);
            var g = e.Graphics;
            icons.Draw(g, new Point(1, 1), 0);
          }
          void Plain(object sender, PaintEventArgs e) => icons.Draw(e.Graphics, 0, 0, 0);
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("icons.Draw(e.Graphics, 2, 2, 16, 16, 0)"), code);
      Assert.That(code, Does.Contain("icons.Draw(g.Surface, new Point(1, 1), 0)"), code);
      Assert.That(code, Does.Contain("=> icons.Draw(e.Graphics, 0, 0, 0)"), code);
    });
  }

  [Test]
  public void Program_startup_converts_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        using System;
        using System.Windows.Forms;
        static class Program {
          [STAThread]
          static void Main() {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Form());
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);

    Assert.That(result.Files["Program.cs"], Does.Contain("Application.Run(").And.Not.Contain("#if WINFORMS_ORIGINAL"));
  }

  [Test]
  public void A_converted_Program_keeps_STAThread_and_needs_no_attention_with_implicit_usings() {
    // The binding-source corpus sample's Program.cs (#626): no using System, the SDK's implicit usings bring it.
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        namespace Sample
        {
            internal static class Program
            {
                [STAThread]
                static void Main()
                {
                    ApplicationConfiguration.Initialize();
                    Application.Run(new Form());
                }
            }
        }
        """,
    }, WinFormsReference.Instance.Folder, implicitUsings: true);
    var code = result.Files["Program.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("[STAThread]").And.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty, result.Report.ToMarkdown());
    });
  }

  [Test]
  public void A_code_behind_setting_the_mapping_drops_goes_and_is_reported() {
    // The binding-source corpus sample's CustomerControl (#626) sets its grid's ImeMode in its constructor.
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Customers.cs"] = """
        using System.Windows.Forms;
        namespace Sample;
        public class Customers : UserControl {
          private DataGridView grid;
          public Customers() {
            this.grid = new System.Windows.Forms.DataGridView();
            this.grid.ImeMode = System.Windows.Forms.ImeMode.Disable;
            grid.ImeMode = ImeMode.Off;
            this.grid.TabIndex = 1;
            this.Controls.Add(this.grid);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    var code = result.Files["Customers.cs"];

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("ImeMode").And.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("this.grid.TabIndex = 1;"));
      Assert.That(result.Report.Items.Where(i => i.Item == "DataGridView.ImeMode").Select(i => (i.Line, i.Outcome)),
        Is.EqualTo(new[] { (7, MigrationOutcome.Adjusted), (8, MigrationOutcome.Adjusted) }), result.Report.ToMarkdown());
    });
  }

  [Test]
  public void A_list_views_compatible_state_image_setting_is_dropped_in_designer_and_code_behind() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Files.Designer.cs"] = """
        namespace Sample;
        partial class Files {
          private void InitializeComponent() {
            this.list = new System.Windows.Forms.ListView();
            this.SuspendLayout();
            this.list.UseCompatibleStateImageBehavior = false;
            this.list.View = System.Windows.Forms.View.Details;
            this.Controls.Add(this.list);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ListView list;
        }
        """,
      ["Files.cs"] = """
        using System.Windows.Forms;
        namespace Sample;
        public partial class Files : Form {
          public Files() {
            InitializeComponent();
            list.UseCompatibleStateImageBehavior = true;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);

    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Files.cs"];
    Assert.Multiple(() => {
      Assert.That(result.Files["Files.Designer.cs"], Does.Not.Contain("UseCompatibleStateImageBehavior"));
      // Nothing is dropped silently: the designer's statement is kept for reference (WinFormsFallbacks), the code-behind's goes.
      Assert.That(code, Does.Not.Contain("UseCompatibleStateImageBehavior = true"), code);
      Assert.That(code[code.IndexOf("OnUnsupportedWinFormsMembers() {", StringComparison.Ordinal)..], Does.Contain("this.list.UseCompatibleStateImageBehavior = false;"), code);
      Assert.That(result.Report.Items.Where(static i => i.Item.EndsWith("UseCompatibleStateImageBehavior", StringComparison.Ordinal)).Select(static i => i.Outcome),
        Is.Not.Empty.And.All.EqualTo(MigrationOutcome.Adjusted), result.Report.ToMarkdown());
    });
  }

  [Test]
  public void A_dropped_setting_whose_value_has_side_effects_is_left_for_the_compiler_check() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Customers.cs"] = """
        using System.Windows.Forms;
        namespace Sample;
        public class Customers : UserControl {
          private DataGridView grid = new DataGridView();
          private int asked;
          private ImeMode Next() { ++asked; return ImeMode.Off; }
          public Customers() {
            grid.ImeMode = Next();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);

    Assert.That(result.Report.Items.Where(i => i.Item == "DataGridView.ImeMode"), Is.Empty, "the call would be lost with the statement");
  }

  [Test]
  public void MessageBox_overloads_return_their_result_unguarded() {
    var code = Converts("""
          if (MessageBox.Show(this, "Save?", "App", MessageBoxButtons.YesNo) == DialogResult.Yes) Text = "saved";
          MessageBox.Show("Done");
          MessageBox.Show("Done", "App");
          var answer = MessageBox.Show(this, "Retry?", "App", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
          MessageBox.Show("Right", "App", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, MessageBoxOptions.RightAlign);
      """);
    Assert.That(code, Does.Contain("MessageBoxDefaultButton.Button2").And.Contain("MessageBoxOptions.RightAlign"));
  }

  [Test]
  public void Invoke_and_thread_marshalling_convert_unguarded() {
    var code = Converts("""
          if (InvokeRequired) { Invoke(new Action(() => Text = "x")); return; }
          BeginInvoke((MethodInvoker)delegate { label.Text = "posted"; });
          var pending = BeginInvoke(new Action(() => label.Text = "again"));
          EndInvoke(pending);
          label.Invoke((Action)(() => label.Text = "label"));
          var handle = IsHandleCreated ? Handle : IntPtr.Zero;
      """);
    Assert.That(code, Does.Contain("BeginInvoke(").And.Contain("EndInvoke(pending)"));
  }

  [Test]
  public void Invoke_with_arguments_InvokeAsync_and_the_wide_corpus_members_convert_unguarded() {
    var code = Converts("""
          BeginInvoke(onText, new object[] { "posted" });
          Invoke(onText, "now");
          object boxed = 3;
          BeginInvoke(new Counted(Count), new object[] { boxed, this });
          label.BeginInvoke(onPair, 1, 2);
          _ = InvokeAsync(() => label.Text = "async");
          _ = label.InvokeAsync(async token => { await System.Threading.Tasks.Task.Delay(1, token); });
          label.Top = button.Bottom + 4;
          label.Left = button.Right;
          label.Font = SystemInformation.MenuFont;
          button.Font = DefaultFont;
          if (Application.MessageLoop && Application.RenderWithVisualStyles) label.Text = "loop";
          var owner = FromHandle(Handle) ?? FromChildHandle(Handle);
      """, """
          delegate void Counted(int count, Main sender);
          delegate void Pair(int a, int b);
          readonly Action<string> onText = text => { };
          readonly Pair onPair = (a, b) => { };
          void Count(int count, Main sender) { }
      """);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("BeginInvoke(onText.Invoke, \"posted\")").And.Contain("Invoke(onText.Invoke, \"now\")"));
      Assert.That(code, Does.Contain("BeginInvoke(Count, (int)boxed, this)"));
      Assert.That(code, Does.Contain("label.BeginInvoke(onPair.Invoke, 1, 2)"));
    });
  }

  [Test]
  public void Control_layout_and_geometry_convert_unguarded() {
    Converts("""
          SuspendLayout();
          var screen = PointToScreen(new Point(1, 2));
          var client = PointToClient(Cursor.Position);
          var bounds = RectangleToScreen(new Rectangle(Point.Empty, Size));
          var child = GetChildAtPoint(client);
          var found = Controls.Find("box", true);
          button.BringToFront();
          label.SendToBack();
          SelectNextControl(box, true, true, true, true);
          box.Focus();
          box.Select();
          var owner = box.FindForm();
          Invalidate();
          Update();
          Refresh();
          ResumeLayout(false);
          PerformLayout();
      """);
  }

  [Test]
  public void A_control_disposing_its_own_state_converts_unguarded() {
    var code = Converts("""
          button.Disposed += Go;
          if (!box.IsDisposed && !box.Disposing) box.Dispose();
      """, """
          class Pane : Control {
            readonly Timer flash = new Timer();
            protected override void Dispose(bool disposing) {
              if (!IsDisposed && disposing) flash.Dispose();
              base.Dispose(disposing);
            }
          }
      """);
    Assert.That(code, Does.Contain("protected override void Dispose(bool disposing)").And.Contain("base.Dispose(disposing);"));
  }

  [Test]
  public void A_message_filter_converts_unguarded() {
    var code = Converts("""
          var filter = new Swallow();
          Application.AddMessageFilter(filter);
          Application.RemoveMessageFilter(filter);
      """, """
          class Swallow : IMessageFilter {
            public bool PreFilterMessage(ref Message m) => m.Msg == 0x0100 && m.HWnd != IntPtr.Zero && m.LParam != IntPtr.Zero;
          }
      """);
    Assert.That(code, Does.Contain("Application.AddMessageFilter(filter)").And.Contain("PreFilterMessage(ref Message m)"));
  }

  [Test]
  public void Form_dialog_members_convert_unguarded() {
    Converts("""
          using (var dialog = new Form()) {
            if (dialog.ShowDialog(this) == DialogResult.OK) Text = "ok";
          }
          DialogResult = DialogResult.Cancel;
          Activate();
          Hide();
          Close();
      """);
  }

  [Test]
  public void A_FormClosed_handler_reading_the_close_reason_converts_unguarded() {
    var code = Converts("FormClosed += Closed;", """
          void Closed(object sender, FormClosedEventArgs e) {
            if (e.CloseReason == CloseReason.UserClosing) Text = "bye";
          }
      """);
    Assert.That(code, Does.Contain("FormClosedEventArgs e").And.Contain("e.CloseReason"));
  }

  [Test]
  public void A_FormClosing_handler_that_tells_the_end_of_the_session_apart_converts_unguarded() {
    var code = Converts("FormClosing += Closing;", """
          void Closing(object sender, FormClosingEventArgs e) {
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing) Text = "saved";
          }
      """);
    Assert.That(code, Does.Contain("CloseReason.WindowsShutDown").And.Contain("CloseReason.TaskManagerClosing"));
  }

  [Test]
  public void Event_arguments_of_links_navigation_splitters_drop_downs_and_drags_convert_unguarded() {
    var code = Converts("""
          var link = new LinkLabel();
          link.LinkClicked += Clicked;
          var browser = new WebBrowser();
          browser.Navigated += Navigated;
          var split = new SplitContainer();
          split.SplitterMoved += Moved;
          var menu = new ContextMenuStrip();
          menu.Closed += Closed;
          var list = new ListView();
          list.ItemDrag += Dragged;
      """, """
          void Clicked(object sender, LinkLabelLinkClickedEventArgs e) { e.Link.Visited = true; label.Text = e.Link.LinkData as string; }
          void Navigated(object sender, WebBrowserNavigatedEventArgs e) { label.Text = e.Url.Host + e.Url; }
          void Moved(object sender, SplitterEventArgs e) { label.Text = $"{e.SplitX},{e.SplitY} {e.X},{e.Y}"; }
          void Closed(object sender, ToolStripDropDownClosedEventArgs e) { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) label.Text = "picked"; }
          void Dragged(object sender, ItemDragEventArgs e) { if (e.Button == MouseButtons.Left) DoDragDrop(e.Item, DragDropEffects.Move); }
      """);
    Assert.That(code, Does.Contain("new global::System.Uri(e.Url, global::System.UriKind.RelativeOrAbsolute).Host"));
  }

  [Test]
  public void WebBrowser_navigation_state_dialogs_and_windows_convert_unguarded() {
    var code = Converts("""
          var browser = new WebBrowser();
          browser.CanGoBackChanged += Go;
          browser.CanGoForwardChanged += Go;
          browser.EncryptionLevelChanged += Go;
          if (browser.IsBusy || browser.IsOffline || browser.ReadyState != WebBrowserReadyState.Complete) return;
          if (browser.EncryptionLevel == WebBrowserEncryptionLevel.Insecure) label.Text = "plain";
          browser.GoHome();
          browser.GoSearch();
          browser.Navigate("https://example.org/", true);
          browser.Navigate(new Uri("https://example.org/"), "content");
          browser.Navigate(new Uri("https://example.org/"));
          browser.ShowPrintDialog();
          browser.ShowPrintPreviewDialog();
          browser.ShowPageSetupDialog();
          browser.ShowPropertiesDialog();
          browser.ShowSaveAsDialog();
      """);
    Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;").And.Contain("Navigated += Go"), code);
  }

  [Test]
  public void WebBrowser_overrides_of_renamed_events_run_from_the_toolkit_events() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Browser.cs"] = """
        using System;
        using System.Windows.Forms;
        class Browser : WebBrowser {
          public int Raised;
          protected override void OnEncryptionLevelChanged(EventArgs e) { ++Raised; base.OnEncryptionLevelChanged(e); }
          protected override void OnFileDownload(EventArgs e) { ++Raised; base.OnFileDownload(e); }
          protected override void OnCanGoBackChanged(EventArgs e) { ++Raised; base.OnCanGoBackChanged(e); }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Browser.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("this.Navigated += (_, e) => this.OnEncryptionLevelChanged(e);"), code);
      Assert.That(code, Does.Contain("this.DownloadStarting += (_, e) => this.OnFileDownload(e);"), code);
    });
  }

  [Test]
  public void Drop_descriptions_and_drag_images_convert_unguarded() {
    Converts("""
          AllowDrop = true;
          DragOver += Over;
          GiveFeedback += Feedback;
          Bitmap image = null;
          DoDragDrop("cat", DragDropEffects.Copy, image, new Point(8, 8), false);
      """, """
          void Over(object sender, DragEventArgs e) {
            e.Effect = (e.KeyState & 8) == 8 ? DragDropEffects.Copy : DragDropEffects.Move;
            e.DropImageType = e.Effect == DragDropEffects.Copy ? DropImageType.Copy : DropImageType.Move;
            e.Message = "Drop into %1";
            e.MessageReplacementToken = "Cats";
          }
          void Feedback(object sender, GiveFeedbackEventArgs e) {
            if (e.DragImage != null && !e.UseDefaultDragImage) e.CursorOffset = new Point(e.CursorOffset.X + 1, e.CursorOffset.Y);
            var copy = new GiveFeedbackEventArgs(e.Effect, false, e.DragImage, e.CursorOffset, true);
            e.UseDefaultCursors = copy.UseDefaultCursors;
          }
      """);
  }

  [Test]
  public void A_typed_drag_converts_unguarded() {
    var code = Converts("""
          Bitmap image = null;
          DoDragDropAsJson(new Point(1, 2), DragDropEffects.Copy);
          DoDragDropAsJson("cat", DragDropEffects.Move, image, new Point(4, 4), true);
      """);
    Assert.That(code, Does.Contain("DoDragDropAsJson(new Point(1, 2), DragDropEffects.Copy);"), code);
  }

  [Test]
  public void A_strip_item_drag_with_an_image_converts_unguarded() {
    var code = Converts("""
          var strip = new ToolStrip();
          var item = new ToolStripButton("Drag me");
          strip.Items.Add(item);
          Bitmap image = null;
          item.DoDragDrop("cat", DragDropEffects.Copy, image, new Point(4, 4), true);
      """);
    Assert.That(code, Does.Contain("item.DoDragDrop(\"cat\", DragDropEffects.Copy, image, new Point(4, 4), true);"), code);
  }

  [Test]
  public void Client_rectangle_control_styles_and_input_language_convert_unguarded() {
    var code = Converts("""
          SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
          UpdateStyles();
          var buffered = GetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw);
          var screen = RectangleToScreen(ClientRectangle);
          label.Text = $"{buffered} {screen} {button.ClientRectangle.Width}";
          var language = InputLanguage.CurrentInputLanguage;
          label.Text = language.Culture.Name + InputLanguage.DefaultInputLanguage.LayoutName + InputLanguage.InstalledInputLanguages.Count;
          InputLanguage.CurrentInputLanguage = InputLanguage.FromCulture(language.Culture) ?? language;
          ((System.ComponentModel.ISupportInitialize)box).BeginInit();
          ((System.ComponentModel.ISupportInitialize)box).EndInit();
      """);
    Assert.That(code, Does.Contain("var buffered = true;").And.Not.Contain("SetStyle").And.Not.Contain("UpdateStyles"));
  }

  [Test]
  public void GetStyle_of_a_style_the_canvas_does_not_have_is_reported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = "using System.Windows.Forms; class Main : Control { bool Selectable() => GetStyle(ControlStyles.Selectable); }",
    }, WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Any(i => i.Item == "GetStyle" && i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("UserPaint", StringComparison.Ordinal)), Is.True);
  }

  [Test]
  public void Clipboard_members_convert_unguarded() {
    Converts("""
          Clipboard.SetText("hello");
          if (Clipboard.ContainsText()) label.Text = Clipboard.GetText();
          var image = Clipboard.GetImage();
          if (image != null) Clipboard.SetImage(image);
          Clipboard.SetDataObject("copied", true);
          var data = Clipboard.GetDataObject();
          if (data != null && data.GetDataPresent(DataFormats.Text)) label.Text = (string)data.GetData(DataFormats.Text);
          Clipboard.Clear();
      """);
  }

  [Test]
  public void Data_object_members_convert_unguarded() {
    Converts("""
          var data = new DataObject();
          data.SetData(DataFormats.UnicodeText, false, "cat");
          data.SetText("{\\rtf1 cat}", TextDataFormat.Rtf);
          var files = new System.Collections.Specialized.StringCollection();
          files.Add("a.txt");
          data.SetFileDropList(files);
          data.SetAudio(new byte[] { 1 });
          if (data.GetDataPresent(DataFormats.FileDrop, true) && data.ContainsText(TextDataFormat.Rtf)) label.Text = data.GetText(TextDataFormat.Rtf);
          if (data.TryGetData(DataFormats.UnicodeText, out string text)) label.Text = text;
          System.Windows.Forms.DataFormats.Format format = DataFormats.GetFormat(DataFormats.Html);
          label.Text = format.Name + format.Id + DataFormats.GetFormat(13).Name + DataFormats.OemText + DataFormats.WaveAudio;
          IDropTarget target = this;
          var effect = DragDropEffects.Copy | DragDropEffects.Scroll;
      """);
  }

  [Test]
  public void Clipboard_formats_files_audio_and_data_convert_unguarded() {
    Converts("""
          Clipboard.SetText("{\\rtf1 cat}", TextDataFormat.Rtf);
          if (Clipboard.ContainsText(TextDataFormat.Rtf)) label.Text = Clipboard.GetText(TextDataFormat.Rtf);
          var files = new System.Collections.Specialized.StringCollection();
          files.Add(@"C:\a.txt");
          Clipboard.SetFileDropList(files);
          if (Clipboard.ContainsFileDropList()) label.Text = Clipboard.GetFileDropList()[0];
          Clipboard.SetAudio(new byte[] { 1 });
          if (Clipboard.ContainsAudio()) Clipboard.GetAudioStream().Dispose();
          Clipboard.SetData("cats", 3);
          if (Clipboard.ContainsData("cats")) label.Text = Clipboard.GetData("cats").ToString();
          Clipboard.SetDataAsJson("json", label.Text);
          if (Clipboard.TryGetData("json", out string json)) label.Text = json;
          Clipboard.SetDataObject(new DataObject(DataFormats.Text, "dog"), true, 5, 50);
      """);
  }

  [Test]
  public void Cursor_screen_and_system_information_convert_unguarded() {
    Converts("""
          Cursor.Current = Cursors.WaitCursor;
          var where = Cursor.Position;
          UseWaitCursor = true;
          var area = Screen.PrimaryScreen.WorkingArea;
          var all = Screen.AllScreens.Length + Screen.FromControl(this).Bounds.Width + Screen.GetWorkingArea(this).Height;
          var size = SystemInformation.VirtualScreen.Width + SystemInformation.DoubleClickTime + SystemInformation.CaptionHeight;
          var machine = SystemInformation.ComputerName + SystemInformation.UserName;
          var pointer = MousePosition;
          if (MouseButtons == MouseButtons.Left) Cursor.Current = Cursors.Default;
      """);
  }

  [Test]
  public void Keys_send_keys_timer_tooltip_and_help_convert_unguarded() {
    Converts("""
          if ((ModifierKeys & Keys.Control) == Keys.Control) SendKeys.Send("^a");
          SendKeys.SendWait("{ENTER}");
          var timer = new Timer { Interval = 500 };
          timer.Tick += Go;
          timer.Start();
          tips.SetToolTip(button, "Click me");
          Help.ShowHelp(this, "https://example.org/help");
      """);
  }

  private static string Write(IReadOnlyDictionary<string, int> rows) {
    var text = new StringBuilder(Header);
    foreach (var key in (string[])["guarded statements", "broken statements"])
      text.Append(CultureInfo.InvariantCulture, $"{key}: {rows.GetValueOrDefault(key)}\n");
    text.Append('\n');
    foreach (var (key, value) in rows.Where(r => !r.Key.EndsWith(" statements", StringComparison.Ordinal)))
      text.Append(CultureInfo.InvariantCulture, $"{key}: {value}\n");
    return text.ToString();
  }

  private static Dictionary<string, int> Read(string text) {
    var rows = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var raw in text.ReplaceLineEndings("\n").Split('\n')) {
      var line = raw.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
        continue;
      var colon = line.LastIndexOf(": ", StringComparison.Ordinal);
      rows[line[..colon]] = int.Parse(line[(colon + 2)..], CultureInfo.InvariantCulture);
    }

    return rows;
  }

  internal static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
