using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #473: a form per shipped mapping file, written the way the suite's designer writes it, converts with only that
/// file, compiles against the toolkit, parses without diagnostics and renders.
/// </summary>
[TestFixture]
internal sealed class WinFormsSuiteSampleTests {
  /// <summary>Converts with the built-in table and one shipped file, and checks the result builds, parses and renders.</summary>
  private static (WinFormsConversionResult Result, DesignScene Scene) Convert(string mappingFile, params (string Name, string Text)[] files) {
    var mapping = WinFormsShippedMappingTests.With(mappingFile);
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.Name, f => f.Text), referenceDirectory: WinFormsReference.Instance.Folder, mapping: mapping);
    WinFormsConversionTests.Compile(result.Files);

    DesignScene? first = null;
    foreach (var (name, text) in result.Files.Where(f => f.Key.EndsWith(".Designer.cs", StringComparison.Ordinal))) {
      var doc = DesignDocument.Parse(text);
      Assert.That(doc.Diagnostics, Is.Empty, name + Environment.NewLine + text);
      var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
      Assert.That(DesignRenderer.Render(scene, 1, (w, h, color) => new SoftwareBitmapSurface(w, h, color)).Argb.Distinct().Count(), Is.GreaterThan(1), name);
      first ??= scene;
    }

    Assert.That(result.UsesSuites.Select(s => s.Name), Has.Member(mapping.Suites[^1].Name));
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Item.Contains("third-party", StringComparison.Ordinal)), Is.Empty,
      "every suite type the sample uses has an entry");
    return (result, first!);
  }

  private static string Item(WinFormsConversionResult result, string item) => result.Report.Items.Single(i => i.Item == item).Outcome.ToString();

  [Test]
  public void Given_AScintillaEditor_Then_ItBecomesACodeTextBox() {
    var (result, scene) = Convert("scintillanet.json",
      ("Editor.Designer.cs", """
        namespace Notes;
        partial class Editor {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.scintilla = new ScintillaNET.Scintilla();
            this.SuspendLayout();
            this.scintilla.Dock = System.Windows.Forms.DockStyle.Fill;
            this.scintilla.Name = "scintilla";
            this.scintilla.CaretLineVisible = true;
            this.scintilla.TabWidth = 2;
            this.scintilla.ViewEol = true;
            this.scintilla.Lexer = ScintillaNET.Lexer.Cpp;
            this.scintilla.ScrollWidth = 1;
            this.scintilla.Text = "int main() { }";
            this.scintilla.CharAdded += new System.EventHandler<ScintillaNET.CharAddedEventArgs>(this.OnCharAdded);
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Controls.Add(this.scintilla);
            this.Name = "Editor";
            this.ResumeLayout(false);
          }

          private ScintillaNET.Scintilla scintilla;
        }
        """),
      ("Editor.cs", """
        using System.Windows.Forms;
        using ScintillaNET;
        namespace Notes;
        partial class Editor : Form {
          public Editor() { InitializeComponent(); }

          void OnCharAdded(object sender, CharAddedEventArgs e) { }

          void Reset() {
            scintilla.EmptyUndoBuffer();
            scintilla.SetSelection(4, 1);
            scintilla.Zoom = 2;
            var length = scintilla.TextLength;
            scintilla.AppendText("// end");
          }
        }
        """));

    var editor = (CodeTextBox)scene.Find("scintilla")!;
    var code = result.Files["Editor.cs"];
    Assert.Multiple(() => {
      Assert.That(editor.HighlightCurrentLine, Is.True);
      Assert.That(editor.ShowLineEndings, Is.True);
      Assert.That(editor.TabWidth, Is.EqualTo(2));
      Assert.That(editor.Text, Is.EqualTo("int main() { }"));
      Assert.That(code, Does.Contain("KeyPressEventArgs e").And.Contain("scintilla.ClearUndo();").And.Contain("scintilla.ZoomPercent = 100 + 2 * 10;")
        .And.Contain("scintilla.Text.Length").And.Contain("scintilla.Text += \"// end\";"), code);
      Assert.That(Item(result, "scintilla.Lexer"), Is.EqualTo(nameof(MigrationOutcome.Fallback)));
      Assert.That(result.Files["Editor.Designer.cs"], Does.Contain("this.scintilla.KeyPress += this.OnCharAdded;").And.Not.Contain("ScrollWidth"));
    });
  }

  [Test]
  public void Given_AFastColoredTextBox_Then_ItBecomesACodeTextBox() {
    var (result, scene) = Convert("fastcoloredtextbox.json",
      ("Editor.Designer.cs", """
        namespace Notes;
        partial class Editor {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.fctb = new FastColoredTextBoxNS.FastColoredTextBox();
            ((System.ComponentModel.ISupportInitialize)(this.fctb)).BeginInit();
            this.SuspendLayout();
            this.fctb.AutoCompleteBrackets = true;
            this.fctb.AutoScrollMinSize = new System.Drawing.Size(27, 14);
            this.fctb.BackBrush = null;
            this.fctb.CharHeight = 14;
            this.fctb.CharWidth = 8;
            this.fctb.Cursor = System.Windows.Forms.Cursors.IBeam;
            this.fctb.DisabledColor = System.Drawing.Color.FromArgb(((int)(((byte)(100)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))), ((int)(((byte)(180)))));
            this.fctb.Dock = System.Windows.Forms.DockStyle.Fill;
            this.fctb.IsReplaceMode = false;
            this.fctb.Language = FastColoredTextBoxNS.Language.CSharp;
            this.fctb.Name = "fctb";
            this.fctb.Paddings = new System.Windows.Forms.Padding(0);
            this.fctb.SelectionColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(0)))), ((int)(((byte)(0)))), ((int)(((byte)(255)))));
            this.fctb.TabLength = 2;
            this.fctb.Text = "class A { }";
            this.fctb.Zoom = 120;
            this.fctb.TextChanged += new System.EventHandler<FastColoredTextBoxNS.TextChangedEventArgs>(this.OnTextChanged);
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Controls.Add(this.fctb);
            this.Name = "Editor";
            ((System.ComponentModel.ISupportInitialize)(this.fctb)).EndInit();
            this.ResumeLayout(false);
          }

          private FastColoredTextBoxNS.FastColoredTextBox fctb;
        }
        """),
      ("Editor.cs", """
        using System.Windows.Forms;
        using FastColoredTextBoxNS;
        namespace Notes;
        partial class Editor : Form {
          public Editor() { InitializeComponent(); }

          void OnTextChanged(object sender, TextChangedEventArgs e) { }

          void Go() {
            fctb.Navigate(3);
            fctb.DoCaretVisible();
            fctb.CollapseAllFoldingBlocks();
          }
        }
        """));

    var editor = (CodeTextBox)scene.Find("fctb")!;
    var code = result.Files["Editor.cs"];
    Assert.Multiple(() => {
      Assert.That(editor.AutoCloseBrackets, Is.True);
      Assert.That(editor.TabWidth, Is.EqualTo(2));
      Assert.That(editor.ZoomPercent, Is.EqualTo(120));
      Assert.That(code, Does.Contain("System.EventArgs e").Or.Contain("EventArgs e").And.Contain("fctb.ScrollToCaret();").And.Contain("fctb.FoldAll();")
        .And.Contain("fctb.GetFirstCharIndexFromLine(3)"), code);
      Assert.That(Item(result, "fctb.Language"), Is.EqualTo(nameof(MigrationOutcome.Fallback)));
    });
  }

  [Test]
  public void Given_ADockPanelSuiteWorkspace_Then_ItDocksOnTheToolkitsDockPanel() {
    var (result, scene) = Convert("dockpanelsuite.json",
      ("Main.Designer.cs", """
        namespace Studio;
        partial class Main {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.dockPanel = new WeifenLuo.WinFormsUI.Docking.DockPanel();
            this.vS2015BlueTheme1 = new WeifenLuo.WinFormsUI.Docking.VS2015BlueTheme();
            this.SuspendLayout();
            this.dockPanel.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dockPanel.DockBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(41)))), ((int)(((byte)(57)))), ((int)(((byte)(85)))));
            this.dockPanel.DocumentStyle = WeifenLuo.WinFormsUI.Docking.DocumentStyle.DockingWindow;
            this.dockPanel.DocumentTabStripLocation = WeifenLuo.WinFormsUI.Docking.DocumentTabStripLocation.Bottom;
            this.dockPanel.Location = new System.Drawing.Point(0, 0);
            this.dockPanel.Name = "dockPanel";
            this.dockPanel.Size = new System.Drawing.Size(640, 480);
            this.dockPanel.Theme = this.vS2015BlueTheme1;
            this.dockPanel.ActiveDocumentChanged += new System.EventHandler(this.OnActiveDocument);
            this.ClientSize = new System.Drawing.Size(640, 480);
            this.Controls.Add(this.dockPanel);
            this.IsMdiContainer = true;
            this.Name = "Main";
            this.ResumeLayout(false);
          }

          private WeifenLuo.WinFormsUI.Docking.DockPanel dockPanel;
          private WeifenLuo.WinFormsUI.Docking.VS2015BlueTheme vS2015BlueTheme1;
        }
        """),
      ("Main.cs", """
        using System;
        using System.Windows.Forms;
        using WeifenLuo.WinFormsUI.Docking;
        namespace Studio;
        partial class Main : Form {
          public Main() { InitializeComponent(); }

          void OnActiveDocument(object sender, EventArgs e) { }

          void Open() {
            var page = new Page();
            page.Show(dockPanel);
            page.TabText = "Untitled";
            dockPanel.SaveAsXml("layout.xml");
          }
        }
        """),
      ("Page.Designer.cs", """
        namespace Studio;
        partial class Page {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.label = new System.Windows.Forms.Label();
            this.SuspendLayout();
            this.label.Location = new System.Drawing.Point(12, 12);
            this.label.Name = "label";
            this.label.Size = new System.Drawing.Size(120, 20);
            this.label.Text = "Nothing open";
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(300, 200);
            this.Controls.Add(this.label);
            this.Name = "Page";
            this.ShowHint = WeifenLuo.WinFormsUI.Docking.DockState.Document;
            this.TabText = "Page";
            this.ResumeLayout(false);
          }

          private System.Windows.Forms.Label label;
        }
        """),
      ("Page.cs", """
        using WeifenLuo.WinFormsUI.Docking;
        namespace Studio;
        partial class Page : DockContent {
          public Page() { InitializeComponent(); }

          void Park() {
            this.Hide();
            this.DockState = DockState.DockLeftAutoHide;
          }
        }
        """));

    var panel = (DockPanel)scene.Find("dockPanel")!;
    var code = result.Files["Main.cs"] + result.Files["Page.cs"];
    var page = result.Files["Page.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(panel.DocumentTabStripEdge, Is.EqualTo(TabAlignment.Bottom));
      Assert.That(panel.BackColor, Is.EqualTo(Color.FromArgb(41, 57, 85)));
      Assert.That(page, Does.Contain("this.Title = \"Page\";").And.Contain("this.DockState = global::Hawkynt.NativeForms.DockState.Document;").And.Not.Contain("AutoScale"), page);
      Assert.That(code, Does.Contain("dockPanel.Add(page);").And.Contain("page.Title = \"Untitled\";").And.Contain(": DockContent")
        .And.Contain("this.DockState = global::Hawkynt.NativeForms.DockState.Hidden;").And.Contain("DockState.AutoHide")
        .And.Contain("dockPanel.SaveLayout()"), code);
      Assert.That(result.Files["Main.Designer.cs"], Does.Contain("#if WINFORMS_ORIGINAL"), "the theme component is kept for reference only");
    });
  }

  [Test]
  public void Given_ACallWithMoreArgumentsThanItsRuleTakes_Then_ItIsReportedNotCut() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Tools.cs"] = """
        using WeifenLuo.WinFormsUI.Docking;
        namespace Studio;
        class Tools {
          void Open(DockContent content, DockPanel panel) {
            content.Show(panel, DockState.DockLeft);
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: WinFormsShippedMappingTests.With("dockpanelsuite.json"));

    var item = result.Report.Items.Single(i => i.Item == "Show");
    Assert.Multiple(() => {
      Assert.That((item.File, item.Line, item.Outcome), Is.EqualTo(("Tools.cs", 5, MigrationOutcome.NeedsAttention)));
      Assert.That(item.Detail, Does.StartWith("The rule for Show takes 1 argument(s); this call passes 2."));
      Assert.That(result.Files["Tools.cs"], Does.Not.Contain("panel.Add(content);"), "the second argument is not dropped silently");
    });
  }

  [TestCase("Krypton.Toolkit", "krypton.json")]
  [TestCase("ComponentFactory.Krypton.Toolkit", "krypton-componentfactory.json")]
  public void Given_AKryptonForm_Then_ItBecomesStandardControlsWithoutPalettes(string ns, string file) {
    var (result, scene) = Convert(file,
      ("Login.Designer.cs", $$"""
        namespace Shop;
        partial class Login {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.manager = new {{ns}}.KryptonManager(this.components);
            this.group = new {{ns}}.KryptonGroupBox();
            this.user = new {{ns}}.KryptonTextBox();
            this.prompt = new {{ns}}.KryptonLabel();
            this.ok = new {{ns}}.KryptonButton();
            this.remember = new {{ns}}.KryptonCheckBox();
            ((System.ComponentModel.ISupportInitialize)(this.group)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.group.Panel)).BeginInit();
            this.group.Panel.SuspendLayout();
            this.group.SuspendLayout();
            this.SuspendLayout();
            this.manager.GlobalPaletteMode = {{ns}}.PaletteModeManager.Office2010Blue;
            this.group.Location = new System.Drawing.Point(12, 12);
            this.group.Name = "group";
            this.group.Panel.Controls.Add(this.remember);
            this.group.Panel.Controls.Add(this.ok);
            this.group.Panel.Controls.Add(this.prompt);
            this.group.Panel.Controls.Add(this.user);
            this.group.Size = new System.Drawing.Size(260, 160);
            this.group.StateCommon.Back.Color1 = System.Drawing.Color.White;
            this.group.Values.Heading = "Sign in";
            this.prompt.Location = new System.Drawing.Point(8, 8);
            this.prompt.Name = "prompt";
            this.prompt.PaletteMode = {{ns}}.PaletteMode.Office2010Blue;
            this.prompt.Size = new System.Drawing.Size(60, 20);
            this.prompt.Values.Text = "User";
            this.user.CueHint.CueHintText = "name or e-mail";
            this.user.Location = new System.Drawing.Point(80, 8);
            this.user.Name = "user";
            this.user.Size = new System.Drawing.Size(160, 23);
            this.remember.Location = new System.Drawing.Point(8, 40);
            this.remember.Name = "remember";
            this.remember.Size = new System.Drawing.Size(120, 20);
            this.remember.Values.Text = "Remember me";
            this.ok.Location = new System.Drawing.Point(160, 90);
            this.ok.Name = "ok";
            this.ok.Size = new System.Drawing.Size(80, 25);
            this.ok.StateCommon.Content.ShortText.Font = new System.Drawing.Font("Segoe UI", 9F);
            this.ok.Values.Text = "Sign in";
            this.ok.Click += new System.EventHandler(this.OnOk);
            this.ClientSize = new System.Drawing.Size(284, 190);
            this.Controls.Add(this.group);
            this.Name = "Login";
            this.Text = "Sign in";
            ((System.ComponentModel.ISupportInitialize)(this.group.Panel)).EndInit();
            this.group.Panel.ResumeLayout(false);
            this.group.Panel.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.group)).EndInit();
            this.group.ResumeLayout(false);
            this.ResumeLayout(false);
          }

          private {{ns}}.KryptonManager manager;
          private {{ns}}.KryptonGroupBox group;
          private {{ns}}.KryptonTextBox user;
          private {{ns}}.KryptonLabel prompt;
          private {{ns}}.KryptonButton ok;
          private {{ns}}.KryptonCheckBox remember;
        }
        """),
      ("Login.cs", $$"""
        using System;
        using {{ns}};
        namespace Shop;
        partial class Login : KryptonForm {
          public Login() { InitializeComponent(); }

          void OnOk(object sender, EventArgs e) => ok.Values.Text = user.Text;
        }
        """));

    var group = (GroupBox)scene.Find("group")!;
    Assert.Multiple(() => {
      Assert.That(group.Text, Is.EqualTo("Sign in"));
      Assert.That(group.Controls.Select(c => c.Name), Is.EquivalentTo(new[] { "remember", "ok", "prompt", "user" }), "the Panel's controls move onto the group box");
      Assert.That(((Button)scene.Find("ok")!).Text, Is.EqualTo("Sign in"));
      Assert.That(((Label)scene.Find("prompt")!).Text, Is.EqualTo("User"));
      Assert.That(((CheckBox)scene.Find("remember")!).Text, Is.EqualTo("Remember me"));
      Assert.That(((TextBox)scene.Find("user")!).PlaceholderText, Is.EqualTo("name or e-mail"));
      Assert.That(result.Files["Login.cs"], Does.Contain(": global::Hawkynt.NativeForms.Form").And.Contain("ok.Text = user.Text"), result.Files["Login.cs"]);
      Assert.That(result.Files["Login.Designer.cs"], Does.Not.Contain("StateCommon").And.Not.Contain("PaletteMode =").Or.Contain("#if WINFORMS_ORIGINAL"));
    });
  }

  [Test]
  public void Given_AnObjectListView_Then_ItBecomesAListViewAndTheModelBindingIsReported() {
    var (result, scene) = Convert("objectlistview.json",
      ("People.Designer.cs", """
        namespace Crm;
        partial class People {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.list = new BrightIdeasSoftware.ObjectListView();
            this.nameColumn = new BrightIdeasSoftware.OLVColumn();
            this.cityColumn = new BrightIdeasSoftware.OLVColumn();
            ((System.ComponentModel.ISupportInitialize)(this.list)).BeginInit();
            this.SuspendLayout();
            this.list.AllColumns.Add(this.nameColumn);
            this.list.AllColumns.Add(this.cityColumn);
            this.list.CellEditActivation = BrightIdeasSoftware.ObjectListView.CellEditActivateMode.DoubleClick;
            this.list.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.nameColumn,
            this.cityColumn});
            this.list.Dock = System.Windows.Forms.DockStyle.Fill;
            this.list.EmptyListMsg = "Nobody yet";
            this.list.FullRowSelect = true;
            this.list.Name = "list";
            this.list.ShowGroups = false;
            this.list.UseCompatibleStateImageBehavior = false;
            this.list.View = System.Windows.Forms.View.Details;
            this.list.SelectionChanged += new System.EventHandler(this.OnSelection);
            this.nameColumn.AspectName = "Name";
            this.nameColumn.Text = "Name";
            this.nameColumn.Width = 160;
            this.cityColumn.AspectName = "City";
            this.cityColumn.FillsFreeSpace = true;
            this.cityColumn.Text = "City";
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Controls.Add(this.list);
            this.Name = "People";
            ((System.ComponentModel.ISupportInitialize)(this.list)).EndInit();
            this.ResumeLayout(false);
          }

          private BrightIdeasSoftware.ObjectListView list;
          private BrightIdeasSoftware.OLVColumn nameColumn;
          private BrightIdeasSoftware.OLVColumn cityColumn;
        }
        """),
      ("People.cs", """
        using System;
        using System.Windows.Forms;
        namespace Crm;
        partial class People : Form {
          public People() { InitializeComponent(); }

          void OnSelection(object sender, EventArgs e) { }

          void Load(object[] people) {
            list.SetObjects(people);
          }
        }
        """));

    var list = (ListView)scene.Find("list")!;
    Assert.Multiple(() => {
      Assert.That(list.FullRowSelect, Is.True);
      Assert.That(list.View, Is.EqualTo(ListViewView.Details));
      Assert.That(list.Columns.Select(c => c.Text), Is.EqualTo(new[] { "Name", "City" }));
      Assert.That(result.Files["People.Designer.cs"], Does.Contain("this.list.SelectedIndexChanged += this.OnSelection;"));
      Assert.That(Item(result, "nameColumn.AspectName"), Is.EqualTo(nameof(MigrationOutcome.Fallback)));
      Assert.That(result.Report.Items.Where(i => i.File == "People.cs" && i.Detail.Contains("SetObjects", StringComparison.Ordinal)).Select(i => (i.Line, i.Outcome)),
        Is.EqualTo(new[] { (10, MigrationOutcome.NeedsAttention) }), "the call is kept for reference, with its line");
    });
  }

  [Test]
  public void Given_AMetroForm_Then_ItsControlsBecomeStandardOnes() {
    var (result, scene) = Convert("metroframework.json",
      ("Settings.Designer.cs", """
        namespace Tool;
        partial class Settings {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.styles = new MetroFramework.Components.MetroStyleManager(this.components);
            this.name = new MetroFramework.Controls.MetroTextBox();
            this.dark = new MetroFramework.Controls.MetroToggle();
            this.save = new MetroFramework.Controls.MetroButton();
            ((System.ComponentModel.ISupportInitialize)(this.styles)).BeginInit();
            this.SuspendLayout();
            this.styles.Owner = this;
            this.styles.Style = MetroFramework.MetroColorStyle.Green;
            this.name.Location = new System.Drawing.Point(23, 70);
            this.name.Name = "name";
            this.name.PromptText = "Display name";
            this.name.Size = new System.Drawing.Size(200, 23);
            this.name.Style = MetroFramework.MetroColorStyle.Green;
            this.name.UseSelectable = true;
            this.dark.Location = new System.Drawing.Point(23, 110);
            this.dark.Name = "dark";
            this.dark.Size = new System.Drawing.Size(80, 17);
            this.dark.Text = "Off";
            this.dark.UseSelectable = true;
            this.save.FontSize = MetroFramework.MetroButtonSize.Medium;
            this.save.Location = new System.Drawing.Point(23, 150);
            this.save.Name = "save";
            this.save.Size = new System.Drawing.Size(100, 30);
            this.save.Text = "Save";
            this.save.UseSelectable = true;
            this.save.Click += new System.EventHandler(this.OnSave);
            this.ClientSize = new System.Drawing.Size(300, 200);
            this.Controls.Add(this.save);
            this.Controls.Add(this.dark);
            this.Controls.Add(this.name);
            this.Name = "Settings";
            this.Text = "Settings";
            ((System.ComponentModel.ISupportInitialize)(this.styles)).EndInit();
            this.ResumeLayout(false);
          }

          private MetroFramework.Components.MetroStyleManager styles;
          private MetroFramework.Controls.MetroTextBox name;
          private MetroFramework.Controls.MetroToggle dark;
          private MetroFramework.Controls.MetroButton save;
        }
        """),
      ("Settings.cs", """
        using System;
        using MetroFramework.Forms;
        namespace Tool;
        partial class Settings : MetroForm {
          public Settings() { InitializeComponent(); }

          void OnSave(object sender, EventArgs e) => dark.Checked = !dark.Checked;
        }
        """));

    Assert.Multiple(() => {
      Assert.That(((TextBox)scene.Find("name")!).PlaceholderText, Is.EqualTo("Display name"));
      Assert.That(scene.Find("dark"), Is.InstanceOf<ToggleSwitch>());
      Assert.That(((Button)scene.Find("save")!).Text, Is.EqualTo("Save"));
      Assert.That(result.Files["Settings.cs"], Does.Contain(": global::Hawkynt.NativeForms.Form"), result.Files["Settings.cs"]);
      Assert.That(result.Files["Settings.Designer.cs"], Does.Not.Contain("UseSelectable").And.Not.Contain("MetroFramework.Controls"));
    });
  }

  [Test]
  public void Given_AFarsiLibraryTabStrip_Then_ItBecomesATabControlWithClosableTabs() {
    var (result, scene) = Convert("farsilibrary.json",
      ("Editor.Designer.cs", """
        namespace Notes;
        partial class Editor {
          private System.ComponentModel.IContainer components = null;
          private void InitializeComponent() {
            this.files = new FarsiLibrary.Win.FATabStrip();
            ((System.ComponentModel.ISupportInitialize)(this.files)).BeginInit();
            this.SuspendLayout();
            this.files.Dock = System.Windows.Forms.DockStyle.Fill;
            this.files.Name = "files";
            this.files.Text = "faTabStrip1";
            this.files.TabStripItemClosing += new FarsiLibrary.Win.TabStripItemClosingHandler(this.OnClosing);
            this.files.TabStripItemSelectionChanged += new FarsiLibrary.Win.TabStripItemChangedHandler(this.OnChanged);
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Controls.Add(this.files);
            this.Name = "Editor";
            ((System.ComponentModel.ISupportInitialize)(this.files)).EndInit();
            this.ResumeLayout(false);
          }

          private FarsiLibrary.Win.FATabStrip files;
        }
        """),
      ("Editor.cs", """
        using System.Collections.Generic;
        using System.Windows.Forms;
        using FarsiLibrary.Win;
        namespace Notes;
        partial class Editor : Form {
          public Editor() { InitializeComponent(); }

          private void OnClosing(TabStripItemClosingEventArgs e) => e.Cancel = !Save(e.Item);

          private void OnChanged(TabStripItemChangedEventArgs e) => this.Text = e.Item.Title;

          private bool Save(FATabStripItem tab) => tab.Title != "" && files.SelectedItem != tab;

          public void Open(string name) {
            var box = new TextBox();
            var tab = new FATabStripItem(name, box);
            files.AddTab(tab);
            files.SelectedItem = tab;
            files.SelectedItem = box.Parent as FATabStripItem;
          }

          public void CloseAll() {
            var tabs = new List<FATabStripItem>();
            foreach (FATabStripItem tab in files.Items)
              tabs.Add(tab);
            foreach (var tab in tabs) {
              var args = new TabStripItemClosingEventArgs(tab);
              OnClosing(args);
              if (!args.Cancel)
                files.RemoveTab(tab);
            }
          }
        }
        """));

    var code = result.Files["Editor.cs"];
    var designer = result.Files["Editor.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(((TabControl)scene.Find("files")!).ShowCloseButtons, Is.True, designer);
      Assert.That(designer, Does.Contain(".TabClosing += (__sender, __e) => this.OnClosing(__e);").And.Contain(".Selected += (__sender, __e) => this.OnChanged(__e);"));
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.TabPage(name) { Controls = { box } }").And.Contain("files.TabPages.Add(tab);")
        .And.Contain("files.TabPages.Remove(tab);").And.Contain("Save(e.Page)").And.Contain("e.TabPage.Text"), code);
    });
  }
}
