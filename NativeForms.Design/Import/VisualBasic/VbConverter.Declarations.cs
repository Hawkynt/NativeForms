namespace Hawkynt.NativeForms.Design.VisualBasic;

internal sealed partial class VbConverter {
  private static readonly HashSet<string> DroppedAttributes = new(StringComparer.OrdinalIgnoreCase) {
    "DesignerGenerated", "DesignerGeneratedAttribute", "StandardModule", "StandardModuleAttribute", "HideModuleName", "HideModuleNameAttribute",
    "OptionText", "OptionTextAttribute",
    // An extension method is a C# "this" parameter; C# rejects the attribute itself (CS1112).
    "Extension", "ExtensionAttribute",
  };

  private void Declaration(VbDeclaration declaration) {
    switch (declaration) {
      case VbTypeBlock block:
        this.TypeBlock(block);
        break;
      case VbEnumBlock block:
        this.EnumBlock(block);
        break;
      case VbDelegate block:
        this.Before(block);
        this.Attributes(block.Attributes);
        _w.Line(this.Access(block, VbMemberContext.Type) + "delegate " + (block.IsFunction ? this.TypeName(block.ReturnType, "object") : "void") + " "
          + CSharpWriter.Name(VbProjectModel.Identifier(block.Name)) + this.TypeParameterList(block.TypeParameters)
          + "(" + this.ParameterList(block.Parameters) + ")" + this.Constraints(block.TypeParameters) + ";");
        this.After(block);
        break;
      case VbField field:
        this.Field(field);
        break;
      case VbMethod method:
        this.Method(method);
        break;
      case VbProperty property:
        this.Property(property);
        break;
      case VbEvent @event:
        this.Event(@event);
        break;
      case VbAttributesStatement statement:
        this.Before(statement);
        foreach (var list in statement.Attributes)
          _w.Line(this.AttributeList(list, list.Target?.ToLowerInvariant()));
        this.After(statement);
        break;
      case VbUnsupportedDeclaration unsupported:
        this.Before(unsupported);
        this.KeepOriginal(unsupported, "Declaration", "This declaration could not be read.");
        break;
      default:
        this.Before(declaration);
        this.KeepOriginal(declaration, declaration.GetType().Name[2..], "This declaration is not converted.");
        break;
    }
  }

  private enum VbMemberContext { Type, Field, Member, Constructor }

  /// <summary>The C# accessibility of a declaration, with VB's defaults where it names none.</summary>
  private string Access(VbDeclaration declaration, VbMemberContext context) {
    var m = declaration.Modifiers;
    bool Has(string modifier) => m.Contains(modifier);
    if (_type?.Kind == "Interface" && context != VbMemberContext.Type)
      return "";
    var access = Has("Protected") && Has("Friend") ? "protected internal"
      : Has("Private") && Has("Protected") ? "private protected"
      : Has("Public") ? "public" : Has("Private") ? "private" : Has("Protected") ? "protected" : Has("Friend") ? "internal" : null;
    if (access is not null)
      return access + " ";
    return context switch {
      // A top-level type is Friend; a nested one Public. A partial type takes its accessibility from the part that names one.
      VbMemberContext.Type => _type is null ? (this.CurrentTypeIsPartial(declaration) ? "" : "internal ") : "public ",
      // Dim fields are Private in classes and modules, Public in structures.
      VbMemberContext.Field => _type?.Kind == "Structure" ? "public " : "private ",
      _ => "public ",
    };
  }

  private bool CurrentTypeIsPartial(VbDeclaration declaration)
    => declaration is VbTypeBlock block && this.SymbolOf(block) is { IsPartial: true };

  private VbTypeSymbol? SymbolOf(VbTypeBlock block) {
    var full = (_type?.FullName ?? _ns) is { Length: > 0 } outer ? outer + "." + block.Identifier : block.Identifier;
    return _project.Types.GetValueOrDefault(full);
  }

  private void Attributes(IReadOnlyList<VbAttributeList> lists, string? target = null) {
    foreach (var list in lists)
      if (this.AttributeList(list, target) is { Length: > 0 } text)
        _w.Line(text);
  }

  private string AttributeList(VbAttributeList list, string? target) {
    var attributes = list.Attributes.Where(a => !DroppedAttributes.Contains(VbProjectModel.LastName(a.Name))).ToList();
    if (attributes.Count == 0)
      return "";
    var items = attributes.Select(a => {
      var name = this.TypeName(a.Name);
      if (a.Arguments.Count == 0)
        return name;
      var args = a.Arguments.Select(arg => arg.Name is null ? this.Expr(arg.Value!).Text
        : VbProjectModel.Identifier(arg.Name) + " = " + this.Expr(arg.Value!).Text);
      return name + "(" + string.Join(", ", args) + ")";
    });
    return "[" + (target is null ? "" : target + ": ") + string.Join(", ", items) + "]";
  }

  private string TypeParameterList(IReadOnlyList<VbTypeParameter> parameters)
    => parameters.Count == 0 ? "" : "<" + string.Join(", ", parameters.Select(p => (p.Variance is null ? "" : p.Variance.ToLowerInvariant() + " ") + CSharpWriter.Name(p.Identifier))) + ">";

  private string Constraints(IReadOnlyList<VbTypeParameter> parameters) {
    var clauses = new List<string>();
    foreach (var parameter in parameters) {
      var items = new List<string>();
      if (parameter.SpecialConstraints.Contains("Class"))
        items.Add("class");
      if (parameter.SpecialConstraints.Contains("Structure"))
        items.Add("struct");
      items.AddRange(parameter.Constraints.Where(c => c is not null).Select(c => this.TypeName(c!)));
      if (parameter.SpecialConstraints.Contains("New") && !parameter.SpecialConstraints.Contains("Structure"))
        items.Add("new()");
      if (items.Count > 0)
        clauses.Add(" where " + CSharpWriter.Name(parameter.Identifier) + " : " + string.Join(", ", items));
    }
    return string.Concat(clauses);
  }

  // ---- Types -------------------------------------------------------------------------------------------------

  /// <summary>Whether a P/Invoke is in the type or a nested one; a LibraryImport and the types around it are partial.</summary>
  private static bool HoldsPlatformInvoke(VbTypeBlock block)
    => block.Members.Any(m => m is VbMethod { Kind: VbMethodKind.Declare } || m is VbMethod method && DllImportOf(method) is not null
      || m is VbTypeBlock nested && HoldsPlatformInvoke(nested));

  private void TypeBlock(VbTypeBlock block) {
    this.Before(block);
    var symbol = this.SymbolOf(block);
    var outerType = _type;
    var keyword = block.Kind switch { "Module" => "static class", "Structure" => "struct", "Interface" => "interface", _ => "class" };
    var modifiers = this.Access(block, VbMemberContext.Type);
    if (block.Has("Shadows"))
      modifiers += "new ";
    if (block.Has("MustInherit"))
      modifiers += "abstract ";
    if (block.Has("NotInheritable") && block.Kind == "Class")
      modifiers += "sealed ";
    if (block.Has("Partial") || symbol?.IsPartial == true || HoldsPlatformInvoke(block)) {
      if (block.Kind == "Module")
        keyword = "static partial class";
      else
        modifiers += "partial ";
    }
    if (block.Kind == "Module" && outerType is not null)
      this.Report(block, "Module " + block.Identifier, MigrationOutcome.NeedsAttention, "A module inside a type became a nested static class.");

    _type = symbol;
    var bases = new List<string>();
    bases.AddRange(block.Inherits.Select(t => this.TypeName(t)));
    bases.AddRange(block.Implements.Select(t => this.TypeName(t)));
    this.Attributes(block.Attributes);
    var header = modifiers + keyword + " " + CSharpWriter.Name(block.Identifier) + this.TypeParameterList(block.TypeParameters)
      + (bases.Count > 0 ? " : " + string.Join(", ", bases) : "") + this.Constraints(block.TypeParameters);
    _w.Open(header);
    _lastLine = _tree.Tokens[block.First].Line;
    var used = new HashSet<string>(_usedNames, StringComparer.Ordinal);
    _usedNames.Clear();
    if (symbol is not null)
      this.GeneratedMembers(block, symbol);
    this.Members(block.Members);
    this.Flush(_tree.Tokens[block.Last].Start);
    _w.Close();
    _usedNames.Clear();
    _usedNames.UnionWith(used);
    _type = outerType;
    _lastLine = _tree.Tokens[block.Last].Line;
  }

