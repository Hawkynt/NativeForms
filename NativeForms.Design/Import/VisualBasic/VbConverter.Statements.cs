using System.Globalization;

namespace Hawkynt.NativeForms.Design.VisualBasic;

internal sealed partial class VbConverter {
  private void Statements(IReadOnlyList<VbStatement> statements) {
    if (this.ErrorHandling(statements))
      return;
    var subscriptions = _method?.InitializeComponent == true ? this.DesignerSubscriptions(statements) : null;
    for (var i = 0; i < statements.Count; ++i) {
      var statement = statements[i];
      if (statement is VbLabel label) {
        this.Before(label);
        _w.Line(this.LabelName(label.Label) + ":" + (i == statements.Count - 1 ? ";" : ""));
        this.After(label);
        continue;
      }
      this.Statement(statement);
      if (subscriptions is not null && subscriptions.TryGetValue(i, out var lines))
        foreach (var line in lines)
          _w.Line(line);
    }
    if (subscriptions is not null && subscriptions.TryGetValue(-1, out var rest))
      foreach (var line in rest)
        _w.Line(line);
  }

  private string LabelName(VbToken label) => label.Kind == VbTokenKind.IntegerLiteral ? "label" + label.Text : CSharpWriter.Name(VbProjectModel.Identifier(label));

  private void Statement(VbStatement statement) {
    this.Before(statement);
    var start = _w.Length;
    var main = _w;
    var buffer = new CSharpWriter { Indent = main.Indent, NewLine = main.NewLine, Source = _source };
    _w = buffer;
    var scopes = _scopes.Select(s => new Dictionary<string, Local>(s, StringComparer.OrdinalIgnoreCase)).ToList();
    var comment = _nextComment;
    try {
      if (_resumeNext is not null)
        this.ResumeNextStatement(statement);
      else
        this.StatementCore(statement);
      _w = main;
      _w.Raw(buffer);
    } catch (Unsupported e) {
      _w = main;
      _scopes.Clear();
      _scopes.AddRange(scopes);
      _nextComment = comment;
      this.KeepOriginal(statement, e.What, e.Message);
    }
    _ = start;
    this.After(statement);
  }

  /// <summary>A block in braces with its own scope; the comments before <paramref name="end"/> stay inside it.</summary>
  private void Block(IReadOnlyList<VbStatement> statements, int end) {
    _w.Line("{");
    ++_w.Indent;
    this.PushScope();
    this.Statements(statements);
    this.Flush(end);
    this.PopScope();
    --_w.Indent;
    _w.Line("}");
  }

  /// <summary>Where the comments of a block end: the next block's first statement, or the end of the whole statement.</summary>
  private int EndOf(VbNode node) => _tree.Tokens[node.Last].Start;

  private static int StartOf(VbSyntaxTree tree, IReadOnlyList<VbStatement> block, int fallback) => block.Count > 0 ? tree.Tokens[block[0].First].Start : fallback;

  private void StatementCore(VbStatement statement) {
    switch (statement) {
      case VbLocalDeclaration declaration:
        this.LocalDeclaration(declaration);
        break;
      case VbAssignment assignment:
        this.Assignment(assignment);
        break;
      case VbExpressionStatement expression:
        this.ExpressionStatement(expression);
        break;
      case VbIf @if:
        this.If(@if);
        break;
      case VbSelect select:
        this.Select(select);
        break;
      case VbFor @for:
        this.For(@for);
        break;
      case VbForEach forEach:
        this.ForEach(forEach);
        break;
      case VbWhile @while:
        _w.Line("while (" + this.Condition(@while.Condition) + ")");
        this.Loop("While", @while.Block, this.EndOf(@while));
        break;
      case VbDo @do:
        this.Do(@do);
        break;
      case VbTry @try:
        this.Try(@try);
        break;
      case VbUsing @using:
        this.Using(@using);
        break;
      case VbSyncLock @lock:
        _w.Line("lock (" + this.Expr(@lock.Expression).Text + ")");
        this.Block(@lock.Block, this.EndOf(@lock));
        break;
      case VbWith with:
        this.With(with);
        break;
      case VbExit exit:
        this.Exit(exit);
        break;
      case VbContinue @continue:
        this.Continue(@continue);
        break;
      case VbReturn @return:
        this.Return(@return);
        break;
      case VbThrow @throw:
        _w.Line(@throw.Value is null ? "throw;" : "throw " + this.Expr(@throw.Value).Text + ";");
        break;
      case VbRaiseEvent raise:
        this.RaiseEvent(raise);
        break;
      case VbHandlerStatement handler:
        _w.Line(this.Expr(handler.Event).Text + (handler.Add ? " += " : " -= ") + this.Handler(handler.Handler).Text + ";");
        break;
      case VbReDim reDim:
        this.ReDim(reDim);
        break;
      case VbErase erase:
        foreach (var target in erase.Targets)
          _w.Line(this.Expr(target).Text + " = null;");
        break;
      case VbGoTo @goto:
        _w.Line("goto " + this.LabelName(@goto.Label) + ";");
        break;
      case VbSimpleStatement { Keyword: "Stop" }:
        _w.Line("System.Diagnostics.Debugger.Break();");
        break;
      case VbSimpleStatement { Keyword: "End" }:
        // Visual Basic ends the process whatever happens; Application.Exit first lets every open form hear
        // FormClosing and FormClosed (ApplicationExitCall), so its save-on-close code runs.
        _w.Line("Application.Exit();");
        _w.Line("Environment.Exit(0);");
        this.Using("System");
        this.Using("System.Windows.Forms");
        this.Report(statement, "End", MigrationOutcome.Adjusted, "End became Application.Exit() then Environment.Exit(0): the open forms close first (FormClosing and FormClosed run), then the process ends whether or not a form cancelled; as in Visual Basic, the Finally blocks of the methods still running do not run.");
        break;
      case VbSimpleStatement { Keyword: "Yield", Value: { } value }:
        _w.Line("yield return " + this.Expr(value).Text + ";");
        break;
      case VbOnError or VbResume:
        throw NotConverted("On Error", "Unstructured error handling converts as an On Error GoTo handler before the method's Exit (which may Resume at an exit label), "
          + "or as On Error Resume Next before simple statements, declarations, returns and If blocks; loops, Select Case, several handlers and Resume Next in a handler do not.");
      case VbSimpleStatement { Keyword: "Error", Value: { } number }:
        // The exception the Visual Basic runtime maps the error number to, which also sets Err.
        this.Using(CompilerServices);
        _w.Line("throw ProjectData.CreateProjectError(" + this.Converted(number, "int").Text + ");");
        break;
      case VbUnsupportedStatement unsupported:
        throw NotConverted("Statement", "This statement could not be read: " + unsupported.What);
      case VbLabel label:
        _w.Line(this.LabelName(label.Label) + ":;");
        break;
      default:
        throw NotConverted(statement.GetType().Name[2..], "This statement is not converted.");
    }
  }

