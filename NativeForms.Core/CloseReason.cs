namespace Hawkynt.NativeForms;

/// <summary>Why a <see cref="Form"/> is closing, reported through <see cref="FormClosingEventArgs"/>.</summary>
public enum CloseReason {
  /// <summary>No close is in progress.</summary>
  None,

  /// <summary>The user is closing the window — the native close button, Alt+F4, ⌘W.</summary>
  UserClosing,

  /// <summary>Code is closing the window — <see cref="Form.Close"/>, including the modal teardown
  /// a <see cref="Form.DialogResult"/> verdict triggers.</summary>
  ProgrammaticClosing,

  /// <summary>The MDI container this child form lives in is closing; every child hears it before
  /// the container does, and any one of them can veto the container's close.</summary>
  MdiFormClosing,

  /// <summary><see cref="Application.Exit()"/> is closing every open form; any one of them can veto, which keeps
  /// them all open and the loop running.</summary>
  ApplicationExitCall,
}