  private static bool HasInitializeComponent(VbTypeBlock block)
    => block.Members.OfType<VbMethod>().Any(m => m.Identifier.Equals("InitializeComponent", StringComparison.OrdinalIgnoreCase));

  private bool TypeHasInitializeComponent(VbTypeSymbol symbol) => symbol.Members.TryGetValue("InitializeComponent", out var member) && member.Kind == VbMemberKind.Method;

  /// <summary>The fields with <c>WithEvents</c> that <c>Handles</c> clauses use and the designer does not create.</summary>
  private static IEnumerable<VbMemberSymbol> EventFields(VbTypeSymbol symbol)
    => symbol.Members.Values.Where(m => m.Kind == VbMemberKind.Field && m.WithEvents && !symbol.DesignerFields.Contains(m.Name)
      && symbol.Handlers.Any(h => h.Item.Path.Count > 1 && h.Item.Container.Equals(m.Name, StringComparison.OrdinalIgnoreCase)));

  /// <summary>
  /// Members C# needs that VB generates: the designer constructor calling <c>InitializeComponent</c>, the default
  /// instance of a form, and the constructor that wires <c>Handles</c> clauses of a class without a designer.
  /// They go into the part without <c>InitializeComponent</c>, the code-behind of a form.
  /// </summary>
  private void GeneratedMembers(VbTypeBlock block, VbTypeSymbol symbol) {
    var codePart = symbol.Parts.Count == 1 || !HasInitializeComponent(block) && symbol.Parts.FindIndex(p => p.Declaration == block) == symbol.Parts.FindIndex(p => p.Declaration is VbTypeBlock b && !HasInitializeComponent(b));
    if (!codePart)
      return;
    var initialize = this.TypeHasInitializeComponent(symbol);
    var statements = this.InstanceInitialization(symbol, initialize);
    var needsConstructor = !symbol.HasConstructor && symbol.Kind is "Class" or "Structure" && (symbol.DesignerGenerated && initialize || statements.Count > 0);
    if (needsConstructor) {
      _w.Open("public " + CSharpWriter.Name(symbol.Name) + "()");
      foreach (var statement in statements)
        _w.Line(statement);
      if (symbol.DesignerGenerated && initialize)
        _w.Line("InitializeComponent();");
      _w.Close();
      _w.BlankLine();
      if (_report is not null && symbol.DesignerGenerated && initialize)
        this.Report(block, symbol.Name + "()", MigrationOutcome.Adjusted, "Added the constructor that calls InitializeComponent, which Visual Basic generates for designer types.");
    }
    var shared = this.SharedInitialization(symbol);
    if (shared.Count > 0 && !symbol.HasSharedConstructor) {
      _w.Open("static " + CSharpWriter.Name(symbol.Name) + "()");
      foreach (var statement in shared)
        _w.Line(statement);
      _w.Close();
      _w.BlankLine();
    }
    if (symbol.UsesDefaultInstance && symbol.IsForm)
      this.DefaultInstance(block, symbol);
  }

  /// <summary>The statements VB runs in every instance constructor before its body: <c>WithEvents … As New</c> fields and <c>Handles Me.X</c> wiring.</summary>
  private List<string> InstanceInitialization(VbTypeSymbol symbol, bool designer) {
    var statements = new List<string>();
    var events = EventFields(symbol).Where(f => !f.IsShared).ToList();
    foreach (var (_, declaration) in symbol.Parts)
      foreach (var field in (declaration as VbTypeBlock)?.Members.OfType<VbField>() ?? [])
        foreach (var declarator in field.Declarators)
          foreach (var name in declarator.Names)
            if (events.FirstOrDefault(e => field.Has("WithEvents") && e.Name.Equals(name.Identifier, StringComparison.OrdinalIgnoreCase)) is { } @event) {
              if (declarator.Value is { } value)
                statements.Add(CSharpWriter.Name(@event.Name) + " = " + this.Expr(value).Text + ";");
            } else if (this.NeedsInstance(symbol, field, declarator) && this.InitialValue(declarator, name) is { } initial)
              statements.Add("this." + CSharpWriter.Name(name.Identifier) + " = " + initial + ";");
    if (!designer)
      foreach (var (method, item) in symbol.Handlers)
        if (item.Path.Count == 2 && item.Container is "Me" or "MyBase" or "MyClass" && !method.Has("Shared"))
          statements.Add("this." + CSharpWriter.Name(this.EventName(symbol, item)) + " += " + this.HandlerExpression(symbol, method, "this.") + ";");
    return statements;
  }

  /// <summary>
  /// Whether an initializer reads the instance, which C# allows only in a constructor: Visual Basic runs the
  /// initializers there, after the base class's constructor. Not where a constructor's parameter would hide a name.
  /// </summary>
  private bool NeedsInstance(VbTypeSymbol symbol, VbField field, VbDeclarator declarator) {
    if (symbol.Kind != "Class" || field.Has("Shared") || field.Has("Const"))
      return false;
    var sources = declarator.Names.SelectMany(n => n.Arrays).SelectMany(a => a.Bounds ?? []).SelectMany(b => new VbExpression?[] { b.LowerBound, b.Value }).Append(declarator.Value).OfType<VbExpression>().ToList();
    var nodes = sources.SelectMany(VbWalker.DescendantsAndSelf).ToList();
    if (!this.ReadsInstance(symbol, sources))
      return false;
    return !ConstructorsOf(symbol).SelectMany(c => c.Parameters).Any(p => nodes.OfType<VbName>().Any(n => n.Identifier.Equals(p.Name.Identifier, StringComparison.OrdinalIgnoreCase)));
  }

  private bool ReadsInstance(VbTypeSymbol symbol, IEnumerable<VbExpression> expressions)
    => !symbol.IsModule && expressions.SelectMany(VbWalker.DescendantsAndSelf).Any(n => n is VbKeywordExpression { Keyword: "Me" or "MyBase" or "MyClass" }
      || n is VbName name && this.FindLocal(name.Identifier) is null && symbol.Find(name.Identifier) is { IsShared: false, IsConst: false, Kind: VbMemberKind.Field or VbMemberKind.Property or VbMemberKind.Method });

  private string? InitialValue(VbDeclarator declarator, VbModifiedName name) {
    if (name.Arrays.Count > 0 && name.Arrays[0].Bounds is { } bounds && declarator.Value is null)
      return this.ArrayAllocation(declarator.Type is null ? TypeCharacter(name.Name.TypeCharacter) ?? "object" : this.TypeName(declarator.Type), bounds, name.Arrays);
    return declarator.Value is { } value ? this.Initializer(value, this.DeclaredType(declarator, name)) : null;
  }

  private List<string> SharedInitialization(VbTypeSymbol symbol) {
    var statements = new List<string>();
    foreach (var field in EventFields(symbol).Where(f => f.IsShared))
      if (this.WithEventsInitializer(symbol, field) is { } value)
        statements.Add(CSharpWriter.Name(field.Name) + " = " + value + ";");
    return statements;
  }

  private string? WithEventsInitializer(VbTypeSymbol symbol, VbMemberSymbol field) {
    foreach (var (_, declaration) in symbol.Parts)
      if (declaration is VbTypeBlock block)
        foreach (var f in block.Members.OfType<VbField>())
          foreach (var declarator in f.Declarators)
            if (declarator.Names.Any(n => n.Identifier.Equals(field.Name, StringComparison.OrdinalIgnoreCase)) && declarator.Value is { } value)
              return this.Expr(value).Text;
    return null;
  }

  /// <summary>Where a <c>Handles</c> clause's subscription went, for the report.</summary>
  private string HandlesTarget(VbTypeSymbol symbol, VbHandlesItem item) {
    var designer = this.TypeHasInitializeComponent(symbol);
    if (item.Container is "Me" or "MyBase" or "MyClass")
      return designer ? "The Handles clause became an event subscription in InitializeComponent." : "The Handles clause became an event subscription in the constructor.";
    if (designer && symbol.DesignerFields.Contains(item.Container))
      return "The Handles clause became an event subscription in InitializeComponent.";
    return "The Handles clause became an event subscription in the property that wraps the WithEvents field.";
  }

  private string EventName(VbTypeSymbol symbol, VbHandlesItem item) {
    var name = item.Event;
    if (item.Path.Count == 2 && item.Container is "Me" or "MyBase" or "MyClass" && symbol.Find(name) is { Kind: VbMemberKind.Event } own)
      return own.Name;
    return name;
  }

