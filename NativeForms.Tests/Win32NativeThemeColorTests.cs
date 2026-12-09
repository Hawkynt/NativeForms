using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #122 on a real desktop: with an application theme set, a stock edit the application gave no colours
/// answers its <c>WM_CTLCOLOREDIT</c> with the theme's field colours; with the system theme it is left to
/// <c>DefWindowProc</c>, exactly as before. Off Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32NativeThemeColorTests {
  [LibraryImport("gdi32.dll")]
  private static partial uint GetBkColor(nint hdc);

  [LibraryImport("gdi32.dll")]
  private static partial uint GetTextColor(nint hdc);

  private static readonly Color _fieldBack = Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F);
  private static readonly Color _text = Color.FromArgb(0xFF, 0xF0, 0xE0, 0xD0);

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static uint ToColorRef(Color c) => (uint)(c.R | (c.G << 8) | (c.B << 16));

  /// <summary>What the window answered a text box's colour request with.</summary>
  private sealed record Answer(nint Brush, uint Back, uint Text);

  private static Answer AskForEditColours() {
    var form = new Form { Text = "theme colours", Size = new Size(200, 100) };
    var box = new TextBox { Bounds = new(10, 10, 120, 24) };
    form.Controls.Add(box);

    Answer? answer = null;
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      var dc = NativeMethods.CreateCompatibleDC(0);
      try {
        var window = ((WindowPeer)form.Peer!).Handle;
        var brush = NativeMethods.SendMessageW(window, NativeMethods.WM_CTLCOLOREDIT, dc, box.Handle);
        answer = new(brush, GetBkColor(dc), GetTextColor(dc));
      } catch (Exception ex) {
        failure = ex.ToString();
      } finally {
        NativeMethods.DeleteDC(dc);
        form.Close();
      }
    };
    timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
    return answer!;
  }

  [Test]
  public void Given_an_app_theme_the_edit_is_painted_in_the_field_colours() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 edit control.");

    Application.Theme = new StubTheme { FieldBackground = _fieldBack, ControlText = _text };

    var answer = AskForEditColours();

    Assert.Multiple(() => {
      Assert.That(answer.Brush, Is.Not.EqualTo((nint)0), "a brush of the theme's field colour");
      Assert.That(answer.Back, Is.EqualTo(ToColorRef(_fieldBack)));
      Assert.That(answer.Text, Is.EqualTo(ToColorRef(_text)));
    });
  }

  [Test]
  public void Given_the_system_theme_the_edit_is_left_to_the_default_handling() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 edit control.");

    var answer = AskForEditColours();

    // Nothing of the toolkit's: DefWindowProc answered with the system's own edit colours.
    Assert.Multiple(() => {
      Assert.That(answer.Back, Is.EqualTo(NativeMethods.GetSysColor(NativeMethods.COLOR_WINDOW)));
      Assert.That(answer.Text, Is.EqualTo(NativeMethods.GetSysColor(NativeMethods.COLOR_WINDOWTEXT)));
    });
  }
}
