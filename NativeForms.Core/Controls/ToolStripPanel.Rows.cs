using System.Collections;

namespace Hawkynt.NativeForms;

public partial class ToolStripPanel {
  /// <summary>
  /// The rows of a <see cref="ToolStripPanel"/>, first (top or leftmost) first, as Windows Forms'
  /// <c>ToolStripPanel.ToolStripPanelRowCollection</c>. A row added here takes room once a strip joins it; a row
  /// taken out lets its strips go, which then join rows again at their locations.
  /// </summary>
  public partial class ToolStripPanelRowCollection : IReadOnlyList<ToolStripPanelRow> {
    private readonly ToolStripPanel _owner;
    private readonly List<ToolStripPanelRow> _rows = [];

    /// <summary>An empty collection of <paramref name="owner"/>'s rows.</summary>
    public ToolStripPanelRowCollection(ToolStripPanel owner) {
      ArgumentNullException.ThrowIfNull(owner);
      _owner = owner;
    }

    /// <summary>A collection of <paramref name="owner"/>'s rows holding <paramref name="value"/>.</summary>
    public ToolStripPanelRowCollection(ToolStripPanel owner, ToolStripPanelRow[] value) : this(owner) => this.AddRange(value);

    /// <summary>How many rows there are.</summary>
    public int Count => _rows.Count;

    /// <summary>Always <see langword="false"/>: rows can be added and removed.</summary>
    public bool IsReadOnly => false;

    /// <summary>The row at <paramref name="index"/>.</summary>
    public virtual ToolStripPanelRow this[int index] => _rows[index];

    /// <summary>Adds <paramref name="value"/> as the last row and answers its index.</summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is a row of another panel.</exception>
    public int Add(ToolStripPanelRow value) {
      this.Insert(_rows.Count, value);
      return _rows.IndexOf(value);
    }

    /// <summary>Adds <paramref name="value"/> as the last rows, in order.</summary>
    public void AddRange(params ToolStripPanelRow[] value) {
      ArgumentNullException.ThrowIfNull(value);
      foreach (var row in value)
        this.Add(row);
    }

    /// <summary>Adds the rows of <paramref name="value"/> as the last rows, in order.</summary>
    public void AddRange(ToolStripPanelRowCollection value) {
      ArgumentNullException.ThrowIfNull(value);
      var rows = new ToolStripPanelRow[value.Count];
      value.CopyTo(rows, 0);
      this.AddRange(rows);
    }

    /// <summary>Whether <paramref name="value"/> is one of the rows.</summary>
    public bool Contains(ToolStripPanelRow value) => _rows.Contains(value);

    /// <summary>Where <paramref name="value"/> is, or -1.</summary>
    public int IndexOf(ToolStripPanelRow value) => _rows.IndexOf(value);

    /// <summary>Copies the rows into <paramref name="array"/> from <paramref name="index"/> on.</summary>
    public void CopyTo(ToolStripPanelRow[] array, int index) => _rows.CopyTo(array, index);

    /// <summary>Puts <paramref name="value"/> at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="value"/> is a row of another panel.</exception>
    public void Insert(int index, ToolStripPanelRow value) {
      this.InsertRow(index, value);
      _owner.PerformLayout();
    }

    /// <summary>Takes <paramref name="value"/> out; its strips join rows again at their locations.</summary>
    public void Remove(ToolStripPanelRow value) {
      if (_rows.Contains(value))
        this.RemoveAt(_rows.IndexOf(value));
    }

    /// <summary>Takes the row at <paramref name="index"/> out; its strips join rows again at their locations.</summary>
    public void RemoveAt(int index) {
      var row = _rows[index];
      _rows.RemoveAt(index);
      row.Release();
      _owner.PerformLayout();
    }

    /// <summary>Takes every row out; the strips join rows again at their locations.</summary>
    public void Clear() {
      for (var i = _rows.Count - 1; i >= 0; --i)
        this.RemoveAt(i);
    }

    /// <inheritdoc/>
    public IEnumerator<ToolStripPanelRow> GetEnumerator() => _rows.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

    /// <summary>Puts <paramref name="value"/> at <paramref name="index"/> without a layout: the join that made it lays out.</summary>
    internal void InsertRow(int index, ToolStripPanelRow value) {
      ArgumentNullException.ThrowIfNull(value);
      if (!ReferenceEquals(value.ToolStripPanel, _owner))
        throw new ArgumentException("The row belongs to another panel.", nameof(value));
      if (_rows.Contains(value))
        return;

      _rows.Insert(index, value);
    }

    /// <summary>Drops a row left empty, without a layout of its own: the change that emptied it lays out.</summary>
    internal void RemoveRow(ToolStripPanelRow row) => _rows.Remove(row);
  }
}
