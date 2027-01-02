using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1208: the captions of real Win32 buttons, check boxes, radio buttons and group boxes can be read under a dark theme of
/// the application, and have the visual style's look back without it. The windows print themselves into a picture, whose
/// pixels are read. Off Windows it is ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe class Win32WidgetThemeTests {
  private const int _Width = 160;
  private const int _Height = 60;

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static Control[] Widgets() => [
    new Button { Text = "HHHHHH" }, new CheckBox { Text = "HHHHHH" }, new RadioButton { Text = "HHHHHH" }, new GroupBox { Text = "HHHHHH" },
  ];

  /// <summary>The brightness of each widget's face and of its caption, after the start and after each step.</summary>
  private static (int Face, int Text)[][] Captions(Action<Form> prepare, params Action<Form>[] then) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Works on real Win32 widgets.");

    var form = new Form { ClientSize = new(200, 300) };
    var widgets = Widgets();
    for (var i = 0; i < widgets.Length; ++i) {
      widgets[i].Bounds = new(10, 10 + (70 * i), _Width, _Height);
      form.Controls.Add(widgets[i]);
    }

    prepare(form);
    var seen = new List<(int, int)[]>();
    string? failure = null;
    var timer = new Timer { Interval = 400 }; // the visual style fades from one look to the next
    timer.Tick += (_, _) => {
      try {
        Assert.That(widgets, Has.All.Property(nameof(Control.IsNativeWidget)).True);
        seen.Add([.. widgets.Select(static w => Caption(w))]);
        if (seen.Count <= then.Length) {
          then[seen.Count - 1](form);
          return;
        }
      } catch (Exception ex) {
        failure = ex.ToString();
      }

      timer.Stop();
      form.Close();
    };
    timer.Start();
    Application.Run(form, new Win32Backend());
    Assert.That(failure, Is.Null);
    return [.. seen];
  }

  private static (int Face, int Text) Caption(Control widget) {
    // A group box is a surface with the stock frame on it: whichever of the two draws the caption.
    var handle = ((Win32ControlPeer)widget.Peer!).Handle;
    var picture = widget.Peer is GroupBoxPeer group ? Print(handle, group.FrameHandle) : Print(handle);

    // The check glyph ends left of 24, a group box caption starts at 12 and ends above 20; the frame of a button is cut off.
    var area = widget switch {
      GroupBox => new Rectangle(14, 2, 30, 14),
      Button => new Rectangle(20, 10, 120, 40),
      _ => new Rectangle(26, 10, 60, 40),
    };
    // Most of the area is the face; the caption's strokes are what differs from it the most.
    var counts = new int[256];
    for (var y = area.Top; y < area.Bottom; ++y)
      for (var x = area.Left; x < area.Right; ++x) {
        var pixel = picture[(y * _Width) + x];
        ++counts[(int)(((pixel >> 16) & 0xFF) + ((pixel >> 8) & 0xFF) + (pixel & 0xFF)) / 3];
      }

    var face = Array.IndexOf(counts, counts.Max());
    var text = face;
    for (var grey = 0; grey < counts.Length; ++grey)
      if (counts[grey] > 0 && Math.Abs(grey - face) > Math.Abs(text - face))
        text = grey;

    return (face, text);
  }

  /// <summary>What the windows draw, one over the other, when they are asked to print themselves.</summary>
  private static uint[] Print(params nint[] handles) {
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40, biWidth = _Width, biHeight = -_Height, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
      },
    };
    var dc = NativeMethods.CreateCompatibleDC(0);
    var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    var old = NativeMethods.SelectObject(dc, bitmap);
    try {
      foreach (var handle in handles)
        NativeMethods.SendMessageW(handle, NativeMethods.WM_PRINTCLIENT, dc, 4); // PRF_CLIENT
      NativeMethods.GdiFlush();
      return new ReadOnlySpan<uint>((void*)bits, _Width * _Height).ToArray();
    } finally {
      NativeMethods.SelectObject(dc, old);
      NativeMethods.DeleteObject(bitmap);
      NativeMethods.DeleteDC(dc);
    }
  }

  private static void AssertDark((int Face, int Text)[] captions, string when) {
    Assert.That(captions.Select(static c => c.Face), Has.All.LessThan(0x40), $"{when}: dark faces");
    Assert.That(captions.Select(static c => c.Text), Has.All.GreaterThan(0xC0), $"{when}: light captions");
  }

  private static void AssertLight((int Face, int Text)[] captions, string when) {
    Assert.That(captions.Select(static c => c.Face), Has.All.GreaterThan(0xC0), $"{when}: light faces");
    Assert.That(captions.Select(static c => c.Text), Has.All.LessThan(0x60), $"{when}: dark captions");
  }

  [Test]
  public void Given_a_dark_application_theme_Then_every_caption_is_light_on_dark_until_the_theme_goes() {
    Application.Theme = DarkTheme.Instance;
    var seen = Captions(static _ => { }, static _ => Application.Theme = null, static _ => Application.Theme = DarkTheme.Instance);

    Assert.Multiple(() => {
      AssertDark(seen[0], "from the start");
      AssertDark(seen[2], "set while the form is open");
      AssertLight(seen[1], "without a theme");
    });
  }

  [Test]
  public void Given_a_theme_for_one_part_Then_only_that_widget_wears_it() {
    var seen = Captions(static form => form.Controls[1].ThemeOverride = DarkTheme.Instance);

    Assert.Multiple(() => {
      AssertDark([seen[0][1]], "the one with the theme");
      AssertLight([seen[0][0], seen[0][2], seen[0][3]], "the others");
    });
  }
}
