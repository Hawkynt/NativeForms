namespace Hawkynt.NativeForms.Design.VisualBasic;

internal enum VbMemberKind { Field, Property, Method, Event, Constructor, Type, EnumMember }

/// <summary>A member of a project type, merged over every partial declaration and every overload.</summary>
internal sealed class VbMemberSymbol(string name, VbMemberKind kind, VbTypeSymbol owner) {
  internal string Name { get; } = name;
  internal VbMemberKind Kind { get; } = kind;
  internal VbTypeSymbol Owner { get; } = owner;
  internal bool IsShared { get; set; }
  internal bool IsConst { get; set; }
  internal bool WithEvents { get; set; }
  /// <summary>Whether only the declaring type sees it: no declaration has a wider access.</summary>
  internal bool IsPrivate { get; set; }
  /// <summary>The declared type; for an array field, the element type with <see cref="Arrays"/>.</summary>
  internal VbType? Type { get; set; }
  internal IReadOnlyList<VbArraySuffix> Arrays { get; set; } = [];
  internal List<VbMethod> Overloads { get; } = [];
  internal VbProperty? Property { get; set; }
  internal VbEvent? Event { get; set; }
  internal VbTypeSymbol? NestedType { get; set; }
  /// <summary>A <c>Default</c> property: <c>x(i)</c> on its owner is an indexer access.</summary>
  internal bool IsDefault { get; set; }
  /// <summary>A property with parameters that is not the default one; C# has no counterpart, so it becomes Get/Set methods.</summary>
  internal bool IsParameterized => this.Kind == VbMemberKind.Property && this.Property is { Parameters.Count: > 0 } && !this.IsDefault;
}

/// <summary>One project type over all of its partial declarations.</summary>
internal sealed class VbTypeSymbol(string name, string kind, string @namespace, VbTypeSymbol? container) {
  internal string Name { get; } = name;
  /// <summary><c>Class</c>, <c>Module</c>, <c>Structure</c>, <c>Interface</c>, <c>Enum</c> or <c>Delegate</c>.</summary>
  internal string Kind { get; } = kind;
  /// <summary>The C# namespace, the root namespace included.</summary>
  internal string Namespace { get; } = @namespace;
  internal VbTypeSymbol? Container { get; } = container;
  internal string FullName => (this.Container?.FullName ?? this.Namespace) is { Length: > 0 } outer ? outer + "." + this.Name : this.Name;
  internal List<(VbFile File, VbDeclaration Declaration)> Parts { get; } = [];
  internal Dictionary<string, VbMemberSymbol> Members { get; } = new(StringComparer.OrdinalIgnoreCase);
  internal List<(VbFile File, VbType Type)> BaseTypes { get; } = [];
  internal List<VbTypeParameter> TypeParameters { get; set; } = [];
  internal VbTypeSymbol? BaseSymbol { get; set; }
  /// <summary>The last segment of an external base type: <c>Form</c>, <c>UserControl</c>, <c>ApplicationSettingsBase</c>, …</summary>
  internal string? ExternalBase { get; set; }
  internal bool DesignerGenerated { get; set; }
  internal List<(VbMethod Method, VbHandlesItem Item)> Handlers { get; } = [];
  /// <summary>The fields <c>InitializeComponent</c> creates; their <c>Handles</c> subscriptions go there too.</summary>
  internal HashSet<string> DesignerFields { get; } = new(StringComparer.OrdinalIgnoreCase);
  /// <summary>Whether code uses the VB default instance (<c>Form2.Show()</c>, <c>My.Forms.Form2</c>).</summary>
  internal bool UsesDefaultInstance { get; set; }
  internal bool HasConstructor { get; set; }
  internal bool HasSharedConstructor { get; set; }

  internal bool IsModule => this.Kind == "Module";

  /// <summary>Whether the type derives from <c>Form</c>, directly or through project types.</summary>
  internal bool IsForm {
    get {
      for (var type = this; type is not null; type = type.BaseSymbol)
        if (type.ExternalBase is "Form")
          return true;
      return false;
    }
  }

