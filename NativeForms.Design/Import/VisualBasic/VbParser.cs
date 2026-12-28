namespace Hawkynt.NativeForms.Design.VisualBasic;

/// <summary>
/// A recursive-descent parser for the syntactic grammar of the Visual Basic Language Specification: files,
/// namespaces, types, members, statements and expressions with VB's operator precedence (VB spec 11.12.1).
/// </summary>
/// <remarks>
/// Implicit line continuation (VB spec 13.3.2) is applied where the grammar allows a break: after a comma, an
/// opening parenthesis or brace, a binary or assignment operator, <c>:=</c> and a member access dot; before a
/// closing parenthesis or brace; around the words of a query; and after an attribute block that precedes a declaration. A statement the
/// parser cannot read becomes <see cref="VbUnsupportedStatement"/> or <see cref="VbUnsupportedDeclaration"/>,
/// with a diagnostic, and parsing resumes on the next line.
/// </remarks>
internal sealed class VbParser {
  private static readonly HashSet<string> Predefined = new(StringComparer.Ordinal) {
    "Boolean", "Byte", "Char", "Date", "Decimal", "Double", "Integer", "Long", "Object", "SByte", "Short", "Single", "String",
    "UInteger", "ULong", "UShort",
  };

  private static readonly HashSet<string> Conversions = new(StringComparer.Ordinal) {
    "CBool", "CByte", "CChar", "CDate", "CDbl", "CDec", "CInt", "CLng", "CObj", "CSByte", "CShort", "CSng", "CStr", "CUInt", "CULng", "CUShort",
  };

  private static readonly HashSet<string> ModifierKeywords = new(StringComparer.Ordinal) {
    "Public", "Private", "Protected", "Friend", "Shared", "Shadows", "Overloads", "Overrides", "Overridable", "NotOverridable",
    "MustOverride", "MustInherit", "NotInheritable", "ReadOnly", "WriteOnly", "WithEvents", "Default", "Partial", "Static",
    "Widening", "Narrowing", "Dim", "Const",
  };

  private static readonly HashSet<string> ContextualModifiers = new(StringComparer.OrdinalIgnoreCase) { "Async", "Iterator" };

  private static readonly string[] AssignmentOperators = ["=", "+=", "-=", "*=", "/=", "\\=", "^=", "&=", "<<=", ">>="];

  private readonly string _text;
  private readonly IReadOnlyList<VbToken> _tokens;
  private readonly List<VbDiagnostic> _diagnostics = [];
  private int _p;
  // "Next j, i" closes two loops: the loops still to close by the Next just read.
  private int _pendingNext;
  // Whether the block statement being read stands in a single-line If, whose Else may follow its end.
  private bool _inLine;

  private VbParser(string text, IReadOnlyList<VbToken> tokens) {
    _text = text;
    _tokens = tokens;
  }

  internal static VbSyntaxTree Parse(string text, VbLexerOptions? options = null) {
    var tokens = VbLexer.Tokenize(text, options);
    var parser = new VbParser(text, tokens);
    var root = parser.CompilationUnit();
    return new(text, tokens, root, parser._diagnostics);
  }

  /// <summary>Parses one expression on its own; for interpolation holes and tests.</summary>
  internal static VbExpression ParseExpression(string text, out IReadOnlyList<VbDiagnostic> diagnostics) {
    var parser = new VbParser(text, VbLexer.Tokenize(text));
    var expression = parser.Expression();
    if (parser.Current.Kind != VbTokenKind.EndOfFile && !parser.Current.IsTerminator)
      parser.Error("Unexpected '" + parser.Current.Text + "' after the expression.");
    diagnostics = parser._diagnostics;
    return expression;
  }

  private sealed class SyntaxError(string message) : Exception(message);

  // ---- Token navigation --------------------------------------------------------------------------------

  private VbToken Current => _tokens[_p];

  private VbToken PeekAt(int offset) => _tokens[Math.Min(_p + offset, _tokens.Count - 1)];

  private VbToken Next() {
    var token = _tokens[_p];
    if (token.Kind != VbTokenKind.EndOfFile)
      ++_p;
    return token;
  }

  private void SkipLineEnds() {
    while (this.Current.Kind == VbTokenKind.EndOfLine)
      ++_p;
  }

  private void SkipStatementSeparators() {
    while (this.Current.Kind is VbTokenKind.EndOfLine or VbTokenKind.Colon)
      ++_p;
  }

  /// <summary>Whether the next token after any line ends is <paramref name="punctuation"/>; steps over the line ends if so.</summary>
  private bool BeforeClosing(string punctuation) {
    var i = _p;
    while (_tokens[i].Kind == VbTokenKind.EndOfLine)
      ++i;
    if (!_tokens[i].Is(punctuation))
      return false;
    _p = i;
    return true;
  }

  private bool Accept(string punctuation) {
    if (!this.Current.Is(punctuation))
      return false;
    this.Next();
    return true;
  }

  private bool AcceptKeyword(string keyword) {
    if (!this.Current.IsKeyword(keyword))
      return false;
    this.Next();
    return true;
  }

  private bool AcceptWord(string word) {
    if (!this.Current.IsWord(word))
      return false;
    this.Next();
    return true;
  }

  private VbToken Expect(string punctuation) {
    if (!this.Current.Is(punctuation))
      throw new SyntaxError($"Expected '{punctuation}' but found '{Describe(this.Current)}'.");
    return this.Next();
  }

  private VbToken ExpectKeyword(string keyword) {
    if (!this.Current.IsWord(keyword))
      throw new SyntaxError($"Expected '{keyword}' but found '{Describe(this.Current)}'.");
    return this.Next();
  }

  private VbToken ExpectIdentifier() {
    if (this.Current.Kind == VbTokenKind.Identifier)
      return this.Next();
    throw new SyntaxError($"Expected a name but found '{Describe(this.Current)}'.");
  }

  /// <summary>An identifier, or a keyword where VB allows one as a name (after a dot, in a named argument).</summary>
  private VbToken ExpectName() {
    if (this.Current.Kind is VbTokenKind.Identifier or VbTokenKind.Keyword)
      return this.Next();
    throw new SyntaxError($"Expected a name but found '{Describe(this.Current)}'.");
  }

  private static string Describe(VbToken token) => token.Kind switch {
    VbTokenKind.EndOfLine => "end of line",
    VbTokenKind.EndOfFile => "end of file",
    _ => token.Text,
  };

  private void Error(string message, VbToken? at = null) => _diagnostics.Add(new((at ?? this.Current).Line, message));

  private T Node<T>(T node, int first) where T : VbNode {
    node.First = first;
    var last = Math.Max(first, _p - 1);
    while (last > first && _tokens[last].Kind == VbTokenKind.EndOfLine)
      --last;
    node.Last = last;
    return node;
  }

  /// <summary>Consumes the statement terminator; extra tokens before it are an error.</summary>
  private void EndStatement() {
    if (this.Current.IsTerminator) {
      this.Next();
      return;
    }
    throw new SyntaxError($"Unexpected '{Describe(this.Current)}'; expected the end of the statement.");
  }

  private void SkipToLineEnd() {
    while (this.Current.Kind is not (VbTokenKind.EndOfLine or VbTokenKind.EndOfFile))
      this.Next();
    this.Next();
  }

  private string RawText(int first) {
    var last = Math.Max(first, _p - 1);
    var start = _tokens[first].Start;
    var end = _tokens[last].Start + _tokens[last].Length;
    return _text[start..Math.Max(start, end)].TrimEnd();
  }

  // ---- Files and declarations --------------------------------------------------------------------------

  private VbCompilationUnit CompilationUnit() {
    var members = new List<VbDeclaration>();
    var first = _p;
    while (true) {
      this.SkipStatementSeparators();
      if (this.Current.Kind == VbTokenKind.EndOfFile)
        break;
      members.Add(this.Declaration(VbContext.File));
    }
    return this.Node(new VbCompilationUnit(members), first);
  }

  private enum VbContext { File, Namespace, Class, Module, Structure, Interface }

  /// <summary>One declaration; an unreadable one becomes <see cref="VbUnsupportedDeclaration"/> and parsing resumes on the next line.</summary>
  private VbDeclaration Declaration(VbContext context) {
    var first = _p;
    try {
      return this.DeclarationCore(context);
    } catch (SyntaxError e) {
      this.Error(e.Message);
      _p = Math.Max(_p, first);
      this.SkipToLineEnd();
      return this.Node(new VbUnsupportedDeclaration(this.RawText(first)), first);
    }
  }

  private VbDeclaration DeclarationCore(VbContext context) {
    var first = _p;
    if (this.Current.IsKeyword("Option")) {
      this.Next();
      var name = this.ExpectName();
      string? value = null;
      if (!this.Current.IsTerminator)
        value = this.ExpectName().Text;
      this.EndStatement();
      return this.Node(new VbOption(name.Identifier ?? name.Keyword ?? name.Text, value), first);
    }
    if (this.Current.IsKeyword("Imports"))
      return this.Imports();

    var attributes = new List<VbAttributeList>();
    while (this.Current.Is("<")) {
      var list = this.AttributeList();
      if (list.Target is not null && (list.Target.Equals("Assembly", StringComparison.OrdinalIgnoreCase) || list.Target.Equals("Module", StringComparison.OrdinalIgnoreCase))) {
        attributes.Add(list);
        while (this.Current.Is("<"))
          attributes.Add(this.AttributeList());
        this.EndStatement();
        return this.Node(new VbAttributesStatement { Attributes = attributes }, first);
      }
      attributes.Add(list);
      this.SkipLineEnds();
    }

    var modifiers = this.Modifiers();
    var declaration = this.DeclarationBody(context, modifiers, first);
    declaration.Attributes = attributes;
    declaration.Modifiers = modifiers;
    return declaration;
  }

