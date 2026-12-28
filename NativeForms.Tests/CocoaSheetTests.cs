using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Which window a Cocoa dialog hangs off (#746), as far as it can be checked without AppKit's main thread. The sheets
/// themselves are shown and closed by the macOS gallery probe.
/// </summary>
[TestFixture]
internal sealed class CocoaSheetTests {
  [Test]
  public void Given_a_window_without_a_sheet_Then_the_dialog_hangs_off_it()
      => Assert.That(CocoaBackend.Innermost(1, _ => 0), Is.EqualTo((nint)1));

  [Test]
  public void Given_a_sheet_over_a_sheet_Then_the_dialog_hangs_off_the_last()
      => Assert.That(CocoaBackend.Innermost(1, window => window < 3 ? window + 1 : 0), Is.EqualTo((nint)3));

  [Test]
  public void Given_no_owner_or_another_backends_window_Then_the_dialog_is_application_modal() => Assert.Multiple(() => {
    Assert.That(CocoaBackend.SheetParent(null), Is.EqualTo((nint)0));
    Assert.That(CocoaBackend.SheetParent(new HeadlessBackend().CreateWindow()), Is.EqualTo((nint)0));
  });
}
