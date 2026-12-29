using System.Collections.Frozen;

namespace Hawkynt.NativeForms.Design;

/// <summary>A type of a framework, as the tables in <c>Types</c> have it.</summary>
/// <param name="Name">Its name without the namespace.</param>
internal sealed class XamlTypeInfo(string Name) {
  private readonly Dictionary<string, string> _properties = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> _attached = new(StringComparer.Ordinal);
  private readonly HashSet<string> _events = new(StringComparer.Ordinal);
  private string? _content;
  private string? _item;
  private string? _wrapper;
  private bool _space;

  internal string Name { get; } = Name;
  internal XamlTypeInfo? Base { get; set; }

  /// <summary>The type and its base types, the nearest first.</summary>
  internal IEnumerable<XamlTypeInfo> Bases {
    get {
      for (var type = this; type is not null; type = type.Base)
        yield return type;
    }
  }

  /// <summary>The property that content without a property element goes to.</summary>
  internal string? Content => this.Nearest(t => t._content);

  /// <summary>The type of the items of a collection; <see langword="null"/> for another type.</summary>
  internal string? Item => this.Nearest(t => t._item);

  /// <summary>The type a collection makes of a text among its items.</summary>
  internal string? Wrapper => this.Nearest(t => t._wrapper);

  /// <summary>Whether whitespace between two elements counts in this collection.</summary>
  internal bool KeepsSpace => this.Bases.Any(t => t._space);

  /// <summary>Whether whitespace beside this element does not count.</summary>
  internal bool Trims { get; private set; }

  /// <summary>The names a markup extension gives its arguments, in order.</summary>
  internal string[] Arguments { get; private set; } = [];

  /// <summary>The values of an enumeration by name; <see langword="null"/> for another type.</summary>
  internal IReadOnlyList<(string Name, long Value)>? Values { get; private set; }

  internal bool IsFlags { get; private set; }

  /// <summary>The type of a property, inherited ones included.</summary>
  internal string? Property(string name) => this.Nearest(t => t._properties.GetValueOrDefault(name));

  /// <summary>The type of a property this type attaches to others.</summary>
  internal string? Attached(string name) => this.Nearest(t => t._attached.GetValueOrDefault(name));

  internal bool HasEvent(string name) => this.Bases.Any(t => t._events.Contains(name));

  private T? Nearest<T>(Func<XamlTypeInfo, T?> part) where T : class => this.Bases.Select(part).FirstOrDefault(p => p is not null);

  /// <summary>Reads a line of a table; <paramref name="parent"/> is the name of the base type.</summary>
  /// <remarks>
  /// <c>Name:Base;part;part</c>, where a part is <c>=Content</c>, <c>*Item</c>, <c>~Wrapper</c>, <c>!space</c>, <c>!trim</c>,
  /// <c>^Argument,Argument</c>, <c>+Event</c>, <c>@Attached Type</c> or <c>Property Type</c>; or <c>enum Name;Value;Value=4</c>,
  /// <c>flags</c> instead of <c>enum</c> for a combinable one.
  /// </remarks>
  internal static XamlTypeInfo Parse(string line, out string? parent) {
    var parts = line.Split(';');
    parent = null;
    if (parts[0].StartsWith("enum ", StringComparison.Ordinal) || parts[0].StartsWith("flags ", StringComparison.Ordinal)) {
      var values = new List<(string, long)>();
      var next = 0L;
      foreach (var part in parts[1..]) {
        var at = part.IndexOf('=');
        var value = at < 0 ? next : long.Parse(part[(at + 1)..], System.Globalization.CultureInfo.InvariantCulture);
        values.Add((at < 0 ? part : part[..at], value));
        next = value + 1;
      }

      return new(parts[0][(parts[0].IndexOf(' ') + 1)..]) { Values = values, IsFlags = parts[0][0] == 'f' };
    }

    var colon = parts[0].IndexOf(':');
    parent = colon < 0 ? null : parts[0][(colon + 1)..];
    var type = new XamlTypeInfo(colon < 0 ? parts[0] : parts[0][..colon]);
    foreach (var part in parts[1..])
      switch (part[0]) {
        case '=': type._content = part[1..]; break;
        case '*': type._item = part[1..]; break;
        case '~': type._wrapper = part is "~Run" ? "Run" : type._wrapper; break;
        case '^': type.Arguments = part[1..].Split(','); break;
        case '+': type._events.Add(part[1..]); break;
        case '!' when part == "!space": type._space = true; break;
        case '!': type.Trims = true; break;
        case '@': type._attached[part[1..part.IndexOf(' ')]] = part[(part.IndexOf(' ') + 1)..]; break;
        default: type._properties[part[..part.IndexOf(' ')]] = part[(part.IndexOf(' ') + 1)..]; break;
      }
    return type;
  }

