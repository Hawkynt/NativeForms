namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#715: code that casts a grid cell to its WinForms cell class and fills a combo box cell's own items carries over.</summary>
[TestFixture]
public sealed class WinFormsCellTypesImportTests {
  [Test]
  public void Given_AComboBoxCellsItemsFilledPerRow_Then_TheCodeCarriesOverAndCompiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Keys.cs"] = """
        using System.Windows.Forms;
        class Keys : Form {
          DataGridView dgv = new DataGridView();
          void dgv_RowsAdded(object sender, DataGridViewRowsAddedEventArgs e) {
            var cell = dgv[0, e.RowIndex] as DataGridViewComboBoxCell;
            if (cell.Items.Count == 0)
              foreach (var item in new string[] { "", "Ctrl", "Alt" })
                cell.Items.Add(item);
            var text = (DataGridViewTextBoxCell)dgv.Rows[e.RowIndex].Cells[1];
            var limit = text.MaxInputLength;
            if (dgv.CurrentCell is DataGridViewCheckBoxCell check && check.ThreeState)
              dgv.Text = limit.ToString();
          }
        }
        """,
    });
    var code = result.Files["Keys.cs"];

    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("as DataGridViewComboBoxCell").And.Contain("cell.Items.Add(item)"));
    });
    WinFormsConversionTests.Compile(result.Files);
  }
}
