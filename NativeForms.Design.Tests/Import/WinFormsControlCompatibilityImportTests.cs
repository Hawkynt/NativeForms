namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: code using the smaller Control members imports unguarded and compiles.</summary>
[TestFixture]
internal sealed class WinFormsControlCompatibilityImportTests {
  private static string Converts(string classes, bool guarded = false) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Controls.cs"] = $$"""
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        {{classes}}
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Controls.cs"];
    if (!guarded)
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
    return code;
  }

  [Test]
  public void Given_ADerivedControlUsingTheProtectedHelpers_When_Imported_Then_ItCompiles() {
    var code = Converts("""
      class Dial : Control {
        protected override Padding DefaultMargin => new Padding(6);
        protected override Padding DefaultPadding => new Padding(2);
        protected override Size DefaultMinimumSize => new Size(10, 10);
        protected override Size DefaultMaximumSize => new Size(500, 500);
        protected override Cursor DefaultCursor => Cursors.Hand;
        protected override bool ScaleChildren => false;
        protected override void OnMouseMove(MouseEventArgs e) {
          base.OnMouseMove(e);
          ResetMouseEventArgs();
        }
        protected override void OnPaint(PaintEventArgs e) {
          var line = FontHeight;
          var align = RtlTranslateContent(ContentAlignment.TopLeft);
          var side = RtlTranslateLeftRight(LeftRightAlignment.Left);
          var column = RtlTranslateHorizontal(HorizontalAlignment.Left);
          NotifyInvalidate(ClientRectangle);
          if (Controls.Count > 0)
            InvokePaint(Controls[0], e);
        }
        public bool Accepts(char c) => IsMnemonic(c, Text) && CanSelect && !IsMirrored;
        public string About => CompanyName + ProductName + ProductVersion + DefaultBackColor + DefaultForeColor;
      }
      """);
    Assert.That(code, Does.Contain("ResetMouseEventArgs();").And.Contain("RtlTranslateHorizontal(global::Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleLeft)"));
  }

  [Test]
  public void Given_ContextMenuChangedAndTheCrossThreadSwitch_When_Imported_Then_TheMenuEventIsTheStripsAndTheSwitchIsDropped() {
    var code = Converts("""
      class Shell : UserControl {
        public Shell() {
          Control.CheckForIllegalCrossThreadCalls = false;
          ContextMenuChanged += (s, e) => Invalidate(new Rectangle(0, 0, 4, 4), true);
          Scale(2f, 2f);
          ResetBindings();
          ResetRightToLeft();
        }
        protected override void OnContextMenuChanged(EventArgs e) => base.OnContextMenuChanged(e);
      }
      """, guarded: true);
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("ContextMenuStripChanged +=").And.Contain("protected override void OnContextMenuStripChanged(EventArgs e) => base.OnContextMenuStripChanged(e);"));
      Assert.That(code, Does.Contain("#if WINFORMS_ORIGINAL\nControl.CheckForIllegalCrossThreadCalls = false;\n#endif"), "the switch is kept only as the original");
      Assert.That(code.Split("#if WINFORMS_ORIGINAL").Length, Is.EqualTo(2), "nothing else is guarded");
    });
  }
}
