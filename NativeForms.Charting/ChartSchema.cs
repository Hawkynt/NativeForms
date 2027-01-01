using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How a kind of value is written into the file of a chart, in the words of DataVisualization.</summary>
internal sealed record ChartKind<T>(Func<T, string> Write, Func<string, T> Read) where T : struct;

/// <summary>The kinds of values in the file of a chart.</summary>
internal static class ChartKinds {
  private static readonly CultureInfo _invariant = CultureInfo.InvariantCulture;

  public static readonly ChartKind<double> Number = new(static v => v.ToString("R", _invariant), static s => double.Parse(s, NumberStyles.Float, _invariant));
  public static readonly ChartKind<float> Single = new(static v => v.ToString("R", _invariant), static s => float.Parse(s, NumberStyles.Float, _invariant));
  public static readonly ChartKind<int> Whole = new(static v => v.ToString(_invariant), static s => int.Parse(s, NumberStyles.Integer, _invariant));
  public static readonly ChartKind<bool> Flag = new(static v => v ? "True" : "False", bool.Parse);
  public static readonly ChartKind<Color> Paint = new(WriteColor, ReadColor);
  public static readonly ChartKind<Font> Letters = new(WriteFont, ReadFont);

  public static readonly ChartKind<Size> Extent = new(
    static v => Culture.Format(_invariant, $"{v.Width}, {v.Height}"),
    static s => WholeNumbers(s, 2) is var n ? new(n[0], n[1]) : default);

  /// <summary>An enumeration by the names of its values.</summary>
  /// <param name="names">The values DataVisualization calls something else.</param>
  /// <param name="also">More names of DataVisualization that are read as a value, but not written for it.</param>
  public static ChartKind<T> Choice<T>((string Name, T Value)[]? names = null, (string Name, T Value)[]? also = null) where T : struct, Enum => new(
    v => {
      foreach (var (name, value) in names ?? [])
        if (EqualityComparer<T>.Default.Equals(value, v))
          return name;
      return v.ToString();
    },
    s => {
      foreach (var (name, value) in (IEnumerable<(string Name, T Value)>)[.. names ?? [], .. also ?? []])
        if (string.Equals(name, s, StringComparison.OrdinalIgnoreCase))
          return value;
      return Enum.Parse<T>(s, true);
    });

  /// <summary><paramref name="count"/> numbers, separated by commas.</summary>
  public static int[] WholeNumbers(string text, int count) {
    var numbers = Array.ConvertAll(text.Split(','), static part => int.Parse(part, NumberStyles.Integer, _invariant));
    return numbers.Length == count ? numbers : throw new FormatException($"'{text}' has not {count} numbers.");
  }

  /// <summary>A colour as the ColorConverter of .NET writes it: its name, or its parts.</summary>
  public static string WriteColor(Color color)
    => color.IsEmpty ? string.Empty
      : color.IsKnownColor ? color.Name
      : color.A == 255 ? Culture.Format(_invariant, $"{color.R}, {color.G}, {color.B}")
      : Culture.Format(_invariant, $"{color.A}, {color.R}, {color.G}, {color.B}");

  public static Color ReadColor(string text) {
    text = text.Trim();
    if (text.Length == 0)
      return Color.Empty;

    if (text.Contains(',', StringComparison.Ordinal)) {
      var parts = Array.ConvertAll(text.Split(','), static part => int.Parse(part, NumberStyles.Integer, _invariant));
      return parts.Length switch {
        3 => Color.FromArgb(parts[0], parts[1], parts[2]),
        4 => Color.FromArgb(parts[0], parts[1], parts[2], parts[3]),
        _ => throw new FormatException($"'{text}' is no colour."),
      };
    }

    if (text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, _invariant, out var hex))
      return Color.FromArgb(unchecked((int)(text.Length <= 7 ? hex | 0xFF000000 : hex)));
    if (int.TryParse(text, NumberStyles.Integer, _invariant, out var argb))
      return Color.FromArgb(argb);

