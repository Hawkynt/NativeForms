namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>SetFlowBreak</c>/<c>GetFlowBreak</c> in designer code and code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsFlowBreakTests {
  [Test]
  public void The_flow_break_calls_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Windows.Forms;
        class Main : Form {
          readonly FlowLayoutPanel flow = new FlowLayoutPanel();
          readonly Button first = new Button();
          public Main() {
            flow.Controls.Add(first);
            this.flow.SetFlowBreak(this.first, true);
            if (flow.GetFlowBreak(first))
              flow.SetFlowBreak(first, false);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Main.cs"]);
  }
}