  // ---- Declarations and assignments ---------------------------------------------------------------------

  private void LocalDeclaration(VbLocalDeclaration declaration) {
    if (declaration.Modifiers.Contains("Static")) {
      this.StaticLocal(declaration);
      return;
    }
    var isConst = declaration.Modifiers.Contains("Const");
    foreach (var declarator in declaration.Declarators) {
      if (declarator.AsNew && declarator.Names.Count == 1 && declarator.Value is VbNew creation && !isConst) {
        var name = declarator.Names[0];
        var type = this.TypeName(creation.Type);
        var value = this.Expr(creation).Text;
        this.Declare(name.Identifier, type);
        _w.Line("var " + CSharpWriter.Name(name.Identifier) + " = " + value + ";");
        continue;
      }
      _w.Line((isConst ? "const " : "") + this.Declarator(declarator, isConst, local: true) + ";");
    }
  }

  /// <summary>A <c>Static</c> local keeps its value between calls: it becomes a field of the type.</summary>
  private void StaticLocal(VbLocalDeclaration declaration) {
    foreach (var declarator in declaration.Declarators)
      foreach (var name in declarator.Names) {
        var type = this.DeclaredType(declarator, name) ?? (declarator.Value is null ? "object" : this.InferType(declarator.Value) ?? "object");
        var field = this.Fresh("_" + char.ToLowerInvariant(_method!.Name[0]) + _method.Name[1..] + "_" + name.Identifier);
        var value = declarator.Value is null ? "" : " = " + this.Initializer(declarator.Value, type);
        var modifiers = "private " + (_method.IsShared ? "static " : "");
        if (declarator.Value is { } initial && _type is not null && this.ReadsInstance(_type, [initial])) {
          // Visual Basic runs the initializer when the statement is first reached.
          var ready = this.Fresh(field + "Set");
          _method.StaticFields.Add(modifiers + type + " " + field + ";");
          _method.StaticFields.Add(modifiers + "bool " + ready + ";");
          _w.Open("if (!" + ready + ")");
          _w.Line(ready + " = true;");
          _w.Line(field + value + ";");
          _w.Close();
        } else
          _method.StaticFields.Add(modifiers + type + " " + field + value + ";");
        _scopes[^1][name.Identifier] = new(field, type, type.EndsWith(']'));
        this.Report(declaration, name.Identifier, MigrationOutcome.Adjusted, $"The Static local became the field {field}; its initializer runs once per {(_method.IsShared ? "type" : "instance")}.");
      }
  }

  private void Assignment(VbAssignment assignment) {
    // A parameterized property: obj.Item(1) = value becomes obj.SetItem(1, value).
    if (assignment.Operator == "=" && assignment.Target is VbInvocation { Target: var callee } invocation && this.ParameterizedPropertyOf(callee) is { } property) {
      var receiver = callee is VbMemberAccess access && access.Target is not null ? this.Expr(access.Target).AsPrimary + "." : "";
      var args = this.Arguments(invocation.Arguments, null);
      _w.Line(receiver + "Set" + property.Name + "(" + args + (args.Length > 0 ? ", " : "") + this.Expr(assignment.Value).Text + ");");
      return;
    }
    if (assignment is { Operator: "=", Target: VbXmlMemberAccess { Axis: VbXmlAxis.Attribute } attributeAxis }) {
      this.XmlAttributeAssignment(attributeAxis, assignment.Value);
      return;
    }
    if (assignment.Target is VbInvocation { Target: VbName { Identifier: var mid } } midCall && mid.Equals("Mid", StringComparison.OrdinalIgnoreCase)) {
      this.MidStatement(midCall, assignment.Value);
      return;
    }

    var target = this.Target(assignment.Target);
    var type = this.InferType(assignment.Target);
    switch (assignment.Operator) {
      case "=":
        _w.Line(target.Text + " = " + this.Converted(assignment.Value, type).Text + ";");
        return;
      case "+=" when !(IsNumeric(type) && IsNumeric(this.InferType(assignment.Value)) || type == "string" && this.InferType(assignment.Value) is "string" or "char"):
        _w.Line(target.Text + " = __Vb.Add(" + target.Text + ", " + this.Expr(assignment.Value).Text + ");");
        return;
      case "+=" or "-=" or "*=" or "<<=" or ">>=":
        _w.Line(target.Text + " " + assignment.Operator + " " + this.Expr(assignment.Value).Text + ";");
        return;
      case "&=":
        _w.Line(type == "string" && JoinsAlike(this.InferType(assignment.Value))
          ? target.Text + " += " + this.Expr(assignment.Value).Text + ";"
          : target.Text + " = __Vb.Concat(" + target.Text + ", " + this.Expr(assignment.Value).Text + ");");
        return;
      case "/=":
        _w.Line(type is "double" or "float" or "decimal"
          ? target.Text + " /= " + this.Expr(assignment.Value).Text + ";"
          : target.Text + " = __Vb.Divide(" + target.Text + ", " + this.Expr(assignment.Value).Text + ");");
        return;
      case "\\=":
        _w.Line(target.Text + " = __Vb.IntDiv(" + target.Text + ", " + this.Expr(assignment.Value).Text + ");");
        return;
      case "^=":
        this.Using("System");
        _w.Line(target.Text + " = Math.Pow(" + target.Text + ", " + this.Expr(assignment.Value).Text + ");");
        return;
    }
    throw NotConverted("Assignment", $"The assignment operator {assignment.Operator} is not converted.");
  }

  /// <summary>An assignment target; a function's own name is its result variable.</summary>
  /// <summary>
  /// <c>Mid(text, start[, length]) = value</c> replaces characters of <c>text</c> in place, never changing its length; the
  /// runtime helper the Visual Basic compiler calls for it does exactly that. A property is read into a local and written back.
  /// </summary>
  private void MidStatement(VbInvocation mid, VbExpression value) {
    if (mid.Arguments.Count is < 2 or > 3 || mid.Arguments.Any(a => a.Value is null || a.Name is not null))
      throw NotConverted("Mid statement", "A Mid statement takes the string, the start and an optional length.");
    this.Using(CompilerServices);
    var start = this.Converted(mid.Arguments[1].Value!, "int").Text;
    var length = mid.Arguments.Count == 3 ? this.Converted(mid.Arguments[2].Value!, "int").Text : "int.MaxValue";
    var replacement = this.Converted(value, "string").Text;
    if (mid.Arguments[0].Value is VbName { Identifier: var name } && this.FindLocal(name) is { IsArray: false } local) {
      _w.Line("StringType.MidStmtStr(ref " + local.Name + ", " + start + ", " + length + ", " + replacement + ");");
      return;
    }
    var target = this.Target(mid.Arguments[0].Value!).Text;
    var text = this.Fresh("text");
    _w.Line("var " + text + " = " + target + ";");
    _w.Line("StringType.MidStmtStr(ref " + text + ", " + start + ", " + length + ", " + replacement + ");");
    _w.Line(target + " = " + text + ";");
  }

