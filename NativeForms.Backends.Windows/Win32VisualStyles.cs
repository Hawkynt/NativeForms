using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Draws <see cref="ThemePart"/>s the way the stock controls of this process draw them. With visual
/// styles on, that is the active style's own bitmaps (<c>DrawThemeBackground</c>), opened at the
/// surface's DPI. With them off, it is the classic frame controls (<c>DrawFrameControl</c>,
/// <c>DrawEdge</c>).
/// </summary>
/// <remarks>
/// "On" means what decides it for the stock controls too: the desktop runs a style, the application
/// has not opted out, and the process is bound to ComCtl32 version 6 (its manifest, or the context
/// <see cref="Win32CommonControls"/> activates). A process left on version 5 gets classic stock controls,
/// so its painted twins must be classic as well, or the two would disagree side by side. Theme handles are cached per class and DPI and
/// dropped when the desktop announces a theme change.
/// </remarks>
internal static unsafe class Win32VisualStyles {
  /// <summary>How <see cref="Draw"/> chooses its renderer.</summary>
  internal enum RenderMode {
    /// <summary>Follow the desktop and the process, like the stock controls.</summary>
    Auto,

    /// <summary>Always the visual style (tests).</summary>
    Themed,

    /// <summary>Always the classic frame controls (tests).</summary>
    Classic,
  }

  /// <summary>The renderer choice; <see cref="RenderMode.Auto"/> except in tests.</summary>
  internal static RenderMode Mode { get; set; } = RenderMode.Auto;

  private static readonly Dictionary<(string Class, int Dpi), nint> _themes = new();
  private static bool? _active;
  private static bool? _forDpiAvailable;
  private static int? _comCtlMajor;

  /// <summary>Whether parts are drawn from the visual style right now.</summary>
  internal static bool IsThemed => Mode switch {
    RenderMode.Themed => true,
    RenderMode.Classic => false,
    _ => _active ??= QueryActive(),
  };

  /// <summary>Forgets the cached handles and the on/off answer; the next draw asks again.</summary>
  internal static void Reset() {
    foreach (var handle in _themes.Values)
      if (handle != 0)
        NativeMethods.CloseThemeData(handle);

    _themes.Clear();
    _active = null;
  }

  /// <summary>
  /// Draws <paramref name="part"/> into <paramref name="bounds"/> on <paramref name="hdc"/>, whose
  /// DPI is <paramref name="dpi"/>. Returns <see langword="false"/> for a part this renderer leaves to
  /// the toolkit (the classic theme has no tree glyph of its own; the toolkit's ± box is the classic one).
  /// </summary>
  internal static bool Draw(nint hdc, int dpi, ThemePart part, ThemePartState state, Rectangle bounds) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return true; // nothing to draw is still drawn
    if (part == ThemePart.TabCloseButton)
      return false; // no visual style or classic control draws one: the caller paints it

