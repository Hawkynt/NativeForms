using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rows below a <see cref="PropertyGridRow"/>: where they come from, the rows made so far, and whether they are
/// shown. A value's parts come from what is known here of the toolkit's value types, or from the value itself — its
/// <see cref="IGridEditable"/> description, its own descriptors or its generated members — never from reflection.
/// </summary>
internal sealed class PropertyGridItems {
  private const string _Style = "style=";
  private const float _FontSize = 8.25f; // points: what WinForms gives a font named without a size

  private readonly Func<object?> _shown;                                       // what the rows describe; null has none
  private readonly Func<PropertyGridRow, IEnumerable<PropertyGridRow>> _create;
  private GridItemCollection? _rows;
  private object? _shownWhenMade;
  private bool _readOnlyWhenMade;

  private PropertyGridItems(Func<object?> shown, Func<PropertyGridRow, IEnumerable<PropertyGridRow>> create) {
    _shown = shown;
    _create = create;
  }

  /// <summary>The application's own source of the rows, if that is where they come from.</summary>
  public Func<IEnumerable<PropertyGridRow>>? Source { get; private init; }

  /// <summary>Whether the rows are to be shown, as long as there are any.</summary>
  public bool IsExpanded { get; set; }

  /// <summary>Rows an application makes itself, once.</summary>
  public static PropertyGridItems OfSource(Func<IEnumerable<PropertyGridRow>> source) => new(() => source, _ => source()) { Source = source };

  /// <summary>
  /// The parts of the value behind <paramref name="row"/>. A part of a value type is written by writing the whole value
  /// back, through the row's <see cref="PropertyGridRow.Validate"/> and any setter put in place of the typed one.
  /// </summary>
  public static PropertyGridItems OfValue(PropertyGridRow row, Func<object?> read, Action<object?>? write) {
    var typed = row.Set;
    return new(() => read() is { } value && IsDescribed(value) ? value : null, owner => PartsOf(read, owner.Set is null || write is null ? null : WriteBack));

    void WriteBack(object? value) {
      if (row.Validate?.Invoke(PropertyGrid.FormatValue(value)) is { } error)
        throw new ArgumentException(error);

      if (!ReferenceEquals(row.Set, typed) && value is not null && TextOf(value) is { } text)
        row.Set?.Invoke(text);
      else
        write!(value);

      row.ErrorText = null;
    }
  }

  /// <summary>The rows all of <paramref name="parts"/> have below them, merged into one each.</summary>
  public static PropertyGridItems OfMerged(PropertyGridRow[] parts) {
    return new(Shown, _ => Shared());

    object? Shown() {
      var all = new object[parts.Length];
      for (var i = 0; i < parts.Length; ++i)
        if (parts[i].Items?._shown() is { } shown)
          all[i] = shown;
        else
          return null;

      return all;
    }

    IEnumerable<PropertyGridRow> Shared() {
      foreach (var first in parts[0].GridItems) {
        var same = new PropertyGridRow[parts.Length];
        same[0] = first;
        var shared = true;
        for (var i = 1; shared && i < parts.Length; ++i) {
          var other = parts[i].GridItems[first.Name];
          shared = other is not null && other.Editor == first.Editor;
          same[i] = other!;
        }

        if (shared)
          yield return PropertyGrid.Merge(same);
      }
    }
  }

  /// <summary>Whether there are rows; rows not made yet are taken to be there.</summary>
  public bool HasRows(PropertyGridRow row)
    => _shown() is { } shown && (_rows is null || !this.IsCurrent(row, shown) || _rows.Count > 0);

  /// <summary>Whether the rows made so far describe something the row no longer shows.</summary>
  public bool IsStale(PropertyGridRow row) => _rows is not null && !this.IsCurrent(row, _shown());

  /// <summary>The rows, made when they are first needed and again once the row shows another object.</summary>
  public GridItemCollection? RowsOf(PropertyGridRow row) {
    if (_shown() is not { } shown)
      return null;
    if (_rows is { } made && this.IsCurrent(row, shown))
      return made;

    var before = _rows;
    var rows = new List<PropertyGridRow>();
    foreach (var item in _create(row)) {
      item.Parent = row;
      item.Category = row.Category;
      rows.Add(item);
    }

    _shownWhenMade = shown;
    _readOnlyWhenMade = row.Set is null;
    _rows = rows.Count == 0 ? GridItemCollection.Empty : new(rows);
    if (before is not null)
      KeepExpanded(before, rows);

    return _rows;
  }

