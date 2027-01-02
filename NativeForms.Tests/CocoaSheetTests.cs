using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Color = System.Drawing.Color;

namespace Hawkynt.NativeForms.Tests;


/// <summary>
/// Which window a Cocoa dialog hangs off (#746) and what counts as a change in the shared panels (#1026), as far as it can be checked without AppKit's main thread. The sheets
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

  [Test]
  public void Given_a_colour_with_a_name_When_the_panel_answers_it_without_Then_nothing_changed() => Assert.Multiple(() => {
    Assert.That(CocoaBackend.IsSameColor(Color.FromArgb(0, 0, 0), Color.Black), Is.True);
    Assert.That(CocoaBackend.IsSameColor(Color.FromArgb(0, 0, 0), Color.Transparent), Is.False);
    Assert.That(CocoaBackend.IsSameColor(Color.FromArgb(0, 0, 0), default), Is.True, "the panel has no alpha channel");
    Assert.That(CocoaBackend.IsSameColor(Color.FromArgb(0, 0, 1), Color.Black), Is.False);
  });

  [Test]
  public void Given_the_font_panels_answer_Then_font_and_colour_tell_a_change() {
    var untouched = new FontDialogResult(new Font("Helvetica", 9), Color.Black);
    Assert.Multiple(() => {
      Assert.That(CocoaBackend.IsSameChoice(new(new Font("Helvetica", 9), Color.FromArgb(0, 0, 0)), untouched), Is.True);
      Assert.That(CocoaBackend.IsSameChoice(new(new Font("Helvetica", 10), Color.Black), untouched), Is.False);
      Assert.That(CocoaBackend.IsSameChoice(new(new Font("Helvetica", 9, FontStyle.Bold), Color.Black), untouched), Is.False);
      Assert.That(CocoaBackend.IsSameChoice(new(new Font("Helvetica", 9), Color.Red), untouched), Is.False);
    });
  }
}
