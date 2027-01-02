using System.Drawing;

namespace Hawkynt.NativeForms;

// #1188: what a TableLayoutSplitter does to the tracks. Which tracks it drags, how far they go and what becomes of their
// lengths is converted from dotnet/wpf's GridSplitter (see THIRD-PARTY-NOTICE.dotnet-wpf.txt).
public partial class TableLayoutPanel {
  /// <summary>The two tracks a splitter drags.</summary>
  /// <param name="Columns">Whether they are columns.</param>
  /// <param name="First">The one before the splitter, or its own.</param>
  /// <param name="Second">The one after it, or its own.</param>
  /// <param name="Own">The splitter's own.</param>
  /// <param name="Thickness">What the splitter needs of its own one.</param>
  /// <param name="Spare">How far the splitter is from the far edge of the table.</param>
  internal readonly record struct SplitTracks(bool Columns, int First, int Second, int Own, int Thickness, int Spare);

  /// <summary>The length of a track, as its style had it.</summary>
  internal readonly record struct TrackLength(SizeType Type, float Size);

  /// <summary>The tracks <paramref name="splitter"/> drags; <see langword="false"/> when one of them does not exist or it spans several.</summary>
  internal bool TryGetSplit(TableLayoutSplitter splitter, bool columns, TableResizeBehavior behavior, out SplitTracks split) {
    split = default;
    var cell = this.GetPositionFromControl(splitter);
    var own = columns ? cell.Column : cell.Row;
    if (own < 0 || (columns ? this.GetColumnSpan(splitter) : this.GetRowSpan(splitter)) != 1)
      return false;

    var first = behavior == TableResizeBehavior.CurrentAndNext ? own : own - 1;
    var second = behavior == TableResizeBehavior.PreviousAndCurrent ? own : own + 1;
    if (first < 0 || second >= this.TrackCount(columns))
      return false;

    var display = this.DisplayRectangle;
    split = new(columns, first, second, own, Math.Min(splitter.Width, splitter.Height), columns ? display.Right - splitter.Right : display.Bottom - splitter.Bottom);
    return true;
  }

  /// <summary>The size of a track in pixels, without the grid line beside it.</summary>
  internal int TrackSize(bool columns, int track) => (columns ? _columnWidths : _rowHeights)[track];

  /// <summary>Whether a track takes a share of the space that is left.</summary>
  internal bool IsShare(bool columns, int track)
    => (this.StyleAt(columns, track)?.SizeType ?? (this.IsWindowsForms ? SizeType.AutoSize : SizeType.Percent)) == SizeType.Percent;

  private int TrackCount(bool columns) => columns ? _layoutColumns : _layoutRows;

  /// <summary>Moves the line between two tracks as far towards <paramref name="distance"/> as their limits allow.</summary>
  /// <returns>Whether a track changed.</returns>
  internal bool MoveSplit(in SplitTracks split, int distance) {
    var columns = split.Columns;
    var (first, second) = (this.TrackSize(columns, split.First), this.TrackSize(columns, split.Second));
    var (least1, greatest1) = this.Limits(split, split.First);
    var (least2, greatest2) = this.Limits(split, split.Second);
    var (firstShares, secondShares) = (this.IsShare(columns, split.First), this.IsShare(columns, split.Second));
    var (low, high) = (firstShares, secondShares) switch {
      (true, true) => (-Math.Min(first - least1, greatest2 - second), Math.Min(greatest1 - first, second - least2)),
      (false, _) => (least1 - first, Math.Min(greatest1 - first, this.Room(split))),
      _ => (-Math.Min(greatest2 - second, this.Room(split)), second - least2),
    };
    // A track beyond its limits already, in a small window, does not jump.
    distance = Math.Clamp(distance, Math.Min(0, low), Math.Max(0, high));
    if (distance == 0)
      return false;

    this.SuspendLayout();
    try {
      if (!firstShares)
        this.SetTrack(columns, split.First, new(SizeType.Absolute, first + distance));
      else if (!secondShares)
        this.SetTrack(columns, split.Second, new(SizeType.Absolute, second - distance));
      else
        // One unit a pixel: that is exact, and the tracks that are not dragged stay as they are also where a limit holds one.
        for (var i = this.TrackCount(columns) - 1; i >= 0; --i)
          if (this.IsShare(columns, i))
            this.SetTrack(columns, i, new(SizeType.Percent, this.TrackSize(columns, i) + (i == split.First ? distance : i == split.Second ? -distance : 0)));
    } finally {
      this.ResumeLayout();
    }

    return true;
  }