  internal bool IsPartial => this.Parts.Count > 1;

  internal VbMemberSymbol? Find(string name) {
    for (var type = this; type is not null; type = type.BaseSymbol)
      if (type.Members.TryGetValue(name, out var member))
        return member;
    return null;
  }

  public override string ToString() => this.FullName;
}

/// <summary>One parsed VB file of the project.</summary>
internal sealed class VbFile(string path, VbSyntaxTree tree) {
  /// <summary>The project-relative path of the <c>.vb</c> file.</summary>
  internal string Path { get; } = path;
  internal VbSyntaxTree Tree { get; } = tree;
  /// <summary>The namespaces and types the file's <c>Imports</c> name, with aliases.</summary>
  internal List<string> Imports { get; } = [];
  internal Dictionary<string, string> Aliases { get; } = new(StringComparer.OrdinalIgnoreCase);
  internal VbOptions Options { get; set; } = new();
}

/// <summary>The <c>Option</c> settings in effect: project defaults overridden by a file's <c>Option</c> statements.</summary>
internal sealed record VbOptions {
  internal bool Strict { get; init; }
  internal bool Explicit { get; init; } = true;
  internal bool Infer { get; init; } = true;
  internal bool CompareText { get; init; }
}

/// <summary>The project being converted: its files, types, namespaces and settings. Built before any file is emitted.</summary>
internal sealed class VbProjectModel {
  internal string RootNamespace { get; init; } = "";
  internal VbOptions Options { get; init; } = new();
  internal IReadOnlyList<string> ProjectImports { get; init; } = [];
  internal List<VbFile> Files { get; } = [];
  internal Dictionary<string, VbTypeSymbol> Types { get; } = new(StringComparer.OrdinalIgnoreCase);
  internal Dictionary<string, string> Namespaces { get; } = new(StringComparer.OrdinalIgnoreCase);
  /// <summary>Whether the project uses the VB application framework (<c>MyType</c> WindowsForms, <c>Application.myapp</c>).</summary>
  internal bool ApplicationFramework { get; set; }
  /// <summary>The C# class <c>My.Settings</c> stands for; its static <c>Default</c> is the instance.</summary>
  internal string SettingsClass { get; init; } = "My.MySettings";
  /// <summary>The C# class <c>My.Resources</c> members are read from.</summary>
  internal string ResourcesClass { get; init; } = "My.Resources.Resources";

  internal IEnumerable<VbTypeSymbol> Modules => this.Types.Values.Where(t => t.IsModule);

  /// <summary>Records every type, member, handler and designer field of the files.</summary>
  internal void Bind() {
    foreach (var file in this.Files)
      this.Declare(file);
    this.PromoteModules();
    foreach (var type in this.Types.Values)
      this.ResolveBase(type);
  }

  /// <summary>Types nested in modules under the name Visual Basic reaches them by, without the module: <c>Root.Color</c> for <c>Root.Enums.Color</c>.</summary>
  private readonly Dictionary<string, VbTypeSymbol> _moduleTypes = new(StringComparer.OrdinalIgnoreCase);
  private readonly Dictionary<string, VbMemberSymbol> _moduleMembers = new(StringComparer.OrdinalIgnoreCase);

  private void PromoteModules() {
    foreach (var type in this.Types.Values) {
      var module = type;
      while (module.Container is { } outer)
        module = outer;
      if (!module.IsModule)
        continue;
      if (module != type) {
        if (!type.Parts.Any(p => p.Declaration.Has("Private")))
          _moduleTypes.TryAdd((module.Namespace.Length > 0 ? module.Namespace + "." : "") + type.FullName[(module.FullName.Length + 1)..], type);
        continue;
      }
      foreach (var member in module.Members.Values)
        if (member is { Kind: not VbMemberKind.Type, IsPrivate: false })
          _moduleMembers.TryAdd((module.Namespace.Length > 0 ? module.Namespace + "." : "") + member.Name, member);
    }
  }

