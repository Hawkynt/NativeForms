namespace Hawkynt.NativeForms;

/// <summary>
/// What every row of a <see cref="DataGridView"/> starts from: its height and its own cell style. The
/// grid's rows are its <see cref="DataGridView.Items"/>, so there is no row object to copy; the template
/// applies to all of them at once.
/// </summary>
public sealed partial class DataGridViewRowTemplate : IEquatable<DataGridViewRowTemplate> {
  private DataGridView? _owner;
  private int _height;

  /// <summary>Creates a template; assign it to <see cref="DataGridView.RowTemplate"/>.</summary>
  public DataGridViewRowTemplate() { }

  internal DataGridViewRowTemplate(DataGridView owner) => _owner = owner;

  internal DataGridView? Owner {
    get => _owner;
    set {
      _owner = value;
      if (value is not null && _height > 0)
        value.RowHeight = _height;
    }
  }

  /// <summary>The height of a row: the same value as <see cref="DataGridView.RowHeight"/> once assigned
  /// to a grid.</summary>
  public int Height {
    get => _owner?.RowHeight ?? _height;
    set {
      _height = Math.Max(1, value);
      if (_owner is not null)
        _owner.RowHeight = _height;
    }
  }

  /// <summary>
  /// The style of every row: the row level of the inheritance chain, below
  /// <see cref="DataGridView.RowStyleSelector"/> and above the alternating and rows defaults.
  /// </summary>
  public DataGridViewCellStyle DefaultCellStyle {
    get => field;
    set {
      if (field == value)
        return;
      field = value;
      _owner?.OnRowTemplateStyleChanged();
    }
  }

  /// <summary>Two templates are equal when they give rows the same height and style, so the designer
  /// does not write a grid's untouched template.</summary>
  public bool Equals(DataGridViewRowTemplate? other)
    => other is not null && this.Height == other.Height && this.DefaultCellStyle == other.DefaultCellStyle;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => this.Equals(obj as DataGridViewRowTemplate);

  /// <inheritdoc/>
  public override int GetHashCode() => this.Height;
}
