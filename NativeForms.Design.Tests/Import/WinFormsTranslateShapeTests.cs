namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #532: every shape a Translate rule (#512) can take, converted end to end against a test-only table, so a
/// shape keeps its test when the production rows that used it turn native.
/// </summary>
[TestFixture]
internal sealed class WinFormsTranslateShapeTests {
  private const string Toolkit = "global::Hawkynt.NativeForms.";

  /// <summary>
  /// The built-in table with one rule per shape laid over it. The members are real WinForms members, so the
  /// semantic model resolves them; what the rules make of them only has to compile against the toolkit.
  /// </summary>
  private static readonly WinFormsMapping Shapes = With(WinFormsMapping.Default,
    Property("Form", "ControlBox", new() { Set = "{target}.MinimizeBox = {value}; {target}.MaximizeBox = {value};", Get = "{target}.MinimizeBox && {target}.MaximizeBox" }),
    Property("Form", "Opacity", new() { Set = "{target}.Opacity = {value};" }),
    Property("MonthCalendar", "SelectionRange", new() { Set = "{target}.SetSelectionRange({value.0}, {value.1});" }),
    Method("MonthCalendar", "SetDate", new() { Call = "{target}.SetSelectionRange({0}, {0});" }),
    Method("MonthCalendar", "SetSelectionRange", new() { Call = "{target}.SetSelectionRange({0}, {1}); {target}.Tag = \"ranged\";" }),
    Event("NotifyIcon", "MouseClick", new() { Event = "Click", Args = $"new {Toolkit}MouseEventArgs({Toolkit}MouseButtons.Left, 0, 0, 0, {Toolkit}KeyModifiers.None, 1)" }),
    Event("Button", "DoubleClick", new() { Event = "Click" }));