  private CsExpr Target(VbExpression target) {
    if (target is VbName name && _method?.ResultVariable is { } result && name.Identifier.Equals(_method.Name, StringComparison.OrdinalIgnoreCase) && this.FindLocal(name.Identifier) is null)
      return new(result);
    return this.Head(target);
  }

  /// <summary>
  /// An expression at the head of a statement. Designer code may leave out <c>Me.</c> (<c>SuspendLayout()</c>,
  /// <c>ClientSize = …</c>, <c>Controls.Add(…)</c>); in <c>InitializeComponent</c> such a name gets <c>this.</c> as C# designer code has it.
  /// </summary>
  private CsExpr Head(VbExpression expression) {
    if (_method?.InitializeComponent == true && HeadName(expression) is { } head && this.FindLocal(head.Identifier) is null && this.MemberOfScope(head.Identifier) is null
        && _project.ResolveDotted([head.Identifier], _file, _type, _ns) is null && _project.ResolveNamespace([head.Identifier], _file, _ns) is null
        && head.Identifier is not ("System" or "Microsoft" or "My" or "Global") && !VbRuntime.IsRuntimeMember(head.Identifier))
      _qualify = head;
    try {
      return this.Expr(expression);
    } finally {
      _qualify = null;
    }
  }

  private VbName? _qualify;

  private static VbName? HeadName(VbExpression expression) => expression switch {
    VbMemberAccess { Target: { } target } => HeadName(target),
    VbInvocation invocation => HeadName(invocation.Target),
    VbName name => name,
    _ => null,
  };

  private void ExpressionStatement(VbExpressionStatement statement) {
    var expression = statement.Expression;
    if (expression is VbInvocation invocation && this.CallByName(invocation) is { Type: "LET" or "SET", Value: { } value } assignment) {
      var target = assignment.Member;
      this.Assignment(new VbAssignment(target, "=", value) { First = invocation.First, Last = invocation.Last });
      return;
    }
    if (expression is VbUnary { Operator: "Await" } await) {
      _w.Line("await " + this.Expr(await.Operand).At(CsExpr.Unary) + ";");
      return;
    }
    var text = this.Head(expression);
    // VB calls a method without parentheses: "Me.Close".
    if (expression is VbMemberAccess or VbName && !text.Text.EndsWith(')'))
      text = new(text.AsPrimary + "()");
    _w.Line(text.Text + ";");
  }

  // ---- Control flow ---------------------------------------------------------------------------------------

  private string Condition(VbExpression condition) => this.Expr(condition).Text;

  private void If(VbIf @if) {
    var end = this.EndOf(@if);
    _w.Line("if (" + this.Condition(@if.Condition) + ")");
    var next = @if.ElseIfs.Count > 0 ? StartOf(_tree, @if.ElseIfs[0].Block, end) : StartOf(_tree, @if.Else ?? [], end);
    this.Block(@if.Then, @if.SingleLine ? 0 : next);
    for (var i = 0; i < @if.ElseIfs.Count; ++i) {
      var elseIf = @if.ElseIfs[i];
      _w.Line("else if (" + this.Condition(elseIf.Condition) + ")");
      next = i + 1 < @if.ElseIfs.Count ? StartOf(_tree, @if.ElseIfs[i + 1].Block, end) : StartOf(_tree, @if.Else ?? [], end);
      this.Block(elseIf.Block, next);
    }
    if (@if.Else is { } @else) {
      _w.Line("else");
      this.Block(@else, @if.SingleLine ? 0 : end);
    }
  }

  private void Loop(string kind, IReadOnlyList<VbStatement> block, int end, string? continueLabelSuffix = null) {
    var breakable = new Breakable { Kind = kind, BreakTarget = true, Loop = true };
    _breakables.Add(breakable);
    _w.Line("{");
    ++_w.Indent;
    this.PushScope();
    this.Statements(block);
    this.Flush(end);
    if (breakable.ContinueLabel is { } label)
      _w.Line(label + ":;");
    this.PopScope();
    --_w.Indent;
    _w.Line("}" + (continueLabelSuffix ?? ""));
    _breakables.Remove(breakable);
    if (breakable.BreakLabel is { } exit)
      _w.Line(exit + ":;");
  }

  private void Do(VbDo @do) {
    var end = this.EndOf(@do);
    string Test(VbExpression condition, bool until) => until ? "!" + this.Expr(condition).At(CsExpr.Unary) : this.Condition(condition);
    if (@do.Bottom is not null) {
      if (@do.Top is not null)
        throw NotConverted("Do Loop", "A Do loop with both a While/Until and a Loop While/Until condition is not converted.");
      _w.Line("do");
      this.Loop("Do", @do.Block, end, " while (" + Test(@do.Bottom, @do.BottomUntil) + ");");
      return;
    }
    _w.Line("while (" + (@do.Top is null ? "true" : Test(@do.Top, @do.TopUntil)) + ")");
    this.Loop("Do", @do.Block, end);
  }

  private void For(VbFor @for) {
    this.PushScope();
    var variable = @for.Variable;
    var from = this.Expr(@for.From);
    var to = this.Expr(@for.To);
    string name;
    string? declaredType = null;
    if (variable.Declared is { } declared) {
      declaredType = variable.Type is null ? this.InferType(@for.From) ?? "int" : this.TypeName(variable.Type);
      name = this.Declare(declared.Identifier, declaredType).Name;
    } else if (variable.Variable is VbName simple && this.FindLocal(simple.Identifier) is null && _type?.Find(simple.Identifier) is null && _file.Options.Infer) {
      declaredType = this.InferType(@for.From) ?? this.InferType(@for.To) ?? "int";
      name = this.Declare(simple.Identifier, declaredType).Name;
    } else
      name = this.Expr(variable.Variable).Text;

    // VB evaluates the bound and the step once; C# would evaluate them on every iteration.
    var bound = to.Text;
    var init = new List<string>();
    if (!IsStable(@for.To)) {
      var loopTo = this.Fresh("loopTo");
      if (declaredType is not null)
        init.Add(loopTo + " = " + to.Text);
      else
        _w.Line("var " + loopTo + " = " + to.Text + ";");
      bound = loopTo;
    }
    string condition, increment;
    if (@for.Step is null) {
      condition = name + " <= " + to.At(CsExpr.Relational).Replace(to.Text, bound, StringComparison.Ordinal);
      condition = name + " <= " + (bound == to.Text ? to.At(CsExpr.Relational) : bound);
      increment = name + "++";
    } else if (NumericSign(@for.Step) is { } sign) {
      var step = this.Expr(@for.Step);
      var magnitude = sign < 0 && step.Text.StartsWith('-') ? step.Text[1..] : step.Text;
      condition = name + (sign < 0 ? " >= " : " <= ") + (bound == to.Text ? to.At(CsExpr.Relational) : bound);
      increment = sign < 0 ? (magnitude == "1" ? name + "--" : name + " -= " + magnitude) : magnitude == "1" ? name + "++" : name + " += " + step.Text;
    } else {
      var stepName = this.Fresh("loopStep");
      var step = this.Expr(@for.Step);
      if (declaredType is not null)
        init.Add(stepName + " = " + step.Text);
      else
        _w.Line("var " + stepName + " = " + step.Text + ";");
      condition = stepName + " >= 0 ? " + name + " <= " + bound + " : " + name + " >= " + bound;
      increment = name + " += " + stepName;
    }
    var initializer = declaredType is not null ? declaredType + " " + name + " = " + from.Text + string.Concat(init.Select(i => ", " + i)) : name + " = " + from.Text;
    _w.Line("for (" + initializer + "; " + condition + "; " + increment + ")");
    this.Loop("For", @for.Block, this.EndOf(@for));
    this.PopScope();
  }

