using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Converts the controls .NET removed with Core 3.1 (#468) onto their successors before the WinForms mapping
/// turns everything into NativeForms: <c>MainMenu</c>, <c>ContextMenu</c> and <c>MenuItem</c> become
/// <c>MenuStrip</c>, <c>ContextMenuStrip</c> and <c>ToolStripMenuItem</c>; <c>ToolBar</c> and its buttons a
/// <c>ToolStrip</c> with one item per button and one <c>Click</c> handler each; <c>StatusBar</c> and its panels a
/// <c>StatusStrip</c> with status labels; <c>DataGrid</c> with its table and column styles a <c>DataGridView</c>
/// with typed columns bound by name.
/// </summary>
/// <remarks>
/// It works on the syntax alone, so it runs with or without the reference pack: a type is known by its name
/// (<c>System.Windows.Forms.X</c>, or <c>X</c> in a file that uses the namespace and declares no <c>X</c> of its
/// own) from field, local and parameter declarations, casts, <c>as</c>, and the collections and event arguments it
/// comes from. <c>InitializeComponent</c> is read as a whole (which items a menu holds, which button style, which
/// table style applies), so it can restructure what no single statement shows. What it writes is modern WinForms,
/// which the mapping carries on, or fully qualified toolkit code where WinForms has nothing the toolkit offers
/// (<c>CheckedGroup</c>, column selectors). Statements the table drops or does not support were moved out by
/// <see cref="WinFormsFallbacks"/> before; every change here gets a report entry with file and line.
/// </remarks>
internal static partial class WinFormsLegacy {
  private const string Forms = "System.Windows.Forms.";
  private const string Toolkit = "global::Hawkynt.NativeForms.";
  private static readonly WinFormsMapping Mapping = WinFormsMapping.Default;

  /// <summary>What an expression is, as far as the conversion cares.</summary>
  internal enum Kind {
    None, Form, MainMenu, ContextMenu, MenuItem, ToolBar, ToolBarButton, StatusBar, StatusBarPanel,
    DataGrid, TableStyle, ColumnStyle, TextColumn, BoolColumn, ToolBarArgs, PanelArgs, PanelDrawArgs, HitTestInfo,
  }

  private static readonly Dictionary<string, Kind> Kinds = new(StringComparer.Ordinal) {
    ["MainMenu"] = Kind.MainMenu, ["ContextMenu"] = Kind.ContextMenu, ["MenuItem"] = Kind.MenuItem,
    ["ToolBar"] = Kind.ToolBar, ["ToolBarButton"] = Kind.ToolBarButton,
    ["StatusBar"] = Kind.StatusBar, ["StatusBarPanel"] = Kind.StatusBarPanel,
    ["DataGrid"] = Kind.DataGrid, ["DataGridTableStyle"] = Kind.TableStyle, ["DataGridColumnStyle"] = Kind.ColumnStyle,
    ["DataGridTextBoxColumn"] = Kind.TextColumn, ["DataGridBoolColumn"] = Kind.BoolColumn,
    ["ToolBarButtonClickEventArgs"] = Kind.ToolBarArgs, ["StatusBarPanelClickEventArgs"] = Kind.PanelArgs,
    ["StatusBarDrawItemEventArgs"] = Kind.PanelDrawArgs,
    ["DataGrid.HitTestInfo"] = Kind.HitTestInfo,
  };

  /// <summary>
  /// Whether <paramref name="type"/> (a full name) is a control .NET removed that this conversion rewrites,
  /// so a mapping row of it may say what the conversion does (<see cref="WinFormsTranslation.Structure"/>).
  /// </summary>
  internal static bool Restructures(string type)
    => type.StartsWith(Forms, StringComparison.Ordinal)
      && Kinds.TryGetValue(type[Forms.Length..], out var kind) && kind is not (Kind.ToolBarArgs or Kind.PanelArgs or Kind.PanelDrawArgs or Kind.HitTestInfo);

  /// <summary>The modern WinForms type each removed type becomes where it is written as a type.</summary>
  private static readonly Dictionary<string, string> Successors = new(StringComparer.Ordinal) {
    ["MainMenu"] = "MenuStrip", ["ContextMenu"] = "ContextMenuStrip", ["MenuItem"] = "ToolStripMenuItem",
    ["ToolBar"] = "ToolStrip", ["ToolBarButton"] = "ToolStripButton",
    ["StatusBar"] = "StatusStrip", ["StatusBarPanel"] = "ToolStripStatusLabel",
    ["DataGrid"] = "DataGridView", ["DataGridColumnStyle"] = "DataGridViewColumn",
    // A DataGrid cell is the compatibility package's (#762).
    ["DataGridCell"] = "Hawkynt.NativeForms.WinForms.DataGridCell",
    ["DataGrid.HitTestInfo"] = "Hawkynt.NativeForms.DataGridView.HitTestInfo", ["DataGrid.HitTestType"] = "Hawkynt.NativeForms.DataGridViewHitTestType",
    ["DataGridTextBoxColumn"] = "DataGridViewTextBoxColumn", ["DataGridBoolColumn"] = "DataGridViewCheckBoxColumn",
    ["ToolBarButtonClickEventArgs"] = "ToolStripItemClickedEventArgs", ["ToolBarButtonClickEventHandler"] = "ToolStripItemClickedEventHandler",
    ["StatusBarPanelClickEventArgs"] = "ToolStripItemClickedEventArgs", ["StatusBarPanelClickEventHandler"] = "ToolStripItemClickedEventHandler",
    ["Shortcut"] = "Keys",
    ["NavigateEventArgs"] = "System.EventArgs", ["NavigateEventHandler"] = "System.EventHandler",
    // MenuStrip, ContextMenuStrip and ToolStripMenuItem share no base: a variable typed Menu holds any of them.
    ["Menu"] = "System.Object",
    ["Menu.MenuItemCollection"] = "ToolStripItemCollection",
    ["ToolBar.ToolBarButtonCollection"] = "ToolStripItemCollection",
    ["StatusBar.StatusBarPanelCollection"] = "ToolStripItemCollection",
  };

  private static readonly Regex Legacy = new(
    @"\b(?:MainMenu|ContextMenu|MenuItem|ToolBar|ToolBarButton|StatusBar|StatusBarPanel|DataGrid|DataGridTableStyle|DataGridTextBoxColumn|DataGridBoolColumn|Shortcut)\b",
    RegexOptions.CultureInvariant);

  /// <summary>The WinForms type the table lists a kind's members on.</summary>
  private static string Source(Kind kind) => kind switch {
    Kind.TableStyle => "DataGridTableStyle",
    Kind.ColumnStyle => "DataGridColumnStyle",
    Kind.TextColumn => "DataGridTextBoxColumn",
    Kind.BoolColumn => "DataGridBoolColumn",
    _ => kind.ToString(),
  };

  /// <summary>
  /// Converts every file that uses a removed control, in place; returns the files that keep a member the
  /// compatibility package serves (<see cref="WinFormsMemberKind.Compat"/>), which need its namespace.
  /// </summary>
  internal static IReadOnlySet<string> Apply(Dictionary<string, string> files, MigrationReport report, Kept kept, CancellationToken token) => Apply(files, report, kept, token, out _);

  private static HashSet<string> Apply(Dictionary<string, string> files, MigrationReport report, Kept kept, CancellationToken token, out Project? read) {
    read = null;
    var compat = new HashSet<string>(kept.Files, ProjectImporter.Paths);
    if (!files.Values.Any(Legacy.IsMatch))
      return compat;

    var trees = files.Where(f => f.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
      .Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key, cancellationToken: token)).ToList();
    // What the files leave unsaid is written out first; the classes are then read from that, with what they report.
    var classes = new Project(trees, new(), kept);
    trees = trees.ConvertAll(t => new Speller(classes, t, report).Visit(t.GetRoot(token)) is { } root && root != t.GetRoot(token)
      ? CSharpSyntaxTree.ParseText(root.ToFullString(), path: t.FilePath, cancellationToken: token) : t);
    var project = read = new Project(trees, report, kept);
    foreach (var tree in trees) {
      token.ThrowIfCancellationRequested();
      var before = files[tree.FilePath];
      if (!Legacy.IsMatch(before) && !project.Holds(tree) && !project.Derives(tree))
        continue;

      var rewriter = new Rewriter(project, tree);
      var text = rewriter.Visit(tree.GetRoot(token))!.ToFullString();
      if (text != before)
        files[tree.FilePath] = text.ReplaceLineEndings(before.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
      if (rewriter.UsesCompat)
        compat.Add(tree.FilePath);
    }
    return compat;
  }

  #region The project model

  /// <summary>Every class of the project, its parts and what <c>InitializeComponent</c> says about its removed controls.</summary>
  private sealed partial class Project {
    private readonly Kept _kept;
    public readonly Dictionary<string, ClassModel> Classes = new(StringComparer.Ordinal);
    public readonly HashSet<string> Declared = new(StringComparer.Ordinal);

    /// <summary>The delegates the project declares, by name and number of type parameters.</summary>
    public readonly Dictionary<(string Name, int Arity), (DelegateDeclarationSyntax Syntax, bool UsesForms)> Delegates = [];

    public readonly MigrationReport Report;

    public Project(IReadOnlyList<SyntaxTree> trees, MigrationReport report, Kept kept) {
      this.Report = report;
      _kept = kept;
      this.KeepsPanels = kept.Panels;
      // A kept type is no longer a removed one.
      if (kept.Grids)
        this.Declared.UnionWith(KeptTypes);
      foreach (var tree in trees)
        foreach (var type in tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
          this.Declared.Add(type.Identifier.ValueText);
      foreach (var tree in trees)
        foreach (var delegateType in tree.GetRoot().DescendantNodes().OfType<DelegateDeclarationSyntax>()) {
          this.Declared.Add(delegateType.Identifier.ValueText);
          this.Delegates[(delegateType.Identifier.ValueText, delegateType.TypeParameterList?.Parameters.Count ?? 0)] = (delegateType, UsesForms(tree.GetCompilationUnitRoot()));
        }

      foreach (var tree in trees) {
        var root = tree.GetCompilationUnitRoot();
        var usesForms = UsesForms(root);
        foreach (var type in root.DescendantNodes().OfType<ClassDeclarationSyntax>()) {
          var key = Key(type);
          if (!this.Classes.TryGetValue(key, out var model))
            this.Classes[key] = model = new(key);
          model.Parts.Add((tree, type));
          if (type.BaseList?.Types.Any(b => Simple(b.Type.ToString()) is "Form") == true)
            model.IsForm = true;
          if (type.BaseList?.Types is [var first, ..] && (model.BaseType is null || this.TypeKind(first.Type, usesForms) != Kind.None))
            (model.BaseType, model.BaseUsesForms) = (first.Type, usesForms);
          foreach (var member in type.Members) {
            switch (member) {
              case FieldDeclarationSyntax field:
                foreach (var variable in field.Declaration.Variables) {
                  model.Members.Add(variable.Identifier.ValueText);
                  model.AllFields.Add(variable.Identifier.ValueText);
                  model.DeclaredTypes[variable.Identifier.ValueText] = (field.Declaration.Type, usesForms);
                  if (this.TypeKind(field.Declaration.Type, usesForms) is not Kind.None and var kind)
                    model.Fields[variable.Identifier.ValueText] = kind;
                }
                break;
              case MethodDeclarationSyntax method:
                model.Members.Add(method.Identifier.ValueText);
                model.Methods.Add((tree, method));
                if (method.Identifier.ValueText == "InitializeComponent" && method.Body is not null) {
                  model.Initialize = method;
                  model.IsForm |= tree.FilePath.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase);
                }
                break;
              case PropertyDeclarationSyntax property:
                model.Members.Add(property.Identifier.ValueText);
                break;
              case EventFieldDeclarationSyntax events:
                foreach (var variable in events.Declaration.Variables)
                  model.Members.Add(variable.Identifier.ValueText);
                break;
            }
          }
        }
      }

      // A grid of a class deriving from DataGrid is set up as a DataGrid is.
      foreach (var model in this.Classes.Values)
        foreach (var (field, (type, usesForms)) in model.DeclaredTypes)
          if (!model.Fields.ContainsKey(field) && this.KindOrStrip(type, usesForms) == Kind.DataGrid)
            model.Fields[field] = Kind.DataGrid;

      foreach (var model in this.Classes.Values.Where(m => m.Initialize is not null && m.Fields.Count > 0))
        model.Analyze(this);
      if (!kept.Grids)
        this.FindKept(trees);
    }

    /// <summary>Whether a file is part of a class that holds removed controls, though it may not name their types.</summary>
    public bool Holds(SyntaxTree tree) => this.Classes.Values.Any(c => c.Fields.Count > 0 && c.Parts.Any(p => p.Tree == tree));

    /// <summary>The removed control a type names, or <see cref="Kind.None"/>.</summary>
    public Kind TypeKind(TypeSyntax? type, bool usesForms)
      => this.LegacyName(type, usesForms) is { } name && Kinds.TryGetValue(name, out var kind) ? kind : Kind.None;

    /// <summary>The simple name of a removed type a type names (<c>MainMenu</c>, <c>Shortcut</c>), or <see langword="null"/>.</summary>
    public string? LegacyName(SyntaxNode? type, bool usesForms) {
      switch (type) {
        case QualifiedNameSyntax or AliasQualifiedNameSyntax or MemberAccessExpressionSyntax:
          var written = type.ToString().Replace("global::", "", StringComparison.Ordinal);
          // A nested collection (Menu.MenuItemCollection), qualified or under the namespace's using.
          if (Successors.ContainsKey(written) && written.Contains('.', StringComparison.Ordinal) && usesForms && !this.Declared.Contains(written[..written.IndexOf('.')]))
            return written;
          return written.StartsWith(Forms, StringComparison.Ordinal) && written[Forms.Length..] is var rest
            && (!rest.Contains('.', StringComparison.Ordinal) || type is not MemberAccessExpressionSyntax) && (Successors.ContainsKey(rest) || Kinds.ContainsKey(rest)) ? rest : null;
        case IdentifierNameSyntax identifier:
          var name = identifier.Identifier.ValueText;
          return usesForms && (Successors.ContainsKey(name) || Kinds.ContainsKey(name)) && !this.Declared.Contains(name) ? name : null;
        default:
          return null;
      }
    }
  }

  /// <summary>One class (all its partial parts) that holds removed controls.</summary>
  private sealed partial class ClassModel(string name) {
    public string Name { get; } = name;
    public readonly List<(SyntaxTree Tree, ClassDeclarationSyntax Type)> Parts = [];
    public readonly Dictionary<string, Kind> Fields = new(StringComparer.Ordinal);
    public readonly HashSet<string> AllFields = new(StringComparer.Ordinal);
    public readonly HashSet<string> Members = new(StringComparer.Ordinal);
    public readonly List<(SyntaxTree Tree, MethodDeclarationSyntax Method)> Methods = [];
    public MethodDeclarationSyntax? Initialize;
    public bool IsForm;

    /// <summary>The type each field is declared with, and whether its file uses the WinForms namespace.</summary>
    public readonly Dictionary<string, (TypeSyntax Type, bool UsesForms)> DeclaredTypes = new(StringComparer.Ordinal);

    /// <summary>The first type the class derives from or implements, and whether its file uses the WinForms namespace.</summary>
    public TypeSyntax? BaseType;
    public bool BaseUsesForms;

    /// <summary>The last value <c>InitializeComponent</c> assigns: (field or "" for the form, member path) → value.</summary>
    public readonly Dictionary<(string Field, string Member), ExpressionSyntax> Values = [];

    /// <summary>The handlers <c>InitializeComponent</c> subscribes: (field, event) → method names.</summary>
    public readonly Dictionary<(string Field, string Event), List<string>> Handlers = [];

    /// <summary>The items each menu, tool bar, status bar, grid and table style holds, in order.</summary>
    public readonly Dictionary<string, List<string>> Children = new(StringComparer.Ordinal);

    /// <summary>The control each control is added to ("" for the form).</summary>
    public readonly Dictionary<string, string> Parents = new(StringComparer.Ordinal);

    /// <summary>The fields <c>InitializeComponent</c> creates.</summary>
    public readonly HashSet<string> Created = new(StringComparer.Ordinal);

    /// <summary>The modern WinForms type a field becomes when it is not its kind's successor (a separator, a split button).</summary>
    public readonly Dictionary<string, string> FieldTypes = new(StringComparer.Ordinal);

    /// <summary>Fields to add to the designer part: name → modern WinForms type, after the field it belongs to.</summary>
    public readonly List<(string Name, string Type, string After)> NewFields = [];

    /// <summary>Members to add to the code-behind part, as C#.</summary>
    public readonly List<string> Generated = [];

    /// <summary>Handlers replaced by members of their own: name → the members, as C#.</summary>
    public readonly Dictionary<string, string> Replacements = new(StringComparer.Ordinal);

    /// <summary>The part that is not the designer file, where generated members go (the designer part when there is none).</summary>
    public (SyntaxTree Tree, ClassDeclarationSyntax Type)? CodePart
      => this.Parts.Count == 0 ? null
        : this.Parts.FirstOrDefault(p => !p.Tree.FilePath.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase)) is { Tree: not null } code ? code : this.Parts[0];

    public Kind KindOfField(string field) => this.Fields.GetValueOrDefault(field);

    /// <summary>The children of an owner of one of the kinds.</summary>
    public IEnumerable<string> ChildrenOf(string owner) => this.Children.GetValueOrDefault(owner) ?? [];

    /// <summary>The owner whose children include an item, or <see langword="null"/>.</summary>
    public string? OwnerOf(string item) => this.Children.FirstOrDefault(c => c.Value.Contains(item)).Key;

    public ExpressionSyntax? Value(string field, string member) => this.Values.GetValueOrDefault((field, member));

    /// <summary>A member name the class does not have yet, from <paramref name="wanted"/>.</summary>
    public string Fresh(string wanted) {
      var name = wanted;
      for (var i = 2; !this.Members.Add(name); ++i)
        name = wanted + i.ToString(CultureInfo.InvariantCulture);
      return name;
    }

    /// <summary>Reads <c>InitializeComponent</c>: values, handlers, children and parents; then what each family makes of them.</summary>
    public void Analyze(Project project) {
      foreach (var statement in this.Initialize!.Body!.Statements.OfType<ExpressionStatementSyntax>()) {
        switch (statement.Expression) {
          case AssignmentExpressionSyntax { Left: var left, Right: var right } assignment when this.Chain(left) is var (field, member):
            if (assignment.IsKind(SyntaxKind.AddAssignmentExpression)) {
              if (Handler(right) is { } handler) {
                if (!this.Handlers.TryGetValue((field, member), out var list))
                  this.Handlers[(field, member)] = list = [];
                list.Add(handler);
              }
            } else if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)) {
              if (member.Length == 0 && right is ObjectCreationExpressionSyntax)
                this.Created.Add(field);
              else
                this.Values[(field, member)] = right;
            }
            break;
          case InvocationExpressionSyntax { Expression: var callee, ArgumentList.Arguments: var arguments } when this.Chain(callee) is var (field, member):
            var elements = arguments.SelectMany(a => Elements(a.Expression) ?? [a.Expression]).Select(this.FieldOf).OfType<string>().ToList();
            switch (member) {
              case "MenuItems.Add" or "MenuItems.AddRange" or "Buttons.Add" or "Buttons.AddRange" or "Panels.Add" or "Panels.AddRange"
                  or "TableStyles.Add" or "TableStyles.AddRange" or "GridColumnStyles.Add" or "GridColumnStyles.AddRange":
                if (!this.Children.TryGetValue(field, out var children))
                  this.Children[field] = children = [];
                children.AddRange(elements);
                break;
              case "Controls.Add" or "Controls.AddRange":
                foreach (var child in elements)
                  this.Parents[child] = field;
                break;
            }
            break;
        }
      }

      this.AnalyzeMenus();
      this.AnalyzeToolBars(project);
      this.AnalyzeStatusBars(project);
      this.AnalyzeGrids(project);
    }

    /// <summary>The field and member path of <c>this.f.A.B</c> ("" for the form itself), as <c>InitializeComponent</c> writes them.</summary>
    public (string Field, string Member)? Chain(ExpressionSyntax expression) {
      List<string> path = [];
      for (var current = expression; ;) {
        switch (current) {
          case MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name }:
            path.Add(name.Identifier.ValueText);
            path.Reverse();
            return this.AllFields.Contains(path[0]) ? (path[0], string.Join('.', path.Skip(1))) : ("", string.Join('.', path));
          case MemberAccessExpressionSyntax access:
            path.Add(access.Name.Identifier.ValueText);
            current = access.Expression;
            continue;
          case IdentifierNameSyntax identifier:
            path.Add(identifier.Identifier.ValueText);
            path.Reverse();
            return this.AllFields.Contains(path[0]) ? (path[0], string.Join('.', path.Skip(1))) : ("", string.Join('.', path));
          case ParenthesizedExpressionSyntax parenthesized:
            current = parenthesized.Expression;
            continue;
          default:
            return null;
        }
      }
    }

    /// <summary>The field an expression is (<c>this.f</c>, <c>f</c>), or <see langword="null"/>.</summary>
    public string? FieldOf(ExpressionSyntax expression) => expression switch {
      ParenthesizedExpressionSyntax p => this.FieldOf(p.Expression),
      CastExpressionSyntax c => this.FieldOf(c.Expression),
      MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: var name } when this.AllFields.Contains(name.Identifier.ValueText) => name.Identifier.ValueText,
      IdentifierNameSyntax identifier when this.AllFields.Contains(identifier.Identifier.ValueText) => identifier.Identifier.ValueText,
      _ => null,
    };

    /// <summary>The method a subscription names: <c>new XHandler(this.M)</c>, <c>this.M</c> or <c>M</c>.</summary>
    public static string? Handler(ExpressionSyntax value) => value switch {
      ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var only] } => Handler(only.Expression),
      MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax, Name: IdentifierNameSyntax name } => name.Identifier.ValueText,
      IdentifierNameSyntax name => name.Identifier.ValueText,
      _ => null,
    };

    /// <summary>The method declaration of a handler, and the file it is in.</summary>
    public (SyntaxTree Tree, MethodDeclarationSyntax Method)? Method(string name) {
      var found = this.Methods.Where(m => m.Method.Identifier.ValueText == name).ToList();
      return found.Count == 1 ? found[0] : null;
    }
  }

  /// <summary>Whether a file uses the WinForms namespace, so that simple names like <c>MenuItem</c> mean WinForms types.</summary>
  private static bool UsesForms(CompilationUnitSyntax root)
    => root.DescendantNodes().OfType<UsingDirectiveSyntax>().Any(u => u.Alias is null && u.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) == "System.Windows.Forms");

  private static string Key(ClassDeclarationSyntax type) {
    var names = type.AncestorsAndSelf().Select(a => a switch {
      BaseNamespaceDeclarationSyntax ns => ns.Name.ToString(),
      TypeDeclarationSyntax t => t.Identifier.ValueText,
      _ => null,
    }).OfType<string>().Reverse();
    return string.Join('.', names);
  }

  private static string Simple(string name) => name[(name.LastIndexOf('.') + 1)..];

  private static IEnumerable<ExpressionSyntax>? Elements(ExpressionSyntax array) => array switch {
    ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
    ImplicitArrayCreationExpressionSyntax a => a.Initializer.Expressions,
    CollectionExpressionSyntax c when c.Elements.All(e => e is ExpressionElementSyntax) => c.Elements.Cast<ExpressionElementSyntax>().Select(e => e.Expression),
    _ => null,
  };

  /// <summary>A string literal's value, or <see langword="null"/>.</summary>
  private static string? Text(ExpressionSyntax? expression) => expression is LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } literal ? literal.Token.ValueText : null;

  /// <summary>A boolean literal's value, or <see langword="null"/>.</summary>
  private static bool? Flag(ExpressionSyntax? expression) => expression?.Kind() switch {
    SyntaxKind.TrueLiteralExpression => true,
    SyntaxKind.FalseLiteralExpression => false,
    _ => null,
  };

  /// <summary>The member an enum value names (<c>Spring</c> of <c>StatusBarPanelAutoSize.Spring</c>), or <see langword="null"/>.</summary>
  private static string? Member(ExpressionSyntax? expression) => expression switch {
    MemberAccessExpressionSyntax access => access.Name.Identifier.ValueText,
    ParenthesizedExpressionSyntax p => Member(p.Expression),
    CastExpressionSyntax c => Member(c.Expression),
    _ => null,
  };

  #endregion

  #region Shortcut values

  /// <summary>
  /// The <c>Keys</c> chord a <c>Shortcut</c> member names: <c>Ctrl</c>, <c>Shift</c> and <c>Alt</c> in that order,
  /// then the key (<c>Ins</c>, <c>Del</c>, <c>Bksp</c>, the arrows, a digit, a letter or a function key), or
  /// <see langword="null"/> for a name that is no shortcut. <c>Shortcut</c>'s values are those chords, so a cast
  /// between the two keeps the number.
  /// </summary>
  internal static IReadOnlyList<string>? ShortcutKeys(string member) {
    if (member == "None")
      return ["None"];

    List<string> keys = [];
    var rest = member;
    foreach (var (prefix, modifier) in (ReadOnlySpan<(string, string)>)[("Ctrl", "Control"), ("Shift", "Shift"), ("Alt", "Alt")])
      if (rest.StartsWith(prefix, StringComparison.Ordinal) && rest.Length > prefix.Length) {
        keys.Add(modifier);
        rest = rest[prefix.Length..];
      }

    var key = rest switch {
      "Ins" => "Insert",
      "Del" => "Delete",
      "Bksp" => "Back",
      "UpArrow" => "Up",
      "DownArrow" => "Down",
      "LeftArrow" => "Left",
      "RightArrow" => "Right",
      [>= '0' and <= '9'] => "D" + rest,
      [>= 'A' and <= 'Z'] => rest,
      ['F', .. var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 24 => rest,
      _ => null,
    };
    if (key is null)
      return null;

    keys.Add(key);
    return keys;
  }

  #endregion
}
