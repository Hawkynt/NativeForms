using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// A form that is no top-level window: TopLevel off, it is a control like a panel, hosted in another
// control's client area — a document pane of a docking layout, a page of a wizard. It realizes onto a
// canvas inside its parent, as an MDI child does, without the caption and frame an MDI child draws.
public partial class Form {
  /// <summary>Whether <see cref="TopLevel"/> is off.</summary>
  private bool _hosted;

  /// <summary>Whether a hosted form raised <see cref="Load"/> since it was last realized.</summary>
  private bool _hostedLoaded;

  /// <summary>
  /// Whether the form is a top-level window (the default), or a control another control hosts. Off, the form
  /// goes into a parent's <see cref="Control.Controls"/> like a panel: it realizes onto a canvas in the parent's
  /// client area, painted in its <see cref="Control.BackColor"/>, without caption or frame on any backend (Windows
  /// Forms draws a child window's caption for a bordered form; a docking layout or a wizard page sets
  /// <see cref="FormBorderStyle.None"/> anyway). <see cref="Show()"/> makes it visible, <see cref="Load"/> follows
  /// once it is realized and visible, and <see cref="Close"/> asks <see cref="FormClosing"/>, takes it out of its
  /// parent and raises <see cref="FormClosed"/>. The window members (<see cref="WindowState"/>, <see cref="Opacity"/>,
  /// <see cref="TopMost"/> …) keep their values without a window to apply them to. Turning it off on a form shown
  /// as a window takes the window away; an MDI child is never top-level.
  /// </summary>
  /// <exception cref="ArgumentException">Turned on for a form that sits in another control.</exception>
  [DesignerBrowsable(false)]
  public bool TopLevel {
    get => !_hosted && _mdiFrame is null;
    set {
      if (value == !_hosted)
        return;

      if (value && this.Parent is not null && _mdiFrame is null)
        throw new ArgumentException("A top-level form cannot sit in another control.", nameof(value));

      if (!value && _window is not null)
        this.DisposePeerTree();

      _hosted = !value;
    }
  }

  /// <summary>Whether the form realizes onto a canvas in its parent rather than into a window of its own.</summary>
  private bool IsHostedInParent => this.Parent is not null && (_hosted || _mdiFrame is not null && this.Parent is MdiClient);

  /// <summary>Wires the canvas a hosted form was realized onto: it paints its background, and loads when it is shown.</summary>
  private void AttachHosted(ICanvasPeer canvas) {
    canvas.Paint += this.OnHostedPaint;
    _hostedLoaded = false;
    this.RaiseHostedLoad();
  }

  /// <summary>The canvas went with the peer: the next realization loads the form again.</summary>
  private void DetachHosted() => _hostedLoaded = false;

  /// <summary>Raises <see cref="Load"/> on a hosted form once it is realized and visible, once per realization.</summary>
  private void RaiseHostedLoad() {
    if (!_hosted || _hostedLoaded || _mdiFrame is not null || this.Peer is not ICanvasPeer || !this.IsVisibleLocal)
      return;

    _hostedLoaded = true;
    this.OnLoad(EventArgs.Empty);
  }

  private void OnHostedPaint(object? sender, PaintEventArgs e) {
    if (this.Backend is not { } backend)
      return;

    var back = this.ExplicitBackColor.IsEmpty ? this.ThemeFor(backend).ControlBackground : this.ExplicitBackColor;
    e.Graphics.FillRectangle(back, new(0, 0, this.Width, this.Height));
  }

  /// <inheritdoc/>
  /// <remarks>A hosted form raises <see cref="Load"/> the first time it shows realized.</remarks>
  protected override void OnVisibleChanged(EventArgs e) {
    base.OnVisibleChanged(e);
    this.RaiseHostedLoad();
  }

  /// <summary>
  /// Closes a hosted form: <see cref="FormClosing"/> may veto; otherwise it leaves its parent and
  /// <see cref="FormClosed"/> follows.
  /// </summary>
  private void CloseHosted(CloseReason reason) {
    var args = new FormClosingEventArgs(reason);
    this.RaiseClosing(args);
    if (args.Cancel)
      return;

    this.Parent?.Controls.Remove(this);
    this.RaiseClosed(new FormClosedEventArgs(reason));
  }
}
