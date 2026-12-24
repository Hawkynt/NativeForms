using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Describes a pending check-state flip in a <see cref="CheckedListBox"/>. Raised before the state
/// changes; a handler vetoes the flip by resetting <see cref="NewValue"/> to <see cref="CurrentValue"/>.
/// </summary>
public sealed class ItemCheckEventArgs(int index, bool currentValue, bool newValue) : EventArgs {
  /// <summary>The index of the item about to flip.</summary>
  public int Index { get; } = index;

  /// <summary>The item's check state right now.</summary>
  public bool CurrentValue { get; } = currentValue;

  /// <summary>The state the item is about to take; writable so a handler can override or veto it.</summary>
  public bool NewValue { get; set; } = newValue;
}

/// <summary>
/// A <see cref="ListBox"/> whose rows carry a themed check square in front of the text. Checking is
/// independent of selection: by default the first click on a row selects it and a further click
/// toggles its check (<see cref="CheckOnClick"/> makes every click toggle), Space toggles the
/// selected rows, and every flip is announced through the vetoable <see cref="ItemCheck"/> event.
/// </summary>
[DesignerCategory("Data and visualization")]
public class CheckedListBox : ListBox {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.List;

  /// <inheritdoc/>
  /// <remarks>
  /// Never: the check box in each row is this control's own painting, and a platform list would drop it
  /// without a trace (PRD §12).
  /// </remarks>
  private protected override bool IsNativeEligible => false;

  private const int _GlyphGap = 4;

  /// <summary>Per-item check states, index-aligned with <see cref="ListControl.Items"/>.</summary>
  private readonly List<bool> _checkStates = [];

  /// <summary>Whether a single click toggles the check; otherwise a row must be selected first and
  /// only a click on the already-selected row toggles.</summary>
  public bool CheckOnClick { get; set; }

  /// <summary>
  /// Whether the check boxes carry a sunken three-dimensional edge, the classic look, on top of the
  /// theme's box. Off by default: the theme's own flat box.
  /// </summary>
  public bool ThreeDCheckBoxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>Always <see cref="DrawMode.Normal"/>: the rows carry this control's check boxes, so it
  /// paints them itself, and assigning another mode is ignored, as in Windows Forms.</summary>
  public override DrawMode DrawMode {
    get => DrawMode.Normal;
    set { }
  }

  /// <inheritdoc/>
  private protected override bool SupportsOwnerDraw => false;

  /// <summary>The checked row indices, sorted ascending. A live view over the check states.</summary>
  public IReadOnlyList<int> CheckedIndices => field ??= new CheckedIndexList(this);

  /// <summary>The checked items, in index order. A live view over the check states.</summary>
  public IReadOnlyList<object?> CheckedItems => field ??= new CheckedItemList(this);

  /// <summary>Raised before an item's check state flips; see <see cref="ItemCheckEventArgs"/>.</summary>
  public event EventHandler<ItemCheckEventArgs>? ItemCheck;

  /// <summary>Whether the item at the given index is checked.</summary>
  public bool GetItemChecked(int index) => _checkStates[index];

  /// <summary>
  /// Sets the item's check state, raising <see cref="ItemCheck"/> first; a handler may veto or
  /// redirect the change. Setting the state an item already has does nothing.
  /// </summary>
  public void SetItemChecked(int index, bool value) {
    var current = _checkStates[index];
    if (current == value)
      return;

    var args = new ItemCheckEventArgs(index, current, value);
    this.OnItemCheck(args);
    if (args.NewValue == current)
      return;

    _checkStates[index] = args.NewValue;
    this.Invalidate();
  }

  /// <summary>Raises <see cref="ItemCheck"/>.</summary>
  protected virtual void OnItemCheck(ItemCheckEventArgs e) => this.ItemCheck?.Invoke(this, e);

  /// <inheritdoc/>
  protected override void OnItemsChanged(ListChangedEventArgs e) {
    switch (e.ChangeType) {
      case ListChangeType.Added:
        _checkStates.Insert(e.Index, false);
        break;

      case ListChangeType.Removed:
        _checkStates.RemoveAt(e.Index);
        break;

      case ListChangeType.Replaced:
        _checkStates[e.Index] = false;
        break;

      case ListChangeType.Moved: {
          var state = _checkStates[e.OldIndex];
          _checkStates.RemoveAt(e.OldIndex);
          _checkStates.Insert(e.Index, state);
          break;
        }

      case ListChangeType.Reset:
        _checkStates.Clear();
        for (var i = this.Items.Count; i > 0; --i)
          _checkStates.Add(false);
        break;
    }

    base.OnItemsChanged(e);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (e.Button != MouseButtons.Left) {
      base.OnMouseDown(e);
      return;
    }

    var row = this.IndexFromPoint(e.X, e.Y);
    var toggles = row >= 0 && (this.CheckOnClick || this.GetSelected(row));
    base.OnMouseDown(e); // focus + selection gesture first, like the classic control
    if (toggles)
      this.SetItemChecked(row, !this.GetItemChecked(row));
  }

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    if (e.KeyCode != Keys.Space) {
      base.OnKeyDown(e);
      return;
    }