  private VbTypeSymbol? TypeNamed(string name) => this.Types.GetValueOrDefault(name) ?? _moduleTypes.GetValueOrDefault(name);

  private void AddNamespace(string ns) {
    var parts = ns.Split('.');
    for (var i = 1; i <= parts.Length; ++i) {
      var name = string.Join('.', parts[..i]);
      this.Namespaces.TryAdd(name, name);
    }
  }

  internal string NamespaceOf(string? outer, VbNamedType name) {
    var dotted = name.Dotted;
    if (name.Global)
      return dotted;
    return string.IsNullOrEmpty(outer) ? dotted : outer + "." + dotted;
  }

  private void Declare(VbFile file) {
    var options = this.Options;
    foreach (var member in file.Tree.Root.Members)
      switch (member) {
        case VbOption option:
          options = Apply(options, option);
          break;
        case VbImports imports:
          foreach (var clause in imports.Clauses)
            if (clause.Target is VbNamedType target) {
              if (clause.Alias is { } alias)
                file.Aliases[alias] = target.Dotted;
              else
                file.Imports.Add(target.Dotted);
            }
          break;
      }
    file.Options = options;
    if (this.RootNamespace.Length > 0)
      this.AddNamespace(this.RootNamespace);
    this.DeclareMembers(file, file.Tree.Root.Members, this.RootNamespace, null);
  }

  internal static VbOptions Apply(VbOptions options, VbOption option) {
    var on = option.Value is null || option.Value.Equals("On", StringComparison.OrdinalIgnoreCase);
    return option.Name.ToUpperInvariant() switch {
      "STRICT" => options with { Strict = on },
      "EXPLICIT" => options with { Explicit = on },
      "INFER" => options with { Infer = on },
      "COMPARE" => options with { CompareText = option.Value?.Equals("Text", StringComparison.OrdinalIgnoreCase) == true },
      _ => options,
    };
  }

  private void DeclareMembers(VbFile file, IEnumerable<VbDeclaration> members, string ns, VbTypeSymbol? container) {
    foreach (var member in members)
      switch (member) {
        case VbNamespace block: {
          var inner = this.NamespaceOf(ns, block.Name);
          this.AddNamespace(inner);
          this.DeclareMembers(file, block.Members, inner, null);
          break;
        }
        case VbTypeBlock block: {
          var type = this.TypeSymbol(block.Identifier, block.Kind, ns, container);
          type.Parts.Add((file, block));
          if (block.TypeParameters.Count > 0)
            type.TypeParameters = [.. block.TypeParameters];
          foreach (var inherits in block.Inherits)
            type.BaseTypes.Add((file, inherits));
          if (block.Attributes.SelectMany(a => a.Attributes).Any(a => LastName(a.Name) is "DesignerGenerated" or "DesignerGeneratedAttribute"))
            type.DesignerGenerated = true;
          container?.Members.TryAdd(type.Name, new(type.Name, VbMemberKind.Type, container) { NestedType = type });
          this.DeclareTypeMembers(file, type, block);
          this.DeclareMembers(file, block.Members, ns, type);
          break;
        }
        case VbEnumBlock block: {
          var type = this.TypeSymbol(block.Name.Identifier!, "Enum", ns, container);
          type.Parts.Add((file, block));
          container?.Members.TryAdd(type.Name, new(type.Name, VbMemberKind.Type, container) { NestedType = type });
          foreach (var item in block.Members)
            type.Members.TryAdd(Identifier(item.Name), new(Identifier(item.Name), VbMemberKind.EnumMember, type) { IsShared = true, IsConst = true });
          break;
        }
        case VbDelegate block: {
          var type = this.TypeSymbol(block.Name.Identifier!, "Delegate", ns, container);
          type.Parts.Add((file, block));
          container?.Members.TryAdd(type.Name, new(type.Name, VbMemberKind.Type, container) { NestedType = type });
          break;
        }
      }
  }