  /// <summary>Whether a bound reads the same on every iteration: a literal, a constant or a local.</summary>
  private bool IsStable(VbExpression expression) => expression switch {
    VbLiteral => true,
    VbUnary { Operator: "-", Operand: VbLiteral } => true,
    VbName name => this.FindLocal(name.Identifier) is not null || _type?.Find(name.Identifier) is { IsConst: true },
    VbMemberAccess { Target: VbName, Identifier: var member } => char.IsUpper(member[0]) && member.All(c => char.IsUpper(c) || c == '_'),
    _ => false,
  };

  private static int? NumericSign(VbExpression step) => step switch {
    VbLiteral { Token.Value: ulong value } => value == 0 ? 1 : 1,
    VbLiteral { Token.Value: double value } => Math.Sign(value) >= 0 ? 1 : -1,
    VbLiteral { Token.Value: decimal value } => Math.Sign(value) >= 0 ? 1 : -1,
    VbUnary { Operator: "-", Operand: VbLiteral } => -1,
    _ => null,
  };

  private void ForEach(VbForEach forEach) {
    this.PushScope();
    var variable = forEach.Variable;
    var collection = this.Expr(forEach.Collection).Text;
    string? assign = null;
    if (variable.Declared is { } declared) {
      var type = variable.Type is null ? "var" : this.TypeName(variable.Type);
      var name = this.Declare(declared.Identifier, type == "var" ? null : type).Name;
      _w.Line("foreach (" + type + " " + name + " in " + collection + ")");
    } else if (variable.Variable is VbName simple && this.FindLocal(simple.Identifier) is null && this.MemberOfScope(simple.Identifier) is not { Member.Kind: VbMemberKind.Field or VbMemberKind.Property }) {
      var name = this.Declare(simple.Identifier, null).Name;
      _w.Line("foreach (var " + name + " in " + collection + ")");
    } else {
      // C# needs a new variable: the loop assigns the existing one.
      var target = this.Expr(variable.Variable).Text;
      var item = this.Fresh(char.IsLetter(target[0]) ? target.Split('.')[^1].TrimStart('@') + "Item" : "item");
      _w.Line("foreach (var " + item + " in " + collection + ")");
      assign = target + " = " + item + ";";
    }
    if (assign is null) {
      this.Loop("For", forEach.Block, this.EndOf(forEach));
    } else {
      var breakable = new Breakable { Kind = "For", BreakTarget = true, Loop = true };
      _breakables.Add(breakable);
      _w.Line("{");
      ++_w.Indent;
      _w.Line(assign);
      this.PushScope();
      this.Statements(forEach.Block);
      this.Flush(this.EndOf(forEach));
      if (breakable.ContinueLabel is { } label)
        _w.Line(label + ":;");
      this.PopScope();
      --_w.Indent;
      _w.Line("}");
      _breakables.Remove(breakable);
      if (breakable.BreakLabel is { } exit)
        _w.Line(exit + ":;");
    }
    this.PopScope();
  }

  private void Exit(VbExit exit) {
    switch (exit.What) {
      case "Sub":
        _w.Line(_method?.IsIterator == true ? "yield break;" : "return;");
        return;
      case "Function":
      case "Property":
        _w.Line(_method?.ResultVariable is { } result ? "return " + result + ";" : _method?.IsFunction == true ? "return default;" : "return;");
        return;
    }
    var kind = exit.What == "Select" ? "Select" : exit.What;
    var index = _breakables.FindLastIndex(b => b.Kind == kind);
    if (index < 0)
      throw NotConverted("Exit " + exit.What, $"No enclosing {exit.What} for Exit {exit.What}.");
    var target = _breakables[index];
    var innermost = _breakables.FindLastIndex(b => b.BreakTarget);
    if (target.BreakTarget && innermost == index) {
      _w.Line("break;");
      return;
    }
    target.BreakLabel ??= this.Fresh("exit" + kind);
    _w.Line("goto " + target.BreakLabel + ";");
  }

  private void Continue(VbContinue @continue) {
    var index = _breakables.FindLastIndex(b => b.Kind == @continue.What && b.Loop);
    if (index < 0)
      throw NotConverted("Continue " + @continue.What, $"No enclosing {@continue.What} for Continue {@continue.What}.");
    if (_breakables.FindLastIndex(b => b.Loop) == index) {
      _w.Line("continue;");
      return;
    }
    var target = _breakables[index];
    target.ContinueLabel ??= this.Fresh("continue" + @continue.What);
    _w.Line("goto " + target.ContinueLabel + ";");
  }

  private void Return(VbReturn @return) {
    if (@return.Value is null) {
      _w.Line(_method?.IsIterator == true ? "yield break;" : _method?.ResultVariable is { } result ? "return " + result + ";" : "return;");
      return;
    }
    _w.Line("return " + this.Converted(@return.Value, _method?.ReturnType).Text + ";");
  }