    var selected = this.SelectedIndices;
    for (var i = 0; i < selected.Count; ++i)
      this.SetItemChecked(selected[i], !this.GetItemChecked(selected[i]));

    e.Handled = true;
  }

  /// <inheritdoc/>
  protected override void OnDrawRow(IGraphics g, int index, Rectangle bounds, bool selected) {
    var boxTop = bounds.Y + Math.Max(0, (bounds.Height - this.Theme.CheckBoxSize) / 2);
    var box = new Rectangle(bounds.X + 2, boxTop, this.Theme.CheckBoxSize, this.Theme.CheckBoxSize);
    GlyphRenderer.DrawCheckBox(g, this.Theme, box, _checkStates[index]);
    if (this.ThreeDCheckBoxes)
      DrawSunkenEdge(g, this.Theme, box);

    var indent = this.Theme.CheckBoxSize + _GlyphGap + 2;
    base.OnDrawRow(g, index, new Rectangle(bounds.X + indent, bounds.Y, bounds.Width - indent, bounds.Height), selected);
  }

  /// <summary>
  /// The classic sunken edge around a check box: shadow along the top and left, light along the bottom
  /// and right, two lines deep, in shades of the theme's border so it reads in a dark theme too.
  /// </summary>
  private static void DrawSunkenEdge(IGraphics g, ITheme theme, Rectangle box) {
    var border = theme.Border;
    var shadow = Shade(border, 0.55);
    var darkShadow = Shade(border, 0.3);
    var light = theme.FieldBackground;
    var (left, top, right, bottom) = (box.Left, box.Top, box.Right - 1, box.Bottom - 1);
    g.DrawLine(shadow, left, top, right, top);
    g.DrawLine(shadow, left, top, left, bottom);
    g.DrawLine(light, left, bottom, right, bottom);
    g.DrawLine(light, right, top, right, bottom);
    g.DrawLine(darkShadow, left + 1, top + 1, right - 1, top + 1);
    g.DrawLine(darkShadow, left + 1, top + 1, left + 1, bottom - 1);
    g.DrawLine(border, left + 1, bottom - 1, right - 1, bottom - 1);
    g.DrawLine(border, right - 1, top + 1, right - 1, bottom - 1);
  }

  /// <summary>Darkens a colour towards black by <paramref name="factor"/> (1 keeps it).</summary>
  private static Color Shade(Color color, double factor)
      => Color.FromArgb(color.A, (int)(color.R * factor), (int)(color.G * factor), (int)(color.B * factor));

  /// <summary>A live, sorted view of the indices whose check state is on.</summary>
  private sealed class CheckedIndexList(CheckedListBox owner) : IReadOnlyList<int> {
    public int Count {
      get {
        var count = 0;
        var states = owner._checkStates;
        for (var i = 0; i < states.Count; ++i)
          if (states[i])
            ++count;

        return count;
      }
    }

    public int this[int index] {
      get {
        var states = owner._checkStates;
        for (var i = 0; i < states.Count; ++i)
          if (states[i] && index-- == 0)
            return i;

        throw new ArgumentOutOfRangeException(nameof(index));
      }
    }

    public IEnumerator<int> GetEnumerator() {
      for (var i = 0; i < owner._checkStates.Count; ++i)
        if (owner._checkStates[i])
          yield return i;
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }

  /// <summary>A live view of the items whose check state is on, in index order.</summary>
  private sealed class CheckedItemList(CheckedListBox owner) : IReadOnlyList<object?> {
    public int Count => owner.CheckedIndices.Count;

    public object? this[int index] => owner.Items[owner.CheckedIndices[index]];

    public IEnumerator<object?> GetEnumerator() {
      for (var i = 0; i < owner._checkStates.Count; ++i)
        if (owner._checkStates[i])
          yield return owner.Items[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
  }
}