  /// <summary>Opens the rows and those below them, <paramref name="depth"/> levels, never an object below itself.</summary>
  public void ExpandAll(PropertyGridRow row, int depth, List<object>? above = null) {
    if (depth <= 0 || !this.HasRows(row) || _shown() is not { } shown)
      return;

    above ??= [];
    if (!shown.GetType().IsValueType && above.Exists(open => Same(open, shown)))
      return;

    this.IsExpanded = true;
    above.Add(shown);
    foreach (var item in row.GridItems)
      item.Items?.ExpandAll(item, depth - 1, above);

    above.RemoveAt(above.Count - 1);
  }

  /// <summary>Closes the rows and those below them.</summary>
  public void CollapseAll() {
    this.IsExpanded = false;
    if (_rows is null)
      return;

    foreach (var item in _rows)
      item.Items?.CollapseAll();
  }

  /// <summary>Opens the rows of <paramref name="after"/> whose namesakes in <paramref name="before"/> were open.</summary>
  public static void KeepExpanded(IEnumerable<PropertyGridRow> before, IReadOnlyList<PropertyGridRow> after) {
    foreach (var old in before) {
      if (old.Items is not { IsExpanded: true } items)
        continue;

      foreach (var row in after)
        if (string.Equals(row.Name, old.Name, StringComparison.Ordinal)) {
          if (!ReferenceEquals(row, old) && row.Items is { } now && now.HasRows(row)) {
            now.IsExpanded = true;
            if (items._rows is { Count: > 0 } below)
              KeepExpanded(below, [.. row.GridItems]);
          }

          break;
        }
    }
  }

  private bool IsCurrent(PropertyGridRow row, object? shown) => _readOnlyWhenMade == row.Set is null && Same(_shownWhenMade, shown);

  /// <summary>Whether two shown values have the same parts: the same object, or two values of one type.</summary>
  private static bool Same(object? a, object? b) {
    if (a is object[] left && b is object[] right) {
      for (var i = 0; i < left.Length; ++i)
        if (!Same(left[i], right[i]))
          return false;

      return true;
    }

    return ReferenceEquals(a, b) || (a is ValueType && b is not null && a.GetType() == b.GetType());
  }

  // --- What has parts --------------------------------------------------------------------------

  /// <summary>Whether a value of <paramref name="type"/> may have parts; what a reference leads to is only known from the object.</summary>
  public static bool MayHaveParts(Type type) {
    var target = Nullable.GetUnderlyingType(type) ?? type;
    return target.IsValueType ? IsKnown(target) || DescribesItself(target) : target != typeof(string);
  }

  /// <summary>Whether <paramref name="type"/> is a class that describes its properties itself.</summary>
  public static bool IsDescribedObject(Type type) => !type.IsValueType && DescribesItself(type);

  private static bool DescribesItself(Type type)
    => typeof(IGridEditable).IsAssignableFrom(type) || typeof(IBindableItem).IsAssignableFrom(type) || typeof(ICustomTypeDescriptor).IsAssignableFrom(type);

  private static bool IsKnown(Type type)
    => type == typeof(Size) || type == typeof(SizeF) || type == typeof(Point) || type == typeof(PointF)
      || type == typeof(Rectangle) || type == typeof(RectangleF) || type == typeof(Padding) || type == typeof(Font);

  private static bool IsDescribed(object value)
    => value is IGridEditable or ICustomTypeDescriptor || (value is IBindableItem item ? item.GetBindableMembers().Count > 0 : IsKnown(value.GetType()));

