namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>The cursor members of #769 convert unguarded: loading, comparing, moving, hiding, clipping, drawing and the extra stock shapes.</summary>
[TestFixture]
internal sealed class WinFormsCursorMembersTests {
  [Test]
  public void Cursor_members_convert_unguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Main.cs"] = """
        using System.Drawing;
        using System.IO;
        using System.Windows.Forms;
        class Main : Form {
          Cursor grab;
          void Go(Stream stream, string path, PaintEventArgs e) {
            grab = new Cursor(stream);
            var other = new Cursor(path);
            if (Cursor.Current != Cursors.WaitCursor && grab == other) Text = "same";
            Cursor.Position = new Point(10, 20);
            Cursor.Hide();
            Cursor.Show();
            Cursor.Clip = RectangleToScreen(ClientRectangle);
            Cursor.Clip = Rectangle.Empty;
            var hot = grab.HotSpot.X + grab.Size.Width;
            grab.Tag = hot;
            grab.Draw(e.Graphics, new Rectangle(0, 0, 32, 32));
            grab.DrawStretched(e.Graphics, ClientRectangle);
            Cursor = Cursors.PanEast;
            Cursor = Cursors.NoMove2D;
            Cursor = Cursors.UpArrow;
            grab.Dispose();
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Main.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("Cursors.PanEast"), result.Files["Main.cs"] + result.Report.ToMarkdown());
  }
}