    return IsThemed ? DrawThemed(hdc, dpi, part, state, bounds) : DrawClassic(hdc, part, state, bounds);
  }

  /// <summary>
  /// The size the platform draws a check box at for <paramref name="dpi"/>: the style's part size, or
  /// the classic 13 px scaled.
  /// </summary>
  internal static int CheckBoxSize(int dpi) {
    if (IsThemed) {
      var theme = Open("BUTTON", dpi);
      // No DC: a DC would size the part for its own DPI (the system's), not the one the handle was
      // opened for.
      if (theme != 0 && NativeMethods.GetThemePartSize(theme, 0, BP_CHECKBOX, 1, null, NativeMethods.TS_TRUE, out var size) >= 0 && size.cy > 0)
        return OpenThemeScaled(size.cy, dpi);
    }

    return (int)Math.Round(13 * dpi / 96.0, MidpointRounding.AwayFromZero);
  }

  /// <summary>
  /// A part size measured through a handle opened for <paramref name="dpi"/> is already in that DPI's
  /// pixels; through the DPI-less fallback it is in the system DPI's, so it is rescaled.
  /// </summary>
  private static int OpenThemeScaled(int size, int dpi) {
    if (_forDpiAvailable == true)
      return size;

    var system = (int)NativeMethods.GetDpiForSystem();
    return system > 0 && system != dpi ? (int)Math.Round(size * dpi / (double)system, MidpointRounding.AwayFromZero) : size;
  }

  // --- The visual-style path -------------------------------------------------------------------

  // uxtheme part and state ids (vssym32.h).
  private const int BP_PUSHBUTTON = 1;
  private const int BP_RADIOBUTTON = 2;
  private const int BP_CHECKBOX = 3;
  private const int BP_GROUPBOX = 4;
  private const int EP_EDITTEXT = 1;
  private const int TKP_TRACK = 1;
  private const int TKP_TRACKVERT = 2;
  private const int TKP_THUMB = 3;
  private const int TKP_THUMBBOTTOM = 4;
  private const int TKP_THUMBTOP = 5;
  private const int TKP_THUMBVERT = 6;
  private const int TKP_THUMBLEFT = 7;
  private const int TKP_THUMBRIGHT = 8;
  private const int TABP_TABITEM = 1;
  private const int TABP_PANE = 9;
  private const int SBP_SIZEBOX = 10;
  private const int SBP_ARROWBTN = 1;
  private const int SBP_THUMBBTNHORZ = 2;
  private const int SBP_THUMBBTNVERT = 3;
  private const int SBP_LOWERTRACKHORZ = 4;
  private const int SBP_LOWERTRACKVERT = 6;
  private const int SBP_GRIPPERHORZ = 8;
  private const int SBP_GRIPPERVERT = 9;
  private const int TVP_GLYPH = 2;
  private const int HP_HEADERITEM = 1;
  private const int CP_DROPDOWNBUTTON = 1;
  private const int CP_DROPDOWNBUTTONRIGHT = 6;
  private const int SPNP_UP = 1;
  private const int SPNP_DOWN = 2;
  private const int PP_BAR = 1;
  private const int PP_BARVERT = 2;
  private const int PP_CHUNK = 3;
  private const int PP_CHUNKVERT = 4;
  private const int PP_FILL = 5;
  private const int PP_FILLVERT = 6;

  private static bool DrawThemed(nint hdc, int dpi, ThemePart part, ThemePartState state, Rectangle bounds) {
    var (className, partId, stateId) = Map(part, state);
    var theme = Open(className, dpi);
    if (theme == 0)
      return DrawClassic(hdc, part, state, bounds);

    // The newer styles split some parts; older ones only define the original.
    if (part == ThemePart.ComboDropDownButton && !NativeMethods.IsThemePartDefined(theme, CP_DROPDOWNBUTTONRIGHT, 0))
      partId = CP_DROPDOWNBUTTON;
    else if (part == ThemePart.ProgressFill && !NativeMethods.IsThemePartDefined(theme, PP_FILL, 0))
      partId = PP_CHUNK;
    else if (part == ThemePart.ProgressFillVertical && !NativeMethods.IsThemePartDefined(theme, PP_FILLVERT, 0))
      partId = PP_CHUNKVERT;

    var rect = ToRect(bounds);
    if (NativeMethods.DrawThemeBackground(theme, hdc, partId, stateId, &rect, null) < 0)
      return DrawClassic(hdc, part, state, bounds);

    if (part is ThemePart.ScrollBarThumbVertical or ThemePart.ScrollBarThumbHorizontal)
      DrawGripper(theme, hdc, part == ThemePart.ScrollBarThumbVertical, stateId, bounds);

    return true;
  }

  /// <summary>Centres the style's gripper on a thumb when the thumb is long enough to carry it, as the stock bar does.</summary>
  private static void DrawGripper(nint theme, nint hdc, bool vertical, int stateId, Rectangle thumb) {
    var partId = vertical ? SBP_GRIPPERVERT : SBP_GRIPPERHORZ;
    if (!NativeMethods.IsThemePartDefined(theme, partId, 0)
        || NativeMethods.GetThemePartSize(theme, hdc, partId, stateId, null, NativeMethods.TS_TRUE, out var size) < 0
        || size.cx <= 0 || size.cy <= 0
        || size.cx > thumb.Width - 2 || size.cy > thumb.Height - 2)
      return;

    var grip = new Rectangle(thumb.X + ((thumb.Width - size.cx) / 2), thumb.Y + ((thumb.Height - size.cy) / 2), size.cx, size.cy);
    var rect = ToRect(grip);
    NativeMethods.DrawThemeBackground(theme, hdc, partId, stateId, &rect, null);
  }

  /// <summary>The style class, part and state that draw <paramref name="part"/> in <paramref name="state"/>.</summary>
  internal static (string Class, int Part, int State) Map(ThemePart part, ThemePartState state) {
    // Most parts number their states normal, hot, pressed, disabled (1–4).
    var interaction = (state & ThemePartState.Disabled) != 0 ? 4
        : (state & ThemePartState.Pressed) != 0 ? 3
        : (state & ThemePartState.Hot) != 0 ? 2
        : 1;
    return part switch {
      // The check box repeats the four for unchecked (1–4), checked (5–8) and mixed (9–12).
      ThemePart.CheckBox => ("BUTTON", BP_CHECKBOX, interaction + ((state & ThemePartState.Mixed) != 0 ? 8 : (state & ThemePartState.Checked) != 0 ? 4 : 0)),
      ThemePart.RadioButton => ("BUTTON", BP_RADIOBUTTON, interaction + ((state & ThemePartState.Checked) != 0 ? 4 : 0)),

      // The arrow button repeats them per direction: up, down, left, right.
      ThemePart.ScrollBarArrowUp => ("SCROLLBAR", SBP_ARROWBTN, interaction),
      ThemePart.ScrollBarArrowDown => ("SCROLLBAR", SBP_ARROWBTN, interaction + 4),
      ThemePart.ScrollBarArrowLeft => ("SCROLLBAR", SBP_ARROWBTN, interaction + 8),
      ThemePart.ScrollBarArrowRight => ("SCROLLBAR", SBP_ARROWBTN, interaction + 12),
      ThemePart.ScrollBarTrackVertical => ("SCROLLBAR", SBP_LOWERTRACKVERT, interaction),
      ThemePart.ScrollBarTrackHorizontal => ("SCROLLBAR", SBP_LOWERTRACKHORZ, interaction),
      ThemePart.ScrollBarThumbVertical => ("SCROLLBAR", SBP_THUMBBTNVERT, interaction),
      ThemePart.ScrollBarThumbHorizontal => ("SCROLLBAR", SBP_THUMBBTNHORZ, interaction),

      // The tree glyph has only closed (1) and opened (2); the header has no disabled state.
      ThemePart.TreeGlyphCollapsed => ("TREEVIEW", TVP_GLYPH, 1),
      ThemePart.TreeGlyphExpanded => ("TREEVIEW", TVP_GLYPH, 2),
      ThemePart.HeaderItem => ("HEADER", HP_HEADERITEM, Math.Min(interaction, 3)),

      ThemePart.ComboDropDownButton => ("COMBOBOX", CP_DROPDOWNBUTTONRIGHT, interaction),
      ThemePart.SpinUp => ("SPIN", SPNP_UP, interaction),
      ThemePart.SpinDown => ("SPIN", SPNP_DOWN, interaction),
      ThemePart.ProgressTrack => ("PROGRESS", PP_BAR, 1),
      ThemePart.ProgressFill => ("PROGRESS", PP_FILL, 1),
      ThemePart.ProgressTrackVertical => ("PROGRESS", PP_BARVERT, 1),
      ThemePart.ProgressFillVertical => ("PROGRESS", PP_FILLVERT, 1),

      // The push button adds the default button (5) after the four; the group box is normal or disabled.
      ThemePart.PushButton => ("BUTTON", BP_PUSHBUTTON, interaction == 1 && (state & ThemePartState.Default) != 0 ? 5 : interaction),
      ThemePart.GroupBox => ("BUTTON", BP_GROUPBOX, (state & ThemePartState.Disabled) != 0 ? 2 : 1),

      // The edit field: normal, hot, selected, disabled, focused, read-only (1–6).
      ThemePart.TextField => ("EDIT", EP_EDITTEXT, (state & ThemePartState.Disabled) != 0 ? 4
          : (state & ThemePartState.ReadOnly) != 0 ? 6
          : (state & ThemePartState.Focused) != 0 ? 5
          : (state & ThemePartState.Hot) != 0 ? 2
          : 1),

      // Track bar thumbs: normal, hot, pressed, focused, disabled (1–5).
      ThemePart.TrackBarTrackHorizontal => ("TRACKBAR", TKP_TRACK, 1),
      ThemePart.TrackBarTrackVertical => ("TRACKBAR", TKP_TRACKVERT, 1),
      ThemePart.TrackBarThumbHorizontal => ("TRACKBAR", TKP_THUMB, Thumb(state)),
      ThemePart.TrackBarThumbVertical => ("TRACKBAR", TKP_THUMBVERT, Thumb(state)),
      ThemePart.TrackBarThumbUp => ("TRACKBAR", TKP_THUMBTOP, Thumb(state)),
      ThemePart.TrackBarThumbDown => ("TRACKBAR", TKP_THUMBBOTTOM, Thumb(state)),
      ThemePart.TrackBarThumbLeft => ("TRACKBAR", TKP_THUMBLEFT, Thumb(state)),
      ThemePart.TrackBarThumbRight => ("TRACKBAR", TKP_THUMBRIGHT, Thumb(state)),

      // A tab: normal, hot, selected, disabled (1–4).
      ThemePart.TabItem => ("TAB", TABP_TABITEM, (state & ThemePartState.Disabled) != 0 ? 4 : (state & ThemePartState.Checked) != 0 ? 3 : (state & ThemePartState.Hot) != 0 ? 2 : 1),
      ThemePart.TabPane => ("TAB", TABP_PANE, 0),

      ThemePart.ScrollBarSizeBox => ("SCROLLBAR", SBP_SIZEBOX, 1),
      ThemePart.ScrollBarGripperHorizontal => ("SCROLLBAR", SBP_GRIPPERHORZ, 0),
      ThemePart.ScrollBarGripperVertical => ("SCROLLBAR", SBP_GRIPPERVERT, 0),
      _ => throw new ArgumentOutOfRangeException(nameof(part), part, null),
    };
  }

  private static int Thumb(ThemePartState state) => (state & ThemePartState.Disabled) != 0 ? 5
      : (state & ThemePartState.Pressed) != 0 ? 3
      : (state & ThemePartState.Hot) != 0 ? 2
      : (state & ThemePartState.Focused) != 0 ? 4
      : 1;

  /// <summary>The cached style handle for a class at a DPI; 0 when the style has none.</summary>
  private static nint Open(string className, int dpi) {
    if (_themes.TryGetValue((className, dpi), out var handle))
      return handle;

    handle = 0;
    if (_forDpiAvailable != false)
      try {
        handle = NativeMethods.OpenThemeDataForDpi(0, className, (uint)dpi);
        _forDpiAvailable = true;
      } catch (EntryPointNotFoundException) {
        _forDpiAvailable = false; // before Windows 10 1703: the system DPI's parts, stretched
      }

    if (_forDpiAvailable == false)
      handle = NativeMethods.OpenThemeData(0, className);

    _themes[(className, dpi)] = handle;
    return handle;
  }

  /// <summary>Whether the stock controls of this process draw with visual styles.</summary>
  private static bool QueryActive() {
    try {
      return NativeMethods.IsThemeActive()
          && NativeMethods.IsAppThemed()
          && (NativeMethods.GetThemeAppProperties() & NativeMethods.STAP_ALLOW_CONTROLS) != 0
          && ComCtlMajorVersion() >= 6;
    } catch (DllNotFoundException) {
      return false;
    } catch (EntryPointNotFoundException) {
      return false;
    }
  }

  /// <summary>
  /// The major version of the ComCtl32 this process is bound to: 6 when its manifest or
  /// <see cref="Win32CommonControls"/> asks for the themed common controls, 5 otherwise. It is asked inside
  /// that context, as the first answer is kept and the first thread to ask need not have a backend yet.
  /// </summary>
  internal static int ComCtlMajorVersion() {
    if (_comCtlMajor is { } known)
      return known;

    var cookie = Win32CommonControls.Enter();
    try {
      return (_comCtlMajor = QueryComCtlMajorVersion()).Value;
    } finally {
      Win32CommonControls.Leave(cookie);
    }
  }

  private static int QueryComCtlMajorVersion() {
    var module = NativeMethods.LoadLibraryW("comctl32.dll");
    var getVersion = module != 0 ? NativeMethods.GetProcAddress(module, "DllGetVersion") : 0;
    if (getVersion == 0)
      return 5;

    var info = new NativeMethods.DLLVERSIONINFO { cbSize = (uint)sizeof(NativeMethods.DLLVERSIONINFO) };
    var result = ((delegate* unmanaged[Stdcall]<NativeMethods.DLLVERSIONINFO*, int>)getVersion)(&info);
    return result >= 0 ? (int)info.dwMajorVersion : 5;
  }

  // --- The classic path -----------------------------------------------------------------------

  private static bool DrawClassic(nint hdc, ThemePart part, ThemePartState state, Rectangle bounds) {
    var rect = ToRect(bounds);
    var flags = ((state & ThemePartState.Disabled) != 0 ? NativeMethods.DFCS_INACTIVE : 0)
        | ((state & ThemePartState.Pressed) != 0 ? NativeMethods.DFCS_PUSHED : 0)
        | ((state & ThemePartState.Hot) != 0 ? NativeMethods.DFCS_HOT : 0);
    switch (part) {
      case ThemePart.CheckBox:
        flags |= (state & ThemePartState.Mixed) != 0 ? NativeMethods.DFCS_BUTTON3STATE | NativeMethods.DFCS_CHECKED
            : (state & ThemePartState.Checked) != 0 ? NativeMethods.DFCS_BUTTONCHECK | NativeMethods.DFCS_CHECKED
            : NativeMethods.DFCS_BUTTONCHECK;
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_BUTTON, flags);

      case ThemePart.RadioButton:
        flags |= NativeMethods.DFCS_BUTTONRADIO | ((state & ThemePartState.Checked) != 0 ? NativeMethods.DFCS_CHECKED : 0);
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_BUTTON, flags);

      case ThemePart.ScrollBarArrowUp or ThemePart.SpinUp:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, flags | NativeMethods.DFCS_SCROLLUP);
      case ThemePart.ScrollBarArrowDown or ThemePart.SpinDown:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, flags | NativeMethods.DFCS_SCROLLDOWN);
      case ThemePart.ScrollBarArrowLeft:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, flags | NativeMethods.DFCS_SCROLLLEFT);
      case ThemePart.ScrollBarArrowRight:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, flags | NativeMethods.DFCS_SCROLLRIGHT);
      case ThemePart.ComboDropDownButton:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, flags | NativeMethods.DFCS_SCROLLCOMBOBOX);

      case ThemePart.ScrollBarTrackVertical or ThemePart.ScrollBarTrackHorizontal:
        NativeMethods.FillRect(hdc, in rect, NativeMethods.GetSysColorBrush(NativeMethods.COLOR_SCROLLBAR));
        return true;

      case ThemePart.ScrollBarThumbVertical or ThemePart.ScrollBarThumbHorizontal:
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_RAISED, NativeMethods.BF_RECT | NativeMethods.BF_MIDDLE);

      case ThemePart.HeaderItem:
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_RAISED, NativeMethods.BF_RECT | NativeMethods.BF_SOFT | NativeMethods.BF_MIDDLE);

      case ThemePart.ProgressTrack:
        NativeMethods.FillRect(hdc, in rect, NativeMethods.GetSysColorBrush(NativeMethods.COLOR_BTNFACE));
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.BDR_SUNKENOUTER, NativeMethods.BF_RECT);

      case ThemePart.ProgressFill or ThemePart.ProgressFillVertical:
        NativeMethods.FillRect(hdc, in rect, NativeMethods.GetSysColorBrush(NativeMethods.COLOR_HIGHLIGHT));
        return true;

      case ThemePart.ProgressTrackVertical:
        NativeMethods.FillRect(hdc, in rect, NativeMethods.GetSysColorBrush(NativeMethods.COLOR_BTNFACE));
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.BDR_SUNKENOUTER, NativeMethods.BF_RECT);

      case ThemePart.PushButton:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_BUTTON, flags | NativeMethods.DFCS_BUTTONPUSH);

      case ThemePart.GroupBox:
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_ETCHED, NativeMethods.BF_RECT);

      case ThemePart.TextField:
        NativeMethods.FillRect(hdc, in rect, NativeMethods.GetSysColorBrush((state & (ThemePartState.Disabled | ThemePartState.ReadOnly)) != 0 ? NativeMethods.COLOR_BTNFACE : NativeMethods.COLOR_WINDOW));
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_SUNKEN, NativeMethods.BF_RECT);

      case ThemePart.TrackBarTrackHorizontal or ThemePart.TrackBarTrackVertical:
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_SUNKEN, NativeMethods.BF_RECT | NativeMethods.BF_MIDDLE);

      case ThemePart.TrackBarThumbHorizontal or ThemePart.TrackBarThumbVertical:
        return NativeMethods.DrawEdge(hdc, &rect, NativeMethods.EDGE_RAISED, NativeMethods.BF_RECT | NativeMethods.BF_MIDDLE);

      case ThemePart.ScrollBarSizeBox:
        return NativeMethods.DrawFrameControl(hdc, &rect, NativeMethods.DFC_SCROLL, NativeMethods.DFCS_SCROLLSIZEGRIP);

      default:
        return false; // the tree glyph (the toolkit's ± box is the classic one), pointed thumbs, tabs, grippers: the toolkit draws them
    }
  }

  private static NativeMethods.RECT ToRect(Rectangle r) => new() { left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom };
}