  private static IEnumerable<PropertyGridRow> PartsOf(Func<object?> read, Action<object?>? write) {
    return read() switch {
      Size => [
        Part<Size, int>("Width", static s => s.Width, static (s, v) => new(v, s.Height)),
        Part<Size, int>("Height", static s => s.Height, static (s, v) => new(s.Width, v)),
      ],
      SizeF => [
        Part<SizeF, float>("Width", static s => s.Width, static (s, v) => new(v, s.Height)),
        Part<SizeF, float>("Height", static s => s.Height, static (s, v) => new(s.Width, v)),
      ],
      Point => [
        Part<Point, int>("X", static p => p.X, static (p, v) => new(v, p.Y)),
        Part<Point, int>("Y", static p => p.Y, static (p, v) => new(p.X, v)),
      ],
      PointF => [
        Part<PointF, float>("X", static p => p.X, static (p, v) => new(v, p.Y)),
        Part<PointF, float>("Y", static p => p.Y, static (p, v) => new(p.X, v)),
      ],
      Rectangle => [
        Part<Rectangle, int>("X", static r => r.X, static (r, v) => r with { X = v }),
        Part<Rectangle, int>("Y", static r => r.Y, static (r, v) => r with { Y = v }),
        Part<Rectangle, int>("Width", static r => r.Width, static (r, v) => r with { Width = v }),
        Part<Rectangle, int>("Height", static r => r.Height, static (r, v) => r with { Height = v }),
      ],
      RectangleF => [
        Part<RectangleF, float>("X", static r => r.X, static (r, v) => r with { X = v }),
        Part<RectangleF, float>("Y", static r => r.Y, static (r, v) => r with { Y = v }),
        Part<RectangleF, float>("Width", static r => r.Width, static (r, v) => r with { Width = v }),
        Part<RectangleF, float>("Height", static r => r.Height, static (r, v) => r with { Height = v }),
      ],
      Padding => [
        Part<Padding, int>("All", static p => p.All, static (p, v) => v < 0 ? p : new(v)),
        Part<Padding, int>("Left", static p => p.Left, static (p, v) => p with { Left = v }),
        Part<Padding, int>("Top", static p => p.Top, static (p, v) => p with { Top = v }),
        Part<Padding, int>("Right", static p => p.Right, static (p, v) => p with { Right = v }),
        Part<Padding, int>("Bottom", static p => p.Bottom, static (p, v) => p with { Bottom = v }),
      ],
      Font => [
        Part<Font, string>("Name", static f => f.Family, static (f, v) => new(v, f.SizeInPoints, f.Style)),
        Part<Font, float>("Size", static f => f.SizeInPoints, static (f, v) => new(f.Family, FontSize(v), f.Style)),
        Style("Bold", FontStyle.Bold),
        Style("Italic", FontStyle.Italic),
        Style("Strikeout", FontStyle.Strikeout),
        Style("Underline", FontStyle.Underline),
      ],
      IGridEditable editable => RowsOf(editable),
      ICustomTypeDescriptor described => RowsOf(described, write),
      IBindableItem bindable => RowsOf(bindable, write),
      _ => [],
    };

    // A part is read out of the whole, and written by writing the whole with the part replaced.
    PropertyGridRow Part<TOwner, TValue>(string name, Func<TOwner, TValue> get, Func<TOwner, TValue, TOwner> with)
      => Member(name, typeof(TValue), () => get((TOwner)read()!), write is null ? null : value => write(with((TOwner)read()!, (TValue)value!)));

    PropertyGridRow Style(string name, FontStyle flag)
      => Part<Font, bool>(name, f => (f.Style & flag) != 0, (f, on) => f.WithStyle(on ? f.Style | flag : f.Style & ~flag));
  }

  /// <summary>The rows an object adds to a grid, gathered in one of their own.</summary>
  private static IReadOnlyList<PropertyGridRow> RowsOf(IGridEditable editable) {
    var gathered = new PropertyGrid();
    editable.PopulateGrid(gathered);
    return gathered.Rows;
  }

