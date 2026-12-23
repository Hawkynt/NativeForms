namespace Hawkynt.NativeForms;

/// <summary>
/// Which user-interface cues a window shows and which of them changed, matching
/// <c>System.Windows.Forms.UICues</c>: focus rectangles and keyboard cues (the underlined mnemonics),
/// which Windows and GTK hide until the keyboard is used.
/// </summary>
[Flags]
public enum UICues {
  /// <summary>No cue shown, nothing changed.</summary>
  None = 0x00,

  /// <summary>Focus rectangles are shown.</summary>
  ShowFocus = 0x01,

  /// <summary>Keyboard cues (mnemonic underlines) are shown.</summary>
  ShowKeyboard = 0x02,

  /// <summary>Both cues are shown.</summary>
  Shown = ShowFocus | ShowKeyboard,

  /// <summary>Whether focus rectangles are shown changed.</summary>
  ChangeFocus = 0x04,

  /// <summary>Whether keyboard cues are shown changed.</summary>
  ChangeKeyboard = 0x08,

  /// <summary>Either cue changed.</summary>
  Changed = ChangeFocus | ChangeKeyboard,
}

/// <summary>
/// Describes a change of the cues a window shows, matching <c>System.Windows.Forms.UICuesEventArgs</c>;
/// <see cref="Control.ChangeUICues"/> carries it.
/// </summary>
public sealed class UICuesEventArgs(UICues uicues) : EventArgs {
  /// <summary>The cues shown now and the ones that changed, combined.</summary>
  internal UICues Cues { get; } = uicues;

  /// <summary>Whether focus rectangles are shown now.</summary>
  public bool ShowFocus => (this.Cues & UICues.ShowFocus) != 0;

  /// <summary>Whether keyboard cues are shown now.</summary>
  public bool ShowKeyboard => (this.Cues & UICues.ShowKeyboard) != 0;

  /// <summary>Whether showing focus rectangles changed.</summary>
  public bool ChangeFocus => (this.Cues & UICues.ChangeFocus) != 0;

  /// <summary>Whether showing keyboard cues changed.</summary>
  public bool ChangeKeyboard => (this.Cues & UICues.ChangeKeyboard) != 0;

  /// <summary>The cues that changed: <see cref="UICues.ChangeFocus"/>, <see cref="UICues.ChangeKeyboard"/> or both.</summary>
  public UICues Changed => this.Cues & UICues.Changed;
}
