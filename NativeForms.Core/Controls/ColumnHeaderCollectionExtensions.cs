using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The Windows Forms shapes of <c>ListView.ColumnHeaderCollection</c> on <see cref="ListView.Columns"/>: columns
/// created from a caption, a width, an alignment, a key and an image, and found or removed by their
/// <see cref="ColumnHeader.Name"/>, ignoring case. <see cref="ColumnByKey"/> is WinForms' <c>Columns[key]</c>; the importer
/// rewrites that indexer to it.
/// </summary>
public static class ColumnHeaderCollectionExtensions {
  extension(ObservableList<ColumnHeader> columns) {
    /// <summary>Appends a column with the caption and returns it.</summary>
    public ColumnHeader Add(string? text) => Append(columns, Make(null, text));

    /// <summary>Appends a column with the caption and width and returns it.</summary>
    public ColumnHeader Add(string? text, int width) => Append(columns, Make(null, text, width));

    /// <summary>Appends a column with the caption, width and text alignment and returns it.</summary>
    public ColumnHeader Add(string? text, int width, ContentAlignment textAlign) => Append(columns, Make(null, text, width, textAlign));

    /// <summary>Appends a column with the key and caption and returns it.</summary>
    public ColumnHeader Add(string? key, string? text) => Append(columns, Make(key, text));

    /// <summary>Appends a column with the key, caption and width and returns it.</summary>
    public ColumnHeader Add(string? key, string? text, int width) => Append(columns, Make(key, text, width));

    /// <summary>Appends a column with the key, caption, width, text alignment and header image index and returns it.</summary>
    public ColumnHeader Add(string? key, string? text, int width, ContentAlignment textAlign, int imageIndex)
      => Append(columns, Make(key, text, width, textAlign, imageIndex));

    /// <summary>Appends a column with the key, caption, width, text alignment and header image key and returns it.</summary>
    public ColumnHeader Add(string? key, string? text, int width, ContentAlignment textAlign, string? imageKey)
      => Append(columns, Make(key, text, width, textAlign, imageKey: imageKey));

    /// <summary>Inserts a column with the caption at <paramref name="index"/>.</summary>
    public void Insert(int index, string? text) => columns.Insert(index, Make(null, text));

    /// <summary>Inserts a column with the caption and width at <paramref name="index"/>.</summary>
    public void Insert(int index, string? text, int width) => columns.Insert(index, Make(null, text, width));

    /// <summary>Inserts a column with the caption, width and text alignment at <paramref name="index"/>.</summary>
    public void Insert(int index, string? text, int width, ContentAlignment textAlign) => columns.Insert(index, Make(null, text, width, textAlign));

    /// <summary>Inserts a column with the key and caption at <paramref name="index"/>.</summary>
    public void Insert(int index, string? key, string? text) => columns.Insert(index, Make(key, text));

    /// <summary>Inserts a column with the key, caption and width at <paramref name="index"/>.</summary>
    public void Insert(int index, string? key, string? text, int width) => columns.Insert(index, Make(key, text, width));

    /// <summary>Inserts a column with the key, caption, width, text alignment and header image index at <paramref name="index"/>.</summary>
    public void Insert(int index, string? key, string? text, int width, ContentAlignment textAlign, int imageIndex)
      => columns.Insert(index, Make(key, text, width, textAlign, imageIndex));

    /// <summary>Inserts a column with the key, caption, width, text alignment and header image key at <paramref name="index"/>.</summary>
    public void Insert(int index, string? key, string? text, int width, ContentAlignment textAlign, string? imageKey)
      => columns.Insert(index, Make(key, text, width, textAlign, imageKey: imageKey));

    /// <summary>The first column whose <see cref="ColumnHeader.Name"/> is <paramref name="key"/>, ignoring case, or <see langword="null"/> (WinForms' <c>Columns[key]</c>).</summary>
    public ColumnHeader? ColumnByKey(string? key) => columns.IndexOfKey(key) is var index and >= 0 ? columns[index] : null;

    /// <summary>The index of the first column whose <see cref="ColumnHeader.Name"/> is <paramref name="key"/>, ignoring case, or -1.</summary>
    public int IndexOfKey(string? key) {
      if (string.IsNullOrEmpty(key))
        return -1;

      for (var i = 0; i < columns.Count; ++i)
        if (string.Equals(columns[i].Name, key, StringComparison.OrdinalIgnoreCase))
          return i;

      return -1;
    }

    /// <summary>Whether a column has the key <paramref name="key"/>, ignoring case.</summary>
    public bool ContainsKey(string? key) => columns.IndexOfKey(key) >= 0;

    /// <summary>Removes the first column with the key <paramref name="key"/>; an unknown key does nothing.</summary>
    public void RemoveByKey(string? key) {
      var index = columns.IndexOfKey(key);
      if (index >= 0)
        columns.RemoveAt(index);
    }

  }

  private static ColumnHeader Append(ObservableList<ColumnHeader> columns, ColumnHeader column) {
    columns.Add(column);
    return column;
  }

  // A column without a width keeps the toolkit's default. WinForms sizes a column of width -1 to its widest cell
  // and of -2 to its header; here a negative width is the default too.
  private static ColumnHeader Make(string? key, string? text, int? width = null, ContentAlignment textAlign = ContentAlignment.MiddleLeft,
      int imageIndex = -1, string? imageKey = null) {
    var column = new ColumnHeader { Name = key!, Text = text ?? string.Empty, TextAlign = textAlign, ImageIndex = imageIndex, ImageKey = imageKey };
    if (width is { } pixels && pixels >= ColumnHeader.AutoHeaderWidth)
      column.Width = pixels;

    return column;
  }
}