    return Color.FromName(text) is { IsKnownColor: true } known ? known : throw new FormatException($"'{text}' is no colour.");
  }

  public static string WriteColors(Color[]? colors) => colors is null ? string.Empty : string.Join("; ", colors.Select(WriteColor));

  public static Color[]? ReadColors(string? text) => string.IsNullOrWhiteSpace(text) ? null : Array.ConvertAll(text.Split(';'), ReadColor);

  /// <summary>A font as the FontConverter of .NET writes it: <c>Arial, 8.25pt, style=Bold, Italic</c>.</summary>
  private static string WriteFont(Font font)
    => Culture.Format(_invariant, $"{font.Family}, {font.SizeInPoints:R}pt") + (font.Style == FontStyle.Regular ? string.Empty : ", style=" + font.Style);

  private static Font ReadFont(string text) {
    var parts = Array.ConvertAll(text.Split(','), static part => part.Trim());
    var size = 8.25f;
    var style = FontStyle.Regular;
    for (var i = 1; i < parts.Length; ++i) {
      var part = parts[i].StartsWith("style=", StringComparison.OrdinalIgnoreCase) ? parts[i][6..].Trim() : parts[i];
      if (Enum.TryParse<FontStyle>(part, true, out var flag) && !char.IsAsciiDigit(part[0]))
        style |= flag;
      else if (part.Length > 0 && char.IsAsciiDigit(part[0]))
        size = ReadSize(part);
      // GdiCharSet and GdiVerticalFont say nothing here
    }

    return new(parts[0].Length == 0 ? throw new FormatException($"'{text}' is no font.") : parts[0], size, style);
  }

  private static float ReadSize(string text) {
    var digits = text.AsSpan().TrimEnd("abcdefghijklmnopqrstuvwxyz ");
    var size = float.Parse(digits, NumberStyles.Float, _invariant);
    return text[digits.Length..].Trim() switch {
      "px" or "world" => size * 72 / 96,
      "in" => size * 72,
      "mm" => size * 72 / 25.4f,
      "doc" => size * 72 / 300,
      _ => size,
    };
  }

  /// <summary>Texts in one, separated by commas; a comma or backslash in one is escaped by a backslash.</summary>
  public static string? WriteTexts(IEnumerable<string>? texts)
    => texts is null ? null : string.Join(",", texts.Select(static t => t.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal)));

  public static string[] ReadTexts(string? text) {
    if (string.IsNullOrEmpty(text))
      return [];

    var texts = new List<string>();
    var part = new System.Text.StringBuilder();
    for (var i = 0; i < text.Length; ++i)
      if (text[i] == '\\' && i + 1 < text.Length)
        part.Append(text[++i]);
      else if (text[i] == ',') {
        texts.Add(part.ToString());
        part.Clear();
      } else
        part.Append(text[i]);
    texts.Add(part.ToString());
    return [.. texts];
  }

  public static string WriteNumbers(IEnumerable<double> numbers) => string.Join(",", numbers.Select(Number.Write));

  public static double[] ReadNumbers(string? text) => string.IsNullOrWhiteSpace(text) ? [] : Array.ConvertAll(text.Split(','), static n => Number.Read(n));
}

/// <summary>A setting of a chart element as its file has it. <see langword="null"/> stands for one that is not set.</summary>
/// <param name="Name">Its name, that of DataVisualization where it has the setting.</param>
/// <param name="Get">Reads it from an element.</param>
/// <param name="Set">Sets it on an element.</param>
/// <param name="IsNumber">Whether <c>Auto</c> and <c>NotSet</c> mean its default.</param>
internal sealed record ChartField(string Name, Func<object, string?> Get, Action<object, string?> Set, bool IsNumber = false);

/// <summary>Something an element has: another element, or a list of them.</summary>
internal abstract class ChartPart(string name) {
  public string Name { get; } = name;
}

/// <summary>An element that belongs to another, such as the grid of an axis.</summary>
/// <param name="name">Its name.</param>
/// <param name="schema">What it consists of.</param>
/// <param name="find">The element, or <see langword="null"/> while it was never used.</param>
/// <param name="get">The element, made if necessary.</param>
/// <param name="standard">One with its defaults, given its owner and one of the owner's kind with the owner's defaults.</param>
internal sealed class ChartInnerPart(string name, ChartSchema schema, Func<object, object?> find, Func<object, object> get, Func<object, object, object>? standard = null) : ChartPart(name) {
  public ChartSchema Schema => schema;
  public object? Find(object owner) => find(owner);
  public object Get(object owner) => get(owner);
  public object Standard(object owner, object standardOwner) => standard?.Invoke(owner, standardOwner) ?? get(standardOwner);
}

