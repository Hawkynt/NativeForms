using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The window messages GTK and Cocoa synthesize from their input events for <see cref="Application.AddMessageFilter"/>,
/// and every backend for an owner-drawn control's <c>WndProc</c> (#578), packed as Windows packs them: the key messages carry the virtual key and the repeat, context,
/// previous-state and transition bits; the mouse messages the <c>MK_*</c> flags and the client point; the wheel
/// messages the signed delta and the screen point. Each method offers what it builds to the filters, then to the
/// <c>WndProc</c> of the form or native control it is for, and answers whether the platform event is to be swallowed;
/// with no filter and no such control it builds nothing.
/// </summary>
internal static class InputMessages {
  internal const int WM_KEYDOWN = 0x0100;
  internal const int WM_KEYUP = 0x0101;
  internal const int WM_CHAR = 0x0102;
  internal const int WM_SYSKEYDOWN = 0x0104;
  internal const int WM_SYSKEYUP = 0x0105;
  internal const int WM_SYSCHAR = 0x0106;
  internal const int WM_MOUSEMOVE = 0x0200;
  internal const int WM_LBUTTONDOWN = 0x0201;
  internal const int WM_LBUTTONUP = 0x0202;
  internal const int WM_LBUTTONDBLCLK = 0x0203;
  internal const int WM_RBUTTONDOWN = 0x0204;
  internal const int WM_RBUTTONUP = 0x0205;
  internal const int WM_RBUTTONDBLCLK = 0x0206;
  internal const int WM_MBUTTONDOWN = 0x0207;
  internal const int WM_MBUTTONUP = 0x0208;
  internal const int WM_MBUTTONDBLCLK = 0x0209;
  internal const int WM_MOUSEWHEEL = 0x020A;
  internal const int WM_XBUTTONDOWN = 0x020B;
  internal const int WM_XBUTTONUP = 0x020C;
  internal const int WM_XBUTTONDBLCLK = 0x020D;
  internal const int WM_MOUSEHWHEEL = 0x020E;

  internal const int MK_LBUTTON = 0x0001;
  internal const int MK_RBUTTON = 0x0002;
  internal const int MK_SHIFT = 0x0004;
  internal const int MK_CONTROL = 0x0008;
  internal const int MK_MBUTTON = 0x0010;
  internal const int MK_XBUTTON1 = 0x0020;
  internal const int MK_XBUTTON2 = 0x0040;

  /// <summary>Bit 29 of a key message's <c>lParam</c>: Alt was held.</summary>
  private const uint _Context = 1u << 29;

  /// <summary>Bit 30: the key was down before (a repeat, or any release).</summary>
  private const uint _Previous = 1u << 30;

  /// <summary>Bit 31: the key is being released.</summary>
  private const uint _Transition = 1u << 31;

  /// <summary>
  /// Whether anyone takes the synthesized messages: a message filter, or a form or native control whose
  /// <c>WndProc</c> a backend that synthesizes messages offers them to. Backends synthesize nothing otherwise.
  /// </summary>
  internal static bool IsWanted => Application.HasMessageFilters || Control.HasWindowMessageTargets;

  /// <summary>
  /// Offers one synthesized message to the filters, then to the <c>WndProc</c> of the form or native control it is
  /// for; answers whether it was swallowed — by a filter, or by an override that called neither <c>base.WndProc</c>
  /// nor <c>DefWndProc</c> — so the backend drops the event.
  /// </summary>
  /// <param name="m">The message, for the widget the event happened in.</param>
  /// <param name="owner">The handle of the control that widget belongs to, when the backend climbed to one; 0 for the widget's own.</param>
  internal static bool Offer(ref Message m, nint owner) {
    if (Application.HasMessageFilters && Application.FilterMessage(ref m))
      return true;

    if (!Control.HasWindowMessageTargets)
      return false;

    if (owner != 0)
      m.HWnd = owner;

    return Control.OfferWindowMessage(ref m, null) == false;
  }

