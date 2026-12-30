namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: paint code using the rest of <c>ControlPaint</c> converts and compiles against the compatibility package.</summary>
[TestFixture]
internal sealed class WinFormsControlPaintImportTests {
  [Test]
  public void Given_PaintCodeUsingDisabledImagesGlyphsAndAdornments_When_Imported_Then_ItCompilesUnguarded() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Controls.cs"] = """
        using System.Drawing;
        using System.Windows.Forms;
        class Gauge : Control {
          public Image Icon;
          protected override void OnPaint(PaintEventArgs e) {
            ControlPaint.DrawImageDisabled(e.Graphics, Icon, 2, 2, BackColor);
            ControlPaint.DrawComboButton(e.Graphics, new Rectangle(0, 0, 16, 20), ButtonState.Pushed);
            ControlPaint.DrawScrollButton(e.Graphics, 0, 0, 16, 16, ScrollButton.Up, ButtonState.Normal);
            ControlPaint.DrawCaptionButton(e.Graphics, ClientRectangle, CaptionButton.Close, ButtonState.Inactive);
            ControlPaint.DrawMenuGlyph(e.Graphics, ClientRectangle, MenuGlyph.Checkmark, ForeColor, BackColor);
            ControlPaint.DrawMixedCheckBox(e.Graphics, 0, 0, 13, 13, ButtonState.Checked);
            ControlPaint.DrawGrabHandle(e.Graphics, new Rectangle(0, 0, 7, 7), true, Enabled);
            ControlPaint.DrawGrid(e.Graphics, ClientRectangle, new Size(8, 8), BackColor);
            ControlPaint.DrawSelectionFrame(e.Graphics, Focused, ClientRectangle, Rectangle.Inflate(ClientRectangle, -4, -4), BackColor);
            using var pen = new Pen(ControlPaint.ContrastControlDark);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);

    Assert.That(result.Files["Controls.cs"], Does.Not.Contain("#if WINFORMS_ORIGINAL").And.Contain("ControlPaint.DrawImageDisabled(").And.Contain("ScrollButton.Up"));
  }
}
