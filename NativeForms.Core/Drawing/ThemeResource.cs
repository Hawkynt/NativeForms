using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>The theme a <see cref="ThemeResource"/> starts from; it only states its differences.</summary>
public enum ThemeBase {
  /// <summary>The desktop's own theme, as the backend reports it when the resource is applied.</summary>
  System,

  /// <summary><see cref="DefaultTheme"/>, the toolkit's light theme.</summary>
  Light,

  /// <summary><see cref="DarkTheme"/>, the toolkit's dark theme.</summary>
  Dark,

  /// <summary><see cref="HighContrastTheme"/>.</summary>
  HighContrast,
}

/// <summary>
/// A theme as data: the <c>*.nftheme</c> resource format, a small versioned JSON document that names a
/// <see cref="BasedOn"/> theme and overrides only what differs — any <see cref="ITheme"/> colour, the
/// default font and the metrics. <see cref="Load(Stream, ITheme?)"/> turns one into an
/// <see cref="ITheme"/> to assign to <see cref="Application.Theme"/>; <see cref="Save(Stream)"/> writes
/// it back; <see cref="Application.FollowSystemTheme(ThemeResource, ThemeResource)"/> switches between a
/// light and a dark resource as the desktop does.
/// </summary>
/// <remarks>
/// <para>The format, version 1:</para>
/// <code>
/// {
///   "format": "nftheme",
///   "version": 1,
///   "name": "Harbour",
///   "basedOn": "dark",                       // system | light | dark | highContrast
///   "colors": { "accent": "#0A84FF", "selectionBackground": "#0A84FF" },
///   "fonts": { "default": { "family": "Segoe UI", "size": 9.5, "style": "regular" } },
///   "metrics": { "rowHeight": 24, "scrollBarSize": 14, "buttonCornerRadius": 4, "checkBoxSize": 14, "doubleClickTime": 500 }
/// }
/// </code>
/// <para>
/// Colour keys are the <see cref="ITheme"/> property names in camel case; values are <c>#RRGGBB</c>
/// (or <c>#RRGGBBAA</c> with a fully opaque alpha). Every <see cref="ITheme"/> colour is a solid fill the
/// controls paint over each other, so a translucent one is refused rather than painted wrong. Comments
/// and trailing commas are accepted. Unknown keys are refused, so a typo cannot silently fall back.
/// The reader is a hand-written <see cref="Utf8JsonReader"/> loop: no reflection and no serializer,
/// so it is trim- and NativeAOT-safe.
/// </para>
/// </remarks>
public sealed partial class ThemeResource {
  /// <summary>The format version this toolkit writes and the newest it reads.</summary>
  public const int CurrentVersion = 1;

  /// <summary>The value of the document's <c>format</c> key.</summary>
  public const string FormatName = "nftheme";

  /// <summary>The file extension theme resources use.</summary>
  public const string FileExtension = ".nftheme";

  // The colour entries in ITheme order: camel-case key, getter. Index i also indexes _colors.
  private static readonly (string Key, Func<ITheme, Color> Get)[] _colorEntries = [
    ("windowBackground", static t => t.WindowBackground),
    ("controlBackground", static t => t.ControlBackground),
    ("controlText", static t => t.ControlText),
    ("disabledText", static t => t.DisabledText),
    ("fieldBackground", static t => t.FieldBackground),
    ("accent", static t => t.Accent),
    ("selectionBackground", static t => t.SelectionBackground),
    ("selectionText", static t => t.SelectionText),
    ("border", static t => t.Border),
    ("gridLine", static t => t.GridLine),
    ("headerBackground", static t => t.HeaderBackground),
    ("headerText", static t => t.HeaderText),
  ];

  private static readonly string[] _metricKeys = ["rowHeight", "scrollBarSize", "buttonCornerRadius", "checkBoxSize", "doubleClickTime"];

  private readonly Color?[] _colors = new Color?[_colorEntries.Length];
  private readonly int?[] _metrics = new int?[_metricKeys.Length];

  /// <summary>A display name, or <see langword="null"/>.</summary>
  public string? Name { get; set; }

  /// <summary>The theme the resource starts from. Defaults to <see cref="ThemeBase.System"/>.</summary>
  public ThemeBase BasedOn { get; set; }

  /// <summary>The overridden default font, or <see langword="null"/> for the base's.</summary>
  public Font? DefaultFont { get; set; }

  /// <summary>Override of <see cref="ITheme.WindowBackground"/>; <see langword="null"/> keeps the base's.</summary>
  public Color? WindowBackground { get => _colors[0]; set => _colors[0] = Opaque(value, 0); }

