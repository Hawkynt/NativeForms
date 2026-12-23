using System.Reflection;
using System.Xml.Linq;
using Hawkynt.NativeForms.WinForms;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#512: the translate and compat tiers, from the table through the converted code to what it does.</summary>
[TestFixture]
internal sealed class WinFormsTierTests : ImportFixture {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.tray = new System.Windows.Forms.NotifyIcon(this.components);
        this.calendar = new System.Windows.Forms.MonthCalendar();
        this.bar = new System.Windows.Forms.ToolStrip();
        this.pin = new System.Windows.Forms.ToolStripButton();
        this.SuspendLayout();
        this.tray.Text = "Shop";
        this.tray.MouseClick += new System.Windows.Forms.MouseEventHandler(this.TrayClicked);
        this.calendar.SelectionRange = new System.Windows.Forms.SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));
        this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.pin });
        this.pin.CheckState = System.Windows.Forms.CheckState.Indeterminate;
        this.pin.CheckStateChanged += new System.EventHandler(this.PinChanged);
        this.ClientSize = new System.Drawing.Size(400, 300);
        this.ControlBox = false;
        this.Controls.Add(this.calendar);
        this.Controls.Add(this.bar);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.NotifyIcon tray;
      private System.Windows.Forms.MonthCalendar calendar;
      private System.Windows.Forms.ToolStrip bar;
      private System.Windows.Forms.ToolStripButton pin;
    }
    """;

  private const string Code = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Clicked = "";
      public int DoubleClicks;
      public Shop() {
        InitializeComponent();
        tray.MouseDoubleClick += (sender, e) => DoubleClicks += e.Clicks;
      }
      private void TrayClicked(object sender, MouseEventArgs e) => Clicked = $"{e.Button} {e.Clicks} {e.X},{e.Y} {sender == tray}";
      private void PinChanged(object sender, EventArgs e) {}
      public CheckState PinState() => pin.CheckState;
      public void Pick(DateTime day) => calendar.SetDate(day);
      public void Busy(bool on) { UseWaitCursor = on; }
      public void Plain(Form other) {
        if (other != null)
          other.ControlBox = false;
      }
      public void Forget() { tray.MouseClick -= TrayClicked; }
    }
    """;

  [Test]
  public void Given_TheTable_Then_EachTierHasRowsAndTheirRules() {
    var mapping = WinFormsMapping.Default;

    Assert.Multiple(() => {
      Assert.That(mapping.FindEvent("NotifyIcon", "MouseClick")!.Tier, Is.EqualTo(WinFormsTier.Translate));
      Assert.That(mapping.FindEvent("NotifyIcon", "MouseClick")!.Translation!.Event, Is.EqualTo("Click"));
      Assert.That(mapping.FindProperty("MonthCalendar", "SelectionRange")!.Translation!.Set, Does.Contain("SetSelectionRange"));
      Assert.That(mapping.FindProperty("Form", "ControlBox")!.Translation!.Set, Does.Contain("MinimizeBox").And.Contain("MaximizeBox"));
      Assert.That(mapping.FindProperty("Button", "UseWaitCursor"), Has.Property(nameof(WinFormsMemberMap.Tier)).EqualTo(WinFormsTier.Compat), "inherited from Control");
      Assert.That(mapping.FindProperty("Button", "UseWaitCursor")!.IsMapped, Is.True);
      Assert.That(mapping.FindProperty("Button", "Text")!.Tier, Is.EqualTo(WinFormsTier.Native));
    });
  }

  [Test]
  public void Given_ARuleThatDoesNotCompile_Then_TheCheckNamesIt() {
    var mapping = WinFormsMapping.Default;
    var form = mapping.FindType("Form")!;
    var control = mapping.FindType("Control")!;
    var bogus = new WinFormsMapping(1, [
      .. mapping.Types.Where(t => t != form && t != control),
      form with { Properties = [.. form.Properties.Select(p => p.Source == "ControlBox" ? p with { Translation = new() { Set = "{target}.SystemBox = {value};" } } : p)] },
      control with { Properties = [.. control.Properties.Select(p => p.Source == "UseWaitCursor" ? p with { Target = "UseBusyCursor" } : p)] },
    ], mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Has.Some.StartsWith("Form.ControlBox (Set):").And.Contains("SystemBox"));
      Assert.That(problems, Has.Some.StartsWith("Control.UseWaitCursor (compat UseBusyCursor):"));
    });
  }

  [Test]
  public void Given_TranslateRulesInInitializeComponent_Then_TheFormReopensAndBehavesAsInWinForms() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(designer, Does.Contain("this.tray.Click += (__sender, __e) => this.TrayClicked(__sender, new global::Hawkynt.NativeForms.MouseEventArgs("));
      Assert.That(designer, Does.Contain("this.calendar.SetSelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));"));
      Assert.That(designer, Does.Contain("this.pin.Checked = global::Hawkynt.NativeForms.CheckState.Indeterminate != global::Hawkynt.NativeForms.CheckState.Unchecked;"));
      Assert.That(designer, Does.Contain("this.pin.CheckedChanged += this.PinChanged;"));
      Assert.That(designer, Does.Contain("this.MinimizeBox &= false;").And.Contain("this.MaximizeBox &= false;"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
    var scene = DesignScene.Build(DesignDocument.Parse(designer), ToolkitCatalog.Catalog);
    Assert.That(scene.Find("calendar"), Is.TypeOf<MonthCalendar>(), "the designer opens the form");

    var shop = Run(result.Files);
    var tray = Field<NotifyIcon>(shop, "tray");
    Raise(tray, "OnPeerClick");
    Raise(tray, "OnPeerDoubleClick");

    Assert.Multiple(() => {
      Assert.That(shop.GetType().GetField("Clicked")!.GetValue(shop), Is.EqualTo("Left 1 0,0 True"), "the original handler, with the arguments WinForms passes");
      Assert.That(shop.GetType().GetField("DoubleClicks")!.GetValue(shop), Is.EqualTo(2), "a lambda handler through the adapter");
      Assert.That(Field<MonthCalendar>(shop, "calendar").SelectionStart, Is.EqualTo(new DateTime(2026, 3, 2)));
      Assert.That(Field<MonthCalendar>(shop, "calendar").SelectionEnd, Is.EqualTo(new DateTime(2026, 3, 4)));
      Assert.That(Field<ToolStripButton>(shop, "pin").Checked, Is.True, "Indeterminate shows as checked");
      Assert.That(shop.MinimizeBox || shop.MaximizeBox, Is.False);
    });
  }

  [Test]
  public void Given_TranslateAndCompatMembersInCodeBehind_Then_TheyAreRewrittenAndAnUnsubscribeIsReported() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(result.UsesCompat, Is.True);
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"));
      Assert.That(code, Does.Contain("this.UseWaitCursor = on;"));
      Assert.That(code, Does.Contain("tray.DoubleClick += (__sender, __e) => ((global::System.EventHandler<global::Hawkynt.NativeForms.MouseEventArgs>)((sender, e) => DoubleClicks += e.Clicks))(__sender, "));
      Assert.That(code, Does.Contain("(pin.Checked ? global::Hawkynt.NativeForms.CheckState.Checked : global::Hawkynt.NativeForms.CheckState.Unchecked)"));
      Assert.That(code, Does.Contain("calendar.SetSelectionRange(day, day);"));
      Assert.That(code, Does.Contain("other.MinimizeBox &= false;").And.Contain("other.MaximizeBox &= false;"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => (i.File, i.Item)),
        Has.Some.EqualTo(("Shop.cs", "MouseClick")), result.Report.ToMarkdown());
    });

    var shop = Run(result.Files);
    shop.GetType().GetMethod("Pick")!.Invoke(shop, [new DateTime(2026, 5, 6)]);
    shop.GetType().GetMethod("Busy")!.Invoke(shop, [true]);

    Assert.Multiple(() => {
      Assert.That(Field<MonthCalendar>(shop, "calendar").SelectionStart, Is.EqualTo(new DateTime(2026, 5, 6)));
      Assert.That(Field<MonthCalendar>(shop, "calendar").SelectionEnd, Is.EqualTo(new DateTime(2026, 5, 6)));
      Assert.That(shop.UseWaitCursor, Is.True);
      Assert.That(Field<MonthCalendar>(shop, "calendar").Cursor, Is.SameAs(Cursors.Wait), "the compat member, as in WinForms");
      Assert.That(shop.GetType().GetMethod("PinState")!.Invoke(shop, []), Is.EqualTo(CheckState.Checked));
    });
  }

  [Test]
  public void Given_NoCompatMember_Then_TheConversionNeedsNoPackage() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = Designer,
      ["Shop.cs"] = Code.Replace("public void Busy(bool on) { UseWaitCursor = on; }", "", StringComparison.Ordinal),
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.Multiple(() => {
      Assert.That(result.UsesCompat, Is.False);
      Assert.That(result.Files.Values, Has.None.Contains(WinFormsMapping.CompatNamespace));
    });
  }

  [TestCase(true)]
  [TestCase(false)]
  public async Task Given_AProject_Then_TheCompatPackageIsReferencedOnlyWhenItsCodeUsesIt(bool uses) {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Shop.Designer.cs", Designer);
    this.Write("Shop.cs", uses ? Code : Code.Replace("public void Busy(bool on) { UseWaitCursor = on; }", "", StringComparison.Ordinal));

    await this.Import();
    var packages = XElement.Parse(this.Read("Store.csproj")).Descendants("PackageReference").Select(p => (string?)p.Attribute("Include")).ToList();

    Assert.That(packages.Contains(WinFormsMapping.CompatPackage), Is.EqualTo(uses), string.Join(", ", packages));
    Assert.That(packages, Does.Contain("Hawkynt.NativeForms"));
  }

  /// <summary>Compiles the converted files against the toolkit and the compatibility package, and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    _ = typeof(ControlCompat);
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;

  private static void Raise(NotifyIcon icon, string method)
    => typeof(NotifyIcon).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(icon, [null, EventArgs.Empty]);
}