  private void Try(VbTry @try) {
    var end = this.EndOf(@try);
    // Exit Try leaves the Try or Catch block for the statement after End Try, through Finally: a goto past the try does.
    var breakable = new Breakable { Kind = "Try" };
    _breakables.Add(breakable);
    _w.Line("try");
    var next = @try.Catches.Count > 0 ? StartOf(_tree, @try.Catches[0].Block, end) : StartOf(_tree, @try.Finally ?? [], end);
    this.Block(@try.Block, next);
    for (var i = 0; i < @try.Catches.Count; ++i) {
      var @catch = @try.Catches[i];
      this.PushScope();
      var header = "catch";
      if (@catch.Name is { } name) {
        var type = @catch.Type is null ? "Exception" : this.TypeName(@catch.Type);
        if (@catch.Type is null)
          this.Using("System");
        header += " (" + type + " " + this.Declare(VbProjectModel.Identifier(name), type).Name + ")";
      }
      if (@catch.When is { } when)
        header += " when (" + this.Condition(when) + ")";
      _w.Line(header);
      next = i + 1 < @try.Catches.Count ? StartOf(_tree, @try.Catches[i + 1].Block, end) : StartOf(_tree, @try.Finally ?? [], end);
      this.Block(@catch.Block, next);
      this.PopScope();
    }
    _breakables.Remove(breakable);
    if (@try.Finally is { } @finally) {
      _w.Line("finally");
      this.Block(@finally, end);
    }
    if (breakable.BreakLabel is { } exit)
      _w.Line(exit + ":;");
  }

  private void Using(VbUsing @using) {
    this.PushScope();
    if (@using.Declarators is { } declarators) {
      foreach (var declarator in declarators)
        foreach (var name in declarator.Names) {
          var value = declarator.Value is null ? "null" : this.Expr(declarator.Value).Text;
          var type = declarator.AsNew || declarator.Type is null ? "var" : this.TypeName(declarator.Type);
          this.Declare(name.Identifier, type == "var" && declarator.Value is VbNew created ? this.TypeName(created.Type) : type);
          _w.Line("using (" + type + " " + CSharpWriter.Name(name.Identifier) + " = " + value + ")");
        }
    } else
      _w.Line("using (" + this.Expr(@using.Resource!).Text + ")");
    this.Block(@using.Block, this.EndOf(@using));
    this.PopScope();
  }

  private void With(VbWith with) {
    var target = this.Expr(with.Expression);
    // A name or Me can stand for itself; anything else is evaluated once, as VB does.
    var simple = with.Expression is VbName or VbKeywordExpression or VbMemberAccess { Target: VbKeywordExpression or VbName or null };
    _withTypes.Add(this.TypeSymbolOf(with.Expression));
    if (simple) {
      _withTargets.Add(target.AsPrimary);
      try {
        _w.Line("{");
        ++_w.Indent;
        this.PushScope();
        this.Statements(with.Block);
        this.Flush(this.EndOf(with));
        this.PopScope();
        --_w.Indent;
        _w.Line("}");
      } finally {
        _withTargets.RemoveAt(_withTargets.Count - 1);
        _withTypes.RemoveAt(_withTypes.Count - 1);
      }
      return;
    }
    var name = this.Fresh("withObject");
    _w.Line("{");
    ++_w.Indent;
    _w.Line("var " + name + " = " + target.Text + ";");
    _withTargets.Add(name);
    try {
      this.PushScope();
      this.Statements(with.Block);
      this.Flush(this.EndOf(with));
      this.PopScope();
    } finally {
      _withTargets.RemoveAt(_withTargets.Count - 1);
      _withTypes.RemoveAt(_withTypes.Count - 1);
    }
    --_w.Indent;
    _w.Line("}");
  }

  private void RaiseEvent(VbRaiseEvent raise) {
    var name = VbProjectModel.Identifier(raise.Name);
    var member = _type?.Find(name);
    var args = this.Arguments(raise.Arguments, null);
    if (member?.Event is { Accessors: not null }) {
      _w.Line("Raise" + member.Name + "(" + args + ");");
      return;
    }
    _w.Line(CSharpWriter.Name(member?.Name ?? name) + "?.Invoke(" + args + ");");
  }

  private void ReDim(VbReDim reDim) {
    foreach (var clause in reDim.Clauses) {
      var target = this.Expr(clause.Target).Text;
      var lengths = clause.Arguments.Select(this.Length).ToList();
      var element = this.ElementType(clause.Target);
      if (reDim.Preserve) {
        if (lengths.Count != 1) {
          // What the Visual Basic compiler emits: the runtime copies the elements and allows only the last dimension to change.
          if (element is null)
            throw NotConverted("ReDim Preserve", "The element type of the array is not known.");
          this.Using("Microsoft.VisualBasic.CompilerServices");
          _w.Line(target + " = (" + element + "[" + new string(',', lengths.Count - 1) + "])Utils.CopyArray(" + target + ", new " + element + "[" + string.Join(", ", lengths) + "]);");
          continue;
        }
        this.Using("System");
        _w.Line("Array.Resize(ref " + target + ", " + lengths[0] + ");");
        continue;
      }
      if (element is null) {
        if (lengths.Count != 1)
          throw NotConverted("ReDim", "The element type of the array is not known.");
        // Array.Resize creates a new array of the variable's own element type.
        this.Using("System");
        _w.Line(target + " = null;");
        _w.Line("Array.Resize(ref " + target + ", " + lengths[0] + ");");
        continue;
      }
      _w.Line(target + " = new " + element + "[" + string.Join(", ", lengths) + "];");
    }
  }

  // ---- Select Case --------------------------------------------------------------------------------------

  private void Select(VbSelect select) {
    var selectorType = this.InferType(select.Expression);
    var exitsLoop = VbWalker.DescendantsOf(select.Cases.SelectMany(c => c.Block)).Any(n => n is VbExit { What: "For" or "Do" or "While" });
    var useSwitch = !exitsLoop && !(MayBeText(selectorType) && _file.Options.CompareText && select.Cases.Any(c => c.Clauses.Any(k => MayBeText(this.InferType(k.Value)))))
      && select.Cases.All(c => c.Clauses.All(k => this.IsConstant(k.Value) && (k.Upper is null || this.IsConstant(k.Upper))
        && (k.Kind == VbCaseClauseKind.Value || selectorType != "string")));
    if (useSwitch)
      this.Switch(select);
    else
      this.IfChain(select, selectorType);
  }

  private bool IsConstant(VbExpression expression) => expression switch {
    VbLiteral { Token.Kind: not VbTokenKind.DateLiteral } => true,
    VbUnary { Operator: "-" or "+", Operand: var operand } => this.IsConstant(operand),
    VbParenthesized { Inner: var inner } => this.IsConstant(inner),
    VbMemberAccess { Target: VbName or VbMemberAccess } => true,
    VbName name => _type?.Find(name.Identifier) is { IsConst: true } || this.FindLocal(name.Identifier) is null && _project.ModuleMember(name.Identifier, _file, _ns) is { IsConst: true },
    VbBinary { Operator: "+" or "-" or "*" or "Or" or "&" } binary => this.IsConstant(binary.Left) && this.IsConstant(binary.Right),
    _ => false,
  };