  /// <summary>Gives a collection the whitespace rules its framework has without saying so in its metadata.</summary>
  internal void SetInline() => (_space, _wrapper) = (true, "Run");

  internal void SetContent(string property) => _content = property;

  internal void SetTrims() => this.Trims = true;
}

/// <summary>What one framework's XAML knows: its namespaces, its types, and the few rules that differ.</summary>
internal sealed class XamlDialect {
  internal const string Language = "http://schemas.microsoft.com/winfx/2006/xaml";
  internal const string Language2009 = "http://schemas.microsoft.com/winfx/2009/xaml";
  internal const string Compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
  private const string Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

  // XAML's own types with the name of an argument without one. The primitive types are those of the 2009 language.
  private static readonly FrozenDictionary<string, string[]> _language = new Dictionary<string, string[]>(StringComparer.Ordinal) {
    ["Array"] = ["Type"], ["Null"] = [], ["Reference"] = ["Name"], ["Static"] = ["Member"], ["Type"] = ["TypeName"], ["Bind"] = ["Path"],
    ["String"] = [], ["Boolean"] = [], ["Byte"] = [], ["Char"] = [], ["DateTime"] = [], ["Decimal"] = [], ["Double"] = [], ["Int16"] = [], ["Int32"] = [], ["Int64"] = [],
    ["Object"] = [], ["Single"] = [], ["TimeSpan"] = [], ["Uri"] = [], ["Code"] = [], ["XData"] = [],
  }.ToFrozenDictionary(StringComparer.Ordinal);

  // WinUI's extensions are the parser's: the metadata has none of their arguments, and some not at all.
  private static readonly FrozenDictionary<string, string[]> _winUI = new Dictionary<string, string[]>(StringComparer.Ordinal) {
    ["Binding"] = ["Path"], ["StaticResource"] = ["ResourceKey"], ["ThemeResource"] = ["ResourceKey"], ["CustomResource"] = ["ResourceKey"],
    ["TemplateBinding"] = ["Property"], ["RelativeSource"] = ["Mode"],
  }.ToFrozenDictionary(StringComparer.Ordinal);

  private static readonly Lazy<XamlDialect> _wpf = new(() => new("WPF", "wpf", ["System.Windows"],
    [Presentation, "http://schemas.microsoft.com/netfx/2007/xaml/presentation", "http://schemas.microsoft.com/netfx/2009/xaml/presentation", "http://schemas.microsoft.com/xps/2005/06"]));
  private static readonly Lazy<XamlDialect> _winUIDialect = new(() => new("WinUI", "winui", ["Microsoft.UI.Xaml", "Windows.UI.Xaml"], [Presentation]));
  private static readonly Lazy<XamlDialect> _maui = new(() => new("MAUI", "maui", ["Microsoft.Maui", "Xamarin.Forms"],
    ["http://schemas.microsoft.com/dotnet/2021/maui", "http://schemas.microsoft.com/dotnet/maui/global", "http://xamarin.com/schemas/2014/forms"]));

  private readonly Dictionary<string, XamlTypeInfo> _types = new(StringComparer.Ordinal);
  private readonly string[] _clrNamespaces;
  private readonly string[] _namespaces;

  internal string Name { get; }
  internal static XamlDialect Wpf => _wpf.Value;

  /// <summary>WinUI 3 and UWP.</summary>
  internal static XamlDialect WinUI => _winUIDialect.Value;

  /// <summary>MAUI and Xamarin.Forms.</summary>
  internal static XamlDialect Maui => _maui.Value;

