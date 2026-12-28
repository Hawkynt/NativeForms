namespace Hawkynt.NativeForms.Design;

/// <summary>One member of a GDI+ type and the tier it ends in.</summary>
/// <param name="Source">The member's name; every overload shares it.</param>
/// <param name="Tier">Where it goes: <see cref="WinFormsTier.Compat"/> for the package's shim member of the same name, <see cref="WinFormsTier.Unsupported"/> when there is none.</param>
/// <param name="Area">What it is about (shapes, text, images, transforms, clipping, paths, gradients, hatches, compositing, pens and brushes, state).</param>
/// <param name="Note">What differs, or why there is no counterpart.</param>
public sealed record GdiPlusMemberMap(string Source, WinFormsTier Tier, string Area, string? Note = null) {
  /// <summary>Whether converted code may use it.</summary>
  public bool IsMapped => this.Tier is WinFormsTier.Native or WinFormsTier.Translate or WinFormsTier.Compat or WinFormsTier.Drop;
}

/// <summary>One GDI+ type (or a WinForms drawing helper such as <c>TextRenderer</c>) and where it goes.</summary>
/// <param name="Source">The full name (<c>System.Drawing.Pen</c>).</param>
/// <param name="Target">The full name of the type converted code uses instead; <see langword="null"/> when there is none.</param>
/// <param name="Area">What it is about.</param>
public sealed record GdiPlusTypeMap(string Source, string? Target, string Area) {
  /// <summary>What differs, or why there is no counterpart.</summary>
  public string? Note { get; init; }

  /// <summary>
  /// Its members, each with its tier. A member the list does not name is not mapped yet, unless
  /// <see cref="AllMembers"/> is set.
  /// </summary>
  public IReadOnlyList<GdiPlusMemberMap> Members { get; init; } = [];

  /// <summary>
  /// Every member carries over unless <see cref="Members"/> names it as unsupported: an enum's values, the
  /// named colours of <c>Brushes</c>, or a type whose members another conversion handles (<c>Font</c>).
  /// </summary>
  public bool AllMembers { get; init; }

  /// <summary>
  /// Its nested types carry over with it, each under the same path below <see cref="Target"/> with every member:
  /// <c>VisualStyleElement.Button.PushButton</c> and the hundreds of others of WinForms' element catalogue.
  /// </summary>
  public bool Nested { get; init; }

  /// <summary>The simple name.</summary>
  public string Name => this.Source[(this.Source.LastIndexOf('.') + 1)..];

  /// <summary>Whether converted code may use the type.</summary>
  public bool IsSupported => this.Target is not null;

  /// <summary>Whether converted code may use the member: listed as mapped, or not listed as unsupported on a type whose members all carry over.</summary>
  public bool Maps(string member) {
    foreach (var m in this.Members)
      if (m.Source == member)
        return m.IsMapped;

    return this.AllMembers;
  }
}

/// <summary>
/// How GDI+ (<c>System.Drawing</c>, <c>System.Drawing.Drawing2D</c>, <c>System.Drawing.Text</c>) and the WinForms
/// drawing helpers (<c>TextRenderer</c>, <c>ControlPaint</c>) map to NativeForms (#470): the shim types of
/// <see cref="WinFormsMapping.CompatPackage"/> over the toolkit's <c>IGraphics</c>, or toolkit types where they
/// are the same (<c>DashStyle</c>, <c>FillMode</c>). The importer rewrites every use of a supported type to its
/// target and keeps a method that uses an unsupported type or member under <c>#if WINFORMS_ORIGINAL</c>, naming
/// what it uses. The tests check both sides by name; <c>docs/winforms-import.md</c> lists it by area.
/// </summary>
public sealed partial class GdiPlusMapping {
  private readonly Dictionary<string, GdiPlusTypeMap> _types = new(StringComparer.Ordinal);
  private readonly Dictionary<string, GdiPlusTypeMap> _bySimpleName = new(StringComparer.Ordinal);

  /// <summary>The namespace of the shim types.</summary>
  public const string ShimNamespace = WinFormsMapping.CompatNamespace + ".Drawing";

  /// <summary>Builds a mapping from its table.</summary>
  /// <exception cref="ArgumentException">A type is listed twice.</exception>
  public GdiPlusMapping(IEnumerable<GdiPlusTypeMap> types) {
    ArgumentNullException.ThrowIfNull(types);
    foreach (var type in types) {
      if (!_types.TryAdd(type.Source, type))
        throw new ArgumentException($"{type.Source} is listed twice.", nameof(types));

      _bySimpleName.TryAdd(type.Name, type);
    }

    this.Types = [.. _types.Values];
  }

  /// <summary>Every type, in table order.</summary>
  public IReadOnlyList<GdiPlusTypeMap> Types { get; }

  /// <summary>A type by full name, or by simple name when <paramref name="bySimpleName"/> is set; <see langword="null"/> when the table does not list it.</summary>
  public GdiPlusTypeMap? FindType(string name, bool bySimpleName = false) {
    ArgumentNullException.ThrowIfNull(name);
    return _types.GetValueOrDefault(name) ?? this.FindNested(name) ?? (bySimpleName ? _bySimpleName.GetValueOrDefault(name) : null);
  }

  /// <summary>A type nested in one whose nested types carry over (<see cref="GdiPlusTypeMap.Nested"/>), under the same path below its target.</summary>
  private GdiPlusTypeMap? FindNested(string name) {
    for (var dot = name.LastIndexOf('.'); dot > 0; dot = name.LastIndexOf('.', dot - 1))
      if (_types.GetValueOrDefault(name[..dot]) is { Nested: true, Target: { } target } outer)
        return new(name, target + name[dot..], outer.Area) { Note = outer.Note, AllMembers = true };
    return null;
  }

  /// <summary>Whether a full type name belongs to the drawing API this table covers: GDI+ but its printing and design-time namespaces, the WinForms drawing helpers and visual styles.</summary>
  public static bool IsDrawingType(string fullName) {
    ArgumentNullException.ThrowIfNull(fullName);
    return fullName.StartsWith("System.Drawing.", StringComparison.Ordinal)
        && (fullName.Count(c => c == '.') <= 3 || fullName.StartsWith("System.Drawing.Imaging.Effects.", StringComparison.Ordinal))
        && !fullName.StartsWith("System.Drawing.Printing.", StringComparison.Ordinal) && !fullName.StartsWith("System.Drawing.Design.", StringComparison.Ordinal)
      || fullName is "System.Windows.Forms.TextRenderer" or "System.Windows.Forms.TextFormatFlags" or "System.Windows.Forms.ControlPaint"
        or "System.Windows.Forms.ButtonState" or "System.Windows.Forms.ButtonBorderStyle" or "System.Windows.Forms.Border3DSide"
        or "System.Windows.Forms.CaptionButton" or "System.Windows.Forms.MenuGlyph" or "System.Windows.Forms.ScrollButton"
        or "System.Windows.Forms.ButtonRenderer" or "System.Windows.Forms.CheckBoxRenderer" or "System.Windows.Forms.RadioButtonRenderer"
        or "System.Windows.Forms.GroupBoxRenderer" or "System.Windows.Forms.TextBoxRenderer" or "System.Windows.Forms.ComboBoxRenderer"
        or "System.Windows.Forms.ProgressBarRenderer" or "System.Windows.Forms.ScrollBarRenderer" or "System.Windows.Forms.TabRenderer"
        or "System.Windows.Forms.TrackBarRenderer"
      || fullName.StartsWith("System.Windows.Forms.VisualStyles.", StringComparison.Ordinal);
  }
}
