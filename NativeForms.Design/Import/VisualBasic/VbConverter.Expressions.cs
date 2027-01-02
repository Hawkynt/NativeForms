using System.Globalization;

namespace Hawkynt.NativeForms.Design.VisualBasic;

internal sealed partial class VbConverter {
  private const string CompilerServices = "Microsoft.VisualBasic.CompilerServices";
  private const string VisualBasicNamespace = "Microsoft.VisualBasic";

  // ---- Types --------------------------------------------------------------------------------------------

  private static readonly Dictionary<string, string> PredefinedTypes = new(StringComparer.OrdinalIgnoreCase) {
    ["Boolean"] = "bool", ["Byte"] = "byte", ["Char"] = "char", ["Date"] = "DateTime", ["Decimal"] = "decimal", ["Double"] = "double",
    ["Integer"] = "int", ["Long"] = "long", ["Object"] = "object", ["SByte"] = "sbyte", ["Short"] = "short", ["Single"] = "float",
    ["String"] = "string", ["UInteger"] = "uint", ["ULong"] = "ulong", ["UShort"] = "ushort",
  };

  private string TypeName(VbType? type, string fallback) => type is null ? fallback : this.TypeName(type);

  private string TypeName(VbType type) {
    switch (type) {
      case VbPredefinedType predefined:
        var name = PredefinedTypes[predefined.Keyword];
        if (name == "DateTime")
          this.Using("System");
        return name;
      case VbArrayType array:
        return this.TypeName(array.Element) + string.Concat(array.Ranks.Select(r => "[" + new string(',', r - 1) + "]"));
      case VbTupleType tuple:
        return "(" + string.Join(", ", tuple.Elements.Select(e => this.TypeName(e.Type) + (e.Name is { } element ? " " + CSharpWriter.Name(VbProjectModel.Identifier(element)) : ""))) + ")";
      case VbNullableType nullable:
        return this.TypeName(nullable.Element) + "?";
      case VbNamedType named:
        return this.NamedTypeName(named);
    }
    return "object";
  }

  private string NamedTypeName(VbNamedType named) {
    var parts = named.Parts.Select(p => VbProjectModel.Identifier(p.Name)).ToList();
    if (parts.Count == 1 && PredefinedTypes.TryGetValue(parts[0], out var predefined) && named.Parts[0].Name.Escaped == false && named.Parts[0].TypeArguments is null
        && parts[0] is not ("Date" or "Object" or "String" or "Decimal" or "Double" or "Single" or "Char" or "Byte" or "SByte" or "Boolean"))
      return predefined;
    if (this.ApplicationFrameworkType(named, parts) is { } framework)
      return framework;
    if (ThreadSafeProvider(named) is { } provided) {
      this.Using("System.Threading");
      return "ThreadLocal<" + this.TypeName(provided) + ">";
    }
    var symbol = _project.ResolveType(named, _file, _type, _ns);
    string? module = null;
    var at = -1;
    if (symbol is not null) {
      // The declared spelling of each type in the chain.
      var chain = new List<VbTypeSymbol>();
      for (var t = symbol; t is not null && chain.Count < parts.Count && !IsOmitted(t, symbol, parts); t = t.Container)
        chain.Insert(0, t);
      for (var i = 0; i < chain.Count; ++i)
        parts[parts.Count - chain.Count + i] = chain[i].Name;
      module = this.OmittedModule(symbol, parts);
      at = parts.Count - chain.Count;
    } else if (parts.Count > 1 && _project.ResolveNamespace(parts, _file, _ns) is { } ns) {
      return (named.Global ? "global::" : "") + ns;
    } else if (parts.Count > 1 && _project.ResolveNamespace(parts.Take(parts.Count - 1).ToList(), _file, _ns) is { } outer && outer.Split('.').Length == parts.Count - 1) {
      var spelled = outer.Split('.');
      for (var i = 0; i < spelled.Length; ++i)
        parts[i] = spelled[i];
    }
    // The runtime's one collection type; the namespace is written only where something needs it.
    if (symbol is null && parts is ["Collection" or "collection"] && named.Parts[0].TypeArguments is null) {
      parts[0] = "Collection";
      this.Using(VisualBasicNamespace);
    }
    var text = new System.Text.StringBuilder(named.Global ? "global::" : "");
    for (var i = 0; i < parts.Count; ++i) {
      if (i > 0)
        text.Append('.');
      if (i == at && module is not null)
        text.Append(module).Append('.');
      text.Append(CSharpWriter.Name(parts[i]));
      if (named.Parts[i].TypeArguments is { } arguments)
        text.Append('<').Append(string.Join(arguments.All(a => a is null) ? "," : ", ", arguments.Select(a => a is null ? "" : this.TypeName(a)))).Append('>');
    }
    return text.ToString();
  }

