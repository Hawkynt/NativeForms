namespace Hawkynt.NativeForms.Design;

/// <summary>A WPF type and what it becomes.</summary>
/// <param name="Name">Its name in XAML.</param>
/// <param name="Target">The NativeForms type, or in words what it is there.</param>
/// <param name="Note">What differs.</param>
internal sealed record WpfTypeMap(string Name, string Target, string? Note = null) {
  /// <summary>What an element of the type is to the import.</summary>
  internal WpfElementKind Kind { get; init; }
}

/// <summary>What a converted element is.</summary>
internal enum WpfElementKind {
  /// <summary>A control of its own.</summary>
  Control,

  /// <summary>The view itself.</summary>
  Root,

  /// <summary>Part of a control: an item, a row of a grid.</summary>
  Part,

  /// <summary>Part of a text, of which the words remain.</summary>
  Text,
}

/// <summary>A member the import reads.</summary>
/// <param name="Owner">The type that declares it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Target">What it sets.</param>
/// <param name="On">The elements it is read on; without any, every converted one.</param>
/// <param name="Note">Which values it is read for, or what differs.</param>
internal sealed record WpfMemberMap(string Owner, string Name, string Target, string[]? On = null, string? Note = null) {
  /// <summary>Whether it is read on a window or page too, which take the rest of their members only here.</summary>
  internal bool IsOnRoots { get; init; }

  /// <summary>Whether it is what is written inside the element.</summary>
  internal bool IsContent { get; init; }

  /// <summary>Whether some of its values are reported instead.</summary>
  internal bool IsPartial { get; init; }

  /// <summary>Whether it is read on an element.</summary>
  internal bool IsOn(WpfTypeMap type) => (this.On is null || this.On.Contains(type.Name)) && (type.Kind switch { WpfElementKind.Root => this.IsOnRoots, WpfElementKind.Part => this.On is not null || this.Owner == type.Name, WpfElementKind.Text => this.IsContent, _ => true });
}

/// <summary>What stays out for good.</summary>
/// <param name="Name">A type, or <c>Owner.Member</c>.</param>
/// <param name="Reason">Why.</param>
/// <param name="Derived">Whether it goes for the types deriving from it too.</param>
internal sealed record WpfOutOfScope(string Name, string Reason, bool Derived = false);

/// <summary>An issue of the WPF milestone and what it has to convert.</summary>
/// <param name="Issue">Its number.</param>
/// <param name="Title">What it is about.</param>
/// <param name="Types">Types, with those deriving from them.</param>
/// <param name="Members">Members by name, wherever they are declared.</param>
internal sealed record WpfArea(int Issue, string Title, string[] Types, string[] Members);

/// <summary>
/// The WPF side of the XAML import (#480): what each type and member becomes, what stays out, and which issue has the rest.
/// The import reads it, and <c>docs/wpf-import.md</c> is written from it; every issue of the milestone updates it.
/// </summary>
internal sealed partial class WpfMapping(WpfTypeMap[] types, WpfMemberMap[] members, WpfOutOfScope[] outOfScope, WpfArea[] areas) {
  private readonly Dictionary<string, WpfTypeMap> _types = types.ToDictionary(static t => t.Name, StringComparer.Ordinal);
  private readonly ILookup<string, WpfMemberMap> _members = members.ToLookup(static m => $"{m.Owner}.{m.Name}", StringComparer.Ordinal);
  private readonly Dictionary<string, WpfOutOfScope> _out = outOfScope.ToDictionary(static o => o.Name, StringComparer.Ordinal);

  /// <summary>The table.</summary>
  internal static WpfMapping Default => field ??= new(_defaultTypes, _defaultMembers, _defaultOutOfScope, _defaultAreas);

  internal IReadOnlyList<WpfTypeMap> Types => types;
  internal IReadOnlyList<WpfMemberMap> Members => members;
  internal IReadOnlyList<WpfOutOfScope> OutOfScope => outOfScope;
  internal IReadOnlyList<WpfArea> Areas => areas;

  internal WpfTypeMap? Find(string name) => _types.GetValueOrDefault(name);

  /// <summary>Whether the import knows a member of a type; <paramref name="owner"/> declares it.</summary>
  internal IEnumerable<WpfMemberMap> Find(string owner, string member) => _members[$"{owner}.{member}"];

  /// <summary>Why a type stays out.</summary>
  /// <param name="bases">Its name and those of its base types, the nearest first.</param>
  internal string? Reason(IEnumerable<string> bases) {
    var isOwn = true;
    foreach (var name in bases) {
      if (_out.TryGetValue(name, out var entry) && (isOwn || entry.Derived))
        return entry.Reason;
      isOwn = false;
    }

    return null;
  }

  /// <summary>Why a member stays out.</summary>
  internal string? Reason(string owner, string member) => (_out.GetValueOrDefault($"{owner}.{member}") ?? _out.GetValueOrDefault(owner))?.Reason;

  /// <summary>The issue a type is for.</summary>
  internal WpfArea AreaOf(IEnumerable<string> bases) {
    foreach (var name in bases)
      if (Array.Find(areas, a => a.Types.Contains(name)) is { } area)
        return area;
    return areas[^1];
  }

  /// <summary>The issue a member is for: its name's, else its type's.</summary>
  internal WpfArea AreaOf(IEnumerable<string> bases, string member) => Array.Find(areas, a => a.Members.Contains(member)) ?? this.AreaOf(bases);

  /// <summary>Why the import leaves a member of an element out, the element's type and its base types looked through.</summary>
  internal string? ReasonOn(string type, string member) => Chain(type).Select(b => this.Reason(b, member)).FirstOrDefault(static r => r is not null);

  /// <summary>The issue a member of an element is for, the element's type and its base types looked through.</summary>
  internal WpfArea AreaOf(string type, string member) => this.AreaOf(Chain(type), member);

  /// <summary>Why an element becomes a placeholder; <see langword="null"/> for a type of the project.</summary>
  internal string? WhyNot(string type) => Chain(type).ToArray() is not { Length: > 0 } chain ? null : this.Reason(chain) ?? $"Not converted yet (#{this.AreaOf(chain).Issue}).";

  private static IEnumerable<string> Chain(string type) => XamlDialect.Wpf.Find(type)?.Bases.Select(static b => b.Name) ?? [];
}
