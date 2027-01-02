using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>What a visual-style element is drawn as when the toolkit has no <see cref="ThemePart"/> for it.</summary>
internal enum ElementKind {
  /// <summary>A <see cref="ThemePart"/> draws it.</summary>
  Part,

  /// <summary>A surface in the control colour (dialogs, bars, panes, menus).</summary>
  Surface,

  /// <summary>A page in the window colour (a task dialog's main panel, a tab body).</summary>
  Page,

  /// <summary>A panel in the control colour under a separating line (a task dialog's footer).</summary>
  Footer,

  /// <summary>A window caption bar: the accent while active, the control colour while not.</summary>
  Caption,

  /// <summary>A window frame edge in the border colour.</summary>
  Frame,

  /// <summary>A track bar's tick marks.</summary>
  Ticks,

  /// <summary>An edit field's caret.</summary>
  Caret,

  /// <summary>Text only: no background (<c>TEXTSTYLE</c>).</summary>
  Text,
}

/// <summary>
/// How a uxtheme class, part and state map onto the toolkit's theme parts and colours: the common control classes
/// (button, edit, combo box, scroll bar, spin, header, tree, progress, track bar, tab) onto <see cref="ThemePart"/>s,
/// the rest onto a surface drawn from <see cref="ITheme"/>.
/// </summary>
internal static class VisualStyleParts {
  /// <summary>The uxtheme classes an element can name: WinForms' catalogue and the task-dialog and text styles.</summary>
  private static readonly string[] _Classes = [
    "BUTTON", "CLOCK", "COMBOBOX", "EDIT", "EXPLORERBAR", "HEADER", "LISTVIEW", "MENU", "MENUBAND", "PAGE", "PROGRESS", "REBAR",
    "SCROLLBAR", "SPIN", "STARTPANEL", "STATUS", "TAB", "TASKBAND", "TASKBAR", "TOOLBAR", "TOOLTIP", "TRACKBAR", "TRAYNOTIFY",
    "TREEVIEW", "WINDOW", "TASKDIALOG", "TEXTSTYLE", "Explorer::TreeView", "Explorer::ListView",
  ];

  /// <summary>Whether <paramref name="className"/> is a class the renderer draws (case does not matter, as in uxtheme).</summary>
  public static bool IsDefined(string? className) {
    if (string.IsNullOrEmpty(className))
      return false;
    foreach (var known in _Classes)
      if (string.Equals(known, className, StringComparison.OrdinalIgnoreCase))
        return true;
    return false;
  }

  private static bool Is(string className, string name) => string.Equals(className, name, StringComparison.OrdinalIgnoreCase);

  /// <summary>Normal, hot, pressed, disabled: the four states most parts number 1–4.</summary>
  private static ThemePartState Interaction(int state) => state switch {
    2 => ThemePartState.Hot,
    3 => ThemePartState.Pressed,
    4 => ThemePartState.Disabled,
    _ => ThemePartState.Normal,
  };

  /// <summary>Normal, hot, pressed, focused, disabled: the track bar thumbs' five.</summary>
  private static ThemePartState Thumb(int state) => state switch {
    2 => ThemePartState.Hot,
    3 => ThemePartState.Pressed,
    4 => ThemePartState.Focused,
    5 => ThemePartState.Disabled,
    _ => ThemePartState.Normal,
  };

  /// <summary>The theme converted code draws in: the application's, else the platform's.</summary>
  public static ITheme Theme => Application.Theme ?? Application.SystemTheme;

  /// <summary>Draws the element of this class, part and state into <paramref name="bounds"/> when it is a <see cref="ThemePart"/>.</summary>
  public static void Draw(Graphics g, string className, int part, int state, System.Drawing.Rectangle bounds) {
    ArgumentNullException.ThrowIfNull(g);
    if (Resolve(className, part, state, out var themePart, out var partState) == ElementKind.Part)
      g.Surface.Draw(Theme, themePart, partState, g.DeviceRect(bounds));
  }

