namespace Hawkynt.NativeForms;

/// <summary>
/// What happens to an exception that escapes an event handler on the UI thread, set through
/// <see cref="Application.SetUnhandledExceptionMode(UnhandledExceptionMode, bool)"/>. The numeric values
/// match <c>System.Windows.Forms.UnhandledExceptionMode</c>.
/// </summary>
public enum UnhandledExceptionMode {
  /// <summary>Catch it and route it to <see cref="Application.ThreadException"/> (or the
  /// <see cref="ThreadExceptionDialog"/>), except while a debugger is attached and nobody subscribed, so
  /// the debugger stops where it was thrown. A thread mode of <see cref="Automatic"/> defers to the
  /// application mode.</summary>
  Automatic,

  /// <summary>Never catch it: it leaves the callback and ends the application (or, thrown from
  /// <see cref="Form.Load"/> of the main form, leaves <see cref="Application.Run(Form)"/>).</summary>
  ThrowException,

  /// <summary>Always catch it and route it to <see cref="Application.ThreadException"/>, debugger or not.</summary>
  CatchException,
}
