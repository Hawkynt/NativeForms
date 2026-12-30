using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #129 on Win32: a <see cref="ThemePart"/> is drawn pixel for pixel as the stock controls draw it —
/// from the visual style when one is active, from the classic frame controls when not.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe class Win32VisualStylesTests {
  private const int _Size = 32;

  [SetUp]
  public void RequireWindows() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Draws through real GDI and uxtheme.");
  }

  [TearDown]
  public void Restore() {
    if (!OperatingSystem.IsWindows())
      return;

    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Auto;
    Win32VisualStyles.Reset();
  }

  /// <summary>Renders into a fresh white 32-bit surface and returns its pixels.</summary>
  private static uint[] Render(Action<nint> draw) {
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40, biWidth = _Size, biHeight = -_Size, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
      },
    };
    var dc = NativeMethods.CreateCompatibleDC(0);
    var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    var old = NativeMethods.SelectObject(dc, bitmap);
    try {
      new Win32Graphics(dc).FillRectangle(Color.White, new Rectangle(0, 0, _Size, _Size));
      draw(dc);
      NativeMethods.GdiFlush();
      return new ReadOnlySpan<uint>((void*)bits, _Size * _Size).ToArray();
    } finally {
      NativeMethods.SelectObject(dc, old);
      NativeMethods.DeleteObject(bitmap);
      NativeMethods.DeleteDC(dc);
    }
  }

  private static readonly Rectangle _Box = new(4, 4, 20, 20);

  private static NativeMethods.RECT BoxRect => new() { left = _Box.Left, top = _Box.Top, right = _Box.Right, bottom = _Box.Bottom };

  [TestCase(ThemePartState.Normal, 1)]
  [TestCase(ThemePartState.Checked, 5)]
  [TestCase(ThemePartState.Checked | ThemePartState.Disabled, 8)]
  [TestCase(ThemePartState.Mixed | ThemePartState.Pressed, 11)]
  public void Given_visual_styles_when_a_check_box_is_drawn_then_it_is_the_styles_own_part(ThemePartState state, int stateId) {
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Themed;
    var theme = NativeMethods.OpenThemeData(0, "BUTTON");
    Assume.That(theme, Is.Not.EqualTo((nint)0), "the desktop runs a visual style");
    try {
      var expected = Render(dc => {
        var rect = BoxRect;
        NativeMethods.DrawThemeBackground(theme, dc, 3, stateId, &rect, null);
      });

      var actual = Render(dc => Assert.That(new Win32Graphics(dc).DrawThemePart(ThemePart.CheckBox, state, _Box), Is.True));

      Assert.That(actual, Is.EqualTo(expected));
    } finally {
      NativeMethods.CloseThemeData(theme);
    }
  }

  [TestCase(ThemePartState.Normal, NativeMethods.DFCS_BUTTONCHECK)]
  [TestCase(ThemePartState.Checked, NativeMethods.DFCS_BUTTONCHECK | NativeMethods.DFCS_CHECKED)]
  [TestCase(ThemePartState.Mixed, NativeMethods.DFCS_BUTTON3STATE | NativeMethods.DFCS_CHECKED)]
  [TestCase(ThemePartState.Checked | ThemePartState.Disabled, NativeMethods.DFCS_BUTTONCHECK | NativeMethods.DFCS_CHECKED | NativeMethods.DFCS_INACTIVE)]
  public void Given_the_classic_theme_when_a_check_box_is_drawn_then_it_is_the_classic_frame_control(ThemePartState state, uint flags) {
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Classic;
    var expected = Render(dc => {
      var rect = BoxRect;
      NativeMethods.DrawFrameControl(dc, &rect, NativeMethods.DFC_BUTTON, flags);
    });

    var actual = Render(dc => Assert.That(new Win32Graphics(dc).DrawThemePart(ThemePart.CheckBox, state, _Box), Is.True));

    Assert.That(actual, Is.EqualTo(expected));
  }

  [TestCase(ThemePart.ScrollBarArrowUp, NativeMethods.DFCS_SCROLLUP)]
  [TestCase(ThemePart.ScrollBarArrowDown, NativeMethods.DFCS_SCROLLDOWN)]
  [TestCase(ThemePart.ScrollBarArrowLeft, NativeMethods.DFCS_SCROLLLEFT)]
  [TestCase(ThemePart.ScrollBarArrowRight, NativeMethods.DFCS_SCROLLRIGHT)]
  [TestCase(ThemePart.ComboDropDownButton, NativeMethods.DFCS_SCROLLCOMBOBOX)]
  public void Given_the_classic_theme_then_arrow_buttons_are_the_classic_scroll_frame_controls(ThemePart part, uint flags) {
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Classic;
    var expected = Render(dc => {
      var rect = BoxRect;
      NativeMethods.DrawFrameControl(dc, &rect, NativeMethods.DFC_SCROLL, flags);
    });

    var actual = Render(dc => new Win32Graphics(dc).DrawThemePart(part, ThemePartState.Normal, _Box));

    Assert.That(actual, Is.EqualTo(expected));
  }

  [Test]
  public void Given_the_classic_theme_then_the_tree_glyph_is_left_to_the_toolkit() {
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Classic;

    var drawn = true;
    var pixels = Render(dc => drawn = new Win32Graphics(dc).DrawThemePart(ThemePart.TreeGlyphCollapsed, ThemePartState.Normal, _Box));

    Assert.Multiple(() => {
      Assert.That(drawn, Is.False);
      Assert.That(pixels, Has.All.EqualTo(pixels[0]), "nothing painted");
    });
  }

  [Test]
  public void An_empty_rectangle_draws_nothing_and_counts_as_drawn() {
    var drawn = false;
    var pixels = Render(dc => drawn = new Win32Graphics(dc).DrawThemePart(ThemePart.CheckBox, ThemePartState.Checked, new Rectangle(4, 4, 0, 10)));

    Assert.Multiple(() => {
      Assert.That(drawn, Is.True);
      Assert.That(pixels, Has.All.EqualTo(pixels[0]));
    });
  }

  [TestCase(ThemePart.CheckBox, ThemePartState.Mixed | ThemePartState.Disabled, "BUTTON", 3, 12)]
  [TestCase(ThemePart.RadioButton, ThemePartState.Checked | ThemePartState.Hot, "BUTTON", 2, 6)]
  [TestCase(ThemePart.ScrollBarArrowUp, ThemePartState.Normal, "SCROLLBAR", 1, 1)]
  [TestCase(ThemePart.ScrollBarArrowRight, ThemePartState.Pressed, "SCROLLBAR", 1, 15)]
  [TestCase(ThemePart.ScrollBarArrowLeft, ThemePartState.Disabled, "SCROLLBAR", 1, 12)]
  [TestCase(ThemePart.ScrollBarThumbVertical, ThemePartState.Pressed, "SCROLLBAR", 3, 3)]
  [TestCase(ThemePart.ScrollBarTrackHorizontal, ThemePartState.Normal, "SCROLLBAR", 4, 1)]
  [TestCase(ThemePart.TreeGlyphExpanded, ThemePartState.Hot, "TREEVIEW", 2, 2)]
  [TestCase(ThemePart.HeaderItem, ThemePartState.Disabled, "HEADER", 1, 3)]
  [TestCase(ThemePart.SpinDown, ThemePartState.Pressed, "SPIN", 2, 3)]
  [TestCase(ThemePart.ProgressFill, ThemePartState.Normal, "PROGRESS", 5, 1)]
  [TestCase(ThemePart.ProgressFillVertical, ThemePartState.Normal, "PROGRESS", 6, 1)]
  [TestCase(ThemePart.ProgressTrackVertical, ThemePartState.Normal, "PROGRESS", 2, 1)]
  [TestCase(ThemePart.PushButton, ThemePartState.Default, "BUTTON", 1, 5)]
  [TestCase(ThemePart.PushButton, ThemePartState.Default | ThemePartState.Hot, "BUTTON", 1, 2)]
  [TestCase(ThemePart.PushButton, ThemePartState.Disabled, "BUTTON", 1, 4)]
  [TestCase(ThemePart.GroupBox, ThemePartState.Disabled, "BUTTON", 4, 2)]
  [TestCase(ThemePart.TextField, ThemePartState.Focused, "EDIT", 1, 5)]
  [TestCase(ThemePart.TextField, ThemePartState.ReadOnly, "EDIT", 1, 6)]
  [TestCase(ThemePart.TrackBarTrackVertical, ThemePartState.Normal, "TRACKBAR", 2, 1)]
  [TestCase(ThemePart.TrackBarThumbUp, ThemePartState.Pressed, "TRACKBAR", 5, 3)]
  [TestCase(ThemePart.TrackBarThumbDown, ThemePartState.Focused, "TRACKBAR", 4, 4)]
  [TestCase(ThemePart.TrackBarThumbRight, ThemePartState.Disabled, "TRACKBAR", 8, 5)]
  [TestCase(ThemePart.TabItem, ThemePartState.Checked, "TAB", 1, 3)]
  [TestCase(ThemePart.TabPane, ThemePartState.Normal, "TAB", 9, 0)]
  [TestCase(ThemePart.ScrollBarSizeBox, ThemePartState.Normal, "SCROLLBAR", 10, 1)]
  [TestCase(ThemePart.ScrollBarGripperVertical, ThemePartState.Normal, "SCROLLBAR", 9, 0)]
  public void Each_part_and_state_maps_to_its_style_class_part_and_state(ThemePart part, ThemePartState state, string cls, int partId, int stateId)
      => Assert.That(Win32VisualStyles.Map(part, state), Is.EqualTo((cls, partId, stateId)));

  [TestCase(96, 13)]
  [TestCase(120, 16)]
  [TestCase(144, 20)]
  [TestCase(192, 26)]
  public void Given_the_classic_theme_the_check_box_is_13_px_scaled(int dpi, int expected) {
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Classic;

    Assert.That(Win32VisualStyles.CheckBoxSize(dpi), Is.EqualTo(expected));
  }

  [Test]
  public void Given_visual_styles_the_check_box_is_the_styles_own_size_and_never_shrinks_with_the_dpi() {
    // A style ships its glyph at a few sizes (13 px, then 20 px from 144 dpi on a current Windows)
    // and the stock button draws whichever the style answers — so does the painted twin.
    Win32VisualStyles.Mode = Win32VisualStyles.RenderMode.Themed;

    var sizes = new[] { 96, 120, 144, 192 }.Select(Win32VisualStyles.CheckBoxSize).ToArray();

    Assert.Multiple(() => {
      Assert.That(sizes[0], Is.InRange(11, 16));
      Assert.That(sizes, Is.Ordered);
    });
  }
}