  private const string Designer = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.tray = new System.Windows.Forms.NotifyIcon(this.components);
        this.calendar = new System.Windows.Forms.MonthCalendar();
        this.go = new System.Windows.Forms.Button();
        this.SuspendLayout();
        this.tray.Text = "Shop";
        this.tray.MouseClick += new System.Windows.Forms.MouseEventHandler(this.TrayClicked);
        this.calendar.SelectionRange = new System.Windows.Forms.SelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));
        this.go.DoubleClick += new System.EventHandler(this.GoTwice);
        this.ClientSize = new System.Drawing.Size(400, 300);
        this.ControlBox = false;
        this.Controls.Add(this.calendar);
        this.Controls.Add(this.go);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.NotifyIcon tray;
      private System.Windows.Forms.MonthCalendar calendar;
      private System.Windows.Forms.Button go;
    }
    """;

  private const string Code = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Clicked = "";
      public int Lambdas;
      public int GoClicks;
      public int Evaluated;
      public Shop() {
        InitializeComponent();
        tray.MouseClick += (sender, e) => Lambdas += e.Clicks;
      }
      private void TrayClicked(object sender, MouseEventArgs e) => Clicked = $"{e.Button} {e.Clicks} {sender == tray}";
      private void GoTwice(object sender, EventArgs e) => GoClicks += e == EventArgs.Empty || e != null ? 1 : 0;
      private Form Me() { ++Evaluated; return this; }
      private bool Off() { ++Evaluated; return false; }
      private DateTime Day() { ++Evaluated; return new DateTime(2026, 5, 6); }
      public bool Boxed() => ControlBox;
      public bool OtherBoxed(Form other) => other.ControlBox;
      public void Boxes(bool on) { ControlBox = on; }
      public void Once() { Me().ControlBox = Off(); }
      public void Pick(DateTime day) => calendar.SetDate(day);
      public void PickOnce() { calendar.SetDate(Day()); }
      public void Range(DateTime from, DateTime to) { calendar.SetSelectionRange(from, to); }
      public void RangeBody(DateTime from, DateTime to) => calendar.SetSelectionRange(from, to);
      public object Selected() => calendar.SelectionRange;
      public void Fade() { Opacity += 0.1; }
      public void Forget() { tray.MouseClick -= TrayClicked; }
    }
    """;

  private static WinFormsConversionResult Convert()
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder, mapping: Shapes);

  [Test]
  public void Given_no_mapping_Then_the_converter_uses_the_built_in_table() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);

    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.ControlBox = false;").And.Not.Contain("MinimizeBox"),
      "ControlBox is native in the built-in table; the test table's rule applies only where it is passed");
  }

  [Test]
  public void Given_a_multi_statement_set_rule_Then_both_statements_are_emitted_in_InitializeComponent_and_applied() {
    var result = Convert();
    var designer = result.Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.MinimizeBox = false;").And.Contain("this.MaximizeBox = false;").And.Not.Contain("ControlBox"));
      Assert.That(designer, Does.Not.Contain("__target").And.Not.Contain("__value"), "InitializeComponent stays flat for the designer");
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = WinFormsTierTests.Run(result.Files);
    Assert.That((shop.MinimizeBox, shop.MaximizeBox, shop.ControlBox), Is.EqualTo((false, false, true)));

    shop.GetType().GetMethod("Boxes")!.Invoke(shop, [true]);
    Assert.That((shop.MinimizeBox, shop.MaximizeBox), Is.EqualTo((true, true)), "the same rule in code-behind");
  }

  [Test]
  public void Given_a_set_rule_with_value_placeholders_Then_the_constructor_arguments_are_filled_in() {
    var result = Convert();

    Assert.That(result.Files["Shop.Designer.cs"],
      Does.Contain("this.calendar.SetSelectionRange(new System.DateTime(2026, 3, 2, 0, 0, 0, 0), new System.DateTime(2026, 3, 4, 0, 0, 0, 0));"));

    var calendar = WinFormsTierTests.Field<MonthCalendar>(WinFormsTierTests.Run(result.Files), "calendar");
    Assert.That((calendar.SelectionStart, calendar.SelectionEnd), Is.EqualTo((new DateTime(2026, 3, 2), new DateTime(2026, 3, 4))));
  }

  [Test]
  public void Given_a_get_rule_Then_a_read_becomes_its_expression() {
    var result = Convert();
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("public bool Boxed() => this.MinimizeBox && this.MaximizeBox;"), "an implicit receiver reads as this");
      Assert.That(code, Does.Contain("public bool OtherBoxed(Form other) => other.MinimizeBox && other.MaximizeBox;"));
    });

    var shop = WinFormsTierTests.Run(result.Files);
    Assert.That(shop.GetType().GetMethod("Boxed")!.Invoke(shop, []), Is.False, "InitializeComponent cleared both boxes");
    shop.GetType().GetMethod("Boxes")!.Invoke(shop, [true]);
    Assert.That(shop.GetType().GetMethod("Boxed")!.Invoke(shop, []), Is.True);
  }

  [Test]
  public void Given_a_receiver_value_or_argument_used_twice_Then_each_is_evaluated_once() {
    var result = Convert();
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("{ var __target = Me(); var __value = Off(); __target.MinimizeBox = __value; __target.MaximizeBox = __value; }"));
      Assert.That(code, Does.Contain("{ var __value0 = Day(); calendar.SetSelectionRange(__value0, __value0); }"));
      Assert.That(code, Does.Contain("calendar.SetSelectionRange(day, day);"), "a plain argument is written as it is");
    });

    var shop = WinFormsTierTests.Run(result.Files);
    shop.GetType().GetMethod("Boxes")!.Invoke(shop, [true]);
    shop.GetType().GetMethod("Once")!.Invoke(shop, []);
    Assert.That((shop.MinimizeBox, shop.MaximizeBox, shop.GetType().GetField("Evaluated")!.GetValue(shop)), Is.EqualTo((false, false, 2)));

    shop.GetType().GetMethod("PickOnce")!.Invoke(shop, []);
    var calendar = WinFormsTierTests.Field<MonthCalendar>(shop, "calendar");
    Assert.That((calendar.SelectionStart, calendar.SelectionEnd, shop.GetType().GetField("Evaluated")!.GetValue(shop)),
      Is.EqualTo((new DateTime(2026, 5, 6), new DateTime(2026, 5, 6), 3)));
  }

  [Test]
  public void Given_a_call_rule_Then_the_call_becomes_its_statements_and_an_expression_body_its_expression() {
    var result = Convert();
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("public void Pick(DateTime day) => calendar.SetSelectionRange(day, day);"), "one statement fits an expression body");
      Assert.That(code, Does.Match(@"Range\(DateTime from, DateTime to\) \{ calendar\.SetSelectionRange\(from, to\);\s+calendar\.Tag = ""ranged""; \}"),
        "several statements replace the call");
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.File == "Shop.cs" && i.Item == "SetSelectionRange"
        && i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("makes statements", StringComparison.Ordinal)), result.Report.ToMarkdown());
    });

    var shop = WinFormsTierTests.Run(result.Files);
    var calendar = WinFormsTierTests.Field<MonthCalendar>(shop, "calendar");
    shop.GetType().GetMethod("Pick")!.Invoke(shop, [new DateTime(2026, 7, 8)]);
    Assert.That((calendar.SelectionStart, calendar.SelectionEnd), Is.EqualTo((new DateTime(2026, 7, 8), new DateTime(2026, 7, 8))));
    shop.GetType().GetMethod("Range")!.Invoke(shop, [new DateTime(2026, 8, 1), new DateTime(2026, 8, 3)]);
    Assert.That((calendar.SelectionStart, calendar.SelectionEnd, calendar.Tag), Is.EqualTo((new DateTime(2026, 8, 1), new DateTime(2026, 8, 3), (object)"ranged")));
  }

  [Test]
  public void Given_an_event_rule_with_an_adapter_Then_method_and_lambda_handlers_get_the_original_arguments() {
    var result = Convert();
    var designer = result.Files["Shop.Designer.cs"];
    var code = result.Files["Shop.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain($"this.tray.Click += (__sender, __e) => this.TrayClicked(__sender, new {Toolkit}MouseEventArgs("));
      Assert.That(code, Does.Contain($"tray.Click += (__sender, __e) => ((global::System.EventHandler<{Toolkit}MouseEventArgs>)((sender, e) => Lambdas += e.Clicks))(__sender, "));
    });

    var shop = WinFormsTierTests.Run(result.Files);
    WinFormsTierTests.Raise(WinFormsTierTests.Field<NotifyIcon>(shop, "tray"), "OnPeerClick");

    Assert.Multiple(() => {
      Assert.That(shop.GetType().GetField("Clicked")!.GetValue(shop), Is.EqualTo("Left 1 True"), "the original handler, with the adapted arguments and the sender");
      Assert.That(shop.GetType().GetField("Lambdas")!.GetValue(shop), Is.EqualTo(1), "a lambda handler through the adapter");
    });
  }

  [Test]
  public void Given_an_event_rule_without_an_adapter_Then_the_handler_gets_the_toolkit_arguments() {
    var result = Convert();

    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.go.Click += (__sender, __e) => this.GoTwice(__sender, __e);"));

    var shop = WinFormsTierTests.Run(result.Files);
    WinFormsTierTests.Field<Button>(shop, "go").PerformClick();
    Assert.That(shop.GetType().GetField("GoClicks")!.GetValue(shop), Is.EqualTo(1));
  }

  [Test]
  public void Given_a_use_the_rule_does_not_cover_Then_it_is_reported_with_its_file_and_the_rest_still_converts() {
    var result = Convert();
    var attention = result.Report.Items.Where(i => i.File == "Shop.cs" && i.Outcome == MigrationOutcome.NeedsAttention).ToList();

    Assert.Multiple(() => {
      Assert.That(attention, Has.Some.Matches<MigrationItem>(i => i.Item == "MouseClick" && i.Detail.Contains("adapter", StringComparison.Ordinal)), "an unsubscribe");
      Assert.That(attention, Has.Some.Matches<MigrationItem>(i => i.Item == "Opacity" && i.Detail.Contains("no translation for this use", StringComparison.Ordinal)), "a compound assignment");
      Assert.That(attention, Has.Some.Matches<MigrationItem>(i => i.Item == "SelectionRange" && i.Detail.Contains("reading", StringComparison.Ordinal)), "a read without a get rule");
      Assert.That(attention.Select(i => i.Line), Has.All.GreaterThan(0));
    });
  }

  [Test]
  public void Given_a_value_placeholder_rule_and_a_value_that_is_not_a_constructor_call_Then_it_is_reported() {
    const string designer = """
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.calendar = new System.Windows.Forms.MonthCalendar();
          this.calendar.SelectionRange = this.range;
          this.Controls.Add(this.calendar);
        }
        private System.Windows.Forms.MonthCalendar calendar;
        private System.Windows.Forms.SelectionRange range = new System.Windows.Forms.SelectionRange();
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Shop.Designer.cs"] = designer, ["Shop.cs"] = "namespace Store; public partial class Shop : System.Windows.Forms.Form { }",
    }, referenceDirectory: WinFormsReference.Instance.Folder, mapping: Shapes);

    Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.Item == "SelectionRange" && i.Outcome == MigrationOutcome.NeedsAttention
      && i.Detail.Contains("constructor call", StringComparison.Ordinal)), result.Report.ToMarkdown());
  }

  private sealed record Rule(string Type, Func<WinFormsTypeMap, WinFormsMemberMap, WinFormsTypeMap> Add, WinFormsMemberMap Map);

  private static Rule Property(string type, string name, WinFormsTranslation rule)
    => new(type, static (t, m) => t with { Properties = Replace(t.Properties, m) }, Translate(name, rule));

  private static Rule Method(string type, string name, WinFormsTranslation rule)
    => new(type, static (t, m) => t with { Methods = Replace(t.Methods, m) }, Translate(name, rule));

  private static Rule Event(string type, string name, WinFormsTranslation rule)
    => new(type, static (t, m) => t with { Events = Replace(t.Events, m) }, Translate(name, rule));

  private static WinFormsMemberMap Translate(string name, WinFormsTranslation rule) => new(name, WinFormsMemberKind.Translate, Translation: rule);

  private static List<WinFormsMemberMap> Replace(IReadOnlyList<WinFormsMemberMap> members, WinFormsMemberMap map)
    => [.. members.Where(m => m.Source != map.Source), map];

  private static WinFormsMapping With(WinFormsMapping mapping, params Rule[] rules) {
    var types = mapping.Types.ToDictionary(t => t.Source, StringComparer.Ordinal);
    foreach (var rule in rules) {
      var source = mapping.FindType(rule.Type)!.Source;
      types[source] = rule.Add(types[source], rule.Map);
    }
    return new(mapping.Version, mapping.Types.Select(t => types[t.Source]), mapping.Enums);
  }
}