  private VbTypeSymbol TypeSymbol(string name, string kind, string ns, VbTypeSymbol? container) {
    var full = (container?.FullName ?? ns) is { Length: > 0 } outer ? outer + "." + name : name;
    if (!this.Types.TryGetValue(full, out var type)) {
      type = new(name, kind, ns, container);
      this.Types[full] = type;
    }
    return type;
  }

  internal static string Identifier(VbToken token) => token.Identifier ?? token.Keyword ?? token.Text;

  internal static string LastName(VbType type) => type switch {
    VbNamedType named => Identifier(named.Parts[^1].Name),
    VbPredefinedType predefined => predefined.Keyword,
    _ => "",
  };

  private void DeclareTypeMembers(VbFile file, VbTypeSymbol type, VbTypeBlock block) {
    var module = block.Kind == "Module";
    foreach (var member in block.Members) {
      var shared = module || member.Has("Shared") || member.Has("Const");
      switch (member) {
        case VbField field:
          foreach (var declarator in field.Declarators)
            foreach (var name in declarator.Names) {
              var symbol = Add(name.Identifier, VbMemberKind.Field);
              symbol.IsShared = shared;
              symbol.IsConst = field.Has("Const");
              symbol.WithEvents |= field.Has("WithEvents");
              symbol.IsPrivate = module && !field.Has("Public") && !field.Has("Friend");
              symbol.Type = declarator.Type ?? (declarator.Value as VbNew)?.Type;
              symbol.Arrays = name.Arrays;
            }
          break;
        case VbMethod method when method.Kind == VbMethodKind.Constructor:
          if (method.Has("Shared"))
            type.HasSharedConstructor = true;
          else
            type.HasConstructor = true;
          break;
        case VbMethod method: {
          var symbol = Add(method.Identifier, VbMemberKind.Method);
          symbol.IsShared = shared;
          symbol.IsPrivate = method.Has("Private") && (symbol.IsPrivate || symbol.Overloads.Count == 0);
          symbol.Overloads.Add(method);
          symbol.Type = method.ReturnType;
          foreach (var item in method.Handles)
            type.Handlers.Add((method, item));
          if (method.Identifier.Equals("InitializeComponent", StringComparison.OrdinalIgnoreCase) && method.Body is { } body)
            foreach (var statement in body.OfType<VbAssignment>())
              if (statement.Value is VbNew && FieldName(statement.Target) is { } created)
                type.DesignerFields.Add(created);
          break;
        }
        case VbProperty property: {
          var symbol = Add(property.Identifier, VbMemberKind.Property);
          symbol.IsShared = shared;
          symbol.Property = property;
          symbol.IsPrivate = property.Has("Private");
          symbol.Type = property.Type;
          symbol.IsDefault = property.Has("Default");
          break;
        }
        case VbEvent @event: {
          var symbol = Add(@event.Identifier, VbMemberKind.Event);
          symbol.IsShared = shared;
          symbol.Event = @event;
          symbol.Type = @event.Type;
          break;
        }
      }
    }

    VbMemberSymbol Add(string name, VbMemberKind kind) {
      if (!type.Members.TryGetValue(name, out var symbol))
        type.Members[name] = symbol = new(name, kind, type);
      return symbol;
    }
  }

  /// <summary>The field an assignment target names: <c>x</c> or <c>Me.x</c>.</summary>
  internal static string? FieldName(VbExpression target) => target switch {
    VbName name => name.Identifier,
    VbMemberAccess { Target: VbKeywordExpression { Keyword: "Me" or "MyClass" }, Operator: "." } access => access.Identifier,
    _ => null,
  };

  private void ResolveBase(VbTypeSymbol type) {
    foreach (var (file, inherits) in type.BaseTypes) {
      if (this.ResolveType(inherits, file, type.Container, type.Namespace) is { } symbol && symbol != type) {
        type.BaseSymbol = symbol;
        return;
      }
      type.ExternalBase = LastName(inherits);
      return;
    }
  }

