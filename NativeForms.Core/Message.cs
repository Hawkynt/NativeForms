namespace Hawkynt.NativeForms;

/// <summary>
/// A window message, as <c>System.Windows.Forms.Message</c>: what an <see cref="IMessageFilter"/> sees. On Win32
/// it is the message the loop took from the queue; GTK and Cocoa synthesize the common input messages from their
/// own events (<c>docs/backends.md</c>, "Message filters"), with the same <see cref="WParam"/> and
/// <see cref="LParam"/> packing.
/// </summary>
public struct Message : IEquatable<Message> {
  /// <summary>The window the message is for: the HWND on Win32, the <c>GtkWidget*</c> on GTK, the <c>NSView*</c>
  /// on macOS — what <see cref="Control.Handle"/> answers for the control it reaches.</summary>
  public nint HWnd { get; set; }

  /// <summary>The message number (<c>WM_*</c>).</summary>
  public int Msg { get; set; }

  /// <summary>The message's first parameter.</summary>
  public nint WParam { get; set; }

  /// <summary>The message's second parameter.</summary>
  public nint LParam { get; set; }

  /// <summary>The answer to the message; filters see 0.</summary>
  public nint Result { get; set; }

  /// <summary>A message with these fields and no result.</summary>
  public static Message Create(nint hWnd, int msg, nint wparam, nint lparam)
    => new() { HWnd = hWnd, Msg = msg, WParam = wparam, LParam = lparam };

  /// <inheritdoc/>
  public readonly bool Equals(Message other)
    => this.HWnd == other.HWnd && this.Msg == other.Msg && this.WParam == other.WParam && this.LParam == other.LParam && this.Result == other.Result;

  /// <inheritdoc/>
  public override readonly bool Equals(object? obj) => obj is Message other && this.Equals(other);

  /// <inheritdoc/>
  public override readonly int GetHashCode() => HashCode.Combine(this.HWnd, this.Msg, this.WParam, this.LParam, this.Result);

  /// <summary>Whether both messages carry the same fields.</summary>
  public static bool operator ==(Message left, Message right) => left.Equals(right);

  /// <summary>Whether the messages differ in any field.</summary>
  public static bool operator !=(Message left, Message right) => !left.Equals(right);

  /// <inheritdoc/>
  public override readonly string ToString()
    => $"msg=0x{this.Msg:x} hwnd=0x{(long)this.HWnd:x} wparam=0x{(long)this.WParam:x} lparam=0x{(long)this.LParam:x} result=0x{(long)this.Result:x}";
}

/// <summary>Sees messages before they are dispatched, as <c>System.Windows.Forms.IMessageFilter</c>.</summary>
public interface IMessageFilter {
  /// <summary>Looks at a message before it is dispatched.</summary>
  /// <returns><see langword="true"/> to swallow the message: it is not dispatched and no later filter sees it.</returns>
  bool PreFilterMessage(ref Message m);
}