  private void Switch(VbSelect select) {
    var end = this.EndOf(select);
    _w.Line("switch (" + this.Expr(select.Expression).Text + ")");
    _w.Line("{");
    ++_w.Indent;
    var breakable = new Breakable { Kind = "Select", BreakTarget = true };
    _breakables.Add(breakable);
    for (var i = 0; i < select.Cases.Count; ++i) {
      var @case = select.Cases[i];
      this.Flush(StartOf(_tree, @case.Block, end) - 1);
      if (@case.IsElse)
        _w.Line("default:");
      else
        foreach (var clause in @case.Clauses)
          _w.Line("case " + this.Pattern(clause) + ":");
      _lastLine = @case.Line;
      var braces = @case.Block.Any(s => s is VbLocalDeclaration);
      if (braces)
        _w.Line("{");
      ++_w.Indent;
      this.PushScope();
      this.Statements(@case.Block);
      this.Flush(i + 1 < select.Cases.Count ? StartOf(_tree, select.Cases[i + 1].Block, end) : end);
      if (!EndsWithJump(@case.Block) && !(@case.Block.Count > 0 && @case.Block[^1] is VbExit or VbContinue or VbGoTo))
        _w.Line("break;");
      this.PopScope();
      --_w.Indent;
      if (braces)
        _w.Line("}");
    }
    _breakables.Remove(breakable);
    --_w.Indent;
    _w.Line("}");
    if (breakable.BreakLabel is { } label)
      _w.Line(label + ":;");
  }

  private string Pattern(VbCaseClause clause) {
    var label = clause.Value;
    while (label is VbParenthesized parenthesized)
      label = parenthesized.Inner;
    var value = this.Expr(label);
    // A label that starts with a call would read as a pattern; the repair pass takes the plus away with the placeholder.
    if (value.Text.StartsWith("__Vb.", StringComparison.Ordinal))
      value = new("+" + value.Text, CsExpr.Unary);
    return clause.Kind switch {
      VbCaseClauseKind.Value => value.Text,
      VbCaseClauseKind.Range => ">= " + value.At(CsExpr.Relational) + " and <= " + this.Expr(clause.Upper!).At(CsExpr.Relational),
      _ => clause.Operator switch {
        "=" => value.Text,
        "<>" => "not " + value.At(CsExpr.Relational),
        _ => clause.Operator + " " + value.At(CsExpr.Relational),
      },
    };
  }

  private void IfChain(VbSelect select, string? selectorType) {
    var end = this.EndOf(select);
    var selector = this.Expr(select.Expression);
    var name = selector.Text;
    if (select.Expression is not (VbName or VbLiteral)) {
      name = this.Fresh("selector");
      _w.Line("var " + name + " = " + selector.Text + ";");
    }
    var text = MayBeText(selectorType) && _file.Options.CompareText;
    var breakable = new Breakable { Kind = "Select", BreakTarget = false };
    _breakables.Add(breakable);
    var first = true;
    for (var i = 0; i < select.Cases.Count; ++i) {
      var @case = select.Cases[i];
      var next = i + 1 < select.Cases.Count ? StartOf(_tree, select.Cases[i + 1].Block, end) : end;
      if (@case.IsElse) {
        if (first) {
          _w.Line("{");
          ++_w.Indent;
          this.PushScope();
          this.Statements(@case.Block);
          this.Flush(next);
          this.PopScope();
          --_w.Indent;
          _w.Line("}");
        } else {
          _w.Line("else");
          this.Block(@case.Block, next);
        }
        continue;
      }
      var conditions = @case.Clauses.Select(c => this.CaseCondition(name, c, text, selectorType)).ToList();
      var condition = conditions.Count == 1 ? conditions[0].Text : string.Join(" || ", conditions.Select(c => c.At(CsExpr.Or + 1)));
      _w.Line((first ? "if (" : "else if (") + condition + ")");
      this.Block(@case.Block, next);
      first = false;
    }
    _breakables.Remove(breakable);
    if (breakable.BreakLabel is { } label)
      _w.Line(label + ":;");
  }

  private CsExpr CaseCondition(string selector, VbCaseClause clause, bool compareText, string? selectorType) {
    var value = this.Expr(clause.Value);
    string Compare(string op, CsExpr right, VbExpression label) {
      if (compareText) {
        if (selectorType != "string" || this.InferType(label) != "string")
          return TextPlaceholder(op, selector, right.Text).Text;
        this.Using("System");
        return op == "=="
          ? "string.Equals(" + selector + ", " + right.Text + ", StringComparison.CurrentCultureIgnoreCase)"
          : "string.Compare(" + selector + ", " + right.Text + ", StringComparison.CurrentCultureIgnoreCase) " + op + " 0";
      }
      // A label converts to the selector's type, so beside a string it is a text.
      if (selectorType == "string" && this.InferType(label) is { } type) {
        if (type != "string" && JoinsAlike(type)) {
          if (right.Text.All(char.IsAsciiDigit))
            right = new("\"" + right.Text + "\"");
          else {
            this.Using("Microsoft.VisualBasic.CompilerServices");
            right = new("Conversions.ToString(" + right.Text + ")");
          }
          type = "string";
        }
        if (type == "string" && op is not ("==" or "!="))
          return "string.CompareOrdinal(" + selector + ", " + right.Text + ") " + op + " 0";
      }
      return selector + " " + op + " " + right.At(CsExpr.Relational);
    }
    return clause.Kind switch {
      VbCaseClauseKind.Value => new(Compare("==", value, clause.Value), CsExpr.Equality),
      VbCaseClauseKind.Range => new(Compare(">=", value, clause.Value) + " && " + Compare("<=", this.Expr(clause.Upper!), clause.Upper!), CsExpr.And),
      _ => new(Compare(clause.Operator switch { "=" => "==", "<>" => "!=", var op => op! }, value, clause.Value), CsExpr.Equality),
    };
  }

  // ---- On Error ------------------------------------------------------------------------------------------