/// <summary>A list of elements an element has.</summary>
internal abstract class ChartListPart(string name, Func<ChartSchema[]> kinds) : ChartPart(name) {
  /// <summary>What the elements can be; the first is taken for a name that is none of them.</summary>
  public ChartSchema[] Kinds => field ??= kinds();

  public ChartSchema KindOf(string elementName) => Array.Find(this.Kinds, k => string.Equals(k.Name, elementName, StringComparison.OrdinalIgnoreCase)) ?? this.Kinds[0];

  /// <summary>The kind of an element: its own type's, or that of the nearest type it derives from.</summary>
  public ChartSchema KindOf(object item) {
    for (var type = item.GetType(); type is not null; type = type.BaseType)
      foreach (var kind in this.Kinds)
        if (kind.Type == type)
          return kind;
    return this.Kinds[0];
  }

  public abstract IReadOnlyList<object> Items(object owner);
  public abstract void Clear(object owner);
  public abstract void Insert(object owner, int index, object item);

  /// <summary>Takes the element of a name out of the list, to be set and put back.</summary>
  public abstract object? Take(object owner, string name);
}

/// <inheritdoc cref="ChartListPart"/>
internal sealed class ChartListPart<TOwner, T>(string name, Func<ChartSchema[]> kinds, Func<TOwner, ChartElementCollection<T>?> find, Func<TOwner, ChartElementCollection<T>> get, Func<TOwner, T?>? implied = null, Action<TOwner>? forget = null)
  : ChartListPart(name, kinds) where TOwner : class where T : ChartElement {
  public override IReadOnlyList<object> Items(object owner)
    => find((TOwner)owner) is { Count: > 0 } list ? list.Items : implied?.Invoke((TOwner)owner) is { } one ? [one] : [];

  public override void Clear(object owner) {
    find((TOwner)owner)?.Clear();
    forget?.Invoke((TOwner)owner);
  }

  public override void Insert(object owner, int index, object item) => get((TOwner)owner).Insert(index, (T)item);

  public override object? Take(object owner, string name) {
    if (find((TOwner)owner) is not { } list || !typeof(ChartNamedElement).IsAssignableFrom(typeof(T)))
      return null;

    foreach (var item in list.Items)
      if (((ChartNamedElement)(object)item).Name == name) {
        list.Remove(item);
        return item;
      }

    return null;
  }
}

/// <summary>What a kind of chart element consists of, for its file. Written out rather than reflected, so trimming keeps what it needs.</summary>
internal abstract class ChartSchema(string name, Type type) {
  /// <summary>The name of the kind in DataVisualization: that of its XML elements, and what the content of a <see cref="ChartSerializer"/> goes by.</summary>
  public string Name { get; } = name;

  public Type Type { get; } = type;

  public List<ChartField> Fields { get; } = [];
  public List<ChartPart> Parts { get; } = [];

  /// <summary>The names that a file may have and the charts do nothing with.</summary>
  public HashSet<string> Unused { get; } = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>The index of the first field that is only there when <see cref="HasLook"/>.</summary>
  public int LookFrom { get; private protected set; } = int.MaxValue;

  /// <summary>Whether an element has any of the fields from <see cref="LookFrom"/> on.</summary>
  public Func<object, bool> HasLook { get; private protected set; } = static _ => true;

  /// <summary>A new element with the defaults of the file.</summary>
  public abstract object Create();

