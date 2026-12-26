using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// How a <see cref="DataGridView"/> cell, row, column or header looks and formats its value. A value type,
/// so styles are shared by copy and resolved on the paint path without allocating. Every member is
/// optional: an unset member (<see cref="Color.Empty"/>, <see langword="null"/>, an empty
/// <see cref="Format"/>, <see cref="DataGridViewTriState.NotSet"/>, an all-zero <see cref="Padding"/>)
/// inherits from the next level.
/// </summary>
/// <remarks>
/// A cell inherits in this order, the first level that sets a member winning (the order WinForms'
/// <c>DataGridViewCell.GetInheritedStyle</c> uses): the cell
/// (<see cref="DataGridViewColumn.CellStyleSelector"/>), the row (<see cref="DataGridView.RowStyleSelector"/>,
/// then <see cref="DataGridViewRowTemplate.DefaultCellStyle"/>), on odd display rows
/// <see cref="DataGridView.AlternatingRowsDefaultCellStyle"/>, then <see cref="DataGridView.RowsDefaultCellStyle"/>,
/// the column (<see cref="DataGridViewColumn.DefaultCellStyle"/>), the grid
/// (<see cref="DataGridView.DefaultCellStyle"/>), and finally the theme and the column's own settings.
/// The struct is mutable so a local can be filled member by member; a style property of the grid or a
/// column returns a copy, so change it by assigning a whole style (<c>grid.DefaultCellStyle = grid.DefaultCellStyle with { BackColor = c }</c>).
/// </remarks>
public struct DataGridViewCellStyle : IEquatable<DataGridViewCellStyle> {
  private object? _nullValue;
  private bool _hasNullValue;
  private object? _dataSourceNullValue;
  private bool _hasDataSourceNullValue;

  /// <summary>An empty style: every member inherits.</summary>
  public DataGridViewCellStyle() { }

  /// <summary>A style with the given colors and alignment; <see langword="null"/> inherits.</summary>
  /// <param name="foreColor">The text color.</param>
  /// <param name="backColor">The background.</param>
  /// <param name="alignment">The content alignment.</param>
  public DataGridViewCellStyle(Color? foreColor = null, Color? backColor = null, ContentAlignment? alignment = null) {
    this.ForeColor = foreColor ?? Color.Empty;
    this.BackColor = backColor ?? Color.Empty;
    this.Alignment = alignment;
  }

  /// <summary>The text color, or <see cref="Color.Empty"/> to inherit.</summary>
  public Color ForeColor { get; set; }

  /// <summary>The background, or <see cref="Color.Empty"/> to inherit.</summary>
  public Color BackColor { get; set; }

  /// <summary>The text color of a selected cell, or <see cref="Color.Empty"/> to inherit.</summary>
  public Color SelectionForeColor { get; set; }

  /// <summary>The background of a selected cell, or <see cref="Color.Empty"/> to inherit.</summary>
  public Color SelectionBackColor { get; set; }

  /// <summary>The font, or <see langword="null"/> to inherit.</summary>
  public Font? Font { get; set; }

  /// <summary>The content alignment, or <see langword="null"/> to inherit.</summary>
  public ContentAlignment? Alignment { get; set; }

  /// <summary>Whether text wraps: <see cref="DataGridViewTriState.True"/> breaks it into lines,
  /// <see cref="DataGridViewTriState.NotSet"/> inherits.</summary>
  public DataGridViewTriState WrapMode { get; set; }

  /// <summary>The space between the cell edges and its content, or all-zero to inherit.</summary>
  public Padding Padding { get; set; }

  /// <summary>
  /// The format string a value that implements <see cref="IFormattable"/> is shown with (<c>"N2"</c>,
  /// <c>"d"</c>), or empty to inherit. A column's <see cref="DataGridViewColumn.FormatSelector"/> wins over it.
  /// </summary>
  public string Format {
    readonly get => field ?? string.Empty;
    set => field = value;
  }