  /// <summary>
  /// The handler of a <c>Handles</c> clause: the method group, or for a handler without parameters (VB's relaxed
  /// delegates) an anonymous method that takes any.
  /// </summary>
  private string HandlerExpression(VbTypeSymbol symbol, VbMethod method, string qualifier) {
    var name = CSharpWriter.Name(method.Identifier);
    if (method.Parameters.Count == 0)
      return "delegate { " + (method.Has("Shared") ? "" : qualifier) + name + "(); }";
    return (method.Has("Shared") ? "" : qualifier) + name;
  }

  private void DefaultInstance(VbTypeBlock block, VbTypeSymbol symbol) {
    var name = CSharpWriter.Name(symbol.Name);
    var field = "_defaultInstance";
    _w.Line("private static " + name + " " + field + ";");
    _w.BlankLine();
    _w.Line("/// <summary>The instance Visual Basic code reaches as <c>" + symbol.Name + "</c> or <c>My.Forms." + symbol.Name + "</c>; a new one after it was closed.</summary>");
    _w.Open("public static " + name + " Default");
    _w.Open("get");
    _w.Open("if (" + field + " == null || " + field + ".IsDisposed)");
    _w.Line(field + " = new " + name + "();");
    _w.Close();
    _w.Line("return " + field + ";");
    _w.Close();
    _w.Close();
    _w.BlankLine();
    this.Report(block, symbol.Name + ".Default", MigrationOutcome.Adjusted, "The form's default instance became the static Default property.");
  }

  private void EnumBlock(VbEnumBlock block) {
    this.Before(block);
    this.Attributes(block.Attributes);
    var underlying = block.Underlying is null ? "" : " : " + this.TypeName(block.Underlying);
    _w.Open(this.Access(block, VbMemberContext.Type) + (block.Has("Shadows") ? "new " : "") + "enum " + CSharpWriter.Name(VbProjectModel.Identifier(block.Name)) + underlying);
    _lastLine = _tree.Tokens[block.First].Line;
    var outer = _type;
    _type = _project.Types.GetValueOrDefault(((_type?.FullName ?? _ns) is { Length: > 0 } o ? o + "." : "") + VbProjectModel.Identifier(block.Name));
    foreach (var member in block.Members) {
      this.Flush(member.Name.Start);
      this.Gap(member.Line);
      foreach (var list in member.Attributes)
        if (this.AttributeList(list, null) is { Length: > 0 } attribute)
          _w.Line(attribute);
      _w.Line(CSharpWriter.Name(VbProjectModel.Identifier(member.Name)) + (member.Value is null ? "" : " = " + this.Expr(member.Value).Text) + ",");
      this.TrailingComment(member.Line);
      _lastLine = member.Line;
    }
    _type = outer;
    this.Flush(_tree.Tokens[block.Last].Start);
    _w.Close();
    _lastLine = _tree.Tokens[block.Last].Line;
  }

  // ---- Fields --------------------------------------------------------------------------------------------------

  private void Field(VbField field) {
    this.Before(field);
    this.Attributes(field.Attributes);
    var isConst = field.Has("Const");
    var shared = (field.Has("Shared") || _type?.IsModule == true) && !isConst;
    var modifiers = this.Access(field, VbMemberContext.Field) + (field.Has("Shadows") ? "new " : "") + (isConst ? "const " : shared ? "static " : "")
      + (field.Has("ReadOnly") ? "readonly " : "");
    foreach (var declarator in field.Declarators) {
      if (field.Has("WithEvents") && _type is not null && declarator.Names.Any(n => EventFields(_type).Any(f => f.Name.Equals(n.Identifier, StringComparison.OrdinalIgnoreCase)))) {
        foreach (var name in declarator.Names)
          this.WithEventsProperty(field, declarator, name, shared);
        continue;
      }
      if (_type is not null && field.Has("WithEvents") && _report is not null && declarator.Names.Any(n => !_type.DesignerFields.Contains(n.Identifier))
          && !_type.Handlers.Any(h => declarator.Names.Any(n => n.Identifier.Equals(h.Item.Container, StringComparison.OrdinalIgnoreCase))))
        this.Report(field, "WithEvents", MigrationOutcome.Adjusted, "No Handles clause uses this field; it became a plain field.");
      _w.Line(modifiers + this.Declarator(declarator, isConst, local: false, initialized: _type is null || !this.NeedsInstance(_type, field, declarator), modifiers) + ";");
    }
    this.After(field);
  }

  /// <summary>
  /// A <c>WithEvents</c> field that <c>Handles</c> clauses use: a property that moves the subscriptions when the
  /// field changes, as VB generates it.
  /// </summary>
  private void WithEventsProperty(VbField field, VbDeclarator declarator, VbModifiedName name, bool shared) {
    var symbol = _type!;
    var member = symbol.Members[name.Identifier];
    var type = this.DeclaredType(declarator, name) ?? "object";
    var property = CSharpWriter.Name(member.Name);
    var backing = this.Fresh("_" + member.Name);
    var modifier = shared ? "static " : "";
    _w.Line("private " + modifier + type + " " + backing + ";");
    _w.BlankLine();
    _w.Open(this.Access(field, VbMemberContext.Field) + modifier + type + " " + property);
    _w.Line("get => " + backing + ";");
    _w.Open("set");
    var handlers = symbol.Handlers.Where(h => h.Item.Path.Count > 1 && h.Item.Container.Equals(member.Name, StringComparison.OrdinalIgnoreCase)).ToList();
    void Wire(string op) {
      _w.Open("if (" + backing + " != null)");
      foreach (var (method, item) in handlers)
        _w.Line(backing + "." + string.Join('.', item.Path.Skip(1).Select(t => CSharpWriter.Name(VbProjectModel.Identifier(t)))) + " " + op + " "
          + this.HandlerExpression(symbol, method, "") + ";");
      _w.Close();
    }
    Wire("-=");
    _w.Line(backing + " = value;");
    Wire("+=");
    _w.Close();
    _w.Close();
    this.Report(field, member.Name, MigrationOutcome.Adjusted, "The WithEvents field became a property that moves its Handles subscriptions when it changes.");
  }

  /// <summary>The C# type of a declared name: its <c>As</c> type, array levels and type character.</summary>
  private string? DeclaredType(VbDeclarator declarator, VbModifiedName name) {
    string? element = declarator.Type is null ? TypeCharacter(name.Name.TypeCharacter) : this.TypeName(declarator.Type);
    if (element is null)
      return null;
    if (name.Nullable)
      element += "?";
    foreach (var level in name.Arrays)
      element += "[" + new string(',', level.Rank - 1) + "]";
    return element;
  }

  private static string? TypeCharacter(string? character) => character switch {
    "%" => "int", "&" => "long", "@" => "decimal", "!" => "float", "#" => "double", "$" => "string", _ => null,
  };

  /// <summary>One declarator as C#: <c>int a = 5</c>, <c>int[] a = new int[6]</c>, or several names that share a type.</summary>
  private string Declarator(VbDeclarator declarator, bool isConst, bool local, bool initialized = true, string modifiers = "") {
    var parts = new List<string>();
    string? sharedType = null;
    foreach (var name in declarator.Names) {
      var type = this.DeclaredType(declarator, name);
      var value = initialized ? this.InitialValue(declarator, name) : null;
      if (type is null) {
        if (local && _file.Options.Infer && value is not null && !isConst && declarator.Value is not VbLiteral { Token.Keyword: "Nothing" })
          type = "var";
        else if (isConst && declarator.Value is not null)
          type = this.InferType(declarator.Value) ?? "object";
        else
          type = "object";
      }
      sharedType ??= type;
      if (local) {
        var known = type != "var" ? type : declarator.Value is null ? null : this.InferType(declarator.Value);
        this.Declare(name.Identifier, known, name.Arrays.Count > 0 || known?.EndsWith(']') == true,
          name.Arrays.Count > 0 ? this.TypeName(declarator.Type, "object") : known?.EndsWith(']') == true ? known[..known.LastIndexOf('[')] : null);
      }
      parts.Add(CSharpWriter.Name(name.Identifier) + (value is null ? "" : " = " + value));
    }
    // C# shares a type across names only if all have the same one.
    var types = declarator.Names.Select(n => this.DeclaredType(declarator, n) ?? sharedType).Distinct().Count();
    if (types == 1)
      return sharedType + " " + string.Join(", ", parts);
    return string.Join("; " + modifiers, declarator.Names.Select((n, i) => (this.DeclaredType(declarator, n) ?? sharedType) + " " + parts[i]));
  }