  /// <summary>Whether a container is a module the source left out: Visual Basic promotes the types nested in a module.</summary>
  private static bool IsOmitted(VbTypeSymbol container, VbTypeSymbol type, IReadOnlyList<string> written) {
    if (!container.IsModule || container == type)
      return false;
    var depth = 0;
    for (var t = type; t != container; t = t!.Container)
      ++depth;
    return written.Count <= depth || !written[written.Count - 1 - depth].Equals(container.Name, StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>The module C# needs before a type nested in it, where the source left it out and the code is not in the module itself.</summary>
  private string? OmittedModule(VbTypeSymbol type, IReadOnlyList<string> written) {
    for (var container = type.Container; container is not null; container = container.Container)
      if (IsOmitted(container, type, written)) {
        for (var outer = _type; outer is not null; outer = outer.Container)
          if (outer == container)
            return null;
        return CSharpWriter.Name(container.Name);
      }
    return null;
  }

  /// <summary>
  /// The type argument of <c>ThreadSafeObjectProvider(Of T)</c>, which the Visual Basic compiler adds to every project
  /// for its <c>My</c> objects: one instance for each thread, as <c>ThreadLocal&lt;T&gt;</c> holds it.
  /// </summary>
  private static VbType? ThreadSafeProvider(VbType? type)
    => type is VbNamedType { Parts: [.., { TypeArguments: [{ } argument] } part] } && VbProjectModel.Identifier(part.Name).Equals("ThreadSafeObjectProvider", StringComparison.OrdinalIgnoreCase) ? argument : null;

  /// <summary>The event arguments of the Visual Basic application framework, by name, with the namespace that declares them.</summary>
  private static readonly Dictionary<string, (string Name, string Namespace)> ApplicationFrameworkTypes = new(StringComparer.OrdinalIgnoreCase) {
    ["StartupEventArgs"] = ("StartupEventArgs", "Microsoft.VisualBasic.ApplicationServices"),
    ["StartupNextInstanceEventArgs"] = ("StartupNextInstanceEventArgs", "Microsoft.VisualBasic.ApplicationServices"),
    ["UnhandledExceptionEventArgs"] = ("UnhandledExceptionEventArgs", "Microsoft.VisualBasic.ApplicationServices"),
    ["NetworkAvailableEventArgs"] = ("NetworkAvailableEventArgs", "Microsoft.VisualBasic.Devices"),
  };

  /// <summary>
  /// The type <c>Program.cs</c> declares in <c>My</c> for an event argument of the application framework, which lives in
  /// the Windows-only <c>Microsoft.VisualBasic.Forms</c> assembly; <see langword="null"/> for any other type.
  /// </summary>
  private string? ApplicationFrameworkType(VbNamedType named, List<string> parts) {
    if (!_project.ApplicationFramework || named.Parts[^1].TypeArguments is not null || !ApplicationFrameworkTypes.TryGetValue(parts[^1], out var type))
      return null;
    var written = string.Join('.', parts.Take(parts.Count - 1));
    var declared = parts.Count == 1
      ? _project.Prefixes(_file, _ns).Contains(type.Namespace, StringComparer.OrdinalIgnoreCase)
      : type.Namespace.Equals(written, StringComparison.OrdinalIgnoreCase)
        || !named.Global && type.Namespace.EndsWith("." + written, StringComparison.OrdinalIgnoreCase);
    return declared ? "global::" + (_project.RootNamespace.Length > 0 ? _project.RootNamespace + "." : "") + "My." + type.Name : null;
  }

  /// <summary>A method named in <c>NameOf</c> is a method group, not the call a bare method name becomes elsewhere.</summary>
  private static string NameOfOperand(string text) => text.EndsWith("()", StringComparison.Ordinal) ? text[..^2] : text;

  private string TypeArguments(IReadOnlyList<VbType?>? arguments)
    => arguments is null ? "" : "<" + string.Join(", ", arguments.Select(a => a is null ? "" : this.TypeName(a))) + ">";

  /// <summary>The project type a C# type name written by this converter denotes, if any.</summary>
  private VbTypeSymbol? ProjectType(string? csType) {
    if (csType is null || csType.EndsWith(']') || csType.EndsWith('?'))
      return null;
    var name = csType;
    var generic = name.IndexOf('<');
    if (generic >= 0)
      name = name[..generic];
    if (name.StartsWith("global::", StringComparison.Ordinal))
      name = name[8..];
    if (_project.Types.TryGetValue(name, out var exact))
      return exact;
    var parts = name.Split('.');
    return _project.ResolveDotted(parts, _file, _type, _ns);
  }

  // ---- Expressions --------------------------------------------------------------------------------------

  private CsExpr Expr(VbExpression expression) => expression switch {
    VbLiteral literal => this.Literal(literal),
    VbName name => this.Value(name),
    VbKeywordExpression keyword => new(keyword.Keyword switch { "MyBase" => "base", "Global" => "global::", _ => "this" }),
    VbTypeExpression type => new(this.TypeName(type.Type)),
    VbMemberAccess access => this.MemberAccess(access, callee: false),
    VbInvocation invocation => this.Invocation(invocation),
    VbUnary unary => this.Unary(unary),
    VbBinary binary => this.Binary(binary),
    VbTypeOf typeOf => new(this.Expr(typeOf.Operand).At(CsExpr.Relational) + (typeOf.Negated ? " is not " : " is ") + this.TypeName(typeOf.Type), CsExpr.Relational),
    VbParenthesized parenthesized => new("(" + this.Expr(parenthesized.Inner).Text + ")"),
    VbTuple tuple => this.Tuple(tuple, null),
    VbCast cast => this.Cast(cast),
    VbGetType getType => new("typeof(" + this.TypeName(getType.Type) + ")"),
    VbNameOf nameOf => new("nameof(" + NameOfOperand((nameOf.Operand is VbName plain ? this.Name(plain, callee: false) : this.Expr(nameOf.Operand)).Text) + ")"),
    VbNew creation => this.New(creation),
    VbAnonymousNew anonymous => new("new { " + string.Join(", ", anonymous.Members.Select(this.FieldInitializer)) + " }"),
    VbArrayCreation array => this.ArrayCreation(array),
    VbCollectionLiteral collection => this.ArrayLiteral(collection),
    VbTernary ternary => ternary.Condition is null
      ? new(this.Expr(ternary.WhenTrue).At(CsExpr.Coalesce + 1) + " ?? " + this.Expr(ternary.WhenFalse).At(CsExpr.Coalesce), CsExpr.Coalesce)
      : new(this.Expr(ternary.Condition).At(CsExpr.Coalesce) + " ? " + this.Expr(ternary.WhenTrue).At(CsExpr.Conditional) + " : " + this.Expr(ternary.WhenFalse).At(CsExpr.Conditional), CsExpr.Conditional),
    VbLambda lambda => this.Lambda(lambda),
    VbInterpolatedString interpolated => this.Interpolated(interpolated),
    VbXmlLiteral xml => this.XmlLiteral(xml),
    VbXmlMemberAccess axis => this.XmlMemberAccess(axis),
    VbGetXmlNamespace getXmlNamespace => this.GetXmlNamespace(getXmlNamespace),
    VbQuery query => this.Query(query),
    VbUnsupportedExpression unsupported => throw NotConverted(unsupported.What, $"{unsupported.What}s have no C# counterpart."),
    _ => throw NotConverted(expression.GetType().Name[2..], "This expression is not converted."),
  };

  private string FieldInitializer(VbFieldInitializer member)
    => member is { Name: null, Value: VbXmlMemberAccess axis } && InferredName(axis) is { } inferred ? CSharpWriter.Name(inferred) + " = " + this.Expr(axis).Text
      : member.Name is null ? this.Expr(member.Value).Text : CSharpWriter.Name(VbProjectModel.Identifier(member.Name)) + " = " + this.Expr(member.Value).Text;

  // ---- Literals -----------------------------------------------------------------------------------------

  private CsExpr Literal(VbLiteral literal) {
    var token = literal.Token;
    switch (token.Kind) {
      case VbTokenKind.Keyword:
        return new(token.Keyword switch { "True" => "true", "False" => "false", _ => "null" });
      case VbTokenKind.StringLiteral:
        return new(CSharpWriter.String((string)token.Value!));
      case VbTokenKind.CharacterLiteral:
        return new(CSharpWriter.Char((char)token.Value!));
      case VbTokenKind.DateLiteral: {
        this.Using("System");
        var date = (DateTime)token.Value!;
        var args = date.TimeOfDay == TimeSpan.Zero
          ? $"{date.Year}, {date.Month}, {date.Day}"
          : $"{date.Year}, {date.Month}, {date.Day}, {date.Hour}, {date.Minute}, {date.Second}";
        return new("new DateTime(" + args + ")");
      }
      case VbTokenKind.DecimalLiteral:
        return new(((decimal)token.Value!).ToString(CultureInfo.InvariantCulture) + "m");
      case VbTokenKind.FloatingLiteral: {
        var value = (double)token.Value!;
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        if (token.LiteralType == VbLiteralType.Single)
          return new(text + "f");
        return new(text.Contains('.') || text.Contains('E') ? text : text + "d");
      }
      case VbTokenKind.IntegerLiteral:
        return IntegerLiteral(token);
    }
    throw NotConverted("Literal", "This literal is not converted.");
  }

  private static CsExpr IntegerLiteral(VbToken token) {
    var value = (ulong)token.Value!;
    var type = token.LiteralType;
    string digits;
    if (token.Radix is 'H' or 'h')
      digits = "0x" + value.ToString("X", CultureInfo.InvariantCulture);
    else if (token.Radix is 'B' or 'b')
      digits = "0b" + System.Convert.ToString((long)value, 2);
    else
      digits = value.ToString(CultureInfo.InvariantCulture);
    // A hexadecimal, octal or binary literal reinterprets its bits: &HFFFFFFFF is the Integer -1.
    var (bits, csType, suffix) = type switch {
      VbLiteralType.Short => (16, "short", ""),
      VbLiteralType.UShort => (16, "ushort", ""),
      VbLiteralType.UInteger => (32, "uint", "U"),
      VbLiteralType.Long => (64, "long", "L"),
      VbLiteralType.ULong => (64, "ulong", "UL"),
      _ => (32, "int", ""),
    };
    var signed = csType is "short" or "int" or "long";
    var max = signed ? (1UL << (bits - 1)) - 1 : bits == 64 ? ulong.MaxValue : (1UL << bits) - 1;
    if (value > max && signed)
      return new("unchecked((" + csType + ")" + digits + (bits == 64 ? "UL" : "") + ")");
    if (csType is "short" or "ushort")
      return new("(" + csType + ")" + digits, CsExpr.Unary);
    if (type == VbLiteralType.Long && token.TypeCharacter is null && value > int.MaxValue)
      return new(digits);
    return new(digits + suffix);
  }

  // ---- Names --------------------------------------------------------------------------------------------

  /// <summary>
  /// A simple name: a local or parameter, the function value, a member of the current type or of an enclosing one,
  /// a member of a module, a project type, a runtime member (<c>vbCrLf</c>, <c>Now</c>), or an external name as written.
  /// </summary>
  private CsExpr Name(VbName name, bool callee) {
    var identifier = name.Identifier;
    var typeArguments = this.TypeArguments(name.TypeArguments);
    if (this.FindLocal(identifier) is { } local)
      return new(local.Name);
    if (!callee && _method?.ResultVariable is { } result && identifier.Equals(_method.Name, StringComparison.OrdinalIgnoreCase))
      return new(result);

    if (this.MemberOfScope(identifier) is { } member) {
      var spelled = this.InQuery(CSharpWriter.Name(member.Member.Name)) + typeArguments;
      if (member.Member.Kind == VbMemberKind.Type)
        return new(spelled);
      var qualified = member.Qualifier is null ? spelled : member.Qualifier + "." + spelled;
      if (member.Qualifier is null && _method?.InitializeComponent == true && !member.Member.IsShared)
        qualified = "this." + spelled;
      if (!callee && member.Member.Kind == VbMemberKind.Method)
        return new(qualified + "()");
      if (!callee && member.Member.IsParameterized)
        return new((member.Qualifier is null ? "" : member.Qualifier + ".") + "Get" + member.Member.Name + "()");
      return new(qualified);
    }

    if (_project.ResolveDotted([identifier], _file, _type, _ns) is { } type)
      return new((this.OmittedModule(type, [identifier]) is { } module ? module + "." : "") + CSharpWriter.Name(type.Name) + typeArguments);
    if ((EventField(_type, identifier) ?? BackingField(_type, identifier)) is { } field)
      return new(CSharpWriter.Name(field.Name));

    if (VbRuntime.Constant(identifier) is { } constant && !callee) {
      this.Mapped(name, identifier, constant);
      return constant.Expression;
    }
    if (ReferenceEquals(name, _qualify))
      return new("this." + CSharpWriter.Name(identifier) + typeArguments);
    if (_project.ResolveNamespace([identifier], _file, _ns) is { } ns)
      return new(ns.Split('.')[^1]);
    return new(this.InQuery(CSharpWriter.Name(identifier)) + typeArguments);
  }

  /// <summary>A name as a value: a form's name alone is its default instance.</summary>
  private CsExpr Value(VbName name) {
    var text = this.Name(name, callee: false);
    if (name.TypeArguments is not null || this.IsTypeReference(name) is not { IsForm: true } form)
      return text;
    form.UsesDefaultInstance = true;
    return new(text.Text + ".Default");
  }

  /// <summary><c>XEvent</c>, the field Visual Basic keeps the handlers of the event <c>X</c> in; C# reaches it by the event's name.</summary>
  private static VbMemberSymbol? EventField(VbTypeSymbol? type, string identifier)
    => identifier.Length > 5 && identifier.EndsWith("Event", StringComparison.OrdinalIgnoreCase) && type?.Members.GetValueOrDefault(identifier[..^5]) is { Kind: VbMemberKind.Event } member ? member : null;

  /// <summary>
  /// <c>_X</c>, the field behind an auto-implemented property <c>X</c>, which Visual Basic code may name. C# hides its
  /// own; the property itself reads and stores the same value.
  /// </summary>
  private static VbMemberSymbol? BackingField(VbTypeSymbol? type, string identifier)
    => identifier.Length > 1 && identifier[0] == '_' && type?.Members.GetValueOrDefault(identifier[1..]) is { Kind: VbMemberKind.Property, Property: { Accessors: null, Parameters.Count: 0 } property } member
      && !property.Has("Overridable") && !property.Has("MustOverride") ? member : null;

  /// <summary>A member reachable by a simple name, and the qualifier C# needs for it (a module's name), if any.</summary>
  private (VbMemberSymbol Member, string? Qualifier)? MemberOfScope(string identifier) {
    for (var outer = _type; outer is not null; outer = outer.Container)
      if (outer.Find(identifier) is { } member)
        return (member, null);
    if (_project.ModuleMember(identifier, _file, _ns) is { } promoted)
      return (promoted, promoted.Owner == _type ? null : CSharpWriter.Name(promoted.Owner.Name));
    return null;
  }

  private void Mapped(VbNode node, string what, VbRuntimeMapping mapping) {
    this.Using(mapping.Usings);
    if (mapping.Note is { } note)
      this.Report(node, what, mapping.NeedsAttention ? MigrationOutcome.NeedsAttention : MigrationOutcome.Adjusted, note);
  }

  // ---- Member access ------------------------------------------------------------------------------------

  /// <summary>The dotted path of a member access chain rooted at a simple name: <c>My.Computer.FileSystem</c>.</summary>
  private static List<VbToken>? Path(VbExpression expression) {
    var path = new List<VbToken>();
    while (expression is VbMemberAccess { Operator: ".", Target: { } target } access) {
      path.Insert(0, access.Name);
      expression = target;
    }
    if (expression is not VbName { TypeArguments: null } root)
      return null;
    path.Insert(0, root.Token);
    return path;
  }

  // A path into the My namespace the Visual Basic runtime provides; a type the project declares in its own My
  // namespace (My.MyApplication, a module of helpers) is reached as any other type.
  private bool IsMy(List<VbToken>? path)
    => path is { Count: >= 2 } && VbProjectModel.Identifier(path[0]).Equals("My", StringComparison.OrdinalIgnoreCase)
      && this.FindLocal("My") is null && this.MemberOfScope("My") is null
      && _project.ResolveDotted(["My", VbProjectModel.Identifier(path[1])], _file, _type, _ns) is null;

  private CsExpr MemberAccess(VbMemberAccess access, bool callee, IReadOnlyList<CsExpr>? args = null) {
    var identifier = access.Identifier;
    if (access is { Operator: ".", Target: { } sequence } && identifier.Equals("Value", StringComparison.OrdinalIgnoreCase) && this.IsXmlSequence(sequence))
      return new(this.FirstXmlElement(sequence) + ".Value");
    if (access.Operator == "!") {
      var dictionary = access.Target is null ? this.WithTarget() : this.Expr(access.Target).AsPrimary;
      return new(dictionary + "[" + CSharpWriter.String(identifier) + "]");
    }
    if (access.Target is null)
      return new(this.WithTarget() + "." + this.MemberName(this.WithType(), identifier, callee, access.TypeArguments));

    var path = Path(access);
    if (this.IsMy(path))
      return this.My(access, path!, args);
    // The methods of every Object and String, which Visual Basic calls without parentheses; the repair pass finds the others.
    if (!callee && access.TypeArguments is null && Uncalled.FirstOrDefault(m => m.Equals(identifier, StringComparison.OrdinalIgnoreCase)) is { } uncalled
        && (this.IsTypeReference(access.Target) ?? this.TypeSymbolOf(access.Target))?.Find(identifier) is null) {
      var text = this.MemberAccess(access, callee: true).Text;
      return new(text[..^uncalled.Length] + uncalled + "()");
    }
    if (this.ResourceAccessor(access) is { } resource)
      return new(resource);

    if (access.Target is VbKeywordExpression { Keyword: "Global" })
      return new("global::" + CSharpWriter.Name(identifier));

    // VB runtime modules and enums.
    if (access.Target is VbName { Identifier: var holder } runtimeHolder && this.FindLocal(holder) is null && this.MemberOfScope(holder) is null
        && _project.ResolveDotted([holder], _file, _type, _ns) is null) {
      if (holder.Equals("ControlChars", StringComparison.OrdinalIgnoreCase) && VbRuntime.ControlChar(identifier) is { } control)
        return control.Expression;
      if (holder.Equals("MsgBoxResult", StringComparison.OrdinalIgnoreCase) && VbRuntime.MsgBoxResult(identifier) is { } dialog) {
        this.Mapped(access, holder, dialog);
        return dialog.Expression;
      }
      if (holder is "Strings" or "Conversion" or "Interaction" or "Information" or "DateAndTime" or "FileSystem" or "VBMath" or "Financial"
          or "Constants" or "MsgBoxStyle" or "CompareMethod" or "TriState" or "VbStrConv" or "FirstDayOfWeek" or "DateInterval" or "OpenMode" or "AppWinStyle"
          || holder.Equals("Microsoft", StringComparison.Ordinal) && identifier == "VisualBasic")
        this.Using(VisualBasicNamespace);
      _ = runtimeHolder;
    }

    // A project namespace or a type in one: "Root.Sub.Foo", "My.Resources.Name".
    if (path is not null && this.FindLocal(VbProjectModel.Identifier(path[0])) is null && this.MemberOfScope(VbProjectModel.Identifier(path[0])) is null) {
      var parts = path.Select(VbProjectModel.Identifier).ToList();
      var prefix = parts.Take(parts.Count - 1).ToList();
      if (_project.ResolveDotted(parts, _file, _type, _ns) is { } nestedType && _project.ResolveDotted([parts[0]], _file, _type, _ns) is null || _project.ResolveDotted(parts, _file, _type, _ns) is { } type2 && parts.Count > 1 && _project.ResolveNamespace(prefix, _file, _ns) is not null) {
        var resolved = _project.ResolveDotted(parts, _file, _type, _ns)!;
        return new(this.Qualified(path, resolved));
      }
      if (_project.ResolveNamespace(prefix, _file, _ns) is { } ns && _project.ResolveDotted([parts[0]], _file, _type, _ns) is null) {
        if (_project.ModuleMemberIn(ns, parts[^1]) is { } moduleMember)
          return new(this.Spelled(path.Take(path.Count - 1), ns) + "." + CSharpWriter.Name(moduleMember.Owner.Name) + "." + this.MemberText(moduleMember, callee, access.TypeArguments));
        if (_project.Namespaces.TryGetValue(ns + "." + parts[^1], out var inner))
          return new(this.Spelled(path, inner));
      }
    }

    if (identifier.Equals("GetInstance", StringComparison.OrdinalIgnoreCase) && access.Target is VbName provider && ThreadSafeProvider(this.MemberOfScope(provider.Identifier)?.Member.Type) is not null)
      return new(this.Expr(provider).AsPrimary + ".Value");

    var target = access.Target is VbName simple ? this.Name(simple, callee: false) : this.Expr(access.Target);
    var targetType = this.TypeSymbolOf(access.Target);
    var op = access.Operator == "?." ? "?." : ".";
    // A form used through its default instance: "Form2.Show()".
    if (this.IsTypeReference(access.Target) is { } staticType) {
      var member = staticType.Find(identifier);
      if (staticType.IsForm && member is not { IsShared: true } && member?.Kind != VbMemberKind.Type && !IsStaticFormMember(identifier, member)) {
        staticType.UsesDefaultInstance = true;
        return new(target.AsPrimary + ".Default" + op + this.MemberName(staticType, identifier, callee, access.TypeArguments));
      }
      return new(target.AsPrimary + op + this.MemberName(staticType, identifier, callee, access.TypeArguments));
    }
    return new(target.AsPrimary + op + this.MemberName(targetType, identifier, callee, access.TypeArguments));
  }

  private static readonly string[] Uncalled = ["ToString", "GetType", "ToUpper", "ToLower", "GetHashCode"];

  /// <summary>
  /// <c>Global.Root.My.Resources.Resources.Name</c>, as designer code spells a resource: the class the import
  /// generates for <c>My Project\Resources.resx</c>.
  /// </summary>
  private string? ResourceAccessor(VbMemberAccess access) {
    var names = new List<string>();
    VbExpression? e = access;
    while (e is VbMemberAccess { Operator: "." } m) {
      names.Insert(0, m.Identifier);
      e = m.Target;
    }
    if (e is VbName root)
      names.Insert(0, root.Identifier);
    else if (e is not VbKeywordExpression { Keyword: "Global" })
      return null;
    var prefix = (_project.RootNamespace.Length > 0 ? _project.RootNamespace.Split('.') : []).Concat(["My", "Resources", "Resources"]).ToList();
    if (names.Count <= prefix.Count || !names.Take(prefix.Count).SequenceEqual(prefix, StringComparer.OrdinalIgnoreCase) || e is VbName && this.FindLocal(names[0]) is not null)
      return null;
    return string.Join('.', [_project.ResourcesClass, .. names.Skip(prefix.Count).Select(CSharpWriter.Name)]);
  }

  /// <summary>Shared members of <c>Form</c> and <c>Control</c> that a form type name reaches without its default instance.</summary>
  private static bool IsStaticFormMember(string identifier, VbMemberSymbol? member)
    => member is null && identifier is "ActiveForm" or "ModifierKeys" or "MouseButtons" or "MousePosition" or "DefaultFont" or "DefaultBackColor" or "DefaultForeColor"
      or "IsKeyLocked" or "FromHandle" or "FromChildHandle" or "CheckForIllegalCrossThreadCalls" or "ReferenceEquals" or "Equals";

  private string Qualified(List<VbToken> path, VbTypeSymbol type) {
    var names = path.Select(VbProjectModel.Identifier).ToList();
    var chain = new List<VbTypeSymbol>();
    for (var t = type; t is not null && chain.Count < names.Count && !IsOmitted(t, type, names); t = t.Container)
      chain.Insert(0, t);
    var module = this.OmittedModule(type, names);
    for (var i = 0; i < chain.Count; ++i)
      names[names.Count - chain.Count + i] = chain[i].Name;
    if (names.Count > chain.Count && _project.ResolveNamespace(names.Take(names.Count - chain.Count).ToList(), _file, _ns) is { } ns) {
      var spelled = ns.Split('.');
      var count = names.Count - chain.Count;
      for (var i = 0; i < count && i < spelled.Length; ++i)
        names[i] = spelled[spelled.Length - count + i];
    }
    var written = names.Select(CSharpWriter.Name).ToList();
    if (module is not null)
      written.Insert(names.Count - chain.Count, module);
    return string.Join('.', written);
  }

  /// <summary>A namespace path in the project's spelling, as far as the source wrote it.</summary>
  private string Spelled(IEnumerable<VbToken> path, string ns) {
    var written = path.Select(VbProjectModel.Identifier).ToList();
    var spelled = ns.Split('.');
    for (var i = 0; i < written.Count; ++i)
      written[i] = spelled[spelled.Length - written.Count + i];
    return string.Join('.', written.Select(CSharpWriter.Name));
  }

  /// <summary>The project type a name denotes when it is used as a type, not a value: <c>Form2</c> in <c>Form2.Show()</c>.</summary>
  private VbTypeSymbol? IsTypeReference(VbExpression expression) {
    if (expression is VbName name && this.FindLocal(name.Identifier) is null && this.MemberOfScope(name.Identifier) is not { Member.Kind: not VbMemberKind.Type })
      return _project.ResolveDotted([name.Identifier], _file, _type, _ns);
    if (expression is VbMemberAccess && Path(expression) is { } path && this.FindLocal(VbProjectModel.Identifier(path[0])) is null
        && this.MemberOfScope(VbProjectModel.Identifier(path[0])) is not { Member.Kind: not VbMemberKind.Type })
      return _project.ResolveDotted(path.Select(VbProjectModel.Identifier).ToList(), _file, _type, _ns);
    return null;
  }

  private string MemberName(VbTypeSymbol? type, string identifier, bool callee, IReadOnlyList<VbType?>? typeArguments) {
    if (type?.Find(identifier) is { } member)
      return this.MemberText(member, callee, typeArguments);
    if (type == _type && (EventField(type, identifier) ?? BackingField(type, identifier)) is { } field)
      return CSharpWriter.Name(field.Name);
    return this.InQuery(CSharpWriter.Name(identifier)) + this.TypeArguments(typeArguments);
  }

  private string MemberText(VbMemberSymbol member, bool callee, IReadOnlyList<VbType?>? typeArguments) {
    var name = this.InQuery(CSharpWriter.Name(member.Name)) + this.TypeArguments(typeArguments);
    if (!callee && member.Kind == VbMemberKind.Method)
      return name + "()";
    if (!callee && member.IsParameterized)
      return "Get" + member.Name + "()";
    return name;
  }

  private string WithTarget() => _withTargets.Count > 0 ? _withTargets[^1] : throw NotConverted("With", "A member access with '.' outside a With block.");

  private VbTypeSymbol? WithType() => _withTypes.Count > 0 ? _withTypes[^1] : null;

  private readonly List<VbTypeSymbol?> _withTypes = [];

  /// <summary>The project type an expression has, when the converter can tell.</summary>
  private VbTypeSymbol? TypeSymbolOf(VbExpression expression) => expression switch {
    VbKeywordExpression { Keyword: "Me" or "MyClass" } => _type,
    VbKeywordExpression { Keyword: "MyBase" } => _type?.BaseSymbol,
    VbParenthesized p => this.TypeSymbolOf(p.Inner),
    VbCast { Type: { } type } => _project.ResolveType(type, _file, _type, _ns),
    VbNew creation => _project.ResolveType(creation.Type, _file, _type, _ns),
    _ => this.ProjectType(this.InferType(expression)),
  };

  // ---- My -----------------------------------------------------------------------------------------------

  private CsExpr My(VbExpression node, List<VbToken> path, IReadOnlyList<CsExpr>? args) {
    var names = path.Skip(1).Select(VbProjectModel.Identifier).ToList();
    switch (names[0].ToUpperInvariant()) {
      case "SETTINGS": {
        var rest = names.Skip(1).ToList();
        var settings = _project.SettingsClass + ".Default";
        if (rest.Count > 0 && rest[0].Equals("Default", StringComparison.OrdinalIgnoreCase))
          rest.RemoveAt(0);
        if (rest.Count > 0 && rest[0].Equals("Save", StringComparison.OrdinalIgnoreCase) && args is null)
          return new(settings + ".Save()");
        return new(string.Join('.', [settings, .. rest.Select(CSharpWriter.Name)]));
      }
      case "RESOURCES" when names.Count > 2 && names[1].Equals("Resources", StringComparison.OrdinalIgnoreCase):
        names.RemoveAt(1);
        goto case "RESOURCES";
      case "RESOURCES" when names.Count > 2 && _project.ResolveDotted(["My", "Resources", names[1]], _file, _type, _ns) is { } resources:
        return new("My.Resources." + string.Join('.', [CSharpWriter.Name(resources.Name), .. names.Skip(2).Select(CSharpWriter.Name)]));
      case "RESOURCES":
        return new(string.Join('.', [_project.ResourcesClass, .. names.Skip(1).Select(CSharpWriter.Name)]));
      case "FORMS" when names.Count >= 2: {
        var form = _project.ResolveDotted([names[1]], _file, _type, _ns);
        if (form is null)
          throw NotConverted("My.Forms." + names[1], "The form is not part of the project.");
        form.UsesDefaultInstance = true;
        return new(string.Join('.', [CSharpWriter.Name(form.Name) + ".Default", .. names.Skip(2).Select(CSharpWriter.Name)]));
      }
    }
    if (VbRuntime.My(names, args) is { } mapped) {
      this.Mapped(node, "My." + string.Join('.', names.Take(mapped.Consumed)), mapped.Mapping);
      var rest = names.Skip(mapped.Consumed).Select(CSharpWriter.Name).ToList();
      if (rest.Count == 0)
        return mapped.Mapping.Expression with { Text = mapped.Mapping.Expression.Text + (args is not null && mapped.Consumed < names.Count ? "" : "") };
      return new(mapped.Mapping.Expression.AsPrimary + "." + string.Join('.', rest));
    }
    throw NotConverted("My." + string.Join('.', names), "This member of the My namespace has no counterpart.");
  }

  // ---- Invocations --------------------------------------------------------------------------------------

  private CsExpr Invocation(VbInvocation invocation) {
    var target = invocation.Target;
    var arguments = invocation.Arguments;
    var open = invocation.NullConditional ? "?[" : "[";

    // A sequence (XML elements, a query) indexed as Visual Basic indexes a queryable source: ElementAtOrDefault.
    if (!invocation.NullConditional && arguments is [{ Name: null, Value: { } index }] && this.IsSequence(target)) {
      this.Using("System.Linq");
      return new(this.Expr(target).AsPrimary + ".ElementAtOrDefault(" + this.Expr(index).Text + ")");
    }

    // My.Computer.FileSystem.ReadAllText(path) and other My calls.
    if (target is VbMemberAccess && Path(target) is { } path && this.IsMy(path)) {
      var args = arguments.Select(a => a.Value is null ? new CsExpr("") : this.Expr(a.Value)).ToList();
      var names = path.Skip(1).Select(VbProjectModel.Identifier).ToList();
      if (names[0] is not ("Settings" or "Resources" or "Forms") && !names[0].Equals("Settings", StringComparison.OrdinalIgnoreCase)
          && !names[0].Equals("Resources", StringComparison.OrdinalIgnoreCase) && !names[0].Equals("Forms", StringComparison.OrdinalIgnoreCase)) {
        if (VbRuntime.My(names, args) is { } mapped && mapped.Consumed == names.Count) {
          this.Mapped(invocation, "My." + string.Join('.', names), mapped.Mapping);
          return mapped.Mapping.Expression;
        }
      }
      var callee = this.My(target, path, args);
      return new(callee.AsPrimary + "(" + string.Join(", ", args.Select(a => a.Text)) + ")");
    }

    // CallByName(o, "Name", CallType.Get / Method, …) with a literal name is the member access it stands for.
    if (this.CallByName(invocation) is { Type: "GET" or "METHOD" } byName)
      return this.Expr(byName.Member);

    // A VB runtime function called unqualified (Mid, Len, MsgBox) or through its module (Strings.Left).
    if (this.RuntimeFunction(target) is { } function) {
      var args = arguments.Select(a => a.Value is null ? new CsExpr("") : this.Expr(a.Value)).ToList();
      if (arguments.Any(a => a.Name is not null))
        throw NotConverted(function, "Named arguments to " + function + " are not converted.");
      if (VbRuntime.Call(function, args) is { } call) {
        this.Mapped(invocation, function, call);
        return call.Expression;
      }
    }

    // CType-like helpers that are calls in VB: e.g. "Me.Controls(i)" stays a call for the repair pass.
    switch (target) {
      case VbName name when this.FindLocal(name.Identifier) is { } local:
        if (local.IsArray || local.Type is "string")
          return new(local.Name + open + this.Indexes(arguments) + "]");
        return new(local.Name + "(" + this.Arguments(arguments, null) + ")");
      case VbName name when this.MemberOfScope(name.Identifier) is { } found:
        return this.MemberInvocation(this.Name(name, callee: true), found.Member, arguments, open, receiver: null);
      case VbName name when _method?.ResultVariable is { } result && name.Identifier.Equals(_method.Name, StringComparison.OrdinalIgnoreCase)
          && _method.ReturnType is { } returnType && returnType.EndsWith(']'):
        return new(result + open + this.Indexes(arguments) + "]");
      case VbMemberAccess { Operator: "." or "?." } access when access.Target is not null: {
        var receiver = access.Target;
        var symbol = this.IsTypeReference(receiver) ?? this.TypeSymbolOf(receiver);
        var callee = this.MemberAccess(access, callee: true);
        if (symbol?.Find(access.Identifier) is { } member)
          return this.MemberInvocation(callee, member, arguments, open, receiver);
        // String.Chars and StringBuilder.Chars are the indexers of C#.
        if (symbol is null && arguments.Count == 1 && access.Identifier.Equals("Chars", StringComparison.OrdinalIgnoreCase))
          return new(this.Expr(receiver).AsPrimary + (access.Operator == "?." ? "?[" : "[") + this.Indexes(arguments) + "]");
        if (arguments.Count > 0 && !IsTextMethod(access) && this.InferType(access) is { } knownType && (knownType.EndsWith(']') || knownType == "string"))
          return new(callee.AsPrimary + open + this.Indexes(arguments) + "]");
        return new(callee.AsPrimary + (invocation.NullConditional ? "?.Invoke(" : "(") + this.Arguments(arguments, null) + ")");
      }
      case VbMemberAccess { Target: null } withMember: {
        var callee = this.MemberAccess(withMember, callee: true);
        if (this.WithType()?.Find(withMember.Identifier) is { } member)
          return this.MemberInvocation(callee, member, arguments, open, null);
        return new(callee.AsPrimary + "(" + this.Arguments(arguments, null) + ")");
      }
    }

    var targetExpression = target is VbName simple ? this.Name(simple, callee: true) : this.Expr(target);
    var type = this.InferType(target);
    if (type is not null && (type.EndsWith(']') || type == "string"))
      return new(targetExpression.AsPrimary + open + this.Indexes(arguments) + "]");
    if (this.ProjectType(type) is { } projectType && projectType.Members.Values.FirstOrDefault(m => m.IsDefault) is not null)
      return new(targetExpression.AsPrimary + open + this.Indexes(arguments) + "]");
    // A call or a default property of an external type; the repair pass turns the latter into an element access.
    return new(targetExpression.AsPrimary + (invocation.NullConditional ? "?.Invoke(" : "(") + this.Arguments(arguments, null) + ")");
  }

  private CsExpr MemberInvocation(CsExpr callee, VbMemberSymbol member, IReadOnlyList<VbArgument> arguments, string open, VbExpression? receiver) {
    switch (member.Kind) {
      case VbMemberKind.Method:
        return new(callee.AsPrimary + "(" + this.Arguments(arguments, member.Overloads) + ")");
      case VbMemberKind.Property when member.IsParameterized: {
        var prefix = callee.Text[..^member.Name.Length];
        return new(prefix + "Get" + member.Name + "(" + this.Arguments(arguments, null) + ")");
      }
      case VbMemberKind.Property when member.IsDefault:
        // C# names no indexer: Item(i) inside the type is this[i].
        var indexer = CSharpWriter.Name(member.Name);
        return new((callee.Text == indexer ? "this" : callee.Text.EndsWith("." + indexer, StringComparison.Ordinal) ? callee.Text[..^(indexer.Length + 1)] : callee.AsPrimary) + open + this.Indexes(arguments) + "]");
      case VbMemberKind.Field or VbMemberKind.Property:
        if (member.Arrays.Count > 0 || member.Type is VbArrayType || member.Type is VbPredefinedType { Keyword: "String" })
          return new(callee.AsPrimary + open + this.Indexes(arguments) + "]");
        if (this.ProjectType(member.Type is null ? null : this.TypeName(member.Type)) is { } owner && owner.Members.Values.Any(m => m.IsDefault))
          return new(callee.AsPrimary + open + this.Indexes(arguments) + "]");
        return new(callee.AsPrimary + "(" + this.Arguments(arguments, null) + ")");
      case VbMemberKind.Event:
        return new(callee.AsPrimary + "?.Invoke(" + this.Arguments(arguments, null) + ")");
      case VbMemberKind.Type:
        throw NotConverted("Invocation", "A type cannot be invoked.");
    }
    _ = receiver;
    return new(callee.AsPrimary + "(" + this.Arguments(arguments, null) + ")");
  }

  private static bool Accepts(VbMethod method, IReadOnlyList<VbArgument> arguments) {
    var required = method.Parameters.Count(p => !p.Has("Optional") && !p.Has("ParamArray"));
    return arguments.Count >= required && (arguments.Count <= method.Parameters.Count || method.Parameters.Any(p => p.Has("ParamArray")));
  }

  /// <summary>
  /// <c>CallByName(o, "Name", type, args…)</c> with a literal member name: the member access it makes at run time,
  /// as Visual Basic syntax, so that it converts as if written directly. <c>Get</c> reads the property (with its
  /// arguments), <c>Method</c> calls it; for <c>Let</c> and <c>Set</c> <see cref="CallByNameResult.Member"/> is the
  /// assignment target and <see cref="CallByNameResult.Value"/> the value. Null when the call is not of that form.
  /// </summary>
  private CallByNameResult? CallByName(VbInvocation invocation) {
    if (this.RuntimeFunction(invocation.Target) is not { } function || !function.Equals("CallByName", StringComparison.OrdinalIgnoreCase)
        || invocation.Arguments is not [{ Name: null, Value: { } receiver }, { Name: null, Value: VbLiteral { Token: { Kind: VbTokenKind.StringLiteral, Value: string name } literal } }, { Name: null, Value: { } kind }, ..]
        || invocation.Arguments.Skip(3).Any(a => a.Name is not null || a.Value is null || a.LowerBound is not null)
        || name.Length == 0 || !(char.IsLetter(name[0]) || name[0] == '_') || !name.All(c => char.IsLetterOrDigit(c) || c == '_')
        || CallTypeOf(kind) is not { } type)
      return null;
    var token = new VbToken { Kind = VbTokenKind.Identifier, Start = literal.Start, Length = literal.Length, FullStart = literal.FullStart, Line = literal.Line, Column = literal.Column, Text = name, Identifier = name };
    VbExpression member = Positioned(new VbMemberAccess(receiver, ".", token, null), invocation);
    var rest = invocation.Arguments.Skip(3).ToList();
    if (type is "LET" or "SET") {
      if (rest.Count == 0)
        return null;
      if (rest.Count > 1)
        member = Positioned(new VbInvocation(member, rest[..^1]), invocation);
      return new(type, member, rest[^1].Value);
    }
    if (type == "METHOD" || rest.Count > 0)
      member = Positioned(new VbInvocation(member, rest), invocation);
    return new(type, member, null);

    static T Positioned<T>(T node, VbNode at) where T : VbNode {
      node.First = at.First;
      node.Last = at.Last;
      return node;
    }
  }

  /// <summary><c>CallType.Get</c>, <c>vbGet</c> or the value of one (1 Method, 2 Get, 4 Let, 8 Set), upper-cased.</summary>
  private static string? CallTypeOf(VbExpression kind) {
    var member = kind switch {
      VbMemberAccess { Operator: ".", Target: { } holder } access when (holder switch { VbName n => n.Identifier, VbMemberAccess m => m.Identifier, _ => "" })
        .Equals("CallType", StringComparison.OrdinalIgnoreCase) => access.Identifier,
      VbName { Identifier: var constant } when constant.StartsWith("vb", StringComparison.OrdinalIgnoreCase) => constant[2..],
      VbLiteral { Token: { Kind: VbTokenKind.IntegerLiteral, Value: var value } } => System.Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture) switch {
        1 => "Method", 2 => "Get", 4 => "Let", 8 => "Set", _ => null,
      },
      _ => null,
    };
    return member?.ToUpperInvariant() is "GET" or "LET" or "SET" or "METHOD" ? member.ToUpperInvariant() : null;
  }

  private sealed record CallByNameResult(string Type, VbExpression Member, VbExpression? Value);

  /// <summary>The runtime function an invocation target names, if it is one and nothing in scope hides it.</summary>
  private string? RuntimeFunction(VbExpression target) {
    switch (target) {
      // The file imports System.Console, whose method hides the one of a module the project imports.
      case VbName { Identifier: var shared } when _file.Imports.Any(i => i.Equals("System.Console", StringComparison.OrdinalIgnoreCase))
          && (shared.Equals("Write", StringComparison.OrdinalIgnoreCase) || shared.Equals("WriteLine", StringComparison.OrdinalIgnoreCase) || shared.Equals("Beep", StringComparison.OrdinalIgnoreCase)):
        return null;
      case VbName name when VbRuntime.Module(name.Identifier) is not null && this.FindLocal(name.Identifier) is null && this.MemberOfScope(name.Identifier) is null
          && _project.ResolveDotted([name.Identifier], _file, _type, _ns) is null:
        return name.Identifier;
      case VbMemberAccess { Target: VbMemberAccess { Identifier: "VisualBasic", Target: VbName { Identifier: "Microsoft" } or VbMemberAccess { Identifier: "Microsoft", Target: VbKeywordExpression { Keyword: "Global" } } }, Operator: "." } qualified
          when VbRuntime.Module(qualified.Identifier) is not null && this.FindLocal("Microsoft") is null:
        return qualified.Identifier;
      case VbMemberAccess { Target: VbName holder, Operator: "." } access when VbRuntime.Module(access.Identifier) is { } module
          && module.Equals(holder.Identifier, StringComparison.OrdinalIgnoreCase) && this.FindLocal(holder.Identifier) is null && this.MemberOfScope(holder.Identifier) is null:
        return access.Identifier;
    }
    return null;
  }

  private string Indexes(IReadOnlyList<VbArgument> arguments) {
    if (arguments.Any(a => a.Value is null || a.Name is not null))
      throw NotConverted("Element access", "An element access with a named or omitted index is not converted.");
    return string.Join(", ", arguments.Select(a => this.Expr(a.Value!).Text));
  }

  /// <summary>
  /// The arguments of a call to one of <paramref name="overloads"/>. The number of arguments names the method, or else
  /// their types do; where they do not decide, the values are left as they are for C# to choose by.
  /// </summary>
  private string Arguments(IReadOnlyList<VbArgument> arguments, IReadOnlyList<VbMethod>? overloads) {
    var accepting = (overloads ?? []).Where(o => Accepts(o, arguments)).ToList();
    if (accepting.Count < 2)
      return this.Arguments(arguments, accepting.FirstOrDefault() ?? overloads?.FirstOrDefault());
    var types = arguments.Select(a => a.Value is null || IsNothing(a.Value) ? null : this.InferType(a.Value)).ToList();
    int Matches(VbMethod method) => arguments.Select((a, i) => types[i] is { } type && ParameterFor(method, a, i) is { } parameter && this.ParameterType(parameter) == type).Count(m => m);
    return this.Arguments(arguments, accepting.MaxBy(Matches), overloaded: true);
  }

  private static VbParameter? ParameterFor(VbMethod method, VbArgument argument, int index) {
    if (argument.Name is { } name)
      return method.Parameters.FirstOrDefault(p => p.Name.Identifier.Equals(VbProjectModel.Identifier(name), StringComparison.OrdinalIgnoreCase));
    if (index < method.Parameters.Count)
      return method.Parameters[index];
    return method.Parameters.Count > 0 && method.Parameters[^1].Has("ParamArray") ? method.Parameters[^1] : null;
  }

  /// <summary>
  /// Call arguments. Against a known method, a <c>ByRef</c> parameter gets <c>ref</c> where the argument is a
  /// variable, and an omitted argument makes the ones after it named.
  /// </summary>
  private string Arguments(IReadOnlyList<VbArgument> arguments, VbMethod? method, bool overloaded = false) {
    var items = new List<string>();
    var named = false;
    for (var i = 0; i < arguments.Count; ++i) {
      var argument = arguments[i];
      if (argument.Value is null) {
        if (method is null || i >= method.Parameters.Count)
          throw NotConverted("Omitted argument", "An omitted argument needs the parameter it stands for.");
        named = true;
        continue;
      }
      var parameter = method is null ? null : ParameterFor(method, argument, i);
      var type = parameter is null ? null : this.ParameterType(parameter);
      var byRef = parameter is not null && parameter.Has("ByRef");
      var isVariable = byRef && this.IsVariable(argument.Value);
      // A variable passed ByRef receives a value: it stays itself, and C# checks its type.
      var asWritten = parameter is not null && parameter.Has("ParamArray") || isVariable || overloaded && !IsNothing(argument.Value);
      var text = (asWritten ? this.Expr(argument.Value) : this.Converted(argument.Value, type)).Text;
      if (isVariable) {
        var isOut = parameter!.Attributes.SelectMany(a => a.Attributes).Any(a => VbProjectModel.LastName(a.Name) is "Out" or "OutAttribute");
        text = (isOut ? "out " : "ref ") + text;
      } else if (byRef && !overloaded && method!.TypeParameters.Count == 0 && !IsNothing(argument.Value) && argument.Value is VbParenthesized or VbCast or VbLiteral or VbUnary or VbBinary or VbNew)
        // A value has no place to pass: Visual Basic passes a copy, also of a variable in parentheses.
        text = "ref new" + (char.IsLower(type![0]) || parameter!.Type is { } declared && _project.ResolveType(declared, _file, _type, _ns) is not null ? " " + type : "") + "[] { " + text + " }[0]";
      if (argument.Name is { } name)
        items.Add(CSharpWriter.Name(parameter?.Name.Identifier ?? VbProjectModel.Identifier(name)) + ": " + text);
      else if (named && parameter is not null)
        items.Add(CSharpWriter.Name(parameter.Name.Identifier) + ": " + text);
      else
        items.Add(text);
    }
    // An optional ByRef parameter has no default in C#, nor have those before it: the call says what Visual Basic would pass.
    for (var i = 0; method is not null && i <= LastOptionalByRef(method.Parameters); ++i) {
      var parameter = method.Parameters[i];
      if (i < arguments.Count && arguments[i] is { Value: not null, Name: null } || arguments.Any(a => a.Value is not null && a.Name is { } n && VbProjectModel.Identifier(n).Equals(parameter.Name.Identifier, StringComparison.OrdinalIgnoreCase)))
        continue;
      if (parameter.Default is null)
        break;
      var type = this.ParameterType(parameter);
      var value = this.DefaultValue(parameter, type);
      items.Add(CSharpWriter.Name(parameter.Name.Identifier) + ": " + (parameter.Has("ByRef") ? "ref new " + type + "[] { " + value + " }[0]" : value));
    }
    return string.Join(", ", items);
  }

  private static int LastOptionalByRef(IReadOnlyList<VbParameter> parameters) {
    for (var i = parameters.Count - 1; i >= 0; --i)
      if (parameters[i].Has("ByRef") && parameters[i].Default is not null)
        return i;
    return -1;
  }

  /// <summary>Whether C# can pass an expression by reference: a local, a parameter, a field or an array element.</summary>
  private bool IsVariable(VbExpression expression) => expression switch {
    VbName name => this.FindLocal(name.Identifier) is not null || this.MemberOfScope(name.Identifier) is { Member.Kind: VbMemberKind.Field, Member.IsConst: false },
    VbMemberAccess { Target: VbKeywordExpression, Identifier: var member } => _type?.Find(member) is { Kind: VbMemberKind.Field, IsConst: false, WithEvents: false },
    VbInvocation { Target: VbName array } => this.FindLocal(array.Identifier) is { IsArray: true } || this.MemberOfScope(array.Identifier) is { Member.Arrays.Count: > 0 },
    _ => false,
  };

  /// <summary>The project property with parameters an assignment target calls, so it becomes <c>SetX(…)</c>.</summary>
  private VbMemberSymbol? ParameterizedPropertyOf(VbExpression callee) => callee switch {
    VbName name when this.FindLocal(name.Identifier) is null => this.MemberOfScope(name.Identifier) is { Member.IsParameterized: true } found ? found.Member : null,
    VbMemberAccess { Target: { } target } access => (this.IsTypeReference(target) ?? this.TypeSymbolOf(target))?.Find(access.Identifier) is { IsParameterized: true } member ? member : null,
    _ => null,
  };

  /// <summary>The handler of <c>AddHandler</c>: a method group, or for a handler without parameters an anonymous method that takes any.</summary>
  private CsExpr Handler(VbExpression handler) {
    if (handler is VbUnary { Operator: "AddressOf", Operand: var operand }) {
      var method = operand switch {
        VbName name => this.MemberOfScope(name.Identifier)?.Member,
        VbMemberAccess { Target: { } target } access => (this.IsTypeReference(target) ?? this.TypeSymbolOf(target))?.Find(access.Identifier),
        _ => null,
      };
      var group = operand is VbName simple ? this.Name(simple, callee: true) : operand is VbMemberAccess member ? this.MemberAccess(member, callee: true) : this.Expr(operand);
      if (method is { Kind: VbMemberKind.Method } && method.Overloads.All(o => o.Parameters.Count == 0))
        return new("delegate { " + group.AsPrimary + "(); }");
      return group;
    }
    if (handler is VbLambda { Parameters.Count: 0, IsFunction: false } lambda) {
      var text = this.Lambda(lambda).Text;
      return new("delegate " + text[(text.IndexOf("=>", StringComparison.Ordinal) + 2)..].TrimStart() switch {
        var body when body.StartsWith('{') => body,
        var body => "{ " + body + "; }",
      });
    }
    return this.Expr(handler);
  }

  // ---- Operators ----------------------------------------------------------------------------------------

  private CsExpr Unary(VbUnary unary) {
    switch (unary.Operator) {
      case "-":
        return new("-" + this.Expr(unary.Operand).At(CsExpr.Unary), CsExpr.Unary);
      case "+":
        return this.Expr(unary.Operand);
      case "Not": {
        var type = this.InferType(unary.Operand);
        var operand = this.Expr(unary.Operand);
        if (IsIntegral(type))
          return new("~" + operand.At(CsExpr.Unary), CsExpr.Unary);
        if (type == "bool" || type is null && IsBooleanShaped(unary.Operand))
          return new("!" + operand.At(CsExpr.Unary), CsExpr.Unary);
        return new("__Vb.Not(" + operand.Text + ")");
      }
      case "AddressOf":
        return this.Handler(unary);
      case "Await":
        return new("await " + this.Expr(unary.Operand).At(CsExpr.Unary), CsExpr.Unary);
    }
    throw NotConverted(unary.Operator, $"The operator {unary.Operator} is not converted.");
  }

  /// <summary>Whether an expression is a comparison or logical test, whose value is Boolean whatever its operands.</summary>
  private static bool IsBooleanShaped(VbExpression expression) => expression switch {
    VbParenthesized p => IsBooleanShaped(p.Inner),
    VbBinary { Operator: "=" or "<>" or "<" or ">" or "<=" or ">=" or "Is" or "IsNot" or "Like" or "AndAlso" or "OrElse" } => true,
    VbTypeOf => true,
    VbUnary { Operator: "Not", Operand: var operand } => IsBooleanShaped(operand),
    VbLiteral { Token.Keyword: "True" or "False" } => true,
    _ => false,
  };

  private static readonly string[] NumericRank = ["byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "decimal", "float", "double"];

  private static bool IsIntegral(string? type) => type is "byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong";

  private static bool IsFloating(string? type) => type is "float" or "double" or "decimal";

  private static bool IsNumeric(string? type) => IsIntegral(type) || IsFloating(type);

  private static string? Promote(string? left, string? right) {
    if (!IsNumeric(left) || !IsNumeric(right))
      return null;
    var rank = Math.Max(Array.IndexOf(NumericRank, left), Array.IndexOf(NumericRank, right));
    var type = NumericRank[rank];
    // C# arithmetic on byte and short gives int.
    return Array.IndexOf(NumericRank, type) < 4 ? "int" : type;
  }

  private CsExpr Binary(VbBinary binary) {
    var op = binary.Operator;
    switch (op) {
      case "&":
        return this.Concat(binary);
      case "AndAlso":
        return this.Infix(binary, "&&", CsExpr.And);
      case "OrElse":
        return this.Infix(binary, "||", CsExpr.Or);
      case "And":
        return this.Infix(binary, "&", CsExpr.BitAnd);
      case "Or":
        return this.Infix(binary, "|", CsExpr.BitOr);
      case "Xor":
        return this.Infix(binary, "^", CsExpr.BitXor);
      case "+":
        return this.Sum(binary);
      case "-":
        return this.Infix(binary, op, CsExpr.Additive);
      case "*":
        return this.Infix(binary, op, CsExpr.Multiplicative);
      case "Mod":
        return this.Infix(binary, "%", CsExpr.Multiplicative);
      case "<<":
      case ">>":
        return this.Infix(binary, op, CsExpr.Shift);
      case "/": {
        var left = this.InferType(binary.Left);
        var right = this.InferType(binary.Right);
        if (IsFloating(left) || IsFloating(right))
          return this.Infix(binary, "/", CsExpr.Multiplicative);
        if (IsIntegral(left) && IsIntegral(right))
          return new("(double)" + this.Expr(binary.Left).At(CsExpr.Unary) + " / " + this.Expr(binary.Right).At(CsExpr.Multiplicative + 1), CsExpr.Multiplicative);
        return new("__Vb.Divide(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ")");
      }
      case "\\": {
        if (IsIntegral(this.InferType(binary.Left)) && IsIntegral(this.InferType(binary.Right)))
          return this.Infix(binary, "/", CsExpr.Multiplicative);
        return new("__Vb.IntDiv(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ")");
      }
      case "^":
        this.Using("System");
        return new("Math.Pow(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ")");
      case "Is":
      case "IsNot": {
        var negated = op == "IsNot";
        if (IsNothing(binary.Right))
          return new(this.Expr(binary.Left).At(CsExpr.Relational) + (negated ? " is not null" : " is null"), CsExpr.Relational);
        if (IsNothing(binary.Left))
          return new(this.Expr(binary.Right).At(CsExpr.Relational) + (negated ? " is not null" : " is null"), CsExpr.Relational);
        // Beside an Object, == means the comparison of the values: only the types say which it is.
        if (this.InferType(binary.Left) is null or "object" || this.InferType(binary.Right) is null or "object")
          return new((negated ? "!" : "") + "__Vb.Is(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ")", negated ? CsExpr.Unary : CsExpr.Primary);
        return this.Infix(binary, negated ? "!=" : "==", CsExpr.Equality);
      }
      case "Like":
        this.Using(CompilerServices);
        this.Using(VisualBasicNamespace);
        return new("LikeOperator.LikeString(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ", CompareMethod." + (_file.Options.CompareText ? "Text" : "Binary") + ")");
      case "=":
      case "<>":
      case "<":
      case ">":
      case "<=":
      case ">=":
        return this.Comparison(binary);
    }
    throw NotConverted(op, $"The operator {op} is not converted.");
  }

  private CsExpr Infix(VbBinary binary, string op, int precedence)
    => new(this.Expr(binary.Left).At(precedence) + " " + op + " " + this.Expr(binary.Right).At(precedence + 1), precedence);

  private static bool IsNothing(VbExpression expression) => expression is VbLiteral { Token.Keyword: "Nothing" };

  private static bool IsEmptyString(VbExpression expression) => expression is VbLiteral { Token: { Kind: VbTokenKind.StringLiteral, Value: "" } }
    || expression is VbMemberAccess { Target: VbTypeExpression { Type: VbPredefinedType { Keyword: "String" } }, Identifier: "Empty" }
    || expression is VbMemberAccess { Target: VbName { Identifier: "String" }, Identifier: "Empty" };

  private CsExpr Comparison(VbBinary binary) {
    var op = binary.Operator;
    var leftType = this.InferType(binary.Left);
    var rightType = this.InferType(binary.Right);
    var strings = leftType == "string" || rightType == "string";
    // VB compares Nothing and "" as equal strings.
    if (op is "=" or "<>") {
      VbExpression? other = null;
      if (IsEmptyString(binary.Right) || IsNothing(binary.Right) && leftType == "string")
        other = binary.Left;
      else if (IsEmptyString(binary.Left) || IsNothing(binary.Left) && rightType == "string")
        other = binary.Right;
      if (other is not null && (this.InferType(other) is "string" or null) && !IsNothing(other) && !IsEmptyString(other)) {
        var test = (this.InferType(other) is null ? "__Vb.Empty(" : "string.IsNullOrEmpty(") + this.Expr(other).Text + ")";
        return op == "=" ? new(test) : new("!" + test, CsExpr.Unary);
      }
      if (IsNothing(binary.Right) || IsNothing(binary.Left)) {
        var value = IsNothing(binary.Right) ? binary.Left : binary.Right;
        var type = this.InferType(value);
        // Comparing a value type to Nothing compares it to its default value.
        var nothing = type is not null && !IsReferenceTypeName(type) && !type.EndsWith('?') && this.ProjectType(type) is not { Kind: "Class" or "Interface" or "Delegate" } ? "default(" + type + ")" : "null";
        return new(this.Expr(value).At(CsExpr.Relational) + (op == "=" ? " == " : " != ") + nothing, CsExpr.Equality);
      }
    }
    var cs = op switch { "=" => "==", "<>" => "!=", _ => op };
    if (_file.Options.CompareText && MayBeText(leftType) && MayBeText(rightType) && !(leftType == "string" && rightType == "string"))
      return TextPlaceholder(cs, this.Expr(binary.Left).Text, this.Expr(binary.Right).Text);
    if (strings && _file.Options.CompareText) {
      this.Using("System");
      var left = this.Expr(binary.Left).Text;
      var right = this.Expr(binary.Right).Text;
      if (op is "=" or "<>")
        return op == "=" ? new("string.Equals(" + left + ", " + right + ", StringComparison.CurrentCultureIgnoreCase)")
          : new("!string.Equals(" + left + ", " + right + ", StringComparison.CurrentCultureIgnoreCase)", CsExpr.Unary);
      return new("string.Compare(" + left + ", " + right + ", StringComparison.CurrentCultureIgnoreCase) " + cs + " 0", CsExpr.Relational);
    }
    if (strings && op is not ("=" or "<>") && leftType == "string" && rightType == "string")
      return new("string.CompareOrdinal(" + this.Expr(binary.Left).Text + ", " + this.Expr(binary.Right).Text + ") " + cs + " 0", CsExpr.Relational);
    var precedence = op is "=" or "<>" ? CsExpr.Equality : CsExpr.Relational;
    return new(this.Expr(binary.Left).At(precedence) + " " + cs + " " + this.Expr(binary.Right).At(precedence + 1), precedence);
  }

  /// <summary>Whether an operand of an inferred type can be a string, which <c>Option Compare Text</c> compares ignoring the case.</summary>
  private static bool MayBeText(string? type) => type is null or "string" or "object" or "char";

  /// <summary>A comparison under <c>Option Compare Text</c> that ignores the case if its operands turn out to be strings.</summary>
  private static CsExpr TextPlaceholder(string op, string left, string right)
    => new("__Vb.Text" + VbSemanticRepair.LateBoundName(op) + "(" + left + ", " + right + ")");

  /// <summary><c>a &amp; b &amp; c</c>: <c>+</c> when a string starts the chain, else <c>string.Concat</c>, which takes any operands.</summary>
  private CsExpr Concat(VbBinary binary) {
    var items = new List<VbExpression>();
    void Flatten(VbExpression e) {
      if (e is VbBinary { Operator: "&" } inner) {
        Flatten(inner.Left);
        Flatten(inner.Right);
      } else
        items.Add(e);
    }
    Flatten(binary);
    var types = items.Select(this.InferType).ToList();
    // A date, an enum value and an Object read differently in C#, and only the types say which operand is one.
    if (items.Zip(types).Any(i => !JoinsAlike(i.Second) && !IsNothing(i.First)))
      return new("__Vb.Concat(" + string.Join(", ", items.Select(i => this.Expr(i).Text)) + ")");
    if (types[0] == "string" || types[1] == "string") {
      var parts = items.Select((item, i) => {
        var text = IsNothing(item) ? new CsExpr("\"\"") : this.Expr(item);
        return i == 0 ? text.At(CsExpr.Additive) : text.At(CsExpr.Additive + 1);
      });
      return new(string.Join(" + ", parts), CsExpr.Additive);
    }
    return new("string.Concat(" + string.Join(", ", items.Select(i => this.Expr(i).Text)) + ")");
  }

  /// <summary>Whether C# joins a value of an inferred type to a string as Visual Basic does.</summary>
  private static bool JoinsAlike(string? type) => type is "string" or "char" or "bool" || IsNumeric(type);

  /// <summary>
  /// <c>a + b + c</c>. Two strings are joined and two numbers added in both languages; a string beside a number is added
  /// as the number it holds, and beside an <c>Object</c> the values decide, so other operands wait for their types.
  /// </summary>
  private CsExpr Sum(VbBinary binary) {
    var items = new List<VbExpression>();
    for (VbExpression left = binary; ; left = ((VbBinary)left).Left)
      if (left is VbBinary { Operator: "+" } sum)
        items.Insert(0, sum.Right);
      else {
        items.Insert(0, left);
        break;
      }
    var types = items.Select(this.InferType).ToList();
    if (types.All(IsNumeric) || types.All(t => t is "string" or "char") && (types[0] == "string" || types[1] == "string"))
      return this.Infix(binary, "+", CsExpr.Additive);
    return new("__Vb.Add(" + string.Join(", ", items.Select(i => this.Expr(i).Text)) + ")");
  }

  // ---- Conversions ----------------------------------------------------------------------------------------

  private static readonly Dictionary<string, string> IntrinsicTypes = new(StringComparer.Ordinal) {
    ["CBool"] = "bool", ["CByte"] = "byte", ["CChar"] = "char", ["CDate"] = "DateTime", ["CDbl"] = "double", ["CDec"] = "decimal",
    ["CInt"] = "int", ["CLng"] = "long", ["CObj"] = "object", ["CSByte"] = "sbyte", ["CShort"] = "short", ["CSng"] = "float",
    ["CStr"] = "string", ["CUInt"] = "uint", ["CULng"] = "ulong", ["CUShort"] = "ushort",
  };

  /// <summary>The <c>Conversions</c> method that converts to a C# type with VB's rules.</summary>
  private static string? ConversionMethod(string type) => type switch {
    "bool" => "ToBoolean", "byte" => "ToByte", "char" => "ToChar", "DateTime" => "ToDate", "double" => "ToDouble", "decimal" => "ToDecimal",
    "int" => "ToInteger", "long" => "ToLong", "sbyte" => "ToSByte", "short" => "ToShort", "float" => "ToSingle", "string" => "ToString",
    "uint" => "ToUInteger", "ulong" => "ToULong", "ushort" => "ToUShort", _ => null,
  };

  private CsExpr Cast(VbCast cast) {
    switch (cast.Keyword) {
      case "TryCast":
        return new(this.Expr(cast.Operand).At(CsExpr.Relational) + " as " + this.TypeName(cast.Type!), CsExpr.Relational);
      case "DirectCast":
        return new("(" + this.TypeName(cast.Type!) + ")" + this.Expr(cast.Operand).At(CsExpr.Unary), CsExpr.Unary);
      case "CType":
        return this.Convert(cast.Operand, this.TypeName(cast.Type!), explicitly: true);
    }
    return this.Convert(cast.Operand, IntrinsicTypes[cast.Keyword], explicitly: true);
  }

  /// <summary>A value converted to <paramref name="target"/> with VB's rules: rounding to even for integers, parsing for strings.</summary>
  private CsExpr Convert(VbExpression value, string target, bool explicitly) {
    var source = this.InferType(value);
    var operand = this.Expr(value);
    if (source == target)
      return operand;
    if (target == "object")
      return new("(object)" + operand.At(CsExpr.Unary), CsExpr.Unary);
    if (IsNothing(value))
      return new(IsReferenceTypeName(target) ? "null" : "default(" + target + ")");
    if (target == "string") {
      if (source == "char" || IsNumeric(source) || source == "bool")
        return new(operand.AsPrimary + ".ToString()");
      this.Using(CompilerServices);
      return new("Conversions.ToString(" + operand.Text + ")");
    }
    if (IsIntegral(target) || target is "char") {
      if (IsFloating(source)) {
        this.Using("System");
        // By way of int, see VbArithmetic; a decimal is checked by its own conversion.
        return new("(" + target + ")" + (source != "decimal" && target is ("byte" or "sbyte" or "short" or "ushort") ? "(int)" : "") + "Math.Round(" + operand.Text + ")", CsExpr.Unary);
      }
      if (IsIntegral(source) || source == "char" && target != "char" && false)
        return new("(" + target + ")" + operand.At(CsExpr.Unary), CsExpr.Unary);
      if (this.ProjectType(source) is { Kind: "Enum" })
        return new("(" + target + ")" + operand.At(CsExpr.Unary), CsExpr.Unary);
    }
    if (IsFloating(target) && IsNumeric(source))
      return new("(" + target + ")" + operand.At(CsExpr.Unary), CsExpr.Unary);
    if (ConversionMethod(target) is { } method && (source is null or "string" or "object" or "bool" || IsNumeric(source) || source == "char")) {
      this.Using(CompilerServices);
      return new("Conversions." + method + "(" + operand.Text + ")");
    }
    _ = explicitly;
    return new("(" + target + ")" + operand.At(CsExpr.Unary), CsExpr.Unary);
  }

  /// <summary>
  /// A value assigned or passed where <paramref name="target"/> is expected. VB converts implicitly where C# does not:
  /// <c>Nothing</c> is the default value, literals take the target's type, and narrowing conversions become explicit.
  /// </summary>
  private CsExpr Converted(VbExpression value, string? target) {
    if (target is null)
      return this.Expr(value);
    if (IsNothing(value))
      return new(IsReferenceTypeName(target) || target.EndsWith('?') || this.ProjectType(target) is { Kind: "Class" or "Interface" or "Delegate" } ? "null" : "default");
    if (value is VbCollectionLiteral literal && target.EndsWith(']'))
      return new(this.ArrayInitializer(literal, target));
    if (value is VbTuple tuple)
      return this.Tuple(tuple, target);
    switch (value) {
      case VbLiteral { Token: { Kind: VbTokenKind.FloatingLiteral, LiteralType: VbLiteralType.Double } token } when target is "float" or "decimal":
        return new(((double)token.Value!).ToString("R", CultureInfo.InvariantCulture) + (target == "float" ? "f" : "m"));
      case VbLiteral { Token: { Kind: VbTokenKind.IntegerLiteral } } when target is "float" or "double" or "decimal" or "long" or "ulong" or "uint":
        return this.Expr(value);
      case VbLiteral { Token: { Kind: VbTokenKind.StringLiteral, Value: string { Length: 1 } s } } when target == "char":
        return new(CSharpWriter.Char(s[0]));
      case VbLiteral { Token.Kind: VbTokenKind.IntegerLiteral } when target is "byte" or "sbyte" or "short" or "ushort" or "int":
        return this.Expr(value);
    }
    var source = this.InferType(value);
    if (source is null || source == target)
      return this.Expr(value);
    if (target == "string" && source == "char")
      return new(this.Expr(value).AsPrimary + ".ToString()");
    // Narrowing conversions VB does implicitly (Option Strict Off).
    if (IsIntegral(target) && (IsFloating(source) || source == "string") || IsNumeric(target) && source == "string" || target == "bool" && source == "string"
        || target == "float" && source is "double" or "decimal" || target == "decimal" && source is "double" or "float"
        || IsIntegral(target) && IsIntegral(source) && Array.IndexOf(NumericRank, source) > Array.IndexOf(NumericRank, target)
        || target == "string" && (IsNumeric(source) || source == "bool"))
      return this.Convert(value, target, explicitly: false);
    if (IsIntegral(source) && this.ProjectType(target) is { Kind: "Enum" })
      return new("(" + target + ")" + this.Expr(value).At(CsExpr.Unary), CsExpr.Unary);
    return this.Expr(value);
  }

  /// <summary>A tuple; each element converts to the element type of the tuple <paramref name="target"/>.</summary>
  private CsExpr Tuple(VbTuple tuple, string? target) {
    var types = target is null ? [] : TupleElementTypes(target);
    return new("(" + string.Join(", ", tuple.Elements.Select((e, i) => (e.Name is { } name ? CSharpWriter.Name(VbProjectModel.Identifier(name)) + ": " : "")
      + (types.Count == tuple.Elements.Count ? this.Converted(e.Value!, types[i]).Text : IsNothing(e.Value!) ? "default" : this.Expr(e.Value!).Text))) + ")");
  }

  /// <summary>The element types of a C# tuple type, <c>int</c> and <c>List&lt;string&gt;</c> for <c>(int X, List&lt;string&gt; Y)</c>; empty for any other type.</summary>
  private static List<string> TupleElementTypes(string type) {
    type = type.TrimEnd('?');
    var result = new List<string>();
    if (!type.StartsWith('(') || !type.EndsWith(')'))
      return result;
    var depth = 0;
    var start = 1;
    var end = -1;
    for (var i = 1; i < type.Length; ++i)
      switch (type[i]) {
        case '(' or '<' or '[':
          ++depth;
          break;
        case ',' or ')' when depth == 0:
          result.Add(type[start..(end < 0 ? i : end)]);
          start = i + 2;
          end = -1;
          break;
        case ')' or '>' or ']':
          --depth;
          break;
        case ' ' when depth == 0 && i > start:
          end = i;
          break;
      }
    return result;
  }

  // ---- Creation -------------------------------------------------------------------------------------------

  private CsExpr New(VbNew creation) {
    var type = this.TypeName(creation.Type);
    var args = creation.Arguments is null ? "()" : "(" + this.Arguments(creation.Arguments, this.ConstructorsOf(creation.Type)) + ")";
    if (creation.Members is { } members)
      return new("new " + type + args + " { " + string.Join(", ", members.Select(this.FieldInitializer)) + " }");
    if (creation.Collection is { } collection)
      return new("new " + type + args + " { " + string.Join(", ", collection.Items.Select(i => this.CollectionItem(i, type))) + " }");
    if (creation.Arguments is not { Count: > 0 } && ThreadSafeProvider(creation.Type) is { } provided)
      return new("new " + type + "(() => new " + this.TypeName(provided) + "())");
    return new("new " + type + args);
  }

  /// <summary>
  /// An item of <c>From { … }</c>: braces around it are the arguments of <c>Add</c>, and braces inside those an array.
  /// Values convert to the type arguments of the collection, as in Visual Basic.
  /// </summary>
  private string CollectionItem(VbExpression item, string type) {
    var open = type.IndexOf('<');
    var types = open >= 0 && type.EndsWith('>') ? TupleElementTypes("(" + type[(open + 1)..^1] + ")") : [];
    if (item is not VbCollectionLiteral pair)
      return types.Count == 1 ? this.Converted(item, types[0]).Text : this.Expr(item).Text;
    return "{ " + string.Join(", ", pair.Items.Select((value, i) => types.Count == pair.Items.Count ? this.Converted(value, types[i]).Text : this.Expr(value).Text)) + " }";
  }

  /// <summary><c>{1, 2}</c> alone: an array of the items' common type, of <c>Object</c> where they have none.</summary>
  private CsExpr ArrayLiteral(VbCollectionLiteral literal) {
    var types = literal.Items.Select(this.InferType).ToList();
    var mixed = types.Count == 0 || types.All(t => t is not null) && types.Distinct().Count() > 1 && !types.All(IsNumeric);
    return new((mixed ? "new object[] { " : "new[] { ") + string.Join(", ", literal.Items.Select(i => this.Expr(i).Text)) + " }");
  }

  private List<VbMethod> ConstructorsOf(VbType type) => _project.ResolveType(type, _file, _type, _ns) is { } symbol ? ConstructorsOf(symbol) : [];

  private static List<VbMethod> ConstructorsOf(VbTypeSymbol symbol)
    => [.. symbol.Parts.Select(p => p.Declaration).OfType<VbTypeBlock>().SelectMany(b => b.Members).OfType<VbMethod>().Where(m => m.Kind == VbMethodKind.Constructor && !m.Has("Shared"))];

  private CsExpr ArrayCreation(VbArrayCreation array) {
    var element = this.TypeName(array.Element);
    var rest = string.Concat(array.Ranks.Skip(1).Select(r => "[" + new string(',', r - 1) + "]"));
    if (array.Bounds is { } bounds) {
      var lengths = string.Join(", ", bounds.Select(this.Length));
      if (array.Initializer.Items.Count == 0)
        return new("new " + element + "[" + lengths + "]" + rest);
      return new("new " + element + "[" + lengths + "]" + rest + " " + this.InitializerItems(array.Initializer, array.Ranks[0], element + rest));
    }
    var type = element + "[" + new string(',', array.Ranks[0] - 1) + "]" + rest;
    return new(this.ArrayInitializer(array.Initializer, type));
  }

  /// <summary><c>new T[] { … }</c> for a collection literal assigned to the array type <paramref name="arrayType"/>.</summary>
  private string ArrayInitializer(VbCollectionLiteral literal, string arrayType) {
    var open = arrayType.IndexOf('[');
    var close = arrayType.IndexOf(']', open);
    var rank = close - open;
    var element = arrayType[..open] + arrayType[(close + 1)..];
    if (literal.Items.Count == 0)
      return "new " + arrayType[..open] + "[" + string.Join(",", Enumerable.Repeat("0", rank)) + "]" + arrayType[(close + 1)..];
    return "new " + arrayType + " " + this.InitializerItems(literal, rank, element);
  }

  private string InitializerItems(VbCollectionLiteral literal, int rank, string element) {
    string Items(VbCollectionLiteral level, int depth) {
      if (depth > 1)
        return "{ " + string.Join(", ", level.Items.Select(i => i is VbCollectionLiteral inner ? Items(inner, depth - 1) : this.Expr(i).Text)) + " }";
      return "{ " + string.Join(", ", level.Items.Select(i => i is VbCollectionLiteral inner && element.EndsWith(']') ? this.ArrayInitializer(inner, element) : this.Converted(i, element).Text)) + " }";
    }
    return Items(literal, rank);
  }

  // ---- Lambdas and interpolation ---------------------------------------------------------------------------

  private CsExpr Lambda(VbLambda lambda, bool declareResult = false) {
    var prefix = lambda.Modifiers.Any(m => m.Equals("Async", StringComparison.OrdinalIgnoreCase)) ? "async " : "";
    if (declareResult && lambda.ReturnType is { } result && lambda.Parameters.All(p => p.Type is not null))
      prefix += this.TypeName(result) + " ";
    var typed = lambda.Parameters.Any(p => p.Type is not null || p.Has("ByRef"));
    var parameters = typed ? "(" + this.ParameterList(lambda.Parameters) + ")"
      : lambda.Parameters.Count == 1 ? CSharpWriter.Name(lambda.Parameters[0].Name.Identifier)
      : "(" + string.Join(", ", lambda.Parameters.Select(p => CSharpWriter.Name(p.Name.Identifier))) + ")";

    var outerMethod = _method;
    var outerBreakables = _breakables.ToList();
    // The lambda's statements tag their own lines; the statement around it keeps its line.
    var outerLine = _source.Line;
    this.PushScope();
    foreach (var parameter in lambda.Parameters)
      this.Declare(parameter.Name.Identifier, parameter.Type is null ? null : this.ParameterType(parameter));
    try {
      if (lambda.Body is { } body)
        return new(prefix + parameters + " => " + this.Expr(body).At(CsExpr.Lambda), CsExpr.Lambda);
      _method = new() {
        Name = "", IsFunction = lambda.IsFunction, IsShared = outerMethod?.IsShared ?? false,
        ReturnType = lambda.ReturnType is null ? null : this.TypeName(lambda.ReturnType),
      };
      _breakables.Clear();
      if (lambda.Statement is { } statement && statement is VbExpressionStatement or VbAssignment) {
        var single = new CSharpWriter { Indent = 0, NewLine = _w.NewLine, Source = _source };
        var main = _w;
        _w = single;
        try {
          this.StatementCore(statement);
        } finally {
          _w = main;
        }
        var text = single.ToString().TrimEnd();
        if (!text.Contains('\n') && text.EndsWith(';'))
          return new(prefix + parameters + " => " + text[..^1], CsExpr.Lambda);
        return new(prefix + parameters + " => { " + text + " }", CsExpr.Lambda);
      }
      var block = lambda.Block ?? (lambda.Statement is { } one ? [one] : []);
      var writer = new CSharpWriter { Indent = _w.Indent + 1, NewLine = _w.NewLine, Source = _source };
      var outer = _w;
      _w = writer;
      try {
        this.Statements(block);
        this.Flush(_tree.Tokens[lambda.Last].Start);
      } finally {
        _w = outer;
      }
      var indent = new string(' ', _w.Indent * 4);
      return new(prefix + parameters + " =>" + _w.NewLine + indent + "{" + _w.NewLine + writer + indent + "}", CsExpr.Lambda);
    } finally {
      this.PopScope();
      _method = outerMethod;
      _breakables.Clear();
      _breakables.AddRange(outerBreakables);
      _source.Line = outerLine;
    }
  }

  private CsExpr Interpolated(VbInterpolatedString interpolated) {
    var text = new System.Text.StringBuilder("$\"");
    foreach (var part in interpolated.Parts) {
      if (part.Expression is null) {
        text.Append(CSharpWriter.InterpolationText(part.Text ?? ""));
        continue;
      }
      var value = this.Expr(part.Expression);
      text.Append('{').Append(value.Precedence <= CsExpr.Conditional ? "(" + value.Text + ")" : value.Text);
      if (part.Alignment is { } alignment)
        text.Append(',').Append(alignment.Trim());
      if (part.Format is { } format)
        text.Append(':').Append(format);
      text.Append('}');
    }
    return new(text.Append('"').ToString());
  }

  // ---- Types of expressions --------------------------------------------------------------------------------

  /// <summary>The C# type of an expression where the source tells it; null when only the semantic pass can.</summary>
  private string? InferType(VbExpression expression) {
    switch (expression) {
      case VbLiteral literal:
        return literal.Token.Kind switch {
          VbTokenKind.StringLiteral => "string",
          VbTokenKind.CharacterLiteral => "char",
          VbTokenKind.DateLiteral => "DateTime",
          VbTokenKind.DecimalLiteral => "decimal",
          VbTokenKind.FloatingLiteral => literal.Token.LiteralType == VbLiteralType.Single ? "float" : "double",
          VbTokenKind.IntegerLiteral => literal.Token.LiteralType switch {
            VbLiteralType.Long => "long", VbLiteralType.Short => "short", VbLiteralType.UShort => "ushort", VbLiteralType.UInteger => "uint",
            VbLiteralType.ULong => "ulong", _ => "int",
          },
          VbTokenKind.Keyword when literal.Token.Keyword is "True" or "False" => "bool",
          _ => null,
        };
      case VbInterpolatedString:
        return "string";
      case VbQuery query:
        return this.InferType(query);
      case VbXmlMemberAccess axis:
        return axis.Axis == VbXmlAxis.Attribute ? "string" : XmlSequence;
      case VbGetXmlNamespace:
        return "XNamespace";
      case VbMemberAccess { Operator: ".", Target: { } sequence } value when value.Identifier.Equals("Value", StringComparison.OrdinalIgnoreCase) && this.IsXmlSequence(sequence):
        return "string";
      case VbInvocation { Arguments: [{ Name: null, Value: not null }], NullConditional: false } element when this.IsSequence(element.Target):
        return ElementTypeOf(this.InferType(element.Target));
      case VbXmlLiteral xml:
        return xml.Root switch {
          VbXmlDocument => "XDocument",
          VbXmlComment => "XComment",
          VbXmlCData => "XCData",
          VbXmlProcessingInstruction => "XProcessingInstruction",
          _ => "XElement",
        };
      case VbParenthesized parenthesized:
        return this.InferType(parenthesized.Inner);
      case VbTuple tuple: {
        var elements = tuple.Elements.Select(e => (Type: this.InferType(e.Value!), Name: e.Name is { } name ? VbProjectModel.Identifier(name) : (e.Value as VbName)?.Identifier ?? (e.Value as VbMemberAccess)?.Identifier)).ToList();
        return elements.Any(e => e.Type is null) ? null : "(" + string.Join(", ", elements.Select(e => e.Type + (e.Name is null ? "" : " " + CSharpWriter.Name(e.Name)))) + ")";
      }
      case VbName name: {
        if (this.FindLocal(name.Identifier) is { } local)
          return local.Type;
        if (_method?.ResultVariable is not null && name.Identifier.Equals(_method.Name, StringComparison.OrdinalIgnoreCase))
          return _method.ReturnType;
        if (this.MemberOfScope(name.Identifier) is { } member)
          return this.MemberType(member.Member);
        if (VbRuntime.Constant(name.Identifier) is { } constant)
          return constant.Expression.Text.StartsWith('"') ? "string" : constant.Expression.Text.StartsWith("DateTime.", StringComparison.Ordinal) ? "DateTime" : null;
        return null;
      }
      case VbKeywordExpression { Keyword: "Me" or "MyClass" }:
        return _type?.Name;
      case VbMemberAccess access when access.Target is not null: {
        if (access.Target is VbName { Identifier: "ControlChars" } || access.Target is VbName { Identifier: "vbCrLf" })
          return "string";
        if (IsTextMethod(access))
          return "string";
        if (access.Identifier is "Length" or "Count" && access.Target is not null && this.InferType(access.Target) is { } owner && (owner == "string" || owner.EndsWith(']')))
          return "int";
        var symbol = this.IsTypeReference(access.Target!) ?? this.TypeSymbolOf(access.Target!);
        return symbol?.Find(access.Identifier) is { } member ? this.MemberType(member) : null;
      }
      case VbMemberAccess { Target: null } withAccess:
        return this.WithType()?.Find(withAccess.Identifier) is { } withMember ? this.MemberType(withMember) : null;
      case VbInvocation invocation: {
        if (this.RuntimeFunction(invocation.Target) is { } function)
          return function.ToUpperInvariant() switch {
            "LEN" or "INSTR" or "INSTRREV" or "ASC" or "ASCW" or "UBOUND" or "LBOUND" or "YEAR" or "MONTH" or "DAY" or "HOUR" or "MINUTE" or "SECOND" or "WEEKDAY" => "int",
            "MID" or "LEFT" or "RIGHT" or "TRIM" or "LTRIM" or "RTRIM" or "SPACE" or "STR" or "HEX" or "OCT" or "FORMAT" or "REPLACE" or "STRDUP" or "STRREVERSE" or "JOIN" or "FORMATNUMBER" => "string",
            // Of a Char they return a Char.
            "UCASE" or "LCASE" => invocation.Arguments is [{ Value: { } character }] ? this.InferType(character) switch { null => null, "char" => "char", _ => "string" } : null,
            "CHR" or "CHRW" or "GETCHAR" => "char",
            "VAL" => "double",
            "ISNUMERIC" or "ISNOTHING" or "ISDATE" or "ISDBNULL" or "ISARRAY" => "bool",
            _ => null,
          };
        if (invocation.Target is VbMemberAccess { Target: not null } text && IsTextMethod(text) && this.MethodNamed(text) is null)
          return "string";
        var type = this.InferType(invocation.Target);
        switch (invocation.Target) {
          case VbName name when this.FindLocal(name.Identifier) is { IsArray: true } array:
            return array.ElementType;
          case VbName name when this.MemberOfScope(name.Identifier) is { Member: { Kind: VbMemberKind.Field, Arrays.Count: > 0 } field }:
            return field.Type is null ? null : this.TypeName(field.Type);
        }
        // The arguments are those of a method, or index what it or a property returns.
        if (invocation.Arguments.Count == 0 || this.MethodNamed(invocation.Target) is { } called && called.Overloads.Any(o => o.Parameters.Count > 0))
          return type;
        if (type == "string")
          return "char";
        if (type is not null && type.EndsWith(']'))
          return type[..type.LastIndexOf('[')];
        return type;
      }
      case VbUnary { Operator: "Not" } not:
        return this.InferType(not.Operand) is var operand && (operand == "bool" || IsIntegral(operand)) ? operand : IsBooleanShaped(not.Operand) ? "bool" : null;
      case VbUnary { Operator: "-" or "+" } sign:
        return this.InferType(sign.Operand);
      case VbBinary binary:
        switch (binary.Operator) {
          case "&":
            return "string";
          case "=" or "<>" or "<" or ">" or "<=" or ">=" or "Is" or "IsNot" or "Like" or "AndAlso" or "OrElse":
            return "bool";
          case "And" or "Or" or "Xor": {
            var left = this.InferType(binary.Left);
            var right = this.InferType(binary.Right);
            return left == "bool" && right == "bool" ? "bool" : Promote(left, right);
          }
          case "^":
            return "double";
          case "/": {
            var left = this.InferType(binary.Left);
            var right = this.InferType(binary.Right);
            return IsIntegral(left) && IsIntegral(right) ? "double" : Promote(left, right);
          }
          case "+": {
            var left = this.InferType(binary.Left);
            var right = this.InferType(binary.Right);
            return left == "string" && right is "string" or "char" || right == "string" && left == "char" ? "string"
              : left == "string" && IsNumeric(right) || right == "string" && IsNumeric(left) ? "double" : Promote(left, right);
          }
          default:
            return Promote(this.InferType(binary.Left), this.InferType(binary.Right));
        }
      case VbTypeOf:
        return "bool";
      case VbCast cast:
        return cast.Type is null ? IntrinsicTypes[cast.Keyword] : this.TypeName(cast.Type);
      case VbNew creation:
        return this.TypeName(creation.Type);
      case VbArrayCreation array:
        return this.TypeName(array.Element) + "[" + new string(',', array.Ranks[0] - 1) + "]" + string.Concat(array.Ranks.Skip(1).Select(r => "[" + new string(',', r - 1) + "]"));
      case VbTernary ternary:
        return this.InferType(ternary.WhenTrue) ?? this.InferType(ternary.WhenFalse);
      case VbTypeExpression type:
        return this.TypeName(type.Type);
    }
    return null;
  }

  private static bool IsTextMethod(VbMemberAccess access) => access.Operator == "." && access.Identifier.Equals("ToString", StringComparison.OrdinalIgnoreCase);

  /// <summary>The project method an invocation target names.</summary>
  private VbMemberSymbol? MethodNamed(VbExpression target) => target switch {
    VbName name => this.FindLocal(name.Identifier) is null ? this.MemberOfScope(name.Identifier)?.Member : null,
    VbMemberAccess { Target: { } receiver } access => (this.IsTypeReference(receiver) ?? this.TypeSymbolOf(receiver))?.Find(access.Identifier),
    VbMemberAccess access => this.WithType()?.Find(access.Identifier),
    _ => null,
  } is { Kind: VbMemberKind.Method } method ? method : null;

  private string? MemberType(VbMemberSymbol member) {
    switch (member.Kind) {
      case VbMemberKind.Field: {
        if (member.Type is null)
          return null;
        var type = this.TypeName(member.Type);
        foreach (var level in member.Arrays)
          type += "[" + new string(',', level.Rank - 1) + "]";
        return type;
      }
      case VbMemberKind.Property when !member.IsParameterized && !member.IsDefault:
        return member.Type is null ? null : this.TypeName(member.Type);
      case VbMemberKind.Method:
        return member.Overloads.FirstOrDefault()?.ReturnType is { } returnType ? this.TypeName(returnType) : null;
      case VbMemberKind.EnumMember:
        return member.Owner.Name;
      case VbMemberKind.Type:
        return member.NestedType?.Name;
    }
    return null;
  }

  /// <summary>The element type of an array variable, for <c>ReDim</c>.</summary>
  private string? ElementType(VbExpression target) {
    var type = this.InferType(target);
    if (type is not null && type.EndsWith(']'))
      return type[..type.LastIndexOf('[')];
    if (target is VbName name && this.FindLocal(name.Identifier) is { ElementType: { } element })
      return element;
    return null;
  }
}
