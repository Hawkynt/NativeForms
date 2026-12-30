using System.ComponentModel;
using System.Diagnostics;
using System.Timers;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// A control as the <see cref="ISynchronizeInvoke"/> every Windows Forms control is: what
/// <see cref="System.Timers.Timer.SynchronizingObject"/>, <see cref="FileSystemWatcher.SynchronizingObject"/> and
/// <see cref="Process.SynchronizingObject"/> take, so that their events are raised on the UI thread (#1168).
/// </summary>
/// <remarks>
/// Delegates are called by their own type, never by reflection: the handlers of those three components,
/// <see cref="Action"/>, <see cref="EventHandler"/>, <see cref="WaitCallback"/> and <see cref="SendOrPostCallback"/>.
/// </remarks>
public sealed class SynchronizeInvoke : ISynchronizeInvoke {
  private readonly Control _control;

  /// <summary>Calls through the UI thread of <paramref name="control"/>.</summary>
  public SynchronizeInvoke(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    _control = control;
  }

  /// <inheritdoc/>
  public bool InvokeRequired => _control.InvokeRequired;

  /// <summary>Queues the call for the UI thread.</summary>
  /// <exception cref="NotSupportedException">The delegate is of a type this class does not know.</exception>
  public IAsyncResult BeginInvoke(Delegate method, object?[]? args) => _control.BeginInvoke(Call(method, args));

  /// <summary>Waits for a queued call; <see langword="null"/>, as the calls return nothing.</summary>
  public object? EndInvoke(IAsyncResult result) => _control.EndInvoke(result);

  /// <summary>Calls on the UI thread and waits; <see langword="null"/>, as the calls return nothing.</summary>
  /// <exception cref="NotSupportedException">The delegate is of a type this class does not know.</exception>
  public object? Invoke(Delegate method, object?[]? args) {
    _control.Invoke(Call(method, args));
    return null;
  }

  private static Action Call(Delegate method, object?[]? args) {
    ArgumentNullException.ThrowIfNull(method);
    return method switch {
      Action action => action,
      ElapsedEventHandler elapsed => () => elapsed(args![0], (ElapsedEventArgs)args[1]!),
      FileSystemEventHandler changed => () => changed(args![0]!, (FileSystemEventArgs)args[1]!),
      RenamedEventHandler renamed => () => renamed(args![0]!, (RenamedEventArgs)args[1]!),
      ErrorEventHandler failed => () => failed(args![0]!, (ErrorEventArgs)args[1]!),
      DataReceivedEventHandler received => () => received(args![0]!, (DataReceivedEventArgs)args[1]!),
      EventHandler handler => () => handler(args![0], (EventArgs)args[1]!),
      WaitCallback callback => () => callback(args![0]),
      SendOrPostCallback callback => () => callback(args![0]),
      _ => throw new NotSupportedException($"{method.GetType()} cannot be called without reflection; hand an Action to Control.Invoke or BeginInvoke instead."),
    };
  }
}
