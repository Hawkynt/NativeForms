using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The sizing rule for one <see cref="TableLayoutPanel"/> track, specialized as
/// <see cref="ColumnStyle"/> and <see cref="RowStyle"/>. Editing a style that belongs to a live
/// panel re-lays the grid out immediately.
/// </summary>
public abstract partial class TableLayoutStyle {
  private protected TableLayoutStyle(SizeType sizeType, float size) {
    this.SizeType = sizeType;
    this.Size = size;
  }

  /// <summary>The panel this style currently sizes a track of, or <see langword="null"/>.</summary>
  internal Control? Owner { get; set; }

  /// <summary>How the track obtains its size.</summary>
  public SizeType SizeType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.NotifyOwnerLayout(this.SharedSizeGroup is not null);
    }
  }

  /// <summary>The pixel size (<see cref="SizeType.Absolute"/>) or percent weight (<see cref="SizeType.Percent"/>).</summary>
  internal float Size {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Owner?.PerformLayout();
    }
  }

  /// <summary>
  /// The smallest size the track may take, in pixels; <c>0</c> sets no floor. Wins over
  /// <see cref="MaximumSize"/> where the two cross.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int MinimumSize {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (field == value)
        return;

      field = value;
      this.NotifyOwnerLayout(this.SharedSizeGroup is not null);
    }
  }

  /// <summary>
  /// The largest size the track may take, in pixels; <c>0</c> sets no ceiling.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int MaximumSize {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (field == value)
        return;

      field = value;
      this.NotifyOwnerLayout(this.SharedSizeGroup is not null);
    }
  }

  /// <summary>
  /// Names a shared-size group: <see cref="SizeType.AutoSize"/> tracks with the same non-empty group name
  /// inside one <see cref="Control.IsSharedSizeScope"/> take the largest measured size among them, both
  /// within a table and across tables. Empty string is stored as <see langword="null"/>.
  /// </summary>
  public string? SharedSizeGroup {
    get => field;
    set {
      value = string.IsNullOrEmpty(value) ? null : value;
      if (string.Equals(field, value, StringComparison.Ordinal))
        return;

      field = value;
      if (value is not null)
        TableLayoutPanel.MarkSharedSizeGroupsUsed();

      this.NotifyOwnerLayout(sharedChanged: true);
    }
  }

  /// <summary>Whether either <see cref="MinimumSize"/> or <see cref="MaximumSize"/> is active.</summary>
  internal bool HasBounds => this.MinimumSize > 0 || this.MaximumSize > 0;

  /// <summary>The upper bound in pixels, with <see cref="MinimumSize"/> winning when the two cross, or <see cref="int.MaxValue"/> when unbounded.</summary>
  internal int EffectiveMaximum => this.MaximumSize > 0 ? Math.Max(this.MinimumSize, this.MaximumSize) : int.MaxValue;

  /// <summary>Clamps <paramref name="size"/> to [<see cref="MinimumSize"/>, <see cref="MaximumSize"/>], with <see cref="MinimumSize"/> winning when they cross.</summary>
  internal int Clamp(int size) {
    var max = this.MaximumSize;
    if (max > 0 && size > max)
      size = max;
    return size < this.MinimumSize ? this.MinimumSize : size;
  }

  private void NotifyOwnerLayout(bool sharedChanged) {
    if (sharedChanged && this.Owner is TableLayoutPanel table)
      table.OnSharedSizeStyleChanged();
    else
      this.Owner?.PerformLayout();
  }
}

/// <summary>The sizing rule for one <see cref="TableLayoutPanel"/> column.</summary>
public sealed partial class ColumnStyle : TableLayoutStyle {
  /// <summary>Creates an auto-sized column style.</summary>
  public ColumnStyle() : base(SizeType.AutoSize, 0) { }

  /// <summary>Creates a column style of the given kind with a zero size.</summary>
  public ColumnStyle(SizeType sizeType) : base(sizeType, 0) { }

  /// <summary>Creates a column style of the given kind and size.</summary>
  public ColumnStyle(SizeType sizeType, float width) : base(sizeType, width) { }

