namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: the cell members of <c>TableLayoutPanel</c> in code-behind convert unguarded.</summary>
[TestFixture]
internal sealed class WinFormsTableLayoutMembersTests {
  [Test]
  public void The_cell_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Host.cs"] = """
        using System.Windows.Forms;
        class Host : Form {
          readonly TableLayoutPanel grid = new TableLayoutPanel();
          readonly Button ok = new Button();
          public void Arrange() {
            grid.SetColumn(ok, grid.GetColumn(ok) + 1);
            grid.SetRow(ok, grid.GetRow(ok));
            grid.SetCellPosition(ok, new TableLayoutPanelCellPosition(1, 0));
            var cell = grid.GetPositionFromControl(ok);
            var other = grid.GetControlFromPosition(cell.Column, cell.Row + 1);
            int[] widths = grid.GetColumnWidths(), heights = grid.GetRowHeights();
            if (other != null && widths.Length > 0 && heights.Length > 0)
              other.Width = widths[0];
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Host.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL"), result.Files["Host.cs"]);
  }
}