  /// <summary>
  /// A key going down: <c>WM_KEYDOWN</c> (<c>WM_SYSKEYDOWN</c> with Alt), then — when it types something —
  /// <c>WM_CHAR</c> (<c>WM_SYSCHAR</c>), as <c>TranslateMessage</c> would post it. A swallowed key message
  /// leaves the character unsent, as on Windows.
  /// </summary>
  /// <param name="hWnd">The handle of the control with the focus.</param>
  /// <param name="key">The key code, without modifier bits.</param>
  /// <param name="modifiers">The modifiers held.</param>
  /// <param name="typed">The character the key types, or <c>'\0'</c> for none.</param>
  /// <param name="repeat">Whether the key was already down (auto-repeat).</param>
  /// <param name="owner">The handle of the control the focused widget belongs to, for its <c>WndProc</c>; 0 for its own.</param>
  internal static bool KeyDown(nint hWnd, Keys key, KeyModifiers modifiers, char typed, bool repeat, nint owner = 0) {
    if (!IsWanted)
      return false;

    var m = KeyMessage(hWnd, key, modifiers, up: false, repeat);
    if (Offer(ref m, owner))
      return true;
    if (typed == '\0')
      return false;

    m = CharMessage(hWnd, typed, modifiers, repeat);
    return Offer(ref m, owner);
  }

  /// <summary>A key going up: <c>WM_KEYUP</c>, or <c>WM_SYSKEYUP</c> with Alt.</summary>
  internal static bool KeyUp(nint hWnd, Keys key, KeyModifiers modifiers, nint owner = 0) {
    if (!IsWanted)
      return false;

    var m = KeyMessage(hWnd, key, modifiers, up: true, repeat: true);
    return Offer(ref m, owner);
  }

  /// <summary><c>WM_KEYDOWN</c>/<c>WM_KEYUP</c>, or the <c>WM_SYSKEY…</c> pair with Alt, with Windows' <c>lParam</c> bits.</summary>
  internal static Message KeyMessage(nint hWnd, Keys key, KeyModifiers modifiers, bool up, bool repeat) {
    var alt = (modifiers & KeyModifiers.Alt) != 0;
    var flags = 1u | (alt ? _Context : 0) | (repeat || up ? _Previous : 0) | (up ? _Transition : 0);
    var msg = up ? (alt ? WM_SYSKEYUP : WM_KEYUP) : alt ? WM_SYSKEYDOWN : WM_KEYDOWN;
    return Message.Create(hWnd, msg, (nint)(key & Keys.KeyCode), (nint)flags);
  }

  /// <summary><c>WM_CHAR</c>, or <c>WM_SYSCHAR</c> with Alt, for a typed character.</summary>
  internal static Message CharMessage(nint hWnd, char typed, KeyModifiers modifiers, bool repeat) {
    var alt = (modifiers & KeyModifiers.Alt) != 0;
    return Message.Create(hWnd, alt ? WM_SYSCHAR : WM_CHAR, typed, (nint)(1u | (alt ? _Context : 0) | (repeat ? _Previous : 0)));
  }

  /// <summary>
  /// A pointer message — <c>WM_MOUSEMOVE</c> or one of <see cref="ButtonMessage"/> — with the buttons and
  /// modifiers held in <c>wParam</c> and the client point in <c>lParam</c>.
  /// </summary>
  /// <param name="hWnd">The handle of the control under the pointer.</param>
  /// <param name="msg">The message number.</param>
  /// <param name="held">The buttons down once the event has happened.</param>
  /// <param name="modifiers">The modifiers held.</param>
  /// <param name="client">The pointer in the control's client coordinates.</param>
  /// <param name="xButton">For the <c>WM_XBUTTON*</c> messages, the side button that changed.</param>
  /// <param name="owner">The handle of the control the widget belongs to, for its <c>WndProc</c>; 0 for its own.</param>
  internal static bool Mouse(nint hWnd, int msg, MouseButtons held, KeyModifiers modifiers, Point client, MouseButtons xButton = MouseButtons.None, nint owner = 0) {
    if (!IsWanted || msg == 0)
      return false;

    var m = MouseMessage(hWnd, msg, held, modifiers, client, xButton);
    return Offer(ref m, owner);
  }

