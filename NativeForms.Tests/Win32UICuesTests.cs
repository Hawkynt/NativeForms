using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #632 on a real desktop: a Win32 form starts with its focus rectangles and mnemonic underlines hidden,
/// as a Windows Forms form does, unless the user asked for keyboard cues always; the first Tab shows the
/// focus rectangles and the first Alt the underlines. Off Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32UICuesTests {
  /// <summary>RedrawWindow: invalidate the window as well as painting it now.</summary>
  private const uint RDW_INVALIDATE = 0x0001;

  private static bool KeyboardCuesAlwaysShown
      => RuntimeNative.SystemParametersInfoW(NativeMethods.SPI_GETKEYBOARDCUES, 0, out var on, 0) && on != 0;

  /// <summary>Runs <paramref name="probe"/> once <paramref name="form"/> is up, then closes it.</summary>
  private static void WhileShown(Form form, Action probe) {
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      try {
        probe();
      } catch (Exception ex) {
        failure = ex.ToString();
      } finally {
        form.Close();
      }
    };
    timer.Start();
    Application.Run(form, new Win32Backend());

    Assert.That(failure, Is.Null);
  }

  /// <summary>A key as the message loop sees it, before dispatch, addressed to <paramref name="hwnd"/>.</summary>
  private static void PressKey(nint hwnd, uint message, int virtualKey)
      => WindowPeer.DispatchUICues(new NativeMethods.MSG { hwnd = hwnd, message = message, wParam = (nuint)virtualKey });

  private static void PaintNow(Form form)
      => NativeMethods.RedrawWindow(
          ((WindowPeer)form.WindowPeer!).Handle,
          0,
          0,
          RDW_INVALIDATE | NativeMethods.RDW_UPDATENOW | NativeMethods.RDW_ALLCHILDREN);

  [Test]
  public void Given_a_fresh_form_then_it_hides_both_cues_unless_keyboard_cues_are_always_on() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 window.");

    var form = new Form { Text = "cues", Size = new Size(200, 100) };
    var cues = UICues.Shown;
    WhileShown(form, () => cues = form.WindowPeer!.UICues);

    Assert.That(cues, Is.EqualTo(KeyboardCuesAlwaysShown ? UICues.Shown : UICues.None));
  }

  [Test]
  public void Given_hidden_cues_when_Tab_then_Alt_are_pressed_then_the_focus_rectangles_then_the_underlines_appear() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 window.");
    if (KeyboardCuesAlwaysShown)
      Assert.Ignore("The user shows keyboard cues always, so a window never hides them.");

    var form = new Form { Text = "cues", Size = new Size(200, 100) };
    var button = new Button { Text = "&Go", Bounds = new(10, 10, 75, 23) };
    form.Controls.Add(button);
    var heard = new List<UICues>();
    form.ChangeUICues += (_, e) => heard.Add(e.Changed);
    UICues afterTab = default, afterAlt = default;
    WhileShown(form, () => {
      var child = ((Win32ControlPeer)button.Peer!).Handle;
      PressKey(child, NativeMethods.WM_KEYDOWN, NativeMethods.VK_TAB);
      afterTab = form.WindowPeer!.UICues;
      PressKey(child, NativeMethods.WM_SYSKEYDOWN, NativeMethods.VK_MENU);
      afterAlt = form.WindowPeer!.UICues;
    });

    Assert.Multiple(() => {
      Assert.That(afterTab, Is.EqualTo(UICues.ShowFocus));
      Assert.That(afterAlt, Is.EqualTo(UICues.Shown));
      Assert.That(heard, Is.EqualTo(new[] { UICues.ChangeFocus, UICues.ChangeKeyboard }));
    });
  }

  /// <summary>The corpus sample vertical-tabs (#568): its handler tests <c>e.State == DrawItemState.Selected</c>.</summary>
  [Test]
  public void Given_a_mouse_only_focus_then_an_owner_drawn_tab_is_Selected_without_Focus_until_Tab_is_pressed() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 window.");
    if (KeyboardCuesAlwaysShown)
      Assert.Ignore("The user shows keyboard cues always, so a window never hides them.");

    var form = new Form { Text = "tabs", Size = new Size(300, 200) };
    var tabs = new TabControl { Bounds = new(10, 10, 260, 140), DrawMode = TabDrawMode.OwnerDrawFixed };
    tabs.TabPages.Add(new TabPage("One"));
    tabs.TabPages.Add(new TabPage("Two"));
    form.Controls.Add(tabs);
    var selected = DrawItemState.None;
    tabs.DrawItem += (_, e) => {
      if (e.Index == 0)
        selected = e.State;
    };
    DrawItemState beforeTab = default, afterTab = default;
    var focused = false;
    WhileShown(form, () => {
      tabs.Focus();
      focused = tabs.Focused;
      PaintNow(form);
      beforeTab = selected;
      PressKey(((Win32ControlPeer)tabs.Peer!).Handle, NativeMethods.WM_KEYDOWN, NativeMethods.VK_TAB);
      PaintNow(form);
      afterTab = selected;
    });

    Assert.Multiple(() => {
      Assert.That(focused, Is.True, "the tab control holds the focus");
      Assert.That(beforeTab, Is.EqualTo(DrawItemState.Selected));
      Assert.That(afterTab, Is.EqualTo(DrawItemState.Selected | DrawItemState.Focus));
    });
  }
}
