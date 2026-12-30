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

  /// <summary>The desktop session is ending — the user signs out, or the machine shuts down or restarts. Reported on
  /// every platform despite the name, which is Windows Forms'. Cancelling asks the session to stay; a session that
  /// ends regardless raises <see cref="Form.FormClosed"/> with this reason.</summary>
  WindowsShutDown,

  /// <summary>Something other than the user or the application asked the window to close: Task Manager's "End task", or
  /// another program posting <c>WM_CLOSE</c>. Only Windows tells this apart from <see cref="UserClosing"/>; no other
  /// platform reports it.</summary>
  TaskManagerClosing,

  /// <summary>The form's <see cref="Form.Owner"/> is closing: every owned form hears it before the owner does, any
  /// one of them can veto the owner's close, and the owned forms close with it.</summary>
  FormOwnerClosing,
}