  /// <summary>
  /// The shapes of unstructured error handling that convert with Visual Basic's meaning. Statements before the
  /// <c>On Error</c> run unprotected, as in Visual Basic. After <c>On Error Resume Next</c> every statement, also in
  /// the blocks of an <c>If</c>, ignores its own error: a condition that fails enters its block, a failed
  /// initializer or assignment leaves the old value, a failed <c>Return</c> returns the function's current value.
  /// <c>On Error GoTo handler</c> before an <c>Exit</c> becomes a <c>try</c>/<c>catch</c>; a handler may end with
  /// <c>Resume</c> to an exit label, whose statements then run after both. The catch sets <c>Err</c> as the Visual
  /// Basic runtime does (<c>ProjectData.SetProjectError</c>), so <c>Err.Number</c> is Visual Basic's number.
  /// </summary>
  private bool ErrorHandling(IReadOnlyList<VbStatement> statements) {
    var at = -1;
    for (var i = 0; i < statements.Count && at < 0; ++i)
      if (statements[i] is VbOnError)
        at = i;
    // Statements before the On Error only in the method's own body: elsewhere the handler would cover less than in Visual Basic.
    if (at < 0 || at > 0 && !ReferenceEquals(statements, _methodBody))
      return false;
    var onError = (VbOnError)statements[at];
    var prefix = statements.Take(at).ToList();
    if (prefix.Any(s => s is VbLabel) || VbWalker.DescendantsOf(prefix).Any(n => n is VbOnError or VbResume or VbGoTo))
      return false;
    var rest = statements.Skip(at + 1).ToList();
    var nested = VbWalker.DescendantsOf(rest).Any(n => n is VbOnError or VbResume or VbGoTo);
    var setsErr = VbWalker.DescendantsOf(statements).Any(n => n is VbName { Identifier: var id } && id.Equals("Err", StringComparison.OrdinalIgnoreCase));
    if (onError.ResumeNext) {
      if (nested || !ResumeNextFits(rest))
        return false;
      foreach (var statement in prefix)
        this.Statement(statement);
      this.Before(onError);
      this.Report(onError, "On Error Resume Next", MigrationOutcome.Adjusted,
        "Each statement after On Error Resume Next ignores its own exceptions in a try/catch; a condition that fails enters its block, as in Visual Basic.");
      if (setsErr)
        _w.Line("ProjectData.ClearProjectError();");
      this.After(onError);
      var outer = _resumeNext;
      _resumeNext = setsErr ? this.ErrCatch() : "catch";
      try {
        foreach (var statement in rest)
          this.Statement(statement);
      } finally {
        _resumeNext = outer;
      }
      return true;
    }
    if (onError.Label is not { Kind: VbTokenKind.Identifier } label)
      return false;
    bool Labels(VbStatement s, VbToken name) => s is VbLabel l && VbProjectModel.Identifier(l.Label).Equals(VbProjectModel.Identifier(name), StringComparison.OrdinalIgnoreCase);
    var handlerAt = rest.FindIndex(s => Labels(s, label));
    if (handlerAt < 1 || rest[handlerAt - 1] is not VbExit { What: "Sub" or "Function" or "Property" })
      return false;
    var handler = rest.Skip(handlerAt + 1).ToList();
    var body = rest.Take(handlerAt - 1).ToList();
    List<VbStatement>? exit = null;
    // The handler resumes at a label before the Exit: those statements run after the body and after the handler.
    if (handler.Count > 0 && handler[^1] is VbResume { Label: { Kind: VbTokenKind.Identifier } resumeAt, Next: false }) {
      var exitAt = body.FindIndex(s => Labels(s, resumeAt));
      if (exitAt < 0)
        return false;
      exit = body.Skip(exitAt + 1).ToList();
      body = body.Take(exitAt).ToList();
      handler = handler.Take(handler.Count - 1).ToList();
    }
    var flow = VbWalker.DescendantsOf(body).Concat(VbWalker.DescendantsOf(handler)).Concat(exit is null ? [] : VbWalker.DescendantsOf(exit));
    if (flow.Any(n => n is VbOnError or VbResume or VbGoTo or VbLabel) || body.Concat(handler).Concat(exit ?? []).Any(s => s is VbLabel))
      return false;
    if (handler.Any(s => s is VbExit { What: "Sub" or "Function" or "Property" }) && handler.Count > 0 && handler[^1] is not VbExit)
      return false;
    foreach (var statement in prefix)
      this.Statement(statement);
    this.Before(onError);
    this.Report(onError, "On Error GoTo " + VbProjectModel.Identifier(label), MigrationOutcome.Adjusted,
      exit is null ? "The error handler became a catch block around the method body."
        : "The error handler became a catch block around the method body; the statements it resumes at follow the try/catch.");
    // As the Visual Basic compiler does: the On Error statement and a Resume clear Err.
    if (setsErr) {
      this.Using("Microsoft.VisualBasic.CompilerServices");
      _w.Line("ProjectData.ClearProjectError();");
    }
    _w.Line("try");
    this.Block(body, StartOf(_tree, [rest[handlerAt]], this.EndOf(rest[handlerAt - 1])));
    var (header, set) = this.ErrCatchParts();
    _w.Line(header);
    _w.Line("{");
    ++_w.Indent;
    this.PushScope();
    _w.Line(set);
    this.Statements(handler);
    if (exit is not null && setsErr)
      _w.Line("ProjectData.ClearProjectError();");
    this.Flush(handler.Count > 0 ? this.EndOf(handler[^1]) + 1 : 0);
    this.PopScope();
    --_w.Indent;
    _w.Line("}");
    if (exit is not null)
      foreach (var statement in exit)
        this.Statement(statement);
    return true;
  }

  /// <summary>The method body being converted; statements may come before its <c>On Error</c>.</summary>
  private IReadOnlyList<VbStatement>? _methodBody;

  /// <summary>The catch clause of each statement after <c>On Error Resume Next</c>; null outside one.</summary>
  private string? _resumeNext;

  /// <summary>A <c>catch</c> on one line that sets <c>Err</c> as the Visual Basic runtime does.</summary>
  private string ErrCatch() {
    var (header, set) = this.ErrCatchParts();
    return header + " { " + set + " }";
  }

  /// <summary>The header of a <c>catch</c> and the line that sets <c>Err</c> from its exception (<c>ProjectData.SetProjectError</c>).</summary>
  private (string Header, string Set) ErrCatchParts() {
    this.Using("System");
    this.Using("Microsoft.VisualBasic.CompilerServices");
    var exception = this.Fresh("ex");
    return ("catch (Exception " + exception + ")", "ProjectData.SetProjectError(" + exception + ");");
  }

  /// <summary>Whether every statement converts under <c>On Error Resume Next</c>: simple statements, declarations, returns and <c>If</c> blocks of them.</summary>
  private static bool ResumeNextFits(IReadOnlyList<VbStatement> block) => block.All(s => s switch {
    VbAssignment or VbExpressionStatement or VbHandlerStatement or VbRaiseEvent or VbReturn => true,
    VbExit { What: "Sub" or "Function" or "Property" } => true,
    VbLocalDeclaration d => !d.Modifiers.Contains("Static"),
    VbIf i => ResumeNextFits(i.Then) && i.ElseIfs.All(e => ResumeNextFits(e.Block)) && (i.Else is null || ResumeNextFits(i.Else)),
    _ => false,
  });

