namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The common dialog members of #769 convert unguarded: a dialog of the project's own, Reset, FileNames, OpenFile, the custom places and colours.</summary>
[TestFixture]
internal sealed class WinFormsCommonDialogTests {
  [Test]
  public void Dialog_members_and_an_own_CommonDialog_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System;
        using System.IO;
        using System.Windows.Forms;
        class OwnDialog : CommonDialog {
          public override void Reset() { }
          protected override bool RunDialog(IntPtr hwndOwner) => hwndOwner != IntPtr.Zero;
        }
        class Main : Form {
          void Go() {
            var own = new OwnDialog();
            own.Reset();
            own.ShowDialog(this);
            var open = new OpenFileDialog { Multiselect = true, ClientGuid = Guid.NewGuid() };
            open.CustomPlaces.Add(@"C:\Data");
            open.CustomPlaces.Add(new Guid("FDD39AD0-238F-46AF-ADB4-6C85480369C7"));
            open.CustomPlaces.Add(new FileDialogCustomPlace(@"C:\More"));
            if (open.ShowDialog() == DialogResult.OK) {
              FileDialog asBase = open;
              Text = asBase.FileNames.Length + open.SafeFileName + open.SafeFileNames.Length;
              using (Stream s = open.OpenFile()) { }
            }
            open.Reset();
            var save = new SaveFileDialog();
            using (Stream s = save.OpenFile()) { }
            var color = new ColorDialog { CustomColors = new[] { 0xFF, 0xFF00 } };
            int first = color.CustomColors[0];
            color.Reset();
            new FontDialog().Reset();
            new FolderBrowserDialog { ClientGuid = Guid.Empty }.Reset();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Main.cs"]);
  }
}