  /// <summary>
  /// The project type a VB type name denotes from the given place: nested types of the enclosing types, then
  /// the enclosing namespaces from the innermost, then the file's and project's imports. Null for an external type.
  /// </summary>
  internal VbTypeSymbol? ResolveType(VbType type, VbFile? file, VbTypeSymbol? container, string ns) {
    if (type is not VbNamedType named)
      return null;
    var parts = named.Parts.Select(p => Identifier(p.Name)).ToArray();
    if (named.Global)
      return this.Types.GetValueOrDefault(string.Join('.', parts));
    return this.ResolveDotted(parts, file, container, ns);
  }

  internal VbTypeSymbol? ResolveDotted(IReadOnlyList<string> parts, VbFile? file, VbTypeSymbol? container, string ns) {
    // The first segment: a nested type of an enclosing type or of one of its bases.
    for (var outer = container; outer is not null; outer = outer.Container)
      for (var type = outer; type is not null; type = type.BaseSymbol)
        if (type.Members.TryGetValue(parts[0], out var member) && member.NestedType is { } nested)
          return this.Descend(nested, parts, 1);

    foreach (var prefix in this.Prefixes(file, ns)) {
      var candidate = prefix.Length == 0 ? string.Join('.', parts) : prefix + "." + string.Join('.', parts);
      if (this.TypeNamed(candidate) is { } found)
        return found;
    }
    if (file is not null && file.Aliases.TryGetValue(parts[0], out var aliased)) {
      var candidate = aliased + (parts.Count > 1 ? "." + string.Join('.', parts.Skip(1)) : "");
      if (this.TypeNamed(candidate) is { } found)
        return found;
    }
    return null;
  }

  private VbTypeSymbol? Descend(VbTypeSymbol type, IReadOnlyList<string> parts, int index) {
    for (; index < parts.Count; ++index) {
      if (!type.Members.TryGetValue(parts[index], out var member) || member.NestedType is not { } nested)
        return null;
      type = nested;
    }
    return type;
  }

  /// <summary>The namespaces a simple name is looked up in: the enclosing ones from the innermost, the root, the imports.</summary>
  internal IEnumerable<string> Prefixes(VbFile? file, string ns) {
    for (var current = ns; ; ) {
      yield return current;
      if (current.Length == 0)
        break;
      var dot = current.LastIndexOf('.');
      current = dot < 0 ? "" : current[..dot];
    }
    if (file is not null)
      foreach (var import in file.Imports)
        yield return import;
    foreach (var import in this.ProjectImports)
      yield return import;
    if (this.RootNamespace.Length > 0)
      foreach (var import in (file?.Imports ?? []).Concat(this.ProjectImports))
        yield return this.RootNamespace + "." + import;
  }

  /// <summary>
  /// The module member Visual Basic promotes to the namespace of its module, looked up from an enclosing or imported
  /// namespace; a type of the namespace comes before a module's member of the same name.
  /// </summary>
  internal VbMemberSymbol? ModuleMember(string name, VbFile? file, string ns) {
    foreach (var prefix in this.Prefixes(file, ns)) {
      var candidate = prefix.Length == 0 ? name : prefix + "." + name;
      if (this.TypeNamed(candidate) is not null)
        return null;
      if (_moduleMembers.TryGetValue(candidate, out var member))
        return member;
    }
    return null;
  }

  /// <summary>The module of exactly namespace <paramref name="ns"/> that declares <paramref name="name"/>.</summary>
  internal VbMemberSymbol? ModuleMemberIn(string ns, string name) {
    foreach (var module in this.Modules)
      if (module.Container is null && module.Namespace.Equals(ns, StringComparison.OrdinalIgnoreCase) && module.Members.TryGetValue(name, out var member))
        return member;
    return null;
  }

  /// <summary>The canonical spelling of a namespace this project declares, from the given place.</summary>
  internal string? ResolveNamespace(IReadOnlyList<string> parts, VbFile? file, string ns) {
    var dotted = string.Join('.', parts);
    foreach (var prefix in this.Prefixes(file, ns)) {
      var candidate = prefix.Length == 0 ? dotted : prefix + "." + dotted;
      if (this.Namespaces.TryGetValue(candidate, out var found))
        return found;
    }
    return null;
  }
}