  /// <summary>The column's pixel width or percent weight, per <see cref="TableLayoutStyle.SizeType"/>.</summary>
  public float Width {
    get => this.Size;
    set => this.Size = value;
  }
}

/// <summary>The sizing rule for one <see cref="TableLayoutPanel"/> row.</summary>
public sealed partial class RowStyle : TableLayoutStyle {
  /// <summary>Creates an auto-sized row style.</summary>
  public RowStyle() : base(SizeType.AutoSize, 0) { }

  /// <summary>Creates a row style of the given kind with a zero size.</summary>
  public RowStyle(SizeType sizeType) : base(sizeType, 0) { }

  /// <summary>Creates a row style of the given kind and size.</summary>
  public RowStyle(SizeType sizeType, float height) : base(sizeType, height) { }

  /// <summary>The row's pixel height or percent weight, per <see cref="TableLayoutStyle.SizeType"/>.</summary>
  public float Height {
    get => this.Size;
    set => this.Size = value;
  }
}

/// <summary>
/// The ordered styles of a <see cref="TableLayoutPanel"/> axis. Tracks beyond the styled ones share
/// the remaining space equally; every mutation re-lays the owning grid out.
/// </summary>
public sealed partial class TableLayoutStyleCollection<TStyle> : IReadOnlyList<TStyle>
    where TStyle : TableLayoutStyle {
  private readonly Control _owner;
  private readonly List<TStyle> _items = [];

  internal TableLayoutStyleCollection(Control owner) => _owner = owner;

  /// <summary>The number of styles.</summary>
  public int Count => _items.Count;

  /// <summary>The style at the given track index; assigning replaces it and lays the grid out again.</summary>
  public TStyle this[int index] {
    get => _items[index];
    set {
      ArgumentNullException.ThrowIfNull(value);
      var hadShared = _items[index].SharedSizeGroup is not null || value.SharedSizeGroup is not null;
      _items[index].Owner = null;
      value.Owner = _owner;
      _items[index] = value;
      this.NotifyOwner(hadShared);
    }
  }

  /// <summary>Whether <paramref name="style"/> sizes one of the tracks.</summary>
  public bool Contains(TStyle style) => _items.Contains(style);

  /// <summary>The track <paramref name="style"/> sizes, or -1.</summary>
  public int IndexOf(TStyle style) => _items.IndexOf(style);

  /// <summary>Inserts a style for the track at <paramref name="index"/>; the styles after it move one track on.</summary>
  public void Insert(int index, TStyle style) {
    ArgumentNullException.ThrowIfNull(style);
    style.Owner = _owner;
    _items.Insert(index, style);
    this.NotifyOwner(style.SharedSizeGroup is not null);
  }

  /// <summary>Removes <paramref name="style"/>; a style that sizes no track changes nothing.</summary>
  public void Remove(TStyle style) {
    if (_items.IndexOf(style) is var index and >= 0)
      this.RemoveAt(index);
  }

  /// <summary>Appends a style for the next track.</summary>
  public void Add(TStyle style) {
    ArgumentNullException.ThrowIfNull(style);
    style.Owner = _owner;
    _items.Add(style);
    this.NotifyOwner(style.SharedSizeGroup is not null);
  }

  /// <summary>Removes the style at the given track index.</summary>
  public void RemoveAt(int index) {
    var hadShared = _items[index].SharedSizeGroup is not null;
    _items[index].Owner = null;
    _items.RemoveAt(index);
    this.NotifyOwner(hadShared);
  }

  /// <summary>Removes every style.</summary>
  public void Clear() {
    var hadShared = false;
    foreach (var style in _items) {
      if (style.SharedSizeGroup is not null)
        hadShared = true;
      style.Owner = null;
    }

    _items.Clear();
    this.NotifyOwner(hadShared);
  }

  private void NotifyOwner(bool sharedChanged) {
    if (sharedChanged && _owner is TableLayoutPanel table)
      table.OnSharedSizeStyleChanged();
    else
      _owner.PerformLayout();
  }

  /// <inheritdoc/>
  public IEnumerator<TStyle> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