  /// <summary>A part's own size: a glyph's, an arrow's or a thumb's, or nothing for a part that takes the size it is given.</summary>
  public static System.Drawing.Size? TrueSize(ThemePart part) {
    var theme = Theme;
    return part switch {
      ThemePart.CheckBox or ThemePart.RadioButton => new(theme.CheckBoxSize, theme.CheckBoxSize),
      ThemePart.TreeGlyphCollapsed or ThemePart.TreeGlyphExpanded => new(9, 9),
      ThemePart.ScrollBarArrowUp or ThemePart.ScrollBarArrowDown or ThemePart.ScrollBarArrowLeft or ThemePart.ScrollBarArrowRight
          or ThemePart.ScrollBarSizeBox or ThemePart.ComboDropDownButton => new(theme.ScrollBarSize, theme.ScrollBarSize),
      ThemePart.SpinUp or ThemePart.SpinDown => new(theme.ScrollBarSize, theme.ScrollBarSize / 2),
      ThemePart.ScrollBarGripperHorizontal or ThemePart.ScrollBarGripperVertical => new(8, 8),
      ThemePart.TrackBarThumbHorizontal or ThemePart.TrackBarThumbUp or ThemePart.TrackBarThumbDown => new(11, 21),
      ThemePart.TrackBarThumbVertical or ThemePart.TrackBarThumbLeft or ThemePart.TrackBarThumbRight => new(21, 11),
      _ => null,
    };
  }

