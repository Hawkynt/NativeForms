using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Turns the names of WPF in the code of a view into those of the toolkit (#491). It knows names and no types: what it leaves, or
/// gets wrong, does not compile and is reported. <c>docs/designer.md</c> ("WPF code") has the table.
/// </summary>
/// <remarks>The names are those of dotnet/wpf (MIT).</remarks>
internal sealed partial class WpfCode : CSharpSyntaxRewriter {
  private const string _ok = "DialogResult.OK";
  private const string _result = "DialogResult";
  private const string _threading = "System.Windows.Threading";

  /// <summary>Types the toolkit has under another name, or under the same one in its own namespace.</summary>
  private static readonly Dictionary<string, string> _types = new(StringComparer.Ordinal) {
    ["MessageBox"] = "MessageBox", ["MessageBoxButton"] = "MessageBoxButtons", ["MessageBoxImage"] = "MessageBoxIcon", ["MessageBoxResult"] = _result,
    ["Clipboard"] = "Clipboard", ["Cursors"] = "Cursors",
    ["OpenFileDialog"] = "OpenFileDialog", ["SaveFileDialog"] = "SaveFileDialog", ["OpenFolderDialog"] = "FolderBrowserDialog",
    ["RoutedEventArgs"] = "EventArgs", ["TextChangedEventArgs"] = "EventArgs", ["SelectionChangedEventArgs"] = "EventArgs",
    ["RoutedEventHandler"] = "EventHandler", ["TextChangedEventHandler"] = "EventHandler", ["SelectionChangedEventHandler"] = "EventHandler",
  };

  private static readonly string[] _spaces = ["System.Windows", "System.Windows.Controls", "System.Windows.Controls.Primitives", "System.Windows.Input", "Microsoft.Win32"];

  private static readonly Dictionary<string, string> _parameters = new(StringComparer.Ordinal) {
    ["HighContrast"] = "HighContrast", ["WorkArea"] = "WorkingArea", ["ClientAreaAnimation"] = "ClientAreaAnimation",
    ["PrimaryScreenWidth"] = "PrimaryMonitorSize.Width", ["PrimaryScreenHeight"] = "PrimaryMonitorSize.Height",
    ["VirtualScreenLeft"] = "VirtualScreen.Left", ["VirtualScreenTop"] = "VirtualScreen.Top", ["VirtualScreenWidth"] = "VirtualScreen.Width", ["VirtualScreenHeight"] = "VirtualScreen.Height",
    ["MinimumHorizontalDragDistance"] = "DragSize.Width", ["MinimumVerticalDragDistance"] = "DragSize.Height", ["WheelScrollLines"] = "MouseWheelScrollLines",
  };

  private readonly HashSet<string> _own;
  private readonly bool _hasFolders;
  private string? _sender, _argument;

  private WpfCode(HashSet<string> own, bool hasFolders, WpfElements elements, WpfElements.FileTypes file) => (_own, _hasFolders, _elements, _file) = (own, hasFolders, elements, file);

  /// <summary>The priorities the converted calls no longer have.</summary>
  private SortedSet<string> Priorities { get; } = new(StringComparer.Ordinal);

  /// <summary>What the converted code does otherwise.</summary>
  private SortedSet<string> Notes { get; } = new(StringComparer.Ordinal);

  /// <summary>Converts a member of a view's class.</summary>
  /// <param name="member">The member, in the tree of its file.</param>
  /// <param name="own">The names the file declares, which mean what they say.</param>
  /// <param name="elements">The elements of the view.</param>
  /// <param name="file">The types in the file.</param>
  /// <param name="notes">What it does otherwise than before.</param>
  internal static MemberDeclarationSyntax Convert(MemberDeclarationSyntax member, HashSet<string> own, WpfElements elements, WpfElements.FileTypes file, out IReadOnlyCollection<string> notes) {
    var rewriter = new WpfCode(own, member.SyntaxTree.ToString().Contains("OpenFolderDialog", StringComparison.Ordinal), elements, file) { _isOfItem = member is MethodDeclarationSyntax { Identifier.ValueText: var method } && elements.IsOfItem(method) };
    if (member is MethodDeclarationSyntax { ParameterList.Parameters: [var sender, { Type: { } type } argument] } && NameOf(type) is { } name && _types.GetValueOrDefault(name) == "EventArgs")
      (rewriter._sender, rewriter._argument) = (sender.Identifier.ValueText, argument.Identifier.ValueText);
    var result = (MemberDeclarationSyntax)rewriter.Visit(member);
    if (rewriter.Priorities.Count > 0)
      rewriter.Notes.Add($"The calls to the dispatcher run in their order: DispatcherPriority.{string.Join(", ", rewriter.Priorities)} has no counterpart.");
    notes = rewriter.Notes;
    elements.View.ShowPlain(rewriter.Texts);
    return result;
  }

  /// <summary>The names a file declares: a field called <c>Mouse</c> is not WPF's class.</summary>
  internal static HashSet<string> NamesIn(SyntaxNode root) {
    var result = new HashSet<string>(StringComparer.Ordinal);
    foreach (var node in root.DescendantNodes())
      if (node switch {
        BaseTypeDeclarationSyntax type => type.Identifier,
        DelegateDeclarationSyntax type => type.Identifier,
        MethodDeclarationSyntax method => method.Identifier,
        PropertyDeclarationSyntax property => property.Identifier,
        VariableDeclaratorSyntax variable => variable.Identifier,
        ParameterSyntax parameter => parameter.Identifier,
        SingleVariableDesignationSyntax variable => variable.Identifier,
        ForEachStatementSyntax loop => loop.Identifier,
        LocalFunctionStatementSyntax function => function.Identifier,
        _ => default,
      } is { ValueText: { Length: > 0 } name })
        result.Add(name);
    return result;
  }

  /// <summary>Whether code needs <see cref="Threading"/>.</summary>
  internal static bool UsesThreading(string code) => ThreadingNames().IsMatch(code);

  [GeneratedRegex(@"\b(DispatcherTimer|DispatcherPriority)\b", RegexOptions.CultureInvariant)]
  private static partial Regex ThreadingNames();

  /// <summary>WPF's timer, on that of the toolkit.</summary>
  internal const string Threading = $$"""
    // WPF's timer, which is the toolkit's here.
    namespace {{_threading}} {
      public enum DispatcherPriority { Invalid = -1, Inactive, SystemIdle, ApplicationIdle, ContextIdle, Background, Input, Loaded, Render, DataBind, Normal, Send }

      /// <summary>Ticks on the thread of the user interface. The priority has no effect.</summary>
      public class DispatcherTimer {
        private readonly Hawkynt.NativeForms.Timer _timer = new() { Interval = 1 };
        private System.TimeSpan _interval;

        public DispatcherTimer() => _timer.Tick += (_, e) => this.Tick?.Invoke(this, e);
        public DispatcherTimer(DispatcherPriority priority) : this() { }

        public event System.EventHandler Tick;
        public object Tag { get; set; }
        public bool IsEnabled { get => _timer.Enabled; set => _timer.Enabled = value; }

        public System.TimeSpan Interval {
          get => _interval;
          set {
            if (value < System.TimeSpan.Zero || value.TotalMilliseconds > int.MaxValue)
              throw new System.ArgumentOutOfRangeException(nameof(value));
            _interval = value;
            _timer.Interval = System.Math.Max(1, (int)value.TotalMilliseconds);
          }
        }

        public void Start() => _timer.Enabled = true;
        public void Stop() => _timer.Enabled = false;
      }
    }
    """;

  // --- names ---

  public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node)
    => this.NameFor(node) is { } name ? SyntaxFactory.IdentifierName(name).WithTriviaFrom(node)
      : this.Read(node) is { } own ? own
      : this.IsVerdict(node) ? this.Verdict(node, node)
      : node;

  public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node)
    => this.NameFor(node) is { } name ? SyntaxFactory.IdentifierName(name).WithTriviaFrom(node) : node;

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
    if (this.NameFor(node) is { } type)
      return SyntaxFactory.IdentifierName(type).WithTriviaFrom(node);

    var name = node.Name.Identifier.ValueText;
    if (node.Expression is IdentifierNameSyntax { Identifier.ValueText: var argument } && argument == _argument && name is ("Source" or "OriginalSource"))
      return SyntaxFactory.IdentifierName(_sender!).WithTriviaFrom(node);
    if (this.IsWpf(node.Expression, "SystemParameters") && _parameters.TryGetValue(name, out var parameter))
      return Code("SystemInformation." + parameter, node);
    if (name is ("MainWindow" or "Windows") && this.IsApplication(node.Expression))
      return Code(name == "Windows" ? "Application.OpenForms" : "System.Linq.Enumerable.FirstOrDefault(Application.OpenForms)", node);
    if (this.Read(node) is { } read)
      return read;
    if (this.IsVerdict(node))
      return this.Verdict(node, node.Update((ExpressionSyntax)this.Visit(node.Expression), node.OperatorToken, node.Name));

    // The value of a verdict that may have none.
    if (name == "Value" && this.IsVerdict(node.Expression))
      return this.IsOk(node, node.Expression, true);

    return node.Update((ExpressionSyntax)this.Visit(node.Expression), node.OperatorToken, _hasFolders ? Folder(node.Name) : node.Name);
  }

  /// <summary>What a name becomes; <see langword="null"/> for one that stays.</summary>
  private string? NameFor(ExpressionSyntax node) {
    if (node.Parent is MemberAccessExpressionSyntax access && access.Name == node || node.Parent is QualifiedNameSyntax qualified && qualified.Right == node || node.Parent is NameColonSyntax or NameEqualsSyntax or AliasQualifiedNameSyntax
        || node.Parent is AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } assignment && assignment.Left == node)
      return node is IdentifierNameSyntax named && _hasFolders && node.Parent is AssignmentExpressionSyntax ? Folder(named).Identifier.ValueText is var folder && folder != named.Identifier.ValueText ? folder : null : null;
    return NameOf(node) is { } name && (node is not IdentifierNameSyntax || !_own.Contains(name)) ? _types.GetValueOrDefault(name) ?? this.ElementType(node, name) : null;
  }

  /// <summary>The last name of a type of WPF, written with its namespace or without.</summary>
  private static string? NameOf(SyntaxNode node) {
    if (node is IdentifierNameSyntax simple)
      return simple.Identifier.ValueText;
    if (node is not (QualifiedNameSyntax or MemberAccessExpressionSyntax))
      return null;

    var full = Text(node);
    var dot = full.LastIndexOf('.');
    return Array.IndexOf(_spaces, full[..dot]) >= 0 ? full[(dot + 1)..] : null;
  }

  private static string Text(SyntaxNode node) {
    var text = string.Concat(node.DescendantTokens().Select(static t => t.Text));
    return text.StartsWith("global::", StringComparison.Ordinal) ? text[8..] : text;
  }

  private bool IsWpf(ExpressionSyntax node, string type) => NameOf(node) == type && (node is not IdentifierNameSyntax || !_own.Contains(type));

  /// <summary><c>Application.Current</c>, or <c>App.Current</c>.</summary>
  private bool IsApplication(ExpressionSyntax node)
    => node is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Current", Expression: var type } && (this.IsWpf(type, "Application") || type is IdentifierNameSyntax { Identifier.ValueText: "App" });

  /// <summary>The name <c>FolderBrowserDialog</c> has for a member of WPF's <c>OpenFolderDialog</c>.</summary>
  private static SimpleNameSyntax Folder(SimpleNameSyntax name) => name.Identifier.ValueText switch {
    "FolderName" => SyntaxFactory.IdentifierName("SelectedPath").WithTriviaFrom(name),
    "FolderNames" => SyntaxFactory.IdentifierName("SelectedPaths").WithTriviaFrom(name),
    _ => name,
  };

  // --- calls ---

  public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
    if (this.IsVerdict(node))
      return this.Verdict(node, (ExpressionSyntax)base.VisitInvocationExpression(node)!);
    if (node.Expression is not MemberAccessExpressionSyntax { Expression: var target, Name: var member })
      return base.VisitInvocationExpression(node);

    if (this.Called(node, target, member.Identifier.ValueText) is { } called)
      return called;

    var arguments = node.ArgumentList.Arguments;
    switch (member.Identifier.ValueText) {
      case "GetValueOrDefault" when arguments.Count == 0 && this.IsVerdict(target):
        return this.IsOk(node, target, true);

      case "Shutdown" when arguments.Count == 0 && this.IsApplication(target):
        return Code("Application.Exit()", node);

      case "Focus" when arguments.Count == 1 && this.IsWpf(target, "Keyboard") && node.Parent is ExpressionStatementSyntax:
        return Code($"{this.Operand(arguments[0].Expression)}.Focus()", node);

      case "GetPosition" when arguments.Count == 1 && this.IsWpf(target, "Mouse"):
        return Code($"{this.Operand(arguments[0].Expression)}.PointToClient(Control.MousePosition)", node);

      case "IsKeyDown" when arguments.Count == 1 && this.IsWpf(target, "Keyboard") && arguments[0].Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: var key } && ModifierOf(key) is { } modifier:
        return Code($"((Control.ModifierKeys & Keys.{modifier}) != 0)", node);

      case "Show" when this.IsWpf(target, "MessageBox"):
        return this.Message(node);

      case "CheckAccess" when arguments.Count == 0 && this.Marshals(target, out var control):
        return Code($"!{control}.InvokeRequired", node);

      case "Invoke" or "BeginInvoke" or "InvokeAsync" when arguments.Count > 0 && this.Marshals(target, out var control):
        var work = arguments.Where(a => !this.IsPriority(a.Expression)).SelectMany(a => this.Work(a.Expression)).ToArray();
        return node.Update(SyntaxFactory.ParseExpression($"{control}.{member}").WithTriviaFrom(node.Expression), node.ArgumentList.WithArguments(SyntaxFactory.SeparatedList(work, arguments.GetSeparators().Take(work.Length - 1).Concat(Enumerable.Repeat(SyntaxFactory.Token(SyntaxKind.CommaToken), work.Length)).Take(Math.Max(0, work.Length - 1)))));
    }

    return base.VisitInvocationExpression(node);
  }

  private static string? ModifierOf(string key) => key switch {
    "LeftShift" or "RightShift" => "Shift",
    "LeftCtrl" or "RightCtrl" => "Control",
    "LeftAlt" or "RightAlt" => "Alt",
    _ => null,
  };

  /// <summary>Whether something is a dispatcher, and the control that marshals in its place.</summary>
  private bool Marshals(ExpressionSyntax node, [NotNullWhen(true)] out string? control) {
    control = node switch {
      IdentifierNameSyntax { Identifier.ValueText: "Dispatcher" } when !_own.Contains("Dispatcher") => "this",
      MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Dispatcher", Expression: var owner } => this.IsApplication(owner) ? "this" : this.Operand(owner),
      _ => null,
    };
    return control is not null;
  }

  private bool IsPriority(ExpressionSyntax node) {
    if (node is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var priority, Expression: var type } || Text(type) is not ("DispatcherPriority" or _threading + ".DispatcherPriority"))
      return false;
    if (priority is not ("Normal" or "Send"))
      this.Priorities.Add(priority);
    return true;
  }

  /// <summary>The work for a control, which takes actions and functions: a method in a delegate of the project's own is passed itself.</summary>
  private IEnumerable<ArgumentSyntax> Work(ExpressionSyntax node) => node switch {
    ObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: IdentifierNameSyntax or MemberAccessExpressionSyntax or AnonymousFunctionExpressionSyntax } method], Type: var type } when !IsAction(type)
      => [SyntaxFactory.Argument((ExpressionSyntax)this.Visit(method.Expression)).WithTriviaFrom(node)],
    CastExpressionSyntax { Expression: AnonymousFunctionExpressionSyntax body, Type: var type } when !IsAction(type) => [SyntaxFactory.Argument((ExpressionSyntax)this.Visit(body)).WithTriviaFrom(node)],
    ArrayCreationExpressionSyntax { Initializer: { } values, Type.ElementType: var element } when Text(element) is "object" or "Object" => values.Expressions.Select(v => SyntaxFactory.Argument((ExpressionSyntax)this.Visit(v))),
    _ => [SyntaxFactory.Argument((ExpressionSyntax)this.Visit(node))],
  };

  private static bool IsAction(TypeSyntax type) => Text(type).Split('<')[0].Split('.')[^1] is "Action" or "Func";

  /// <summary>A message box, whose default answer is the number of a button here.</summary>
  private ExpressionSyntax Message(InvocationExpressionSyntax node) {
    var arguments = node.ArgumentList.Arguments;
    for (var i = 4; i < arguments.Count; ++i)
      if (arguments[i].Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: var answer, Expression: var type } && this.IsWpf(type, "MessageBoxResult")
          && arguments[i - 2].Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: var buttons, Expression: var kind } && this.IsWpf(kind, "MessageBoxButton")) {
        var number = answer == "None" ? 0 : Array.IndexOf(ButtonsOf(buttons), answer);
        // WPF takes the first button where the answer has none.
        arguments = arguments.Replace(arguments[i], SyntaxFactory.Argument(SyntaxFactory.ParseExpression($"MessageBoxDefaultButton.Button{Math.Max(0, number) + 1}")).WithTriviaFrom(arguments[i]));
        var result = node.ArgumentList.WithArguments(SyntaxFactory.SeparatedList(arguments.Select((a, at) => at == i ? a : (ArgumentSyntax)this.Visit(node.ArgumentList.Arguments[at])), arguments.GetSeparators()));
        return node.Update((ExpressionSyntax)this.Visit(node.Expression), result);
      }

    return (ExpressionSyntax)base.VisitInvocationExpression(node)!;
  }

  private static string[] ButtonsOf(string buttons) => buttons switch {
    "OKCancel" => ["OK", "Cancel"],
    "YesNo" => ["Yes", "No"],
    "YesNoCancel" => ["Yes", "No", "Cancel"],
    "AbortRetryIgnore" => ["Abort", "Retry", "Ignore"],
    "RetryCancel" => ["Retry", "Cancel"],
    "CancelTryContinue" => ["Cancel", "TryAgain", "Continue"],
    _ => ["OK"],
  };

  // --- statements ---

  public override SyntaxNode? VisitExpressionStatement(ExpressionStatementSyntax node) {
    if (this.Statement(node) is { } statement)
      return statement;

    switch (node.Expression) {
      // A click does not go on to the parents here.
      case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Handled", Expression: IdentifierNameSyntax { Identifier.ValueText: var argument } }, Right: LiteralExpressionSyntax } when argument == _argument:
        return node.Parent is BlockSyntax && node.GetLeadingTrivia().Concat(node.GetTrailingTrivia()).All(static t => t.Kind() is SyntaxKind.WhitespaceTrivia or SyntaxKind.EndOfLineTrivia) ? null : SyntaxFactory.ParseStatement("{ }").WithTriviaFrom(node);

      case InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: var code }], Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Shutdown", Expression: var application } } when this.IsApplication(application):
        return SyntaxFactory.ParseStatement($"{{ System.Environment.ExitCode = {this.Visit(code)}; Application.Exit(); }}").WithTriviaFrom(node);

      default:
        return base.VisitExpressionStatement(node);
    }
  }

  // --- the verdict of a dialog: bool? in WPF, a DialogResult here ---

  /// <summary>Whether the value is a call of <c>ShowDialog</c> or a window's <c>DialogResult</c>.</summary>
  private bool IsVerdict(ExpressionSyntax node) => Bare(node) switch {
    InvocationExpressionSyntax { ArgumentList.Arguments.Count: <= 1, Expression: var method } => Last(method) == "ShowDialog" && !_own.Contains("ShowDialog"),
    IdentifierNameSyntax { Identifier.ValueText: _result } name => !_own.Contains(_result) && !IsPartOfName(name),
    MemberAccessExpressionSyntax { Name.Identifier.ValueText: _result } access => !IsPartOfName(access) && !Text(access).StartsWith("System.Windows.", StringComparison.Ordinal),
    _ => false,
  };

  private static string? Last(ExpressionSyntax node) => node switch {
    IdentifierNameSyntax name => name.Identifier.ValueText,
    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
    _ => null,
  };

  /// <summary>Whether it is the type, as in <c>DialogResult.OK</c> of Windows Forms, or the name of a member.</summary>
  private static bool IsPartOfName(ExpressionSyntax node) => node.Parent switch {
    MemberAccessExpressionSyntax access => access.Name == node || access.Name.Identifier.ValueText is not ("Value" or "HasValue" or "GetValueOrDefault"),
    AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } or NameColonSyntax or NameEqualsSyntax or QualifiedNameSyntax or VariableDeclarationSyntax or ParameterSyntax => true,
    _ => false,
  };

  private static ExpressionSyntax Bare(ExpressionSyntax node) => node is ParenthesizedExpressionSyntax inner ? Bare(inner.Expression) : node;

  /// <summary>The verdict itself, already converted.</summary>
  private ExpressionSyntax Raw(ExpressionSyntax node) => Bare(node) switch {
    InvocationExpressionSyntax call => (ExpressionSyntax)base.VisitInvocationExpression(call)!,
    MemberAccessExpressionSyntax access => access.Update((ExpressionSyntax)this.Visit(access.Expression), access.OperatorToken, access.Name),
    var other => other,
  };

  /// <summary>A verdict where a <c>bool?</c> is wanted; alone as a statement it stays a call.</summary>
  private ExpressionSyntax Verdict(ExpressionSyntax node, ExpressionSyntax converted) {
    if (node.Parent is ExpressionStatementSyntax or ArrowExpressionClauseSyntax { Parent: MethodDeclarationSyntax { ReturnType: PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.VoidKeyword } } } or LambdaExpressionSyntax)
      return converted;

    var value = converted.WithoutTrivia();
    return Code(node is InvocationExpressionSyntax ? node.Parent is EqualsValueClauseSyntax ? $"(bool?)({value} == {_ok})" : $"((bool?)({value} == {_ok}))" : $"({value} == {_result}.None ? (bool?)null : {value} == {_ok})", node);
  }

  private ExpressionSyntax IsOk(ExpressionSyntax whole, ExpressionSyntax verdict, bool isOk) {
    var code = $"{this.Raw(verdict).WithoutTrivia()} {(isOk ? "==" : "!=")} {_ok}";
    return Code(whole.Parent is ParenthesizedExpressionSyntax or IfStatementSyntax or WhileStatementSyntax or EqualsValueClauseSyntax or ArgumentSyntax or ReturnStatementSyntax
      or BinaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalAndExpression or (int)SyntaxKind.LogicalOrExpression } ? code : $"({code})", whole);
  }

  public override SyntaxNode? VisitBinaryExpression(BinaryExpressionSyntax node) {
    if (this.Compared(node) is { } compared)
      return compared;

    var (verdict, other) = this.IsVerdict(node.Left) ? (node.Left, node.Right) : this.IsVerdict(node.Right) ? (node.Right, node.Left) : default;
    if (verdict is null)
      return base.VisitBinaryExpression(node);

    var isEqual = node.IsKind(SyntaxKind.EqualsExpression);
    if (node.IsKind(SyntaxKind.CoalesceExpression) && other.IsKind(SyntaxKind.FalseLiteralExpression))
      return this.IsOk(node, verdict, true);
    if (!isEqual && !node.IsKind(SyntaxKind.NotEqualsExpression))
      return base.VisitBinaryExpression(node);
    // A dialog of Windows Forms in the same project.
    if (other is MemberAccessExpressionSyntax { Expression: var type } && Last(type) == _result)
      return node.Update(verdict == node.Left ? this.Raw(verdict).WithTriviaFrom(verdict) : SyntaxFactory.ParseExpression(_result + "." + Last(other)).WithTriviaFrom(other), node.OperatorToken,
        verdict == node.Right ? this.Raw(verdict).WithTriviaFrom(verdict) : SyntaxFactory.ParseExpression(_result + "." + Last(other)).WithTriviaFrom(other));

    var isProperty = Bare(verdict) is not InvocationExpressionSyntax;
    return other.Kind() switch {
      SyntaxKind.TrueLiteralExpression => this.IsOk(node, verdict, isEqual),
      // A property without a verdict yet is not false.
      SyntaxKind.FalseLiteralExpression when !isProperty => this.IsOk(node, verdict, !isEqual),
      SyntaxKind.NullLiteralExpression when isProperty => Code($"({this.Raw(verdict).WithoutTrivia()} {(isEqual ? "==" : "!=")} {_result}.None)", node),
      _ => base.VisitBinaryExpression(node),
    };
  }

  public override SyntaxNode? VisitCastExpression(CastExpressionSyntax node)
    => node.Type is not PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.BoolKeyword } ? base.VisitCastExpression(node)
      : this.IsCheck(node.Expression, out var box, out _) ? Code(box + "Checked", node)
      : this.IsVerdict(node.Expression) ? this.IsOk(node, node.Expression, true) : base.VisitCastExpression(node);

  public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node) {
    if (this.Written(node) is { } written)
      return written;
    if (!node.IsKind(SyntaxKind.SimpleAssignmentExpression) || Bare(node.Left) is InvocationExpressionSyntax || !this.IsVerdict(node.Left))
      return base.VisitAssignmentExpression(node);

    var value = node.Right.Kind() switch {
      SyntaxKind.TrueLiteralExpression => _ok,
      SyntaxKind.FalseLiteralExpression => _result + ".Cancel",
      SyntaxKind.NullLiteralExpression => _result + ".None",
      _ => $"({this.Visit(node.Right).WithoutTrivia()}) == true ? {_ok} : {_result}.Cancel",
    };
    return node.Update(this.Raw(node.Left).WithTriviaFrom(node.Left), node.OperatorToken, Code(value, node.Right));
  }

  /// <summary>An operand before a dot, converted.</summary>
  private string Operand(ExpressionSyntax node) {
    var code = this.Visit(node).WithoutTrivia().ToString();
    return node is ParenthesizedExpressionSyntax || Bare(node) is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ThisExpressionSyntax or ElementAccessExpressionSyntax ? code : $"({code})";
  }

  private static ExpressionSyntax Code(string code, SyntaxNode replaced) => SyntaxFactory.ParseExpression(code).WithTriviaFrom(replaced);
}