  private (int Least, int Greatest) Limits(in SplitTracks split, int track) {
    var style = this.StyleAt(split.Columns, track);
    var least = style?.MinimumSize ?? 0;
    return (track == split.Own ? Math.Max(least, split.Thickness) : least, style?.EffectiveMaximum ?? int.MaxValue);
  }

  /// <summary>How much a track of a length of its own can grow: what the sharing ones can give, else up to the edge.</summary>
  private int Room(in SplitTracks split) {
    var (room, shares) = (0, false);
    for (var i = this.TrackCount(split.Columns) - 1; i >= 0; --i)
      if (this.IsShare(split.Columns, i)) {
        shares = true;
        room += Math.Max(0, this.TrackSize(split.Columns, i) - this.Limits(split, i).Least);
      }

    return shares ? room : Math.Max(0, split.Spare);
  }

  /// <summary>The lengths of the columns or rows that have a style.</summary>
  internal TrackLength[] GetTrackLengths(bool columns) {
    var lengths = new TrackLength[columns ? this.ColumnStyles.Count : this.RowStyles.Count];
    for (var i = 0; i < lengths.Length; ++i)
      lengths[i] = this.StyleAt(columns, i) is { } style ? new(style.SizeType, style.Size) : default;
    return lengths;
  }

  /// <summary>Gives the columns or rows the lengths of <see cref="GetTrackLengths"/> again; the styles added since go.</summary>
  internal void RestoreTrackLengths(bool columns, TrackLength[] lengths) {
    this.SuspendLayout();
    try {
      for (var i = (columns ? this.ColumnStyles.Count : this.RowStyles.Count) - 1; i >= lengths.Length; --i)
        if (columns)
          this.ColumnStyles.RemoveAt(i);
        else
          this.RowStyles.RemoveAt(i);
      for (var i = 0; i < lengths.Length; ++i)
        this.SetTrack(columns, i, lengths[i]);
    } finally {
      this.ResumeLayout();
    }
  }

  /// <summary>Gives a track a length, and a style to it and those before it that have none.</summary>
  private void SetTrack(bool columns, int track, TrackLength length) {
    var type = this.IsWindowsForms ? SizeType.AutoSize : SizeType.Percent;
    while ((columns ? this.ColumnStyles.Count : this.RowStyles.Count) <= track)
      if (columns)
        this.ColumnStyles.Add(new(type, 100));
      else
        this.RowStyles.Add(new(type, 100));

    if (this.StyleAt(columns, track) is not { } style)
      return;
    style.SizeType = length.Type;
    style.Size = length.Size;
  }

  /// <summary>
  /// Whether a child is a splitter pinned to cells another pinned child has too. The cells of Windows Forms give a cell to one
  /// child only; a splitter at the edge of a cell lies over what is in it.
  /// </summary>
  private bool SharesItsCell(int index, int children) {
    if (this.Controls[index] is not TableLayoutSplitter || this.GetSlot(this.Controls[index]) is not { Column: >= 0, Row: >= 0 } own)
      return false;

    var cells = Cells(own);
    for (var i = 0; i < children; ++i)
      if (i != index && this.TakesPart(i) && this.GetSlot(this.Controls[i]) is { Column: >= 0, Row: >= 0 } other && cells.IntersectsWith(Cells(other)))
        return true;

    return false;

    static Rectangle Cells(in Slot slot) => new(slot.Column, slot.Row, slot.ColumnSpan, slot.RowSpan);
  }

  /// <summary>Puts the splitters that share their cells there, once the others have theirs.</summary>
  private void PlaceSharing(int children, int columns, int rows) {
    for (var i = 0; i < children; ++i)
      if (this.TakesPart(i) && this.SharesItsCell(i, children)) {
        ref var placement = ref _placements[i];
        var slot = this.GetSlot(this.Controls[i]);
        (placement.Column, placement.Row) = (Math.Min(slot.Column, columns - 1), Math.Min(slot.Row, rows - 1));
        (placement.ColumnSpan, placement.RowSpan) = (Math.Min(slot.ColumnSpan, columns - placement.Column), Math.Min(slot.RowSpan, rows - placement.Row));
      }
  }
}
