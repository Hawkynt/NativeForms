namespace Hawkynt.NativeForms.ComponentModel;

/// <summary>
/// What the designer knows about the types it can place: a toolbox of factories plus each type's
/// browsable properties and events, all as delegates. Built by the source generator behind
/// <see cref="GenerateDesignerCatalogAttribute"/>, so nothing here reads metadata at run time.
/// </summary>
public sealed class DesignerCatalog {
  private readonly Dictionary<string, DesignerTypeInfo> _byName = new(StringComparer.Ordinal);
  private readonly HashSet<string> _enumNames = new(StringComparer.Ordinal);
  private readonly DesignerTypeInfo[] _types;
  private readonly string[] _enumTypes;
  private readonly DesignerPartInfo[] _parts;

  /// <summary>Creates a catalog over the given types and enum type names.</summary>
  /// <param name="types">The catalogued types; on a duplicate full name the first one wins.</param>
  /// <param name="enumTypes">Full names of the enum types values may be written in.</param>
  public DesignerCatalog(IEnumerable<DesignerTypeInfo> types, IEnumerable<string> enumTypes) : this(types, enumTypes, []) { }

  /// <summary>Creates a catalog over the given types, enum type names and parts.</summary>
  /// <param name="types">The catalogued types; on a duplicate full name the first one wins.</param>
  /// <param name="enumTypes">Full names of the enum types values may be written in.</param>
  /// <param name="parts">The objects controls are built from; on a duplicate full name the first one wins.</param>
  public DesignerCatalog(IEnumerable<DesignerTypeInfo> types, IEnumerable<string> enumTypes, IEnumerable<DesignerPartInfo> parts) {
    ArgumentNullException.ThrowIfNull(types);
    ArgumentNullException.ThrowIfNull(enumTypes);
    ArgumentNullException.ThrowIfNull(parts);
    _parts = [.. parts];

    var kept = new List<DesignerTypeInfo>();
    foreach (var type in types)
      if (_byName.TryAdd(type.FullName, type))
        kept.Add(type);

    // A simple name resolves only when it is unambiguous, so a third-party `Button` beside ours makes
    // both reachable by full name and neither by the short one.
    var uses = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var type in kept)
      uses[type.Name] = uses.GetValueOrDefault(type.Name) + 1;

    foreach (var type in kept)
      if (uses[type.Name] == 1)
        _byName.TryAdd(type.Name, type);

    _types = [.. kept];

    var enums = new List<string>();
    foreach (var name in enumTypes)
      if (_enumNames.Add(name)) {
        enums.Add(name);
        _enumNames.Add(SimpleName(name));
      }

