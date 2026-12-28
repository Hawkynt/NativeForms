using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>One synthesized key press or release: a virtual key, or a character typed as it is (<see cref="Key"/> is <see cref="Keys.None"/>).</summary>
/// <param name="Key">The virtual key, or <see cref="Keys.None"/> for a character.</param>
/// <param name="Down">Whether the key goes down; <see langword="false"/> releases it.</param>
/// <param name="Character">The character to type when <see cref="Key"/> is <see cref="Keys.None"/>.</param>
public readonly record struct KeyStroke(Keys Key, bool Down, char Character = '\0');

/// <summary>
/// Sends keystrokes to the application as if the user typed them, in WinForms' <c>SendKeys</c> syntax: plain
/// characters type themselves; <c>+</c> is Shift, <c>^</c> Control and <c>%</c> Alt for the next key or the
/// parenthesised group; <c>~</c> is Enter; <c>{ENTER}</c>, <c>{TAB}</c>, <c>{F1}</c> … name a key, <c>{LEFT 3}</c>
/// repeats it; <c>{+}</c>, <c>{^}</c>, <c>{%}</c>, <c>{~}</c>, <c>{(}</c>, <c>{)}</c>, <c>{{}</c>, <c>{}}</c> type
/// the character.
/// </summary>
/// <remarks>
/// The keys are real keystrokes: on Win32 they go through <c>SendInput</c> to whichever window has the focus, on GTK
/// they are key events on the GDK queue for the active form's window, and on Cocoa <c>CGEvent</c>s posted to the
/// application's queue — so filters, <c>WndProc</c>, input methods and the platform's key bindings see them. A backend
/// without them (or a key it has no code for) leaves the toolkit to deliver them itself to the focused control of the
/// active form: Tab and Shift+Tab move the focus, Enter and Escape press the accept and cancel buttons, menu shortcuts
/// and mnemonics run, characters are typed into a text box, and an owner-drawn control gets its key events.
/// </remarks>
public static class SendKeys {
  /// <summary>Sends <paramref name="keys"/> and returns without waiting for them to be processed.</summary>
  /// <exception cref="ArgumentException"><paramref name="keys"/> is not valid <c>SendKeys</c> syntax.</exception>
  public static void Send(string keys) => Deliver(Parse(keys));

  /// <summary>Sends <paramref name="keys"/> and waits until they were processed.</summary>
  /// <exception cref="ArgumentException"><paramref name="keys"/> is not valid <c>SendKeys</c> syntax.</exception>
  public static void SendWait(string keys) {
    Deliver(Parse(keys));
    Flush();
  }

  /// <summary>Processes the messages waiting in the queue, the keys sent included.</summary>
  public static void Flush() => Application.DoEvents();

  private static void Deliver(KeyStroke[] strokes) {
    if (strokes.Length == 0)
      return;

    var backend = Application.Current ?? throw new InvalidOperationException("SendKeys needs a running message loop — call it while Application.Run is active.");
    if (!backend.SendKeys(strokes))
      DeliverToFocus(strokes);
  }

  /// <summary>Plays <paramref name="strokes"/> into the focused control of the active form.</summary>
  internal static void DeliverToFocus(ReadOnlySpan<KeyStroke> strokes) {
    var modifiers = KeyModifiers.None;
    foreach (var stroke in strokes) {
      var modifier = stroke.Key switch {
        Keys.ShiftKey => KeyModifiers.Shift,
        Keys.ControlKey => KeyModifiers.Control,
        Keys.Menu => KeyModifiers.Alt,
        _ => KeyModifiers.None,
      };
      if (modifier != KeyModifiers.None) {
        modifiers = stroke.Down ? modifiers | modifier : modifiers & ~modifier;
        continue;
      }
      if (!stroke.Down || TargetForm() is not { } form)
        continue;

      var target = DropDownSurface.FocusedOver(form) ?? form.ActiveControl ?? form;
      if (stroke.Key == Keys.None) {
        target.InjectCharacter(stroke.Character);
        continue;
      }

      var e = new KeyEventArgs(stroke.Key, modifiers);
      if (!DropDownSurface.OfferDialogKey(target, e))
        target.InjectKey(e);
    }
  }

  /// <summary>
  /// The form the user works in: the last opened form of the running loop whose window or drop-down has a focused
  /// control, else the last opened one. A form another backend left open has no part in the loop, and its handle means
  /// nothing to the backend that asks.
  /// </summary>
  internal static Form? TargetForm() {
    var running = Application.Current;
    var forms = Form.OpenWindows();
    Form? last = null;
    for (var i = forms.Count - 1; i >= 0; --i) {
      var form = forms[i];
      if (running is not null && !ReferenceEquals(form.Backend, running))
        continue;
      if (form.ActiveControl is { Focused: true } || DropDownSurface.FocusedOver(form) is not null)
        return form;
      last ??= form;
    }
    return last;
  }

