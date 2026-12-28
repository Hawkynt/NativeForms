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
        this.query = new System.Windows.Forms.ToolStripTextBox();
        this.SuspendLayout();
        this.tray.Text = "Shop";
        this.tray.MouseClick += new System.Windows.Forms.MouseEventHandler(this.TrayClicked);
        this.calendar.SelectionRange = new System.Windows.Forms.SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));
        this.bar.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.pin, this.query });
        this.query.Lines = new string[] { "first", "second" };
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
      private System.Windows.Forms.ToolStripTextBox query;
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
      public string[] QueryLines() => query.Lines;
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
      Assert.That(mapping.FindMethod("MonthCalendar", "SetDate")!.Translation!.Call, Does.Contain("SetSelectionRange"));
      Assert.That(mapping.FindProperty("MonthCalendar", "SelectionRange")!.Tier, Is.EqualTo(WinFormsTier.Native), "#457 gave the toolkit the SelectionRange shape");
      Assert.That(mapping.FindProperty("Form", "ControlBox")!.Tier, Is.EqualTo(WinFormsTier.Native), "the toolkit has it since #455");
      Assert.That(mapping.FindProperty("Button", "UseWaitCursor"), Has.Property(nameof(WinFormsMemberMap.Tier)).EqualTo(WinFormsTier.Compat), "inherited from Control");
      Assert.That(mapping.FindProperty("Button", "UseWaitCursor")!.IsMapped, Is.True);
      Assert.That(mapping.FindProperty("Button", "Text")!.Tier, Is.EqualTo(WinFormsTier.Native));
    });
  }

  [Test]
  public void Given_ARuleThatDoesNotCompile_Then_TheCheckNamesIt() {
    var mapping = WinFormsMapping.Default;
    var calendar = mapping.FindType("MonthCalendar")!;
    var control = mapping.FindType("Control")!;
    var bogus = new WinFormsMapping(1, [
      .. mapping.Types.Where(t => t != calendar && t != control),
      calendar with { Methods = [.. calendar.Methods.Select(m => m.Source == "SetDate" ? m with { Translation = new() { Call = "{target}.SelectDays({0}, {0});" } } : m)] },
      control with { Properties = [.. control.Properties.Select(p => p.Source == "UseWaitCursor" ? p with { Target = "UseBusyCursor" } : p)] },
    ], mapping.Enums);

    var problems = WinFormsMappingValidator.Validate(bogus, ToolkitCatalog.Catalog, WinFormsReference.Instance);

    Assert.Multiple(() => {
      Assert.That(problems, Has.Some.StartsWith("MonthCalendar.SetDate (Call):").And.Contains("SelectDays"));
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
      Assert.That(designer, Does.Contain("this.calendar.SelectionRange = new global::Hawkynt.NativeForms.SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));").Or.Contain("this.calendar.SelectionRange = new SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));"), designer);
      Assert.That(designer, Does.Contain("this.pin.CheckState = global::Hawkynt.NativeForms.CheckState.Indeterminate;"), "native since #461");
      Assert.That(designer, Does.Contain("this.pin.CheckStateChanged += this.PinChanged;"));
      Assert.That(designer, Does.Contain("this.query.Text = string.Join(global::System.Environment.NewLine, new string[] { \"first\", \"second\" });"));
      Assert.That(designer, Does.Contain("this.ControlBox = false;"), "a native member stays as it is");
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
      Assert.That(Field<ToolStripButton>(shop, "pin").CheckState, Is.EqualTo(CheckState.Indeterminate));
      Assert.That(Field<ToolStripTextBox>(shop, "query").Text, Is.EqualTo("first" + Environment.NewLine + "second"));
      Assert.That(shop.ControlBox, Is.False);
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
      Assert.That(code, Does.Contain("(query.Text.Length == 0 ? global::System.Array.Empty<string>() : query.Text.ReplaceLineEndings(\"\\n\").Split('\\n'))"));
      Assert.That(code, Does.Contain("calendar.SetSelectionRange(day, day);"));
      Assert.That(code, Does.Contain("other.ControlBox = false;"));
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
      Assert.That(shop.GetType().GetMethod("PinState")!.Invoke(shop, []), Is.EqualTo(CheckState.Indeterminate));
      Assert.That(shop.GetType().GetMethod("QueryLines")!.Invoke(shop, []), Is.EqualTo(new[] { "first", "second" }));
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

  [TestCase(null)]
  [TestCase("0.0.0-corpus")]
  public async Task Given_APackageVersion_Then_EveryNativeFormsPackageUsesIt_AndOtherPackagesKeepTheirOwn(string? version) {
    this.Write("Store.csproj", WinFormsProject.Replace("</PropertyGroup>", "<OutputType>WinExe</OutputType></PropertyGroup>", StringComparison.Ordinal));
    this.Write("packages.config", """<packages><package id="Newtonsoft.Json" version="13.0.3" /></packages>""");
    this.Write("Shop.Designer.cs", Designer);
    this.Write("Shop.cs", Code);

    await this.Import(packageVersion: version);
    var packages = this.Packages();

    Assert.That(packages.Keys, Is.EquivalentTo(new[] {
      "Newtonsoft.Json", "Hawkynt.NativeForms", "Hawkynt.NativeForms.Backends.Windows", "Hawkynt.NativeForms.Backends.Gtk",
      "Hawkynt.NativeForms.Backends.MacOS", WinFormsMapping.CompatPackage,
    }));
    Assert.That(packages["Newtonsoft.Json"], Is.EqualTo("13.0.3"));
    foreach (var (name, actual) in packages.Where(p => p.Key.StartsWith("Hawkynt.NativeForms", StringComparison.Ordinal)))
      if (version is null)
        Assert.That(actual, Does.Match(@"^\d+\.\d+\.\d+(\.\d+)?$"), name);
      else
        Assert.That(actual, Is.EqualTo(version), name);
  }

  [TestCase(true)]
  [TestCase(false)]
  public async Task Given_AProject_Then_TheChartingPackageReplacesTheDataVisualizationPackageOnlyWhenItsCodeUsesAChart(bool uses) {
    this.Write("Store.csproj", WinFormsProject.Replace("</Project>", """
        <ItemGroup>
          <PackageReference Include="System.Windows.Forms.DataVisualization" Version="1.0.0-prerelease.20110.1" />
        </ItemGroup>
      </Project>
      """, StringComparison.Ordinal));
    this.Write("Report.Designer.cs", uses ? WinFormsConversionTests.ChartDesigner : Designer);
    this.Write("Report.cs", uses ? WinFormsConversionTests.ChartCode : Code);

    var result = await this.Import();
    var packages = XElement.Parse(this.Read("Store.csproj")).Descendants("PackageReference").Select(p => (string?)p.Attribute("Include")).ToList();

    // The converted code names what the charting package lacks; that the old package went is no work left (#1098).
    if (uses)
      Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("DataVisualization", StringComparison.Ordinal)), Is.Empty);
    Assert.That(packages.Contains(WinFormsMapping.ChartingPackage), Is.EqualTo(uses), string.Join(", ", packages));
    // Unused, the package still goes: it is built on WinForms for .NET Framework and net10.0 cannot restore it (#585).
    Assert.That(packages.Contains("System.Windows.Forms.DataVisualization"), Is.False, string.Join(", ", packages));
  }

  [Test]
  public void Given_date_controls_with_their_Windows_Forms_members_Then_every_member_converts_and_runs() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = """
        namespace Store;
        partial class Shop {
          private void InitializeComponent() {
            this.picker = new System.Windows.Forms.DateTimePicker();
            this.calendar = new System.Windows.Forms.MonthCalendar();
            this.SuspendLayout();
            this.picker.CalendarFont = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            this.picker.CalendarForeColor = System.Drawing.Color.DarkGreen;
            this.picker.CalendarMonthBackground = System.Drawing.Color.Ivory;
            this.picker.CalendarTitleBackColor = System.Drawing.Color.Navy;
            this.picker.CalendarTitleForeColor = System.Drawing.Color.White;
            this.picker.CalendarTrailingForeColor = System.Drawing.Color.Gray;
            this.picker.DropDownAlign = System.Windows.Forms.LeftRightAlignment.Right;
            this.picker.Name = "picker";
            this.picker.ShowUpDown = true;
            this.picker.FormatChanged += new System.EventHandler(this.Changed);
            this.calendar.AnnuallyBoldedDates = new System.DateTime[] { new System.DateTime(2000, 12, 24, 0, 0, 0, 0) };
            this.calendar.BoldedDates = new System.DateTime[] { new System.DateTime(2027, 1, 15, 0, 0, 0, 0) };
            this.calendar.CalendarDimensions = new System.Drawing.Size(2, 1);
            this.calendar.MonthlyBoldedDates = new System.DateTime[] { new System.DateTime(2000, 1, 1, 0, 0, 0, 0) };
            this.calendar.Name = "calendar";
            this.calendar.ScrollChange = 1;
            this.calendar.ShowToday = false;
            this.calendar.ShowTodayCircle = false;
            this.calendar.ShowWeekNumbers = true;
            this.calendar.TitleBackColor = System.Drawing.Color.Navy;
            this.calendar.TitleForeColor = System.Drawing.Color.White;
            this.calendar.TrailingForeColor = System.Drawing.Color.Gray;
            this.Controls.Add(this.picker);
            this.Controls.Add(this.calendar);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.DateTimePicker picker;
          private System.Windows.Forms.MonthCalendar calendar;
        }
        """,
      ["Shop.cs"] = """
        using System;
        using System.Windows.Forms;
        namespace Store;
        public partial class Shop : Form {
          public int Changes;
          public Shop() { InitializeComponent(); }
          private void Changed(object sender, EventArgs e) => ++Changes;
          public void Short() => picker.Format = DateTimePickerFormat.Short;
          public void Mark(DateTime day) {
            calendar.AddBoldedDate(day);
            calendar.RemoveBoldedDate(new DateTime(2027, 1, 15));
            calendar.UpdateBoldedDates();
          }
          public void Clear() {
            calendar.RemoveAllBoldedDates();
            calendar.RemoveAllAnnuallyBoldedDates();
            calendar.RemoveAllMonthlyBoldedDates();
          }
          public string Range() {
            calendar.SelectionRange = new SelectionRange(new DateTime(2026, 3, 2), new DateTime(2026, 3, 4));
            var range = calendar.SelectionRange;
            return $"{range.Start:yyyy-MM-dd} {calendar.SelectionRange.End:yyyy-MM-dd}";
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, result.Files["Shop.cs"]);
      Assert.That(designer, Does.Contain("LeftRightAlignment.Right"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = Run(result.Files);
    var picker = Field<DateTimePicker>(shop, "picker");
    var calendar = Field<MonthCalendar>(shop, "calendar");
    shop.GetType().GetMethod("Short")!.Invoke(shop, []);

    Assert.Multiple(() => {
      Assert.That(picker.CalendarFont, Is.EqualTo(new Drawing.Font("Segoe UI", 11, Drawing.FontStyle.Bold)));
      Assert.That((picker.CalendarForeColor, picker.CalendarMonthBackground, picker.CalendarTitleBackColor, picker.CalendarTitleForeColor, picker.CalendarTrailingForeColor),
        Is.EqualTo((System.Drawing.Color.DarkGreen, System.Drawing.Color.Ivory, System.Drawing.Color.Navy, System.Drawing.Color.White, System.Drawing.Color.Gray)));
      Assert.That((picker.DropDownAlign, picker.ShowUpDown), Is.EqualTo((LeftRightAlignment.Right, true)));
      Assert.That(shop.GetType().GetField("Changes")!.GetValue(shop), Is.EqualTo(1), "FormatChanged reaches the original handler");
      Assert.That(calendar.BoldedDates, Is.EqualTo(new DateTime[] { new(2027, 1, 15) }));
      Assert.That(calendar.IsBoldedDate(new(2026, 12, 24)) && calendar.IsBoldedDate(new(2026, 5, 1)), Is.True);
      Assert.That((calendar.CalendarDimensions, calendar.ScrollChange, calendar.ShowToday, calendar.ShowTodayCircle, calendar.ShowWeekNumbers),
        Is.EqualTo((new System.Drawing.Size(2, 1), 1, false, false, true)));
      Assert.That((calendar.TitleBackColor, calendar.TitleForeColor, calendar.TrailingForeColor), Is.EqualTo((System.Drawing.Color.Navy, System.Drawing.Color.White, System.Drawing.Color.Gray)));
      Assert.That(shop.GetType().GetMethod("Range")!.Invoke(shop, []), Is.EqualTo("2026-03-02 2026-03-04"), "SelectionRange is written and read");
    });

    shop.GetType().GetMethod("Mark")!.Invoke(shop, [new DateTime(2027, 2, 3)]);
    Assert.That(calendar.BoldedDates, Is.EqualTo(new DateTime[] { new(2027, 2, 3) }));
    shop.GetType().GetMethod("Clear")!.Invoke(shop, []);
    Assert.That(calendar.BoldedDates.Length + calendar.AnnuallyBoldedDates.Length + calendar.MonthlyBoldedDates.Length, Is.Zero);
  }

  private const string ButtonsDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.go = new System.Windows.Forms.Button();
        this.bold = new System.Windows.Forms.CheckBox();
        this.left = new System.Windows.Forms.RadioButton();
        this.SuspendLayout();
        this.go.AutoEllipsis = true;
        this.go.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.go.FlatAppearance.BorderColor = System.Drawing.Color.Red;
        this.go.FlatAppearance.BorderSize = 2;
        this.go.FlatAppearance.MouseOverBackColor = System.Drawing.Color.Lime;
        this.go.ImageIndex = 1;
        this.go.TextAlign = System.Drawing.ContentAlignment.BottomRight;
        this.go.UseMnemonic = false;
        this.go.Text = "Go";
        this.bold.Appearance = System.Windows.Forms.Appearance.Button;
        this.bold.AutoCheck = false;
        this.bold.CheckAlign = System.Drawing.ContentAlignment.MiddleRight;
        this.bold.FlatAppearance.CheckedBackColor = System.Drawing.Color.Orange;
        this.bold.ImageAlign = System.Drawing.ContentAlignment.TopLeft;
        this.bold.TextImageRelation = System.Windows.Forms.TextImageRelation.Overlay;
        this.bold.AppearanceChanged += new System.EventHandler(this.Changed);
        this.left.Appearance = System.Windows.Forms.Appearance.Button;
        this.left.FlatStyle = System.Windows.Forms.FlatStyle.Popup;
        this.left.ImageKey = "home";
        this.left.CommandChanged += new System.EventHandler(this.Changed);
        this.Controls.Add(this.go);
        this.Controls.Add(this.bold);
        this.Controls.Add(this.left);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.Button go;
      private System.Windows.Forms.CheckBox bold;
      private System.Windows.Forms.RadioButton left;
    }
    """;

  private const string ButtonsCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() { InitializeComponent(); }
      private void Changed(object sender, EventArgs e) {}
      public int BorderOf(Button button) => button.FlatAppearance.BorderSize;
    }
    """;

  [Test]
  public void Given_ButtonBaseCheckBoxAndRadioButtonMembers_Then_TheyConvertAndKeepTheirValues() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = ButtonsDesigner, ["Shop.cs"] = ButtonsCode },
      referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(result.UsesCompat, Is.True, "FlatAppearance comes from the compatibility package");
      Assert.That(designer, Does.Contain("using Hawkynt.NativeForms.WinForms;"));
      Assert.That(result.Report.Items.Where(i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback), Is.Empty, result.Report.ToMarkdown());
    });

    var shop = Run(result.Files);
    var go = Field<Button>(shop, "go");
    var bold = Field<CheckBox>(shop, "bold");
    var left = Field<RadioButton>(shop, "left");

    Assert.Multiple(() => {
      Assert.That(go.AutoEllipsis, Is.True);
      Assert.That(go.FlatStyle, Is.EqualTo(FlatStyle.Flat));
      Assert.That(go.FlatBorderColor, Is.EqualTo(System.Drawing.Color.Red));
      Assert.That(go.FlatBorderSize, Is.EqualTo(2));
      Assert.That(go.FlatMouseOverBackColor, Is.EqualTo(System.Drawing.Color.Lime));
      Assert.That(go.ImageIndex, Is.EqualTo(1));
      Assert.That(go.TextAlign, Is.EqualTo(Drawing.ContentAlignment.BottomRight));
      Assert.That(go.UseMnemonic, Is.False);
      Assert.That(bold.Appearance, Is.EqualTo(Appearance.Button));
      Assert.That(bold.AutoCheck, Is.False);
      Assert.That(bold.CheckAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleRight));
      Assert.That(bold.FlatCheckedBackColor, Is.EqualTo(System.Drawing.Color.Orange));
      Assert.That(bold.ImageAlign, Is.EqualTo(Drawing.ContentAlignment.TopLeft));
      Assert.That(bold.TextImageRelation, Is.EqualTo(Drawing.TextImageRelation.Overlay));
      Assert.That(left.Appearance, Is.EqualTo(Appearance.Button));
      Assert.That(left.FlatStyle, Is.EqualTo(FlatStyle.Popup));
      Assert.That(left.ImageKey, Is.EqualTo("home"));
      Assert.That(shop.GetType().GetMethod("BorderOf")!.Invoke(shop, [go]), Is.EqualTo(2), "code-behind reads it through the package too");
    });
  }

  [Test]
  public void Given_a_WebBrowser_with_its_Windows_Forms_members_Then_every_member_converts_and_runs() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = """
        namespace Store;
        partial class Shop {
          private void InitializeComponent() {
            this.web = new System.Windows.Forms.WebBrowser();
            this.SuspendLayout();
            this.web.AllowNavigation = false;
            this.web.AllowWebBrowserDrop = false;
            this.web.IsWebBrowserContextMenuEnabled = false;
            this.web.Name = "web";
            this.web.ScriptErrorsSuppressed = true;
            this.web.ScrollBarsEnabled = false;
            this.web.Url = new System.Uri("https://example.org/", System.UriKind.Absolute);
            this.web.WebBrowserShortcutsEnabled = false;
            this.web.DocumentCompleted += new System.Windows.Forms.WebBrowserDocumentCompletedEventHandler(this.Completed);
            this.web.FileDownload += new System.EventHandler(this.Downloading);
            this.web.NewWindow += new System.ComponentModel.CancelEventHandler(this.Opening);
            this.web.ProgressChanged += new System.Windows.Forms.WebBrowserProgressChangedEventHandler(this.Progress);
            this.Controls.Add(this.web);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.WebBrowser web;
        }
        """,
      ["Shop.cs"] = """
        using System;
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Store;
        public partial class Shop : Form {
          public int Events;
          public Shop() { InitializeComponent(); }
          private void Completed(object sender, WebBrowserDocumentCompletedEventArgs e) => ++Events;
          private void Downloading(object sender, EventArgs e) => ++Events;
          private void Opening(object sender, CancelEventArgs e) => e.Cancel = true;
          private void Progress(object sender, WebBrowserProgressChangedEventArgs e) => Events += (int)e.CurrentProgress;
          public bool Quiet() => web.ScriptErrorsSuppressed;
          public void Display(string html) { web.DocumentText = html; web.Refresh(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Files.Values, Has.None.Contains("WINFORMS_ORIGINAL"), string.Join("\n", result.Files.Values));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Files.Values));
      Assert.That(designer, Does.Contain("this.web.ScriptDialogsEnabled = !true;"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var browser = Run(result.Files);
    var web = Field<WebView>(browser, "web");
    Assert.Multiple(() => {
      Assert.That((web.AllowNavigation, web.AllowExternalDrop, web.ContextMenuEnabled, web.ScriptDialogsEnabled, web.ScrollBarsEnabled, web.ShortcutsEnabled),
        Is.EqualTo((false, false, false, false, false, false)));
      Assert.That(web.Url, Is.EqualTo("https://example.org/"));
      Assert.That(browser.GetType().GetMethod("Quiet")!.Invoke(browser, []), Is.True, "ScriptErrorsSuppressed reads back");
      Assert.DoesNotThrow(() => browser.GetType().GetMethod("Display")!.Invoke(browser, ["<p>x</p>"]));
    });
  }

  [Test]
  public void Given_a_WebBrowser_with_an_object_for_scripting_Then_ComVisible_classes_become_script_objects() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.cs"] = """
        using System;
        using System.Runtime.InteropServices;
        using System.Windows.Forms;
        namespace Store;
        [ComVisible(true)]
        public class Shop : Form {
          private readonly WebBrowser web = new WebBrowser();
          public string Status = "";
          public Version Engine;
          public Shop() {
            Controls.Add(web);
            web.ObjectForScripting = new Host.Bridge();
            web.StatusTextChanged += (s, e) => Status = web.StatusText;
            Engine = web.Version;
          }
          public string Hello(string name) => "Hello " + name;
        }
        """,
      ["Bridge.cs"] = """
        using System.Runtime.InteropServices;
        namespace Store;
        internal static class Host {
          [ComVisible(true)]
          public class Bridge { public int Twice(int value) => 2 * value; }
          [ComVisible(false)]
          public class Hidden { }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var shop = result.Files["Shop.cs"];
    var bridge = result.Files["Bridge.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, string.Join("\n", result.Files.Values));
      Assert.That(shop, Does.Contain("[global::Hawkynt.NativeForms.ScriptObject]").And.Contain("public partial class Shop"));
      Assert.That(bridge, Does.Contain("internal static partial class Host"), "the generated part reopens the containing class");
      Assert.That(bridge, Does.Contain("[global::Hawkynt.NativeForms.ScriptObject]").And.Contain("public partial class Bridge"));
      Assert.That(bridge, Does.Contain("public class Hidden"));
      Assert.That(shop, Does.Contain("web.ObjectForScripting = new Host.Bridge();").And.Contain("web.StatusTextChanged +="));
    });

    var form = Run(result.Files);
    Assert.That(form.GetType().GetField("Engine")!.GetValue(form), Is.InstanceOf<Version>());
  }

  [Test]
  public void Given_code_using_the_HTML_document_Then_it_converts_to_the_compatibility_package_and_compiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.cs"] = """
        using System;
        using System.Drawing;
        using System.IO;
        using System.Windows.Forms;
        namespace Store;
        public class Shop : Form {
          private readonly WebBrowser web = new WebBrowser();
          public string Last = "";
          public Shop() {
            Controls.Add(web);
            web.DocumentCompleted += Loaded;
          }
          private void Loaded(object sender, WebBrowserDocumentCompletedEventArgs e) {
            HtmlDocument document = web.Document;
            if (document == null) return;
            HtmlElement name = document.GetElementById("name");
            name.SetAttribute("value", "Ann");
            name.Click += new HtmlElementEventHandler(Clicked);
            document.Window.Error += new HtmlElementErrorEventHandler(Failed);
            foreach (HtmlElement link in document.Links) Last += link.GetAttribute("href");
            HtmlElementCollection items = document.GetElementsByTagName("li");
            HtmlElement item = document.CreateElement("li");
            items[0].InsertAdjacentElement(HtmlElementInsertionOrientation.AfterEnd, item);
            HtmlWindowCollection frames = document.Window.Frames;
            HtmlHistory history = document.Window.History;
            history.Back(1);
            object sum = document.InvokeScript("add", new object[] { 2, 3 });
            document.BackColor = Color.Red;
            Stream stream = web.DocumentStream;
            Last += web.DocumentText + web.DocumentType + frames.Count + sum;
          }
          private void Clicked(object sender, HtmlElementEventArgs e) => Last = e.EventType + e.ClientMousePosition + e.MouseButtonsPressed;
          private void Failed(object sender, HtmlElementErrorEventArgs e) { e.Handled = true; Last = e.Description + e.LineNumber; }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var shop = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, shop);
      Assert.That(shop, Does.Contain("HtmlElementEventArgs").And.Not.Contain("System.Windows.Forms"));
    });

    Assert.That(Run(result.Files), Is.Not.Null);
  }

  /// <summary>Compiles the converted files against the toolkit and the compatibility package, and creates the form.</summary>
  internal static Form Run(IReadOnlyDictionary<string, string> files) => (Form)Create(files, "Store.Shop");

  /// <summary>Compiles the converted files and creates an object of one of their types.</summary>
  internal static object Create(IReadOnlyDictionary<string, string> files, string type) {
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
    return Activator.CreateInstance(assembly.GetType(type)!)!;
  }

  internal static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;

  internal static void Raise(NotifyIcon icon, string method)
    => typeof(NotifyIcon).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(icon, [null, EventArgs.Empty]);

  [Test]
  public void Given_Net11ScalingInTheCodeBehind_Then_TheTranslationRuleWritesTheToolkitScaling() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Wide.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        public class Wide : Form {
          public Wide() {
            this.AutoScale = true;
            this.AutoScaleBaseSize = new Size(5, 13);
          }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Wide.cs"];
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("this.AutoScaleMode = (true) ? global::Hawkynt.NativeForms.AutoScaleMode.Font : global::Hawkynt.NativeForms.AutoScaleMode.None;"));
      Assert.That(code, Does.Contain("this.AutoScaleDimensions = new global::System.Drawing.SizeF(5 * 6F / 5F, 13);"));
    });
  }
}
