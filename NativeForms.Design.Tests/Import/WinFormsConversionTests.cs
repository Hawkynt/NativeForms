using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class WinFormsConversionTests {
  [Test]
  public void A_converted_file_that_does_not_parse_is_reported_as_a_converter_fault() {
    var report = new MigrationReport();
    var files = new Dictionary<string, string> {
      ["Broken.cs"] = "class Broken { void M(bool ok) { if (ok) } }",
      ["Typo.cs"] = "class Typo { void M() { var x = ; } }",
    };

    ImportDiagnostics.Check(files, WinFormsConverter.Platform.Value, report, CancellationToken.None, unparsedBefore: new HashSet<string> { "Typo.cs" });

    Assert.Multiple(() => {
      Assert.That(report.Items.Where(i => i.File == "Broken.cs").Select(i => i.Detail), Is.Not.Empty.And.All.StartWith("The converter left code that does not parse"));
      Assert.That(report.Items.Where(i => i.File == "Typo.cs").Select(i => i.Detail), Is.Not.Empty.And.All.StartWith("Check after restoring the project."));
    });
  }

  [Test]
  public void Clickable_labels_work_with_the_pinned_toolkit_and_duplicate_imports_are_avoided() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Game.Designer.cs"] = """
        using System.Windows.Forms;
        partial class Game {
          private Label card;
          void InitializeComponent() {
            card = new Label();
            card.Click += Pick;
            card.Click += SelectCard;
            Controls.Add(card);
          }
        }
        """,
      ["Game.cs"] = """
        using System;
        using MetroFramework.Forms;
        using System.Windows.Forms;
        partial class Game : MetroForm {
          void Pick(object sender, EventArgs e) {}
          void SelectCard(object sender, EventArgs e) {}
        }
        """,
    });
    Compile(result.Files);
    var file = result.Files["Game.Designer.cs"];
    Assert.That(file, Does.Contain("MouseUp +=").And.Contain("PerformClick()"));
    Assert.That(file.Split("EnableImportedLabelClicks(card)"), Has.Length.EqualTo(2));
    Assert.That(result.Files["Game.cs"].Split("using Hawkynt.NativeForms;"), Has.Length.EqualTo(2));
  }

  private const string Designer = """
    using System.Windows.Forms;
    namespace Store;
    partial class Home {
      private System.ComponentModel.IContainer components;
      protected override void Dispose(bool disposing) {
        if (disposing && components != null) components.Dispose();
        base.Dispose(disposing);
      }

      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.tabs = new System.Windows.Forms.TabControl();
        this.orders = new System.Windows.Forms.TabPage();
        this.split = new SplitContainer();
        this.grid = new DataGridView();
        this.what = new DataGridViewTextBoxColumn();
        this.done = new DataGridViewCheckBoxColumn();
        this.visit = new DataGridViewLinkColumn();
        this.bar = new ToolStrip();
        this.open = new ToolStripButton();
        this.ticker = new System.Windows.Forms.Timer(components);
        this.table = new TableLayoutPanel();
        this.greeting = new Label();
        ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
        this.SuspendLayout();
        this.tabs.Dock = DockStyle.Fill;
        this.tabs.Controls.Add(this.orders);
        this.orders.Text = "Orders";
        this.orders.Controls.Add(this.split);
        this.split.Dock = DockStyle.Fill;
        this.split.Panel1.Controls.Add(this.table);
        this.split.Panel2.Controls.Add(this.grid);
        this.table.Dock = DockStyle.Fill;
        this.table.ColumnCount = 2;
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 25F));
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        this.table.Controls.Add(this.greeting, 1, 0);
        this.greeting.Text = "Hello";
        this.greeting.Font = new System.Drawing.Font("Arial", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
        this.greeting.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        this.grid.Dock = DockStyle.Fill;
        this.what.HeaderText = "What";
        this.what.Width = 180;
        this.done.HeaderText = "Done";
        this.visit.HeaderText = "Visit";
        this.grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.what, this.done, this.visit });
        this.open.Text = "Open";
        this.open.Click += new System.EventHandler(this.OpenOrder);
        this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.open });
        this.ticker.Interval = 250;
        this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.Fixed3D;
        this.ClientSize = new System.Drawing.Size(640, 480);
        this.Controls.Add(this.tabs);
        this.Controls.Add(this.bar);
        ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.TabControl tabs;
      private TabPage orders;
      private SplitContainer split;
      private DataGridView grid;
      private DataGridViewTextBoxColumn what;
      private DataGridViewCheckBoxColumn done;
      private DataGridViewLinkColumn visit;
      private ToolStrip bar;
      private ToolStripButton open;
      private System.Windows.Forms.Timer ticker;
      private TableLayoutPanel table;
      private Label greeting;
    }
    """;

  private const string Code = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Home : Form {
      public Home() { InitializeComponent(); }
      private void OpenOrder(object sender, EventArgs e) {
        MessageBox.Show("Open?", "Orders", MessageBoxButtons.YesNo);
      }
    }
    """;

  [Test]
  public void Nested_designer_reopens_with_real_pages_cells_columns_and_tool_items() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.Designer.cs"] = Designer,
      ["Home.cs"] = Code,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Home.Designer.cs"];
    Compile(result.Files);
    var doc = DesignDocument.Parse(converted);
    Assert.That(doc.Diagnostics, Is.Empty, converted);
    Assert.That(doc.HasInitializeComponent, Is.True);
    Assert.That(doc.Write(), Is.EqualTo(converted));
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    Assert.Multiple(() => {
      Assert.That(scene.Root.Size, Is.EqualTo(new Size(640, 480)));
      Assert.That(scene.Find("tabs"), Is.TypeOf<TabControl>());
      Assert.That(scene.Find("orders"), Is.TypeOf<TabPage>());
      Assert.That(scene.Find("grid"), Is.TypeOf<DataGridView>());
      Assert.That(scene.Find("greeting"), Is.TypeOf<Label>());
      Assert.That(scene.Find("bar"), Is.TypeOf<ToolStrip>());
      Assert.That(converted, Does.Contain("AutoScaleDimensions").And.Contain("AutoScaleMode.Font").And.Contain("FormBorderStyle.FixedSingle"));
      Assert.That(converted, Does.Contain("components.Add(").And.Not.Contain("override void Dispose("));
      Assert.That(converted, Does.Not.Contain("System.Windows.Forms."));
      Assert.That(result.Report.Items.Any(i => i.Item.Contains("BeginInit", StringComparison.Ordinal)), Is.True);
      Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.Mapped && i.Item.Contains("greeting", StringComparison.Ordinal)), Is.True);
    });
    var split = (SplitContainer)scene.Find("split")!;
    var table = (TableLayoutPanel)scene.Find("table")!;
    var label = (Label)scene.Find("greeting")!;
    var grid = (DataGridView)scene.Find("grid")!;
    Assert.Multiple(() => {
      Assert.That(((TabControl)scene.Find("tabs")!).TabPages.Single().Text, Is.EqualTo("Orders"));
      Assert.That(grid.Parent, Is.SameAs(split.Panel2));
      Assert.That(table.Parent, Is.SameAs(split.Panel1));
      Assert.That(table.GetCellPosition(label), Is.EqualTo(new TableLayoutPanelCellPosition(1, 0)));
      Assert.That(table.ColumnStyles.Count, Is.EqualTo(2));
      Assert.That(label.Left, Is.EqualTo(28), "the first column and the margin a label has in Windows Forms");
      Assert.That(label.TextAlign, Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(label.Font.Style, Is.EqualTo(FontStyle.Bold));
      Assert.That(grid.Columns.Select(c => c.Kind), Is.EqualTo(new[] { DataGridViewColumnKind.Text, DataGridViewColumnKind.Check, DataGridViewColumnKind.Link }));
      Assert.That(grid.Columns.Select(c => c.HeaderText), Is.EqualTo(new[] { "What", "Done", "Visit" }));
      Assert.That(grid.Columns.First().Width, Is.EqualTo(180));
      Assert.That(((ToolStrip)scene.Find("bar")!).Items.Single().Text, Is.EqualTo("Open"));
      Assert.That(doc.FindComponent("open")!.Events.Single().Handler, Is.EqualTo("OpenOrder"));
      Assert.That(DesignRenderer.Render(scene, 1, (w, h, color) => new SoftwareBitmapSurface(w, h, color)).Argb.Distinct().Count(), Is.GreaterThan(2));
    });
  }

  [Test]
  public void Given_ADesignerImageColumn_Then_ItBecomesAnImageColumnWithItsLayoutAndDescription() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Photos.Designer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        partial class Photos {
          private void InitializeComponent() {
            this.grid = new DataGridView();
            this.picture = new DataGridViewImageColumn();
            ((System.ComponentModel.ISupportInitialize)(this.grid)).BeginInit();
            this.SuspendLayout();
            this.picture.HeaderText = "Picture";
            this.picture.ImageLayout = DataGridViewImageCellLayout.Zoom;
            this.picture.Description = "Product photo";
            this.picture.ValuesAreIcons = false;
            this.grid.Columns.AddRange(new DataGridViewColumn[] { this.picture });
            this.Controls.Add(this.grid);
            ((System.ComponentModel.ISupportInitialize)(this.grid)).EndInit();
            this.ResumeLayout(false);
          }
          private DataGridView grid;
          private DataGridViewImageColumn picture;
        }
        """,
      ["Photos.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Photos : Form {
          public Photos() { InitializeComponent(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Photos.Designer.cs"];
    Compile(result.Files);
    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var column = ((DataGridView)scene.Find("grid")!).Columns.Single();

    Assert.Multiple(() => {
      Assert.That(column.Kind, Is.EqualTo(DataGridViewColumnKind.Image));
      Assert.That(column.ImageLayout, Is.EqualTo(DataGridViewImageCellLayout.Zoom));
      Assert.That(column.Description, Is.EqualTo("Product photo"));
      Assert.That(converted, Does.Not.Contain("ValuesAreIcons"), "icons and images are both IImage values");
      Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty);
    });
  }

  [Test]
  public void Given_AFormUsingHelpProvider_Then_TheImportMapsItInsteadOfGuardingIt() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Ask.Designer.cs"] = """
        namespace Store;
        partial class Ask {
          private void InitializeComponent() {
            this.name = new System.Windows.Forms.TextBox();
            this.help = new System.Windows.Forms.HelpProvider();
            this.SuspendLayout();
            this.help.HelpNamespace = "manual.html";
            this.help.SetHelpKeyword(this.name, "names.html");
            this.help.SetHelpNavigator(this.name, System.Windows.Forms.HelpNavigator.Topic);
            this.help.SetHelpString(this.name, "Your name");
            this.help.SetShowHelp(this.name, true);
            this.name.Location = new System.Drawing.Point(12, 12);
            this.name.Name = "name";
            this.Controls.Add(this.name);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TextBox name;
          private System.Windows.Forms.HelpProvider help;
        }
        """,
      ["Ask.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Ask : Form {
          public Ask() { InitializeComponent(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Ask.Designer.cs"];
    Compile(result.Files);
    var doc = DesignDocument.Parse(converted);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(converted, Does.Not.Contain("System.Windows.Forms."));
      Assert.That(converted, Does.Contain("this.help.HelpNamespace = \"manual.html\";"));
      Assert.That(converted, Does.Contain("this.help.SetHelpString(this.name, \"Your name\");"));
      Assert.That(converted, Does.Contain("this.help.SetHelpKeyword(this.name, \"names.html\");"));
      Assert.That(converted, Does.Contain("this.help.SetShowHelp(this.name, true);"));
      Assert.That(converted, Does.Contain("HelpNavigator.Topic);"));
      Assert.That(doc.Diagnostics, Is.Empty, converted);
      Assert.That(doc.FindComponent("help"), Is.Not.Null);
      Assert.That(result.Report.Items.Where(i => i.Item.Contains("help", StringComparison.Ordinal)).Select(i => i.Outcome), Has.None.EqualTo(MigrationOutcome.NeedsAttention));
    });
  }

  [Test]
  public void Given_AFormThatPrints_Then_TheImportMapsThePrintingComponentsAndReportsTheGdiPlusPageDrawing() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Invoice.Designer.cs"] = """
        namespace Store;
        partial class Invoice {
          private void InitializeComponent() {
            this.document = new System.Drawing.Printing.PrintDocument();
            this.printDialog = new System.Windows.Forms.PrintDialog();
            this.pageSetup = new System.Windows.Forms.PageSetupDialog();
            this.previewDialog = new System.Windows.Forms.PrintPreviewDialog();
            this.preview = new System.Windows.Forms.PrintPreviewControl();
            this.SuspendLayout();
            this.document.DocumentName = "Invoice";
            this.document.OriginAtMargins = true;
            this.document.BeginPrint += new System.Drawing.Printing.PrintEventHandler(this.OnBeginPrint);
            this.document.PrintPage += new System.Drawing.Printing.PrintPageEventHandler(this.OnPrintPage);
            this.printDialog.AllowSomePages = true;
            this.printDialog.Document = this.document;
            this.printDialog.UseEXDialog = true;
            this.pageSetup.Document = this.document;
            this.pageSetup.EnableMetric = true;
            this.previewDialog.Document = this.document;
            this.preview.Columns = 2;
            this.preview.Document = this.document;
            this.preview.Location = new System.Drawing.Point(12, 12);
            this.preview.Name = "preview";
            this.preview.Size = new System.Drawing.Size(400, 300);
            this.preview.Zoom = 0.5D;
            this.Controls.Add(this.preview);
            this.ResumeLayout(false);
          }
          private System.Drawing.Printing.PrintDocument document;
          private System.Windows.Forms.PrintDialog printDialog;
          private System.Windows.Forms.PageSetupDialog pageSetup;
          private System.Windows.Forms.PrintPreviewDialog previewDialog;
          private System.Windows.Forms.PrintPreviewControl preview;
        }
        """,
      ["Invoice.cs"] = """
        using System.Drawing;
        using System.Drawing.Printing;
        using System.Windows.Forms;
        namespace Store;
        public partial class Invoice : Form {
          private int _page;
          public Invoice() { InitializeComponent(); }
          private void OnBeginPrint(object sender, PrintEventArgs e) { _page = 0; e.Cancel = document.PrinterSettings.Copies > 99; }
          private void OnPrintPage(object sender, PrintPageEventArgs e) {
            e.Graphics.DrawString("Page " + ++_page, Font, Brushes.Black, e.MarginBounds.Left, e.MarginBounds.Top);
            e.HasMorePages = _page < 2;
          }
          private void Print() {
            if (printDialog.ShowDialog() == DialogResult.OK)
              document.Print();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Invoice.Designer.cs"];
    var code = result.Files["Invoice.cs"];
    Compile(result.Files);
    var doc = DesignDocument.Parse(converted);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("System.Windows.Forms.").And.Not.Contain("System.Drawing.Printing."));
      Assert.That(converted, Does.Contain("Hawkynt.NativeForms.Printing.PrintDocument"));
      Assert.That(converted, Does.Contain("this.document.BeginPrint += this.OnBeginPrint;"));
      Assert.That(converted, Does.Contain("this.document.PrintPage += this.OnPrintPage;").And.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(code, Does.Contain("__graphics.DrawString(\"Page \"").And.Contain("Graphics(e.Graphics)").And.Not.Contain("WINFORMS_ORIGINAL"), "the page is drawn by the converted handler (#1168)");
      Assert.That(converted, Does.Contain("this.printDialog.UseEXDialog = true;").And.Contain("this.preview.Zoom = 0.5D;"));
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.Printing;"));
      Assert.That(code, Does.Contain("OnBeginPrint(object sender, PrintEventArgs e)").And.Contain("document.Print();"));
      Assert.That(doc.Diagnostics, Is.Empty, converted);
      Assert.That(doc.FindComponent("document"), Is.Not.Null);
      var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
      Assert.That(attention.Select(i => i.Item + ": " + i.Detail), Is.Empty);
    });
  }

  // #1168: what a control is to components of .NET that raise their events elsewhere, and a page laid out with GDI+.
  [Test]
  public void Given_a_timer_and_a_page_handler_When_converted_Then_both_compile_whole() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Clock.Designer.cs"] = """
        namespace Store;
        partial class Clock {
          private void InitializeComponent() {
            this.timer = new System.Timers.Timer();
            this.document = new System.Drawing.Printing.PrintDocument();
            ((System.ComponentModel.ISupportInitialize)(this.timer)).BeginInit();
            this.SuspendLayout();
            this.timer.Enabled = true;
            this.timer.SynchronizingObject = this;
            this.timer.Elapsed += new System.Timers.ElapsedEventHandler(this.OnElapsed);
            this.document.PrintPage += new System.Drawing.Printing.PrintPageEventHandler(this.OnPage);
            this.Name = "Clock";
            ((System.ComponentModel.ISupportInitialize)(this.timer)).EndInit();
            this.ResumeLayout(false);
          }
          private System.Timers.Timer timer;
          private System.Drawing.Printing.PrintDocument document;
        }
        """,
      ["Clock.cs"] = """
        using System;
        using System.Drawing;
        using System.Drawing.Printing;
        using System.IO;
        using System.Windows.Forms;
        namespace Store;
        public partial class Clock : Form {
          private readonly FileSystemWatcher _watcher = new FileSystemWatcher();
          public Clock() { InitializeComponent(); _watcher.SynchronizingObject = this; if (Text.Length > 100) _watcher.SynchronizingObject = null; }
          private void OnElapsed(object sender, System.Timers.ElapsedEventArgs e) { Text = e.SignalTime.ToString(); }
          private void OnPage(object sender, PrintPageEventArgs ev) {
            Rectangle place = new Rectangle(ev.MarginBounds.X, ev.MarginBounds.Y, ev.MarginBounds.Width, ev.MarginBounds.Height);
            Font font = new Font("Times New Roman", 16);
            SizeF size = ev.Graphics.MeasureString("Two on a page", font);
            place.Height = (int)size.Height;
            StringFormat format = new StringFormat();
            format.Alignment = StringAlignment.Center;
            ev.Graphics.DrawString("Two on a page", font, Brushes.Black, place, format);
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["Clock.Designer.cs"], Does.Contain("this.timer.SynchronizingObject = new global::Hawkynt.NativeForms.WinForms.SynchronizeInvoke(this);"));
      Assert.That(result.Files["Clock.cs"], Does.Contain("_watcher.SynchronizingObject = new global::Hawkynt.NativeForms.WinForms.SynchronizeInvoke(this);").And.Contain("_watcher.SynchronizingObject = null;"));
      Assert.That(string.Join("\n", result.Files.Values), Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    });
  }

  [Test]
  public void Given_PrintSetupCodeReadingTheirCapabilities_When_Converted_Then_ItCompilesUnguardedAgainstTheToolkit() {
    // #767: trays, resolutions, units and a printer's capabilities carry over.
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Setup.cs"] = """
        using System;
        using System.Drawing;
        using System.Drawing.Printing;
        using System.Windows.Forms;
        namespace Store;
        public class Setup : Form {
          private readonly PrintDocument _document = new PrintDocument();
          public int Choose() {
            var settings = _document.PrinterSettings;
            foreach (PrinterResolution resolution in settings.PrinterResolutions)
              if (resolution.Kind == PrinterResolutionKind.Low)
                _document.DefaultPageSettings.PrinterResolution = resolution;
            PrinterSettings.PaperSourceCollection sources = settings.PaperSources;
            if (sources.Count > 1 && sources[1].Kind == PaperSourceKind.Manual)
              _document.DefaultPageSettings.PaperSource = sources[1];
            foreach (PaperSize size in settings.PaperSizes)
              if (size.Kind == PaperKind.A2)
                _document.DefaultPageSettings.PaperSize = size;
            var copies = Math.Min(settings.MaximumCopies, 3);
            var margin = PrinterUnitConvert.Convert(100, PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter);
            return settings.CanDuplex && settings.SupportsColor ? copies + margin : margin;
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Setup.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("Hawkynt.NativeForms.Printing.PrinterSettings.PaperSourceCollection sources = settings.PaperSources;"));
      Assert.That(code, Does.Contain("PrinterUnitConvert.Convert(100, PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter)"));
      Assert.That(code, Does.Contain("resolution.Kind == PrinterResolutionKind.Low"));
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Given_CodeDescribingAndSortingABoundList_When_Converted_Then_ItCompilesUnguardedAgainstTheToolkit() {
    // #716: item properties, list names, descriptor sorts and related currencies carry over.
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Orders.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public class Orders : Form {
          private readonly BindingSource _source = new BindingSource();
          public string Describe() {
            PropertyDescriptorCollection properties = _source.GetItemProperties(null);
            if (_source.SupportsSorting && properties.Count > 0)
              _source.ApplySort(properties[0], ListSortDirection.Descending);
            var sorted = _source.SortProperty?.Name + " " + _source.SortDirection + " " + _source.SortDescriptions.Count;
            ICurrencyManagerProvider provider = _source;
            CurrencyManager lines = provider.GetRelatedCurrencyManager("Lines");
            _source.ResetAllowNew();
            object list = ListBindingHelper.GetList(_source.DataSource, _source.DataMember);
            Type item = ListBindingHelper.GetListItemType(list);
            return sorted + ListBindingHelper.GetListName(list, null) + item?.Name + lines.GetItemProperties().Count
              + ListBindingHelper.GetListItemProperties(list).Count + _source.GetListName(null);
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Orders.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("_source.ApplySort(properties[0], ListSortDirection.Descending)"));
      Assert.That(code, Does.Contain("ListBindingHelper.GetListItemType(list)"));
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Given_CodeExtendingAndWatchingTheBindingPlumbing_When_Converted_Then_ItCompilesUnguardedAgainstTheToolkit() {
    // #716: the context's and the bindings' collection members, the currencies' events and hooks, the navigator's initialization.
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Plumbing.cs"] = """
        using System;
        using System.Collections;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public class TrackingContext : BindingContext {
          public int Changes;
          protected override void AddCore(object dataSource, BindingManagerBase listManager) => base.AddCore(dataSource, listManager);
          protected override void OnCollectionChanged(CollectionChangeEventArgs ccevent) { ++Changes; base.OnCollectionChanged(ccevent); }
          public void Forget(object dataSource) { Remove(dataSource); Clear(); }
        }
        public class Customer {
          public string Name { get; set; } = "";
        }
        public class Plumbing : Form {
          private readonly BindingSource _source = new BindingSource();
          private readonly Customer _customer = new Customer();
          private readonly BindingNavigator _navigator = new BindingNavigator(true);
          private readonly TextBox _name = new TextBox();
          public void Wire() {
            _navigator.BeginInit();
            _navigator.BindingSource = _source;
            _navigator.EndInit();
            var currency = (CurrencyManager)BindingContext[_source];
            currency.ItemChanged += new ItemChangedEventHandler(OnItemChanged);
            currency.ListChanged += (s, e) => Text = e.ListChangedType.ToString();
            currency.MetaDataChanged += (s, e) => Text = "shape";
            currency.Bindings.CollectionChanged += (s, e) => Text = e.Action.ToString();
            var binding = _name.DataBindings.Add("Text", _customer, "Name");
            BindingContext.UpdateBinding(new TrackingContext(), binding);
            var bindings = new ControlBindingsCollection(_name);
            var manager = new PropertyManager();
            Text = bindings.Count + manager.Count.ToString();
          }
          private void OnItemChanged(object sender, ItemChangedEventArgs e) => Text = e.Index.ToString();
        }
        public class CountingNavigator : BindingNavigator {
          public int Refreshes;
          protected override void OnRefreshItems() { ++Refreshes; base.OnRefreshItems(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Plumbing.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("BindingContext.UpdateBinding(new TrackingContext(), binding)"));
      Assert.That(code, Does.Contain("protected override void OnRefreshItems()"));
      Assert.That(code, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
  }

  [Test]
  public void Given_MembersTheToolkitAlreadyHad_When_AFormUsesThem_Then_TheyCarryOverInsteadOfMovingOut() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Entry.Designer.cs"] = """
        namespace Store;
        partial class Entry {
          private void InitializeComponent() {
            this.phone = new System.Windows.Forms.MaskedTextBox();
            this.grid = new System.Windows.Forms.DataGridView();
            this.SuspendLayout();
            this.phone.Mask = "(999) 000-0000";
            this.phone.TextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.phone.HelpRequested += new System.Windows.Forms.HelpEventHandler(this.PhoneHelp);
            this.grid.AutoSizeRowsMode = System.Windows.Forms.DataGridViewAutoSizeRowsMode.DisplayedCells;
            this.Controls.Add(this.phone);
            this.Controls.Add(this.grid);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.MaskedTextBox phone;
          private System.Windows.Forms.DataGridView grid;
        }
        """,
      ["Entry.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Entry : Form {
          public Entry() { InitializeComponent(); }
          private void PhoneHelp(object sender, HelpEventArgs e) { e.Handled = true; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Entry.Designer.cs"];
    Compile(result.Files);
    var doc = DesignDocument.Parse(converted);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Files["Entry.cs"], Does.Not.Contain(WinFormsFallbacks.UnsupportedMethod));
      Assert.That(converted, Does.Contain("ContentAlignment.MiddleRight;"));
      Assert.That(converted, Does.Contain("DataGridViewAutoSizeRowsMode.AllCells;"));
      Assert.That(converted, Does.Contain("this.phone.HelpRequested += this.PhoneHelp;"));
      Assert.That(doc.Diagnostics, Is.Empty, converted);
      Assert.That(result.Report.Items.Where(i => i.File.StartsWith("Entry", StringComparison.Ordinal)).Select(i => i.Outcome),
        Has.None.EqualTo(MigrationOutcome.NeedsAttention).And.None.EqualTo(MigrationOutcome.Fallback));
    });
  }

  [Test]
  public void Given_the_obsolete_Closing_and_Closed_events_Then_the_import_subscribes_FormClosing_and_FormClosed() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.Designer.cs"] = """
        namespace Notes;
        partial class Editor {
          private void InitializeComponent() {
            this.SuspendLayout();
            this.Closing += new System.ComponentModel.CancelEventHandler(this.AskToSave);
            this.Closed += new System.EventHandler(this.Forget);
            this.ResumeLayout(false);
          }
        }
        """,
      ["Editor.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Notes;
        public partial class Editor : Form {
          public Editor() {
            InitializeComponent();
            Closing += Log;
          }
          private bool dirty;
          private void AskToSave(object sender, CancelEventArgs e) { e.Cancel = dirty; }
          private void Log(object sender, CancelEventArgs e) { }
          private void Forget(object sender, EventArgs e) { }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Editor.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain("this.FormClosing += this.AskToSave;"));
      Assert.That(converted, Does.Contain("this.FormClosed += this.Forget;"));
      Assert.That(result.Files["Editor.cs"], Does.Contain("FormClosing += Log;"));
      Assert.That(result.Report.Items.Where(i => i.File.StartsWith("Editor", StringComparison.Ordinal)).Select(i => i.Outcome),
        Has.None.EqualTo(MigrationOutcome.NeedsAttention).And.None.EqualTo(MigrationOutcome.Fallback));
    });
  }

  [Test]
  public void Given_a_form_using_validation_Then_the_import_carries_it_over_in_the_designer_and_the_code_behind() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Order.Designer.cs"] = """
        namespace Store;
        partial class Order {
          private void InitializeComponent() {
            this.amount = new System.Windows.Forms.TextBox();
            this.cancel = new System.Windows.Forms.Button();
            this.SuspendLayout();
            this.amount.Validating += new System.ComponentModel.CancelEventHandler(this.AmountValidating);
            this.amount.Validated += new System.EventHandler(this.AmountValidated);
            this.amount.CausesValidationChanged += new System.EventHandler(this.AmountValidated);
            this.cancel.CausesValidation = false;
            this.AutoValidate = System.Windows.Forms.AutoValidate.EnableAllowFocusChange;
            this.AutoValidateChanged += new System.EventHandler(this.AmountValidated);
            this.Controls.Add(this.amount);
            this.Controls.Add(this.cancel);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TextBox amount;
          private System.Windows.Forms.Button cancel;
        }
        """,
      ["Order.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public partial class Order : Form {
          public Order() { InitializeComponent(); }
          private void AmountValidating(object sender, CancelEventArgs e) { e.Cancel = amount.Text.Length == 0; }
          private void AmountValidated(object sender, EventArgs e) { }
          private bool Save() => this.ValidateChildren(ValidationConstraints.Enabled | ValidationConstraints.Visible) && this.Validate();
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Order.Designer.cs"];
    Compile(result.Files);
    var doc = DesignDocument.Parse(converted);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.Files["Order.cs"], Does.Not.Contain(WinFormsFallbacks.UnsupportedMethod));
      Assert.That(converted, Does.Contain("this.amount.Validating += this.AmountValidating;"));
      Assert.That(converted, Does.Contain("this.cancel.CausesValidation = false;"));
      Assert.That(converted, Does.Contain("AutoValidate.EnableAllowFocusChange;"));
      Assert.That(doc.Diagnostics, Is.Empty, converted);
      Assert.That(result.Report.Items.Where(i => i.File.StartsWith("Order", StringComparison.Ordinal)).Select(i => i.Outcome),
        Has.None.EqualTo(MigrationOutcome.NeedsAttention).And.None.EqualTo(MigrationOutcome.Fallback));
    });
  }

  [Test]
  public void Code_behind_uses_symbols_preserves_unrelated_names_and_keeps_unavailable_calls() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Home.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        using Forms = System.Windows.Forms;
        namespace Store;
        class Person : INotifyPropertyChanged {
          public string Name { get; set; }
          public event PropertyChangedEventHandler PropertyChanged;
        }
        class Button { public string Caption => "Button"; }
        partial class Home : Forms.Form {
          private Person person = new Person();
          public Home() {
            InitializeComponent();
            edit.DataBindings.Add("Text", person, "Name");
            var myButton = new Button();
            edit.Text = myButton.Caption;
            this.BeginInvoke(new MethodInvoker(() => edit.Text = "OK"));
            this.Refresh();
            MessageBox.Show(edit.Text, "Name", MessageBoxButtons.YesNo);
          }
        }
        """,
      ["Home.Designer.cs"] = """
        namespace Store;
        partial class Home {
          private System.Windows.Forms.TextBox edit;
          private void InitializeComponent() {
            edit = new System.Windows.Forms.TextBox();
            edit.Left = 10;
            edit.Site = null;
            Controls.Add(edit);
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Home.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("edit.Bind(").And.Contain("m => m.Name").And.Contain("c.Text = v"));
      Assert.That(code, Does.Contain("new Button()").And.Contain("myButton.Caption"));
      Assert.That(code, Does.Contain("MessageBox.Show(edit.Text, \"Name\", MessageBoxButtons.YesNo);"));
      Assert.That(code, Does.Contain("BeginInvoke(").And.Not.Contain("new MethodInvoker("));
      Assert.That(result.Files.Values.Any(t => t.Contains("edit.Site", StringComparison.Ordinal)), Is.True);
      Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Original?.Contains("edit.Site") == true), Is.True);
    });
    Compile(result.Files);
  }

  [Test]
  public void Common_dialog_options_and_events_import_as_the_toolkit_dialogs_own() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.Designer.cs"] = """
        namespace Notes;
        partial class Editor {
          private System.ComponentModel.IContainer components;
          private void InitializeComponent() {
            this.save = new System.Windows.Forms.SaveFileDialog();
            this.open = new System.Windows.Forms.OpenFileDialog();
            this.folder = new System.Windows.Forms.FolderBrowserDialog();
            this.colors = new System.Windows.Forms.ColorDialog();
            this.fonts = new System.Windows.Forms.FontDialog();
            this.SuspendLayout();
            this.save.DefaultExt = "txt";
            this.save.AddExtension = false;
            this.save.OverwritePrompt = false;
            this.save.CreatePrompt = true;
            this.save.CheckWriteAccess = false;
            this.save.ExpandedMode = false;
            this.save.RestoreDirectory = true;
            this.save.SupportMultiDottedExtensions = true;
            this.save.FileOk += new System.ComponentModel.CancelEventHandler(this.OnSaveOk);
            this.save.HelpRequest += new System.EventHandler(this.OnHelp);
            this.open.ShowReadOnly = true;
            this.open.ReadOnlyChecked = true;
            this.open.SelectReadOnly = false;
            this.open.ShowPreview = true;
            this.open.ShowHiddenFiles = true;
            this.open.DereferenceLinks = false;
            this.open.ValidateNames = false;
            this.open.ShowHelp = true;
            this.open.Tag = "open";
            this.folder.Multiselect = true;
            this.folder.RootFolder = System.Environment.SpecialFolder.MyDocuments;
            this.folder.InitialDirectory = "C:\\Data";
            this.folder.ShowNewFolderButton = false;
            this.folder.UseDescriptionForTitle = true;
            this.folder.ShowPinnedPlaces = false;
            this.folder.OkRequiresInteraction = true;
            this.colors.AllowFullOpen = false;
            this.colors.FullOpen = true;
            this.colors.AnyColor = true;
            this.colors.SolidColorOnly = true;
            this.fonts.ShowColor = true;
            this.fonts.Color = System.Drawing.Color.Red;
            this.fonts.ShowApply = true;
            this.fonts.FixedPitchOnly = true;
            this.fonts.MinSize = 8;
            this.fonts.MaxSize = 24;
            this.fonts.AllowVerticalFonts = false;
            this.fonts.Apply += new System.EventHandler(this.OnApply);
            this.ClientSize = new System.Drawing.Size(300, 100);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.SaveFileDialog save;
          private System.Windows.Forms.OpenFileDialog open;
          private System.Windows.Forms.FolderBrowserDialog folder;
          private System.Windows.Forms.ColorDialog colors;
          private System.Windows.Forms.FontDialog fonts;
        }
        """,
      ["Editor.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Notes;
        public partial class Editor : Form {
          public Editor() { InitializeComponent(); }
          private void OnSaveOk(object sender, CancelEventArgs e) { e.Cancel = save.FileName.Length == 0; }
          private void OnHelp(object sender, EventArgs e) { }
          private void OnApply(object sender, EventArgs e) { Text = fonts.Font.Name; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Editor.Designer.cs"];
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("new global::Hawkynt.NativeForms.SaveFileDialog()"));
      foreach (var line in new[] {
          "this.save.OverwritePrompt = false;", "this.save.CreatePrompt = true;", "this.save.ExpandedMode = false;",
          "this.open.SelectReadOnly = false;", "this.open.ShowPreview = true;", "this.open.Tag = \"open\";",
          "this.folder.Multiselect = true;", "System.Environment.SpecialFolder.MyDocuments", "this.colors.FullOpen = true;",
          "this.fonts.FixedPitchOnly = true;", "this.fonts.MaxSize = 24;", "this.fonts.Apply +=", "this.save.FileOk +=", "this.save.HelpRequest +="})
        Assert.That(designer, Does.Contain(line));
      Assert.That(designer, Does.Not.Contain("System.Windows.Forms."));
      Assert.That(designer, Does.Not.Contain("#if WINFORMS_ORIGINAL"));
    });
  }

  [Test]
  public void Given_a_tool_tip_using_the_WinForms_options_Then_the_import_carries_them_over_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Entry.Designer.cs"] = """
        namespace Store;
        partial class Entry {
          private System.ComponentModel.IContainer components;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.name = new System.Windows.Forms.TextBox();
            this.tips = new System.Windows.Forms.ToolTip(this.components);
            this.SuspendLayout();
            this.name.Name = "name";
            this.tips.Active = false;
            this.tips.AutomaticDelay = 300;
            this.tips.BackColor = System.Drawing.Color.LightYellow;
            this.tips.ForeColor = System.Drawing.Color.Navy;
            this.tips.IsBalloon = true;
            this.tips.ReshowDelay = 40;
            this.tips.ShowAlways = true;
            this.tips.StripAmpersands = true;
            this.tips.Tag = "help";
            this.tips.ToolTipIcon = System.Windows.Forms.ToolTipIcon.Warning;
            this.tips.ToolTipTitle = "Careful";
            this.tips.UseAnimation = false;
            this.tips.SetToolTip(this.name, "Your &name");
            this.Controls.Add(this.name);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TextBox name;
          private System.Windows.Forms.ToolTip tips;
        }
        """,
      ["Entry.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Entry : Form {
          public Entry() { InitializeComponent(); }
          public void Quiet(bool on) { if (tips.Active == on) tips.Active = !on; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Entry.Designer.cs"];
    var code = result.Files["Entry.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(code.Split("#if WINFORMS_ORIGINAL").Skip(1).Select(k => k.Split("#endif")[0].Trim()), Is.EqualTo(new[] { "this.tips.ShowAlways = true;" }),
        "only the dropped ShowAlways is kept for reference");
      Assert.That(designer, Does.Contain("this.tips.Enabled = false;"));
      Assert.That(designer, Does.Contain("ToolTipIcon = global::Hawkynt.NativeForms.ToolTipIcon.Warning"));
      Assert.That(designer, Does.Not.Contain("ShowAlways"));
      Assert.That(code, Does.Contain("tips.Enabled == on").And.Contain("tips.Enabled = !on"));
      Assert.That(result.Report.Items.Any(i => i.Item.Contains("ShowAlways", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    });

    var doc = DesignDocument.Parse(designer);
    var properties = doc.FindComponent("tips")!.Properties.Select(p => p.Name).ToList();
    Assert.Multiple(() => {
      Assert.That(doc.HasErrors, Is.False, designer);
      Assert.That(properties, Is.SupersetOf(new[] { "Enabled", "AutomaticDelay", "BackColor", "ForeColor", "IsBalloon", "ReshowDelay", "StripAmpersands", "ToolTipIcon", "ToolTipTitle", "UseAnimation" }));
    });
  }

  [Test]
  public void Given_a_notify_icon_with_balloons_menu_and_mouse_events_Then_the_import_carries_them_over() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Tray.Designer.cs"] = """
        namespace Store;
        partial class Tray {
          private System.ComponentModel.IContainer components;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.menu = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.icon = new System.Windows.Forms.NotifyIcon(this.components);
            this.SuspendLayout();
            this.icon.BalloonTipIcon = System.Windows.Forms.ToolTipIcon.Warning;
            this.icon.BalloonTipText = "Disk almost full";
            this.icon.BalloonTipTitle = "Storage";
            this.icon.ContextMenuStrip = this.menu;
            this.icon.Tag = "tray";
            this.icon.Text = "Store";
            this.icon.Visible = true;
            this.icon.BalloonTipClicked += new System.EventHandler(this.OpenStorage);
            this.icon.BalloonTipClosed += new System.EventHandler(this.Forget);
            this.icon.BalloonTipShown += new System.EventHandler(this.Forget);
            this.icon.MouseDown += new System.Windows.Forms.MouseEventHandler(this.Pressed);
            this.icon.MouseMove += new System.Windows.Forms.MouseEventHandler(this.Pressed);
            this.icon.MouseUp += new System.Windows.Forms.MouseEventHandler(this.Pressed);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ContextMenuStrip menu;
          private System.Windows.Forms.NotifyIcon icon;
        }
        """,
      ["Tray.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Tray : Form {
          public Tray() { InitializeComponent(); }
          private void OpenStorage(object sender, EventArgs e) { icon.ShowBalloonTip(1000, "Opened", "Storage settings", ToolTipIcon.Info); }
          private void Forget(object sender, EventArgs e) { }
          private void Pressed(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) icon.ShowBalloonTip(3000); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Tray.Designer.cs"];
    var code = result.Files["Tray.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(designer + code, Does.Not.Contain("WINFORMS_ORIGINAL"), designer + code);
      Assert.That(designer, Does.Contain("BalloonTipIcon = global::Hawkynt.NativeForms.ToolTipIcon.Warning"));
      Assert.That(designer, Does.Contain("this.icon.ContextMenuStrip = this.menu;"));
      Assert.That(designer, Does.Contain("this.icon.MouseUp += this.Pressed;").Or.Contain("this.icon.MouseUp += new"));
      Assert.That(code, Does.Contain("icon.ShowBalloonTip(1000, \"Opened\", \"Storage settings\", global::Hawkynt.NativeForms.ToolTipIcon.Info)"));
    });

    var doc = DesignDocument.Parse(designer);
    var tray = doc.FindComponent("icon")!;
    Assert.Multiple(() => {
      Assert.That(doc.HasErrors, Is.False, designer);
      Assert.That(tray.Properties.Select(p => p.Name), Is.SupersetOf(new[] { "BalloonTipIcon", "BalloonTipText", "BalloonTipTitle", "ContextMenuStrip", "Text", "Visible" }));
      Assert.That(tray.Events.Select(e => e.Name), Is.SupersetOf(new[] { "BalloonTipClicked", "BalloonTipClosed", "BalloonTipShown", "MouseDown", "MouseMove", "MouseUp" }));
    });
  }

  [Test]
  public void ErrorProvider_imports_as_the_toolkit_component_instead_of_being_guarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Entry.Designer.cs"] = """
        namespace Store;
        partial class Entry {
          private System.ComponentModel.IContainer components;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.name = new System.Windows.Forms.TextBox();
            this.errors = new System.Windows.Forms.ErrorProvider(this.components);
            ((System.ComponentModel.ISupportInitialize)(this.errors)).BeginInit();
            this.SuspendLayout();
            this.name.Location = new System.Drawing.Point(12, 12);
            this.name.Name = "name";
            this.name.Size = new System.Drawing.Size(200, 23);
            this.name.TextChanged += new System.EventHandler(this.OnNameChanged);
            this.errors.SetIconAlignment(this.name, System.Windows.Forms.ErrorIconAlignment.MiddleLeft);
            this.errors.SetIconPadding(this.name, 4);
            this.errors.SetError(this.name, "Required");
            this.errors.BlinkStyle = System.Windows.Forms.ErrorBlinkStyle.NeverBlink;
            this.errors.BlinkRate = 500;
            this.errors.RightToLeft = true;
            this.errors.ContainerControl = this;
            this.ClientSize = new System.Drawing.Size(300, 100);
            this.Controls.Add(this.name);
            ((System.ComponentModel.ISupportInitialize)(this.errors)).EndInit();
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TextBox name;
          private System.Windows.Forms.ErrorProvider errors;
        }
        """,
      ["Entry.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Entry : Form {
          public Entry() { InitializeComponent(); }
          private void OnNameChanged(object sender, EventArgs e) {
            errors.SetError(name, name.Text.Length == 0 ? "Required" : "");
            errors.SetIconAlignment(name, ErrorIconAlignment.BottomRight);
            if (errors.GetError(name).Length > 0)
              errors.Clear();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Entry.Designer.cs"];
    var code = result.Files["Entry.cs"];
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("new global::Hawkynt.NativeForms.ErrorProvider()").And.Contain("components.Add(this.errors)"));
      Assert.That(designer, Does.Contain("this.errors.SetError(this.name, \"Required\");"));
      Assert.That(designer, Does.Contain("SetIconAlignment(this.name, global::Hawkynt.NativeForms.ErrorIconAlignment.MiddleLeft)"));
      Assert.That(designer, Does.Contain("this.errors.SetIconPadding(this.name, 4);"));
      Assert.That(designer, Does.Contain("BlinkStyle = global::Hawkynt.NativeForms.ErrorBlinkStyle.NeverBlink").And.Contain("BlinkRate = 500"));
      Assert.That(designer, Does.Not.Contain("System.Windows.Forms."));
      Assert.That(code, Does.Contain("errors.SetError(name,").And.Contain("ErrorIconAlignment.BottomRight").And.Contain("errors.Clear()"));
      Assert.That(code, Does.Not.Contain("if WINFORMS_ORIGINAL\n            errors.SetError"), "the validation code stays live");
      Assert.That(designer + code, Does.Not.Contain("#if WINFORMS_ORIGINAL\n    this.errors.SetError"));
      Assert.That(designer, Does.Contain("this.errors.ContainerControl = this;"), "ContainerControl finds the currency of a DataSource (#769)");
    });

    var doc = DesignDocument.Parse(designer);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    Assert.Multiple(() => {
      Assert.That(doc.HasErrors, Is.False, designer);
      Assert.That(scene.Tray.Select(c => c.Name), Does.Contain("errors"), "the designer tray shows it");
      Assert.That(ToolkitCatalog.Catalog.Find(doc.FindComponent("errors")!.TypeName), Is.Not.Null);
      Assert.That(doc.FindComponent("errors")!.Properties.Select(p => p.Name), Does.Contain("BlinkRate").And.Contain("BlinkStyle").And.Contain("RightToLeft"));
    });
  }

  [Test]
  public void Application_startup_registers_all_backends_once_and_leaves_strings_and_comments_alone() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        using System.Windows.Forms;
        class Program {
          static void Main() {
            // System.Windows.Forms.Application.Run
            Application.EnableVisualStyles();
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.SetCompatibleTextRenderingDefault(false);
            ApplicationConfiguration.Initialize();
            Application.Run(new Form { Text = "System.Windows.Forms.Button" });
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Program.cs"];
    Assert.Multiple(() => {
      Assert.That(code.Split("BackendRegistry.Register").Length - 1, Is.EqualTo(3), code);
      Assert.That(code, Does.Contain("Application.Run(").And.Contain("Win32Backend()").And.Contain("CocoaBackend()").And.Contain("GtkBackend()"));
      Assert.That(code, Does.Contain("// System.Windows.Forms.Application.Run").And.Contain("\"System.Windows.Forms.Button\""));
      Assert.That(code, Does.Not.Contain("SetHighDpiMode(").And.Not.Contain("EnableVisualStyles(").And.Not.Contain("ApplicationConfiguration.Initialize("));
    });
  }

  [Test]
  public void Given_the_item_collection_Add_overloads_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["TrayMenu.cs"] = """
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        class TrayMenu {
          readonly ContextMenuStrip _menu = new ContextMenuStrip();
          readonly ToolStrip _bar = new ToolStrip();

          TrayMenu(Image icon) {
            _menu.Items.Add("Open", icon, OnOpen);
            _menu.Items.Add("-");
            ToolStripItem exit = _menu.Items.Add("Exit", null, (s, e) => Application.Exit());
            exit.Name = "exit";
            int index = _bar.Items.Add(new ToolStripButton("Save"));
            _bar.Items.Add(icon);
            _bar.Items.Add("Print", icon);
            var copy = new ContextMenuStrip();
            copy.Items.AddRange(_menu.Items);
            Console.WriteLine(index + copy.Items.Count);
          }

          void OnOpen(object sender, EventArgs e) { }
        }

        class PlainStrip : ToolStrip {
          protected override ToolStripItem CreateDefaultItem(string text, Image image, EventHandler onClick)
            => new ToolStripLabel(text);
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["TrayMenu.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("System.Windows.Forms"), code);
      Assert.That(code, Does.Contain("_menu.Items.Add(\"Open\", icon, OnOpen);").And.Contain("copy.Items.AddRange(_menu.Items);"), code);
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
    Compile(result.Files);
  }

  [Test]
  public void Given_owners_given_as_IWin32Window_Then_the_dialog_calls_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["SettingsForm.cs"] = """
        using System;
        using System.Windows.Forms;
        class SettingsForm : Form {
          readonly TextBox _path = new TextBox();
          readonly Button _browse = new Button();

          void Browse() {
            using var dialog = new OpenFileDialog { Filter = "Programs (*.exe)|*.exe" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
              _path.Text = dialog.FileName;
            using var folders = new FolderBrowserDialog();
            folders.ShowDialog(_browse);
            MessageBox.Show(_browse, "Saved", "Settings", MessageBoxButtons.OK, MessageBoxIcon.Information);
            new Form().ShowDialog(_browse);
            new Form().Show(Owner(this));
          }

          static IWin32Window Owner(IWin32Window window) => window;
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["SettingsForm.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("System.Windows.Forms"), code);
      Assert.That(code, Does.Contain("dialog.ShowDialog(this)").And.Contain("MessageBox.Show(_browse,"), code);
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
    Compile(result.Files);
  }

  [Test]
  public void Given_SystemIcons_in_code_behind_Then_they_become_the_platform_icons_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["TrayIcons.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class TrayIcons {
          readonly NotifyIcon _tray = new NotifyIcon();

          Icon Fallback() => SystemIcons.Application;

          void Show(bool failed) {
            _tray.Icon = failed ? SystemIcons.Error : SystemIcons.Information;
            var all = new[] { SystemIcons.Asterisk, SystemIcons.Exclamation, SystemIcons.Hand, SystemIcons.Question, SystemIcons.Shield, SystemIcons.Warning, SystemIcons.WinLogo };
            _tray.Text = all.Length.ToString();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["TrayIcons.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("System.Windows.Forms").And.Not.Contain("System.Drawing.SystemIcons"), code);
      Assert.That(code, Does.Contain("SystemIcons.Application"), code);
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
    Compile(result.Files);
  }

  [Test]
  public void Given_Icon_ExtractAssociatedIcon_Then_it_becomes_the_file_icon_of_the_platform_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["PlayerIcon.cs"] = """
        using System.Drawing;
        using System.IO;
        class PlayerIcon {
          static Icon Load(string exe) {
            try {
              if (File.Exists(exe)) {
                var icon = Icon.ExtractAssociatedIcon(exe);
                if (icon is not null)
                  return icon;
              }
            } catch {
              // fall back to the system icon
            }
            return SystemIcons.Application;
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["PlayerIcon.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("ExtractAssociatedIcon(exe)").And.Not.Contain("System.Drawing.Icon"), code);
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
    Compile(result.Files);
  }

  [Test]
  public void Application_thread_exception_handling_converts_onto_the_toolkit_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Program.cs"] = """
        using System;
        using System.Threading;
        using System.Windows.Forms;
        class Program {
          static void Main() {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
          }

          static void OnThreadException(object sender, ThreadExceptionEventArgs e) {
            var dialog = new ThreadExceptionDialog(e.Exception);
            if (dialog.ShowDialog() == DialogResult.Abort)
              Application.Exit();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Program.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("System.Windows.Forms"), code);
      Assert.That(code, Does.Contain("UnhandledExceptionMode.CatchException").And.Contain("Application.ThreadException += OnThreadException;"));
      Assert.That(code, Does.Contain("new global::Hawkynt.NativeForms.ThreadExceptionDialog(e.Exception)").Or.Contain("new ThreadExceptionDialog(e.Exception)"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty);
    });
    Compile(result.Files);
  }

  [Test]
  public void A_tray_application_context_converts_onto_the_toolkit_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["TrayContext.cs"] = """
        using System;
        using System.Windows.Forms;
        class TrayContext : ApplicationContext {
          private readonly NotifyIcon _icon = new NotifyIcon { Text = "tray", Visible = true };

          public TrayContext() {
            var menu = new ContextMenuStrip();
            var exit = new ToolStripMenuItem("Exit");
            exit.Click += (s, e) => this.ExitThread();
            menu.Items.Add(exit);
            _icon.ContextMenuStrip = menu;
            this.ThreadExit += (s, e) => _icon.Visible = false;
            Application.ThreadExit += (s, e) => _icon.Dispose();
            this.Tag = 1;
          }

          protected override void ExitThreadCore() {
            _icon.Visible = false;
            base.ExitThreadCore();
          }

          protected override void OnMainFormClosed(object sender, EventArgs e) {
            if (Application.OpenForms.Count > 0)
              this.MainForm = Application.OpenForms[0];
            else
              base.OnMainFormClosed(sender, e);
          }

          internal static void Quit() => Application.ExitThread();
        }
        """,
      ["Program.cs"] = """
        using System;
        using System.Windows.Forms;
        class Program {
          [STAThread]
          static void Main() => Application.Run(new TrayContext());
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var context = result.Files["TrayContext.cs"];
    Assert.Multiple(() => {
      Assert.That(context + result.Files["Program.cs"], Does.Not.Contain("System.Windows.Forms"), context);
      Assert.That(result.Files["Program.cs"], Does.Contain("Application.Run(new TrayContext())"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty,
        () => string.Join("\n", result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item + ": " + i.Detail)));
    });
    Compile(new Dictionary<string, string> { ["TrayContext.cs"] = context });
  }

  [Test]
  public async Task Project_conversion_preserves_BOM_line_endings_user_controls_and_source_files() {
    var temp = Directory.CreateTempSubdirectory("nf-control-import-");
    try {
      var root = temp.CreateSubdirectory("App").FullName;
      var project = Path.Combine(root, "App.csproj");
      File.WriteAllText(project, """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><UseWindowsForms>true</UseWindowsForms></PropertyGroup></Project>""");
      var source = "using System.Windows.Forms;\r\npartial class Entry : UserControl { public Entry() { InitializeComponent(); } }\r\n";
      File.WriteAllText(Path.Combine(root, "Entry.cs"), source, new System.Text.UTF8Encoding(true));
      File.WriteAllText(Path.Combine(root, "Entry.Designer.cs"), "partial class Entry { void InitializeComponent() { this.Size = new System.Drawing.Size(80, 90); } }");
      var migrated = await ProjectImporter.ImportAsync(project);
      var form = migrated.Forms.Single();
      var code = Path.Combine(Path.GetDirectoryName(form)!, "Entry.cs");
      Assert.Multiple(() => {
        Assert.That(File.ReadAllText(code), Does.Contain("UserControl").And.Contain("\r\n").And.Not.Contain("System.Windows.Forms"));
        Assert.That(File.ReadAllBytes(code).Take(3), Is.EqualTo(new byte[] { 0xef, 0xbb, 0xbf }));
        Assert.That(File.ReadAllText(Path.Combine(root, "Entry.cs")), Is.EqualTo(source));
        Assert.That(DesignDocument.Parse(File.ReadAllText(form), rootType: "UserControl").RootComponent.Properties.Single().Name, Is.EqualTo("Size"));
      });
    } finally {
      temp.Delete(true);
    }
  }

  [Test]
  public void Given_a_form_with_a_tool_strip_combo_and_text_box_Then_the_import_maps_them_instead_of_guarding_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Finder.Designer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        partial class Finder {
          private void InitializeComponent() {
            this.bar = new System.Windows.Forms.ToolStrip();
            this.stage = new System.Windows.Forms.ToolStripComboBox();
            this.query = new System.Windows.Forms.ToolStripTextBox();
            this.SuspendLayout();
            this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.stage, this.query });
            this.stage.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.stage.Items.AddRange(new object[] { "Draft", "Review", "Final" });
            this.stage.MaxDropDownItems = 5;
            this.stage.Name = "stage";
            this.stage.SelectedIndexChanged += new System.EventHandler(this.StageChanged);
            this.query.MaxLength = 40;
            this.query.Name = "query";
            this.query.ReadOnly = true;
            this.query.Text = "needle";
            this.query.TextBoxTextAlign = System.Windows.Forms.HorizontalAlignment.Right;
            this.query.TextChanged += new System.EventHandler(this.QueryChanged);
            this.query.KeyDown += new System.Windows.Forms.KeyEventHandler(this.QueryKey);
            this.ClientSize = new System.Drawing.Size(400, 200);
            this.Controls.Add(this.bar);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ToolStrip bar;
          private System.Windows.Forms.ToolStripComboBox stage;
          private System.Windows.Forms.ToolStripTextBox query;
        }
        """,
      ["Finder.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Finder : Form {
          public Finder() { InitializeComponent(); }
          private void StageChanged(object sender, EventArgs e) {}
          private void QueryChanged(object sender, EventArgs e) {}
          private void QueryKey(object sender, KeyEventArgs e) {}
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Finder.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      // Nothing stays behind: the toolkit's items carry a Name too (#460).
      Assert.That(result.Files["Finder.cs"].Split('\n').Where(l => l.Contains("this.stage") || l.Contains("this.query")), Is.Empty, result.Files["Finder.cs"]);
      Assert.That(converted, Does.Contain("this.stage.Name = \"stage\";").And.Contain("this.query.Name = \"query\";"));
      Assert.That(converted, Does.Contain("new global::Hawkynt.NativeForms.ToolStripComboBox()").And.Contain("new global::Hawkynt.NativeForms.ToolStripTextBox()"));
      Assert.That(converted, Does.Contain("ContentAlignment.MiddleRight"));
      Assert.That(converted, Does.Contain("stage.SelectedIndexChanged +=").And.Contain("query.TextChanged +=").And.Contain("query.KeyDown +="));
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var items = ((ToolStrip)scene.Find("bar")!).Items;
    Assert.That(items.Select(i => i.GetType()), Is.EqualTo(new[] { typeof(ToolStripComboBox), typeof(ToolStripTextBox) }));
    var stage = (ToolStripComboBox)items[0];
    var query = (ToolStripTextBox)items[1];
    Assert.Multiple(() => {
      Assert.That(stage.Items, Is.EqualTo(new[] { "Draft", "Review", "Final" }));
      Assert.That(stage.DropDownStyle, Is.EqualTo(ComboBoxStyle.DropDownList));
      Assert.That(query.Text, Is.EqualTo("needle"));
      Assert.That(query.ReadOnly, Is.True);
      Assert.That(query.MaxLength, Is.EqualTo(40));
      Assert.That(query.TextBoxTextAlign, Is.EqualTo(ContentAlignment.MiddleRight));
    });
  }

  [Test]
  public void Given_tool_strip_combo_and_text_boxes_using_the_hosted_members_Then_the_import_maps_them_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Finder.Designer.cs"] = """
        namespace Store;
        partial class Finder {
          private void InitializeComponent() {
            this.bar = new System.Windows.Forms.ToolStrip();
            this.stage = new System.Windows.Forms.ToolStripComboBox();
            this.query = new System.Windows.Forms.ToolStripTextBox();
            this.SuspendLayout();
            this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.stage, this.query });
            this.stage.AutoCompleteCustomSource.AddRange(new string[] { "Archive" });
            this.stage.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend;
            this.stage.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.CustomSource;
            this.stage.DropDownHeight = 150;
            this.stage.DropDownWidth = 200;
            this.stage.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.stage.IntegralHeight = false;
            this.stage.Items.AddRange(new object[] { "Review", "Draft" });
            this.stage.MaxLength = 12;
            this.stage.Sorted = true;
            this.stage.DropDownStyleChanged += new System.EventHandler(this.Changed);
            this.stage.TextUpdate += new System.EventHandler(this.Changed);
            this.query.AcceptsReturn = true;
            this.query.AcceptsTab = true;
            this.query.AutoCompleteCustomSource.AddRange(new string[] { "needle", "haystack" });
            this.query.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.Suggest;
            this.query.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.CustomSource;
            this.query.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.query.CharacterCasing = System.Windows.Forms.CharacterCasing.Lower;
            this.query.HideSelection = false;
            this.query.Multiline = true;
            this.query.ShortcutsEnabled = false;
            this.query.AcceptsTabChanged += new System.EventHandler(this.Changed);
            this.query.BorderStyleChanged += new System.EventHandler(this.Changed);
            this.query.HideSelectionChanged += new System.EventHandler(this.Changed);
            this.query.ModifiedChanged += new System.EventHandler(this.Changed);
            this.query.ReadOnlyChanged += new System.EventHandler(this.Changed);
            this.query.TextBoxTextAlignChanged += new System.EventHandler(this.Changed);
            this.ClientSize = new System.Drawing.Size(400, 200);
            this.Controls.Add(this.bar);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ToolStrip bar;
          private System.Windows.Forms.ToolStripComboBox stage;
          private System.Windows.Forms.ToolStripTextBox query;
        }
        """,
      ["Finder.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Finder : Form {
          public int Changes;
          public Finder() { InitializeComponent(); }
          private void Changed(object sender, EventArgs e) => ++Changes;
          public int Find(string text) => stage.FindStringExact(text);
          public bool Edited() => query.Modified;
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Finder.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      Assert.That(result.Files["Finder.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Finder.cs"]);
      Assert.That(converted, Does.Contain("this.stage.TextUpdate += this.Changed;").And.Contain("this.query.TextBoxTextAlignChanged += this.Changed;"), converted);
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var items = ((ToolStrip)scene.Find("bar")!).Items;
    var stage = (ToolStripComboBox)items[0];
    var query = (ToolStripTextBox)items[1];
    Assert.Multiple(() => {
      Assert.That(stage.Items, Is.EqualTo(new[] { "Draft", "Review" }), "sorted");
      Assert.That(stage.AutoCompleteCustomSource, Is.EquivalentTo(new[] { "Archive" }));
      Assert.That((stage.AutoCompleteMode, stage.AutoCompleteSource), Is.EqualTo((AutoCompleteMode.SuggestAppend, AutoCompleteSource.CustomSource)));
      Assert.That((stage.DropDownHeight, stage.DropDownWidth, stage.IntegralHeight, stage.MaxLength), Is.EqualTo((150, 200, false, 12)));
      Assert.That(stage.FlatStyle, Is.EqualTo(FlatStyle.Flat));
      Assert.That(query.AutoCompleteCustomSource, Is.EquivalentTo(new[] { "needle", "haystack" }));
      Assert.That((query.AutoCompleteMode, query.AutoCompleteSource), Is.EqualTo((AutoCompleteMode.Suggest, AutoCompleteSource.CustomSource)));
      Assert.That((query.AcceptsReturn, query.AcceptsTab, query.Multiline, query.HideSelection, query.ShortcutsEnabled), Is.EqualTo((true, true, true, false, false)));
      Assert.That((query.BorderStyle, query.CharacterCasing), Is.EqualTo((BorderStyle.FixedSingle, CharacterCasing.Lower)));
    });
  }

  [Test]
  public void Given_a_tree_view_using_the_WinForms_options_Then_the_import_carries_them_over_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Explorer.Designer.cs"] = """
        namespace Store;
        partial class Explorer {
          private void InitializeComponent() {
            this.tree = new System.Windows.Forms.TreeView();
            this.SuspendLayout();
            this.tree.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.tree.DrawMode = System.Windows.Forms.TreeViewDrawMode.OwnerDrawText;
            this.tree.FullRowSelect = true;
            this.tree.HideSelection = false;
            this.tree.HotTracking = true;
            this.tree.ImageIndex = 1;
            this.tree.ImageKey = "folder";
            this.tree.Indent = 30;
            this.tree.LineColor = System.Drawing.Color.Red;
            this.tree.PathSeparator = "/";
            this.tree.Scrollable = false;
            this.tree.SelectedImageIndex = 2;
            this.tree.SelectedImageKey = "open";
            this.tree.DrawNode += new System.Windows.Forms.DrawTreeNodeEventHandler(this.DrawLabel);
            this.tree.ItemDrag += new System.Windows.Forms.ItemDragEventHandler(this.Dragged);
            this.tree.NodeMouseClick += new System.Windows.Forms.TreeNodeMouseClickEventHandler(this.Clicked);
            this.tree.NodeMouseDoubleClick += new System.Windows.Forms.TreeNodeMouseClickEventHandler(this.Clicked);
            this.tree.NodeMouseHover += new System.Windows.Forms.TreeNodeMouseHoverEventHandler(this.Hovered);
            this.Controls.Add(this.tree);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TreeView tree;
        }
        """,
      ["Explorer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Explorer : Form {
          public Explorer() { InitializeComponent(); }
          private void DrawLabel(object sender, DrawTreeNodeEventArgs e) { e.DrawDefault = (e.State & TreeNodeStates.Selected) == 0; }
          private void Dragged(object sender, ItemDragEventArgs e) { if (e.Button == MouseButtons.Right) DoDragDrop(e.Item, DragDropEffects.Copy); }
          private void Clicked(object sender, TreeNodeMouseClickEventArgs e) { Text = e.Node.FullPath + e.Button + e.Location; }
          private void Hovered(object sender, TreeNodeMouseHoverEventArgs e) { Text = e.Node.Text; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Explorer.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"), converted);
      Assert.That(converted, Does.Contain("tree.DrawNode +=").And.Contain("tree.ItemDrag +=").And.Contain("tree.NodeMouseClick +=").And.Contain("tree.NodeMouseHover +="));
      Assert.That(result.Files["Explorer.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Explorer.cs"]);
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var tree = (TreeView)scene.Find("tree")!;
    Assert.Multiple(() => {
      Assert.That(tree.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle));
      Assert.That(tree.DrawMode, Is.EqualTo(TreeViewDrawMode.OwnerDrawText));
      Assert.That(tree.FullRowSelect, Is.True);
      Assert.That(tree.HideSelection, Is.False);
      Assert.That(tree.HotTracking, Is.True);
      Assert.That(tree.ImageIndex, Is.EqualTo(1));
      Assert.That(tree.ImageKey, Is.EqualTo("folder"));
      Assert.That(tree.Indent, Is.EqualTo(30));
      Assert.That(tree.LineColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(tree.PathSeparator, Is.EqualTo("/"));
      Assert.That(tree.Scrollable, Is.False);
      Assert.That(tree.SelectedImageIndex, Is.EqualTo(2));
      Assert.That(tree.SelectedImageKey, Is.EqualTo("open"));
    });
  }

  /// <summary>The trimmed lines a conversion kept under <c>#if WINFORMS_ORIGINAL</c>.</summary>
  private static IEnumerable<string> GuardedLines(string code)
      => code.Split('\n').SkipWhile(l => !l.Contains("#if WINFORMS_ORIGINAL", StringComparison.Ordinal)).Skip(1)
          .TakeWhile(l => !l.Contains("#endif", StringComparison.Ordinal)).Select(l => l.Trim()).Where(l => l.Length > 0);

  [Test]
  public void Given_a_picture_box_loading_from_a_location_Then_every_member_and_handler_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Viewer.Designer.cs"] = """
        namespace Gallery;
        partial class Viewer {
          private void InitializeComponent() {
            this.photo = new System.Windows.Forms.PictureBox();
            ((System.ComponentModel.ISupportInitialize)(this.photo)).BeginInit();
            this.SuspendLayout();
            this.photo.ImageLocation = "https://example.invalid/photo.jpg";
            this.photo.Name = "photo";
            this.photo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
            this.photo.WaitOnLoad = true;
            this.photo.LoadCompleted += new System.ComponentModel.AsyncCompletedEventHandler(this.photo_LoadCompleted);
            this.photo.LoadProgressChanged += new System.ComponentModel.ProgressChangedEventHandler(this.photo_LoadProgressChanged);
            this.photo.SizeModeChanged += new System.EventHandler(this.photo_SizeModeChanged);
            this.Controls.Add(this.photo);
            ((System.ComponentModel.ISupportInitialize)(this.photo)).EndInit();
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.PictureBox photo;
        }
        """,
      ["Viewer.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Gallery;
        public partial class Viewer : Form {
          public Viewer() { InitializeComponent(); }
          private void photo_LoadCompleted(object sender, AsyncCompletedEventArgs e) {
            if (e.Error != null)
              this.Text = e.Error.Message;
          }
          private void photo_LoadProgressChanged(object sender, ProgressChangedEventArgs e) => this.Text = e.ProgressPercentage + "%";
          private void photo_SizeModeChanged(object sender, EventArgs e) {}
          private void Reload() {
            this.photo.CancelAsync();
            this.photo.LoadAsync("photo.png");
            this.photo.Load();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Viewer.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Contain("this.photo.ImageLocation = \"https://example.invalid/photo.jpg\";"));
      Assert.That(converted, Does.Contain("PictureBoxSizeMode.AutoSize").And.Contain("this.photo.WaitOnLoad = true;"));
      Assert.That(converted, Does.Contain("this.photo.LoadCompleted += ").And.Contain("this.photo.LoadProgressChanged += ").And.Contain("this.photo.SizeModeChanged += "));
      // Only the dropped ISupportInitialize brackets are kept for reference; nothing else is guarded.
      Assert.That(GuardedLines(result.Files["Viewer.cs"]).Where(l => !l.Contains("ISupportInitialize", StringComparison.Ordinal)), Is.Empty, result.Files["Viewer.cs"]);
    });

    var photo = (PictureBox)DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog).Find("photo")!;
    Assert.That((photo.ImageLocation, photo.WaitOnLoad, photo.SizeMode), Is.EqualTo(("https://example.invalid/photo.jpg", true, PictureBoxSizeMode.AutoSize)));
  }

  [Test]
  public void Given_owner_drawn_lists_and_their_settings_Then_the_import_maps_every_member_and_the_handler_signatures() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Picker.Designer.cs"] = """
        namespace Store;
        partial class Picker {
          private void InitializeComponent() {
            this.colors = new System.Windows.Forms.ListBox();
            this.sizes = new System.Windows.Forms.ComboBox();
            this.tags = new System.Windows.Forms.CheckedListBox();
            this.grade = new System.Windows.Forms.DomainUpDown();
            this.SuspendLayout();
            this.colors.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.colors.ColumnWidth = 80;
            this.colors.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawVariable;
            this.colors.HorizontalExtent = 300;
            this.colors.HorizontalScrollbar = true;
            this.colors.IntegralHeight = false;
            this.colors.Items.AddRange(new object[] { "Red", "Green" });
            this.colors.Name = "colors";
            this.colors.ScrollAlwaysVisible = true;
            this.colors.Sorted = true;
            this.colors.UseTabStops = false;
            this.colors.DrawItem += new System.Windows.Forms.DrawItemEventHandler(this.colors_DrawItem);
            this.colors.MeasureItem += new System.Windows.Forms.MeasureItemEventHandler(this.colors_MeasureItem);
            this.sizes.AutoCompleteCustomSource.AddRange(new string[] { "Small", "Medium" });
            this.sizes.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend;
            this.sizes.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.CustomSource;
            this.sizes.DrawMode = System.Windows.Forms.DrawMode.OwnerDrawFixed;
            this.sizes.DropDownHeight = 120;
            this.sizes.DropDownWidth = 200;
            this.sizes.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.sizes.IntegralHeight = false;
            this.sizes.ItemHeight = 20;
            this.sizes.MaxLength = 10;
            this.sizes.Name = "sizes";
            this.sizes.Sorted = true;
            this.sizes.DrawItem += new System.Windows.Forms.DrawItemEventHandler(this.sizes_DrawItem);
            this.sizes.SelectionChangeCommitted += new System.EventHandler(this.sizes_Committed);
            this.sizes.TextUpdate += new System.EventHandler(this.sizes_Committed);
            this.sizes.DropDownStyleChanged += new System.EventHandler(this.sizes_Committed);
            this.tags.Name = "tags";
            this.tags.ThreeDCheckBoxes = true;
            this.tags.UseCompatibleTextRendering = true;
            this.grade.Name = "grade";
            this.grade.Sorted = true;
            this.Controls.Add(this.colors);
            this.Controls.Add(this.sizes);
            this.Controls.Add(this.tags);
            this.Controls.Add(this.grade);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ListBox colors;
          private System.Windows.Forms.ComboBox sizes;
          private System.Windows.Forms.CheckedListBox tags;
          private System.Windows.Forms.DomainUpDown grade;
        }
        """,
      ["Picker.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Picker : Form {
          public Picker() { InitializeComponent(); }
          private void colors_DrawItem(object sender, DrawItemEventArgs e) {
            if (e.Index < 0)
              return;
            e.DrawBackground();
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var bounds = e.Bounds;
            var font = e.Font;
            var color = selected ? e.ForeColor : e.BackColor;
            e.DrawFocusRectangle();
          }
          private void colors_MeasureItem(object sender, MeasureItemEventArgs e) {
            e.ItemHeight = 16 + e.Index;
            e.ItemWidth = 100;
          }
          private void sizes_DrawItem(object sender, System.Windows.Forms.DrawItemEventArgs e) {
            if ((e.State & DrawItemState.ComboBoxEdit) != 0)
              e.DrawBackground();
          }
          private void sizes_Committed(object sender, EventArgs e) {}
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Picker.Designer.cs"];
    var code = result.Files["Picker.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      // The one dropped member is kept for reference, as every dropped member is; nothing else is guarded.
      Assert.That(code.Split('\n').SkipWhile(l => !l.Contains("#if WINFORMS_ORIGINAL", StringComparison.Ordinal)).Skip(1).TakeWhile(l => !l.Contains("#endif", StringComparison.Ordinal)).Select(l => l.Trim()),
        Is.EqualTo(new[] { "this.tags.UseCompatibleTextRendering = true;" }), code);
      Assert.That(converted, Does.Contain("this.colors.DrawItem += this.colors_DrawItem;").And.Contain("this.colors.MeasureItem += this.colors_MeasureItem;"));
      Assert.That(converted, Does.Contain("DrawMode.OwnerDrawVariable").And.Contain("AutoCompleteSource.CustomSource"));
      Assert.That(converted, Does.Not.Contain("UseCompatibleTextRendering").And.Not.Contain("WINFORMS_ORIGINAL\n"));
      Assert.That(code, Does.Contain("DrawItemState.Selected"));
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var colors = (ListBox)scene.Find("colors")!;
    var sizes = (ComboBox)scene.Find("sizes")!;
    Assert.Multiple(() => {
      Assert.That(colors.DrawMode, Is.EqualTo(DrawMode.OwnerDrawVariable));
      Assert.That((colors.ColumnWidth, colors.HorizontalExtent, colors.HorizontalScrollbar, colors.IntegralHeight, colors.ScrollAlwaysVisible, colors.Sorted, colors.UseTabStops, colors.BorderStyle),
        Is.EqualTo((80, 300, true, false, true, true, false, BorderStyle.FixedSingle)));
      Assert.That(colors.Items, Is.EqualTo(new[] { "Green", "Red" }), "sorted");
      Assert.That((sizes.DrawMode, sizes.DropDownHeight, sizes.DropDownWidth, sizes.FlatStyle, sizes.IntegralHeight, sizes.ItemHeight, sizes.MaxLength, sizes.Sorted),
        Is.EqualTo((DrawMode.OwnerDrawFixed, 120, 200, FlatStyle.Flat, false, 20, 10, true)));
      Assert.That(sizes.AutoCompleteSource, Is.EqualTo(AutoCompleteSource.CustomSource));
      Assert.That(sizes.AutoCompleteCustomSource, Is.EqualTo(new[] { "Small", "Medium" }));
      Assert.That(((CheckedListBox)scene.Find("tags")!).ThreeDCheckBoxes, Is.True);
      Assert.That(((DomainUpDown)scene.Find("grade")!).Sorted, Is.True);
    });
  }

  [Test]
  public void Given_a_tab_control_with_its_Windows_Forms_members_Then_the_import_maps_every_one_and_the_handlers_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Wizard.Designer.cs"] = """
        namespace Store;
        partial class Wizard {
          private void InitializeComponent() {
            this.steps = new System.Windows.Forms.TabControl();
            this.intro = new System.Windows.Forms.TabPage();
            this.SuspendLayout();
            this.steps.Appearance = System.Windows.Forms.TabAppearance.FlatButtons;
            this.steps.Controls.Add(this.intro);
            this.steps.DrawMode = System.Windows.Forms.TabDrawMode.OwnerDrawFixed;
            this.steps.HotTrack = true;
            this.steps.ItemSize = new System.Drawing.Size(80, 24);
            this.steps.Multiline = true;
            this.steps.Name = "steps";
            this.steps.Padding = new System.Drawing.Point(12, 4);
            this.steps.SelectedIndex = 0;
            this.steps.ShowToolTips = true;
            this.steps.SizeMode = System.Windows.Forms.TabSizeMode.Fixed;
            this.steps.DrawItem += new System.Windows.Forms.DrawItemEventHandler(this.steps_DrawItem);
            this.steps.Selecting += new System.Windows.Forms.TabControlCancelEventHandler(this.steps_Selecting);
            this.steps.Deselecting += new System.Windows.Forms.TabControlCancelEventHandler(this.steps_Selecting);
            this.steps.Selected += new System.Windows.Forms.TabControlEventHandler(this.steps_Selected);
            this.steps.Deselected += new System.Windows.Forms.TabControlEventHandler(this.steps_Selected);
            this.intro.Name = "intro";
            this.intro.Text = "Intro";
            this.intro.ToolTipText = "Where it starts";
            this.Controls.Add(this.steps);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TabControl steps;
          private System.Windows.Forms.TabPage intro;
        }
        """,
      ["Wizard.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Wizard : Form {
          public Wizard() { InitializeComponent(); }
          private void steps_DrawItem(object sender, DrawItemEventArgs e) {
            e.DrawBackground();
            if ((e.State & DrawItemState.Selected) != 0)
              e.DrawFocusRectangle();
          }
          private void steps_Selecting(object sender, TabControlCancelEventArgs e) {
            e.Cancel = e.TabPage == null || e.TabPageIndex < 0 || e.Action == TabControlAction.Deselecting;
          }
          private void steps_Selected(object sender, TabControlEventArgs e) {
            Text = e.TabPage?.Text ?? e.Action.ToString();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Wizard.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      Assert.That(result.Files["Wizard.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Wizard.cs"]);
      Assert.That(converted, Does.Contain("this.steps.ItemPadding = new System.Drawing.Point(12, 4);").Or.Contain("this.steps.ItemPadding = new global::System.Drawing.Point(12, 4);"), converted);
      Assert.That(converted, Does.Contain("this.steps.Selecting += this.steps_Selecting;").And.Contain("this.steps.DrawItem += this.steps_DrawItem;"));
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var steps = (TabControl)scene.Find("steps")!;
    Assert.Multiple(() => {
      Assert.That((steps.Appearance, steps.DrawMode, steps.SizeMode), Is.EqualTo((TabAppearance.FlatButtons, TabDrawMode.OwnerDrawFixed, TabSizeMode.Fixed)));
      Assert.That((steps.HotTrack, steps.Multiline, steps.ShowToolTips), Is.EqualTo((true, true, true)));
      Assert.That(steps.ItemSize, Is.EqualTo(new System.Drawing.Size(80, 24)));
      Assert.That(steps.ItemPadding, Is.EqualTo(new System.Drawing.Point(12, 4)));
      Assert.That(steps.TabPages.Single().ToolTipText, Is.EqualTo("Where it starts"));
    });
  }

  [Test]
  public void Given_a_form_with_the_tool_strip_item_kinds_Then_every_member_maps_and_the_designer_replays_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.Designer.cs"] = """
        namespace Store;
        partial class Editor {
          private System.ComponentModel.IContainer components;
          private void InitializeComponent() {
            this.components = new System.ComponentModel.Container();
            this.menu = new System.Windows.Forms.MenuStrip();
            this.format = new System.Windows.Forms.ToolStripMenuItem();
            this.bold = new System.Windows.Forms.ToolStripMenuItem();
            this.bar = new System.Windows.Forms.ToolStrip();
            this.paste = new System.Windows.Forms.ToolStripSplitButton();
            this.views = new System.Windows.Forms.ToolStripDropDownButton();
            this.help = new System.Windows.Forms.ToolStripLabel();
            this.status = new System.Windows.Forms.StatusStrip();
            this.ready = new System.Windows.Forms.ToolStripStatusLabel();
            this.busy = new System.Windows.Forms.ToolStripProgressBar();
            this.context = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.SuspendLayout();
            this.menu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.format });
            this.menu.MenuActivate += new System.EventHandler(this.MenuOn);
            this.menu.MenuDeactivate += new System.EventHandler(this.MenuOff);
            this.format.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { this.bold });
            this.format.Text = "F&ormat";
            this.format.DropDownOpening += new System.EventHandler(this.FormatOpening);
            this.format.DropDownItemClicked += new System.Windows.Forms.ToolStripItemClickedEventHandler(this.FormatClicked);
            this.format.DropDownClosed += new System.EventHandler(this.FormatClosed);
            this.bold.CheckState = System.Windows.Forms.CheckState.Indeterminate;
            this.bold.ShortcutKeys = ((System.Windows.Forms.Keys)((System.Windows.Forms.Keys.Control | System.Windows.Forms.Keys.B)));
            this.bold.ShowShortcutKeys = false;
            this.bold.Text = "&Bold";
            this.bold.CheckStateChanged += new System.EventHandler(this.BoldChanged);
            this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.paste, this.views, this.help });
            this.paste.DropDownButtonWidth = 14;
            this.paste.Text = "Paste";
            this.paste.ButtonClick += new System.EventHandler(this.PasteClicked);
            this.paste.ButtonDoubleClick += new System.EventHandler(this.PasteClicked);
            this.paste.DefaultItemChanged += new System.EventHandler(this.PasteClicked);
            this.views.DropDown = this.context;
            this.views.ShowDropDownArrow = false;
            this.views.Text = "Views";
            this.help.IsLink = true;
            this.help.LinkBehavior = System.Windows.Forms.LinkBehavior.HoverUnderline;
            this.help.LinkColor = System.Drawing.Color.Blue;
            this.help.ActiveLinkColor = System.Drawing.Color.Red;
            this.help.VisitedLinkColor = System.Drawing.Color.Purple;
            this.help.LinkVisited = true;
            this.help.Text = "Help";
            this.status.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.ready, this.busy });
            this.ready.BorderSides = ((System.Windows.Forms.ToolStripStatusLabelBorderSides)((System.Windows.Forms.ToolStripStatusLabelBorderSides.Left | System.Windows.Forms.ToolStripStatusLabelBorderSides.Right)));
            this.ready.BorderStyle = System.Windows.Forms.Border3DStyle.SunkenOuter;
            this.ready.Text = "Ready";
            this.busy.MarqueeAnimationSpeed = 40;
            this.busy.Step = 5;
            this.busy.Style = System.Windows.Forms.ProgressBarStyle.Marquee;
            this.context.AutoClose = false;
            this.context.DefaultDropDownDirection = System.Windows.Forms.ToolStripDropDownDirection.Left;
            this.context.DropShadowEnabled = false;
            this.context.ShowCheckMargin = true;
            this.context.ShowImageMargin = false;
            this.context.Opening += new System.ComponentModel.CancelEventHandler(this.ContextOpening);
            this.context.Opened += new System.EventHandler(this.MenuOn);
            this.context.Closing += new System.Windows.Forms.ToolStripDropDownClosingEventHandler(this.ContextClosing);
            this.context.Closed += new System.Windows.Forms.ToolStripDropDownClosedEventHandler(this.ContextClosed);
            this.ClientSize = new System.Drawing.Size(400, 200);
            this.Controls.Add(this.status);
            this.Controls.Add(this.bar);
            this.Controls.Add(this.menu);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.MenuStrip menu;
          private System.Windows.Forms.ToolStripMenuItem format;
          private System.Windows.Forms.ToolStripMenuItem bold;
          private System.Windows.Forms.ToolStrip bar;
          private System.Windows.Forms.ToolStripSplitButton paste;
          private System.Windows.Forms.ToolStripDropDownButton views;
          private System.Windows.Forms.ToolStripLabel help;
          private System.Windows.Forms.StatusStrip status;
          private System.Windows.Forms.ToolStripStatusLabel ready;
          private System.Windows.Forms.ToolStripProgressBar busy;
          private System.Windows.Forms.ContextMenuStrip context;
        }
        """,
      ["Editor.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public partial class Editor : Form {
          public ToolStripDropDownCloseReason LastReason;
          public Editor() { InitializeComponent(); }
          private void MenuOn(object sender, EventArgs e) {}
          private void MenuOff(object sender, EventArgs e) {}
          private void FormatOpening(object sender, EventArgs e) {}
          private void FormatClicked(object sender, ToolStripItemClickedEventArgs e) { _ = e.ClickedItem.Text; }
          private void FormatClosed(object sender, EventArgs e) {}
          private void BoldChanged(object sender, EventArgs e) {}
          private void PasteClicked(object sender, EventArgs e) {}
          private void ContextOpening(object sender, CancelEventArgs e) { e.Cancel = false; }
          private void ContextClosing(object sender, ToolStripDropDownClosingEventArgs e) { e.Cancel = e.CloseReason == ToolStripDropDownCloseReason.ItemClicked; }
          private void ContextClosed(object sender, ToolStripDropDownClosedEventArgs e) { LastReason = e.CloseReason; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Editor.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      Assert.That(result.Files["Editor.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Editor.cs"]);
      Assert.That(converted, Does.Contain("new global::Hawkynt.NativeForms.ToolStripLabel()"), "a label of its own, no longer a status label");
      Assert.That(converted, Does.Contain("this.context.Closed += this.ContextClosed;"), "the close reason is passed through");
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var bold = (ToolStripMenuItem)((ToolStripMenuItem)((MenuStrip)scene.Find("menu")!).Items.Single()).DropDownItems.Single();
    var bar = ((ToolStrip)scene.Find("bar")!).Items;
    var status = ((StatusStrip)scene.Find("status")!).Items;
    var paste = (ToolStripSplitButton)bar[0];
    var views = (ToolStripDropDownButton)bar[1];
    var help = (ToolStripLabel)bar[2];
    var ready = (ToolStripStatusLabel)status[0];
    var busy = (ToolStripProgressBarItem)status[1];
    Assert.Multiple(() => {
      Assert.That(bold.CheckState, Is.EqualTo(CheckState.Indeterminate));
      Assert.That(bold.ShowShortcutKeys, Is.False);
      Assert.That(paste.DropDownButtonWidth, Is.EqualTo(14));
      Assert.That(views.ShowDropDownArrow, Is.False);
      Assert.That((help.IsLink, help.LinkBehavior, help.LinkVisited), Is.EqualTo((true, LinkBehavior.HoverUnderline, true)));
      Assert.That((help.LinkColor, help.ActiveLinkColor, help.VisitedLinkColor), Is.EqualTo((Color.Blue, Color.Red, Color.Purple)));
      Assert.That(ready.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.Left | ToolStripStatusLabelBorderSides.Right));
      Assert.That(ready.BorderStyle, Is.EqualTo(Border3DStyle.SunkenOuter));
      Assert.That((busy.Style, busy.Step, busy.MarqueeAnimationSpeed), Is.EqualTo((ProgressBarStyle.Marquee, 5, 40)));
    });
  }

  [Test]
  public void Given_a_list_view_using_the_WinForms_options_Then_the_import_carries_them_over_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Browser.Designer.cs"] = """
        namespace Store;
        partial class Browser {
          private void InitializeComponent() {
            this.list = new System.Windows.Forms.ListView();
            this.name = new System.Windows.Forms.ColumnHeader();
            this.size = new System.Windows.Forms.ColumnHeader();
            this.SuspendLayout();
            this.list.Activation = System.Windows.Forms.ItemActivation.TwoClick;
            this.list.Alignment = System.Windows.Forms.ListViewAlignment.Left;
            this.list.AllowColumnReorder = true;
            this.list.AutoArrange = false;
            this.list.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.list.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { this.name, this.size });
            this.list.GridLines = true;
            this.list.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
            this.list.HideSelection = false;
            this.list.HoverSelection = true;
            this.list.LabelWrap = false;
            this.list.OwnerDraw = true;
            this.list.Scrollable = false;
            this.list.ShowItemToolTips = true;
            this.list.TileSize = new System.Drawing.Size(200, 40);
            this.list.View = System.Windows.Forms.View.Details;
            this.list.ColumnReordered += new System.Windows.Forms.ColumnReorderedEventHandler(this.Reordered);
            this.list.ColumnWidthChanging += new System.Windows.Forms.ColumnWidthChangingEventHandler(this.Resizing);
            this.list.DrawSubItem += new System.Windows.Forms.DrawListViewSubItemEventHandler(this.DrawCell);
            this.list.ItemSelectionChanged += new System.Windows.Forms.ListViewItemSelectionChangedEventHandler(this.Picked);
            this.name.DisplayIndex = 1;
            this.name.ImageIndex = 2;
            this.name.Text = "Name";
            this.size.DisplayIndex = 0;
            this.size.Text = "Size";
            this.Controls.Add(this.list);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ListView list;
          private System.Windows.Forms.ColumnHeader name;
          private System.Windows.Forms.ColumnHeader size;
        }
        """,
      ["Browser.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Browser : Form {
          public Browser() { InitializeComponent(); }
          private void Reordered(object sender, ColumnReorderedEventArgs e) { e.Cancel = e.NewDisplayIndex == 0; }
          private void Resizing(object sender, ColumnWidthChangingEventArgs e) { e.NewWidth = System.Math.Max(e.NewWidth, 40); }
          private void DrawCell(object sender, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; }
          private void Picked(object sender, ListViewItemSelectionChangedEventArgs e) { }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Browser.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"), converted);
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      Assert.That(converted, Does.Contain("list.ColumnReordered +=").And.Contain("list.DrawSubItem +=").And.Contain("list.ItemSelectionChanged +="));
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var list = (ListView)scene.Find("list")!;
    Assert.Multiple(() => {
      Assert.That(list.Activation, Is.EqualTo(ItemActivation.TwoClick));
      Assert.That(list.Alignment, Is.EqualTo(ListViewAlignment.Left));
      Assert.That(list.AllowColumnReorder, Is.True);
      Assert.That(list.AutoArrange, Is.False);
      Assert.That(list.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle));
      Assert.That(list.GridLines, Is.True);
      Assert.That(list.HeaderStyle, Is.EqualTo(ColumnHeaderStyle.Nonclickable));
      Assert.That(list.HideSelection, Is.False);
      Assert.That(list.HoverSelection, Is.True);
      Assert.That(list.LabelWrap, Is.False);
      Assert.That(list.OwnerDraw, Is.True);
      Assert.That(list.Scrollable, Is.False);
      Assert.That(list.ShowItemToolTips, Is.True);
      Assert.That(list.TileSize, Is.EqualTo(new Size(200, 40)));
      Assert.That(list.Columns.Select(c => c.Text), Is.EqualTo(new[] { "Name", "Size" }));
      Assert.That(list.Columns[0].DisplayIndex, Is.EqualTo(1));
      Assert.That(list.Columns[1].DisplayIndex, Is.EqualTo(0));
      Assert.That(list.Columns[0].ImageIndex, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_code_behind_using_the_text_box_clipboard_and_undo_methods_Then_the_converted_form_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Editor.Designer.cs"] = """
        namespace Store;
        partial class Editor {
          private void InitializeComponent() {
            this.note = new System.Windows.Forms.TextBox();
            this.phone = new System.Windows.Forms.MaskedTextBox();
            this.body = new System.Windows.Forms.RichTextBox();
            this.SuspendLayout();
            this.note.Name = "note";
            this.phone.Mask = "000-0000";
            this.phone.Name = "phone";
            this.body.Name = "body";
            this.Controls.Add(this.note);
            this.Controls.Add(this.phone);
            this.Controls.Add(this.body);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TextBox note;
          private System.Windows.Forms.MaskedTextBox phone;
          private System.Windows.Forms.RichTextBox body;
        }
        """,
      ["Editor.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Editor : Form {
          public Editor() { InitializeComponent(); }
          private void Edit() {
            note.Copy();
            note.Cut();
            note.Paste();
            note.Paste("signature");
            if (note.CanUndo)
              note.Undo();
            note.ClearUndo();
            note.ScrollToCaret();
            note.DeselectAll();
            phone.Copy();
            phone.Paste("5551234");
            body.Cut();
            body.Paste();
            if (body.CanUndo)
              body.Undo();
            body.ScrollToCaret();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    var codeBehind = result.Files["Editor.cs"];
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(codeBehind, Does.Not.Contain("WINFORMS_ORIGINAL"), "every call is a toolkit member, none is guarded out");
      Assert.That(codeBehind, Does.Contain("note.Paste(\"signature\");").And.Contain("note.DeselectAll();").And.Contain("body.ScrollToCaret();"));
    });
  }

  [Test]
  public void Given_a_split_container_using_the_WinForms_splitter_members_Then_the_import_carries_them_over_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Browser.Designer.cs"] = """
        namespace Store;
        partial class Browser {
          private void InitializeComponent() {
            this.split = new System.Windows.Forms.SplitContainer();
            this.SuspendLayout();
            this.split.BorderStyle = System.Windows.Forms.BorderStyle.Fixed3D;
            this.split.IsSplitterFixed = true;
            this.split.SplitterIncrement = 10;
            this.split.SplitterMoving += new System.Windows.Forms.SplitterCancelEventHandler(this.Moving);
            this.split.SplitterMoved += new System.Windows.Forms.SplitterEventHandler(this.Moved);
            this.Controls.Add(this.split);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.SplitContainer split;
        }
        """,
      ["Browser.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Browser : Form {
          public Browser() { InitializeComponent(); }
          private void Moving(object sender, SplitterCancelEventArgs e) { e.Cancel = e.SplitX < e.MouseCursorX - 100; e.SplitY = e.MouseCursorY; }
          private void Moved(object sender, SplitterEventArgs e) { Text = $"{e.X},{e.Y} {e.SplitX},{e.SplitY}"; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Browser.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"), converted);
      Assert.That(converted, Does.Contain("split.SplitterMoving +=").And.Contain("split.SplitterMoved +="));
      Assert.That(result.Files["Browser.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Browser.cs"]);
    });

    var split = (SplitContainer)DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog).Find("split")!;
    Assert.Multiple(() => {
      Assert.That(split.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(split.IsSplitterFixed, Is.True);
      Assert.That(split.SplitterIncrement, Is.EqualTo(10));
    });
  }

  [Test]
  public void Given_a_classic_splitter_Then_it_converts_to_the_toolkit_splitter_and_the_designer_reopens_it() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Viewer.Designer.cs"] = """
        namespace Store;
        partial class Viewer {
          private void InitializeComponent() {
            this.list = new System.Windows.Forms.Panel();
            this.splitter = new System.Windows.Forms.Splitter();
            this.SuspendLayout();
            this.list.Dock = System.Windows.Forms.DockStyle.Right;
            this.list.Size = new System.Drawing.Size(160, 450);
            this.splitter.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.splitter.Dock = System.Windows.Forms.DockStyle.Right;
            this.splitter.Location = new System.Drawing.Point(637, 0);
            this.splitter.MinExtra = 50;
            this.splitter.MinSize = 40;
            this.splitter.Name = "splitter";
            this.splitter.Size = new System.Drawing.Size(3, 450);
            this.splitter.TabIndex = 1;
            this.splitter.TabStop = false;
            this.splitter.SplitterMoving += new System.Windows.Forms.SplitterEventHandler(this.Moving);
            this.splitter.SplitterMoved += new System.Windows.Forms.SplitterEventHandler(this.Moved);
            this.Controls.Add(this.splitter);
            this.Controls.Add(this.list);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.Panel list;
          private System.Windows.Forms.Splitter splitter;
        }
        """,
      ["Viewer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Viewer : Form {
          public Viewer() { InitializeComponent(); }
          private void Moving(object sender, SplitterEventArgs e) { e.SplitX = System.Math.Max(e.SplitX, 200); }
          private void Moved(object sender, SplitterEventArgs e) { Text = $"{e.X},{e.Y} {e.SplitX},{e.SplitY} {splitter.SplitPosition}"; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Viewer.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"), converted);
      Assert.That(converted, Does.Contain("new global::Hawkynt.NativeForms.Splitter()").And.Not.Contain("MigratedFrom"), converted);
      Assert.That(converted, Does.Contain("splitter.SplitterMoving +=").And.Contain("splitter.SplitterMoved +="));
      Assert.That(result.Files["Viewer.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Viewer.cs"]);
    });

    var splitter = (Splitter)DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog).Find("splitter")!;
    Assert.Multiple(() => {
      Assert.That(splitter.BorderStyle, Is.EqualTo(BorderStyle.FixedSingle));
      Assert.That(splitter.Dock, Is.EqualTo(DockStyle.Right));
      Assert.That(splitter.MinExtra, Is.EqualTo(50));
      Assert.That(splitter.MinSize, Is.EqualTo(40));
    });
  }

  [Test]
  public void Given_a_table_with_a_grow_style_and_cell_painting_Then_the_import_carries_them_over_and_the_designer_reopens_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Sheet.Designer.cs"] = """
        namespace Store;
        partial class Sheet {
          private void InitializeComponent() {
            this.table = new System.Windows.Forms.TableLayoutPanel();
            this.SuspendLayout();
            this.table.ColumnCount = 2;
            this.table.GrowStyle = System.Windows.Forms.TableLayoutPanelGrowStyle.AddColumns;
            this.table.RowCount = 2;
            this.table.CellPaint += new System.Windows.Forms.TableLayoutCellPaintEventHandler(this.PaintCell);
            this.Controls.Add(this.table);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TableLayoutPanel table;
        }
        """,
      ["Sheet.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Sheet : Form {
          public Sheet() { InitializeComponent(); }
          private void PaintCell(object sender, TableLayoutCellPaintEventArgs e) { Text = $"{e.Column},{e.Row} {e.CellBounds} {e.ClipRectangle}"; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Sheet.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted, Does.Not.Contain("WINFORMS_ORIGINAL"), converted);
      Assert.That(converted, Does.Contain("global::Hawkynt.NativeForms.TableLayoutPanelGrowStyle.AddColumns").And.Contain("table.CellPaint +="));
      Assert.That(result.Files["Sheet.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Sheet.cs"]);
    });

    var table = (TableLayoutPanel)DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog).Find("table")!;
    Assert.That(table.GrowStyle, Is.EqualTo(TableLayoutPanelGrowStyle.AddColumns));
  }

  [Test]
  public void Given_a_flat_group_box_Then_the_import_keeps_its_flat_style_and_the_designer_reopens_it() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Options.Designer.cs"] = """
        namespace Store;
        partial class Options {
          private void InitializeComponent() {
            this.group = new System.Windows.Forms.GroupBox();
            this.SuspendLayout();
            this.group.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.group.Text = "Proxy";
            this.Controls.Add(this.group);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.GroupBox group;
        }
        """,
      ["Options.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Options : Form {
          public Options() { InitializeComponent(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Options.Designer.cs"];
    Compile(result.Files);

    Assert.That(converted, Does.Contain("this.group.FlatStyle = global::Hawkynt.NativeForms.FlatStyle.Flat;").And.Not.Contain("WINFORMS_ORIGINAL"), converted);
    var group = (GroupBox)DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog).Find("group")!;
    Assert.That(group.FlatStyle, Is.EqualTo(FlatStyle.Flat));
  }

  [Test]
  public void Given_scrolling_containers_with_their_Windows_Forms_members_Then_the_import_maps_every_one_and_the_code_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Settings.Designer.cs"] = """
        namespace Store;
        partial class Settings {
          private void InitializeComponent() {
            this.page = new System.Windows.Forms.Panel();
            this.flow = new System.Windows.Forms.FlowLayoutPanel();
            this.SuspendLayout();
            this.page.AutoScroll = true;
            this.page.AutoScrollMargin = new System.Drawing.Size(0, 12);
            this.page.AutoScrollMinSize = new System.Drawing.Size(400, 600);
            this.page.Location = new System.Drawing.Point(0, 0);
            this.page.Name = "page";
            this.page.Size = new System.Drawing.Size(200, 300);
            this.page.Scroll += new System.Windows.Forms.ScrollEventHandler(this.page_Scroll);
            this.flow.AutoScroll = true;
            this.flow.Name = "flow";
            this.flow.Size = new System.Drawing.Size(100, 100);
            this.AutoScroll = true;
            this.AutoScrollMinSize = new System.Drawing.Size(640, 480);
            this.ClientSize = new System.Drawing.Size(320, 240);
            this.Controls.Add(this.flow);
            this.Controls.Add(this.page);
            this.Scroll += new System.Windows.Forms.ScrollEventHandler(this.page_Scroll);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.Panel page;
          private System.Windows.Forms.FlowLayoutPanel flow;
        }
        """,
      ["Settings.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        namespace Store;
        public partial class Settings : Form {
          public Settings() {
            InitializeComponent();
            page.DockPadding.All = 4;
            page.AutoScrollPosition = new Point(0, 40);
            page.VerticalScroll.SmallChange = 20;
            page.ScrollControlIntoView(flow);
            page.SetAutoScrollMargin(0, 8);
            flow.AutoScrollOffset = new Point(0, 4);
          }
          protected override Point ScrollToControl(Control activeControl) => AutoScrollPosition;
          private void page_Scroll(object sender, ScrollEventArgs e) {
            if (e.ScrollOrientation == ScrollOrientation.VerticalScroll && e.Type != ScrollEventType.EndScroll)
              Text = (e.NewValue - e.OldValue + page.VerticalScroll.Value + page.HorizontalScroll.Maximum).ToString();
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Settings.Designer.cs"];
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);
      Assert.That(result.Files["Settings.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Settings.cs"]);
      Assert.That(converted, Does.Contain("this.page.Scroll += this.page_Scroll;").And.Contain("this.Scroll += this.page_Scroll;"), converted);
    });

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var page = (Panel)scene.Find("page")!;
    Assert.Multiple(() => {
      Assert.That(page.AutoScroll, Is.True);
      Assert.That(page.AutoScrollMargin, Is.EqualTo(new System.Drawing.Size(0, 12)));
      Assert.That(page.AutoScrollMinSize, Is.EqualTo(new System.Drawing.Size(400, 600)));
      Assert.That(((FlowLayoutPanel)scene.Find("flow")!).AutoScroll, Is.True);
    });
  }

  internal const string ChartDesigner = """
    namespace Sales;
    partial class Report {
      private System.ComponentModel.IContainer components = null;
      private void InitializeComponent() {
        System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea1 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
        System.Windows.Forms.DataVisualization.Charting.StripLine stripLine1 = new System.Windows.Forms.DataVisualization.Charting.StripLine();
        System.Windows.Forms.DataVisualization.Charting.Legend legend1 = new System.Windows.Forms.DataVisualization.Charting.Legend();
        System.Windows.Forms.DataVisualization.Charting.Series series1 = new System.Windows.Forms.DataVisualization.Charting.Series();
        System.Windows.Forms.DataVisualization.Charting.Title title1 = new System.Windows.Forms.DataVisualization.Charting.Title();
        this.chart1 = new System.Windows.Forms.DataVisualization.Charting.Chart();
        ((System.ComponentModel.ISupportInitialize)(this.chart1)).BeginInit();
        this.SuspendLayout();
        chartArea1.AxisX.Title = "Month";
        chartArea1.AxisY.Maximum = 100D;
        chartArea1.AxisY.IsReversed = true;
        stripLine1.BackColor = System.Drawing.Color.Gold;
        stripLine1.IntervalOffset = 40D;
        stripLine1.StripWidth = 10D;
        chartArea1.AxisY.StripLines.Add(stripLine1);
        chartArea1.Name = "ChartArea1";
        chartArea1.Position.Auto = false;
        chartArea1.Position.Height = 80F;
        chartArea1.Position.Width = 90F;
        chartArea1.Position.X = 5F;
        chartArea1.Position.Y = 10F;
        this.chart1.ChartAreas.Add(chartArea1);
        legend1.Docking = System.Windows.Forms.DataVisualization.Charting.Docking.Bottom;
        legend1.Name = "Legend1";
        this.chart1.Legends.Add(legend1);
        this.chart1.Location = new System.Drawing.Point(12, 12);
        this.chart1.Name = "chart1";
        this.chart1.Palette = System.Windows.Forms.DataVisualization.Charting.ChartColorPalette.Pastel;
        series1.BorderWidth = 3;
        series1.ChartArea = "ChartArea1";
        series1.ChartType = System.Windows.Forms.DataVisualization.Charting.SeriesChartType.Line;
        series1.Legend = "Legend1";
        series1.MarkerStyle = System.Windows.Forms.DataVisualization.Charting.MarkerStyle.Circle;
        series1.Name = "Revenue";
        this.chart1.Series.Add(series1);
        this.chart1.Size = new System.Drawing.Size(400, 300);
        this.chart1.TabIndex = 0;
        this.chart1.Text = "chart1";
        title1.Name = "Title1";
        title1.Text = "Revenue";
        this.chart1.Titles.Add(title1);
        this.ClientSize = new System.Drawing.Size(424, 324);
        this.Controls.Add(this.chart1);
        this.Name = "Report";
        ((System.ComponentModel.ISupportInitialize)(this.chart1)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataVisualization.Charting.Chart chart1;
    }
    """;

  internal const string ChartCode = """
    using System;
    using System.Windows.Forms;
    using System.Windows.Forms.DataVisualization.Charting;
    namespace Sales;
    public partial class Report : Form {
      public Report() {
        InitializeComponent();
        var series = chart1.Series["Revenue"];
        series.Points.AddXY(1, 40);
        series.Points.AddY(55);
        series.IsValueShownAsLabel = true;
        chart1.ChartAreas[0].AxisY.IsLogarithmic = false;
        chart1.ChartAreas[0].AxisX.MajorGrid.Enabled = false;
        var funnel = new Series("Leads") { ChartType = SeriesChartType.Funnel };
        chart1.ChartAreas[0].AxisY.StripLines.Add(new StripLine { Interval = 10, StripWidth = 5 });
        chart1.ChartAreas[0].InnerPlotPosition.X = 10;
        var extra = new Series("Costs") { ChartType = SeriesChartType.Column };
        chart1.Series.Add(extra);
        var area = new ChartArea();
        chart1.ChartAreas.Add(area);
      }
    }
    """;

  [Test]
  public void Given_a_chart_with_label_angles_and_auto_fit_Then_every_setting_converts() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                chartArea1.AxisX.IsLabelAutoFit = false;
                chartArea1.AxisX.LabelStyle.Angle = -45;
                chartArea1.AxisY.LabelAutoFitMaxFontSize = 8;
                chartArea1.AxisY.LabelAutoFitStyle = ((System.Windows.Forms.DataVisualization.Charting.LabelAutoFitStyles)((System.Windows.Forms.DataVisualization.Charting.LabelAutoFitStyles.DecreaseFont | System.Windows.Forms.DataVisualization.Charting.LabelAutoFitStyles.WordWrap)));
                legend1.IsTextAutoFit = false;
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.ChartAreas[0].AxisX.LabelStyle.IsStaggered = true;
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.XAxis.IsLabelAutoFit = false;").And.Contain("chartArea1.XAxis.LabelStyle.Angle = -45;")
        .And.Contain("ChartLabelAutoFitStyles.DecreaseFont").And.Contain("legend1.IsTextAutoFit = false;").And.Contain("XAxis.LabelStyle.IsStaggered = true;"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1096
  [Test]
  public void Given_a_chart_with_a_skin_gradients_and_shadows_Then_every_setting_converts() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                chartArea1.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.TopBottom;
                chartArea1.BackSecondaryColor = System.Drawing.Color.White;
                chartArea1.BorderDashStyle = System.Windows.Forms.DataVisualization.Charting.ChartDashStyle.Solid;
                chartArea1.ShadowColor = System.Drawing.Color.Transparent;
                legend1.BorderDashStyle = System.Windows.Forms.DataVisualization.Charting.ChartDashStyle.NotSet;
                legend1.ShadowOffset = 2;
                title1.BorderDashStyle = System.Windows.Forms.DataVisualization.Charting.ChartDashStyle.Dash;
                title1.BorderWidth = 2;
                title1.ShadowOffset = 3;
                this.chart1.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.DiagonalLeft;
                this.chart1.BorderlineDashStyle = System.Windows.Forms.DataVisualization.Charting.ChartDashStyle.Solid;
                this.chart1.BorderSkin.SkinStyle = System.Windows.Forms.DataVisualization.Charting.BorderSkinStyle.Emboss;
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.BorderSkin.PageColor = System.Drawing.Color.AliceBlue;
            chart1.ChartAreas[0].BackGradientStyle = (GradientStyle)Enum.Parse(typeof(GradientStyle), "Center");
            chart1.BorderSkin = new BorderSkin { SkinStyle = BorderSkinStyle.FrameTitle1 };
            var framed = new ChartArea { BorderDashStyle = ChartDashStyle.Dot };
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.BackGradientStyle = global::Hawkynt.NativeForms.Charting.ChartGradientStyle.TopBottom;")
        .And.Contain("chart1.BorderSkin.SkinStyle = global::Hawkynt.NativeForms.Charting.ChartBorderSkinStyle.Emboss;").And.Contain("title1.ShadowOffset = 3;"));
      Assert.That(all, Does.Contain("chartArea1.BorderWidth = 1;").And.Contain("chart1.BorderlineWidth = 1;"), "a line with a dash style is one pixel wide");
      Assert.That(all, Does.Not.Contain("legend1.BorderWidth").And.Not.Contain("title1.BorderWidth = 1;").And.Not.Contain("series1.BorderWidth"));
      Assert.That(result.Files["Report.cs"], Does.Match(@"new ChartArea \{.*BorderWidth = 1"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1098
  [Test]
  public void Given_a_chart_with_axis_steps_marks_and_dates_Then_every_setting_converts() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                chartArea1.AxisX2.Enabled = System.Windows.Forms.DataVisualization.Charting.AxisEnabled.False;
                series1.XAxisType = System.Windows.Forms.DataVisualization.Charting.AxisType.Secondary;
                chartArea1.AxisX2.MajorGrid.Enabled = false;
                chartArea1.AxisX.IntervalType = System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType.Months;
                chartArea1.AxisX.LabelStyle.IntervalOffsetType = System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType.Auto;
                chartArea1.AxisX.LabelStyle.Interval = 3D;
                chartArea1.AxisX.MajorTickMark.Interval = 0D;
                chartArea1.AxisY.MajorTickMark.TickMarkStyle = System.Windows.Forms.DataVisualization.Charting.TickMarkStyle.InsideArea;
                chartArea1.AxisY.MinorTickMark.Size = 0.5F;
                stripLine1.StripWidthType = System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType.Days;
                series1.XValueType = System.Windows.Forms.DataVisualization.Charting.ChartValueType.DateTime;
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.ChartAreas[0].AxisX2.MajorTickMark.LineColor = System.Drawing.Color.Red;
            chart1.ChartAreas[0].AxisX.MajorGrid.IntervalType = DateTimeIntervalType.Weeks;
            chart1.ChartAreas[0].AxisY2.Enabled = AxisEnabled.True;
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.X2Axis.Enabled = global::Hawkynt.NativeForms.Charting.ChartAxisEnabled.False;")
        .And.Contain("series1.XAxisType = global::Hawkynt.NativeForms.Charting.ChartAxisType.Secondary;")
        .And.Contain("chartArea1.YAxis.MajorTickMark.TickMarkStyle = global::Hawkynt.NativeForms.Charting.ChartTickMarkStyle.InsideArea;")
        .And.Contain("ChartAreas[0].X2Axis.MajorTickMark.LineColor").And.Contain("ChartIntervalType.Weeks"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1098
  [Test]
  public void Given_a_chart_with_custom_labels_Then_they_convert_in_designer_and_code() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                System.Windows.Forms.DataVisualization.Charting.CustomLabel customLabel1 = new System.Windows.Forms.DataVisualization.Charting.CustomLabel();
                customLabel1.FromPosition = 0.5D;
                customLabel1.Text = "John";
                customLabel1.ToPosition = 1.5D;
                chartArea1.AxisX.CustomLabels.Add(customLabel1);
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            Axis axisX = chart1.ChartAreas[0].AxisX;
            axisX.CustomLabels.Clear();
            var label = axisX.CustomLabels.Add(1.0, 5.0, "Year", 2, LabelMarkStyle.LineSideMark);
            label.GridTicks = GridTickTypes.All;
            axisX.CustomLabels[0].ToolTip = "tip";
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.XAxis.CustomLabels.Add(customLabel1);").And.Contain("ChartLabelMarkStyle.LineSideMark").And.Contain("ChartGridTickTypes.All"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1098
  [Test]
  public void Given_a_chart_with_legend_items_cells_and_places_Then_they_convert_in_designer_and_code() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                System.Windows.Forms.DataVisualization.Charting.Legend legend9 = new System.Windows.Forms.DataVisualization.Charting.Legend();
                System.Windows.Forms.DataVisualization.Charting.LegendItem legendItem1 = new System.Windows.Forms.DataVisualization.Charting.LegendItem();
                System.Windows.Forms.DataVisualization.Charting.LegendCell legendCell1 = new System.Windows.Forms.DataVisualization.Charting.LegendCell();
                System.Windows.Forms.DataVisualization.Charting.Title title9 = new System.Windows.Forms.DataVisualization.Charting.Title();
                legendCell1.CellType = System.Windows.Forms.DataVisualization.Charting.LegendCellType.SeriesSymbol;
                legendCell1.Name = "Cell1";
                legendCell1.SeriesSymbolSize = new System.Drawing.Size(200, 50);
                legendItem1.Cells.Add(legendCell1);
                legendItem1.ImageStyle = System.Windows.Forms.DataVisualization.Charting.LegendImageStyle.Marker;
                legendItem1.Name = "Last Week";
                legend9.Alignment = System.Drawing.StringAlignment.Center;
                legend9.CustomItems.Add(legendItem1);
                legend9.DockedToChartArea = "ChartArea1";
                legend9.Docking = System.Windows.Forms.DataVisualization.Charting.Docking.Bottom;
                legend9.LegendStyle = System.Windows.Forms.DataVisualization.Charting.LegendStyle.Row;
                legend9.Name = "Second";
                legend9.Position.Auto = false;
                legend9.Position.Height = 5F;
                this.chart1.Legends.Add(legend9);
                title9.Position.Auto = false;
                title9.Position.X = 4F;
                this.chart1.Titles.Add(title9);
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            Legend key = chart1.Legends["Second"];
            var total = new LegendCellColumn { HeaderText = "Total", Text = "#TOTAL{N1}", Name = "Total", HeaderAlignment = System.Drawing.StringAlignment.Near };
            key.CellColumns.Add(total);
            key.CustomItems.Clear();
            key.CustomItems.Add(new LegendItem());
            key.CustomItems[0].Cells.Add(new LegendCell(LegendCellType.Text, "x", System.Drawing.ContentAlignment.MiddleRight));
            key.CustomItems[0].Cells[0].ForeColor = System.Drawing.Color.Red;
            key.HeaderSeparator = LegendSeparatorStyle.Line;
            if (key.Alignment != System.Drawing.StringAlignment.Far)
              key.Alignment = Text.Length > 3 ? System.Drawing.StringAlignment.Far : System.Drawing.StringAlignment.Near;
            chart1.Titles[0].Position.Width = 80;
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("legend9.ElementPosition.Height = 5F;").And.Contain("legend9.Position = global::Hawkynt.NativeForms.Charting.ChartDocking.Bottom;")
        .And.Contain("legend9.Alignment = global::Hawkynt.NativeForms.Charting.ChartAlignment.Center;").And.Contain("legendItem1.Text = \"Last Week\";")
        .And.Contain("legendItem1.SymbolType = global::Hawkynt.NativeForms.Charting.LegendSymbolType.Marker;").And.Contain("legendItem1.BorderWidth = 1;")
        .And.Contain("title9.Position.X = 4F;"));
      Assert.That(all, Does.Not.Contain("StringAlignment"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1098
  [Test]
  public void Given_a_chart_with_views_scroll_bars_and_cursors_Then_they_convert_in_designer_and_code() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                chartArea1.AxisX.ScaleView.Position = 10D;
                chartArea1.AxisX.ScaleView.Size = 30D;
                chartArea1.AxisX.ScrollBar.LineColor = System.Drawing.Color.Black;
                chartArea1.AxisX.ScrollBar.Size = 12D;
                chartArea1.CursorX.IsUserEnabled = true;
                chartArea1.CursorX.IsUserSelectionEnabled = true;
                chartArea1.CursorX.SelectionColor = System.Drawing.SystemColors.Highlight;
                this.chart1.AxisViewChanged += new System.EventHandler<System.Windows.Forms.DataVisualization.Charting.ViewEventArgs>(this.chart1_AxisViewChanged);
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.CursorPositionChanging += (sender, e) => { if (e.Axis.AxisName == AxisName.X) e.NewPosition = 3; };
            chart1.AxisScrollBarClicked += chart1_BarClicked;
            chart1.ChartAreas[0].AxisX.ScaleView.Scroll(ScrollType.LargeIncrement);
            chart1.ChartAreas[0].AxisY.ScaleView.ZoomReset(0);
            chart1.ChartAreas[0].AxisX.ScrollBar.ButtonStyle = ScrollBarButtonStyles.SmallScroll;
            chart1.ChartAreas[0].RecalculateAxesScale();
            if (chart1.ChartAreas[0].AxisX.PixelPositionToValue(20) > chart1.ChartAreas[0].CursorX.Position)
              chart1.ChartAreas[0].CursorX.Position += chart1.ChartAreas[0].CursorX.Interval;
          }

          private void chart1_BarClicked(object sender, ScrollBarEventArgs e) {
            if (e.ButtonType == ScrollBarButtonType.ZoomReset) { e.IsHandled = true; e.ChartArea.AxisY.ScaleView.ZoomReset(0); }
          }

          private void chart1_AxisViewChanged(object sender, ViewEventArgs e) {
            Text = e.NewPosition + " " + e.Axis.ScaleView.ViewMaximum;
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.XAxis.ScaleView.Position = 10D;").And.Contain("chartArea1.CursorX.IsUserEnabled = true;")
        .And.Contain("ChartScrollType.LargeIncrement").And.Contain("e.ChartArea.YAxis.ScaleView.ZoomReset(0);").And.Contain("ChartScrollBarPart.ZoomReset"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
    });
  }

  // #1096, #1098
  [Test]
  public void Given_a_chart_with_styled_points_and_settings_by_name_Then_they_convert_whole() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                series1.BackGradientStyle = System.Windows.Forms.DataVisualization.Charting.GradientStyle.TopBottom;
                series1.BackHatchStyle = System.Windows.Forms.DataVisualization.Charting.ChartHatchStyle.Percent25;
                series1.ShadowOffset = 3;
                series1.CustomProperties = "DrawingStyle=Cylinder, PointWidth=0.6";
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.Series[0]["PieLabelStyle"] = "Outside";
            chart1.Series[0].Points[0]["Exploded"] = "true";
            chart1.Series[0].Points[0].MarkerSize += 2;
            chart1.Series[0].Points[0].LabelBackColor = System.Drawing.Color.White;
            chart1.Series[0].BorderDashStyle = (ChartDashStyle)ChartDashStyle.Parse(typeof(ChartDashStyle), Text);
            if (chart1.Series[0].IsCustomPropertySet("PointWidth")) chart1.Series[0].DeleteCustomProperty("PointWidth");
            chart1.Series[0]["FunnelStyle"] = "YIsWidth";
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("series1.CustomProperties = \"DrawingStyle=Cylinder, PointWidth=0.6\";").And.Contain("chart1.Series[0].Points[0][\"Exploded\"] = \"true\";")
        .And.Contain("ChartHatchStyle.Percent25").And.Contain("ChartNames.Parse<"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item), Is.Empty);
    });
  }

  // #1098
  [TestCase("SeriesChartType.Range", true)]
  [TestCase("SeriesChartType.Radar", true)]
  [TestCase("SeriesChartType.Line", false)]
  [TestCase("(SeriesChartType)System.Enum.Parse(typeof(SeriesChartType), Text)", true)]
  public void Given_a_chart_whose_type_is_filled_Then_it_keeps_the_full_colour(string type, bool isSolid) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", $$"""
        InitializeComponent();
            chart1.Series[0].ChartType = {{type}};
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Files["Report.Designer.cs"].Contains("series1.Options.SolidFill = true;"), Is.EqualTo(isSolid));
    Assert.That(result.Report.Items.Where(static i => i.Detail.StartsWith("The design view", StringComparison.Ordinal)), Is.Empty, "it shows areas and series (#1169)");
  }

  // #1098
  [TestCase("RangeBar", "PointWidth=0.4, DrawSideBySide=false")]
  [TestCase("RangeColumn", "DrawingStyle=Wedge")]
  [TestCase("ThreeLineBreak", "NumberOfLinesInBreak=2, PriceUpColor=White")]
  [TestCase("SplineArea", "LineTension=0.8")]
  [TestCase("SplineRange", "LineTension=0.8")]
  [TestCase("Funnel", "FunnelStyle=YIsWidth, FunnelLabelStyle=Outside, FunnelPointGap=2")]
  [TestCase("Pyramid", "PyramidValueType=Surface, PyramidMinPointHeight=1")]
  [TestCase("Candlestick", "LabelValueType=High")]
  [TestCase("Polar", "PolarDrawingStyle=Marker, AreaDrawingStyle=Polygon, CircularLabelsStyle=Circular")]
  [TestCase("ErrorBar", "ErrorBarSeries=Sales, ErrorBarType=StandardError(2), ErrorBarStyle=UpperError, ErrorBarCenterMarkerStyle=Line")]
  public void Given_a_chart_of_a_type_with_its_settings_Then_both_convert_whole(string type, string settings) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", $$"""
        InitializeComponent();
            chart1.Series[0].ChartType = SeriesChartType.{{type}};
            chart1.Series[0].CustomProperties = "{{settings}}";
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(string.Join("\n", result.Files.Values), Does.Contain($"ChartType.{type};").And.Contain(settings));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item), Is.Empty);
    });
  }

  // #1098
  [TestCase("Funnel", "StageLayout = global::Hawkynt.NativeForms.Charting.ChartStageLayout.Height")]
  [TestCase("Pyramid", "StageLayout = global::Hawkynt.NativeForms.Charting.ChartStageLayout.Height")]
  [TestCase("Stock", "LabelPrice = global::Hawkynt.NativeForms.Charting.ChartPriceValue.Close")]
  [TestCase("PointAndFigure", "UsedHighValue = 0")]
  public void Given_a_series_created_with_its_type_Then_the_defaults_of_the_type_are_kept(string type, string expected) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("SeriesChartType.Line;", $"SeriesChartType.{type};"),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", $$"""
        InitializeComponent();
            chart1.Series.Add(new Series { ChartType = SeriesChartType.{{type}}, Name = "Second" });
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["Report.Designer.cs"], Does.Contain($"series1.Options.{expected};"));
      Assert.That(result.Files["Report.cs"], Does.Contain($"Options = {{ {expected}"));
    });
  }

  // #1098: small members of areas, series, strip lines, legends and the hit test.
  [Test]
  public void Given_a_chart_with_places_common_labels_and_a_hit_test_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.ChartAreas[0].Position = new ElementPosition(25, 10, 68, 85);
            chart1.ChartAreas[0].InnerPlotPosition = new ElementPosition(10, 0, 90, 90);
            chart1.Series[0].Points.Add(34);
            chart1.Series[0].Points.Add(3.5, 4).Label = "x";
            chart1.Series[0].Label = "#PERCENT";
            chart1.Series[0].AxisLabel = "all";
            var strip = new StripLine { TextAlignment = System.Drawing.StringAlignment.Near };
            strip.TextLineAlignment = System.Drawing.StringAlignment.Center;
            strip.TextOrientation = TextOrientation.Rotated90;
            chart1.ChartAreas[0].AxisY.StripLines.Add(strip);
            switch (chart1.HitTest(1, 2).ChartElementType) {
              case ChartElementType.Axis: Text = "axis"; break;
              case ChartElementType.TickMarks: Text = "mark"; break;
              case ChartElementType.Gridlines: Text = "grid"; break;
              case ChartElementType.StripLines: Text = "strip"; break;
              case ChartElementType.PlottingArea: Text = "plot"; break;
              case ChartElementType.LegendArea: Text = "legend"; break;
              case ChartElementType.LegendTitle: Text = "title"; break;
              case ChartElementType.LegendHeader: Text = "header"; break;
              case ChartElementType.ScrollBarLargeDecrement: Text = "page"; break;
              case ChartElementType.ScrollBarZoomReset: Text = "reset"; break;
            }
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files["Report.cs"], Does.Contain("ChartAlignment.Near").And.Contain(".LineAlignment = ").And.Contain("ChartHitTestElement.StripLines"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    });
  }

  // #1098: where axes run, what they leave out, and areas in line.
  [Test]
  public void Given_a_chart_with_crossing_and_broken_axes_and_aligned_areas_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            var main = chart1.ChartAreas[0];
            main.AxisX.Crossing = double.MaxValue;
            main.AxisX.IsMarksNextToAxis = false;
            main.AxisX.ArrowStyle = AxisArrowStyle.SharpTriangle;
            main.AxisX.IntervalAutoMode = IntervalAutoMode.VariableCount;
            main.AxisY.IsInterlaced = true;
            main.AxisY.InterlacedColor = System.Drawing.Color.Beige;
            main.AxisY.LogarithmBase = 2;
            main.AxisY.ScaleBreakStyle.Enabled = true;
            main.AxisY.ScaleBreakStyle.BreakLineStyle = (BreakLineStyle)BreakLineStyle.Parse(typeof(BreakLineStyle), "Wave");
            main.AxisY.ScaleBreakStyle.StartFromZero = StartFromZero.No;
            main.AxisY.ScaleBreakStyle.LineDashStyle = ChartDashStyle.Dash;
            var second = new ChartArea("Volume") { AlignWithChartArea = "ChartArea1", AlignmentStyle = AreaAlignmentStyles.PlotPosition | AreaAlignmentStyles.Cursor };
            second.AlignmentOrientation = AreaAlignmentOrientations.All;
            chart1.ChartAreas.Add(second);
            chart1.ResetAutoValues();
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
  }

  [Test]
  public void Given_a_chart_with_annotations_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                System.Windows.Forms.DataVisualization.Charting.CalloutAnnotation calloutAnnotation1 = new System.Windows.Forms.DataVisualization.Charting.CalloutAnnotation();
                calloutAnnotation1.AnchorDataPointName = "Sales\\r0";
                calloutAnnotation1.CalloutStyle = System.Windows.Forms.DataVisualization.Charting.CalloutStyle.Cloud;
                calloutAnnotation1.YAxisName = "ChartArea1\\rY";
                calloutAnnotation1.Font = new System.Drawing.Font("Arial", 9F);
                calloutAnnotation1.Name = "Callout1";
                calloutAnnotation1.Text = "Here";
                this.chart1.Annotations.Add(calloutAnnotation1);
                this.chart1.AnnotationPositionChanging += new System.EventHandler<System.Windows.Forms.DataVisualization.Charting.AnnotationPositionChangingEventArgs>(this.chart1_Moving);
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            var line = new LineAnnotation { IsInfinitive = true, EndCap = LineAnchorCapStyle.Arrow, LineDashStyle = ChartDashStyle.Dash };
            line.AxisX = chart1.ChartAreas[0].AxisX;
            line.SetAnchor(chart1.Series[0].Points[0], chart1.Series[0].Points[1]);
            chart1.Annotations.Add(line);
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            path.AddPolygon(new[] { new System.Drawing.PointF(0, 0), new System.Drawing.PointF(100, 0), new System.Drawing.PointF(50, 100) });
            var star = new AnnotationGroup();
            PolygonAnnotation shape = new PolygonAnnotation { Name = "Star" };
            shape.GraphicsPath = path;
            shape.GraphicsPathPoints.Add(new AnnotationPathPoint(5, 5));
            star.Annotations.Add(shape);
            star.Annotations["Star"].BackColor = System.Drawing.Color.Yellow;
            chart1.Annotations.Add(star);
            ((CalloutAnnotation)chart1.Annotations["Callout1"]).CalloutAnchorCap = LineAnchorCapStyle.Round;
            chart1.Annotations[0].TextStyle = TextStyle.Emboss;
            if (chart1.HitTest(1, 1).ChartElementType == ChartElementType.Annotation) chart1.Annotations[0].BringToFront();
        """).Replace("public Report()", "private void chart1_Moving(object sender, AnnotationPositionChangingEventArgs e) { Annotation moved = e.Annotation; e.NewLocationX = e.NewPosition.X + 1; moved.LineWidth = 2; } public Report()"),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("shape.SetPath(path.PathPoints, path.PathTypes);").And.Contain("ChartAnnotationGroup").And.Contain("IsInfinite = true"));
  }

  // #1098: saved and printed charts; the encoders of GDI+ image formats are the compatibility package's.
  [Test]
  public void Given_a_chart_that_is_saved_and_printed_Then_it_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            ChartImageFormat format = Text.EndsWith("png") ? ChartImageFormat.Png : ChartImageFormat.Tiff;
            chart1.SaveImage(Text, format);
            chart1.SaveImage(System.IO.Stream.Null, System.Drawing.Imaging.ImageFormat.Bmp);
            chart1.Printing.PrintDocument.DefaultPageSettings.Landscape = true;
            chart1.Printing.PrintDocument.PrintPage += new System.Drawing.Printing.PrintPageEventHandler(this.OnPage);
            chart1.Printing.PrintDocument.PrintPage += this.OnTitledPage;
            chart1.Printing.PageSetup();
            chart1.Printing.PrintPreview();
            chart1.Printing.Print(true);
        """).Replace("public Report()", """
        private void OnPage(object sender, System.Drawing.Printing.PrintPageEventArgs ev) {
            System.Drawing.Rectangle place = new System.Drawing.Rectangle(ev.MarginBounds.X, ev.MarginBounds.Y, chart1.Width, chart1.Height);
            chart1.Printing.PrintPaint(ev.Graphics, place);
        }
        private void OnTitledPage(object sender, System.Drawing.Printing.PrintPageEventArgs ev) {
            System.Drawing.Font font = new System.Drawing.Font("Times New Roman", 16);
            System.Drawing.SizeF size = ev.Graphics.MeasureString("Sales", font);
            ev.Graphics.DrawString("Sales", font, System.Drawing.Brushes.Black, ev.MarginBounds);
            chart1.Printing.PrintPaint(ev.Graphics, new System.Drawing.Rectangle(ev.MarginBounds.X, (int)size.Height, chart1.Width, chart1.Height));
            using (System.Drawing.Bitmap picture = new System.Drawing.Bitmap(300, 200))
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(picture))
                chart1.Printing.PrintPaint(g, new System.Drawing.Rectangle(0, 0, 300, 200));
        }
        public Report()
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("chart1.SaveImage(System.IO.Stream.Null, (__picture, __stream) => __picture.Save(__stream, ").And.Contain("PrintPaint(ev.Graphics, place)").And.Contain("PrintPaint(g.Surface, "));
  }

  // #1098: what Microsoft's chart samples use here and there.
  [Test]
  public void Given_a_chart_with_seldom_used_members_Then_it_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.BeginInit();
            chart1.AntiAliasing = (AntiAliasingStyles)System.Enum.Parse(typeof(AntiAliasingStyles), this.Text, true);
            chart1.BorderColor = System.Drawing.Color.Red;
            chart1.BorderWidth = 2;
            chart1.BorderDashStyle = ChartDashStyle.Dash;
            foreach (Series each in chart1.Series) {
              each.BorderWidth = 3;
              if (each.Enabled)
                each.Palette = ChartColorPalette.Fire;
            }
            foreach (var zone in chart1.ChartAreas)
              zone.AxisX.IsReversed = true;
            chart1.ChartAreas[0].AxisY.RoundAxisValues();
            chart1.ChartAreas[0].IsSameFontSizeForAllAxes = true;
            chart1.ChartAreas[0].AxisX.LineDashStyle = ChartDashStyle.Dot;
            chart1.ChartAreas[0].AxisX.ToolTip = "Months";
            chart1.Series[0].LegendToolTip = chart1.Series[0].LabelToolTip = "#VALY";
            DataPoint point = new DataPoint(chart1.Series[0]);
            point.IsVisibleInLegend = false;
            float right = chart1.ChartAreas[0].Position.Right + chart1.ChartAreas[0].Position.Size.Width;
            var align = (System.Drawing.StringAlignment)System.Enum.Parse(typeof(System.Drawing.StringAlignment), "Far", true);
            chart1.Legends[0].Alignment = align;
            float size = chart1.Legends[0].Font.SizeInPoints;
            this.Text = this.chart1.Legends[0].Font.Name;
            chart1.Series[0].ChartType = (SeriesChartType) System.Enum.Parse( typeof(SeriesChartType), Text.Trim(), true );
            MarkerStyle mark;
            if (System.Enum.TryParse<MarkerStyle>("Star5", out mark)) chart1.Series[0].MarkerStyle = mark;
            chart1.Series[0].Points[0].YValues[0] = 1;
            PolygonAnnotation star = new PolygonAnnotation();
            System.Drawing.PointF[] corners = new System.Drawing.PointF[3];
            corners[1].X = 100;
            star.GraphicsPath.AddPolygon(corners);
            if (size > 100) star.GraphicsPath.AddLine(0, 0, 100, 100);
            star.GraphicsPath.Reset();
            System.Drawing.Font title = chart1.ChartAreas[0].AxisX.TitleFont;
            System.Drawing.Brush text = new System.Drawing.SolidBrush(chart1.ChartAreas[0].AxisX.LabelStyle.ForeColor);
            System.Drawing.Brush swatch = new System.Drawing.SolidBrush(chart1.Series[0].Color);
            bool isPlain = chart1.Series[0].Color.IsEmpty;
            Series late = chart1.Series.Add("Late");
            chart1.ChartAreas.Add("Lower").AxisX.Title = "Hours";
            chart1.Titles.Add("Sales of " + 2020);
            chart1.EndInit();
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("each.LineWidth = 3").And.Contain("SolidBrush((chart1.ChartAreas[0].XAxis.LabelStyle.ForeColor.IsEmpty ? global::System.Drawing.Color.Black : chart1.ChartAreas[0].XAxis.LabelStyle.ForeColor))").And.Contain("SolidBrush(chart1.Series[0].EffectiveColor)").And.Contain("chart1.Series[0].Color.IsEmpty")
      .And.Contain("late = chart1.Series.Append(new global::Hawkynt.NativeForms.Charting.ChartSeries(\"Late\") { LineWidth = 1, ").And.Contain("chart1.ChartAreas.Append(new global::Hawkynt.NativeForms.Charting.ChartArea(\"Lower\") { XAxis = { MajorGrid = { Enabled = true } } }).XAxis.Title")
      .And.Contain("chart1.Titles.Add(new global::Hawkynt.NativeForms.Charting.ChartTitle(\"Sales of \" + 2020));").And.Contain("star.AddPath(__path.PathPoints, __path.PathTypes);").And.Contain("__path.PathTypes, true);").And.Contain("star.PathPoints.Clear();")
      .And.Contain("Charting.ChartNames.Parse<global::Hawkynt.NativeForms.Charting.ChartType>(Text.Trim(), true)").And.Contain("ChartNames.TryParse<global::Hawkynt.NativeForms.Charting.ChartMarkerStyle>(\"Star5\", out mark)").And.Contain("each.Visible").And.Contain("chart1.BorderlineWidth = 2").And.Not.Contain("AntiAliasing").And.Not.Contain("chart1.EndInit"));
  }

  // A font set to null is the parent's again, and TreeNodeCollection.Add told the index.
  [Test]
  public void Given_a_font_reset_and_the_index_of_an_added_node_Then_both_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Page.Designer.cs"] = """
        namespace Shop;
        partial class Page {
          private System.Windows.Forms.Panel panel1;
          private System.Windows.Forms.TreeView tree;
          private void InitializeComponent() {
            this.panel1 = new System.Windows.Forms.Panel();
            this.tree = new System.Windows.Forms.TreeView();
            this.panel1.Font = null;
            this.panel1.Name = "panel1";
            this.Controls.Add(this.panel1);
            this.Controls.Add(this.tree);
          }
        }
        """,
      ["Page.cs"] = """
        using System.Windows.Forms;
        namespace Shop;
        public partial class Page : Form {
          public Page() {
            InitializeComponent();
            int index = tree.Nodes.Add(new TreeNode("a"));
            index = tree.Nodes[index].Nodes.Add(new TreeNode("b"));
            tree.Nodes.Add(new TreeNode("c"));
            panel1.Font = null;
            this.Font = null;
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Files["Page.cs"], Does.Contain("panel1.ResetFont();").And.Contain("this.ResetFont();").And.Contain("Add(new TreeNode(\"b\")).Index;").And.Contain("Add(new TreeNode(\"c\"));"));
    Assert.That(result.Files["Page.Designer.cs"], Does.Not.Contain("Font"));
  }

  // #1098: points sorted, filled, filtered and grouped, and their statistics.
  [Test]
  public void Given_a_chart_whose_points_are_manipulated_Then_it_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.Series[0].Sort(PointSortOrder.Descending, "X");
            chart1.Series[0].Sort(new DataPointComparer(chart1.Series[0], PointSortOrder.Ascending, "Y"));
            chart1.DataManipulator.Sort(PointSortOrder.Ascending, "X", "Sales");
            DataManipulator data = chart1.DataManipulator;
            data.FilterMatchedPoints = false;
            data.FilterSetEmptyPoints = true;
            data.Sort(PointSortOrder.Descending, chart1.Series[0]);
            data.InsertEmptyPoints(1, IntervalType.Days, "Sales");
            data.Filter(CompareMethod.LessThanOrEqualTo, 5, "Sales", "Few", "Y");
            data.Filter(DateRangeType.DayOfWeek, "0,6", chart1.Series[0]);
            data.FilterTopN(3, "Sales", "Top");
            data.Group("AVE,X:CENTER", 1, IntervalType.Weeks, "Sales", "Weeks");
            data.GroupByAxisLabel("SUM", "Sales");
            data.CopySeriesValues("Sales:Y", "Copy:Y");
            double mean = chart1.DataManipulator.Statistics.Mean("Sales") + data.Statistics.Variance("Sales", true);
        """),
      ["Odd.cs"] = """
        using System.Windows.Forms.DataVisualization.Charting;
        namespace Shop {
          public class Odd : IDataPointFilter {
            public bool FilterDataPoint(DataPoint point, Series series, int pointIndex) { return pointIndex % 2 == 1; }
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("ChartPointSortOrder.Descending").And.Contain("ChartCompareMethod.LessThanOrEqualTo").And.Contain("ChartIntervalType.Weeks"));
    Assert.That(result.Files["Odd.cs"], Does.Contain("IChartPointFilter"));
  }

  // #1098: charts saved to and loaded from XML, whole or in part, and templates.
  [Test]
  public void Given_a_chart_that_is_saved_as_xml_Then_it_converts_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            var memory = new System.IO.MemoryStream();
            chart1.Serializer.Content = SerializationContents.Data;
            chart1.Serializer.SerializableContent += ",*.ChartType,*.Title";
            chart1.Serializer.NonSerializableContent = "*.Size";
            chart1.Serializer.Save(memory);
            Chart other = new Chart();
            other.Serializer.IsResetWhenLoading = false;
            other.Serializer.Load(memory);
            ChartSerializer files = other.Serializer;
            files.Content = SerializationContents.Appearance | SerializationContents.Data;
            files.Format = SerializationFormat.Xml;
            files.Reset();
            other.LoadTemplate("SkyBlue.xml");
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("ChartSerializationContents.Data").And.Contain("ChartSerializer files").And.Contain("other.LoadTemplate(\"SkyBlue.xml\")"));
  }

  // #1098: GDI+ drawing over the parts of a chart, tips of the application's own, points found and copied, items in order.
  [Test]
  public void Given_a_chart_with_paint_and_tip_handlers_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                this.chart1.PostPaint += new System.EventHandler<System.Windows.Forms.DataVisualization.Charting.ChartPaintEventArgs>(this.chart1_PostPaint);
                this.chart1.GetToolTipText += new System.EventHandler<System.Windows.Forms.DataVisualization.Charting.ToolTipEventArgs>(this.chart1_Tip);
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            DataPoint most = chart1.Series[0].Points.FindMaxByValue();
            chart1.Series[0].Points.Add(most.Clone());
            chart1.Legends[0].LegendItemOrder = LegendItemOrder.ReversedSeriesOrder;
            if (Text.Length > 3)
                chart1.AntiAliasing = AntiAliasingStyles.All;
            else
                chart1.AntiAliasing = AntiAliasingStyles.Graphics;
            double at = chart1.ChartAreas[0].AxisY.GetPosition(most.YValues[0]);
        """).Replace("public Report()", """
        private void chart1_Tip(object sender, System.Windows.Forms.DataVisualization.Charting.ToolTipEventArgs e) {
            if (e.HitTestResult.ChartElementType == ChartElementType.Axis) e.Text = e.HitTestResult.Axis.Name + e.X;
        }
        private void Mark(ChartGraphics on, System.Drawing.PointF at) {
            on.Graphics.DrawEllipse(System.Drawing.Pens.Red, at.X, at.Y, 5, 5);
        }
        private void chart1_PostPaint(object sender, ChartPaintEventArgs e) {
            Mark(e.ChartGraphics, e.ChartGraphics.GetAbsolutePoint(new System.Drawing.PointF(50, 50)));
            if (e.ChartElement is ChartArea) {
                ChartArea area = (ChartArea)e.ChartElement;
                System.Drawing.RectangleF rect = e.ChartGraphics.GetAbsoluteRectangle(area.Position.ToRectangleF());
                System.Drawing.SizeF size = e.ChartGraphics.GetRelativeSize(e.ChartGraphics.Graphics.MeasureString("Total", Font));
                rect.X = (float)e.ChartGraphics.GetPositionFromAxis("ChartArea1", AxisName.X, 1) + size.Width;
                e.ChartGraphics.Graphics.DrawRectangle(new System.Drawing.Pen(System.Drawing.Color.Red), rect.X, rect.Y, rect.Width, rect.Height);
            }
        }
        public Report()
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
    Assert.That(result.Files["Report.cs"], Does.Contain("LegendItemOrder.SameAsSeriesOrder").And.Contain("using var __graphics = new global::Hawkynt.NativeForms.WinForms.Drawing.Graphics(e.ChartGraphics.Graphics);").And.Not.Contain("AntiAliasing"));
  }

  // #1096, #1098: images by name or path, on surfaces, as markers, in legends and as annotations, and patterns of surfaces.
  [Test]
  public void Given_a_chart_with_images_Then_they_convert_and_compile() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                System.Windows.Forms.DataVisualization.Charting.LegendItem item1 = new System.Windows.Forms.DataVisualization.Charting.LegendItem();
                System.Windows.Forms.DataVisualization.Charting.LegendCell cell1 = new System.Windows.Forms.DataVisualization.Charting.LegendCell();
                cell1.CellType = System.Windows.Forms.DataVisualization.Charting.LegendCellType.Image;
                cell1.Image = "arrow.png";
                cell1.ImageSize = new System.Drawing.Size(150, 100);
                cell1.ImageTransparentColor = System.Drawing.Color.Red;
                item1.Cells.Add(cell1);
                legend1.CustomItems.Add(item1);
                chartArea1.BackHatchStyle = System.Windows.Forms.DataVisualization.Charting.ChartHatchStyle.Cross;
                chartArea1.BackImageAlignment = System.Windows.Forms.DataVisualization.Charting.ChartImageAlignmentStyle.Center;
                chartArea1.BackImageWrapMode = System.Windows.Forms.DataVisualization.Charting.ChartImageWrapMode.Unscaled;
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.Series[0].SmartLabelStyle.Enabled = true;
            chart1.Series[0].SmartLabelStyle.CalloutStyle = LabelCalloutStyle.Box;
            chart1.Series[0].SmartLabelStyle.AllowOutsidePlotArea = (LabelOutsidePlotAreaStyle)System.Enum.Parse(typeof(LabelOutsidePlotAreaStyle), "Partial");
            chart1.Series[0].SmartLabelStyle.MovingDirection = LabelAlignmentStyles.Top | LabelAlignmentStyles.Bottom;
            chart1.Series[0].EmptyPointStyle.Color = System.Drawing.Color.Gray;
            chart1.Series[0].EmptyPointStyle.CustomProperties = "EmptyPointValue=Zero";
            chart1.Images.Add(new NamedImage("Logo", new System.Drawing.Bitmap(20, 10)));
            chart1.BackImage = "Logo";
            chart1.BackImageTransparentColor = System.Drawing.Color.Red;
            chart1.BackImageWrapMode = (ChartImageWrapMode)System.Enum.Parse(typeof(ChartImageWrapMode), "TileFlipX");
            chart1.Series[0].MarkerImage = "Logo";
            chart1.Series[0].Points[0].BackImage = "Logo";
            chart1.Series[0].Points[0].MarkerImageTransparentColor = System.Drawing.Color.White;
            ImageAnnotation annotation = new ImageAnnotation();
            annotation.Image = "Logo";
            annotation.ImageWrapMode = ChartImageWrapMode.Unscaled;
            chart1.Annotations.Add(annotation);
            LegendItem legendItem = new LegendItem("Split", System.Drawing.Color.Red, "");
            legendItem.MarkerImage = "Logo";
            chart1.Legends[0].CustomItems.Add(legendItem);
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => i.Item + ": " + i.Detail), Is.Empty);
  }

  // #1098: a solution's own type in a namespace below System.Windows.Forms is none of the framework's.
  [Test]
  public void Given_a_nested_type_declared_below_the_Windows_Forms_namespace_Then_it_keeps_its_name() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Band.cs"] = "namespace System.Windows.Forms.DataVisualization.Charting.Utilities { public class Band { public enum Kind { Top, Bottom } public Kind Type; } }",
      ["Use.cs"] = "using System.Windows.Forms; namespace System.Windows.Forms.DataVisualization.Charting.Utilities { class Use { Band.Kind Of(Band b) => b.Type == Band.Kind.Top ? Band.Kind.Bottom : b.Type; } }",
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Files["Use.cs"], Does.Contain("Band.Kind Of(Band b) => b.Type == Band.Kind.Top ? Band.Kind.Bottom : b.Type"));
  }

  // #1096
  [TestCase("Funnel")]
  [TestCase("Pyramid")]
  public void Given_a_funnel_in_a_3D_area_Then_it_and_its_settings_convert_whole(string type) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("SeriesChartType.Line;", $"SeriesChartType.{type};"),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", $$"""
        InitializeComponent();
            chart1.ChartAreas[0].Area3DStyle.Enable3D = true;
            chart1.Series[0]["{{type}}3DRotationAngle"] = "7";
            chart1.Series[0].CustomProperties = "PyramidPointGap=2, {{type}}3DDrawingStyle=CircularBase";
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.Fallback).Select(static i => i.Item), Is.Empty);
  }

  // #1096: depth, turn and walls of an area, and places in its space.
  [Test]
  public void Given_a_chart_with_3D_settings_Then_they_convert_whole() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner.Replace("chartArea1.Name = \"ChartArea1\";", """
                chartArea1.Area3DStyle.Enable3D = false;
                chartArea1.Area3DStyle.Inclination = 38;
                chartArea1.Area3DStyle.LightStyle = System.Windows.Forms.DataVisualization.Charting.LightStyle.Realistic;
                series1.YValuesPerPoint = 2;
                chartArea1.Name = "ChartArea1";
        """),
      ["Report.cs"] = ChartCode.Replace("InitializeComponent();", """
        InitializeComponent();
            chart1.ChartAreas["ChartArea1"].Area3DStyle.Rotation = 20;
            chart1.ChartAreas[0].Area3DStyle.Enable3D = Text.Contains("3-D");
            if (chart1.ChartAreas[0].Area3DStyle.Enable3D) chart1.ChartAreas[0].Area3DStyle.Rotation += 10;
            chart1.Series[0].YValuesPerPoint = 4;
            var space = chart1.ChartAreas[0];
            float front = space.GetSeriesZPosition(chart1.Series[0]) + space.GetSeriesDepth(chart1.Series[0]) / 2;
            var corners = new System.Windows.Forms.DataVisualization.Charting.Point3D[] { new System.Windows.Forms.DataVisualization.Charting.Point3D(10, 20, front) };
            space.TransformPoints(corners);
            Text = corners[0].PointF.ToString() + corners[0].Z;
        """),
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    var all = string.Join("\n", result.Files.Values);
    var losses = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.Fallback).ToList();
    Assert.Multiple(() => {
      Assert.That(all, Does.Contain("chartArea1.Area3DStyle.Inclination = 38;").And.Contain("Hawkynt.NativeForms.Charting.ChartLightStyle.Realistic")
        .And.Contain("Area3DStyle.Rotation = 20;").And.Contain("Area3DStyle.Rotation += 10;").And.Contain("ChartPoint3D(10, 20, front)").And.Contain("space.TransformPoints(corners)"));
      Assert.That(all, Does.Contain("series1.YValuesPerPoint = 2;").And.Contain("chart1.Series[0].YValuesPerPoint = 4;"));
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => $"{i.File} {i.Line} {i.Item}: {i.Detail}"), Is.Empty);
      Assert.That(losses.Select(static i => i.Item), Is.Empty);
    });
  }

  [Test]
  public void DataVisualization_chart_converts_to_the_charting_package_and_reopens() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Report.Designer.cs"] = ChartDesigner,
      ["Report.cs"] = ChartCode,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Report.Designer.cs"];
    var code = result.Files["Report.cs"];
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.UsesCharting, Is.True);
      Assert.That(converted, Does.Contain("this.chart1 = new Hawkynt.NativeForms.Charting.Chart();").Or.Contain("this.chart1 = new global::Hawkynt.NativeForms.Charting.Chart();"));
      Assert.That(converted, Does.Contain(".XAxis.Title = \"Month\";"));
      Assert.That(converted, Does.Contain(".YAxis.Inverted = true;"));
      Assert.That(converted, Does.Contain(".LineWidth = 3;"));
      Assert.That(converted, Does.Contain(".ColorPalette = "));
      Assert.That(converted, Does.Contain("ChartColorPalette.Pastel"));
      Assert.That(converted, Does.Not.Contain("BrightPastel"), "the designer sets the palette itself");
      Assert.That(converted, Does.Contain("this.chart1.ChartType = global::Hawkynt.NativeForms.Charting.ChartType.Column;"));
      Assert.That(converted, Does.Contain("this.chart1.ShowLegend = false;"));
      Assert.That(converted, Does.Contain("series1.MarkerSize = 5;"));
      Assert.That(converted, Does.Not.Contain("series1.LineWidth = 1;"), "the designer sets the width itself");
      Assert.That(converted, Does.Contain("chartArea1.XAxis.MajorGrid.Enabled = true;"));
      Assert.That(converted, Does.Contain("ChartDocking.Bottom"));
      Assert.That(converted, Does.Contain("chartArea1.Position.Height = 80F;"));
      Assert.That(converted, Does.Contain(".YAxis.StripLines.Add(stripLine1);"));
      Assert.That(code, Does.Contain("ChartType.Funnel"));
      Assert.That(code, Does.Contain(".YAxis.StripLines.Add(new global::Hawkynt.NativeForms.Charting.ChartStripLine { Interval = 10, StripWidth = 5 });"));
      Assert.That(converted, Does.Not.Contain("DataVisualization"));
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.Charting;"));
      Assert.That(code, Does.Contain("ScaleType"));
      Assert.That(code, Does.Contain("XAxis.MajorGrid.Enabled = false;"));
      Assert.That(code, Does.Contain("ChartSeries(\"Costs\") { LineWidth = 1, MarkerStyle = global::Hawkynt.NativeForms.Charting.ChartMarkerStyle.None, MarkerSize = 5, ChartType = "));
      Assert.That(code, Does.Contain("new ChartArea() { XAxis = { MajorGrid = { Enabled = true } } };"));
      Assert.That(code, Does.Not.Contain("DataVisualization"));
    });
    var doc = DesignDocument.Parse(converted);
    Assert.That(doc.Diagnostics.Where(d => d.IsError), Is.Empty, converted);
    Assert.That(doc.Write(), Is.EqualTo(converted));
  }

  [Test]
  public void Given_a_tool_strip_with_layout_merge_and_item_appearance_Then_every_member_maps_and_the_designer_replays_them() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shell.Designer.cs"] = """
        namespace Store;
        partial class Shell {
          private void InitializeComponent() {
            this.bar = new System.Windows.Forms.ToolStrip();
            this.save = new System.Windows.Forms.ToolStripButton();
            this.help = new System.Windows.Forms.ToolStripButton();
            this.SuspendLayout();
            this.bar.AllowItemReorder = true;
            this.bar.AllowMerge = false;
            this.bar.CanOverflow = false;
            this.bar.GripMargin = new System.Windows.Forms.Padding(3);
            this.bar.GripStyle = System.Windows.Forms.ToolStripGripStyle.Visible;
            this.bar.ImageScalingSize = new System.Drawing.Size(24, 24);
            this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.save, this.help });
            this.bar.LayoutStyle = System.Windows.Forms.ToolStripLayoutStyle.Flow;
            this.bar.RenderMode = System.Windows.Forms.ToolStripRenderMode.System;
            this.bar.ShowItemToolTips = false;
            this.bar.Stretch = true;
            this.bar.TextDirection = System.Windows.Forms.ToolStripTextDirection.Vertical90;
            this.bar.ItemClicked += new System.Windows.Forms.ToolStripItemClickedEventHandler(this.BarClicked);
            this.bar.ItemAdded += new System.Windows.Forms.ToolStripItemEventHandler(this.BarChanged);
            this.bar.LayoutCompleted += new System.EventHandler(this.Laid);
            this.save.AccessibleName = "Save file";
            this.save.AutoToolTip = false;
            this.save.BackColor = System.Drawing.Color.Yellow;
            this.save.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.save.DoubleClickEnabled = true;
            this.save.ImageAlign = System.Drawing.ContentAlignment.TopLeft;
            this.save.ImageScaling = System.Windows.Forms.ToolStripItemImageScaling.None;
            this.save.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.save.Margin = new System.Windows.Forms.Padding(1, 2, 3, 4);
            this.save.MergeAction = System.Windows.Forms.MergeAction.Insert;
            this.save.MergeIndex = 2;
            this.save.Name = "save";
            this.save.Overflow = System.Windows.Forms.ToolStripItemOverflow.Always;
            this.save.Text = "Save";
            this.save.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageAboveText;
            this.save.MouseHover += new System.EventHandler(this.Hovered);
            this.save.MouseDown += new System.Windows.Forms.MouseEventHandler(this.Pressed);
            this.help.Alignment = System.Windows.Forms.ToolStripItemAlignment.Right;
            this.help.Name = "help";
            this.help.Text = "Help";
            this.help.TextDirection = System.Windows.Forms.ToolStripTextDirection.Horizontal;
            this.Controls.Add(this.bar);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.ToolStrip bar;
          private System.Windows.Forms.ToolStripButton save;
          private System.Windows.Forms.ToolStripButton help;
        }
        """,
      ["Shell.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Shell : Form {
          public Shell() { InitializeComponent(); }
          private void BarClicked(object sender, ToolStripItemClickedEventArgs e) { _ = e.ClickedItem; }
          private void BarChanged(object sender, ToolStripItemEventArgs e) { _ = e.Item; }
          private void Laid(object sender, EventArgs e) {}
          private void Hovered(object sender, EventArgs e) {}
          private void Pressed(object sender, MouseEventArgs e) { _ = e.X; }
          public void MergeWith(ToolStrip child) { ToolStripManager.Merge(child, bar); ToolStripManager.RevertMerge(bar); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var converted = result.Files["Shell.Designer.cs"];
    Compile(result.Files);

    Assert.That(converted.Split('\n').Select(l => l.TrimStart()), Has.None.StartsWith("#if"), converted);

    var scene = DesignScene.Build(DesignDocument.Parse(converted), ToolkitCatalog.Catalog);
    var bar = (ToolStrip)scene.Find("bar")!;
    var save = (ToolStripButton)bar.Items[0];
    var help = (ToolStripButton)bar.Items[1];
    Assert.Multiple(() => {
      Assert.That((bar.AllowItemReorder, bar.AllowMerge, bar.CanOverflow, bar.ShowItemToolTips, bar.Stretch), Is.EqualTo((true, false, false, false, true)));
      Assert.That((bar.GripStyle, bar.GripMargin), Is.EqualTo((ToolStripGripStyle.Visible, new Padding(3))));
      Assert.That(bar.ImageScalingSize, Is.EqualTo(new Size(24, 24)));
      Assert.That((bar.LayoutStyle, bar.RenderMode, bar.TextDirection), Is.EqualTo((ToolStripLayoutStyle.Flow, ToolStripRenderMode.System, ToolStripTextDirection.Vertical90)));
      Assert.That((save.Name, save.AccessibleName, save.AutoToolTip, save.DoubleClickEnabled), Is.EqualTo(("save", "Save file", false, true)));
      Assert.That((save.BackColor, save.ImageTransparentColor), Is.EqualTo((Color.Yellow, Color.Magenta)));
      Assert.That((save.DisplayStyle, save.ImageScaling, save.Overflow), Is.EqualTo((ToolStripItemDisplayStyle.Text, ToolStripItemImageScaling.None, ToolStripItemOverflow.Always)));
      Assert.That((save.ImageAlign, save.TextImageRelation), Is.EqualTo((Hawkynt.NativeForms.Drawing.ContentAlignment.TopLeft, Hawkynt.NativeForms.Drawing.TextImageRelation.ImageAboveText)));
      Assert.That(save.Margin, Is.EqualTo(new Padding(1, 2, 3, 4)));
      Assert.That((save.MergeAction, save.MergeIndex), Is.EqualTo((MergeAction.Insert, 2)));
      Assert.That((help.Alignment, help.TextDirection), Is.EqualTo((ToolStripItemAlignment.Right, ToolStripTextDirection.Horizontal)));
      Assert.That(bar.Items["help"], Is.SameAs(help));
    });
  }

  [Test]
  public void Given_tree_nodes_the_designer_names_Then_their_keys_carry_over_and_code_behind_finds_them_by_key() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Explorer.Designer.cs"] = """
        namespace Store;
        partial class Explorer {
          private void InitializeComponent() {
            System.Windows.Forms.TreeNode treeNode1 = new System.Windows.Forms.TreeNode("Leaf");
            this.tree = new System.Windows.Forms.TreeView();
            this.SuspendLayout();
            treeNode1.Name = "leaf";
            treeNode1.Text = "Leaf";
            this.tree.Nodes.AddRange(new System.Windows.Forms.TreeNode[] { treeNode1 });
            this.Controls.Add(this.tree);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TreeView tree;
        }
        """,
      ["Explorer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Explorer : Form {
          public Explorer() { InitializeComponent(); }
          private void Rename() {
            var leaf = tree.Nodes["leaf"];
            if (tree.Nodes.ContainsKey("leaf") && tree.Nodes.Find("leaf", true).Length == 1)
              Text = leaf.Name + tree.Nodes.IndexOfKey("leaf");
            tree.Nodes.Add("next", "Next", 1, 2);
            tree.Nodes.RemoveByKey("stale");
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files["Explorer.Designer.cs"], Does.Not.Contain("WINFORMS_ORIGINAL").And.Contain("treeNode1.Name = \"leaf\";"), result.Files["Explorer.Designer.cs"]);
      Assert.That(result.Files["Explorer.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"), result.Files["Explorer.cs"]);
    });
  }

  [Test]
  public void Given_nested_tree_nodes_with_images_the_designer_writes_Then_they_compile_with_nothing_to_check() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Explorer.Designer.cs"] = """
        namespace Store;
        partial class Explorer {
          private void InitializeComponent() {
            System.Windows.Forms.TreeNode treeNode1 = new System.Windows.Forms.TreeNode("Leaf", 1, 2);
            System.Windows.Forms.TreeNode treeNode2 = new System.Windows.Forms.TreeNode("Folder", new System.Windows.Forms.TreeNode[] {
            treeNode1});
            System.Windows.Forms.TreeNode treeNode3 = new System.Windows.Forms.TreeNode("Root", 0, 0, new System.Windows.Forms.TreeNode[] {
            treeNode2});
            this.tree = new System.Windows.Forms.TreeView();
            this.SuspendLayout();
            this.tree.Nodes.AddRange(new System.Windows.Forms.TreeNode[] { treeNode3 });
            this.Controls.Add(this.tree);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TreeView tree;
        }
        """,
      ["Explorer.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Explorer : Form {
          public Explorer() { InitializeComponent(); }
          private void More() { tree.Nodes.Add(new TreeNode("Extra", 3, 4, new[] { new TreeNode("Child", new TreeNode[0]) })); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(static i => i.Item.StartsWith("CS", StringComparison.Ordinal)).Select(static i => i.Detail), Is.Empty);
    });
  }

  [Test]
  public void Given_check_states_the_designer_sets_on_a_checked_list_Then_they_and_a_three_state_handler_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Options.Designer.cs"] = """
        namespace Store;
        partial class Options {
          private void InitializeComponent() {
            this.choices = new System.Windows.Forms.CheckedListBox();
            this.SuspendLayout();
            this.choices.Items.AddRange(new object[] { "One", "Two", "Three" });
            this.choices.SetItemCheckState(0, System.Windows.Forms.CheckState.Checked);
            this.choices.SetItemCheckState(1, System.Windows.Forms.CheckState.Indeterminate);
            this.choices.Name = "choices";
            this.Controls.Add(this.choices);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.CheckedListBox choices;
        }
        """,
      ["Options.cs"] = """
        using System.Windows.Forms;
        namespace Store;
        public partial class Options : Form {
          public Options() {
            InitializeComponent();
            choices.ItemCheck += (s, e) => { if (e.NewValue == CheckState.Indeterminate) e.NewValue = CheckState.Checked; };
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
      Assert.That(result.Files["Options.Designer.cs"], Does.Contain("this.choices.SetItemCheckState(1, global::Hawkynt.NativeForms.CheckState.Indeterminate);"));
    });
  }

  internal static void Compile(IReadOnlyDictionary<string, string> files) {
    var trees = files.Select(p => CSharpSyntaxTree.ParseText(p.Value, path: p.Key));
    var compilation = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    // The [Bindable] generator runs in every converted project, as the toolkit package brings it.
    CSharpGeneratorDriver.Create([new global::NativeForms.Generators.BindableMemberGenerator().AsSourceGenerator()])
      .RunGeneratorsAndUpdateCompilation(compilation, out var result, out _);
    var errors = result.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
    Assert.That(errors, Is.Empty, string.Join("\n", errors) + "\n" + string.Join("\n", files.Values));
  }
}