  /// <summary>Override of <see cref="ITheme.ControlBackground"/>.</summary>
  public Color? ControlBackground { get => _colors[1]; set => _colors[1] = Opaque(value, 1); }

  /// <summary>Override of <see cref="ITheme.ControlText"/>.</summary>
  public Color? ControlText { get => _colors[2]; set => _colors[2] = Opaque(value, 2); }

  /// <summary>Override of <see cref="ITheme.DisabledText"/>.</summary>
  public Color? DisabledText { get => _colors[3]; set => _colors[3] = Opaque(value, 3); }

  /// <summary>Override of <see cref="ITheme.FieldBackground"/>.</summary>
  public Color? FieldBackground { get => _colors[4]; set => _colors[4] = Opaque(value, 4); }

  /// <summary>Override of <see cref="ITheme.Accent"/>.</summary>
  public Color? Accent { get => _colors[5]; set => _colors[5] = Opaque(value, 5); }

  /// <summary>Override of <see cref="ITheme.SelectionBackground"/>.</summary>
  public Color? SelectionBackground { get => _colors[6]; set => _colors[6] = Opaque(value, 6); }

  /// <summary>Override of <see cref="ITheme.SelectionText"/>.</summary>
  public Color? SelectionText { get => _colors[7]; set => _colors[7] = Opaque(value, 7); }

  /// <summary>Override of <see cref="ITheme.Border"/>.</summary>
  public Color? Border { get => _colors[8]; set => _colors[8] = Opaque(value, 8); }

  /// <summary>Override of <see cref="ITheme.GridLine"/>.</summary>
  public Color? GridLine { get => _colors[9]; set => _colors[9] = Opaque(value, 9); }

  /// <summary>Override of <see cref="ITheme.HeaderBackground"/>.</summary>
  public Color? HeaderBackground { get => _colors[10]; set => _colors[10] = Opaque(value, 10); }

  /// <summary>Override of <see cref="ITheme.HeaderText"/>.</summary>
  public Color? HeaderText { get => _colors[11]; set => _colors[11] = Opaque(value, 11); }

  /// <summary>Override of <see cref="ITheme.RowHeight"/>, in logical pixels.</summary>
  public int? RowHeight { get => _metrics[0]; set => _metrics[0] = Positive(value, 0); }

  /// <summary>Override of <see cref="ITheme.ScrollBarSize"/>, in logical pixels.</summary>
  public int? ScrollBarSize { get => _metrics[1]; set => _metrics[1] = Positive(value, 1); }

  /// <summary>Override of <see cref="ITheme.ButtonCornerRadius"/>, in logical pixels; 0 is square.</summary>
  public int? ButtonCornerRadius { get => _metrics[2]; set => _metrics[2] = NonNegative(value, 2); }

  /// <summary>Override of <see cref="ITheme.CheckBoxSize"/>, in pixels.</summary>
  public int? CheckBoxSize { get => _metrics[3]; set => _metrics[3] = Positive(value, 3); }

  /// <summary>Override of <see cref="ITheme.DoubleClickTime"/>, in milliseconds.</summary>
  public int? DoubleClickTime { get => _metrics[4]; set => _metrics[4] = Positive(value, 4); }

  private static Color? Opaque(Color? value, int entry) {
    if (value is { A: not 255 } color)
      throw new ArgumentException($"The theme colour '{_colorEntries[entry].Key}' must be opaque, got alpha {color.A}.", nameof(value));

    return value;
  }

  private static int? Positive(int? value, int entry) {
    if (value is <= 0)
      throw new ArgumentOutOfRangeException(nameof(value), value, $"The theme metric '{_metricKeys[entry]}' must be positive.");

    return value;
  }

  private static int? NonNegative(int? value, int entry) {
    if (value is < 0)
      throw new ArgumentOutOfRangeException(nameof(value), value, $"The theme metric '{_metricKeys[entry]}' must not be negative.");

    return value;
  }

  // ---- Building a theme -------------------------------------------------------------------------------

  /// <summary>
  /// The base theme for <paramref name="basedOn"/>: <paramref name="system"/> (or the running backend's
  /// theme, or <see cref="DefaultTheme"/> without one) for <see cref="ThemeBase.System"/>, else the
  /// built-in light, dark or high-contrast theme.
  /// </summary>
  public static ITheme BaseTheme(ThemeBase basedOn, ITheme? system = null) => basedOn switch {
    ThemeBase.Light => DefaultTheme.Instance,
    ThemeBase.Dark => DarkTheme.Instance,
    ThemeBase.HighContrast => HighContrastTheme.Instance,
    _ => system ?? Application.Current?.Theme ?? DefaultTheme.Instance,
  };

