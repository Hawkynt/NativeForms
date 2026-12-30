using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Reads of properties the mapping drops (#716): the value NativeForms always has, or a report by the importer.</summary>
[TestFixture]
internal sealed class DroppedReadsTests {
  private static WinFormsConversionResult Convert(string members) => WinFormsConverter.Convert(new Dictionary<string, string> {
    ["Orders.cs"] = $$"""
      using System.Windows.Forms;
      namespace Sample;
      public class Orders : UserControl {
        private DataGridView grid = new DataGridView();
        private DataGridViewLinkColumn link = new DataGridViewLinkColumn();
        private Button save = new Button();
        private DataGridView[] all = new DataGridView[0];
        {{members}}
      }
      """,
  }, WinFormsReference.Instance.Folder);

  private static MigrationItem[] Reads(WinFormsConversionResult result, string item) => [.. result.Report.Items.Where(i => i.Item == item)];

  private static MigrationItem[] CompilerErrors(WinFormsConversionResult result) => [.. result.Report.Items.Where(static i => i.Item.StartsWith("CS", StringComparison.Ordinal))];

  [Test]
  public void Given_AReadWithOneAnswer_When_Imported_Then_ItBecomesThatValueAndIsReported() {
    var result = Convert("""
        public bool Off => grid.ImeMode == ImeMode.Off;
        public void Apply() {
          var before = grid.ImeMode;
          grid.ImeMode = ImeMode.Disable;
          if (!save.UseVisualStyleBackColor || this.ImeMode == ImeMode.On) save.Text = "old";
          grid.ImeMode = before;
        }
      """);
    var code = result.Files["Orders.cs"];

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("var before = global::Hawkynt.NativeForms.ImeMode.NoControl;").And.Contain("if (!true ||"), code);
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(Reads(result, "DataGridView.ImeMode").Select(static i => i.Outcome).ToArray(), Has.Length.EqualTo(4).And.All.EqualTo(MigrationOutcome.Adjusted));
      Assert.That(Reads(result, "Button.UseVisualStyleBackColor").Single().Detail, Does.Contain("Reads true"));
      Assert.That(CompilerErrors(result), Is.Empty);
    });
  }

  [TestCase("if (link.LinkColor == System.Drawing.Color.Red) save.Text = \"red\";", "DataGridViewLinkColumn.LinkColor")]
  [TestCase("save.BackColor = link.LinkColor;", "DataGridViewLinkColumn.LinkColor")]
  [TestCase("save.Text = link?.LinkColor.ToString();", "DataGridViewLinkColumn.LinkColor")]
  [TestCase("if (link is { TrackVisitedState: true }) save.Text = \"tracked\";", "DataGridViewLinkColumn.TrackVisitedState")]
  [TestCase("if (all[0].ImeMode == ImeMode.Off) save.Text = \"off\";", "DataGridView.ImeMode")]
  public void Given_AReadWithoutAnAnswer_When_Imported_Then_TheImporterReportsItAndKeepsTheStatement(string statement, string item) {
    var result = Convert($$"""
        public void Apply() {
          save.Text = "before"; // stays
          {{statement}} // note
          save.Text = "after";
        }
      """);
    var code = result.Files["Orders.cs"];

    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      var read = Reads(result, item).Single();
      Assert.That((read.Line, read.Outcome, read.Original), Is.EqualTo((10, MigrationOutcome.NeedsAttention, statement)));
      Assert.That(read.Detail, Does.Contain("Reads a setting NativeForms does not have.").And.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(CompilerErrors(result), Is.Empty, "the importer found it, not the compiler check");
      Assert.That(code.Split("#if WINFORMS_ORIGINAL"), Has.Length.EqualTo(2), code);
      Assert.That(code, Does.Contain("save.Text = \"before\"; // stays").And.Contain("// note").And.Contain("save.Text = \"after\";"), code);
    });
  }

  [Test]
  public void Given_AReadThatIsNoStatementOfItsOwn_When_Imported_Then_ItIsReportedWithWhatToDo() {
    var read = Reads(Convert("public System.Drawing.Color Link => link.LinkColor;"), "DataGridViewLinkColumn.LinkColor").Single();
    Assert.That((read.Outcome, read.Detail), Is.EqualTo((MigrationOutcome.NeedsAttention,
      "Reads a setting NativeForms does not have. Links take the theme's link colour. Replace the read.")));
  }

  [Test]
  public void Given_AProjectsOwnPropertyOrANameOnly_When_Imported_Then_NothingIsTakenForADroppedRead() {
    var result = Convert("""
        private sealed class Own : Button { public new int ImeMode => 3; }
        private Own own = new Own();
        public int Mode => own.ImeMode;
      """);
    Assert.Multiple(() => {
      Assert.That(result.Files["Orders.cs"], Does.Contain("own.ImeMode"));
      Assert.That(result.Report.Items.Where(static i => i.Item.EndsWith(".ImeMode", StringComparison.Ordinal)), Is.Empty);
    });
  }

  [Test]
  public void Given_TheMapping_Then_OnlyDroppedPropertiesCarryAReadValue_AndEachIsAnExpression() {
    foreach (var type in WinFormsMapping.Default.Types)
      foreach (var member in type.Properties.Where(static p => p.ReadsAs is not null))
        Assert.That((member.Kind, SyntaxFactory.ParseExpression(member.ReadsAs!).ContainsDiagnostics), Is.EqualTo((WinFormsMemberKind.Drop, false)), $"{type.Source}.{member.Source}");
  }
}
