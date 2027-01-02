using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The tooltip an owner-drawn control shows for one of its own parts — a grid cell, a strip item, a
/// tree node — where a <see cref="ToolTip"/> component (one text per control) does not fit. It shares
/// that component's delays and popup painting: the owner calls <see cref="Arm"/> when the hovered
/// part changes, the tip shows after the initial delay, and it hides again after the auto-pop delay,
/// on <see cref="Hide"/>, or when the platform dismisses it. Created on first hover, so a control
/// nobody hovers pays one null reference.
/// </summary>
internal sealed class HoverTip(OwnerDrawnControl owner, Func<string?> textOfHoveredPart) {
  /// <summary>The <see cref="ToolTip"/> component's initial delay, in milliseconds.</summary>
  private const int _InitialDelay = 500;

  /// <summary>The <see cref="ToolTip"/> component's auto-pop delay, in milliseconds.</summary>
  private const int _AutoPopDelay = 5000;

  private Timer? _timer;
  private IPopupPeer? _popup;
  private string _text = string.Empty;
  private Point _location;
  private bool _shown;
  private bool _autoPopPhase;

  /// <summary>The pointer position in the owner's client coordinates; the tip opens just below it.</summary>
  public Point Location {
    set => _location = value;
  }

  /// <summary>The hovered part changed: takes down any tip that was up and, when the new part has
  /// tip text, starts the show delay.</summary>
  public void Arm() {
    this.Hide();
    if (owner.Backend is not { } backend || textOfHoveredPart() is null)
      return;

    var timer = _timer ??= this.CreateTimer(backend);
    timer.Interval = _InitialDelay;
    timer.Start();
  }

  /// <summary>Hides the tip and disarms any pending delay.</summary>
  public void Hide() {
    _timer?.Stop();
    _autoPopPhase = false;
    if (!_shown)
      return;

    _shown = false;
    _popup?.Hide();
  }

  /// <summary>Releases the timer and the popup; the owner calls this when it unrealizes.</summary>
  public void Dispose() {
    _shown = false;
    _autoPopPhase = false;
    _timer?.Dispose();
    _timer = null;
    _popup?.Dispose();
    _popup = null;
  }

  private Timer CreateTimer(IPlatformBackend backend) {
    var timer = new Timer(backend);
    timer.Tick += this.OnTick;
    return timer;
  }

  /// <summary>The show delay elapsed: shows the hovered part's tip below the pointer; the auto-pop
  /// delay elapsed: takes it down again.</summary>
  private void OnTick(object? sender, EventArgs e) {
    var timer = _timer!;
    timer.Stop();
    if (_autoPopPhase) {
      this.Hide();
      return;
    }

    if (owner.Backend is not { } backend || textOfHoveredPart() is not { } text)
      return;

    _text = text;
    var popup = _popup ??= this.CreatePopup(backend);
    _shown = true;
    popup.ShowAt(
        owner.PointToScreen(new Point(_location.X, _location.Y + owner.LogicalToDevice(ToolTip.CursorOffset))),
        ToolTip.MeasureTip(backend, text));

    _autoPopPhase = true;
    timer.Interval = _AutoPopDelay;
    timer.Start();
  }

  private IPopupPeer CreatePopup(IPlatformBackend backend) {
    var popup = backend.CreatePopup(owner.OwnerWindowPeer);

    // Passive, exactly like ToolTip's own surface: a tip that grabbed would spend the next click
    // dismissing itself instead of reaching the control underneath it.
    popup.LightDismiss = false;
    popup.Paint += (_, e) => ToolTip.PaintTip(e.Graphics, owner.Theme, _text);
    popup.Dismissed += (_, _) => _shown = false;
    return popup;
  }
}
