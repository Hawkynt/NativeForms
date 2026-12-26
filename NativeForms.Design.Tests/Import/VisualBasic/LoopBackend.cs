using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
using Font = Hawkynt.NativeForms.Drawing.Font;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// A display-free backend for running a converted program's message loop: <see cref="Run"/> calls
/// <see cref="RunAction"/> as the loop's body, <see cref="Quit"/> records that the loop was ended, and closing a
/// window raises its close events as a native window would. Peers other than windows, buttons and text boxes are
/// not needed by the programs these tests run.
/// </summary>
internal sealed class LoopBackend : IPlatformBackend {
  /// <summary>Runs inside <see cref="Run"/>, as the loop would dispatch the user's actions.</summary>
  public Action? RunAction { get; set; }

  /// <summary>Whether the toolkit ended the loop.</summary>
  public bool DidQuit { get; private set; }

  public string Name => "Loop";
  public bool IsSupported => true;
  public ITheme Theme => DefaultTheme.Instance;

  public event EventHandler? ThemeChanged { add { } remove { } }

  public double GetDpiScale() => 1.0;
  public IWindowPeer CreateWindow() => new LoopWindowPeer();
  public IButtonPeer CreateButton() => new LoopButtonPeer();
  public ILabelPeer CreateLabel() => throw new NotSupportedException();
  public ITextBoxPeer CreateTextBox() => new LoopTextBoxPeer();
  public IRichTextBoxPeer CreateRichTextBox() => throw new NotSupportedException();
  public ICanvasPeer CreateCanvas() => throw new NotSupportedException();
  public IPopupPeer CreatePopup(IWindowPeer? owner) => throw new NotSupportedException();
  public IImage CreateImage(int width, int height, ReadOnlySpan<int> argb) => new LoopImage(width, height, argb.ToArray());
  public ITimerPeer CreateTimer() => throw new NotSupportedException();
  public INotifyIconPeer CreateNotifyIcon() => throw new NotSupportedException();
  public Size GetScreenSize() => new(1920, 1080);
  public Size MeasureText(string text, Font font) => new(text.Length * 7, 16);
  public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null) => DialogResult.OK;
  public string[]? ShowFileDialog(in FileDialogOptions options) => null;
  public Color? ShowColorDialog(Color color) => null;
  public Font? ShowFontDialog(Font font) => null;
  public void SetClipboardText(string text) { }
  public string? GetClipboardText() => null;
  public void Post(Action action) => action();
  public void Run(IWindowPeer? mainWindow) => this.RunAction?.Invoke();
  public void Quit() => this.DidQuit = true;
}

internal abstract class LoopPeer : IControlPeer {
  public event EventHandler? GotFocus { add { } remove { } }
  public event EventHandler? LostFocus { add { } remove { } }
  public event EventHandler<MouseEventArgs>? PointerMove { add { } remove { } }
  public event EventHandler? PointerLeave { add { } remove { } }
  public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested { add { } remove { } }

  public void SetBounds(Rectangle bounds) { }
  public virtual void SetText(string text) { }
  public void SetVisible(bool visible) { }
  public void SetEnabled(bool enabled) { }
  public void SetFont(Font font) { }
  public void SetColors(Color foreColor, Color backColor) { }
  public void SetCursor(Cursor cursor) { }
  public Point PointToScreen(Point clientPoint) => clientPoint;
  public void Focus() { }
  public void ShowToolTip(string? text) { }
  public void Dispose() { }
}

/// <summary>An image that keeps its pixels, so a test reads back what a converted program drew.</summary>
internal sealed class LoopImage(int width, int height, int[] pixels) : IImage {
  public int Width => width;
  public int Height => height;
  public int[] Pixels => pixels;

  public bool TryCopyPixels(Span<int> argb) {
    if (argb.Length < pixels.Length)
      return false;
    pixels.CopyTo(argb);
    return true;
  }

  public void Dispose() { }
}

/// <summary>A window whose <see cref="Close"/> runs the veto and raises <see cref="Closed"/>, as the native close does.</summary>
internal sealed class LoopWindowPeer : LoopPeer, IWindowPeer {
  public event EventHandler? Closed;
  public event EventHandler<System.ComponentModel.CancelEventArgs>? CloseRequested;
  public event EventHandler<Rectangle>? BoundsChangedByUser { add { } remove { } }
  public event EventHandler<FormWindowState>? WindowStateChanged { add { } remove { } }

  public void AddChild(IControlPeer child) { }
  public void RemoveChild(IControlPeer child) { }
  public void Show() { }
  public void RunModal(IWindowPeer? owner) { }

  public void Close() {
    var args = new System.ComponentModel.CancelEventArgs();
    this.CloseRequested?.Invoke(this, args);
    if (!args.Cancel)
      this.Closed?.Invoke(this, EventArgs.Empty);
  }

  public void SetBorderStyle(FormBorderStyle borderStyle) { }
  public void SetWindowState(FormWindowState state) { }
  public void SetMinimizeBox(bool visible) { }
  public void SetMaximizeBox(bool visible) { }
  public void SetSizeLimits(Size minimum, Size maximum) { }
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) { }
  public void SetTopMost(bool topMost) { }
  public void SetQuitsOnClose(bool quits) { }
  public void SetOpacity(double opacity) { }
}

internal sealed class LoopButtonPeer : LoopPeer, IButtonPeer {
  public event EventHandler? Clicked { add { } remove { } }

  public void SetImage(IImage? image, ContentAlignment imageAlign, TextImageRelation relation) { }
  public void SetDefault(bool isDefault) { }
}

internal sealed class LoopTextBoxPeer : LoopPeer, ITextBoxPeer {
  private string _text = string.Empty;

  public event EventHandler? TextChangedByUser { add { } remove { } }
  public event EventHandler<KeyEventArgs>? KeyDown { add { } remove { } }

  public override void SetText(string text) => _text = text;
  public void SetMultiline(bool multiline) { }
  public void SetPlaceholder(string placeholder) { }
  public void SetPasswordChar(char passwordChar) { }
  public void SetReadOnly(bool readOnly) { }
  public void SetMaxLength(int maxLength) { }
  public void SetHasFrame(bool hasFrame) { }
  public void SetSelection(int start, int length) { }
  public (int Start, int Length) GetSelection() => (0, 0);
  public string GetText() => _text;
}