  /// <summary>One statement after <c>On Error Resume Next</c>, which goes on with the next statement when it fails.</summary>
  private void ResumeNextStatement(VbStatement statement) {
    switch (statement) {
      case VbIf @if:
        this.ResumeNextIf(@if, 0);
        return;
      case VbExit:
      case VbReturn { Value: null }:
        this.StatementCore(statement);
        return;
      case VbReturn @return:
        // A failed Return goes on to End Function, which returns the function's current value.
        this.Protected(() => this.StatementCore(@return));
        if (_method?.ResultVariable is { } current)
          _w.Line("return " + current + ";");
        else if (_method?.ReturnType is { } returnType)
          _w.Line("return " + (IsReferenceTypeName(returnType) ? "null" : "default") + ";");
        else
          _w.Line("return;");
        return;
      case VbLocalDeclaration declaration when declaration.Declarators.Any(d => d.Value is not null || d.AsNew) && !declaration.Modifiers.Contains("Const"):
        this.ResumeNextDeclaration(declaration);
        return;
      case VbLocalDeclaration:
        this.StatementCore(statement);
        return;
      default:
        this.Protected(() => this.StatementCore(statement));
        return;
    }
  }

  /// <summary>Writes <paramref name="write"/> inside <c>try</c> with the catch of the current <c>On Error Resume Next</c>.</summary>
  private void Protected(Action write) {
    _w.Line("try");
    _w.Line("{");
    ++_w.Indent;
    var outer = _resumeNext;
    _resumeNext = null;
    try {
      write();
    } finally {
      _resumeNext = outer;
    }
    --_w.Indent;
    _w.Line("}");
    _w.Line(_resumeNext == "catch" ? "catch { }" : _resumeNext!);
  }

  /// <summary>A local declared first with its default, then given its value in a try: a failed initializer leaves the default.</summary>
  private void ResumeNextDeclaration(VbLocalDeclaration declaration) {
    foreach (var declarator in declaration.Declarators)
      foreach (var name in declarator.Names) {
        if (name.Arrays.Count > 0)
          throw NotConverted("On Error Resume Next", "An array declared with a value after On Error Resume Next is not converted.");
        var creation = declarator.AsNew ? declarator.Value as VbNew : null;
        var type = creation is not null ? this.TypeName(creation.Type)
          : this.DeclaredType(declarator, name) ?? (declarator.Value is null ? "object" : this.InferType(declarator.Value))
          ?? throw NotConverted("On Error Resume Next", "The type of a local declared after On Error Resume Next is not known.");
        var value = declarator.Value is null ? null : creation is not null ? this.Expr(creation).Text : this.Initializer(declarator.Value, type);
        var local = this.Declare(name.Identifier, type, type.EndsWith(']')).Name;
        _w.Line(type + " " + local + " = " + (IsReferenceTypeName(type) ? "null" : "default") + ";");
        if (value is not null)
          this.Protected(() => _w.Line(local + " = " + value + ";"));
      }
  }

  /// <summary>An <c>If</c> whose failing condition enters its block, as Visual Basic resumes at the block's first statement.</summary>
  private void ResumeNextIf(VbIf @if, int index) {
    var end = this.EndOf(@if);
    var (condition, block) = index == 0 ? (@if.Condition, @if.Then) : (@if.ElseIfs[index - 1].Condition, @if.ElseIfs[index - 1].Block);
    var test = this.Fresh("condition");
    _w.Line("var " + test + " = true;");
    this.Protected(() => _w.Line(test + " = " + this.Condition(condition) + ";"));
    _w.Line("if (" + test + ")");
    var next = index < @if.ElseIfs.Count ? StartOf(_tree, @if.ElseIfs[index].Block, end) : StartOf(_tree, @if.Else ?? [], end);
    this.Block(block, @if.SingleLine ? 0 : next);
    if (index < @if.ElseIfs.Count) {
      _w.Line("else");
      _w.Line("{");
      ++_w.Indent;
      this.ResumeNextIf(@if, index + 1);
      --_w.Indent;
      _w.Line("}");
    } else if (@if.Else is { } @else) {
      _w.Line("else");
      this.Block(@else, @if.SingleLine ? 0 : end);
    }
  }


  // ---- Handles in InitializeComponent ---------------------------------------------------------------------

  /// <summary>
  /// The <c>Handles</c> subscriptions of the designer's components, by the index of the statement they follow:
  /// the last statement that sets a property of the component, as the C# designer orders them. Index -1 is the end.
  /// </summary>
  private Dictionary<int, List<string>>? DesignerSubscriptions(IReadOnlyList<VbStatement> statements) {
    var type = _type!;
    var handlers = type.Handlers.Where(h => h.Item.Path.Count >= 2 && (h.Item.Container is "Me" or "MyBase" or "MyClass" || type.DesignerFields.Contains(h.Item.Container))).ToList();
    if (handlers.Count == 0)
      return null;
    var last = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i < statements.Count; ++i) {
      var target = statements[i] switch {
        VbAssignment a => a.Target,
        VbExpressionStatement e => e.Expression,
        _ => null,
      };
      if (target is null)
        continue;
      var owner = Owner(target);
      if (owner is null)
        continue;
      if (owner == "Me" && target is VbInvocation { Target: var callee } && ((callee as VbMemberAccess)?.Identifier ?? (callee as VbName)?.Identifier) is "ResumeLayout" or "PerformLayout" or "SuspendLayout")
        continue;
      last[owner] = i;
    }
    var result = new Dictionary<int, List<string>>();
    foreach (var (method, item) in handlers) {
      var container = item.Container is "Me" or "MyBase" or "MyClass" ? "Me" : item.Container;
      var index = last.TryGetValue(container, out var at) ? at : -1;
      var field = container == "Me" ? "this" : "this." + CSharpWriter.Name(type.Members.GetValueOrDefault(container)?.Name ?? container);
      var path = string.Join('.', item.Path.Skip(1).Select(t => CSharpWriter.Name(VbProjectModel.Identifier(t))));
      if (container == "Me")
        path = CSharpWriter.Name(this.EventName(type, item));
      if (!result.TryGetValue(index, out var lines))
        result[index] = lines = [];
      lines.Add(field + "." + path + " += " + this.HandlerExpression(type, method, "this.") + ";");
    }
    return result;

    string? Owner(VbExpression target) {
      var head = target;
      while (true) {
        switch (head) {
          case VbInvocation invocation:
            head = invocation.Target;
            continue;
          case VbMemberAccess { Target: VbKeywordExpression { Keyword: "Me" or "MyBase" or "MyClass" } } access:
            return type.Members.ContainsKey(access.Identifier) && type.DesignerFields.Contains(access.Identifier) ? access.Identifier : "Me";
          case VbMemberAccess { Target: VbCast cast }:
            head = cast.Operand;
            continue;
          case VbMemberAccess { Target: { } inner }:
            head = inner;
            continue;
          case VbCast cast:
            head = cast.Operand;
            continue;
          case VbName name:
            return type.DesignerFields.Contains(name.Identifier) ? name.Identifier : this.FindLocal(name.Identifier) is null ? "Me" : null;
          default:
            return null;
        }
      }
    }
  }

  private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);
}
