namespace Hawkynt.NativeForms.Backends;

/// <summary>What <see cref="IWindowPeer.CloseRequested"/> carries when the backend can tell who asked for the close.</summary>
/// <param name="reason">Who asked; <see cref="CloseReason.None"/> when the backend cannot tell, which counts as the user.</param>
public sealed class WindowCloseRequestedEventArgs(CloseReason reason) : System.ComponentModel.CancelEventArgs {
  /// <summary>Who asked for the close. A close the application itself asked for keeps its own reason.</summary>
  public CloseReason Reason { get; } = reason;
}