    _enumTypes = [.. enums];
  }

  /// <summary>Every catalogued type, in catalogue order.</summary>
  public IReadOnlyList<DesignerTypeInfo> Types => _types;

  /// <summary>The types offered in the toolbox: catalogued and not hidden by <see cref="DesignerBrowsableAttribute"/>.</summary>
  public IEnumerable<DesignerTypeInfo> Toolbox {
    get {
      foreach (var type in _types)
        if (type.IsToolboxItem)
          yield return type;
    }
  }

  /// <summary>The full names of the enum types the catalogued members use or the catalogued assemblies declare.</summary>
  public IReadOnlyList<string> EnumTypes => _enumTypes;

  /// <summary>The objects controls are built from (<see cref="GenerateDesignerCatalogAttribute.Parts"/>), and the controls that hold them.</summary>
  public IReadOnlyList<DesignerPartInfo> Parts => _parts;

  /// <summary>Finds a part by full name (<c>global::</c> allowed) or simple name.</summary>
  public DesignerPartInfo? FindPart(string typeName) {
    ArgumentNullException.ThrowIfNull(typeName);
    var name = StripGlobal(typeName);
    foreach (var part in _parts)
      if (part.FullName == name || part.Name == name)
        return part;

    return null;
  }

  /// <summary>The part entry of an object of that type: the type's own, or that of the nearest base with one.</summary>
  public DesignerPartInfo? FindPart(Type type) {
    ArgumentNullException.ThrowIfNull(type);
    for (Type? current = type; current is not null; current = current.BaseType)
      foreach (var part in _parts)
        if (part.Type == current)
          return part;

    return null;
  }

  /// <summary>Finds a type by full name (<c>Hawkynt.NativeForms.Button</c>, <c>global::</c> allowed) or unambiguous simple name.</summary>
  public DesignerTypeInfo? Find(string typeName) {
    ArgumentNullException.ThrowIfNull(typeName);
    return _byName.TryGetValue(StripGlobal(typeName), out var type) ? type : null;
  }

  /// <summary>
  /// Whether a name, simple (<c>DockStyle</c>) or full, is one of <see cref="EnumTypes"/>. This is the
  /// question the code model asks to tell <c>DockStyle.Fill</c> from <c>Strings.Ok</c>.
  /// </summary>
  public bool IsEnumType(string typeName) {
    ArgumentNullException.ThrowIfNull(typeName);
    return _enumNames.Contains(StripGlobal(typeName));
  }

  /// <summary>Merges catalogs (the toolkit's plus third-party ones); on a duplicate type the earlier catalog wins.</summary>
  public static DesignerCatalog Combine(params DesignerCatalog[] catalogs) {
    ArgumentNullException.ThrowIfNull(catalogs);
    var types = new List<DesignerTypeInfo>();
    var enums = new List<string>();
    var parts = new List<DesignerPartInfo>();
    foreach (var catalog in catalogs) {
      types.AddRange(catalog._types);
      enums.AddRange(catalog._enumTypes);
      parts.AddRange(catalog._parts);
    }

    return new(types, enums, parts);
  }

  private static string StripGlobal(string name) => name.StartsWith("global::", StringComparison.Ordinal) ? name[8..] : name;

  internal static string SimpleName(string fullName) {
    var dot = fullName.LastIndexOf('.');
    return dot < 0 ? fullName : fullName[(dot + 1)..];
  }
}

/// <summary>One designable type: how to create it and which members the designer shows.</summary>
public sealed class DesignerTypeInfo {
  private readonly DesignerPropertyInfo[] _properties;
  private readonly DesignerEventInfo[] _events;
  private readonly DesignerExtenderInfo[] _extenders;
  private object? _prototype;

  /// <summary>Creates a type entry (called by generated code).</summary>
  public DesignerTypeInfo(
      string fullName,
      Type type,
      string category,
      string iconKey,
      bool isToolboxItem,
      Func<object> factory,
      DesignerPropertyInfo[] properties,
      DesignerEventInfo[] events)
    : this(fullName, type, category, iconKey, isToolboxItem, factory, properties, events, []) { }

  /// <summary>Creates a type entry with the extender properties it provides (called by generated code).</summary>
  public DesignerTypeInfo(
      string fullName,
      Type type,
      string category,
      string iconKey,
      bool isToolboxItem,
      Func<object> factory,
      DesignerPropertyInfo[] properties,
      DesignerEventInfo[] events,
      DesignerExtenderInfo[] extenders) {
    ArgumentNullException.ThrowIfNull(extenders);
    ArgumentNullException.ThrowIfNull(fullName);
    ArgumentNullException.ThrowIfNull(type);
    ArgumentNullException.ThrowIfNull(factory);
    ArgumentNullException.ThrowIfNull(properties);
    ArgumentNullException.ThrowIfNull(events);
    this.FullName = fullName;
    this.Name = DesignerCatalog.SimpleName(fullName);
    this.Type = type;
    this.Category = category ?? string.Empty;
    this.IconKey = iconKey ?? this.Name;
    this.IsToolboxItem = isToolboxItem;
    this.Factory = factory;
    _properties = properties;
    _events = events;
    _extenders = extenders;
  }

  /// <summary>The simple type name (<c>Button</c>), as written after <c>new</c> in a <c>.Designer.cs</c>.</summary>
  public string Name { get; }

  /// <summary>The namespace-qualified name (<c>Hawkynt.NativeForms.Button</c>).</summary>
  public string FullName { get; }

