using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>What a custom label draws besides its text, to show the range it stands for; only from the second row on.</summary>
public enum ChartLabelMarkStyle {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>A mark at each end.</summary>
  SideMark,

  /// <summary>A box around it.</summary>
  Box,

  /// <summary>A mark at each end and a line between them, broken by the text.</summary>
  LineSideMark,
}

/// <summary>What of the axis is drawn at a custom label.</summary>
[Flags]
public enum ChartGridTickTypes {
  /// <summary>Nothing.</summary>
  None = 0,

  /// <summary>A tick mark; the axis then has marks only at custom labels.</summary>
  TickMark = 1,

  /// <summary>A grid line; the axis then has grid lines only at custom labels.</summary>
  Gridline = 2,

  /// <summary>Both.</summary>
  All = TickMark | Gridline,
}

/// <summary>
/// A label of the application's own on an axis (<see cref="ChartAxis.CustomLabels"/>), centred between two values.
/// Categories and indexed points count from 1, so 0.5 to 1.5 is the first. Labels of the first row take the place of the
/// automatic ones; further rows lie beyond them.
/// </summary>
public class ChartCustomLabel : ChartNamedElement {
  /// <summary>An empty label.</summary>
  public ChartCustomLabel() { }

  /// <summary>A label for a range of the axis.</summary>
  public ChartCustomLabel(double fromPosition, double toPosition, string text, int rowIndex = 0, ChartLabelMarkStyle labelMark = ChartLabelMarkStyle.None, ChartGridTickTypes gridTicks = ChartGridTickTypes.None) {
    this.FromPosition = fromPosition;
    this.ToPosition = toPosition;
    this.Text = text;
    this.RowIndex = rowIndex;
    this.LabelMark = labelMark;
    this.GridTicks = gridTicks;
  }

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>Where the range starts.</summary>
  public double FromPosition {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? value : 0);
  }

  /// <summary>Where the range ends.</summary>
  public double ToPosition {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? value : 0);
  }

  /// <summary>The text.</summary>
  public string Text {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The row, 0 nearest to the axis.</summary>
  public int RowIndex {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 0, 100));
  }

  /// <summary>What shows the range of a label beyond the first row.</summary>
  public ChartLabelMarkStyle LabelMark {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether a tick mark or a grid line is drawn at the label.</summary>
  public ChartGridTickTypes GridTicks {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The text's colour; <see cref="Color.Empty"/> takes that of the axis' labels.</summary>
  public Color ForeColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of <see cref="LabelMark"/>; <see cref="Color.Empty"/> takes that of the axis' line.</summary>
  public Color MarkColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The tip shown while the pointer rests on the label.</summary>
  public string ToolTip {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The middle of the range.</summary>
  internal double Center => (this.FromPosition + this.ToPosition) / 2;

  /// <summary>Where the last layout pass put a label beyond the first row: its range along the axis, its row across.</summary>
  internal Rectangle Bounds { get; set; }
}

/// <summary>The custom labels of an axis.</summary>
public sealed class ChartCustomLabelCollection : ChartElementCollection<ChartCustomLabel> {
  internal ChartCustomLabelCollection(ChartAxis owner) : base(owner) { }

  /// <summary>Adds a label for a range of the axis and returns it.</summary>
  public ChartCustomLabel Add(double fromPosition, double toPosition, string text, int rowIndex = 0, ChartLabelMarkStyle labelMark = ChartLabelMarkStyle.None, ChartGridTickTypes gridTicks = ChartGridTickTypes.None) {
    var label = new ChartCustomLabel(fromPosition, toPosition, text, rowIndex, labelMark, gridTicks);
    this.Add(label);
    return label;
  }

  /// <summary>Whether a label takes the place of the automatic ones.</summary>
  internal bool ReplaceAutomatic {
    get {
      foreach (var label in this.Items)
        if (label.RowIndex == 0)
          return true;
      return false;
    }
  }

  /// <summary>Whether a label asks for a tick mark or a grid line, which then stand only at such labels.</summary>
  internal bool Draw(ChartGridTickTypes type) {
    foreach (var label in this.Items)
      if ((label.GridTicks & type) != 0)
        return true;
    return false;
  }

  /// <summary>The number of rows beyond the first.</summary>
  internal int OuterRows {
    get {
      var rows = 0;
      foreach (var label in this.Items)
        rows = Math.Max(rows, label.RowIndex);
      return rows;
    }
  }
}