  /// <summary>The culture-specific formatting the value is shown with, or <see langword="null"/> to inherit
  /// (the current culture when nothing sets it).</summary>
  public IFormatProvider? FormatProvider { get; set; }

  /// <summary>Whether no <see cref="FormatProvider"/> is set, so values format with the current culture.</summary>
  public readonly bool IsFormatProviderDefault => this.FormatProvider is null;

  /// <summary>
  /// What a cell whose value is <see langword="null"/> or <see cref="DBNull"/> shows. Unset, or set to the
  /// empty string, inherits; any other value, <see langword="null"/> included, is set.
  /// </summary>
  public object? NullValue {
    readonly get => _hasNullValue ? _nullValue : string.Empty;
    set {
      _nullValue = value;
      _hasNullValue = value is not string { Length: 0 };
    }
  }

  /// <summary>Whether <see cref="NullValue"/> inherits.</summary>
  public readonly bool IsNullValueDefault => !_hasNullValue;

  /// <summary>
  /// What an edit stores when the cell is left showing <see cref="NullValue"/> (empty, by default): the data source's
  /// null. Unset, or set to <see cref="DBNull"/>, inherits and reads <see cref="DBNull"/>, as in WinForms; then a member
  /// of a reference type gets <see langword="null"/> and any other <see cref="DBNull"/>. Any other value,
  /// <see langword="null"/> included, is set.
  /// </summary>
  public object? DataSourceNullValue {
    readonly get => _hasDataSourceNullValue ? _dataSourceNullValue : DBNull.Value;
    set {
      _dataSourceNullValue = value;
      _hasDataSourceNullValue = value is not DBNull;
    }
  }

  /// <summary>Whether <see cref="DataSourceNullValue"/> inherits.</summary>
  public readonly bool IsDataSourceNullValueDefault => !_hasDataSourceNullValue;

  /// <summary>The data source null an edit to <paramref name="type"/> stores: the set one, else the type's.</summary>
  internal readonly object? DataSourceNullValueFor(Type? type)
      => _hasDataSourceNullValue ? _dataSourceNullValue : BindingFormatter.DefaultDataSourceNullValue(type);

  /// <summary>Data of the caller's own, carried along and inherited like the other members.</summary>
  public object? Tag { get; set; }

  /// <summary>Whether every member inherits.</summary>
  public readonly bool IsEmpty => this.Equals(default);

  /// <summary>Whether a member that changes the displayed text is set (<see cref="Format"/>,
  /// <see cref="FormatProvider"/>, <see cref="NullValue"/>).</summary>
  internal readonly bool AffectsText => this.Format.Length != 0 || this.FormatProvider is not null || _hasNullValue;

  /// <summary>
  /// This style with every unset member taken from <paramref name="fallback"/>: the one step of the
  /// inheritance chain. Copies only, so it is safe on the paint path.
  /// </summary>
  public readonly DataGridViewCellStyle InheritFrom(in DataGridViewCellStyle fallback) {
    var result = this;
    if (result.ForeColor.IsEmpty)
      result.ForeColor = fallback.ForeColor;
    if (result.BackColor.IsEmpty)
      result.BackColor = fallback.BackColor;
    if (result.SelectionForeColor.IsEmpty)
      result.SelectionForeColor = fallback.SelectionForeColor;
    if (result.SelectionBackColor.IsEmpty)
      result.SelectionBackColor = fallback.SelectionBackColor;
    result.Font ??= fallback.Font;
    result.Alignment ??= fallback.Alignment;
    if (result.WrapMode == DataGridViewTriState.NotSet)
      result.WrapMode = fallback.WrapMode;
    if (result.Padding == default)
      result.Padding = fallback.Padding;
    if (result.Format.Length == 0)
      result.Format = fallback.Format;
    result.FormatProvider ??= fallback.FormatProvider;
    if (!result._hasNullValue) {
      result._nullValue = fallback._nullValue;
      result._hasNullValue = fallback._hasNullValue;
    }

    if (!result._hasDataSourceNullValue) {
      result._dataSourceNullValue = fallback._dataSourceNullValue;
      result._hasDataSourceNullValue = fallback._hasDataSourceNullValue;
    }

    result.Tag ??= fallback.Tag;
    return result;
  }