  /// <summary>The runtime type.</summary>
  public Type Type { get; }

  /// <summary>The toolbox group.</summary>
  public string Category { get; }

  /// <summary>The key the designer looks the toolbox icon up by; the simple type name unless stated otherwise.</summary>
  public string IconKey { get; }

  /// <summary>Whether the toolbox offers the type; <see langword="false"/> under <c>[DesignerBrowsable(false)]</c>.</summary>
  public bool IsToolboxItem { get; }

  /// <summary>Creates a new instance (the public parameterless constructor).</summary>
  public Func<object> Factory { get; }

  /// <summary>The event a double-click on the component opens (<see cref="DesignerDefaultEventAttribute"/>), or <see langword="null"/> to let the designer choose.</summary>
  public string? DefaultEvent { get; init; }

  /// <summary>The browsable, settable properties, inherited ones included, most-derived declaration first.</summary>
  public IReadOnlyList<DesignerPropertyInfo> Properties => _properties;

  /// <summary>The browsable events, inherited ones included.</summary>
  public IReadOnlyList<DesignerEventInfo> Events => _events;

  /// <summary>
  /// The extender properties this component gives other controls (<c>ToolTip</c> of a tool tip), declared by
  /// <see cref="DesignerProvidePropertyAttribute"/>; empty for a type that provides none.
  /// </summary>
  public IReadOnlyList<DesignerExtenderInfo> Extenders => _extenders;

  /// <summary>Creates a new instance.</summary>
  public object CreateInstance() => this.Factory();

  /// <summary>The extender property of that name (<c>ToolTip</c>), or <see langword="null"/>.</summary>
  public DesignerExtenderInfo? FindExtender(string name) {
    foreach (var extender in _extenders)
      if (string.Equals(extender.Name, name, StringComparison.Ordinal))
        return extender;

    return null;
  }

  /// <summary>
  /// An extender property's design-time default on a control of type <paramref name="extendee"/>: what a fresh
  /// provider reports for a fresh control, one shared prototype of each, as with <see cref="GetDefaultValue"/>.
  /// </summary>
  public object? GetExtenderDefault(DesignerExtenderInfo extender, DesignerTypeInfo extendee) {
    ArgumentNullException.ThrowIfNull(extender);
    ArgumentNullException.ThrowIfNull(extendee);
    return extender.GetValue(this.Prototype, extendee.Prototype);
  }

  private object Prototype => _prototype ??= this.Factory();

  /// <summary>The property of that name, or <see langword="null"/>.</summary>
  public DesignerPropertyInfo? FindProperty(string name) {
    foreach (var property in _properties)
      if (string.Equals(property.Name, name, StringComparison.Ordinal))
        return property;

    return null;
  }

  /// <summary>The event of that name, or <see langword="null"/>.</summary>
  public DesignerEventInfo? FindEvent(string name) {
    foreach (var e in _events)
      if (string.Equals(e.Name, name, StringComparison.Ordinal))
        return e;

    return null;
  }

  /// <summary>
  /// The property's design-time default on this type: the <see cref="DesignerDefaultAttribute"/> value
  /// when there is one, otherwise what a freshly constructed instance of this type reports (one shared,
  /// lazily created prototype per type, so <c>Button</c> and <c>Label</c> each get their own).
  /// </summary>
  public object? GetDefaultValue(DesignerPropertyInfo property) {
    ArgumentNullException.ThrowIfNull(property);
    return property.HasDefaultValue ? property.DefaultValue : property.GetValue(this.Prototype);
  }

  /// <summary>
  /// Whether the designer writes the property for <paramref name="component"/>: <see langword="true"/>
  /// exactly when its current value differs from <see cref="GetDefaultValue"/>.
  /// </summary>
  public bool ShouldSerialize(object component, DesignerPropertyInfo property) {
    ArgumentNullException.ThrowIfNull(component);
    return !Equals(property.GetValue(component), this.GetDefaultValue(property));
  }
}

