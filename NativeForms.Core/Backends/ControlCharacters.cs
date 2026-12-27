namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// The control character a key types into a Windows edit — what <c>TranslateMessage</c> posts as <c>WM_CHAR</c> for
/// it — so a backend whose editor types no such character still raises <see cref="ITextBoxPeer.KeyPress"/> for it,
/// as a WinForms <c>TextBox</c> does for Enter (<c>'\r'</c>), Backspace (<c>'\b'</c>) and Ctrl+V (<c>'\x16'</c>).
/// </summary>
internal static class ControlCharacters {
  /// <summary>
  /// The character, or <c>'\0'</c> for a key that types no control character (a printable key, which the
  /// editor's own input reports; an Alt chord, which is a mnemonic or a menu key).
  /// </summary>
  /// <param name="keyCode">The key, without modifier bits.</param>
  /// <param name="modifiers">The modifiers held.</param>
  internal static char Of(Keys keyCode, KeyModifiers modifiers) {
    if ((modifiers & KeyModifiers.Alt) != 0)
      return '\0';

    if ((modifiers & KeyModifiers.Control) != 0)
      return keyCode switch {
        >= Keys.A and <= Keys.Z => (char)(keyCode - Keys.A + 1),
        Keys.OemOpenBrackets => '\x1B',
        Keys.OemPipe => '\x1C',
        Keys.OemCloseBrackets => '\x1D',
        Keys.Back => '\x7F',
        Keys.Enter => '\n',
        _ => '\0',
      };

    return keyCode switch {
      Keys.Back => '\b',
      Keys.Tab => '\t',
      Keys.Enter => '\r',
      Keys.Escape => '\x1B',
      _ => '\0',
    };
  }
}
