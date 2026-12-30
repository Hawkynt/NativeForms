using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #565 on a real desktop: while a typed character is being reported the Win32 text box peer says
/// where that edit began, for every character rather than only the first. The peer measures the
/// edit against the text it last knew, so that text has to follow the user's edits, not only the
/// ones the core pushed. Off Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32TextBoxEditStartTests {
  /// <summary>Types <paramref name="characters"/> into a fresh box and records the edit start the
  /// peer reports during each change notification.</summary>
  private static List<int> TypeAndRecordEditStarts(TextBox box, string characters) {
    var form = new Form { Text = "edit start", Size = new Size(240, 120) };
    box.Bounds = new(10, 10, 160, 24);
    form.Controls.Add(box);

    var starts = new List<int>();
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        var peer = (TextBoxPeer)box.Peer!;
        peer.TextChangedByUser += (_, _) => starts.Add(peer.GetSelection().Start);
        foreach (var c in characters)
          NativeMethods.SendMessageW(peer.Handle, NativeMethods.WM_CHAR, c, 0);
      } catch (Exception ex) {
        failure = ex.ToString();
      } finally {
        form.Close();
      }
    };
    timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
    return starts;
  }

  [Test]
  public void Given_an_empty_text_box_when_three_characters_are_typed_then_each_edit_starts_where_the_caret_stood() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 edit control.");

    var box = new TextBox();
    var starts = TypeAndRecordEditStarts(box, "abc");

    Assert.Multiple(() => {
      Assert.That(starts, Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(box.Text, Is.EqualTo("abc"));
    });
  }

  [Test]
  public void Given_a_rich_text_box_when_three_characters_are_typed_then_each_edit_starts_where_the_caret_stood() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 rich edit control.");

    var box = new RichTextBox();
    var starts = TypeAndRecordEditStarts(box, "abc");

    Assert.Multiple(() => {
      Assert.That(starts, Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(box.Text, Is.EqualTo("abc"));
    });
  }
}