  private List<string> Modifiers() {
    var modifiers = new List<string>();
    while (true) {
      var token = this.Current;
      if (token.Kind == VbTokenKind.Keyword && ModifierKeywords.Contains(token.Keyword!)) {
        // "Const" and "Dim" start the declarator list; they are kept as modifiers.
        modifiers.Add(token.Keyword!);
        this.Next();
        continue;
      }
      if (token.Kind == VbTokenKind.Identifier && !token.Escaped && ContextualModifiers.Contains(token.Identifier!)
          && this.PeekAt(1) is { Kind: VbTokenKind.Keyword } next && next.Keyword is "Sub" or "Function" or "Property" or "Public" or "Private" or "Protected" or "Friend" or "Shared" or "Overrides" or "Overridable") {
        modifiers.Add(token.Identifier!.Equals("Async", StringComparison.OrdinalIgnoreCase) ? "Async" : "Iterator");
        this.Next();
        continue;
      }
      if (token.IsWord("Custom") && this.PeekAt(1).IsKeyword("Event")) {
        modifiers.Add("Custom");
        this.Next();
        continue;
      }
      return modifiers;
    }
  }

  private VbDeclaration DeclarationBody(VbContext context, List<string> modifiers, int first) {
    var token = this.Current;
    if (token.Kind == VbTokenKind.Keyword)
      switch (token.Keyword) {
        case "Namespace":
          return this.Namespace(first);
        case "Class":
        case "Structure":
        case "Module":
        case "Interface":
          return this.TypeBlock(first);
        case "Enum":
          return this.Enum(first);
        case "Delegate":
          return this.Delegate(first);
        case "Sub":
        case "Function":
          return this.Method(first, context, modifiers);
        case "Operator":
          return this.Operator(first);
        case "Property":
          return this.Property(first, context, modifiers);
        case "Event":
          return this.Event(first, modifiers);
        case "Declare":
          return this.Declare(first);
      }
    if (modifiers.Count > 0 && (token.Kind == VbTokenKind.Identifier || token.Kind == VbTokenKind.Keyword && token.Keyword is "Dim" or "Const")) {
      var declarators = this.Declarators();
      this.EndStatement();
      return this.Node(new VbField(declarators), first);
    }
    throw new SyntaxError($"Unexpected '{Describe(token)}' where a declaration was expected.");
  }

  private VbImports Imports() {
    var first = _p;
    this.Next();
    var clauses = new List<VbImportsClause>();
    do {
      this.SkipLineEnds();
      if (this.Current.Is("<")) {
        // An XML namespace import: <xmlns:p="uri">. Its ":" is no statement separator, so read the text up to ">".
        var start = this.Current.Start;
        var close = _text.IndexOf('>', start);
        var end = close < 0 ? start + 1 : close + 1;
        while (this.Current.Start < end && this.Current.Kind is not (VbTokenKind.EndOfLine or VbTokenKind.EndOfFile))
          this.Next();
        clauses.Add(new(null, null, _text[start..end]));
        continue;
      }
      string? alias = null;
      if (this.Current.Kind == VbTokenKind.Identifier && this.PeekAt(1).Is("=")) {
        alias = this.Next().Identifier;
        this.Next();
      }
      clauses.Add(new(alias, this.Type(allowArray: false), null));
    } while (this.Accept(","));
    this.EndStatement();
    return this.Node(new VbImports(clauses), first);
  }

  private VbAttributeList AttributeList() {
    var first = _p;
    this.Expect("<");
    string? target = null;
    if ((this.Current.IsWord("Assembly") || this.Current.IsKeyword("Module")) && this.PeekAt(1).Kind == VbTokenKind.Colon) {
      target = this.Next().Text;
      this.Next();
    }
    var attributes = new List<VbAttribute>();
    do {
      this.SkipLineEnds();
      var start = _p;
      var name = this.Type(allowArray: false, allowGenericArguments: false);
      var arguments = this.Current.Is("(") ? this.Arguments() : [];
      attributes.Add(this.Node(new VbAttribute(name, arguments), start));
    } while (this.Accept(","));
    this.BeforeClosing(">");
    this.Expect(">");
    return this.Node(new VbAttributeList(target, attributes), first);
  }

