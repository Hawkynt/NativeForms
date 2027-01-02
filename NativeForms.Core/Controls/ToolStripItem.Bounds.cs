using System.Drawing;

namespace Hawkynt.NativeForms;

// Where the strip puts an item, in Windows Forms' shape: the layout pass places each item through SetBounds, a moved
// slot raises OnBoundsChanged and OnLayout, and the settings WinForms' table and flow layouts read are kept.
public abstract partial class ToolStripItem {
  /// <summary>The arguments of the <see cref="OnLayout"/> a moved slot raises; one shared instance, so placing allocates nothing.</summary>
  private static readonly LayoutEventArgs _boundsLayout = new(null, "Bounds");

  /// <summary>
  /// The edges of the strip the item is bound to, as Windows Forms' <c>ToolStripItem.Anchor</c>. Kept for code that
  /// sets it: NativeForms' strips lay their items out in a row, a column or flowing, which places them whatever it
  /// says. <see cref="AnchorStyles.Top"/> | <see cref="AnchorStyles.Left"/> by default.
  /// </summary>
  public AnchorStyles Anchor {
    get => _settings?.Anchor ?? (AnchorStyles.Top | AnchorStyles.Left);
    set {
      if (value != this.Anchor)
        this.Settings.Anchor = value;
    }
  }

  /// <summary>
  /// The edge of the strip the item docks to, as Windows Forms' <c>ToolStripItem.Dock</c>. Kept for code that sets
  /// it, like <see cref="Anchor"/>. <see cref="DockStyle.None"/> by default.
  /// </summary>
  public DockStyle Dock {
    get => _settings?.Dock ?? DockStyle.None;
    set {
      if (value != this.Dock)
        this.Settings.Dock = value;
    }
  }

  /// <summary>
  /// The item's <see cref="Size"/> until one is set. Empty in the base, which the strip reads as "measure the
  /// item"; an override gives a derived item a designed size, which the strip lays it out at while
  /// <see cref="AutoSize"/> is off.
  /// </summary>
  protected virtual Size DefaultSize => Size.Empty;

  /// <summary>
  /// Places the item at <paramref name="bounds"/> in the strip's coordinates, as Windows Forms'
  /// <c>ToolStripItem.SetBounds</c>: a <see cref="ToolStrip"/>'s layout pass places every item on it through here,
  /// so an override can adjust the slot before passing it on. Called from code, it moves the slot until the next
  /// layout pass. A changed slot raises <see cref="OnBoundsChanged"/> (and <see cref="LocationChanged"/> when it
  /// moved). An item on no tool strip, or not on the strip itself (in the overflow), stays where it is; a menu bar
  /// and a status bar place their items themselves.
  /// </summary>
  /// <param name="bounds">The slot, in the strip's coordinates.</param>
  protected internal virtual void SetBounds(Rectangle bounds) {
    if (this.Owner is not ToolStripBase strip || !strip.PlaceItem(this, bounds, out var previous) || previous == bounds)
      return;

    this.OnBoundsChanged();
    if (previous.Location != bounds.Location)
      this.RaiseLocationChanged();
  }

  /// <summary>
  /// Called after <see cref="SetBounds"/> changed the item's slot, as Windows Forms' <c>ToolStripItem.OnBoundsChanged</c>.
  /// The base raises <see cref="OnLayout"/> for <c>"Bounds"</c>.
  /// </summary>
  protected virtual void OnBoundsChanged() => this.OnLayout(_boundsLayout);

  /// <summary>
  /// Lays the item's own content out after its slot changed, as Windows Forms' <c>ToolStripItem.OnLayout</c>. The base
  /// does nothing: the strip places the image and caption inside the slot when it paints.
  /// </summary>
  /// <param name="e">What changed: <see cref="LayoutEventArgs.AffectedProperty"/> is <c>"Bounds"</c>.</param>
  protected virtual void OnLayout(LayoutEventArgs e) { }
}