  /// <summary>Builds the theme this resource describes over its base; entries it does not state are the
  /// base's. <paramref name="system"/> is the desktop theme a <see cref="ThemeBase.System"/> resource
  /// starts from.</summary>
  public ITheme CreateTheme(ITheme? system = null) {
    var basis = BaseTheme(this.BasedOn, system);
    var colors = new Color[_colorEntries.Length];
    for (var i = 0; i < colors.Length; ++i)
      colors[i] = _colors[i] ?? _colorEntries[i].Get(basis);

    return new ResourceTheme(
        colors,
        this.DefaultFont ?? basis.DefaultFont,
        basis.IsHighContrast,
        _metrics[0] ?? basis.RowHeight,
        _metrics[1] ?? basis.ScrollBarSize,
        _metrics[2] ?? basis.ButtonCornerRadius,
        _metrics[3] ?? basis.CheckBoxSize,
        _metrics[4] ?? basis.DoubleClickTime);
  }

  /// <summary>Reads a theme resource and builds its theme in one step.</summary>
  /// <exception cref="FormatException">The document is not a valid theme resource.</exception>
  public static ITheme Load(Stream stream, ITheme? system = null) => Read(stream).CreateTheme(system);

  /// <summary>
  /// Describes <paramref name="theme"/> as a resource over <paramref name="basedOn"/>: only the entries
  /// that differ from the base are stated. Translucent colours are made opaque.
  /// </summary>
  public static ThemeResource FromTheme(ITheme theme, ThemeBase basedOn = ThemeBase.Light, ITheme? system = null) {
    ArgumentNullException.ThrowIfNull(theme);
    var basis = BaseTheme(basedOn, system);
    var resource = new ThemeResource { BasedOn = basedOn };
    for (var i = 0; i < _colorEntries.Length; ++i) {
      var color = _colorEntries[i].Get(theme);
      if (color.ToArgb() != _colorEntries[i].Get(basis).ToArgb())
        resource._colors[i] = Color.FromArgb(255, color);
    }

    if (theme.DefaultFont != basis.DefaultFont)
      resource.DefaultFont = theme.DefaultFont;

    ReadOnlySpan<int> mine = [theme.RowHeight, theme.ScrollBarSize, theme.ButtonCornerRadius, theme.CheckBoxSize, theme.DoubleClickTime];
    ReadOnlySpan<int> theirs = [basis.RowHeight, basis.ScrollBarSize, basis.ButtonCornerRadius, basis.CheckBoxSize, basis.DoubleClickTime];
    for (var i = 0; i < mine.Length; ++i)
      if (mine[i] != theirs[i])
        resource._metrics[i] = mine[i];

    return resource;
  }

  // ---- Reading ---------------------------------------------------------------------------------------