  /// <summary>What the element draws as, and the theme part and state where that is a part.</summary>
  public static ElementKind Resolve(string className, int part, int state, out ThemePart themePart, out ThemePartState partState) {
    themePart = default;
    partState = ThemePartState.Normal;
    if (Is(className, "BUTTON"))
      switch (part) {
        case 1 or 5:
          themePart = ThemePart.PushButton;
          partState = state == 5 ? ThemePartState.Default : Interaction(state);
          return ElementKind.Part;
        case 2:
          themePart = ThemePart.RadioButton;
          partState = Interaction(((state - 1) & 3) + 1) | (state > 4 ? ThemePartState.Checked : 0);
          return ElementKind.Part;
        case 3:
          themePart = ThemePart.CheckBox;
          partState = Interaction(((state - 1) & 3) + 1) | (state > 8 ? ThemePartState.Mixed : state > 4 ? ThemePartState.Checked : 0);
          return ElementKind.Part;
        case 4:
          themePart = ThemePart.GroupBox;
          partState = state == 2 ? ThemePartState.Disabled : ThemePartState.Normal;
          return ElementKind.Part;
      }

    if (Is(className, "EDIT")) {
      if (part == 2)
        return ElementKind.Caret;
      themePart = ThemePart.TextField;
      partState = state switch {
        2 => ThemePartState.Hot,
        3 or 5 => ThemePartState.Focused,
        4 => ThemePartState.Disabled,
        6 => ThemePartState.ReadOnly,
        _ => ThemePartState.Normal,
      };
      return ElementKind.Part;
    }

    if (Is(className, "COMBOBOX")) {
      (themePart, partState) = part switch {
        4 => (ThemePart.TextField, state == 4 ? ThemePartState.Disabled : state == 3 ? ThemePartState.Focused : state == 2 ? ThemePartState.Hot : ThemePartState.Normal),
        5 => (ThemePart.PushButton, state switch { 1 => ThemePartState.Disabled, 3 => ThemePartState.Pressed, 2 => ThemePartState.Hot, _ => ThemePartState.Normal }),
        _ => (ThemePart.ComboDropDownButton, Interaction(state)),
      };
      return ElementKind.Part;
    }

    if (Is(className, "SCROLLBAR")) {
      switch (part) {
        case 1:
          themePart = ((state - 1) / 4) switch {
            1 => ThemePart.ScrollBarArrowDown,
            2 => ThemePart.ScrollBarArrowLeft,
            3 => ThemePart.ScrollBarArrowRight,
            _ => ThemePart.ScrollBarArrowUp,
          };
          partState = Interaction(((state - 1) & 3) + 1);
          return ElementKind.Part;
        case 2: themePart = ThemePart.ScrollBarThumbHorizontal; break;
        case 3: themePart = ThemePart.ScrollBarThumbVertical; break;
        case 4 or 5: themePart = ThemePart.ScrollBarTrackHorizontal; break;
        case 6 or 7: themePart = ThemePart.ScrollBarTrackVertical; break;
        case 8: themePart = ThemePart.ScrollBarGripperHorizontal; break;
        case 9: themePart = ThemePart.ScrollBarGripperVertical; break;
        case 10: themePart = ThemePart.ScrollBarSizeBox; return ElementKind.Part;
        default: return ElementKind.Surface;
      }
      partState = Interaction(state);
      return ElementKind.Part;
    }

    if (Is(className, "SPIN")) {
      themePart = part switch {
        2 => ThemePart.SpinDown,
        3 => ThemePart.ScrollBarArrowRight,
        4 => ThemePart.ScrollBarArrowLeft,
        _ => ThemePart.SpinUp,
      };
      partState = Interaction(state);
      return ElementKind.Part;
    }

    if (Is(className, "HEADER") && part is >= 1 and <= 3) {
      themePart = ThemePart.HeaderItem;
      partState = Interaction(state);
      return ElementKind.Part;
    }

    if ((Is(className, "TREEVIEW") || Is(className, "Explorer::TreeView")) && part == 2) {
      themePart = state == 2 ? ThemePart.TreeGlyphExpanded : ThemePart.TreeGlyphCollapsed;
      return ElementKind.Part;
    }

    if (Is(className, "PROGRESS")) {
      themePart = part switch {
        2 => ThemePart.ProgressTrackVertical,
        3 or 5 => ThemePart.ProgressFill,
        4 or 6 => ThemePart.ProgressFillVertical,
        _ => ThemePart.ProgressTrack,
      };
      return ElementKind.Part;
    }

    if (Is(className, "TRACKBAR")) {
      if (part is 9 or 10)
        return ElementKind.Ticks;
      themePart = part switch {
        2 => ThemePart.TrackBarTrackVertical,
        3 => ThemePart.TrackBarThumbHorizontal,
        4 => ThemePart.TrackBarThumbDown,
        5 => ThemePart.TrackBarThumbUp,
        6 => ThemePart.TrackBarThumbVertical,
        7 => ThemePart.TrackBarThumbLeft,
        8 => ThemePart.TrackBarThumbRight,
        _ => ThemePart.TrackBarTrackHorizontal,
      };
      partState = part <= 2 ? ThemePartState.Normal : Thumb(state);
      return ElementKind.Part;
    }

    if (Is(className, "TAB")) {
      if (part == 10)
        return ElementKind.Page;
      if (part == 9) {
        themePart = ThemePart.TabPane;
        return ElementKind.Part;
      }
      themePart = ThemePart.TabItem;
      partState = state switch {
        2 => ThemePartState.Hot,
        3 => ThemePartState.Checked,
        4 => ThemePartState.Disabled,
        5 => ThemePartState.Focused,
        _ => ThemePartState.Normal,
      };
      return ElementKind.Part;
    }

    if (Is(className, "WINDOW"))
      switch (part) {
        case >= 1 and <= 6:
          // The captions number active 1 and inactive 2 (the maximized and minimized ones alike).
          partState = state == 2 ? ThemePartState.Disabled : ThemePartState.Normal;
          return ElementKind.Caption;
        case >= 7 and <= 12 or >= 32:
          return ElementKind.Frame;
        case >= 13 and <= 24:
          themePart = ThemePart.PushButton;
          partState = Interaction(state);
          return ElementKind.Part;
        case 25: themePart = ThemePart.ScrollBarTrackHorizontal; partState = Interaction(state); return ElementKind.Part;
        case 26: themePart = ThemePart.ScrollBarThumbHorizontal; partState = Interaction(state); return ElementKind.Part;
        case 27: themePart = ThemePart.ScrollBarTrackVertical; partState = Interaction(state); return ElementKind.Part;
        case 28: themePart = ThemePart.ScrollBarThumbVertical; partState = Interaction(state); return ElementKind.Part;
        default: return ElementKind.Surface;
      }

    if (Is(className, "STATUS") && part == 3) {
      themePart = ThemePart.ScrollBarSizeBox;
      return ElementKind.Part;
    }

    if (Is(className, "TASKDIALOG"))
      return part switch {
        1 => ElementKind.Page,
        8 => ElementKind.Footer,
        _ => ElementKind.Surface,
      };

    if (Is(className, "TEXTSTYLE"))
      return ElementKind.Text;

    return ElementKind.Surface;
  }
}