  private string Initializer(VbExpression value, string? type) {
    if (value is VbCollectionLiteral literal && type is not null && type.EndsWith(']'))
      return this.ArrayInitializer(literal, type);
    if (value is VbLiteral { Token.Keyword: "Nothing" })
      return type is null || IsReferenceTypeName(type) ? "null" : "default";
    return this.Converted(value, type).Text;
  }

  /// <summary><c>new int[6]</c> for VB's <c>(5)</c>: VB declares upper bounds, C# lengths.</summary>
  private string ArrayAllocation(string element, IReadOnlyList<VbArgument> bounds, IReadOnlyList<VbArraySuffix> levels) {
    var lengths = string.Join(", ", bounds.Select(b => this.Length(b)));
    var rest = string.Concat(levels.Skip(1).Select(l => "[" + new string(',', l.Rank - 1) + "]"));
    return "new " + element + "[" + lengths + "]" + rest;
  }

  /// <summary>The length of an array dimension whose VB upper bound (or <c>lower To upper</c>) is given.</summary>
  private string Length(VbArgument bound) {
    if (bound.LowerBound is { } lower && this.Expr(lower).Text != "0")
      throw NotConverted("Array bounds", "Visual Basic .NET allows only 0 as the lower bound of an array (error BC32059), so this line did not compile: "
        + "it is Visual Basic 6 code. Declare the array from 0 and shift its indexes.");
    var upper = bound.Value!;
    if (upper is VbLiteral { Token: { Kind: VbTokenKind.IntegerLiteral, Value: ulong value } })
      return (value + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    if (upper is VbUnary { Operator: "-", Operand: VbLiteral { Token.Value: ulong one } } && one == 1)
      return "0";
    // "n - 1" is the common way to declare n elements.
    if (upper is VbBinary { Operator: "-", Right: VbLiteral { Token: { Kind: VbTokenKind.IntegerLiteral, Value: ulong minus } } } difference) {
      if (minus == 1)
        return this.Expr(difference.Left).At(CsExpr.Additive);
      return this.Expr(difference.Left).At(CsExpr.Additive) + " - " + (minus - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    return this.Expr(upper).At(CsExpr.Additive) + " + 1";
  }

  /// <summary>Whether a C# type is known to be a reference type; for other names <c>default</c> is used and the repair pass refines it.</summary>
  private static bool IsReferenceTypeName(string type) => type is "string" or "object" || type.EndsWith(']');

  // ---- Methods -------------------------------------------------------------------------------------------------

  /// <param name="parameters">The parameters of the method.</param>
  /// <param name="invoke">The P/Invoke the method is, whose parameters get the marshalling the runtime gave them; <see langword="null"/> for other methods.</param>
  /// <param name="library">Whether the P/Invoke became a LibraryImport, which needs the Win32 <c>BOOL</c> of a <c>Boolean</c> spelled out.</param>
  /// <param name="extension">Whether the method is an <c>&lt;Extension&gt;</c> method, whose first parameter becomes a <c>this</c> parameter.</param>
  private string ParameterList(IReadOnlyList<VbParameter> parameters, PlatformInvoke? invoke = null, bool library = false, bool extension = false) {
    var items = new List<string>();
    var required = LastOptionalByRef(parameters);
    foreach (var parameter in parameters) {
      var attributes = string.Concat(parameter.Attributes.Select(a => this.AttributeList(a, null) + " "));
      var type = this.ParameterType(parameter);
      var prefix = parameter.Has("ByRef") ? (parameter.Attributes.SelectMany(a => a.Attributes).Any(a => VbProjectModel.LastName(a.Name) is "Out" or "OutAttribute") ? "out " : "ref ") : "";
      if (prefix == "out ")
        attributes = "";
      var marshalled = parameter.Attributes.SelectMany(a => a.Attributes).Any(a => VbProjectModel.LastName(a.Name) is "MarshalAs" or "MarshalAsAttribute");
      if (invoke is not null && !marshalled) {
        if (library && type == "bool")
          attributes += "[MarshalAs(UnmanagedType.Bool)] ";
        // Visual Basic passes a ByRef String of a Declare as a BSTR, where C# would pass a char**.
        else if (!library && invoke.Declare && type == "string" && prefix.Length > 0)
          attributes += "[MarshalAs(UnmanagedType." + invoke.CharSet switch { "Ansi" => "AnsiBStr", "Unicode" => "BStr", _ => "TBStr" } + ")] ";
      }
      if (parameter.Has("ParamArray"))
        prefix = "params ";
      if (extension && items.Count == 0) {
        // C# passes only a structure's receiver by reference.
        if (prefix == "ref " && (type is "string" or "object" || type.EndsWith(']') || this.ProjectType(type) is { Kind: "Class" or "Module" or "Interface" or "Delegate" } || type.StartsWith("List<", StringComparison.Ordinal) || type.StartsWith("Dictionary<", StringComparison.Ordinal)))
          prefix = "";
        prefix = "this " + prefix;
      }
      var value = parameter.Default is null || items.Count <= required ? "" : " = " + this.DefaultValue(parameter, type);
      items.Add(attributes + prefix + type + " " + CSharpWriter.Name(parameter.Name.Identifier) + value);
    }
    return string.Join(", ", items);
  }

  private string ParameterType(VbParameter parameter) {
    var element = parameter.Type is null ? TypeCharacter(parameter.Name.Name.TypeCharacter) ?? "object" : this.TypeName(parameter.Type);
    if (parameter.Name.Nullable)
      element += "?";
    foreach (var level in parameter.Name.Arrays)
      element += "[" + new string(',', level.Rank - 1) + "]";
    return element;
  }

  private string DefaultValue(VbParameter parameter, string type) {
    if (parameter.Default is VbLiteral { Token.Keyword: "Nothing" })
      return type is "string" or "object" ? "null" : "default";
    if (parameter.Default is VbLiteral { Token.Kind: VbTokenKind.DateLiteral }) {
      this.Report(parameter, parameter.Name.Identifier, MigrationOutcome.NeedsAttention, "C# has no constant dates: the optional date parameter defaults to DateTime.MinValue.");
      return "default";
    }
    return this.Converted(parameter.Default!, type).Text;
  }

  private void DeclareParameters(IReadOnlyList<VbParameter> parameters) {
    foreach (var parameter in parameters) {
      var type = this.ParameterType(parameter);
      this.Declare(parameter.Name.Identifier, type, type.EndsWith(']'), type.EndsWith(']') ? type[..type.LastIndexOf('[')] : null, parameter.Has("ByRef"));
    }
  }

  private string MemberModifiers(VbDeclaration member, VbMemberContext context, bool shared) {
    var m = this.Access(member, context);
    if (_type?.Kind == "Interface")
      return member.Has("Shadows") ? "new " : "";
    if (member.Has("Shadows"))
      m += "new ";
    if (shared)
      m += "static ";
    if (member.Has("MustOverride"))
      m += "abstract ";
    else if (member.Has("Overrides"))
      m += member.Has("NotOverridable") ? "sealed override " : "override ";
    else if (member.Has("Overridable"))
      m += "virtual ";
    if (member.Has("Async"))
      m += "async ";
    return m;
  }

  private void Method(VbMethod method) {
    this.Before(method);
    // A P/Invoke writes its own attributes.
    if (method.Kind == VbMethodKind.Declare) {
      this.Declare(method);
      return;
    }
    if (DllImportOf(method) is { } dllImport) {
      this.DllImportMethod(method, dllImport);
      return;
    }
    var shared = method.Has("Shared") || _type?.IsModule == true;
    this.Attributes(method.Attributes);
    foreach (var list in method.ReturnAttributes)
      if (this.AttributeList(list, "return") is { Length: > 0 } returns)
        _w.Line(returns);
    var name = CSharpWriter.Name(method.Identifier);
    if (_type is { Kind: "Class" } && method is { Kind: VbMethodKind.Sub, Parameters.Count: 0, Body: { } finalizer } && method.Has("Overrides") && name.Equals("Finalize", StringComparison.OrdinalIgnoreCase)) {
      // C# calls the base class's finalizer itself.
      this.Body("~" + CSharpWriter.Name(_type.Name) + "()", [.. finalizer.Where(s => !IsBaseFinalize(s))], new() { Name = method.Identifier }, [], method);
      this.After(method);
      return;
    }
    if (_type is not null)
      foreach (var item in method.Handles)
        this.Report(method, item.Container + "." + item.Event, MigrationOutcome.Adjusted, this.HandlesTarget(_type, item));
    switch (method.Kind) {
      case VbMethodKind.Operator:
        this.Operator(method);
        return;
      case VbMethodKind.Constructor:
        this.Constructor(method, shared);
        return;
    }

    var returnType = method.Kind == VbMethodKind.Function ? this.TypeName(method.ReturnType, TypeCharacter(method.Name.TypeCharacter) ?? "object") : "void";
    if (method.Has("Async") && method.Kind == VbMethodKind.Sub)
      returnType = "void";
    // What Return takes: of an Async Function the value of its task, if that has one.
    var returned = returnType == "void" || method.Has("Async") && returnType.Split('.')[^1] == "Task" ? null
      : method.Has("Async") && returnType.EndsWith('>') && returnType.IndexOf('<') is var open and > 0 ? returnType[(open + 1)..^1] : returnType;
    var modifiers = this.MemberModifiers(method, VbMemberContext.Member, shared);
    var partial = method.Has("Partial") || _type?.Members.GetValueOrDefault(method.Identifier)?.Overloads.Any(o => o != method && o.Has("Partial")) == true;
    if (partial) {
      modifiers = modifiers.Replace("private ", "", StringComparison.Ordinal).Replace("public ", "", StringComparison.Ordinal) + "partial ";
    }
    var signature = returnType + " " + name + this.TypeParameterList(method.TypeParameters) + "(" + this.ParameterList(method.Parameters, extension: IsExtension(method)) + ")" + this.Constraints(method.TypeParameters);

    // Interface members implemented under another name, or privately, become explicit implementations that forward.
    var explicitImplementations = method.Implements.Where(i => !method.Has("Public") || !VbProjectModel.Identifier(i.Parts[^1].Name).Equals(method.Identifier, StringComparison.OrdinalIgnoreCase)).ToList();
    if (method.Body is null || method.Has("Partial") && method.Body.Count == 0) {
      _w.Line(modifiers + signature + ";");
      this.After(method);
      return;
    }

    this.Body(modifiers + signature, method.Body, new() {
      Name = method.Identifier, IsFunction = method.Kind == VbMethodKind.Function && returned is not null, ReturnType = returned, IsShared = shared,
      IsIterator = method.Has("Iterator"),
      InitializeComponent = method.Identifier.Equals("InitializeComponent", StringComparison.OrdinalIgnoreCase) && _type is not null,
    }, method.Parameters, method);
    foreach (var implemented in explicitImplementations)
      this.ForwardImplementation(method, implemented, returnType);
    this.After(method);
  }

  private static bool IsBaseFinalize(VbStatement statement)
    => statement is VbExpressionStatement { Expression: var call }
      && (call is VbInvocation { Arguments.Count: 0 } invocation ? invocation.Target : call) is VbMemberAccess { Target: VbKeywordExpression { Keyword: "MyBase" } } access
      && access.Identifier.Equals("Finalize", StringComparison.OrdinalIgnoreCase);

  private static bool IsExtension(VbMethod method)
    => method.Parameters.Count > 0
       && method.Attributes.SelectMany(l => l.Attributes).Any(a => VbProjectModel.LastName(a.Name) is "Extension" or "ExtensionAttribute");

  private void ForwardImplementation(VbMethod method, VbNamedType implemented, string returnType) {
    var interfaceName = this.TypeName(new VbNamedType(implemented.Parts.Take(implemented.Parts.Count - 1).ToList(), implemented.Global));
    var member = CSharpWriter.Name(VbProjectModel.Identifier(implemented.Parts[^1].Name));
    var args = string.Join(", ", method.Parameters.Select(p => (p.Has("ByRef") ? "ref " : "") + CSharpWriter.Name(p.Name.Identifier)));
    var call = CSharpWriter.Name(method.Identifier) + "(" + args + ")";
    _w.BlankLine();
    _w.Line(returnType + " " + interfaceName + "." + member + "(" + this.ParameterList(method.Parameters) + ") => " + call + ";");
    this.Report(method, method.Identifier, MigrationOutcome.Adjusted, $"Implements {interfaceName}.{member} through an explicit implementation that calls it.");
  }

  /// <summary>A member body with its own scope: parameters, the function value, <c>Static</c> locals and the trailing <c>return</c>.</summary>
  private void Body(string header, IReadOnlyList<VbStatement> body, MethodContext context, IReadOnlyList<VbParameter> parameters, VbNode node,
      string? initializer = null, IReadOnlyList<string>? prologue = null, (string Name, string Type)? value = null) {
    var outerMethod = _method;
    _method = context;
    var outerScopes = _scopes.ToList();
    var outerBreakables = _breakables.ToList();
    _scopes.Clear();
    _breakables.Clear();
    this.PushScope();
    this.DeclareParameters(parameters);
    // The implicit parameter of a setter or event accessor is "value" in C#, however VB spelled it.
    if (value is { } implicitValue)
      _scopes[^1][implicitValue.Name] = new("value", implicitValue.Type);
    if (context.IsFunction && !context.IsIterator && this.AssignsFunctionName(body, context.Name))
      context.ResultVariable = this.Fresh(context.Name.Equals("result", StringComparison.OrdinalIgnoreCase) ? "functionResult" : "result");

    var main = _w;
    var text = new CSharpWriter { Indent = main.Indent + 1, NewLine = main.NewLine, Source = _source };
    // The body is written first; the header that comes before it keeps the member's line.
    var headerLine = _source.Line;
    _w = text;
    if (prologue is not null)
      foreach (var line in prologue)
        _w.Line(line);
    if (context.ResultVariable is { } result)
      _w.Line((context.ReturnType ?? "object") + " " + result + " = default;");
    _lastLine = _tree.Tokens[node.First].Line;
    var outerBody = _methodBody;
    _methodBody = body;
    this.Statements(body);
    _methodBody = outerBody;
    this.Flush(_tree.Tokens[node.Last].Start);
    if (context.ResultVariable is { } resultValue && !EndsWithJump(body))
      _w.Line("return " + resultValue + ";");
    else if (context.IsFunction && !context.IsIterator && context.ReturnType is { } returnType && !EndsWithJump(body) && !(context.ReturnType == "void"))
      _w.Line("return " + (IsReferenceTypeName(returnType) ? "null" : "default") + ";");
    _w = main;

    var lastLine = _source.Line;
    _source.Line = headerLine;
    if (_accessorFields is not null) {
      _accessorFields.AddRange(context.StaticFields);
    } else {
      foreach (var field in context.StaticFields)
        _w.Line(field);
      if (context.StaticFields.Count > 0)
        _w.BlankLine();
    }
    _w.Line(header + (initializer is null ? "" : initializer));
    _w.Line("{");
    _w.Raw(text);
    _source.Line = Math.Max(lastLine, _tree.Tokens[node.Last].Line);
    _w.Line("}");
    _scopes.Clear();
    _scopes.AddRange(outerScopes);
    _breakables.Clear();
    _breakables.AddRange(outerBreakables);
    _method = outerMethod;
  }

  private static bool EndsWithJump(IReadOnlyList<VbStatement> body) => body.Count > 0 && body[^1] is VbReturn or VbThrow
    || body.Count > 0 && body[^1] is VbIf { Else: not null } last && EndsWithJump(last.Then) && EndsWithJump(last.Else) && last.ElseIfs.All(e => EndsWithJump(e.Block));

  /// <summary>Whether a function body assigns its value to the function's name, or reads it, as VB allows.</summary>
  private bool AssignsFunctionName(IReadOnlyList<VbStatement> body, string name) {
    foreach (var node in VbWalker.DescendantsOf(body)) {
      if (node is VbAssignment { Target: VbName target } && target.Identifier.Equals(name, StringComparison.OrdinalIgnoreCase))
        return true;
      if (node is VbExit { What: "Function" or "Property" })
        return true;
    }
    return false;
  }

  private void Constructor(VbMethod method, bool shared) {
    var symbol = _type;
    var name = CSharpWriter.Name(symbol?.Name ?? "Constructor");
    var body = method.Body ?? [];
    string? initializer = null;
    if (body.Count > 0 && body[0] is VbExpressionStatement { Expression: VbInvocation { Target: VbMemberAccess { Target: VbKeywordExpression keyword, Identifier: var member } } call }
        && member.Equals("New", StringComparison.OrdinalIgnoreCase)) {
      // The arguments see the constructor's parameters.
      this.PushScope();
      this.DeclareParameters(method.Parameters);
      var constructors = keyword.Keyword == "MyBase" ? symbol?.BaseSymbol : symbol;
      initializer = " : " + (keyword.Keyword == "MyBase" ? "base" : "this") + "(" + this.Arguments(call.Arguments, constructors is null ? null : ConstructorsOf(constructors)) + ")";
      this.PopScope();
      body = body.Skip(1).ToList();
    } else if (body.Count > 0 && body[0] is VbExpressionStatement { Expression: VbMemberAccess { Target: VbKeywordExpression keyword2, Identifier: var member2 } }
        && member2.Equals("New", StringComparison.OrdinalIgnoreCase)) {
      initializer = " : " + (keyword2.Keyword == "MyBase" ? "base" : "this") + "()";
      body = body.Skip(1).ToList();
    }
    var prologue = new List<string>();
    if (symbol is not null && !initializer.ChainsToThis()) {
      if (!shared)
        prologue.AddRange(this.InstanceInitialization(symbol, this.TypeHasInitializeComponent(symbol)));
      else
        prologue.AddRange(this.SharedInitialization(symbol));
    }
    var modifiers = shared ? "static " : this.Access(method, VbMemberContext.Constructor);
    this.Body(modifiers + name + "(" + (shared ? "" : this.ParameterList(method.Parameters)) + ")", body,
      new() { Name = "New", IsShared = shared, IsConstructor = true }, method.Parameters, method, initializer, prologue);
    this.After(method);
  }

  /// <summary>What a <c>Declare</c> or a <c>&lt;DllImport&gt;</c> method asks of the runtime, as the Visual Basic compiler records it.</summary>
  /// <param name="Library">The library, as a C# expression.</param>
  /// <param name="EntryPoint">The entry point the attribute or the <c>Alias</c> names; <see langword="null"/> for the method's name.</param>
  /// <param name="CharSet"><c>Ansi</c>, <c>Unicode</c> or <c>Auto</c>.</param>
  /// <param name="Declare">Whether it is a <c>Declare</c>, whose <c>ByVal String</c> Visual Basic passes as a buffer and <c>ByRef String</c> as a BSTR.</param>
  /// <param name="Unsupported">A setting a LibraryImport has no counterpart for, or <see langword="null"/>.</param>
  /// <param name="ExactSpelling">Whether the entry point is looked up only as written, without an <c>A</c> or <c>W</c> suffix.</param>
  /// <param name="SetLastError">Whether the runtime keeps the Win32 last error for <c>Marshal.GetLastPInvokeError</c>.</param>
  private sealed record PlatformInvoke(string Library, string? EntryPoint, string CharSet, bool ExactSpelling, bool SetLastError, bool Declare, string? Unsupported = null);

  /// <summary>The system libraries whose text functions come as an A and a W export, the names the runtime looked for.</summary>
  private static readonly HashSet<string> WindowsLibraries = new(StringComparer.OrdinalIgnoreCase) {
    "user32", "kernel32", "gdi32", "advapi32", "shell32", "comctl32", "comdlg32", "winmm", "shlwapi", "ole32", "oleaut32",
    "winspool.drv", "version", "mpr", "netapi32", "wininet", "dwmapi", "uxtheme", "imm32", "setupapi", "crypt32", "secur32", "psapi",
  };

  /// <summary>The <c>&lt;DllImport&gt;</c> attribute of a method, or <see langword="null"/>.</summary>
  private static VbAttribute? DllImportOf(VbMethod method)
    => method.Kind is VbMethodKind.Sub or VbMethodKind.Function
      ? method.Attributes.SelectMany(l => l.Attributes).FirstOrDefault(a => VbProjectModel.LastName(a.Name) is "DllImport" or "DllImportAttribute") : null;

  /// <summary>A <c>Declare</c>: <c>SetLastError</c> always, the exact name unless <c>Auto</c>, ANSI unless it says otherwise.</summary>
  private void Declare(VbMethod method) {
    var charSet = method.CharSet is { } set ? char.ToUpperInvariant(set[0]) + set[1..].ToLowerInvariant() : "Ansi";
    this.Invoke(method, new(CSharpWriter.String(method.Library ?? ""), method.Alias, charSet, charSet != "Auto", SetLastError: true, Declare: true), null);
  }

  /// <summary>A method with <c>&lt;DllImport&gt;</c> and an empty body: the runtime calls the library, as a C# <c>static extern</c> does.</summary>
  private void DllImportMethod(VbMethod method, VbAttribute attribute) {
    string? entryPoint = null, unsupported = null;
    var charSet = "Ansi";
    bool exact = false, lastError = false;
    var library = attribute.Arguments.FirstOrDefault(a => a.Name is null)?.Value is { } value ? this.Expr(value).Text : "\"\"";
    foreach (var argument in attribute.Arguments.Where(a => a.Name is not null && a.Value is not null)) {
      var text = this.Expr(argument.Value!).Text;
      switch (VbProjectModel.Identifier(argument.Name!)) {
        case "EntryPoint":
          entryPoint = argument.Value is VbLiteral { Token.Value: string name } ? name : null;
          unsupported ??= entryPoint is null ? "its entry point is not a constant string." : null;
          break;
        case "CharSet":
          charSet = text.Split('.')[^1] is "Unicode" or "Auto" ? text.Split('.')[^1] : "Ansi";
          break;
        case "ExactSpelling":
          exact = text == "true";
          break;
        case "SetLastError":
          lastError = text == "true";
          break;
        case var other:
          unsupported ??= "LibraryImport has no " + other + ".";
          break;
      }
    }
    this.Invoke(method, new(library, entryPoint, charSet, exact, lastError, Declare: false, unsupported), attribute);
  }

  /// <summary>
  /// A P/Invoke becomes a source-generated <c>[LibraryImport]</c> (#620) with the marshalling the runtime gave it:
  /// <c>SetLastError</c>, the entry point it looked up, ANSI or UTF-16 strings and Win32 <c>BOOL</c> booleans.
  /// What the generator cannot marshal stays a <c>[DllImport]</c>, reported.
  /// </summary>
  /// <param name="attribute">The <c>&lt;DllImport&gt;</c> the method was written with, or <see langword="null"/> for a <c>Declare</c>.</param>
  /// <param name="method">The <c>Declare</c> or <c>&lt;DllImport&gt;</c> method.</param>
  /// <param name="invoke">What it asks of the runtime.</param>
  private void Invoke(VbMethod method, PlatformInvoke invoke, VbAttribute? attribute) {
    this.Using("System.Runtime.InteropServices");
    foreach (var list in method.Attributes)
      if (this.AttributeList(new(list.Target, [.. list.Attributes.Where(a => a != attribute)]), null) is { Length: > 0 } other)
        _w.Line(other);
    foreach (var list in method.ReturnAttributes)
      if (this.AttributeList(list, "return") is { Length: > 0 } returns)
        _w.Line(returns);
    var returnType = method.ReturnType is null ? "void" : this.TypeName(method.ReturnType);
    var name = CSharpWriter.Name(method.Identifier);
    var item = (attribute is null ? "Declare " : "DllImport ") + method.Identifier;
    var access = this.Access(method, VbMemberContext.Member);
    if ((invoke.Unsupported ?? this.LibraryImportBlocker(method, invoke, returnType)) is { } blocker) {
      if (attribute is not null)
        _w.Line(this.AttributeList(new(null, [attribute]), null));
      else {
        var options = new List<string> { invoke.Library };
        if (invoke.EntryPoint is { } alias)
          options.Add("EntryPoint = " + CSharpWriter.String(alias));
        options.Add("SetLastError = true");
        options.Add("CharSet = CharSet." + invoke.CharSet);
        if (invoke.ExactSpelling)
          options.Add("ExactSpelling = true");
        _w.Line("[DllImport(" + string.Join(", ", options) + ")]");
      }
      _w.Line(access + "static extern " + returnType + " " + name + "(" + this.ParameterList(method.Parameters, invoke, library: false) + ");");
      this.Report(method, item, MigrationOutcome.NeedsAttention,
        "Kept as a DllImport: " + blocker + " Its marshalling is made at run time, which NativeAOT and trimming support only in part; declare it with LibraryImport and blittable types.");
      this.After(method);
      return;
    }

    var text = returnType is "string" or "char" || method.Parameters.Any(p => this.ParameterType(p) is "string" or "char");
    var entry = invoke.EntryPoint ?? method.Identifier;
    var notes = new List<string>();
    // Without ExactSpelling the runtime looked up the W export first (Unicode), or the A export after the name (ANSI).
    // A LibraryImport takes the name as it is: name the export a Windows library has.
    var library = invoke.Library.Trim('"');
    library = library.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? library[..^4] : library;
    if (!invoke.ExactSpelling && text && !entry.EndsWith('W') && !entry.EndsWith('A')) {
      var suffix = invoke.CharSet == "Ansi" ? "A" : "W";
      if (WindowsLibraries.Contains(library)) {
        entry += suffix;
        notes.Add("The runtime looked up " + entry + "; the LibraryImport names it.");
      } else
        notes.Add("The runtime also looked for " + entry + suffix + "; the LibraryImport calls " + entry + " only.");
    }
    var arguments = new List<string> { invoke.Library };
    if (entry != method.Identifier)
      arguments.Add("EntryPoint = " + CSharpWriter.String(entry));
    if (invoke.SetLastError)
      arguments.Add("SetLastError = true");
    if (text && invoke.CharSet == "Ansi") {
      this.Using("System.Runtime.InteropServices.Marshalling");
      arguments.Add("StringMarshalling = StringMarshalling.Custom, StringMarshallingCustomType = typeof(AnsiStringMarshaller)");
    } else if (text)
      arguments.Add("StringMarshalling = StringMarshalling.Utf16");
    _w.Line("[LibraryImport(" + string.Join(", ", arguments) + ")]");
    if (returnType == "bool" && method.ReturnAttributes.Count == 0)
      _w.Line("[return: MarshalAs(UnmanagedType.Bool)]");
    _w.Line(access + "static partial " + returnType + " " + name + "(" + this.ParameterList(method.Parameters, invoke, library: true) + ");");
    if (invoke.Declare && method.Parameters.Any(p => !p.Has("ByRef") && this.ParameterType(p) == "string"))
      notes.Add("Visual Basic copied a ByVal String back after the call; the LibraryImport passes it in only. Where the function fills the string, pass a char[] buffer instead.");
    this.Report(method, item, notes.Count == 0 ? MigrationOutcome.Mapped : MigrationOutcome.Adjusted, "Became a LibraryImport." + string.Concat(notes.Select(n => " " + n)));
    this.After(method);
  }

  /// <summary>The C# types the LibraryImport generator passes as they are.</summary>
  private static readonly HashSet<string> BlittableTypes = [
    "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double",
    "IntPtr", "UIntPtr", "nint", "nuint", "System.IntPtr", "System.UIntPtr",
  ];

  /// <summary>The <c>UnmanagedType</c> values of a <c>MarshalAs</c> the LibraryImport generator accepts on a <c>Declare</c>'s parameter.</summary>
  private static readonly HashSet<string> GeneratedMarshalAs = ["Bool", "VariantBool", "I1", "U1", "I2", "U2", "I4", "U4", "I8", "U8", "LPWStr", "LPStr", "LPUTF8Str"];

  /// <summary>Why the <c>Declare</c> cannot be a LibraryImport, or <see langword="null"/> when it can.</summary>
  private string? LibraryImportBlocker(VbMethod method, PlatformInvoke invoke, string returnType) {
    var charSet = invoke.CharSet;
    if (!this.MarshalAsGenerated(method.ReturnAttributes))
      return "its return value has a MarshalAs the generator does not accept.";
    if (method.ReturnType is not null && returnType != "void" && !BlittableTypes.Contains(returnType) && returnType is not ("bool" or "string")
        && !(returnType == "char" && charSet != "Ansi") && !this.IsBlittableProjectType(method.ReturnType, []))
      return "it returns " + returnType + ".";
    foreach (var parameter in method.Parameters) {
      var type = this.ParameterType(parameter);
      var byRef = parameter.Has("ByRef");
      var label = "'" + parameter.Name.Identifier + "' ";
      if (parameter.Has("ParamArray"))
        return label + "is a ParamArray.";
      if (!this.MarshalAsGenerated(parameter.Attributes))
        return label + "has a MarshalAs the generator does not accept.";
      var directions = parameter.Attributes.SelectMany(a => a.Attributes).Select(a => VbProjectModel.LastName(a.Name)).Where(n => n is "In" or "InAttribute" or "Out" or "OutAttribute").ToList();
      if (type.EndsWith(']')) {
        // A one-dimensional array of blittable elements is pinned, as the runtime did.
        var element = type[..type.IndexOf('[')];
        if (byRef || type.Contains(',') || type.IndexOf('[') != type.LastIndexOf('[') || !BlittableTypes.Contains(element) && !(parameter.Type is { } elementType && this.IsBlittableProjectType(elementType is VbArrayType array ? array.Element : elementType, [])))
          return label + "is an array of " + element + (byRef ? " passed ByRef." : ".");
        continue;
      }
      if (directions.Count > 0 && !(byRef && directions.All(d => d.StartsWith("Out", StringComparison.Ordinal))))
        return label + "has an In or Out attribute.";
      if (type == "string") {
        if (byRef && invoke.Declare)
          return label + "is a ByRef String, which Visual Basic passes as a BSTR.";
        continue;
      }
      if (type == "char") {
        if (charSet == "Ansi")
          return label + "is an ANSI Char.";
        continue;
      }
      if (type == "bool" || BlittableTypes.Contains(type) || parameter.Type is { } declared && this.IsBlittableProjectType(declared, []))
        continue;
      return label + "is " + (type == "object" ? "an Object" : "a " + type) + ".";
    }
    return null;
  }

  /// <summary>Whether every <c>MarshalAs</c> of the lists names an <c>UnmanagedType</c> the generator accepts.</summary>
  private bool MarshalAsGenerated(IReadOnlyList<VbAttributeList> lists) {
    foreach (var attribute in lists.SelectMany(l => l.Attributes).Where(a => VbProjectModel.LastName(a.Name) is "MarshalAs" or "MarshalAsAttribute"))
      if (attribute.Arguments.Count != 1 || attribute.Arguments[0].Value is not { } value || !GeneratedMarshalAs.Contains(this.Expr(value).Text.Split('.')[^1]))
        return false;
    return true;
  }

  /// <summary>Whether the type, named at the place being converted, is a project enum or a blittable project structure.</summary>
  private bool IsBlittableProjectType(VbType type, HashSet<VbTypeSymbol> seen)
    => type is VbNamedType && _project.ResolveType(type, _file, _type, _ns) is { } symbol && this.IsBlittable(symbol, seen);

  /// <summary>Whether the project type is an enum, or a structure whose instance fields are all blittable.</summary>
  /// <param name="seen">The structures whose fields are being checked, so a structure that contains itself is not.</param>
  /// <param name="symbol">The project type.</param>
  private bool IsBlittable(VbTypeSymbol symbol, HashSet<VbTypeSymbol> seen) {
    if (symbol.Kind == "Enum")
      return true;
    if (symbol.Kind != "Structure" || !seen.Add(symbol))
      return false;
    var blittable = this.FieldsBlittable(symbol, seen);
    seen.Remove(symbol);
    return blittable;
  }

  private bool FieldsBlittable(VbTypeSymbol symbol, HashSet<VbTypeSymbol> seen) {
    foreach (var (file, declaration) in symbol.Parts) {
      if (declaration is not VbTypeBlock block)
        return false;
      foreach (var field in block.Members.OfType<VbField>().Where(f => !f.Has("Shared") && !f.Has("Const"))) {
        // VBFixedString, VBFixedArray and MarshalAs ask the runtime to marshal the field.
        if (field.Attributes.Count > 0)
          return false;
        foreach (var declarator in field.Declarators) {
          if (declarator.Names.Any(n => n.Arrays.Count > 0 || n.Nullable))
            return false;
          var blittable = declarator.Type switch {
            VbPredefinedType predefined => BlittableTypes.Contains(PredefinedTypes[predefined.Keyword]),
            VbNamedType { Dotted: "IntPtr" or "UIntPtr" or "System.IntPtr" or "System.UIntPtr" } => true,
            VbNamedType named => _project.ResolveType(named, file, symbol, symbol.Namespace) is { } inner && this.IsBlittable(inner, seen),
            _ => false,
          };
          if (!blittable)
            return false;
        }
      }
    }
    return true;
  }

  private void Operator(VbMethod method) {
    var op = method.Name;
    var returnType = this.TypeName(method.ReturnType, "object");
    var parameters = this.ParameterList(method.Parameters);
    string header;
    if (op.IsKeyword("CType")) {
      header = "public static " + (method.Has("Widening") ? "implicit" : "explicit") + " operator " + returnType + "(" + parameters + ")";
    } else {
      var symbol = op.Kind == VbTokenKind.Keyword ? op.Keyword : op.Kind == VbTokenKind.Identifier ? op.Identifier : op.Text;
      var csharp = symbol switch {
        "+" or "-" or "*" or "/" or "<<" or ">>" or "<" or ">" or "<=" or ">=" => symbol,
        "=" => "==", "<>" => "!=", "Mod" => "%", "And" => "&", "Or" => "|", "Xor" => "^", "Not" => "!",
        _ when symbol!.Equals("IsTrue", StringComparison.OrdinalIgnoreCase) => "true",
        _ when symbol!.Equals("IsFalse", StringComparison.OrdinalIgnoreCase) => "false",
        _ => null,
      };
      if (csharp is null) {
        this.KeepOriginal(method, "Operator " + symbol, $"The operator {symbol} has no C# counterpart.");
        return;
      }
      header = "public static " + returnType + " operator " + csharp + "(" + parameters + ")";
    }
    this.Body(header, method.Body ?? [], new() { Name = "Operator", IsFunction = true, ReturnType = returnType, IsShared = true }, method.Parameters, method);
    this.After(method);
  }

  // ---- Properties ------------------------------------------------------------------------------------------------

  private void Property(VbProperty property) {
    this.Before(property);
    this.Attributes(property.Attributes);
    var shared = property.Has("Shared") || _type?.IsModule == true;
    var type = this.TypeName(property.Type, TypeCharacter(property.Name.TypeCharacter) ?? "object");
    var modifiers = this.MemberModifiers(property, VbMemberContext.Member, shared);
    var name = CSharpWriter.Name(property.Identifier);
    var readOnly = property.Has("ReadOnly");
    var writeOnly = property.Has("WriteOnly");
    var isDefault = property.Has("Default") && property.Parameters.Count > 0;

    if (property.Parameters.Count > 0 && !isDefault) {
      this.ParameterizedProperty(property, modifiers, type);
      return;
    }
    var header = modifiers + type + " " + (isDefault ? "this[" + this.ParameterList(property.Parameters) + "]" : name);
    if (property.Accessors is null) {
      // Auto-implemented, abstract or an interface member.
      var accessors = readOnly ? this.NamesBackingField(property) ? "{ get; private set; }" : "{ get; }" : writeOnly ? "{ set; }" : "{ get; set; }";
      var value = property.Initializer is null ? "" : " = " + this.Initializer(property.Initializer, type) + ";";
      _w.Line(header + " " + accessors + value);
      this.After(property);
      return;
    }

    _w.Line(header);
    _w.Line("{");
    ++_w.Indent;
    _accessorFields = [];
    foreach (var accessor in property.Accessors) {
      this.Before(accessor);
      var access = accessor.Modifiers.Count > 0 ? this.Access(accessor, VbMemberContext.Member) : "";
      if (accessor.Kind == "Get") {
        this.Body(access + "get", accessor.Body, new() { Name = property.Identifier, IsFunction = true, ReturnType = type, IsShared = shared }, property.Parameters, accessor);
      } else {
        var parameter = accessor.Parameters.FirstOrDefault()?.Name.Identifier ?? "value";
        this.Body(access + "set", accessor.Body, new() { Name = property.Identifier, IsShared = shared }, property.Parameters, accessor, value: (parameter, type));
      }
      this.After(accessor);
    }
    this.Flush(_tree.Tokens[property.Last].Start);
    --_w.Indent;
    _w.Line("}");
    var fields = _accessorFields;
    _accessorFields = null;
    foreach (var field in fields)
      _w.Line(field);
    this.After(property);
  }

  /// <summary>Whether the type names <c>_X</c>, the field Visual Basic stores a <c>ReadOnly</c> auto-implemented property in and lets it assign.</summary>
  private bool NamesBackingField(VbProperty property)
    => _type is { Kind: not "Interface" } type && !property.Has("MustOverride") && type.Members.GetValueOrDefault("_" + property.Identifier) is null
      && type.Parts.Any(p => p.File.Tree.Tokens.Any(t => t.Kind == VbTokenKind.Identifier && VbProjectModel.Identifier(t).Equals("_" + property.Identifier, StringComparison.OrdinalIgnoreCase)));

  /// <summary>The fields that <c>Static</c> locals of a property's accessors became; they stand after the property.</summary>
  private List<string>? _accessorFields;

  /// <summary>A property with parameters that is not the default one: C# has none, so it becomes <c>GetX(…)</c> and <c>SetX(…, value)</c>.</summary>
  private void ParameterizedProperty(VbProperty property, string modifiers, string type) {
    var parameters = this.ParameterList(property.Parameters);
    var name = property.Identifier;
    this.Report(property, name, MigrationOutcome.Adjusted, $"C# properties have no parameters: Get{name}(…) and Set{name}(…, value) replace it.");
    if (property.Accessors is null) {
      _w.Line(modifiers + type + " Get" + name + "(" + parameters + ");");
      if (!property.Has("ReadOnly"))
        _w.Line(modifiers + "void Set" + name + "(" + parameters + (parameters.Length > 0 ? ", " : "") + type + " value);");
      this.After(property);
      return;
    }
    foreach (var accessor in property.Accessors) {
      if (accessor != property.Accessors[0])
        _w.BlankLine();
      this.Before(accessor);
      if (accessor.Kind == "Get")
        this.Body(modifiers + type + " Get" + name + "(" + parameters + ")", accessor.Body,
          new() { Name = name, IsFunction = true, ReturnType = type, IsShared = modifiers.Contains("static ", StringComparison.Ordinal) }, property.Parameters, accessor);
      else {
        var valueName = accessor.Parameters.FirstOrDefault()?.Name.Identifier ?? "value";
        this.Body(modifiers + "void Set" + name + "(" + parameters + (parameters.Length > 0 ? ", " : "") + type + " " + CSharpWriter.Name(valueName) + ")", accessor.Body,
          new() { Name = name, IsShared = modifiers.Contains("static ", StringComparison.Ordinal) }, [.. property.Parameters, .. accessor.Parameters], accessor);
      }
      this.After(accessor);
    }
    this.After(property);
  }

  // ---- Events ----------------------------------------------------------------------------------------------------

  private void Event(VbEvent @event) {
    this.Before(@event);
    this.Attributes(@event.Attributes);
    var shared = @event.Has("Shared") || _type?.IsModule == true;
    var modifiers = this.MemberModifiers(@event, VbMemberContext.Member, shared);
    var name = CSharpWriter.Name(@event.Identifier);
    string type;
    if (@event.Type is not null)
      type = this.TypeName(@event.Type);
    else {
      // VB declares a delegate type for an event with a parameter list: ShowCluesEventHandler.
      type = @event.Identifier + "EventHandler";
      _w.Line(this.Access(@event, VbMemberContext.Member) + "delegate void " + type + "(" + this.ParameterList(@event.Parameters ?? []) + ");");
      _w.BlankLine();
    }
    if (@event.Accessors is null) {
      _w.Line(modifiers + "event " + type + " " + name + ";");
      this.After(@event);
      return;
    }
    _w.Line(modifiers + "event " + type + " " + name);
    _w.Line("{");
    ++_w.Indent;
    VbAccessor? raise = null;
    foreach (var accessor in @event.Accessors) {
      this.Before(accessor);
      if (accessor.Kind == "RaiseEvent") {
        raise = accessor;
        continue;
      }
      var parameter = accessor.Parameters.FirstOrDefault()?.Name.Identifier ?? "value";
      this.Body(accessor.Kind == "AddHandler" ? "add" : "remove", accessor.Body, new() { Name = @event.Identifier, IsShared = shared }, [], accessor, value: (parameter, type));
      this.After(accessor);
    }
    this.Flush(_tree.Tokens[@event.Last].Start);
    --_w.Indent;
    _w.Line("}");
    if (raise is not null) {
      _w.BlankLine();
      this.Body("private " + (shared ? "static " : "") + "void Raise" + @event.Identifier + "(" + this.ParameterList(raise.Parameters) + ")", raise.Body,
        new() { Name = "Raise" + @event.Identifier, IsShared = shared }, raise.Parameters, raise);
      this.Report(@event, @event.Identifier, MigrationOutcome.Adjusted, $"The RaiseEvent accessor became the method Raise{@event.Identifier}.");
    }
    this.After(@event);
  }
}

internal static class VbConverterExtensions {
  internal static bool ChainsToThis(this string? initializer) => initializer is not null && initializer.StartsWith(" : this", StringComparison.Ordinal);
}
