namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: <c>DeviceDpi</c> converts unguarded, <c>LogicalToDeviceUnits</c> through the compatibility package.</summary>
[TestFixture]
internal sealed class WinFormsDeviceDpiTests {
  [Test]
  public void DeviceDpi_and_LogicalToDeviceUnits_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Pane.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Pane : UserControl {
          readonly Button ok = new Button();
          public void Scale() {
            if (DeviceDpi > 96)
              ok.Width = LogicalToDeviceUnits(75);
            ok.Size = ok.LogicalToDeviceUnits(new Size(75, 23));
            var margin = this.LogicalToDeviceUnits(4) + ok.DeviceDpi / 96;
            ok.Left = margin;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.Multiple(() => {
      Assert.That(result.Files["Pane.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Pane.cs"]);
      Assert.That(result.Files["Pane.cs"], Does.Contain("using Hawkynt.NativeForms.WinForms;"), result.Files["Pane.cs"]);
      
      Assert.That(result.Files["Pane.cs"], Does.Contain("this.LogicalToDeviceUnits(75)"), result.Files["Pane.cs"]);
    });
  }
}