  public ChartField? Field(string name) => this.Fields.Find(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
  public ChartPart? Part(string name) => this.Parts.Find(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <inheritdoc cref="ChartSchema"/>
internal sealed class ChartSchema<T>(string name, Func<T> create) : ChartSchema(name, typeof(T)) where T : class {
  public override object Create() => create();

  public ChartSchema<T> Text(string name, Func<T, string?> get, Action<T, string?> set) {
    this.Fields.Add(new(name, o => get((T)o), (o, v) => set((T)o, v)));
    return this;
  }

  /// <summary>The name of another element, where DataVisualization writes <c>NotSet</c> for none.</summary>
  public ChartSchema<T> Reference(string name, Func<T, string?> get, Action<T, string> set)
    => this.Text(name, get, (o, v) => set(o, v is null or "NotSet" ? string.Empty : v));

  /// <summary>A setting that always has a value.</summary>
  public ChartSchema<T> Value<V>(string name, ChartKind<V> kind, Func<T, V> get, Action<T, V> set) where V : struct {
    this.Fields.Add(new(name, o => kind.Write(get((T)o)), (o, v) => set((T)o, v is null ? default : kind.Read(v)), typeof(V) == typeof(double) || typeof(V) == typeof(int) || typeof(V) == typeof(float)));
    return this;
  }

  /// <summary>A setting that can be left to something else.</summary>
  public ChartSchema<T> Maybe<V>(string name, ChartKind<V> kind, Func<T, V?> get, Action<T, V?> set) where V : struct {
    this.Fields.Add(new(name, o => get((T)o) is { } v ? kind.Write(v) : null, (o, v) => set((T)o, v is null ? null : kind.Read(v))));
    return this;
  }

  public ChartSchema<T> Inner(string name, ChartSchema schema, Func<T, object?> find, Func<T, object> get, Func<T, T, object>? standard = null) {
    this.Parts.Add(new ChartInnerPart(name, schema, o => find((T)o), o => get((T)o), standard is null ? null : (o, s) => standard((T)o, (T)s)));
    return this;
  }

  public ChartSchema<T> List<TItem>(string name, Func<ChartSchema[]> kinds, Func<T, ChartElementCollection<TItem>?> find, Func<T, ChartElementCollection<TItem>> get, Func<T, TItem?>? implied = null, Action<T>? forget = null) where TItem : ChartElement {
    this.Parts.Add(new ChartListPart<T, TItem>(name, kinds, find, get, implied, forget));
    return this;
  }

  public ChartSchema<T> Without(params string[] names) {
    this.Unused.UnionWith(names);
    return this;
  }

  /// <summary>The fields that follow are only looked at while <paramref name="has"/>.</summary>
  public ChartSchema<T> Look(Func<T, bool> has) {
    this.LookFrom = this.Fields.Count;
    this.HasLook = o => has((T)o);
    return this;
  }

  public ChartSchema<T> With(Func<ChartSchema<T>, ChartSchema<T>> more) => more(this);

  /// <summary>
  /// The line around a surface. In DataVisualization it shows once it has a dash style, one pixel wide unless said;
  /// here once it has a width.
  /// </summary>
  public ChartSchema<T> Frame(string width, string dash, Func<T, int> getWidth, Action<T, int> setWidth, Func<T, ChartLineStyle> getDash, Action<T, ChartLineStyle> setDash)
    => this.Text(dash, o => getWidth(o) > 0 || getDash(o) != default ? ChartSchemas.Dash.Write(getDash(o)) : null, (o, v) => {
      var draws = v is not null && !v.Equals("NotSet", StringComparison.OrdinalIgnoreCase);
      setDash(o, draws ? ChartSchemas.Dash.Read(v!) : default);
      if (!draws)
        setWidth(o, 0);
      else if (getWidth(o) == 0)
        setWidth(o, 1);
    }).Text(width, o => getWidth(o) > 0 || getDash(o) != default ? ChartKinds.Whole.Write(getWidth(o)) : null, (o, v) => {
      if (getWidth(o) > 0) // without a dash style there is no line, whatever its width
        setWidth(o, v is null ? 0 : ChartKinds.Whole.Read(v));
    });

  /// <summary>
  /// The line around a surface. In DataVisualization it shows once it has a colour, one pixel wide unless said; here
  /// once it has a width.
  /// </summary>
  public ChartSchema<T> ColoredFrame(Func<T, Color> getColor, Action<T, Color> setColor, Func<T, int> getWidth, Action<T, int> setWidth, Func<T, ChartLineStyle> getDash, Action<T, ChartLineStyle> setDash)
    => this.Value("BorderColor", ChartKinds.Paint, getColor, (o, v) => {
      setColor(o, v);
      if (!v.IsEmpty && getWidth(o) == 0)
        setWidth(o, 1);
    }).Text("BorderWidth", o => getWidth(o) > 0 || !getColor(o).IsEmpty ? ChartKinds.Whole.Write(getWidth(o)) : null, (o, v) => setWidth(o, v is null ? 0 : ChartKinds.Whole.Read(v)))
      .Text("BorderDashStyle", o => ChartSchemas.Dash.Write(getDash(o)), (o, v) => {
        setDash(o, v is null ? default : ChartSchemas.Dash.Read(v));
        if ("NotSet".Equals(v, StringComparison.OrdinalIgnoreCase))
          setWidth(o, 0);
      });
}