  /// <summary>One row per browsable descriptor the value lists itself.</summary>
#if NET5_0_OR_GREATER
  [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The value writes its descriptors itself: they read and write it through their own overrides, and no member is looked up by reflection here.")]
#endif
  private static List<PropertyGridRow> RowsOf(ICustomTypeDescriptor described, Action<object?>? write) {
    var rows = new List<PropertyGridRow>();
    foreach (PropertyDescriptor property in described.GetProperties()) {
      if (!property.IsBrowsable)
        continue;

      var owner = described.GetPropertyOwner(property) ?? described;
      var label = property.DisplayName;
      var row = Member(string.IsNullOrEmpty(label) ? property.Name : label, property.PropertyType, () => property.GetValue(owner),
        property.IsReadOnly ? null : Writer(owner, value => property.SetValue(owner, value), write));
      row.Description = property.Description is { Length: > 0 } text ? text : null;
      if (row.Set is not null && property.CanResetValue(owner))
        row.Reset = () => property.ResetValue(owner);

      rows.Add(row);
    }

    return rows;
  }

  /// <summary>One row per browsable member the value's generated (or hand-written) lookup lists.</summary>
  private static List<PropertyGridRow> RowsOf(IBindableItem bindable, Action<object?>? write) {
    var rows = new List<PropertyGridRow>();
    foreach (var member in bindable.GetBindableMembers())
      if (member.IsBrowsable)
        rows.Add(Member(member.DisplayName, member.MemberType, () => member.GetValue(bindable),
          member.IsReadOnly ? null : Writer(bindable, value => member.SetValue(bindable, value), write)));

    return rows;
  }

  /// <summary>What writes a member of <paramref name="owner"/>: a value type is then written back to where it came from, a class is not.</summary>
  private static Action<object?>? Writer(object owner, Action<object?> set, Action<object?>? write)
    => owner is not ValueType ? set
      : write is null ? null
      : value => {
        set(value);
        write(owner);
      };

  // --- One part ----------------------------------------------------------------------------------

  /// <summary>A row for a member known by its type, with the editor and the text of <see cref="PropertyGrid.AddRow{T}"/>.</summary>
  private static PropertyGridRow Member(string name, Type type, Func<object?> get, Action<object?>? set) {
    var nullable = Nullable.GetUnderlyingType(type) is not null;
    var target = Nullable.GetUnderlyingType(type) ?? type;
    var row = new PropertyGridRow(name, () => PropertyGrid.FormatValue(get()), set is null || !HasText(target) ? null : text => set(PropertyGrid.ParseValue(type, text))) {
      Editor = PropertyGrid.EditorFor(target, nullable),
      AllowNull = nullable,
    };

    if (target.IsEnum) {
      var flags = IsFlags(target, out var choices);
      row.Editor = flags ? PropertyGridEditor.Flags : PropertyGridEditor.Choice;
      row.Choices = choices;
    }

    if (MayHaveParts(type))
      row.Items = OfValue(row, get, set);

    return row;
  }

  /// <summary>Whether a value of the type can be read back from the text a row shows.</summary>
  private static bool HasText(Type type)
    => type.IsPrimitive || type.IsEnum || IsKnown(type) || type == typeof(string) || type == typeof(object) || type == typeof(decimal)
      || type == typeof(Color) || type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(TimeOnly);

  /// <summary>
  /// The names of an enum to choose from, and whether several combine. Without reading the attribute: two members whose
  /// union has no name of its own are written as a list of names by a <c>[Flags]</c> enum, and as a number by any other.
  /// </summary>
  private static bool IsFlags(Type type, out string[] choices) {
    var names = Enum.GetNames(type);
    choices = names;
    var bits = new List<string>();
    foreach (var name in names)
      if (Bits(name) != 0)
        bits.Add(name);

    for (var i = 0; i < bits.Count; ++i)
      for (var j = i + 1; j < bits.Count; ++j)
        if (Enum.ToObject(type, Bits(bits[i]) | Bits(bits[j])).ToString()!.Contains(',')) {
          choices = [.. bits];
          return true;
        }

    return false;

    ulong Bits(string name) {
      var value = (IConvertible)Enum.Parse(type, name);
      return value.GetTypeCode() is TypeCode.UInt64 ? value.ToUInt64(null) : unchecked((ulong)value.ToInt64(null));
    }
  }

  // --- The text of the toolkit's value types ------------------------------------------------------

  /// <summary>
  /// The text of a toolkit value as WinForms' converters write it (<c>10, 20</c>, <c>Segoe UI, 9pt, style=Bold</c>) with
  /// the current culture's numbers and list separator, or <see langword="null"/> for any other value.
  /// </summary>
  public static string? TextOf(object value) {
    var culture = CultureInfo.CurrentCulture;
    var separator = culture.TextInfo.ListSeparator + " ";
    return value switch {
      Size s => Culture.Format(culture, $"{s.Width}{separator}{s.Height}"),
      SizeF s => Culture.Format(culture, $"{s.Width}{separator}{s.Height}"),
      Point p => Culture.Format(culture, $"{p.X}{separator}{p.Y}"),
      PointF p => Culture.Format(culture, $"{p.X}{separator}{p.Y}"),
      Rectangle r => Culture.Format(culture, $"{r.X}{separator}{r.Y}{separator}{r.Width}{separator}{r.Height}"),
      RectangleF r => Culture.Format(culture, $"{r.X}{separator}{r.Y}{separator}{r.Width}{separator}{r.Height}"),
      Padding p => Culture.Format(culture, $"{p.Left}{separator}{p.Top}{separator}{p.Right}{separator}{p.Bottom}"),
      Font { Family: null } => string.Empty,
      Font { Style: FontStyle.Regular } f => Culture.Format(culture, $"{f.Family}{separator}{f.SizeInPoints}pt"),
      Font f => Culture.Format(culture, $"{f.Family}{separator}{f.SizeInPoints}pt{separator}{_Style}{f.Style}"),
      _ => null,
    };
  }

  /// <summary>Reads what <see cref="TextOf"/> writes; <see langword="false"/> when <paramref name="type"/> is no toolkit value.</summary>
  /// <exception cref="FormatException">The text is no such value.</exception>
  public static bool TryParse(Type type, string text, CultureInfo culture, out object? value) {
    if (!IsKnown(type)) {
      value = null;
      return false;
    }

    if (type == typeof(Font)) {
      value = ParseFont(text, culture);
      return true;
    }

    var parts = text.Split(culture.TextInfo.ListSeparator);
    var count = type == typeof(Size) || type == typeof(SizeF) || type == typeof(Point) || type == typeof(PointF) ? 2 : 4;
    if (parts.Length != count)
      throw new FormatException($"'{text}' is not {count} numbers separated by '{culture.TextInfo.ListSeparator}'.");

    value = type == typeof(Size) ? new Size(Whole(0), Whole(1))
      : type == typeof(SizeF) ? new SizeF(Real(0), Real(1))
      : type == typeof(Point) ? new Point(Whole(0), Whole(1))
      : type == typeof(PointF) ? new PointF(Real(0), Real(1))
      : type == typeof(Rectangle) ? new Rectangle(Whole(0), Whole(1), Whole(2), Whole(3))
      : type == typeof(RectangleF) ? new RectangleF(Real(0), Real(1), Real(2), Real(3))
      : new Padding(Whole(0), Whole(1), Whole(2), Whole(3));
    return true;

    int Whole(int index) => int.Parse(parts[index], NumberStyles.Integer, culture);
    float Real(int index) => float.Parse(parts[index], NumberStyles.Float, culture);
  }

  /// <summary>A font from its family, its size in points and its styles; the family alone gets <see cref="_FontSize"/>.</summary>
  private static Font ParseFont(string text, CultureInfo culture) {
    var separator = culture.TextInfo.ListSeparator;
    var style = FontStyle.Regular;
    var at = text.IndexOf(_Style, StringComparison.OrdinalIgnoreCase);
    if (at >= 0) {
      if (!Enum.TryParse(text[(at + _Style.Length)..].Replace(separator, ","), ignoreCase: true, out style))
        throw new FormatException($"'{text[at..]}' names no font style.");

      text = text[..at].TrimEnd();
      if (text.EndsWith(separator, StringComparison.Ordinal))
        text = text[..^separator.Length];
    }

    var split = text.IndexOf(separator, StringComparison.Ordinal);
    if (split < 0)
      return new(text.Trim(), _FontSize, style);

    var size = text[(split + separator.Length)..].Trim();
    if (size.EndsWith("pt", StringComparison.OrdinalIgnoreCase))
      size = size[..^2];

    return new(text[..split].Trim(), FontSize(float.Parse(size, NumberStyles.Float, culture)), style);
  }

  private static float FontSize(float size)
    => size > 0 && float.IsFinite(size) ? size : throw new FormatException("A font size must be greater than zero.");
}
