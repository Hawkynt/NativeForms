using System.Drawing;

namespace Hawkynt.NativeForms;

// Right-to-left layout (#456): RightToLeft says which way text reads, RightToLeftLayout mirrors the
// coordinate system. The flag is offered by the controls Windows Forms offers it on (Form, TabControl,
// TreeView, ListView, ProgressBar, TrackBar, DateTimePicker, MonthCalendar); it lives in the sparse
// attached-value slot, so Control gains no field, and the per-type public members are thin wrappers
// over the shared core below.
public abstract partial class Control {
  private static readonly object _rightToLeftLayoutKey = new();
  private static readonly object _rightToLeftLayoutOn = true;

  /// <summary>The key of the <c>RightToLeftLayoutChanged</c> event the supporting controls declare.</summary>
  private protected static readonly object RightToLeftLayoutChangedEvent = new();

  /// <summary>
  /// Whether this control type has a <c>RightToLeftLayout</c> of its own. Such a control decides the
  /// layout for its subtree: under a resolved right-to-left direction it mirrors its own surface
  /// (painting, mouse input, native widget) and where its children sit. Other controls inherit the
  /// setting from the nearest ancestor that has one.
  /// </summary>
  private protected virtual bool SupportsRightToLeftLayout => false;

  /// <summary>The <c>RightToLeftLayout</c> value of a supporting control; <see langword="false"/> by default.</summary>
  private protected bool RightToLeftLayoutValue => this.TryGetAttached(_rightToLeftLayoutKey, out _);

  /// <summary>
  /// Sets the <c>RightToLeftLayout</c> value of a supporting control, raises its changed event and
  /// re-mirrors the subtree when the resolved layout flipped.
  /// </summary>
  private protected void SetRightToLeftLayout(bool value) {
    if (this.RightToLeftLayoutValue == value)
      return;

    var was = this.IsMirrored;
    if (value)
      this.SetAttached(_rightToLeftLayoutKey, _rightToLeftLayoutOn);
    else
      this.ClearAttached(_rightToLeftLayoutKey);

    this.RaiseRightToLeftLayoutChanged();
    if (this.IsMirrored != was)
      this.ReapplyMirroring();
  }

  /// <summary>Calls the supporting type's <c>OnRightToLeftLayoutChanged</c>.</summary>
  private protected virtual void RaiseRightToLeftLayoutChanged() => this.RaiseEvent(RightToLeftLayoutChangedEvent, EventArgs.Empty);

  /// <summary>
  /// Whether this control's client coordinates run right to left: its resolved direction is
  /// right-to-left and the nearest supporting control up the parent chain (itself included) has
  /// <c>RightToLeftLayout</c> on. A mirrored container places its children mirrored across its client
  /// width while their logical <see cref="Bounds"/> stay as set; a mirrored supporting control also
  /// paints and takes mouse input mirrored.
  /// </summary>
  [ComponentModel.DesignerBrowsable(false)]
  public bool IsMirrored {
    get {
      if (!this.IsRightToLeft)
        return false;

      for (var control = this; control is not null; control = control.Parent)
        if (control.SupportsRightToLeftLayout)
          return control.RightToLeftLayoutValue;

      return false;
    }
  }

  /// <summary>
  /// Whether a mirrored layout also mirrors this control's own surface — its painting, mouse
  /// coordinates and invalidated regions: an owner-drawn control with a <c>RightToLeftLayout</c>. A
  /// form only places its children mirrored.
  /// </summary>
  private protected virtual bool MirrorsOwnSurface => this.SupportsRightToLeftLayout && this is OwnerDrawnControl;

  /// <summary>Whether this control mirrors its own surface right now: it <see cref="MirrorsOwnSurface"/> and is <see cref="IsMirrored"/>.</summary>
  internal bool IsMirroredSurface => this.MirrorsOwnSurface && this.IsMirrored;

  /// <summary>
  /// The resolved layout of this control may have flipped: let it re-mirror its surface and re-place
  /// its children, then carry on into every descendant that inherits the layout from here.
  /// </summary>
  private void ReapplyMirroring() {
    this.OnMirroringChanged();
    if (_controls is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i) {
      children[i].PushPeerBounds();
      if (!children[i].SupportsRightToLeftLayout)
        children[i].ReapplyMirroring();
    }
  }

  /// <summary>Called when <see cref="IsMirrored"/> may have changed; owner-drawn controls repaint here.</summary>
  private protected virtual void OnMirroringChanged() { }

  /// <summary>Reflects a child's peer rectangle across this container's client width.</summary>
  /// <remarks>
  /// A control that mirrors its own surface reflects across its full width, as it paints, so a child it
  /// places beside its painted parts (a tab page beside a side strip) stays beside them. Any other
  /// container reflects across its <see cref="DisplayRectangle"/>.
  /// </remarks>
  internal Rectangle MirrorChildHorizontally(Rectangle bounds) {
    if (this.MirrorsOwnSurface)
      return new Rectangle(this.Width - bounds.Right, bounds.Y, bounds.Width, bounds.Height);

    // A scrolled container reflects across the client area, not across content that has moved.
    var display = this.DisplayRectangle;
    var scrolled = this.Scroller?.Offset.X ?? 0;
    return new Rectangle(display.Left + display.Right + (2 * scrolled) - bounds.Right, bounds.Y, bounds.Width, bounds.Height);
  }
}