  /// <summary>Formats a cell value the way this (resolved) style says.</summary>
  /// <param name="value">The value the column's selector produced.</param>
  internal readonly string FormatValue(object? value) {
    if (value is null || value is DBNull)
      return (_hasNullValue ? _nullValue : null)?.ToString() ?? string.Empty;

    var format = this.Format;
    if (value is IFormattable formattable && (format.Length != 0 || this.FormatProvider is not null))
      return formattable.ToString(format.Length == 0 ? null : format, this.FormatProvider) ?? string.Empty;

    return value.ToString() ?? string.Empty;
  }

  /// <inheritdoc/>
  public readonly bool Equals(DataGridViewCellStyle other)
    => this.ForeColor == other.ForeColor && this.BackColor == other.BackColor
      && this.SelectionForeColor == other.SelectionForeColor && this.SelectionBackColor == other.SelectionBackColor
      && this.Font == other.Font && this.Alignment == other.Alignment && this.WrapMode == other.WrapMode
      && this.Padding == other.Padding && this.Format == other.Format && Equals(this.FormatProvider, other.FormatProvider)
      && _hasNullValue == other._hasNullValue && Equals(_nullValue, other._nullValue)
      && _hasDataSourceNullValue == other._hasDataSourceNullValue && Equals(_dataSourceNullValue, other._dataSourceNullValue)
      && Equals(this.Tag, other.Tag);

  /// <inheritdoc/>
  public override readonly bool Equals(object? obj) => obj is DataGridViewCellStyle other && this.Equals(other);

  /// <inheritdoc/>
  public override readonly int GetHashCode()
    => HashCode.Combine(this.ForeColor, this.BackColor, this.SelectionBackColor, this.Font, this.Alignment, this.WrapMode, this.Format, _nullValue);

  /// <summary>Whether two styles set the same members to the same values.</summary>
  public static bool operator ==(DataGridViewCellStyle left, DataGridViewCellStyle right) => left.Equals(right);

  /// <summary>Whether two styles differ in any member.</summary>
  public static bool operator !=(DataGridViewCellStyle left, DataGridViewCellStyle right) => !left.Equals(right);

  /// <summary>The members that are set, as <c>Name=value</c> pairs; empty when everything inherits.</summary>
  public override readonly string ToString() {
    var parts = new List<string>();
    if (!this.BackColor.IsEmpty)
      parts.Add($"BackColor={this.BackColor.Name}");
    if (!this.ForeColor.IsEmpty)
      parts.Add($"ForeColor={this.ForeColor.Name}");
    if (!this.SelectionBackColor.IsEmpty)
      parts.Add($"SelectionBackColor={this.SelectionBackColor.Name}");
    if (!this.SelectionForeColor.IsEmpty)
      parts.Add($"SelectionForeColor={this.SelectionForeColor.Name}");
    if (this.Font is { } font)
      parts.Add($"Font={font}");
    if (this.Alignment is { } alignment)
      parts.Add($"Alignment={alignment}");
    if (this.WrapMode != DataGridViewTriState.NotSet)
      parts.Add($"WrapMode={this.WrapMode}");
    if (this.Padding != default)
      parts.Add($"Padding={this.Padding}");
    if (this.Format.Length != 0)
      parts.Add($"Format={this.Format}");
    if (_hasNullValue)
      parts.Add($"NullValue={_nullValue ?? "null"}");
    if (_hasDataSourceNullValue)
      parts.Add($"DataSourceNullValue={_dataSourceNullValue ?? "null"}");
    return string.Join(", ", parts);
  }
}