  /// <summary>Turns <c>SendKeys</c> syntax into the presses and releases it means.</summary>
  /// <exception cref="ArgumentException"><paramref name="keys"/> is not valid <c>SendKeys</c> syntax.</exception>
  internal static KeyStroke[] Parse(string keys) {
    ArgumentNullException.ThrowIfNull(keys);
    var strokes = new List<KeyStroke>(keys.Length * 2);
    var held = new List<Keys>(3);     // modifiers waiting for the next key
    var groups = new Stack<int>();    // held.Count when each group opened
    var i = 0;
    while (i < keys.Length) {
      var c = keys[i];
      switch (c) {
        case '+' or '^' or '%': {
          var modifier = c switch { '+' => Keys.ShiftKey, '^' => Keys.ControlKey, _ => Keys.Menu };
          strokes.Add(new(modifier, true));
          held.Add(modifier);
          ++i;
          continue;
        }
        case '(':
          groups.Push(held.Count);
          ++i;
          continue;
        case ')': {
          if (groups.Count == 0)
            throw new ArgumentException($"Unbalanced ')' at {i} in '{keys}'.", nameof(keys));
          Release(strokes, held, groups.Pop());
          ++i;
          Release(strokes, held, groups.Count > 0 ? groups.Peek() : 0);
          continue;
        }
        case '{': {
          var close = keys.IndexOf('}', i + (i + 1 < keys.Length && keys[i + 1] == '}' ? 2 : 1));
          if (close < 0)
            throw new ArgumentException($"Unclosed '{{' at {i} in '{keys}'.", nameof(keys));
          var body = keys[(i + 1)..close];
          var count = 1;
          var space = body.LastIndexOf(' ');
          if (space > 0 && int.TryParse(body.AsSpan(space + 1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var repeat)) {
            count = repeat;
            body = body[..space];
          }
          var named = body.Length == 1 ? Keys.None : Named(body);
          if (body.Length != 1 && named == Keys.None)
            throw new ArgumentException($"Unknown key '{{{body}}}' in '{keys}'.", nameof(keys));
          for (var n = 0; n < count; ++n)
            if (named != Keys.None)
              Press(strokes, named);
            else
              Type(strokes, body[0]);
          i = close + 1;
          break;
        }
        case '~':
          Press(strokes, Keys.Enter);
          ++i;
          break;
        case '}':
          throw new ArgumentException($"Unbalanced '}}' at {i} in '{keys}'.", nameof(keys));
        default:
          if (held.Count > 0 && char.IsAsciiLetterOrDigit(c))
            Press(strokes, (Keys)char.ToUpperInvariant(c));
          else
            Type(strokes, c);
          ++i;
          break;
      }

      // A modifier outside a group applies to one key only.
      Release(strokes, held, groups.Count > 0 ? groups.Peek() : 0);
    }

    if (groups.Count > 0)
      throw new ArgumentException($"Unbalanced '(' in '{keys}'.", nameof(keys));
    Release(strokes, held, 0);
    return [.. strokes];
  }

  private static void Release(List<KeyStroke> strokes, List<Keys> held, int keep) {
    for (var n = held.Count - 1; n >= keep; --n) {
      strokes.Add(new(held[n], false));
      held.RemoveAt(n);
    }
  }

  private static void Press(List<KeyStroke> strokes, Keys key) {
    strokes.Add(new(key, true));
    strokes.Add(new(key, false));
  }

  private static void Type(List<KeyStroke> strokes, char c) {
    strokes.Add(new(Keys.None, true, c));
    strokes.Add(new(Keys.None, false, c));
  }

  /// <summary>The key a <c>{NAME}</c> means, or <see cref="Keys.None"/>.</summary>
  private static Keys Named(string name) => name.ToUpperInvariant() switch {
    "BACKSPACE" or "BS" or "BKSP" => Keys.Back,
    "BREAK" => Keys.Cancel,
    "CAPSLOCK" => Keys.CapsLock,
    "DELETE" or "DEL" => Keys.Delete,
    "DOWN" => Keys.Down,
    "END" => Keys.End,
    "ENTER" => Keys.Enter,
    "ESC" => Keys.Escape,
    "HELP" => Keys.Help,
    "HOME" => Keys.Home,
    "INSERT" or "INS" => Keys.Insert,
    "LEFT" => Keys.Left,
    "NUMLOCK" => Keys.NumLock,
    "PGDN" => Keys.PageDown,
    "PGUP" => Keys.PageUp,
    "PRTSC" => Keys.PrintScreen,
    "RIGHT" => Keys.Right,
    "SCROLLLOCK" => Keys.Scroll,
    "TAB" => Keys.Tab,
    "UP" => Keys.Up,
    "ADD" => Keys.Add,
    "SUBTRACT" => Keys.Subtract,
    "MULTIPLY" => Keys.Multiply,
    "DIVIDE" => Keys.Divide,
    var f when f.Length is 2 or 3 && f[0] == 'F' && int.TryParse(f.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n is >= 1 and <= 24
      => Keys.F1 + (n - 1),
    _ => Keys.None,
  };
}