  /// <summary>Reads a theme resource document.</summary>
  /// <exception cref="FormatException">The document is not valid JSON, not a theme resource, from a newer
  /// version, names an unknown key or carries a translucent colour or an invalid metric.</exception>
  public static ThemeResource Read(Stream stream) {
    ArgumentNullException.ThrowIfNull(stream);
    using var buffer = new MemoryStream();
    stream.CopyTo(buffer);
    return Parse(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
  }

  /// <summary>Reads a theme resource from its JSON text.</summary>
  /// <exception cref="FormatException">See <see cref="Read(Stream)"/>.</exception>
  public static ThemeResource Parse(string json) {
    ArgumentNullException.ThrowIfNull(json);
    return Parse(Encoding.UTF8.GetBytes(json));
  }

  private static ThemeResource Parse(ReadOnlySpan<byte> utf8) {
    var reader = new Utf8JsonReader(utf8, new JsonReaderOptions {
      CommentHandling = JsonCommentHandling.Skip,
      AllowTrailingCommas = true,
    });
    try {
      return ParseDocument(ref reader);
    } catch (JsonException e) {
      throw new FormatException($"Not a valid theme resource: {e.Message}", e);
    } catch (ArgumentException e) {
      throw new FormatException(e.Message, e);
    }
  }

  private static ThemeResource ParseDocument(ref Utf8JsonReader reader) {
    Next(ref reader, JsonTokenType.StartObject, "the document");
    var resource = new ThemeResource();
    int? version = null;
    while (NextProperty(ref reader) is { } key)
      switch (key) {
        case "format":
          var format = ReadString(ref reader, key);
          if (format != FormatName)
            throw new FormatException($"Not a theme resource: format is '{format}', expected '{FormatName}'.");
          break;
        case "version":
          version = ReadInt(ref reader, key);
          if (version > CurrentVersion)
            throw new FormatException($"The theme resource is version {version}; this toolkit reads up to version {CurrentVersion}.");
          if (version < 1)
            throw new FormatException($"Invalid theme resource version {version}.");
          break;
        case "name":
          resource.Name = ReadString(ref reader, key);
          break;
        case "basedOn":
          resource.BasedOn = ReadString(ref reader, key) switch {
            "system" => ThemeBase.System,
            "light" => ThemeBase.Light,
            "dark" => ThemeBase.Dark,
            "highContrast" => ThemeBase.HighContrast,
            var other => throw new FormatException($"Unknown basedOn '{other}'; expected system, light, dark or highContrast."),
          };
          break;
        case "colors":
          ParseColors(ref reader, resource);
          break;
        case "fonts":
          ParseFonts(ref reader, resource);
          break;
        case "metrics":
          ParseMetrics(ref reader, resource);
          break;
        default:
          throw new FormatException($"Unknown theme resource key '{key}'.");
      }

    if (version is null)
      throw new FormatException("The theme resource has no version.");

    return resource;
  }

  private static void ParseColors(ref Utf8JsonReader reader, ThemeResource resource) {
    Next(ref reader, JsonTokenType.StartObject, "colors");
    while (NextProperty(ref reader) is { } key) {
      var entry = Array.FindIndex(_colorEntries, e => e.Key == key);
      if (entry < 0)
        throw new FormatException($"Unknown theme colour '{key}'.");

      var text = ReadString(ref reader, key);
      if (!ColorMath.TryParseHex(text, out var color) || text.TrimStart('#').Length is not (6 or 8))
        throw new FormatException($"The theme colour '{key}' is '{text}'; expected #RRGGBB.");
      if (color.A != 255)
        throw new FormatException($"The theme colour '{key}' must be opaque, got alpha {color.A}.");

      resource._colors[entry] = color;
    }
  }

  private static void ParseFonts(ref Utf8JsonReader reader, ThemeResource resource) {
    Next(ref reader, JsonTokenType.StartObject, "fonts");
    while (NextProperty(ref reader) is { } key) {
      if (key != "default")
        throw new FormatException($"Unknown theme font '{key}'.");

      Next(ref reader, JsonTokenType.StartObject, key);
      string? family = null;
      float? size = null;
      var style = FontStyle.Regular;
      while (NextProperty(ref reader) is { } field)
        switch (field) {
          case "family":
            family = ReadString(ref reader, field);
            break;
          case "size":
            Next(ref reader, JsonTokenType.Number, field);
            size = reader.GetSingle();
            if (!(size > 0))
              throw new FormatException($"The font size must be positive, got {size}.");
            break;
          case "style":
            style = ParseStyle(ReadString(ref reader, field));
            break;
          default:
            throw new FormatException($"Unknown font key '{field}'.");
        }

      if (family is null || size is null)
        throw new FormatException("A theme font needs a family and a size.");

      resource.DefaultFont = new Font(family, size.Value, style);
    }
  }

  private static FontStyle ParseStyle(string text) {
    var style = FontStyle.Regular;
    foreach (var part in text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries))
      style |= part switch {
        "regular" => FontStyle.Regular,
        "bold" => FontStyle.Bold,
        "italic" => FontStyle.Italic,
        "underline" => FontStyle.Underline,
        "strikeout" => FontStyle.Strikeout,
        _ => throw new FormatException($"Unknown font style '{part}'."),
      };

    return style;
  }

  private static void ParseMetrics(ref Utf8JsonReader reader, ThemeResource resource) {
    Next(ref reader, JsonTokenType.StartObject, "metrics");
    while (NextProperty(ref reader) is { } key) {
      var entry = Array.IndexOf(_metricKeys, key);
      if (entry < 0)
        throw new FormatException($"Unknown theme metric '{key}'.");

      var value = ReadInt(ref reader, key);
      try {
        switch (entry) {
          case 0: resource.RowHeight = value; break;
          case 1: resource.ScrollBarSize = value; break;
          case 2: resource.ButtonCornerRadius = value; break;
          case 3: resource.CheckBoxSize = value; break;
          default: resource.DoubleClickTime = value; break;
        }
      } catch (ArgumentOutOfRangeException e) {
        throw new FormatException(e.Message, e);
      }
    }
  }

  private static void Next(ref Utf8JsonReader reader, JsonTokenType expected, string what) {
    if (!reader.Read() || reader.TokenType != expected)
      throw new FormatException($"Expected {Describe(expected)} for {what}, got {reader.TokenType}.");
  }