  /// <summary>A pointer message with the <c>MK_*</c> state in <c>wParam</c> and the client point in <c>lParam</c>.</summary>
  internal static Message MouseMessage(nint hWnd, int msg, MouseButtons held, KeyModifiers modifiers, Point client, MouseButtons xButton = MouseButtons.None) {
    var wParam = KeyState(held, modifiers);
    if (msg is WM_XBUTTONDOWN or WM_XBUTTONUP or WM_XBUTTONDBLCLK)
      wParam |= (xButton == MouseButtons.XButton2 ? 2 : 1) << 16;

    return Message.Create(hWnd, msg, (nint)(uint)wParam, Point(client));
  }

  /// <summary>
  /// A wheel turn: <c>WM_MOUSEWHEEL</c> (<c>WM_MOUSEHWHEEL</c> when <paramref name="horizontal"/>), the signed
  /// delta in notches of 120 in the high word of <c>wParam</c>, the pointer in screen coordinates in <c>lParam</c>.
  /// </summary>
  /// <param name="hWnd">The handle of the control under the pointer.</param>
  /// <param name="delta">Positive away from the user (up), or to the right.</param>
  /// <param name="horizontal">Whether the wheel turned sideways.</param>
  /// <param name="held">The buttons down.</param>
  /// <param name="modifiers">The modifiers held.</param>
  /// <param name="screen">The pointer in screen coordinates.</param>
  /// <param name="owner">The handle of the control the widget belongs to, for its <c>WndProc</c>; 0 for its own.</param>
  internal static bool Wheel(nint hWnd, int delta, bool horizontal, MouseButtons held, KeyModifiers modifiers, Point screen, nint owner = 0) {
    if (!IsWanted)
      return false;

    var m = WheelMessage(hWnd, delta, horizontal, held, modifiers, screen);
    return Offer(ref m, owner);
  }

  /// <summary>A wheel message: the signed delta in the high word of <c>wParam</c>, the screen point in <c>lParam</c>.</summary>
  internal static Message WheelMessage(nint hWnd, int delta, bool horizontal, MouseButtons held, KeyModifiers modifiers, Point screen) {
    var wParam = (delta << 16) | (KeyState(held, modifiers) & 0xFFFF);
    return Message.Create(hWnd, horizontal ? WM_MOUSEHWHEEL : WM_MOUSEWHEEL, (nint)(uint)wParam, Point(screen));
  }

  /// <summary>The message a press (<paramref name="clicks"/> 1), double-click (2) or release of a button is; 0 for no button.</summary>
  internal static int ButtonMessage(MouseButtons button, int clicks, bool release) {
    var down = button switch {
      MouseButtons.Left => WM_LBUTTONDOWN,
      MouseButtons.Right => WM_RBUTTONDOWN,
      MouseButtons.Middle => WM_MBUTTONDOWN,
      MouseButtons.XButton1 or MouseButtons.XButton2 => WM_XBUTTONDOWN,
      _ => 0,
    };
    return down == 0 ? 0 : release ? down + 1 : clicks == 2 ? down + 2 : down;
  }

  /// <summary>The <c>MK_*</c> flags for the buttons and modifiers held.</summary>
  private static int KeyState(MouseButtons held, KeyModifiers modifiers) {
    var state = 0;
    if ((held & MouseButtons.Left) != 0)
      state |= MK_LBUTTON;
    if ((held & MouseButtons.Right) != 0)
      state |= MK_RBUTTON;
    if ((held & MouseButtons.Middle) != 0)
      state |= MK_MBUTTON;
    if ((held & MouseButtons.XButton1) != 0)
      state |= MK_XBUTTON1;
    if ((held & MouseButtons.XButton2) != 0)
      state |= MK_XBUTTON2;
    if ((modifiers & KeyModifiers.Shift) != 0)
      state |= MK_SHIFT;
    if ((modifiers & KeyModifiers.Control) != 0)
      state |= MK_CONTROL;
    return state;
  }

  /// <summary>A point as <c>MAKELPARAM(x, y)</c>: each coordinate in its own 16-bit word.</summary>
  private static nint Point(Point p) => (nint)(((uint)(p.Y & 0xFFFF) << 16) | (uint)(p.X & 0xFFFF));
}
