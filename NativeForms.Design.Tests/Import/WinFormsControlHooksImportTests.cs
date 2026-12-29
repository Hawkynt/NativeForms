namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#770: a control overriding the parent-changed, client-size, select, mnemonic, scaling and DPI hooks imports unguarded and compiles.</summary>
[TestFixture]
internal sealed class WinFormsControlHooksImportTests {
  [Test]
  public void Given_AControlOverridingTheHooks_When_Imported_Then_EveryOverrideIsKeptAndCompiles() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Controls.cs"] = """
        using System;
        using System.Drawing;
        using System.Windows.Forms;
        class Gauge : Control {
          int _gap = 4;
          public Gauge() {
            CreateControl();
            UpdateBounds();
            UpdateBounds(0, 0, 10, 10);
            UpdateBounds(0, 0, 10, 10, 8, 8);
          }
          protected override void OnParentBackColorChanged(EventArgs e) => base.OnParentBackColorChanged(e);
          protected override void OnParentForeColorChanged(EventArgs e) => base.OnParentForeColorChanged(e);
          protected override void OnParentFontChanged(EventArgs e) => base.OnParentFontChanged(e);
          protected override void OnParentCursorChanged(EventArgs e) => base.OnParentCursorChanged(e);
          protected override void OnParentEnabledChanged(EventArgs e) => base.OnParentEnabledChanged(e);
          protected override void OnParentVisibleChanged(EventArgs e) => base.OnParentVisibleChanged(e);
          protected override void OnParentRightToLeftChanged(EventArgs e) => base.OnParentRightToLeftChanged(e);
          protected override void OnParentBackgroundImageChanged(EventArgs e) => base.OnParentBackgroundImageChanged(e);
          protected override void OnParentBindingContextChanged(EventArgs e) => base.OnParentBindingContextChanged(e);
          protected override void SetClientSizeCore(int x, int y) => base.SetClientSizeCore(x, y);
          protected override Size SizeFromClientSize(Size clientSize) => base.SizeFromClientSize(clientSize);
          protected override void Select(bool directed, bool forward) => base.Select(directed, forward);
          protected override bool ProcessMnemonic(char charCode) => charCode == 'G' || base.ProcessMnemonic(charCode);
          protected override bool IsInputChar(char charCode) => charCode == ' ' || base.IsInputChar(charCode);
          protected override bool ProcessDialogChar(char charCode) => charCode == '1' || base.ProcessDialogChar(charCode);
          protected override void ScaleControl(SizeF factor, BoundsSpecified specified) => base.ScaleControl(factor, specified);
          protected override Rectangle GetScaledBounds(Rectangle bounds, SizeF factor, BoundsSpecified specified)
              => base.GetScaledBounds(bounds, factor, specified);
          protected override void RescaleConstantsForDpi(int deviceDpiOld, int deviceDpiNew) {
            base.RescaleConstantsForDpi(deviceDpiOld, deviceDpiNew);
            _gap = _gap * deviceDpiNew / deviceDpiOld;
          }
        }
        """,
    }, WinFormsReference.Instance.Folder);
    WinFormsConversionTests.Compile(result.Files);
    var code = result.Files["Controls.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if WINFORMS_ORIGINAL"), code);
      Assert.That(code, Does.Contain("protected override void Select(bool directed, bool forward)"));
      Assert.That(code, Does.Contain("protected override bool ProcessMnemonic(char charCode)"));
      Assert.That(code, Does.Contain("protected override bool IsInputChar(char charCode)"));
      Assert.That(code, Does.Contain("protected override bool ProcessDialogChar(char charCode)"));
    });
  }
}