  // The next property name of the current object, or null at its end.
  private static string? NextProperty(ref Utf8JsonReader reader) {
    if (!reader.Read())
      throw new FormatException("The theme resource ends early.");
    if (reader.TokenType == JsonTokenType.EndObject)
      return null;
    if (reader.TokenType != JsonTokenType.PropertyName)
      throw new FormatException($"Expected a key, got {reader.TokenType}.");

    return reader.GetString();
  }

  private static string ReadString(ref Utf8JsonReader reader, string key) {
    Next(ref reader, JsonTokenType.String, key);
    return reader.GetString() ?? string.Empty;
  }

  private static int ReadInt(ref Utf8JsonReader reader, string key) {
    Next(ref reader, JsonTokenType.Number, key);
    return reader.TryGetInt32(out var value) ? value : throw new FormatException($"'{key}' must be a whole number.");
  }

  private static string Describe(JsonTokenType type) => type switch {
    JsonTokenType.StartObject => "an object",
    JsonTokenType.String => "a string",
    JsonTokenType.Number => "a number",
    _ => type.ToString(),
  };

  // ---- Writing ---------------------------------------------------------------------------------------

  /// <summary>Writes the resource as an indented <c>*.nftheme</c> document; only stated entries are written.</summary>
  public void Save(Stream stream) {
    ArgumentNullException.ThrowIfNull(stream);
    using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
    writer.WriteStartObject();
    writer.WriteString("format", FormatName);
    writer.WriteNumber("version", CurrentVersion);
    if (this.Name is { } name)
      writer.WriteString("name", name);

    writer.WriteString("basedOn", this.BasedOn switch {
      ThemeBase.Light => "light",
      ThemeBase.Dark => "dark",
      ThemeBase.HighContrast => "highContrast",
      _ => "system",
    });

    if (Array.Exists(_colors, c => c.HasValue)) {
      writer.WriteStartObject("colors");
      for (var i = 0; i < _colors.Length; ++i)
        if (_colors[i] is { } color)
          writer.WriteString(_colorEntries[i].Key, ColorMath.ToHex(color, withAlpha: false));

      writer.WriteEndObject();
    }

    if (this.DefaultFont is { } font) {
      writer.WriteStartObject("fonts");
      writer.WriteStartObject("default");
      writer.WriteString("family", font.Family);
      writer.WriteNumber("size", font.SizeInPoints);
      writer.WriteString("style", StyleText(font.Style));
      writer.WriteEndObject();
      writer.WriteEndObject();
    }

    if (Array.Exists(_metrics, m => m.HasValue)) {
      writer.WriteStartObject("metrics");
      for (var i = 0; i < _metrics.Length; ++i)
        if (_metrics[i] is { } metric)
          writer.WriteNumber(_metricKeys[i], metric);

      writer.WriteEndObject();
    }

    writer.WriteEndObject();
  }

  /// <summary>The resource as <c>*.nftheme</c> JSON text.</summary>
  public string ToJson() {
    using var buffer = new MemoryStream();
    this.Save(buffer);
    return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
  }

  private static string StyleText(FontStyle style) {
    if (style == FontStyle.Regular)
      return "regular";

    var parts = new List<string>(4);
    if (style.HasFlag(FontStyle.Bold))
      parts.Add("bold");
    if (style.HasFlag(FontStyle.Italic))
      parts.Add("italic");
    if (style.HasFlag(FontStyle.Underline))
      parts.Add("underline");
    if (style.HasFlag(FontStyle.Strikeout))
      parts.Add("strikeout");

    return string.Join(' ', parts);
  }

  // The built theme: an immutable snapshot, as every ITheme is.
  private sealed partial class ResourceTheme(Color[] colors, Font font, bool highContrast, int rowHeight, int scrollBarSize, int buttonCornerRadius, int checkBoxSize, int doubleClickTime) : ITheme {
    public Color WindowBackground => colors[0];
    public Color ControlBackground => colors[1];
    public Color ControlText => colors[2];
    public Color DisabledText => colors[3];
    public Color FieldBackground => colors[4];
    public Color Accent => colors[5];
    public Color SelectionBackground => colors[6];
    public Color SelectionText => colors[7];
    public Color Border => colors[8];
    public Color GridLine => colors[9];
    public Color HeaderBackground => colors[10];
    public Color HeaderText => colors[11];
    public bool IsHighContrast => highContrast;
    public Font DefaultFont => font;
    public int RowHeight => rowHeight;
    public int ScrollBarSize => scrollBarSize;
    public int DoubleClickTime => doubleClickTime;
    public int ButtonCornerRadius => buttonCornerRadius;
    public int CheckBoxSize => checkBoxSize;

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "ThemeResource theme ({0})", font);
  }
}