/// <summary>
/// A type whose objects a control is built from (a chart's series, axis or legend): how to create one, what can be set
/// on it and which other parts it leads to. The control at the top has an entry as well.
/// </summary>
public sealed class DesignerPartInfo {
  private readonly DesignerPropertyInfo[] _properties;
  private readonly DesignerPartMember[] _members;

  /// <summary>Creates a part entry (called by generated code).</summary>
  public DesignerPartInfo(string fullName, Type type, Func<object>? factory, DesignerPropertyInfo[] properties, DesignerPartMember[] members) {
    ArgumentNullException.ThrowIfNull(fullName);
    ArgumentNullException.ThrowIfNull(type);
    ArgumentNullException.ThrowIfNull(properties);
    ArgumentNullException.ThrowIfNull(members);
    this.FullName = fullName;
    this.Name = DesignerCatalog.SimpleName(fullName);
    this.Type = type;
    this.Factory = factory;
    _properties = properties;
    _members = members;
  }

  /// <summary>The simple type name (<c>ChartSeries</c>).</summary>
  public string Name { get; }

  /// <summary>The namespace-qualified name.</summary>
  public string FullName { get; }

  /// <summary>The runtime type.</summary>
  public Type Type { get; }

  /// <summary>Creates a new instance, or <see langword="null"/> when the type has no public parameterless constructor.</summary>
  public Func<object>? Factory { get; }

  /// <summary>The settable properties, inherited and hidden ones included.</summary>
  public IReadOnlyList<DesignerPropertyInfo> Properties => _properties;

  /// <summary>The read-only properties that lead to another part or to a collection of parts.</summary>
  public IReadOnlyList<DesignerPartMember> Members => _members;

  /// <summary>The settable property of that name, or <see langword="null"/>.</summary>
  public DesignerPropertyInfo? FindProperty(string name) {
    foreach (var property in _properties)
      if (string.Equals(property.Name, name, StringComparison.Ordinal))
        return property;

    return null;
  }

  /// <summary>The member of that name that leads to another part, or <see langword="null"/>.</summary>
  public DesignerPartMember? FindMember(string name) {
    foreach (var member in _members)
      if (string.Equals(member.Name, name, StringComparison.Ordinal))
        return member;

    return null;
  }
}

/// <summary>A read-only property that leads to another part (<c>AxisX.MajorGrid</c>) or to a collection of parts (<c>Series</c>).</summary>
/// <param name="Name">The property name.</param>
/// <param name="GetValue">Reads the property from its owner.</param>
/// <param name="ElementType">The part type a collection holds; <see langword="null"/> for a single part.</param>
/// <param name="Add">Adds an element to the collection <paramref name="GetValue"/> returned.</param>
/// <param name="Clear">Empties the collection.</param>
public sealed record DesignerPartMember(string Name, Func<object, object?> GetValue, Type? ElementType = null, Action<object, object>? Add = null, Action<object>? Clear = null);

/// <summary>One browsable property: its name, type, accessors and grid metadata.</summary>
public sealed class DesignerPropertyInfo {
  private readonly Func<object, object?> _getter;
  private readonly Action<object, object?> _setter;

  /// <summary>Creates a property entry (called by generated code).</summary>
  public DesignerPropertyInfo(
      string name,
      Type propertyType,
      Func<object, object?> getter,
      Action<object, object?> setter,
      string category,
      string? description,
      bool hasDefaultValue,
      object? defaultValue) {
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(propertyType);
    ArgumentNullException.ThrowIfNull(getter);
    ArgumentNullException.ThrowIfNull(setter);
    this.Name = name;
    this.PropertyType = propertyType;
    _getter = getter;
    _setter = setter;
    this.Category = category ?? string.Empty;
    this.Description = description;
    this.HasDefaultValue = hasDefaultValue;
    this.DefaultValue = defaultValue;
  }

  /// <summary>The property name.</summary>
  public string Name { get; }

  /// <summary>The declared property type.</summary>
  public Type PropertyType { get; }

  /// <summary>The property-grid category.</summary>
  public string Category { get; }

  /// <summary>The summary from the XML documentation, as plain text, or <see langword="null"/>.</summary>
  public string? Description { get; }

