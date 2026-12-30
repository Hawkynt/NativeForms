namespace Hawkynt.NativeForms;

/// <summary>
/// The formatted texts of one column's cells, by model row: one slot per row up to <see cref="Capacity"/> rows, and
/// above that a window of <see cref="Capacity"/> slots, each remembering whose text it holds, so a grid of a million
/// rows keeps the texts it shows without a slot for every row.
/// </summary>
internal sealed class DataGridViewDisplayTextCache {
  /// <summary>The most slots a column keeps; far more than a screen of rows, so the shown rows never push each other out.</summary>
  public const int Capacity = 4096;

  private readonly string?[] _texts;

  // Above Capacity rows: the row each slot holds the text of, plus one; 0 for none.
  private readonly int[]? _rows;

  public DataGridViewDisplayTextCache(int rowCount) {
    this.RowCount = rowCount;
    _texts = new string?[Math.Clamp(rowCount, 0, Capacity)];
    _rows = rowCount > Capacity ? new int[Capacity] : null;
  }

  /// <summary>The row count the cache was made for; another count makes a new cache.</summary>
  public int RowCount { get; }

  /// <summary>How many slots the cache holds.</summary>
  public int SlotCount => _texts.Length;

  /// <summary>The cached text of a row, or <see langword="null"/> when there is none.</summary>
  public string? Get(int row) {
    if ((uint)row >= (uint)this.RowCount)
      return null;

    var slot = row % _texts.Length;
    return _rows is null || _rows[slot] == row + 1 ? _texts[slot] : null;
  }

  /// <summary>Keeps a row's text, taking its slot over from any row it held before.</summary>
  public void Set(int row, string text) {
    if ((uint)row >= (uint)this.RowCount)
      return;

    var slot = row % _texts.Length;
    _texts[slot] = text;
    if (_rows is not null)
      _rows[slot] = row + 1;
  }

  /// <summary>Drops a row's text.</summary>
  public void Clear(int row) {
    if ((uint)row >= (uint)this.RowCount)
      return;

    var slot = row % _texts.Length;
    if (_rows is null || _rows[slot] == row + 1)
      _texts[slot] = null;
  }
}