  private XamlDialect(string name, string table, string[] clrNamespaces, string[] namespaces) {
    this.Name = name;
    _clrNamespaces = clrNamespaces;
    _namespaces = namespaces;
    var parents = new List<(XamlTypeInfo, string)>();
    using var reader = new StreamReader(typeof(XamlDialect).Assembly.GetManifestResourceStream($"xaml-types.{table}")!);
    while (reader.ReadLine() is { } line) {
      if (line[0] == '#')
        continue;

      var type = XamlTypeInfo.Parse(line, out var parent);
      _types[type.Name] = type;
      if (parent is not null)
        parents.Add((type, parent));
      // OnPlatform<T> is OnPlatform with an x:TypeArguments in XAML.
      if (type.Name.IndexOf('<') is > 0 and var at)
        _types.TryAdd(type.Name[..at], type);
    }

    foreach (var (type, parent) in parents)
      type.Base = _types.GetValueOrDefault(parent);
    // A template's content is what it makes; the metadata has nothing or an internal name for it.
    foreach (var template in (ReadOnlySpan<string>)["FrameworkTemplate", "ElementTemplate"])
      this.Find(template)?.SetContent("Template");
    if (name == "WinUI") {
      _types["InlineCollection"].SetInline();
      _types["LineBreak"].SetTrims();
    }
  }

  /// <summary>The dialect of a file, by its root: the default namespace, and a <c>using:</c> namespace for WinUI.</summary>
  internal static XamlDialect Of(string root, IReadOnlyCollection<string> namespaces) {
    if (namespaces.Any(Maui._namespaces.Contains))
      return Maui;
    if (namespaces.Any(n => n.StartsWith("using:", StringComparison.Ordinal)))
      return WinUI;
    return !namespaces.Contains(Presentation) && Wpf.Find(root) is null && Maui.Find(root) is not null ? Maui : Wpf;
  }

  internal static bool IsLanguage(string space) => space is Language or Language2009;

  /// <summary>Whether a namespace is the framework's: its address, one of its CLR namespaces, or none, as a fragment has.</summary>
  internal bool IsOwn(string space)
    => space.Length == 0 || _namespaces.Contains(space)
      || new XamlTypeName(space, "").ClrNamespace is { } clr && _clrNamespaces.Any(n => clr == n || clr.StartsWith(n + ".", StringComparison.Ordinal))
        && !(clr == "System.Windows.Forms" || clr.StartsWith("System.Windows.Forms.", StringComparison.Ordinal) || clr == "System.Windows.Interactivity");

  /// <summary>Whether the reader knows what is in a namespace, so markup compatibility may not skip it.</summary>
  internal bool Understands(string space)
    => this.IsOwn(space) || IsLanguage(space) || space == Compatibility || new XamlTypeName(space, "").ClrNamespace is not null;

  /// <summary>A type by its name; <see langword="null"/> when the framework has none of it.</summary>
  internal XamlTypeInfo? Find(string name) => _types.GetValueOrDefault(name);

  internal XamlTypeInfo? Find(XamlTypeName name) => this.IsOwn(name.Namespace) ? this.Find(name.Name) ?? this.Find(name.Name + "Extension") : null;

  /// <summary>Whether a type exists: <see langword="true"/> also for one of the project, of which nothing more is known.</summary>
  internal bool Knows(XamlTypeName name)
    => IsLanguage(name.Namespace) ? _language.ContainsKey(name.Name) || this == Maui && this.Find(name.Name + "Extension") is not null
      : this.IsOwn(name.Namespace) ? this.Find(name) is not null || this == WinUI && _winUI.ContainsKey(name.Name) : name.ClrNamespace is not null;

  /// <summary>The names an extension gives its arguments without one.</summary>
  internal string[] ArgumentsOf(XamlTypeName name) {
    if (IsLanguage(name.Namespace))
      return _language.GetValueOrDefault(name.Name, []);
    if (this == WinUI && this.IsOwn(name.Namespace) && _winUI.TryGetValue(name.Name, out var own))
      return own;

    // An extension by that name comes before another type of it, and MAUI takes the content property.
    var type = this.IsOwn(name.Namespace) ? this.Find(name.Name + "Extension") ?? this.Find(name.Name) : null;
    return type is null ? [] : type.Arguments.Length > 0 ? type.Arguments : this == Maui && type.Content is { } content ? [content] : [];
  }
}