  /// <summary>Whether <see cref="DesignerDefaultAttribute"/> states the default; otherwise it comes from a fresh instance.</summary>
  public bool HasDefaultValue { get; }

  /// <summary>The stated default; meaningful only when <see cref="HasDefaultValue"/> is set.</summary>
  public object? DefaultValue { get; }

  /// <summary>Reads the property from a component.</summary>
  public object? GetValue(object component) {
    ArgumentNullException.ThrowIfNull(component);
    return _getter(component);
  }

  /// <summary>Writes the property on a component.</summary>
  public void SetValue(object component, object? value) {
    ArgumentNullException.ThrowIfNull(component);
    _setter(component, value);
  }
}

/// <summary>
/// One extender property: a value a provider component (<c>ToolTip</c>) stores for each control it extends,
/// read and written through its <c>Get</c><i>Name</i>/<c>Set</c><i>Name</i> pair. See
/// <see cref="DesignerProvidePropertyAttribute"/>.
/// </summary>
public sealed class DesignerExtenderInfo {
  private readonly Func<object, object, object?> _getter;
  private readonly Action<object, object, object?> _setter;

  /// <summary>Creates an extender entry (called by generated code).</summary>
  public DesignerExtenderInfo(
      string name,
      Type propertyType,
      Type extendeeType,
      Func<object, object, object?> getter,
      Action<object, object, object?> setter,
      string category,
      string? description) {
    ArgumentNullException.ThrowIfNull(name);
    ArgumentNullException.ThrowIfNull(propertyType);
    ArgumentNullException.ThrowIfNull(extendeeType);
    ArgumentNullException.ThrowIfNull(getter);
    ArgumentNullException.ThrowIfNull(setter);
    this.Name = name;
    this.PropertyType = propertyType;
    this.ExtendeeType = extendeeType;
    _getter = getter;
    _setter = setter;
    this.Category = category ?? string.Empty;
    this.Description = description;
  }

  /// <summary>The property name (<c>ToolTip</c>).</summary>
  public string Name { get; }

  /// <summary>The value type: the setter's second parameter.</summary>
  public Type PropertyType { get; }

  /// <summary>The type of control the property is given to.</summary>
  public Type ExtendeeType { get; }

  /// <summary>The provider's method that writes the value: <c>SetToolTip</c>.</summary>
  public string SetMethod => "Set" + this.Name;

  /// <summary>The property-grid category.</summary>
  public string Category { get; }

  /// <summary>The summary of the setter's XML documentation, as plain text, or <see langword="null"/>.</summary>
  public string? Description { get; }

  /// <summary>Whether a control of that type gets the property.</summary>
  public bool CanExtend(Type type) {
    ArgumentNullException.ThrowIfNull(type);
    return type.IsAssignableTo(this.ExtendeeType);
  }

  /// <summary>Reads the value <paramref name="provider"/> stores for <paramref name="extendee"/>.</summary>
  public object? GetValue(object provider, object extendee) {
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentNullException.ThrowIfNull(extendee);
    return _getter(provider, extendee);
  }

  /// <summary>Writes the value <paramref name="provider"/> stores for <paramref name="extendee"/>.</summary>
  public void SetValue(object provider, object extendee, object? value) {
    ArgumentNullException.ThrowIfNull(provider);
    ArgumentNullException.ThrowIfNull(extendee);
    _setter(provider, extendee, value);
  }
}

/// <summary>One browsable event: its name and handler signature.</summary>
/// <param name="Name">The event name (<c>Click</c>).</param>
/// <param name="HandlerType">The delegate type (<c>EventHandler</c>).</param>
/// <param name="ArgumentsTypeName">The full name of the handler's event-arguments type, for writing a handler stub.</param>
/// <param name="Category">The property-grid category.</param>
/// <param name="Description">The summary from the XML documentation, as plain text, or <see langword="null"/>.</param>
public sealed record DesignerEventInfo(string Name, Type HandlerType, string ArgumentsTypeName, string Category, string? Description);
