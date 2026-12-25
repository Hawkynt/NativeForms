using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#236: the migration report as a grid with jump-to-code.</summary>
[TestFixture]
internal sealed class MigrationReportWindowTests {
  private sealed class ScriptedPrompts : IMigrationReportPrompts {
    public List<(string File, int Line)> Opened { get; } = [];
    public List<string> Errors { get; } = [];

    public void OpenCode(string file, int line) => this.Opened.Add((file, line));

    public void ShowError(string message) => this.Errors.Add(message);
  }

  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-report-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(Path.Combine(_root, "Forms"));
    File.WriteAllText(Path.Combine(_root, "Forms", "MainForm.Designer.cs"), "// designer");
  }

  [TearDown]
  public void TearDown() {
    try {
      Directory.Delete(_root, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private static MigrationReport Sample() {
    var report = new MigrationReport();
    report.Add(new("Forms/MainForm.Designer.cs", 12, "button1.Text", MigrationOutcome.Mapped, "Same name and meaning."));
    report.Add(new("Forms/MainForm.Designer.cs", 7, "chart1 (Chart)", MigrationOutcome.Fallback, "A placeholder Panel keeps its bounds."));
    report.Add(new("Forms/MainForm.cs", 8, "this.chart1.Series.Clear();", MigrationOutcome.NeedsAttention, "Kept under #if WINFORMS_ORIGINAL."));
    report.Add(new("Forms/MainForm.Designer.cs", 20, "link1.UseMnemonic", MigrationOutcome.Fallback, "No mnemonic.") { MovedTo = "MainForm.cs:30" });
    return report;
  }

  [Test]
  public void Given_AReportFile_When_Opened_Then_EveryEntryShows_TheOnesNeedingAttentionFirst() {
    var path = Path.Combine(_root, "migration.json");
    File.WriteAllText(path, Sample().ToJson());

    var window = MigrationReportWindow.Open(new ScriptedPrompts(), path);

    Assert.Multiple(() => {
      Assert.That(window.Grid.Columns.Select(c => c.HeaderText), Is.EqualTo(new[] { "File", "Line", "Item", "Outcome", "Detail" }));
      Assert.That(window.VisibleItems.Select(i => i.Item), Is.EqualTo(new[] { "this.chart1.Series.Clear();", "chart1 (Chart)", "link1.UseMnemonic", "button1.Text" }));
      Assert.That(window.SummaryText, Is.EqualTo("1 need attention, 2 fallbacks, 0 adjusted, 1 mapped"));
      Assert.That(window.Grid.Columns[4].ValueSelector(window.VisibleItems[2]), Is.EqualTo("No mnemonic. Moved to MainForm.cs:30."));
    });
  }

  [Test]
  public void Given_AFilter_Then_OnlyThatOutcomeShows() {
    var window = new MigrationReportWindow(new ScriptedPrompts(), Sample(), _root) { ShownOutcome = MigrationOutcome.Fallback };

    Assert.That(window.VisibleItems.Select(i => i.Line), Is.EqualTo(new[] { 7, 20 }));
  }

  [Test]
  public void Given_AnEntry_When_Opened_Then_ItsFileOpensAtItsLine_AndAMissingFileIsReported() {
    var prompts = new ScriptedPrompts();
    var window = new MigrationReportWindow(prompts, Sample(), _root) { ShownOutcome = MigrationOutcome.Fallback };

    window.Grid.SelectedItem = window.VisibleItems[0];
    var opened = window.OpenSelected();
    window.ShownOutcome = MigrationOutcome.NeedsAttention;
    window.Grid.SelectedItem = window.VisibleItems[0];
    var missing = window.OpenSelected();

    Assert.Multiple(() => {
      Assert.That(opened, Is.True);
      Assert.That(prompts.Opened.Single(), Is.EqualTo((Path.Combine(_root, "Forms", "MainForm.Designer.cs"), 7)));
      Assert.That(missing, Is.False);
      Assert.That(prompts.Errors.Single(), Does.Contain("Forms/MainForm.cs"));
    });
  }

  [Test]
  public void Given_AnEntryOfAConvertedVisualBasicFile_When_Opened_Then_TheConvertedCSharpLineOpens() {
    // #620: the .vb file is gone after the import; its entry names where the code went.
    File.WriteAllText(Path.Combine(_root, "Forms", "MainForm.cs"), "// converted");
    var report = new MigrationReport();
    report.Add(new("Forms/MainForm.vb", 6, "MsgBox", MigrationOutcome.NeedsAttention, "Choose the buttons.") { ConvertedTo = "Forms/MainForm.cs:14" });
    report.Add(new("Forms/MainForm.cs", 9, "CS1061", MigrationOutcome.NeedsAttention, "No Focus.") { ConvertedFrom = "Forms/MainForm.vb:5" });
    var prompts = new ScriptedPrompts();
    var window = new MigrationReportWindow(prompts, report, _root);

    window.Grid.SelectedItem = window.VisibleItems.Single(i => i.Item == "MsgBox");
    var opened = window.OpenSelected();

    Assert.Multiple(() => {
      Assert.That(opened, Is.True);
      Assert.That(prompts.Opened.Single(), Is.EqualTo((Path.Combine(_root, "Forms", "MainForm.cs"), 14)));
      Assert.That(prompts.Errors, Is.Empty);
      Assert.That(window.Grid.Columns[4].ValueSelector(window.VisibleItems.Single(i => i.Item == "MsgBox")), Is.EqualTo("Choose the buttons. Converted to Forms/MainForm.cs:14."));
      Assert.That(window.Grid.Columns[4].ValueSelector(window.VisibleItems.Single(i => i.Item == "CS1061")), Is.EqualTo("No Focus. Converted from Forms/MainForm.vb:5."));
    });
  }

  [Test]
  public void Given_ATextThatIsNoReport_When_Opened_Then_ItIsRefused() {
    var path = Path.Combine(_root, "other.json");
    File.WriteAllText(path, """{ "name": "x" }""");

    Assert.Throws<FormatException>(() => MigrationReportWindow.Open(new ScriptedPrompts(), path));
  }

  [TestCase("report", "migration.json")]
  public void Given_TheReportCommand_Then_TheFileOpensAsAReport(string command, string file) {
    var line = DesignerCommandLine.Parse([command, file]);

    Assert.Multiple(() => {
      Assert.That(line.Report, Is.True);
      Assert.That(line.Resources, Is.False);
      Assert.That(line.File, Is.EqualTo(file));
      Assert.That(DesignerCommandLine.Parse(["report"]).Error, Does.Contain("needs a migration report"));
    });
  }
}