  private VbNamespace Namespace(int first) {
    this.Next();
    var name = (VbNamedType)this.Type(allowArray: false, allowGenericArguments: false);
    this.EndStatement();
    var members = new List<VbDeclaration>();
    while (true) {
      this.SkipStatementSeparators();
      if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("Namespace")) {
        this.Next();
        this.Next();
        break;
      }
      if (this.Current.Kind == VbTokenKind.EndOfFile)
        throw new SyntaxError("'Namespace' must end with 'End Namespace'.");
      members.Add(this.Declaration(VbContext.Namespace));
    }
    this.EndOrFile();
    return this.Node(new VbNamespace(name, members), first);
  }

  private void EndOrFile() {
    if (_inLine) {
      if (!this.AtStatementEnd(singleLine: true))
        throw new SyntaxError($"Unexpected '{Describe(this.Current)}' in a single-line statement.");
    } else if (this.Current.Kind != VbTokenKind.EndOfFile)
      this.EndStatement();
  }

  private VbTypeBlock TypeBlock(int first) {
    var kind = this.Next().Keyword!;
    var name = this.ExpectIdentifier();
    var typeParameters = this.TypeParameters();
    this.EndStatement();
    var block = new VbTypeBlock(kind, name, typeParameters);
    var context = kind switch { "Module" => VbContext.Module, "Structure" => VbContext.Structure, "Interface" => VbContext.Interface, _ => VbContext.Class };
    while (true) {
      this.SkipStatementSeparators();
      if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword(kind)) {
        this.Next();
        this.Next();
        break;
      }
      if (this.Current.Kind == VbTokenKind.EndOfFile)
        throw new SyntaxError($"'{kind}' must end with 'End {kind}'.");
      if (this.Current.IsKeyword("Inherits") || this.Current.IsKeyword("Implements")) {
        var list = this.Next().Keyword == "Inherits" ? block.Inherits : block.Implements;
        do {
          this.SkipLineEnds();
          list.Add(this.Type(allowArray: false));
        } while (this.Accept(","));
        this.EndStatement();
        continue;
      }
      block.Members.Add(this.Declaration(context));
    }
    this.EndOrFile();
    return this.Node(block, first);
  }

  private List<VbTypeParameter> TypeParameters() {
    var result = new List<VbTypeParameter>();
    if (!(this.Current.Is("(") && this.PeekAt(1).IsKeyword("Of")))
      return result;
    this.Next();
    this.Next();
    do {
      this.SkipLineEnds();
      string? variance = null;
      if (this.Current.IsKeyword("In") || this.Current.IsWord("Out") && this.PeekAt(1).Kind == VbTokenKind.Identifier)
        variance = this.Next().Text;
      var name = this.ExpectIdentifier();
      var constraints = new List<VbType?>();
      var special = new List<string>();
      if (this.AcceptKeyword("As")) {
        var braced = this.Accept("{");
        do {
          this.SkipLineEnds();
          if (this.Current.IsKeyword("Class") || this.Current.IsKeyword("Structure") || this.Current.IsKeyword("New"))
            special.Add(this.Next().Keyword!);
          else
            constraints.Add(this.Type(allowArray: false));
        } while (braced && this.Accept(","));
        if (braced) {
          this.BeforeClosing("}");
          this.Expect("}");
        }
      }
      result.Add(new(name, variance, constraints, special));
    } while (this.Accept(","));
    this.BeforeClosing(")");
    this.Expect(")");
    return result;
  }

  private VbEnumBlock Enum(int first) {
    this.Next();
    var name = this.ExpectIdentifier();
    VbType? underlying = this.AcceptKeyword("As") ? this.Type(allowArray: false) : null;
    this.EndStatement();
    var members = new List<VbEnumMember>();
    while (true) {
      this.SkipStatementSeparators();
      if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("Enum")) {
        this.Next();
        this.Next();
        break;
      }
      if (this.Current.Kind == VbTokenKind.EndOfFile)
        throw new SyntaxError("'Enum' must end with 'End Enum'.");
      var attributes = new List<VbAttributeList>();
      while (this.Current.Is("<")) {
        attributes.Add(this.AttributeList());
        this.SkipLineEnds();
      }
      var member = this.ExpectName();
      var value = this.Accept("=") ? this.Expression() : null;
      members.Add(new(attributes, member, value, member.Line));
      this.EndStatement();
    }
    this.EndOrFile();
    return this.Node(new VbEnumBlock(name, underlying, members), first);
  }

  private VbDelegate Delegate(int first) {
    this.Next();
    var isFunction = this.Current.IsKeyword("Function");
    if (!this.AcceptKeyword("Sub") && !this.AcceptKeyword("Function"))
      throw new SyntaxError("Expected 'Sub' or 'Function' after 'Delegate'.");
    var name = this.ExpectIdentifier();
    var typeParameters = this.TypeParameters();
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    VbType? returnType = null;
    if (isFunction && this.AcceptKeyword("As")) {
      while (this.Current.Is("<"))
        this.AttributeList();
      returnType = this.Type();
    }
    this.EndStatement();
    return this.Node(new VbDelegate(isFunction, name, typeParameters, parameters, returnType), first);
  }

  private bool HasNoBody(VbContext context, List<string> modifiers)
    => context == VbContext.Interface || modifiers.Contains("MustOverride");

  private VbMethod Method(int first, VbContext context, List<string> modifiers) {
    var isFunction = this.Next().Keyword == "Function";
    VbMethodKind kind;
    VbToken name;
    if (!isFunction && this.Current.IsKeyword("New")) {
      kind = VbMethodKind.Constructor;
      name = this.Next();
    } else {
      kind = isFunction ? VbMethodKind.Function : VbMethodKind.Sub;
      name = this.ExpectName();
    }
    var typeParameters = this.TypeParameters();
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    VbType? returnType = null;
    var returnAttributes = new List<VbAttributeList>();
    if (isFunction && this.AcceptKeyword("As")) {
      while (this.Current.Is("<"))
        returnAttributes.Add(this.AttributeList());
      returnType = this.Type();
    }
    var handles = new List<VbHandlesItem>();
    var implements = new List<VbNamedType>();
    while (true) {
      if (this.AcceptKeyword("Handles")) {
        do {
          this.SkipLineEnds();
          var path = new List<VbToken> { this.ExpectName() };
          while (this.Accept("."))
            path.Add(this.ExpectName());
          handles.Add(new(path));
        } while (this.Accept(","));
      } else if (this.AcceptKeyword("Implements")) {
        implements.AddRange(this.ImplementsList());
      } else
        break;
    }
    this.EndStatement();
    var body = this.HasNoBody(context, modifiers) ? null : this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword(isFunction ? "Function" : "Sub"));
    if (body is not null) {
      this.Next();
      this.Next();
      this.EndOrFile();
    }
    return this.Node(new VbMethod(kind, name, typeParameters, parameters, returnType) {
      ReturnAttributes = returnAttributes, Handles = handles, Implements = implements, Body = body,
    }, first);
  }

  private List<VbNamedType> ImplementsList() {
    var list = new List<VbNamedType>();
    do {
      this.SkipLineEnds();
      list.Add((VbNamedType)this.Type(allowArray: false, allowKeywordNames: true));
    } while (this.Accept(","));
    return list;
  }

  private VbMethod Operator(int first) {
    this.Next();
    var op = this.Next();
    if (op.Kind is not (VbTokenKind.Punctuation or VbTokenKind.Keyword or VbTokenKind.Identifier))
      throw new SyntaxError("Expected an operator after 'Operator'.");
    var parameters = this.Parameters();
    VbType? returnType = null;
    if (this.AcceptKeyword("As")) {
      while (this.Current.Is("<"))
        this.AttributeList();
      returnType = this.Type();
    }
    this.EndStatement();
    var body = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("Operator"));
    this.Next();
    this.Next();
    this.EndOrFile();
    return this.Node(new VbMethod(VbMethodKind.Operator, op, [], parameters, returnType) { Body = body }, first);
  }

  private VbMethod Declare(int first) {
    this.Next();
    string? charSet = null;
    if (this.Current.IsWord("Ansi") || this.Current.IsWord("Unicode") || this.Current.IsWord("Auto"))
      charSet = this.Next().Text;
    var isFunction = this.Current.IsKeyword("Function");
    if (!this.AcceptKeyword("Sub") && !this.AcceptKeyword("Function"))
      throw new SyntaxError("Expected 'Sub' or 'Function' after 'Declare'.");
    var name = this.ExpectIdentifier();
    this.ExpectKeyword("Lib");
    var library = (string?)this.Next().Value;
    string? alias = null;
    if (this.AcceptKeyword("Alias"))
      alias = (string?)this.Next().Value;
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    VbType? returnType = null;
    if (isFunction && this.AcceptKeyword("As"))
      returnType = this.Type();
    this.EndStatement();
    return this.Node(new VbMethod(VbMethodKind.Declare, name, [], parameters, returnType) { Library = library, Alias = alias, CharSet = charSet }, first);
  }

  private VbProperty Property(int first, VbContext context, List<string> modifiers) {
    this.Next();
    var name = this.ExpectName();
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    VbType? type = null;
    VbExpression? initializer = null;
    var asNew = false;
    if (this.AcceptKeyword("As")) {
      while (this.Current.Is("<"))
        this.AttributeList();
      if (this.Current.IsKeyword("New")) {
        initializer = this.New();
        type = ((VbNew)initializer).Type;
        asNew = true;
      } else
        type = this.Type();
    }
    if (!asNew && this.Accept("="))
      initializer = this.Expression();
    var implements = new List<VbNamedType>();
    if (this.AcceptKeyword("Implements"))
      implements.AddRange(this.ImplementsList());
    this.EndStatement();

    List<VbAccessor>? accessors = null;
    if (!this.HasNoBody(context, modifiers) && this.AccessorFollows("Get", "Set")) {
      accessors = [];
      while (true) {
        this.SkipStatementSeparators();
        if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("Property")) {
          this.Next();
          this.Next();
          break;
        }
        accessors.Add(this.Accessor("Get", "Set"));
      }
      this.EndOrFile();
    }
    return this.Node(new VbProperty(name, parameters, type) { Initializer = initializer, AsNew = asNew, Implements = implements, Accessors = accessors }, first);
  }

  /// <summary>Whether the next declaration is one of the accessors <paramref name="kinds"/>, possibly with attributes and modifiers.</summary>
  private bool AccessorFollows(params string[] kinds) {
    var i = _p;
    while (_tokens[i].Kind is VbTokenKind.EndOfLine or VbTokenKind.Colon)
      ++i;
    if (_tokens[i].Is("<")) {
      var depth = 0;
      for (; _tokens[i].Kind != VbTokenKind.EndOfFile; ++i) {
        if (_tokens[i].Is("<"))
          ++depth;
        else if (_tokens[i].Is(">") && --depth == 0) {
          ++i;
          break;
        }
      }
      while (_tokens[i].Kind is VbTokenKind.EndOfLine)
        ++i;
    }
    while (_tokens[i].Kind == VbTokenKind.Keyword && _tokens[i].Keyword is "Public" or "Private" or "Protected" or "Friend")
      ++i;
    return kinds.Any(k => _tokens[i].IsWord(k));
  }

  private VbAccessor Accessor(params string[] kinds) {
    var first = _p;
    var attributes = new List<VbAttributeList>();
    while (this.Current.Is("<")) {
      attributes.Add(this.AttributeList());
      this.SkipLineEnds();
    }
    var modifiers = new List<string>();
    while (this.Current.Kind == VbTokenKind.Keyword && this.Current.Keyword is "Public" or "Private" or "Protected" or "Friend")
      modifiers.Add(this.Next().Keyword!);
    var kindToken = this.Next();
    var kind = kinds.FirstOrDefault(k => kindToken.IsWord(k)) ?? throw new SyntaxError($"Expected {string.Join(" or ", kinds)} but found '{Describe(kindToken)}'.");
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    this.EndStatement();
    var body = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsWord(kind));
    this.Next();
    this.Next();
    this.EndStatement();
    return this.Node(new VbAccessor(kind, parameters, body) { Attributes = attributes, Modifiers = modifiers }, first);
  }

  private VbEvent Event(int first, List<string> modifiers) {
    this.Next();
    var name = this.ExpectIdentifier();
    List<VbParameter>? parameters = null;
    VbType? type = null;
    if (this.Current.Is("("))
      parameters = this.Parameters();
    if (this.AcceptKeyword("As"))
      type = this.Type();
    var implements = new List<VbNamedType>();
    if (this.AcceptKeyword("Implements"))
      implements.AddRange(this.ImplementsList());
    this.EndStatement();
    List<VbAccessor>? accessors = null;
    if (modifiers.Contains("Custom")) {
      accessors = [];
      while (true) {
        this.SkipStatementSeparators();
        if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("Event")) {
          this.Next();
          this.Next();
          break;
        }
        accessors.Add(this.Accessor("AddHandler", "RemoveHandler", "RaiseEvent"));
      }
      this.EndOrFile();
    }
    return this.Node(new VbEvent(name, parameters, type) { Implements = implements, Accessors = accessors }, first);
  }

  private List<VbParameter> Parameters() {
    var result = new List<VbParameter>();
    this.Expect("(");
    if (this.BeforeClosing(")")) {
      this.Next();
      return result;
    }
    do {
      this.SkipLineEnds();
      var first = _p;
      var attributes = new List<VbAttributeList>();
      while (this.Current.Is("<"))
        attributes.Add(this.AttributeList());
      var modifiers = new List<string>();
      while (this.Current.Kind == VbTokenKind.Keyword && this.Current.Keyword is "ByVal" or "ByRef" or "Optional" or "ParamArray")
        modifiers.Add(this.Next().Keyword!);
      var name = this.ModifiedName(allowBounds: false);
      VbType? type = this.AcceptKeyword("As") ? this.Type() : null;
      var value = this.Accept("=") ? this.Expression() : null;
      result.Add(this.Node(new VbParameter(attributes, modifiers, name, type, value), first));
    } while (this.Accept(","));
    this.BeforeClosing(")");
    this.Expect(")");
    return result;
  }

  private VbModifiedName ModifiedName(bool allowBounds) {
    var first = _p;
    var name = this.ExpectIdentifier();
    var nullable = this.Accept("?");
    var arrays = new List<VbArraySuffix>();
    while (this.Current.Is("(")) {
      var start = _p;
      this.Next();
      var rank = 1;
      if (this.Current.Is(")") || this.Current.Is(",")) {
        while (this.Accept(","))
          ++rank;
        this.Expect(")");
        arrays.Add(new(rank, null));
        continue;
      }
      if (!allowBounds) {
        _p = start;
        break;
      }
      _p = start;
      var bounds = this.Arguments();
      arrays.Add(new(bounds.Count, bounds));
    }
    if (!nullable)
      nullable = this.Accept("?");
    return this.Node(new VbModifiedName(name, nullable, arrays), first);
  }

  private List<VbDeclarator> Declarators() {
    var result = new List<VbDeclarator>();
    do {
      this.SkipLineEnds();
      var first = _p;
      // "Dim a, b As Integer" shares one type; "Dim a As Integer = 1, b As String" are two declarators.
      var names = new List<VbModifiedName> { this.ModifiedName(allowBounds: true) };
      while (this.Current.Is(",") && this.PeekAt(1).Kind == VbTokenKind.Identifier) {
        this.Next();
        names.Add(this.ModifiedName(allowBounds: true));
      }
      VbType? type = null;
      VbExpression? value = null;
      var asNew = false;
      if (this.AcceptKeyword("As")) {
        if (this.Current.IsKeyword("New")) {
          value = this.New();
          type = value is VbNew n ? n.Type : null;
          asNew = true;
        } else
          type = this.Type();
      }
      if (!asNew && this.Accept("=")) {
        this.SkipLineEnds();
        value = this.Expression();
      }
      result.Add(this.Node(new VbDeclarator(names, type, value, asNew), first));
    } while (this.Accept(","));
    return result;
  }

  // ---- Types -------------------------------------------------------------------------------------------

  private VbType Type(bool allowArray = true, bool allowGenericArguments = true, bool allowKeywordNames = false) {
    var first = _p;
    VbType type;
    if (this.Current.Is("(")) {
      type = this.Node(this.TupleType(), first);
    } else if (this.Current.Kind == VbTokenKind.Keyword && Predefined.Contains(this.Current.Keyword!) && !this.PeekAt(1).Is(".")) {
      type = this.Node(new VbPredefinedType(this.Next().Keyword!), first);
    } else {
      var global = false;
      if (this.Current.IsKeyword("Global")) {
        this.Next();
        this.Expect(".");
        global = true;
      }
      var parts = new List<VbNamePart>();
      do {
        // A line may end after the dot.
        if (parts.Count > 0)
          this.SkipLineEnds();
        var name = parts.Count == 0 && !global && !allowKeywordNames ? this.TypeNameToken() : this.ExpectName();
        IReadOnlyList<VbType?>? arguments = null;
        if (allowGenericArguments && this.Current.Is("(") && this.PeekAt(1).IsKeyword("Of"))
          arguments = this.TypeArgumentList();
        parts.Add(new(name, arguments));
      } while (this.Accept("."));
      type = this.Node(new VbNamedType(parts, global), first);
    }
    if (this.Current.Is("?")) {
      this.Next();
      type = this.Node(new VbNullableType(type), first);
    }
    if (allowArray && (this.Current.Is("(") || this.Current.Is("?(")) && this.PeekAt(1) is var after && (after.Is(")") || after.Is(","))) {
      var ranks = new List<int>();
      // "As Date?()": the two signs are one token.
      if (this.Current.Is("?("))
        type = this.Node(new VbNullableType(type), first);
      while ((this.Current.Is("(") || ranks.Count == 0) && this.PeekAt(1) is var next && (next.Is(")") || next.Is(","))) {
        this.Next();
        var rank = 1;
        while (this.Accept(","))
          ++rank;
        this.Expect(")");
        ranks.Add(rank);
      }
      type = this.Node(new VbArrayType(type, ranks), first);
    }
    return type;
  }

  private VbTupleType TupleType() {
    this.Expect("(");
    var elements = new List<VbTupleElement>();
    do {
      this.SkipLineEnds();
      var name = this.PeekAt(1).IsKeyword("As") ? this.ExpectName() : null;
      if (name is not null)
        this.Next();
      elements.Add(new(name, this.Type()));
    } while (this.Accept(","));
    this.BeforeClosing(")");
    if (elements.Count < 2)
      throw new SyntaxError("A tuple type has at least two elements.");
    this.Expect(")");
    return new(elements);
  }

  private VbToken TypeNameToken() {
    // Predefined names qualify too: "System.String", "Object.ReferenceEquals" start with a keyword in some code.
    if (this.Current.Kind == VbTokenKind.Identifier || this.Current.Kind == VbTokenKind.Keyword && (Predefined.Contains(this.Current.Keyword!) || this.PeekAt(1).Is(".")))
      return this.Next();
    throw new SyntaxError($"Expected a type but found '{Describe(this.Current)}'.");
  }

  private List<VbType?> TypeArgumentList() {
    this.Expect("(");
    this.ExpectKeyword("Of");
    var result = new List<VbType?>();
    do {
      this.SkipLineEnds();
      result.Add(this.Current.Is(",") || this.Current.Is(")") ? null : this.Type());
    } while (this.Accept(","));
    this.BeforeClosing(")");
    this.Expect(")");
    return result;
  }

  // ---- Statements --------------------------------------------------------------------------------------

  /// <summary>Statements up to (not including) the one at which <paramref name="end"/> is true.</summary>
  private List<VbStatement> Block(Func<VbToken, bool> end) {
    // The statements of a block end as usual, also of a block in a single-line If.
    var inLine = _inLine;
    _inLine = false;
    var statements = this.BlockStatements(end);
    _inLine = inLine;
    return statements;
  }

  private List<VbStatement> BlockStatements(Func<VbToken, bool> end) {
    var statements = new List<VbStatement>();
    while (true) {
      // "Next b, a" closes this block too; its line end belongs to the outer loop's Next.
      if (_pendingNext > 0)
        return statements;
      this.SkipStatementSeparators();
      if (this.Current.Kind == VbTokenKind.EndOfFile || end(this.Current))
        return statements;
      if (this.Current.IsKeyword("End") && this.PeekAt(1) is { Kind: VbTokenKind.Keyword } closing
          && closing.Keyword is "Sub" or "Function" or "Property" or "Class" or "Module" or "Structure" or "Namespace" or "Interface" or "Get" or "Set" or "Operator" or "Event" or "Enum")
        throw new SyntaxError($"Unexpected 'End {closing.Keyword}'.");
      statements.Add(this.Statement());
    }
  }

  private VbStatement Statement() {
    var first = _p;
    try {
      return this.StatementCore(singleLine: false);
    } catch (SyntaxError e) {
      this.Error(e.Message);
      _inLine = false;
      _p = Math.Max(_p, first);
      this.SkipToLineEnd();
      return this.Node(new VbUnsupportedStatement(this.RawText(first)), first);
    }
  }

  /// <summary>One statement; in a single-line <c>If</c> it ends at <c>:</c>, <c>Else</c> or the line end.</summary>
  private VbStatement StatementCore(bool singleLine) {
    var first = _p;
    var token = this.Current;
    if (token.Kind is VbTokenKind.Identifier or VbTokenKind.IntegerLiteral && this.PeekAt(1).Kind == VbTokenKind.Colon && !singleLine
        && token.TypeCharacter is null) {
      this.Next();
      this.Next();
      return this.Node(new VbLabel(token), first);
    }
    if (token.Kind == VbTokenKind.Keyword) {
      switch (token.Keyword) {
        case "Dim":
        case "Const":
        case "Static": {
          var modifiers = new List<string>();
          while (this.Current.Kind == VbTokenKind.Keyword && this.Current.Keyword is "Dim" or "Const" or "Static")
            modifiers.Add(this.Next().Keyword!);
          var declarators = this.Declarators();
          return this.Finish(new VbLocalDeclaration(modifiers, declarators), first, singleLine);
        }
        case "If":
          return this.If(first, singleLine);
        case "Select":
          return this.Select(first);
        case "For":
          return this.Current.Kind == VbTokenKind.Keyword && this.PeekAt(1).IsKeyword("Each") ? this.ForEach(first) : this.For(first);
        case "While":
          return this.While(first);
        case "Do":
          return this.Do(first);
        case "Try":
          return this.Try(first);
        case "Using":
          return this.Using(first);
        case "SyncLock": {
          this.Next();
          var lockExpression = this.Expression();
          this.EndStatement();
          var block = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("SyncLock"));
          this.ExpectEnd("SyncLock");
          return this.Node(new VbSyncLock(lockExpression, block), first);
        }
        case "With": {
          this.Next();
          var target = this.Expression();
          this.EndStatement();
          var block = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("With"));
          this.ExpectEnd("With");
          return this.Node(new VbWith(target, block), first);
        }
        case "Exit": {
          this.Next();
          var what = this.Next();
          if (what.Kind != VbTokenKind.Keyword || what.Keyword is not ("Sub" or "Function" or "Property" or "For" or "Do" or "While" or "Select" or "Try"))
            throw new SyntaxError($"'Exit {what.Text}' is not a valid statement.");
          return this.Finish(new VbExit(what.Keyword!), first, singleLine);
        }
        case "Continue": {
          this.Next();
          var what = this.Next();
          if (what.Kind != VbTokenKind.Keyword || what.Keyword is not ("For" or "Do" or "While"))
            throw new SyntaxError($"'Continue {what.Text}' is not a valid statement.");
          return this.Finish(new VbContinue(what.Keyword!), first, singleLine);
        }
        case "Return":
          this.Next();
          return this.Finish(new VbReturn(this.AtStatementEnd(singleLine) ? null : this.Expression()), first, singleLine);
        case "Throw":
          this.Next();
          return this.Finish(new VbThrow(this.AtStatementEnd(singleLine) ? null : this.Expression()), first, singleLine);
        case "RaiseEvent": {
          this.Next();
          var name = this.ExpectName();
          var arguments = this.Current.Is("(") ? this.Arguments() : [];
          return this.Finish(new VbRaiseEvent(name, arguments), first, singleLine);
        }
        case "AddHandler":
        case "RemoveHandler": {
          var add = this.Next().Keyword == "AddHandler";
          var target = this.Expression();
          this.Expect(",");
          this.SkipLineEnds();
          var handler = this.Expression();
          return this.Finish(new VbHandlerStatement(add, target, handler), first, singleLine);
        }
        case "ReDim": {
          this.Next();
          var preserve = this.AcceptWord("Preserve");
          var clauses = new List<VbInvocation>();
          do {
            this.SkipLineEnds();
            if (this.Postfix() is not VbInvocation clause)
              throw new SyntaxError("'ReDim' needs the new bounds in parentheses.");
            clauses.Add(clause);
          } while (this.Accept(","));
          return this.Finish(new VbReDim(preserve, clauses), first, singleLine);
        }
        case "Erase": {
          this.Next();
          var targets = new List<VbExpression>();
          do
            targets.Add(this.Expression());
          while (this.Accept(","));
          return this.Finish(new VbErase(targets), first, singleLine);
        }
        case "GoTo": {
          this.Next();
          var label = this.Next();
          return this.Finish(new VbGoTo(label), first, singleLine);
        }
        case "On": {
          this.Next();
          this.ExpectKeyword("Error");
          if (this.AcceptKeyword("Resume")) {
            this.ExpectKeyword("Next");
            return this.Finish(new VbOnError(null, true), first, singleLine);
          }
          this.ExpectKeyword("GoTo");
          var negative = this.Accept("-");
          var label = this.Next();
          if (negative)
            label = new() {
              Kind = label.Kind, Start = label.Start, Length = label.Length, FullStart = label.FullStart, Line = label.Line, Column = label.Column,
              Text = "-" + label.Text, Value = label.Value, LiteralType = label.LiteralType,
            };
          return this.Finish(new VbOnError(label, false), first, singleLine);
        }
        case "Resume": {
          this.Next();
          if (this.AcceptKeyword("Next"))
            return this.Finish(new VbResume(null, true), first, singleLine);
          var label = this.AtStatementEnd(singleLine) ? null : this.Next();
          return this.Finish(new VbResume(label, false), first, singleLine);
        }
        case "Stop":
          this.Next();
          return this.Finish(new VbSimpleStatement("Stop", null), first, singleLine);
        case "End" when this.PeekAt(1).IsTerminator || singleLine && this.PeekAt(1).IsKeyword("Else"):
          this.Next();
          return this.Finish(new VbSimpleStatement("End", null), first, singleLine);
        case "Error":
          this.Next();
          return this.Finish(new VbSimpleStatement("Error", this.Expression()), first, singleLine);
        case "Call": {
          this.Next();
          var call = this.Postfix();
          return this.Finish(new VbExpressionStatement(call), first, singleLine);
        }
        case "Set":
        case "Let":
          throw new SyntaxError($"'{token.Keyword}' assignments are not supported in VB.NET.");
      }
    }
    if (token.IsWord("Yield") && !this.PeekAt(1).IsTerminator && !this.PeekAt(1).Is("=") && !this.PeekAt(1).Is(".") && !this.PeekAt(1).Is("(")) {
      this.Next();
      return this.Finish(new VbSimpleStatement("Yield", this.Expression()), first, singleLine);
    }

    // An assignment or a call: the target is a postfix expression, never a comparison.
    var expression = token.IsWord("Await") && !this.PeekAt(1).IsTerminator && !this.PeekAt(1).Is("=") ? this.Unary() : this.Postfix();
    if (this.Current.Kind == VbTokenKind.Punctuation && AssignmentOperators.Contains(this.Current.Text)) {
      var op = this.Next().Text;
      this.SkipLineEnds();
      var value = this.Expression();
      return this.Finish(new VbAssignment(expression, op, value), first, singleLine);
    }
    // "Foo 1, 2" without parentheses is VB6; VB.NET requires them, but "obj.Method" alone is a call.
    return this.Finish(new VbExpressionStatement(expression), first, singleLine);
  }

  // A single-line statement also ends where the lambda around it does: "Invoke(Sub() Foo())".
  private bool AtStatementEnd(bool singleLine) => this.Current.IsTerminator
    || singleLine && (this.Current.IsKeyword("Else") || this.Current.Is(")") || this.Current.Is(",") || this.Current.Is("}"));

  private T Finish<T>(T statement, int first, bool singleLine) where T : VbStatement {
    var node = this.Node(statement, first);
    if (!singleLine)
      this.EndStatement();
    else if (!this.AtStatementEnd(singleLine: true))
      throw new SyntaxError($"Unexpected '{Describe(this.Current)}' in a single-line statement.");
    return node;
  }

  private void ExpectEnd(string keyword) {
    this.ExpectKeyword("End");
    this.ExpectKeyword(keyword);
    this.EndOrFile();
  }

  private VbStatement If(int first, bool nested) {
    this.Next();
    var condition = this.Expression();
    var then = this.AcceptKeyword("Then");
    // A colon ends the line as a line break does: "If c Then : a : Else : b : End If" is a block.
    if (then && !this.Current.IsTerminator) {
      // Single-line If: "If c Then a : b Else c : d".
      var thenBlock = this.SingleLineStatements();
      List<VbStatement>? elseBlock = null;
      if (this.AcceptKeyword("Else"))
        // After "Else :" the branch is empty, and what follows on the line no longer depends on the condition.
        elseBlock = this.Current.Kind == VbTokenKind.Colon ? [] : this.SingleLineStatements();
      if (!nested)
        this.EndOrFile();
      return this.Node(new VbIf(condition, thenBlock, [], elseBlock, singleLine: true), first);
    }
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("ElseIf") || t.IsKeyword("Else") || t.IsKeyword("End") && this.PeekAt(1).IsKeyword("If"));
    var elseIfs = new List<VbElseIf>();
    List<VbStatement>? @else = null;
    while (true) {
      if (this.Current.IsKeyword("ElseIf") || this.Current.IsKeyword("Else") && this.PeekAt(1).IsKeyword("If")) {
        var line = this.Current.Line;
        if (this.Next().Keyword == "Else")
          this.Next();
        var elseIfCondition = this.Expression();
        this.AcceptKeyword("Then");
        this.EndStatement();
        elseIfs.Add(new(elseIfCondition, this.Block(t => t.IsKeyword("ElseIf") || t.IsKeyword("Else") || t.IsKeyword("End") && this.PeekAt(1).IsKeyword("If")), line));
        continue;
      }
      if (this.AcceptKeyword("Else")) {
        // The first statement of this branch may follow on the line.
        @else = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("If"));
        continue;
      }
      break;
    }
    if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("If"))
      this.ExpectEnd("If");
    else if (this.AcceptKeyword("EndIf"))
      this.EndOrFile();
    else
      throw new SyntaxError("'If' must end with 'End If'.");
    return this.Node(new VbIf(condition, block, elseIfs, @else, singleLine: false), first);
  }

  private List<VbStatement> SingleLineStatements() {
    var statements = new List<VbStatement>();
    while (true) {
      if (this.Current.Kind is VbTokenKind.EndOfLine or VbTokenKind.EndOfFile || this.Current.IsKeyword("Else"))
        return statements;
      var inLine = _inLine;
      _inLine = true;
      statements.Add(this.StatementCore(singleLine: true));
      _inLine = inLine;
      if (this.Current.Kind == VbTokenKind.Colon) {
        this.Next();
        continue;
      }
      return statements;
    }
  }

  private VbSelect Select(int first) {
    this.Next();
    this.AcceptKeyword("Case");
    var expression = this.Expression();
    this.EndStatement();
    var cases = new List<VbCase>();
    while (true) {
      this.SkipStatementSeparators();
      if (this.Current.IsKeyword("End") && this.PeekAt(1).IsKeyword("Select")) {
        this.ExpectEnd("Select");
        break;
      }
      var line = this.ExpectKeyword("Case").Line;
      var clauses = new List<VbCaseClause>();
      if (!this.AcceptKeyword("Else"))
        do {
          this.SkipLineEnds();
          var explicitIs = this.AcceptKeyword("Is");
          if (this.Current.Kind == VbTokenKind.Punctuation && this.Current.Text is "=" or "<>" or "<" or ">" or "<=" or ">=") {
            var op = this.Next().Text;
            clauses.Add(new(VbCaseClauseKind.Relational, this.Expression(), null, op));
            continue;
          }
          if (explicitIs)
            throw new SyntaxError("Expected a comparison operator after 'Case Is'.");
          var value = this.Expression();
          if (this.AcceptKeyword("To"))
            clauses.Add(new(VbCaseClauseKind.Range, value, this.Expression()));
          else
            clauses.Add(new(VbCaseClauseKind.Value, value));
        } while (this.Accept(","));
      if (this.Current.Kind == VbTokenKind.Colon || this.Current.Kind == VbTokenKind.EndOfLine)
        this.Next();
      else
        this.EndStatement();
      var block = this.Block(t => t.IsKeyword("Case") || t.IsKeyword("End") && this.PeekAt(1).IsKeyword("Select"));
      cases.Add(new(clauses, block, line));
    }
    return this.Node(new VbSelect(expression, cases), first);
  }

  private VbLoopVariable LoopVariable() {
    var first = _p;
    if (this.Current.Kind == VbTokenKind.Identifier && (this.PeekAt(1).IsKeyword("As") || this.PeekAt(1).Is("?") || this.PeekAt(1).Is("(") && this.PeekAt(2).Is(")"))) {
      var name = this.ModifiedName(allowBounds: false);
      VbType? type = this.AcceptKeyword("As") ? this.Type() : null;
      var variable = this.Node(new VbName(name.Name), first);
      return new(variable, type, name);
    }
    return new(this.Postfix(), null, null);
  }

  private VbFor For(int first) {
    this.Next();
    var variable = this.LoopVariable();
    this.Expect("=");
    var from = this.Expression();
    this.ExpectKeyword("To");
    var to = this.Expression();
    var step = this.AcceptKeyword("Step") ? this.Expression() : null;
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("Next"));
    this.CloseNext();
    return this.Node(new VbFor(variable, from, to, step, block), first);
  }

  private VbForEach ForEach(int first) {
    this.Next();
    this.Next();
    var variable = this.LoopVariable();
    this.ExpectKeyword("In");
    this.SkipLineEnds();
    var collection = this.Expression();
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("Next"));
    this.CloseNext();
    return this.Node(new VbForEach(variable, collection, block), first);
  }

  /// <summary>Reads <c>Next [a [, b …]]</c>; a list closes the enclosing loops too.</summary>
  private void CloseNext() {
    if (_pendingNext > 0) {
      --_pendingNext;
      if (_pendingNext == 0)
        this.EndOrFile();
      return;
    }
    this.ExpectKeyword("Next");
    var count = 0;
    if (!this.AtStatementEnd(_inLine))
      do {
        this.Postfix();
        ++count;
      } while (this.Accept(","));
    _pendingNext = Math.Max(0, count - 1);
    if (_pendingNext == 0)
      this.EndOrFile();
  }

  private VbWhile While(int first) {
    this.Next();
    var condition = this.Expression();
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("While") || t.IsKeyword("Wend"));
    if (this.AcceptKeyword("Wend"))
      this.EndOrFile();
    else
      this.ExpectEnd("While");
    return this.Node(new VbWhile(condition, block), first);
  }

  private VbDo Do(int first) {
    this.Next();
    VbExpression? top = null, bottom = null;
    bool topUntil = false, bottomUntil = false;
    if (this.Current.IsKeyword("While") || this.Current.IsWord("Until")) {
      topUntil = !this.Next().IsKeyword("While");
      top = this.Expression();
    }
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("Loop"));
    this.ExpectKeyword("Loop");
    if (this.Current.IsKeyword("While") || this.Current.IsWord("Until")) {
      bottomUntil = !this.Next().IsKeyword("While");
      bottom = this.Expression();
    }
    this.EndOrFile();
    return this.Node(new VbDo(top, topUntil, bottom, bottomUntil, block), first);
  }

  private VbTry Try(int first) {
    this.Next();
    this.EndStatement();
    bool Stop(VbToken t) => t.IsKeyword("Catch") || t.IsKeyword("Finally") || t.IsKeyword("End") && this.PeekAt(1).IsKeyword("Try");
    var block = this.Block(Stop);
    var catches = new List<VbCatch>();
    List<VbStatement>? @finally = null;
    while (true) {
      if (this.Current.IsKeyword("Catch")) {
        var line = this.Next().Line;
        VbToken? name = null;
        VbType? type = null;
        if (this.Current.Kind == VbTokenKind.Identifier) {
          name = this.Next();
          if (this.AcceptKeyword("As"))
            type = this.Type();
        }
        var when = this.AcceptKeyword("When") ? this.Expression() : null;
        this.EndStatement();
        catches.Add(new(name, type, when, this.Block(Stop), line));
        continue;
      }
      if (this.AcceptKeyword("Finally")) {
        this.EndStatement();
        @finally = this.Block(Stop);
        continue;
      }
      break;
    }
    this.ExpectEnd("Try");
    return this.Node(new VbTry(block, catches, @finally), first);
  }

  private VbUsing Using(int first) {
    this.Next();
    VbExpression? resource = null;
    List<VbDeclarator>? declarators = null;
    if (this.Current.Kind == VbTokenKind.Identifier && (this.PeekAt(1).IsKeyword("As") || this.PeekAt(1).Is("=") || this.PeekAt(1).Is(",")))
      declarators = this.Declarators();
    else
      resource = this.Expression();
    this.EndStatement();
    var block = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword("Using"));
    this.ExpectEnd("Using");
    return this.Node(new VbUsing(resource, declarators, block), first);
  }

  // ---- Expressions (VB spec 11.12.1, loosest first) ----------------------------------------------------

  internal VbExpression Expression() => this.Xor();

  private VbExpression Binary(Func<VbExpression> operand, Func<VbToken, string?> match) {
    var first = _p;
    var left = operand();
    while (match(this.Current) is { } op) {
      this.Next();
      this.SkipLineEnds();
      var right = operand();
      left = this.Node(new VbBinary(op, left, right), first);
    }
    return left;
  }

  private VbExpression Xor() => this.Binary(this.Or, t => t.IsKeyword("Xor") ? "Xor" : null);

  private VbExpression Or() => this.Binary(this.And, t => t.IsKeyword("Or") || t.IsKeyword("OrElse") ? t.Keyword : null);

  private VbExpression And() => this.Binary(this.Not, t => t.IsKeyword("And") || t.IsKeyword("AndAlso") ? t.Keyword : null);

  private VbExpression Not() {
    if (!this.Current.IsKeyword("Not"))
      return this.Comparison();
    var first = _p;
    this.Next();
    return this.Node(new VbUnary("Not", this.Not()), first);
  }

  private VbExpression Comparison() => this.Binary(this.Shift, t => t.Kind switch {
    VbTokenKind.Punctuation when t.Text is "=" or "<>" or "<" or ">" or "<=" or ">=" => t.Text,
    VbTokenKind.Keyword when t.Keyword is "Is" or "IsNot" or "Like" => t.Keyword,
    _ => null,
  });

  private VbExpression Shift() => this.Binary(this.Concatenation, t => t.Is("<<") || t.Is(">>") ? t.Text : null);

  private VbExpression Concatenation() => this.Binary(this.Additive, t => t.Is("&") ? "&" : null);

  private VbExpression Additive() => this.Binary(this.Modulus, t => t.Is("+") || t.Is("-") ? t.Text : null);

  private VbExpression Modulus() => this.Binary(this.IntegerDivision, t => t.IsKeyword("Mod") ? "Mod" : null);

  private VbExpression IntegerDivision() => this.Binary(this.Multiplicative, t => t.Is("\\") ? "\\" : null);

  private VbExpression Multiplicative() => this.Binary(this.Unary, t => t.Is("*") || t.Is("/") ? t.Text : null);

  private VbExpression Unary() {
    var first = _p;
    // "a = Not b" puts Not where an operand is expected; it then binds as loosely as Not does.
    if (this.Current.IsKeyword("Not"))
      return this.Not();
    if (this.Current.Is("-") || this.Current.Is("+")) {
      var op = this.Next().Text;
      return this.Node(new VbUnary(op, this.Unary()), first);
    }
    return this.Exponent();
  }

  private VbExpression Exponent() {
    var first = _p;
    var left = this.AwaitOrPostfix();
    while (this.Current.Is("^")) {
      this.Next();
      this.SkipLineEnds();
      VbExpression right;
      if (this.Current.Is("-") || this.Current.Is("+")) {
        var start = _p;
        var op = this.Next().Text;
        right = this.Node(new VbUnary(op, this.AwaitOrPostfix()), start);
      } else
        right = this.AwaitOrPostfix();
      left = this.Node(new VbBinary("^", left, right), first);
    }
    return left;
  }

  private VbExpression AwaitOrPostfix() {
    var first = _p;
    if (this.Current.IsWord("Await") && this.StartsExpression(this.PeekAt(1))) {
      this.Next();
      return this.Node(new VbUnary("Await", this.AwaitOrPostfix()), first);
    }
    return this.Postfix();
  }

  private bool StartsExpression(VbToken token) => token.Kind switch {
    VbTokenKind.Identifier or VbTokenKind.IntegerLiteral or VbTokenKind.FloatingLiteral or VbTokenKind.DecimalLiteral or VbTokenKind.StringLiteral
      or VbTokenKind.CharacterLiteral or VbTokenKind.DateLiteral or VbTokenKind.InterpolatedString => true,
    VbTokenKind.Keyword => token.Keyword is "Me" or "MyBase" or "MyClass" or "New" or "Nothing" or "True" or "False" or "CType" or "DirectCast" or "TryCast" or "GetType" or "If" or "Not",
    VbTokenKind.Punctuation => token.Text is "(" or "-",
    _ => false,
  };

  /// <summary>A primary expression followed by member accesses, invocations and dictionary lookups.</summary>
  private VbExpression Postfix() {
    var first = _p;
    var expression = this.Primary();
    while (true) {
      var token = this.Current;
      // The line may continue between the two signs of "?.".
      var split = token.Is("?") && this.PeekAt(1).Is(".");
      if (split || token.Is(".") || token.Is("?.")) {
        this.Next();
        if (split)
          this.Next();
        this.SkipLineEnds();
        var name = this.ExpectName();
        var typeArguments = this.Current.Is("(") && this.PeekAt(1).IsKeyword("Of") ? this.TypeArgumentList() : null;
        expression = this.Node(new VbMemberAccess(expression, split ? "?." : token.Text, name, typeArguments), first);
      } else if (token.Is("!") && this.PeekAt(1).Kind is VbTokenKind.Identifier or VbTokenKind.Keyword) {
        this.Next();
        var name = this.Next();
        expression = this.Node(new VbMemberAccess(expression, "!", name, null), first);
      } else if (token.Kind == VbTokenKind.XmlAxis) {
        this.Next();
        expression = this.Node(XmlAxis(expression, token), first);
      } else if (token.Is("(")) {
        var arguments = this.Arguments();
        expression = this.Node(new VbInvocation(expression, arguments), first);
      } else if (token.Is("?(")) {
        var arguments = this.Arguments(open: "?(");
        expression = this.Node(new VbInvocation(expression, arguments, nullConditional: true), first);
      } else
        return expression;
    }
  }

  private static VbXmlMemberAccess XmlAxis(VbExpression? target, VbToken token) {
    var axis = token.Text.StartsWith("...", StringComparison.Ordinal) ? VbXmlAxis.Descendant
      : token.Text.StartsWith(".@", StringComparison.Ordinal) ? VbXmlAxis.Attribute : VbXmlAxis.Child;
    var name = token.Identifier!;
    var colon = name.IndexOf(':');
    return new(target, axis, colon < 0 ? new(null, name) : new(name[..colon], name[(colon + 1)..]));
  }

  private List<VbArgument> Arguments(string open = "(") {
    var result = new List<VbArgument>();
    this.Expect(open);
    if (this.BeforeClosing(")")) {
      this.Next();
      return result;
    }
    do {
      this.SkipLineEnds();
      var first = _p;
      if (this.Current.Is(",") || this.Current.Is(")")) {
        result.Add(this.Node(new VbArgument(null, null), first));
        continue;
      }
      VbToken? name = null;
      if (this.Current.Kind is VbTokenKind.Identifier or VbTokenKind.Keyword && this.PeekAt(1).Is(":=")) {
        name = this.Next();
        this.Next();
        this.SkipLineEnds();
      }
      var value = this.Expression();
      if (name is null && this.AcceptKeyword("To")) {
        var upper = this.Expression();
        result.Add(this.Node(new VbArgument(null, upper, value), first));
        continue;
      }
      result.Add(this.Node(new VbArgument(name, value), first));
    } while (this.Accept(","));
    this.BeforeClosing(")");
    this.Expect(")");
    return result;
  }

  private VbExpression Primary() {
    var first = _p;
    var token = this.Current;
    switch (token.Kind) {
      case VbTokenKind.IntegerLiteral:
      case VbTokenKind.FloatingLiteral:
      case VbTokenKind.DecimalLiteral:
      case VbTokenKind.StringLiteral:
      case VbTokenKind.CharacterLiteral:
      case VbTokenKind.DateLiteral:
        this.Next();
        return this.Node(new VbLiteral(token), first);
      case VbTokenKind.InterpolatedString:
        this.Next();
        return this.Node(this.Interpolated(token), first);
      case VbTokenKind.XmlLiteral:
        this.Next();
        return this.Node(this.XmlLiteral(token), first);
      case VbTokenKind.XmlAxis:
        // An axis of the With object.
        this.Next();
        return this.Node(XmlAxis(null, token), first);
      case VbTokenKind.Identifier:
        return this.IdentifierPrimary(first);
      case VbTokenKind.Punctuation:
        switch (token.Text) {
          case "(": {
            this.Next();
            this.SkipLineEnds();
            var elements = new List<VbArgument>();
            do {
              this.SkipLineEnds();
              var start = _p;
              VbToken? name = null;
              if (this.PeekAt(1).Is(":=")) {
                name = this.ExpectName();
                this.Next();
                this.SkipLineEnds();
              }
              elements.Add(this.Node(new VbArgument(name, this.Expression()), start));
            } while (this.Accept(","));
            this.BeforeClosing(")");
            this.Expect(")");
            return this.Node<VbExpression>(elements is [{ Name: null, Value: { } inner }] ? new VbParenthesized(inner) : new VbTuple(elements), first);
          }
          case "{":
            return this.CollectionLiteral();
          case ".":
          case "!": {
            // A member of the With object.
            this.Next();
            var name = this.ExpectName();
            var typeArguments = token.Text == "." && this.Current.Is("(") && this.PeekAt(1).IsKeyword("Of") ? this.TypeArgumentList() : null;
            return this.Node(new VbMemberAccess(null, token.Text, name, typeArguments), first);
          }
          case "<":
            this.SkipXml();
            return this.Node(new VbUnsupportedExpression("XML literal"), first);
        }
        break;
      case VbTokenKind.Keyword:
        return this.KeywordPrimary(token, first);
    }
    throw new SyntaxError($"Expected an expression but found '{Describe(token)}'.");
  }

  private VbExpression IdentifierPrimary(int first) {
    var token = this.Current;
    if (!token.Escaped && token.TypeCharacter is null) {
      if ((token.IsWord("Async") || token.IsWord("Iterator")) && this.PeekAt(1) is { Kind: VbTokenKind.Keyword, Keyword: "Function" or "Sub" })
        return this.Lambda(first);
      if (this.AtQuery(_p))
        return this.Query();
    }
    this.Next();
    var typeArguments = this.Current.Is("(") && this.PeekAt(1).IsKeyword("Of") ? this.TypeArgumentList() : null;
    return this.Node(new VbName(token, typeArguments), first);
  }

  private VbExpression KeywordPrimary(VbToken token, int first) {
    var keyword = token.Keyword!;
    switch (keyword) {
      case "True":
      case "False":
      case "Nothing":
        this.Next();
        return this.Node(new VbLiteral(token), first);
      case "Me":
      case "MyBase":
      case "MyClass":
        this.Next();
        return this.Node(new VbKeywordExpression(keyword), first);
      case "Global": {
        this.Next();
        return this.Node(new VbKeywordExpression("Global"), first);
      }
      case "New":
        return this.New();
      case "CType":
      case "DirectCast":
      case "TryCast": {
        this.Next();
        this.Expect("(");
        this.SkipLineEnds();
        var operand = this.Expression();
        this.Expect(",");
        this.SkipLineEnds();
        var type = this.Type();
        this.BeforeClosing(")");
        this.Expect(")");
        return this.Node(new VbCast(keyword, operand, type), first);
      }
      case "GetType": {
        this.Next();
        this.Expect("(");
        var type = this.Type();
        this.Expect(")");
        return this.Node(new VbGetType(type), first);
      }
      case "NameOf": {
        this.Next();
        this.Expect("(");
        var operand = this.Expression();
        this.Expect(")");
        return this.Node(new VbNameOf(operand), first);
      }
      case "GetXmlNamespace": {
        this.Next();
        var arguments = this.Arguments();
        return this.Node<VbExpression>(arguments switch {
          [] => new VbGetXmlNamespace(""),
          [{ Name: null, Value: VbName { Identifier: var prefix } }] => new VbGetXmlNamespace(prefix),
          _ => new VbUnsupportedExpression("GetXmlNamespace"),
        }, first);
      }
      case "TypeOf": {
        this.Next();
        var operand = this.Shift();
        var negated = this.Current.IsKeyword("IsNot");
        if (!this.AcceptKeyword("Is") && !this.AcceptKeyword("IsNot"))
          throw new SyntaxError("Expected 'Is' or 'IsNot' after 'TypeOf'.");
        var type = this.Type();
        return this.Node(new VbTypeOf(operand, type, negated), first);
      }
      case "AddressOf": {
        this.Next();
        return this.Node(new VbUnary("AddressOf", this.Postfix()), first);
      }
      case "If" when this.PeekAt(1).Is("("): {
        this.Next();
        var arguments = this.Arguments();
        if (arguments.Count is not (2 or 3) || arguments.Any(a => a.Value is null || a.Name is not null))
          throw new SyntaxError("'If' needs two or three arguments.");
        return this.Node(arguments.Count == 3
          ? new VbTernary(arguments[0].Value, arguments[1].Value!, arguments[2].Value!)
          : new VbTernary(null, arguments[0].Value!, arguments[1].Value!), first);
      }
      case "Function":
      case "Sub":
        return this.Lambda(first);
    }
    if (Conversions.Contains(keyword) && this.PeekAt(1).Is("(")) {
      this.Next();
      this.Expect("(");
      this.SkipLineEnds();
      var operand = this.Expression();
      this.BeforeClosing(")");
      this.Expect(")");
      return this.Node(new VbCast(keyword, operand, null), first);
    }
    if (Predefined.Contains(keyword)) {
      var type = this.Node(new VbPredefinedType(keyword), first);
      this.Next();
      type.Last = first;
      return this.Node(new VbTypeExpression(type), first);
    }
    throw new SyntaxError($"Expected an expression but found '{token.Text}'.");
  }

  private VbExpression New() {
    var first = _p;
    this.ExpectKeyword("New");
    if (this.Current.IsKeyword("With")) {
      this.Next();
      return this.Node(new VbAnonymousNew(this.FieldInitializers()), first);
    }
    var type = this.Type(allowArray: false);
    List<VbArgument>? arguments = null;
    if (this.Current.Is("("))
      arguments = this.Arguments();
    else if (this.Current.Is("?(")) {
      // "New Date?(value)": the two signs are one token.
      type = this.Node(new VbNullableType(type), first + 1);
      arguments = this.Arguments(open: "?(");
    }
    // "New T(5) {}", "New T() {1, 2}", "New T(,) {{…}}", "New T(2)() {}": an array creation.
    var ranks = new List<int>();
    if (arguments is not null && (this.Current.Is("{") || this.Current.Is("("))) {
      var levels = arguments.Count == 0 ? 1 : arguments.Count;
      ranks.Add(levels);
      while (this.Current.Is("(")) {
        this.Next();
        var rank = 1;
        while (this.Accept(","))
          ++rank;
        this.Expect(")");
        ranks.Add(rank);
      }
      if (this.Current.Is("{")) {
        var bounds = arguments.Count == 0 || arguments.All(a => a.Value is null) ? null : arguments;
        if (bounds is null && arguments.Count > 1)
          ranks[0] = arguments.Count;
        var initializer = (VbCollectionLiteral)this.CollectionLiteral();
        return this.Node(new VbArrayCreation(type, bounds, ranks, initializer), first);
      }
      throw new SyntaxError("An array creation needs an initializer '{ }'.");
    }
    if (type is VbArrayType array && this.Current.Is("{")) {
      var initializer = (VbCollectionLiteral)this.CollectionLiteral();
      return this.Node(new VbArrayCreation(array.Element, null, array.Ranks, initializer), first);
    }
    if (this.Current.IsKeyword("With")) {
      this.Next();
      return this.Node(new VbNew(type, arguments) { Members = this.FieldInitializers() }, first);
    }
    // "In New List(Of T) From y In …" goes on with a query clause, not with a collection initializer.
    if (this.Current.IsWord("From") && _tokens[this.SkipLineEndsFrom(_p + 1)].Is("{")) {
      this.Next();
      this.SkipLineEnds();
      return this.Node(new VbNew(type, arguments) { Collection = (VbCollectionLiteral)this.CollectionLiteral() }, first);
    }
    return this.Node(new VbNew(type, arguments), first);
  }

  private List<VbFieldInitializer> FieldInitializers() {
    this.SkipLineEnds();
    this.Expect("{");
    var result = new List<VbFieldInitializer>();
    do {
      this.SkipLineEnds();
      var key = this.AcceptWord("Key");
      if (this.Accept(".")) {
        var name = this.ExpectName();
        this.Expect("=");
        this.SkipLineEnds();
        result.Add(new(name, this.Expression(), key));
      } else
        result.Add(new(null, this.Expression(), key));
    } while (this.Accept(","));
    this.BeforeClosing("}");
    this.Expect("}");
    return result;
  }

  private VbExpression CollectionLiteral() {
    var first = _p;
    this.Expect("{");
    var items = new List<VbExpression>();
    if (!this.BeforeClosing("}"))
      do {
        this.SkipLineEnds();
        items.Add(this.Expression());
      } while (this.Accept(","));
    this.BeforeClosing("}");
    this.Expect("}");
    return this.Node(new VbCollectionLiteral(items), first);
  }

  private VbExpression Lambda(int first) {
    var modifiers = new List<string>();
    while (this.Current.IsWord("Async") || this.Current.IsWord("Iterator"))
      modifiers.Add(this.Next().IsWord("Async") ? "Async" : "Iterator");
    var isFunction = this.Next().Keyword == "Function";
    var parameters = this.Current.Is("(") ? this.Parameters() : [];
    VbType? returnType = null;
    if (isFunction && this.AcceptKeyword("As"))
      returnType = this.Type();
    if (this.Current.Kind == VbTokenKind.EndOfLine) {
      this.Next();
      var keyword = isFunction ? "Function" : "Sub";
      var block = this.Block(t => t.IsKeyword("End") && this.PeekAt(1).IsKeyword(keyword));
      this.ExpectKeyword("End");
      this.ExpectKeyword(keyword);
      return this.Node(new VbLambda(isFunction, modifiers, parameters, returnType) { Block = block }, first);
    }
    if (isFunction)
      return this.Node(new VbLambda(isFunction, modifiers, parameters, returnType) { Body = this.Expression() }, first);
    var statement = this.StatementCore(singleLine: true);
    return this.Node(new VbLambda(isFunction, modifiers, parameters, returnType) { Statement = statement }, first);
  }

  private VbInterpolatedString Interpolated(VbToken token) {
    var parts = new List<VbInterpolation>();
    foreach (var part in token.Parts!) {
      if (part.Text is not null) {
        parts.Add(new(part.Text, null, null, null));
        continue;
      }
      var expression = ParseExpression(_text.Substring(part.ExpressionStart, part.ExpressionLength), out var diagnostics);
      foreach (var diagnostic in diagnostics)
        _diagnostics.Add(diagnostic with { Line = token.Line + diagnostic.Line - 1 });
      parts.Add(new(null, expression, part.Alignment, part.Format));
    }
    return new(parts);
  }

  private VbXmlLiteral XmlLiteral(VbToken token) {
    var holes = new List<VbXmlEmbedded>();
    Collect(token.Xml!, holes);
    var expressions = new VbExpression[holes.Count];
    foreach (var hole in holes) {
      expressions[hole.Index] = ParseExpression(_text.Substring(hole.Start, hole.Length), out var diagnostics);
      var line = token.Line + _text.AsSpan(token.Start, hole.Start - token.Start).Count('\n');
      foreach (var diagnostic in diagnostics)
        _diagnostics.Add(diagnostic with { Line = line + diagnostic.Line - 1 });
    }
    return new(token.Xml!, expressions);

    static void Collect(VbXmlNode node, List<VbXmlEmbedded> holes) {
      switch (node) {
        case VbXmlEmbedded embedded:
          holes.Add(embedded);
          break;
        case VbXmlAttribute { Expression: { } value }:
          holes.Add(value);
          break;
        case VbXmlElement element:
          if (element.NameExpression is { } name)
            holes.Add(name);
          foreach (var child in element.Attributes)
            Collect(child, holes);
          foreach (var child in element.Content)
            Collect(child, holes);
          break;
        case VbXmlDocument document:
          foreach (var child in document.Content)
            Collect(child, holes);
          break;
      }
    }
  }

  private void SkipXml() {
    // A malformed XML literal is reported, not converted: skip to the end of the logical line.
    var depth = 0;
    while (this.Current.Kind != VbTokenKind.EndOfFile) {
      if (this.Current.Is("("))
        ++depth;
      else if (this.Current.Is(")")) {
        if (depth == 0)
          return;
        --depth;
      } else if (this.Current.Kind == VbTokenKind.EndOfLine && depth == 0 && !this.PeekAt(1).Is("<"))
        return;
      this.Next();
    }
  }

  // ---- Query expressions (VB spec 11.21) ---------------------------------------------------------------

  /// <summary>The index of the first token at or after <paramref name="i"/> that is no line end.</summary>
  private int SkipLineEndsFrom(int i) {
    while (_tokens[i].Kind == VbTokenKind.EndOfLine)
      ++i;
    return i;
  }

  /// <summary>Whether <c>From</c> or <c>Aggregate</c> at <paramref name="i"/> starts a query: a range variable and <c>In</c> or <c>As</c> follow.</summary>
  private bool AtQuery(int i) {
    if (!_tokens[i].IsWord("From") && !_tokens[i].IsWord("Aggregate"))
      return false;
    return this.AtCollectionRange(i + 1);
  }

  private bool AtCollectionRange(int i) {
    i = this.SkipLineEndsFrom(i);
    if (_tokens[i].Kind != VbTokenKind.Identifier)
      return false;
    if (_tokens[++i].Is("?"))
      ++i;
    i = this.SkipLineEndsFrom(i);
    return _tokens[i].IsKeyword("In") || _tokens[i].IsKeyword("As");
  }

  /// <summary>
  /// Whether a query clause follows, on this line or after line ends (VB spec 13.3.2 continues a line before a query
  /// operator); steps over the line ends if so. As for the Visual Basic compiler, any line that starts with such a
  /// word goes on with the query, except <c>Select Case</c>; a blank or comment line in between ends the query.
  /// </summary>
  private bool AtClause() {
    var i = this.Current.Kind == VbTokenKind.EndOfLine ? _p + 1 : _p;
    var token = _tokens[i];
    if (token.Kind is not (VbTokenKind.Identifier or VbTokenKind.Keyword) || token.Escaped)
      return false;
    // An identifier or keyword always has a token after it: the end of the file at the least.
    var next = _tokens[i + 1];
    var clause = token.Keyword switch {
      "Select" => !next.IsKeyword("Case"),
      "Let" => true,
      not null => false,
      _ => token.IsWord("Where") || token.IsWord("Skip") || token.IsWord("Take") || token.IsWord("Group") || token.IsWord("Distinct")
        || token.IsWord("Order") && _tokens[this.SkipLineEndsFrom(i + 1)].IsWord("By")
        || token.IsWord("Join") && this.AtCollectionRange(i + 1)
        || this.AtQuery(i),
    };
    if (clause)
      _p = i;
    return clause;
  }

  /// <summary>Accepts a word of a query clause, with line ends allowed before and after it.</summary>
  private bool AcceptQueryWord(string word) {
    var i = this.SkipLineEndsFrom(_p);
    if (!_tokens[i].IsWord(word))
      return false;
    _p = i + 1;
    this.SkipLineEnds();
    return true;
  }

  private void ExpectQueryWord(string word) {
    if (!this.AcceptQueryWord(word))
      throw new SyntaxError($"Expected '{word}' but found '{Describe(this.Current)}'.");
  }

  private VbQuery Query() {
    var first = _p;
    var clauses = new List<VbQueryClause>();
    if (this.Current.IsWord("Aggregate"))
      clauses.Add(this.QueryClause());
    else
      do
        clauses.Add(this.QueryClause());
      while (this.AtClause());
    return this.Node(new VbQuery(clauses), first);
  }

  private VbQueryClause QueryClause() {
    var first = _p;
    var token = this.Next();
    this.SkipLineEnds();
    switch (token.Keyword ?? token.Identifier!.ToUpperInvariant()) {
      case "FROM":
        return this.Node(new VbFromClause(this.CollectionRanges()), first);
      case "WHERE":
        return this.Node(new VbWhereClause(this.Expression()), first);
      case "Let":
        return this.Node(new VbLetClause(this.ExpressionRanges()), first);
      case "Select":
        return this.Node(new VbSelectClause(this.ExpressionRanges()), first);
      case "DISTINCT":
        // A line end after Distinct may end the statement.
        while (_p > first + 1)
          --_p;
        return this.Node(new VbDistinctClause(), first);
      case "SKIP" or "TAKE":
        return this.Node(new VbPartitionClause(token.IsWord("Skip") ? "Skip" : "Take", this.AcceptQueryWord("While"), this.Expression()), first);
      case "ORDER": {
        this.ExpectQueryWord("By");
        var keys = new List<(VbExpression, bool)>();
        do {
          this.SkipLineEnds();
          var key = this.Expression();
          var end = _p;
          var descending = this.AcceptQueryWord("Descending");
          if (descending || this.AcceptQueryWord("Ascending"))
            // As after Distinct: only the word itself belongs to the clause.
            _p = this.SkipLineEndsFrom(end) + 1;
          keys.Add((key, descending));
        } while (this.Accept(","));
        return this.Node(new VbOrderByClause(keys), first);
      }
      case "JOIN":
        return this.Join(first, group: false);
      case "GROUP": {
        if (this.Current.IsWord("Join") && this.AtCollectionRange(_p + 1)) {
          this.Next();
          this.SkipLineEnds();
          return this.Join(first, group: true);
        }
        var items = this.AcceptQueryWord("By") ? null : this.ExpressionRanges();
        if (items is not null)
          this.ExpectQueryWord("By");
        var keys = this.ExpressionRanges();
        this.ExpectQueryWord("Into");
        return this.Node(new VbGroupByClause(items ?? [], keys, this.Aggregations()), first);
      }
      case "AGGREGATE": {
        var start = _p;
        var clauses = new List<VbQueryClause> { this.Node(new VbFromClause(this.CollectionRanges()), start) };
        while (this.AtClause())
          clauses.Add(this.QueryClause());
        this.ExpectQueryWord("Into");
        return this.Node(new VbAggregateClause(clauses, this.Aggregations()), first);
      }
    }
    throw new SyntaxError($"Unexpected '{token.Text}' in a query.");
  }

  private List<VbCollectionRange> CollectionRanges() {
    var result = new List<VbCollectionRange>();
    do {
      this.SkipLineEnds();
      result.Add(this.CollectionRange());
    } while (this.Accept(","));
    return result;
  }

  private VbCollectionRange CollectionRange() {
    var name = this.ExpectIdentifier();
    this.Accept("?");
    var type = this.AcceptQueryWord("As") ? this.Type() : null;
    this.ExpectQueryWord("In");
    return new(name, type, this.Expression());
  }

  private List<VbExpressionRange> ExpressionRanges() {
    var result = new List<VbExpressionRange>();
    do {
      this.SkipLineEnds();
      VbToken? name = null;
      VbType? type = null;
      if (this.Current.Kind == VbTokenKind.Identifier && (this.PeekAt(1).Is("=") || this.PeekAt(1).IsKeyword("As") || this.PeekAt(1).Is("?") && this.PeekAt(2).Is("="))) {
        name = this.Next();
        this.Accept("?");
        type = this.AcceptKeyword("As") ? this.Type() : null;
        this.Expect("=");
        this.SkipLineEnds();
      }
      result.Add(new(name, type, this.Expression()));
    } while (this.Accept(","));
    return result;
  }

  /// <summary><c>y In ys [Join …] On a Equals b [And …] [Into …]</c>, after the word <c>Join</c>.</summary>
  private VbJoinClause Join(int first, bool group) {
    var range = this.CollectionRange();
    var joins = new List<VbJoinClause>();
    while (this.AtClause() && (this.Current.IsWord("Join") || this.Current.IsWord("Group") && this.PeekAt(1).IsWord("Join")))
      joins.Add((VbJoinClause)this.QueryClause());
    this.ExpectQueryWord("On");
    var conditions = new List<(VbExpression, VbExpression)>();
    do {
      // The keys bind tighter than a comparison, so And joins conditions.
      var left = this.Shift();
      this.ExpectQueryWord("Equals");
      conditions.Add((left, this.Shift()));
    } while (this.AcceptQueryWord("And"));
    IReadOnlyList<VbAggregation>? into = null;
    if (group) {
      this.ExpectQueryWord("Into");
      into = this.Aggregations();
    }
    return this.Node(new VbJoinClause(range with { Joins = joins }, conditions, into), first);
  }

  private List<VbAggregation> Aggregations() {
    var result = new List<VbAggregation>();
    do {
      this.SkipLineEnds();
      VbToken? alias = null;
      if (this.Current.Kind == VbTokenKind.Identifier && this.PeekAt(1).Is("=")) {
        alias = this.Next();
        this.Next();
        this.SkipLineEnds();
      }
      var function = this.ExpectIdentifier();
      if (function.IsWord("Group") && !this.Current.Is("(")) {
        result.Add(new(alias, function, null, true));
        continue;
      }
      VbExpression? argument = null;
      if (this.Accept("(")) {
        if (!this.BeforeClosing(")")) {
          this.SkipLineEnds();
          argument = this.Expression();
          this.BeforeClosing(")");
        }
        this.Expect(")");
      }
      result.Add(new(alias, function, argument, false));
    } while (this.Accept(","));
    return result;
  }
}
