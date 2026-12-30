namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// <c>BeginInit</c> and <c>EndInit</c> on components a project derives from the framework's (#1173): the cast to
/// <c>ISupportInitialize</c> built, and threw when the form opened.
/// </summary>
[TestFixture]
internal sealed class OwnControlInitializationTests {
  private static readonly string[] Types = [
    "PictureBox", "NumericUpDown", "TrackBar", "SplitContainer", "DataGridView", "BindingNavigator", "BindingSource",
    "System.Windows.Forms.DataVisualization.Charting.Chart",
  ];

  // NativeForms' ErrorProvider is sealed: a class derived from it is reported.
  private static readonly string[] FrameworkTypes = [.. Types, "ErrorProvider"];

  // Those whose two methods are public in WinForms, not only the interface's.
  private static readonly string[] PublicTypes = ["NumericUpDown", "TrackBar", "SplitContainer", "BindingNavigator", "System.Windows.Forms.DataVisualization.Charting.Chart"];

  private static string Designer(string begin, string end) => $$"""
    namespace Demo;
    partial class Main {
      private OwnBox box;
      private void InitializeComponent() {
        this.box = new OwnBox();
        {{begin}};
        this.SuspendLayout();
        this.Name = "Main";
        {{end}};
        this.ResumeLayout(false);
      }
    }
    """;

  private const string Cast = "((System.ComponentModel.ISupportInitialize)(this.box))";

  private static WinFormsConversionResult Convert(string classes, string begin = Cast + ".BeginInit()", string end = Cast + ".EndInit()", string code = "", string? references = null)
    => WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.Designer.cs"] = Designer(begin, end),
      ["Main.cs"] = $$"""
        using System.ComponentModel;
        using System.Windows.Forms;
        namespace Demo;
        public partial class Main : Form { public Main() { InitializeComponent(); } {{code}} }
        {{classes}}
        """,
    }, referenceDirectory: references ?? WinFormsReference.Instance.Folder);

  private static void AssertGone(WinFormsConversionResult result, int reported = 2) {
    var all = string.Join("\n", result.Files.Values);
    WinFormsConversionTests.Compile(result.Files);
    Assert.Multiple(() => {
      Assert.That(all, Does.Not.Contain("BeginInit()").And.Not.Contain("EndInit()"));
      Assert.That(result.Report.Items.Count(static i => i.Item.EndsWith("Init", StringComparison.Ordinal) && i.Detail.StartsWith("Dropped: ", StringComparison.Ordinal)), Is.EqualTo(reported));
    });
  }

  [TestCaseSource(nameof(Types))]
  public void Given_AnOwnComponent_When_InitializedThroughTheInterface_Then_TheCallsGo(string type)
    => AssertGone(Convert($"public class OwnBox : {type} {{ }}"));

  [TestCaseSource(nameof(PublicTypes))]
  public void Given_AnOwnComponent_When_InitializedDirectly_Then_TheCallsGo(string type)
    => AssertGone(Convert($"public class OwnBox : {type} {{ }}", "this.box.BeginInit()", "this.box.EndInit()"));

  [TestCaseSource(nameof(FrameworkTypes))]
  public void Given_AComponentOfTheFramework_When_CodeInitializesIt_Then_TheCallsGo(string type)
    => AssertGone(Convert("public class OwnBox : PictureBox { }",
      code: $"private {type} other; void Fill(bool on) {{ ((ISupportInitialize)other).BeginInit(); if (on) ((ISupportInitialize)this.other).EndInit(); }}"), 4);

  [Test]
  public void Given_AComponentTwoClassesDown_When_Converted_Then_TheCallsGo()
    => AssertGone(Convert("public class OwnBox : Middle<int> { } public class Middle<T> : DataGridView { }"));

  [Test]
  public void Given_NoReferencePack_When_Converted_Then_TheCallsGo()
    => AssertGone(Convert("public class OwnBox : PictureBox { }", references: Path.Combine(TestContext.CurrentContext.WorkDirectory, "no-pack")));

  [TestCase("public class OwnBox : PictureBox, ISupportInitialize { public void BeginInit() { } public void EndInit() { } }")]
  [TestCase("public class OwnBox : Middle { } public class Middle : PictureBox, ISupportInitialize { void ISupportInitialize.BeginInit() { } void ISupportInitialize.EndInit() { } }")]
  [TestCase("public class OwnBox : TrackBar, IBox { void ISupportInitialize.BeginInit() { } void ISupportInitialize.EndInit() { } } public interface IBox : ISupportInitialize { }")]
  [TestCase("public class OwnBox : UserControl, ISupportInitialize { public void BeginInit() { } public void EndInit() { } }", "this.box")]
  [TestCase("public class OwnBox : TrackBar { public new void BeginInit() { } public new void EndInit() { } }", "this.box")]
  [TestCase("public class OwnBox : UserControl, ISupportInitialize { public void BeginInit() { } public void EndInit() { } }")]
  public void Given_AComponentWithTheMethodsOfItsOwn_When_Converted_Then_TheCallsStay(string classes, string receiver = Cast) {
    var result = Convert(classes, receiver + ".BeginInit()", receiver + ".EndInit()");
    WinFormsConversionTests.Compile(result.Files);
    Assert.That(result.Files["Main.Designer.cs"], Does.Contain(receiver + ".BeginInit()").And.Contain(receiver + ".EndInit()"));
  }

  [TestCaseSource(nameof(Types))]
  public void Given_AVisualBasicProject_When_Converted_Then_TheCallsGo(string type) {
    var (files, _) = VbTestConverter.ConvertProject(new Dictionary<string, string> {
      ["Main.Designer.vb"] = """
        Partial Class Main
            Inherits System.Windows.Forms.Form
            Private Sub InitializeComponent()
                Me.box = New OwnBox()
                CType(Me.box, System.ComponentModel.ISupportInitialize).BeginInit()
                Me.SuspendLayout()
                Me.Name = "Main"
                CType(Me.box, System.ComponentModel.ISupportInitialize).EndInit()
                Me.ResumeLayout(False)
            End Sub
            Friend WithEvents box As OwnBox
        End Class
        """,
      ["Main.vb"] = $"""
        Public Class Main
            Public Sub New()
                InitializeComponent()
            End Sub
            Private Sub Fill()
                DirectCast(box, System.ComponentModel.ISupportInitialize).BeginInit()
                DirectCast(box, System.ComponentModel.ISupportInitialize).EndInit()
            End Sub
        End Class
        Public Class OwnBox
            Inherits {type}
        End Class
        """,
    }, checks: false);
    AssertGone(WinFormsConverter.Convert(files.ToDictionary(static f => Path.ChangeExtension(f.Key, ".cs"), static f => f.Value), referenceDirectory: WinFormsReference.Instance.Folder), 4);
  }
}
