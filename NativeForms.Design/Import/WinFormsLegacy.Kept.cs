using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

// Projects whose code uses what only the removed DataGrid or StatusBar.PanelClick had: they keep the types as the
// compatibility package's of the same names (#1135).
internal static partial class WinFormsLegacy {
  /// <summary>What a project keeps rather than having it become the successor's.</summary>
  /// <param name="Grids">The DataGrid with its table and column styles.</param>
  /// <param name="Panels">The arguments of StatusBar.PanelClick, with the button, the clicks and the position.</param>
  /// <param name="Files">The files that name a kept type and need the package's namespace.</param>
  internal sealed record Kept(bool Grids, bool Panels, IReadOnlySet<string> Files) {
    public static readonly Kept None = new(false, false, FrozenSet<string>.Empty);
  }

  /// <summary>The types a kept grid brings along, by their WinForms names; those nested in them come with them.</summary>
  internal static readonly FrozenSet<string> KeptTypes = FrozenSet.ToFrozenSet([
    "DataGrid", "DataGridTableStyle", "DataGridColumnStyle", "DataGridTextBoxColumn", "DataGridBoolColumn", "DataGridTextBox",
    "GridTableStylesCollection", "GridColumnStylesCollection", "DataGridCell", "DataGridLineStyle", "DataGridParentRowsLabelStyle",
    "NavigateEventArgs", "NavigateEventHandler"], StringComparer.Ordinal);

  /// <summary>The types only a kept grid has, so naming one keeps it.</summary>
  private static readonly FrozenSet<string> KeepingTypes = FrozenSet.ToFrozenSet(["DataGridTextBox", "GridTableStylesCollection", "GridColumnStylesCollection"], StringComparer.Ordinal);

  /// <summary>The events a grid raises when it navigates to related rows.</summary>
  private static readonly FrozenSet<string> Navigating = FrozenSet.ToFrozenSet(["Navigate", "BackButtonClick", "ShowParentDetailsButtonClick"], StringComparer.Ordinal);

  private static readonly Regex Keepable = new(@"\b(?:DataGrid\w*|StatusBarPanelClick\w*|PanelClick)\b", RegexOptions.CultureInvariant);

  /// <summary>
  /// Finds out, by converting a copy, whether the project's code uses a member that would be lost or stand for less, and
  /// then names the kept types by the package's namespace where the code writes the original one. The sources of
  /// referenced projects count too, so that both sides of a reference decide alike.
  /// </summary>
  internal static Kept Keep(Dictionary<string, string> files, IReadOnlyCollection<string> referenced, MigrationReport report, bool formsUsing, CancellationToken token,
      CSharpParseOptions? options = null) {
    if (!files.Values.Any(Keepable.IsMatch))
      return Kept.None;

    var copy = new Dictionary<string, string>(files, files.Comparer);
    foreach (var code in referenced)
      copy[$"{ReferencedFolder}{copy.Count}.cs"] = code;
    var trial = new MigrationReport();
    Apply(copy, trial, Kept.None, formsUsing, token, out var needs);
    if (needs is not { Reasons.Count: > 0 } && needs?.KeepsPanels != true)
      return Kept.None;

    var naming = new HashSet<string>(files.Comparer);
    if (needs.Reasons.Count > 0) {
      foreach (var file in files.Keys.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).ToList()) {
        if (!files[file].Contains("DataGrid", StringComparison.Ordinal) && !files[file].Contains("Navigate", StringComparison.Ordinal) && !files[file].Contains("Grid", StringComparison.Ordinal))
          continue;
        var root = CSharpSyntaxTree.ParseText(files[file], options, file, cancellationToken: token).GetCompilationUnitRoot(token);
        var renamer = new KeptNames(needs);
        var renamed = renamer.Visit(root);
        if (renamed != root)
          files[file] = renamed!.ToFullString();
        if (renamer.Simple)
          naming.Add(file);
        if (renamer.First is { } first)
          report.Add(new(file, first.GetLocation().GetLineSpan().StartLinePosition.Line + 1, "DataGrid", MigrationOutcome.Adjusted,
            $"The project keeps its DataGrid as that of {WinFormsMapping.CompatPackage}, a DataGridView with what the code uses of the original: {string.Join(", ", needs.Reasons.Take(5))}{(needs.Reasons.Count > 5 ? ", …" : "")}."));
      }
    }
    return new(needs.Reasons.Count > 0, needs.KeepsPanels, naming);
  }

  private sealed partial class Project {
    /// <summary>The members and types whose use keeps the project's grids, in the order they were found.</summary>
    public readonly List<string> Reasons = [];

    /// <summary>Whether code reads the button, the clicks or the position of a panel click.</summary>
    public bool KeepsPanels;

    /// <summary>Notes that a member or type is only the original grid's.</summary>
    public void KeepGrids(string reason) {
      if (!this.Reasons.Contains(reason))
        this.Reasons.Add(reason);
    }

    /// <summary>Classes that derive from a column style, and names of types only the original grid had.</summary>
    private void FindKept(IReadOnlyList<SyntaxTree> trees) {
      foreach (var model in this.Classes.Values)
        if (IsColumn(this.BaseKind(model)))
          this.KeepGrids($"the column style {Simple(model.Name)}");
        else if (this.BaseKind(model) == Kind.DataGrid)
          // What a class deriving from the grid calls on itself.
          foreach (var call in model.Parts.SelectMany(p => p.Type.DescendantNodes().OfType<InvocationExpressionSyntax>()))
            if (call.Expression switch {
                  IdentifierNameSyntax own => own.Identifier.ValueText,
                  MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax or BaseExpressionSyntax, Name.Identifier.ValueText: var inherited } => inherited,
                  _ => "",
                } is var name && GridOverrides.ContainsKey(name))
              this.KeepGrids(name);
      // A grid held in a property, returned by a method or owned by another class, which the rewrite does not follow.
      foreach (var model in this.Classes.Values)
        foreach (var (tree, type) in model.Parts)
          foreach (var access in type.DescendantNodes().OfType<MemberAccessExpressionSyntax>())
            if (GridLosses.ContainsKey(access.Name.Identifier.ValueText) && access.Expression is not (ThisExpressionSyntax or BaseExpressionSyntax) && model.FieldOf(access.Expression) is null
                && new Speller(this, tree, this.Report).TypeOfMember(access.Expression, model) is { } held && this.KindOrStrip(held.Type, held.UsesForms) == Kind.DataGrid)
              this.KeepGrids(access.Name.Identifier.ValueText);
      foreach (var tree in trees) {
        var usesForms = this.UsesForms(tree);
        foreach (var name in tree.GetRoot().DescendantNodes().OfType<IdentifierNameSyntax>())
          if (KeepingTypes.Contains(name.Identifier.ValueText) && !this.Declared.Contains(name.Identifier.ValueText)
              && (name.Parent is QualifiedNameSyntax { Left: var left } ? left.ToString().Replace("global::", "", StringComparison.Ordinal) + "." == Forms : usesForms))
            this.KeepGrids(name.Identifier.ValueText);
      }
      this.FindNavigation(trees);
    }

    /// <summary>
    /// Grids that navigate (#1136, #1153): one whose navigation InitializeComponent subscribes to or code calls, one that shows a
    /// data set without a table named, and any the user may navigate in while the project's code relates tables or reads
    /// a schema that may, since the grid then shows links to the related rows by itself.
    /// </summary>
    private void FindNavigation(IReadOnlyList<SyntaxTree> trees) {
      foreach (var model in this.Classes.Values)
        foreach (var (field, handled) in model.Handlers.Keys)
          if (Navigating.Contains(handled) && model.Fields.GetValueOrDefault(field) == Kind.DataGrid)
            this.KeepGrids(handled);

      var grids = this.Classes.Values.SelectMany(model => model.Fields.Where(field => field.Value == Kind.DataGrid).Select(field => (Model: model, Field: field.Key))).ToList();
      if (grids.Count == 0)
        return;

      foreach (var model in this.Classes.Values)
        foreach (var (tree, type) in model.Parts) {
          var speller = new Speller(this, tree, this.Report);
          foreach (var node in type.DescendantNodes())
            if (this.NavigatesSomewhere(node, model, speller) is { } member)
              this.KeepGrids(member);
            else if (this.ShowsTables(node, model, speller))
              this.KeepGrids("a DataSet without a DataMember");
        }

      if (!grids.TrueForAll(grid => StaysOnItsTable(grid.Model, grid.Field)) && trees.Any(tree => tree.GetRoot().DescendantNodes().Any(node => RelatesTables(node) || this.ReadsRelations(node, tree))))
        this.KeepGrids("related tables");
    }

    /// <summary>
    /// The navigation member a call names on something whose type the project's code does not tell, or that is a grid the
    /// rewrite does not follow (<c>grid?.Expand(-1)</c>, a pattern's or a loop's variable); <see langword="null"/> for any other node.
    /// </summary>
    private string? NavigatesSomewhere(SyntaxNode node, ClassModel model, Speller speller) {
      if (node is not InvocationExpressionSyntax { Expression: var callee, ArgumentList.Arguments: var arguments })
        return null;

      var (receiver, name) = callee switch {
        MemberAccessExpressionSyntax access => (access.Expression, access.Name.Identifier.ValueText),
        MemberBindingExpressionSyntax binding => (binding.Ancestors().OfType<ConditionalAccessExpressionSyntax>().First().Expression, binding.Name.Identifier.ValueText),
        _ => (null, ""),
      };
      // A TreeNode's Expand() and Collapse(bool) take other arguments.
      var fits = name switch {
        "NavigateTo" => arguments.Count == 2,
        "NavigateBack" => arguments.Count == 0,
        "Expand" or "Collapse" or "IsExpanded" => arguments is [{ Expression.RawKind: not ((int)SyntaxKind.TrueLiteralExpression or (int)SyntaxKind.FalseLiteralExpression) }],
        _ => false,
      };
      if (!fits || receiver is null or ThisExpressionSyntax or BaseExpressionSyntax || this.ClassNamed(ParseTypeName(receiver.ToString())) is not null)
        return null;
      return speller.TypeOf(receiver, model) is not { } type || this.KindOrStrip(type.Type, type.UsesForms) == Kind.DataGrid || type.Type.ToString() == "dynamic" ? name : null;
    }

    /// <summary>
    /// Whether code gives a grid a <c>DataSet</c>, or its view manager, without naming one of its tables: the grid then has one
    /// row whose links are the tables.
    /// </summary>
    private bool ShowsTables(SyntaxNode node, ClassModel model, Speller speller) {
      if (node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "SetDataBinding", Expression: var bound }, ArgumentList.Arguments: [var data, var member] })
        return IsEmpty(member.Expression) && IsGrid(bound) && !Stays(bound) && this.IsDataSet(data.Expression, model, speller);

      if (node is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: var left, Right: var source })
        return false;
      if (left is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataSource", Expression: var grid })
        return this.IsDataSet(source, model, speller) && IsGrid(grid) && !Stays(grid)
          && !model.Parts.SelectMany(part => part.Type.DescendantNodes()).Any(other => other is AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DataMember", Expression: var named }, Right: var table }
            && !IsEmpty(table) && Same(named, grid));

      // new DataGrid { DataSource = data }
      return left is IdentifierNameSyntax { Identifier.ValueText: "DataSource" } && node.Parent is InitializerExpressionSyntax { Parent: ObjectCreationExpressionSyntax made } settings
        && IsGrid(made) && this.IsDataSet(source, model, speller)
        && !settings.Expressions.OfType<AssignmentExpressionSyntax>().Any(other => other.Left.ToString() switch {
          "DataMember" => !IsEmpty(other.Right),
          "AllowNavigation" => other.Right.IsKind(SyntaxKind.FalseLiteralExpression),
          _ => false,
        });

      bool IsGrid(ExpressionSyntax expression) => model.FieldOf(expression) is { } field && model.Fields.TryGetValue(field, out var kind) ? kind == Kind.DataGrid
        : speller.TypeOf(expression, model) is { } type && this.KindOrStrip(type.Type, type.UsesForms) == Kind.DataGrid;
      bool Stays(ExpressionSyntax expression) => model.FieldOf(expression) is { } field && StaysOnItsTable(model, field);
      static bool IsEmpty(ExpressionSyntax value) => value is LiteralExpressionSyntax { Token.ValueText: "" or "null" } || value.ToString() is "string.Empty" or "String.Empty" or "System.String.Empty";
      static bool Same(ExpressionSyntax one, ExpressionSyntax other) => Bare(one) == Bare(other);
      static string Bare(ExpressionSyntax expression) => expression.ToString().Replace("this.", "", StringComparison.Ordinal);
    }

    /// <summary>Whether an expression is a <c>DataSet</c>, a data set class of the project, or the view manager of one.</summary>
    private bool IsDataSet(ExpressionSyntax expression, ClassModel model, Speller speller)
      => expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "DefaultViewManager" } || speller.TypeOf(expression, model) is { } type && this.IsDataSet(type.Type);

    private bool IsDataSet(TypeSyntax? type) {
      HashSet<string> seen = new(StringComparer.Ordinal);
      while (type is not null && seen.Add(type.ToString())) {
        if (this.ClassNamed(type) is not { } model)
          return Simple(type.ToString().TrimEnd('?')) is "DataSet" or "DataViewManager";
        type = model.BaseType;
      }

      return false;
    }

    /// <summary>Whether code makes a relation between two tables: <c>new DataRelation(…)</c> or <c>data.Relations.Add(…)</c>.</summary>
    private static bool RelatesTables(SyntaxNode node) => node is ObjectCreationExpressionSyntax { Type: var type } && Simple(type.ToString()) == "DataRelation"
      || node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" or "AddRange", Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Relations" } } };

    /// <summary>
    /// Whether code reads a schema into a data set at run time, which may relate its tables: <c>data.ReadXmlSchema(…)</c>,
    /// <c>data.ReadXml(…)</c> or <c>data.InferXmlSchema(…)</c>. What a data set class does with its own schema does not count.
    /// </summary>
    private bool ReadsRelations(SyntaxNode node, SyntaxTree tree) {
      if (node is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ReadXmlSchema" or "ReadXml" or "InferXmlSchema", Expression: var receiver and not (ThisExpressionSyntax or BaseExpressionSyntax) } })
        return false;

      var declaring = node.Ancestors().OfType<ClassDeclarationSyntax>().ToList();
      return !declaring.Exists(type => this.IsDataSet(type.BaseList?.Types.FirstOrDefault()?.Type))
        && declaring.Count > 0 && this.ClassNamed(ParseTypeName(declaring[0].Identifier.ValueText)) is { } model
        && this.IsDataSet(receiver, model, new Speller(this, tree, this.Report));
    }

    /// <summary>Whether a class sets <c>AllowNavigation = false</c> on a grid of its own.</summary>
    private static bool StaysOnItsTable(ClassModel model, string grid)
      => model.Parts.SelectMany(part => part.Type.DescendantNodes().OfType<AssignmentExpressionSyntax>()).Any(assignment => assignment.Right.IsKind(SyntaxKind.FalseLiteralExpression) && assignment.Left switch {
        MemberAccessExpressionSyntax { Name.Identifier.ValueText: "AllowNavigation", Expression: var owner } => model.FieldOf(owner) == grid,
        IdentifierNameSyntax { Identifier.ValueText: "AllowNavigation" } => assignment.Parent?.Parent?.Parent switch {
          AssignmentExpressionSyntax { Left: var created } => model.FieldOf(created) == grid,
          EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Identifier.ValueText: var declared } } => declared == grid,
          _ => false,
        },
        _ => false,
      });

    /// <summary>The modern type a removed one becomes: a kept panel click's arguments and handler type are the package's.</summary>
    public bool Successor(string legacy, out string successor) {
      if (_kept.Panels && legacy is "StatusBarPanelClickEventArgs" or "StatusBarPanelClickEventHandler") {
        successor = WinFormsMapping.CompatNamespace + "." + legacy;
        return true;
      }
      return Successors.TryGetValue(legacy, out successor!);
    }
  }

  /// <summary>Writes <c>System.Windows.Forms.DataGrid</c> as the package's type, and finds where a file names one without its namespace.</summary>
  private sealed class KeptNames(Project project) : CSharpSyntaxRewriter {
    /// <summary>Whether a kept type is named without its namespace.</summary>
    public bool Simple { get; private set; }

    /// <summary>The first kept type named.</summary>
    public SyntaxNode? First { get; private set; }

    public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node) => this.Renamed(node, node.Right.Identifier.ValueText, node.Left) ?? base.VisitQualifiedName(node);

    public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node)
      => this.Renamed(node, node.Name.Identifier.ValueText, node.Expression) ?? base.VisitMemberAccessExpression(node);

    private SyntaxNode? Renamed(SyntaxNode node, string name, SyntaxNode owner) {
      var written = owner.ToString();
      if (!KeptTypes.Contains(name) || written is not ("System.Windows.Forms" or "global::System.Windows.Forms"))
        return null;
      this.First ??= node;
      var full = (written.StartsWith("global::", StringComparison.Ordinal) ? "global::" : "") + WinFormsMapping.CompatNamespace + "." + name;
      return (node is QualifiedNameSyntax ? ParseName(full) : ParseExpression(full)).WithTriviaFrom(node);
    }

    public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) {
      if (KeptTypes.Contains(node.Identifier.ValueText) && !project.Declared.Contains(node.Identifier.ValueText)
          && node.Parent is not (NameColonSyntax or NameEqualsSyntax) && !(node.Parent is MemberAccessExpressionSyntax access && access.Name == node) && !(node.Parent is QualifiedNameSyntax qualified && qualified.Right == node)) {
        this.Simple = true;
        this.First ??= node;
      }
      return node;
    }
  }

  /// <summary>
  /// What the kept types look like to the code before it is converted: WinForms controls with WinForms parameter types, under
  /// the package's namespace, so that everything around them converts as it does on any control.
  /// </summary>
  internal static string Shape(Kept kept) => (kept.Grids ? GridAliases : "") + "namespace Hawkynt.NativeForms.WinForms {"
    + (kept.Grids ? GridShape : "") + (kept.Panels ? PanelShape : "") + "}";

  private static readonly string GridAliases = string.Concat(KeptTypes.Order(StringComparer.Ordinal).Select(t => $"global using {t} = global::Hawkynt.NativeForms.WinForms.{t};"));

  private const string PanelShape = """

    public class StatusBarPanelClickEventArgs : System.Windows.Forms.MouseEventArgs {
      public StatusBarPanelClickEventArgs(System.Windows.Forms.ToolStripStatusLabel statusBarPanel, System.Windows.Forms.MouseButtons button, int clicks, int x, int y) : base(button, clicks, x, y, 0) { }
      public System.Windows.Forms.ToolStripStatusLabel StatusBarPanel => null;
    }
    public delegate void StatusBarPanelClickEventHandler(object sender, StatusBarPanelClickEventArgs e);
    public static partial class StatusBarCompat {
      public static void AddPanelClick(System.Windows.Forms.StatusStrip bar, StatusBarPanelClickEventHandler handler, System.Windows.Forms.ToolStripStatusLabel text = null) { }
      public static void RemovePanelClick(System.Windows.Forms.StatusStrip bar, StatusBarPanelClickEventHandler handler) { }
    }
    """;

  private const string GridShape = """

    using System; using System.Collections; using System.ComponentModel; using System.Drawing; using System.Windows.Forms;
    public struct DataGridCell {
      public DataGridCell(int r, int c) { }
      public int RowNumber { get; set; }
      public int ColumnNumber { get; set; }
    }
    public enum DataGridLineStyle { None, Solid }
    public enum DataGridParentRowsLabelStyle { None, TableName, ColumnName, Both }
    public class NavigateEventArgs : EventArgs { public NavigateEventArgs(bool isForward) { } public bool Forward => false; }
    public delegate void NavigateEventHandler(object sender, NavigateEventArgs ne);
    public class GridTableStylesCollection : BaseCollection, IList {
      public DataGridTableStyle this[int index] => null;
      public DataGridTableStyle this[string tableName] => null;
      public event CollectionChangeEventHandler CollectionChanged;
      public virtual int Add(DataGridTableStyle table) => 0;
      public virtual void AddRange(DataGridTableStyle[] tables) { }
      public void Clear() { }
      public bool Contains(DataGridTableStyle table) => false;
      public bool Contains(string name) => false;
      public void Remove(DataGridTableStyle table) { }
      public void RemoveAt(int index) { }
      bool IList.IsFixedSize => false; object IList.this[int index] { get => null; set { } } int IList.Add(object value) => 0; bool IList.Contains(object value) => false;
      int IList.IndexOf(object value) => 0; void IList.Insert(int index, object value) { } void IList.Remove(object value) { }
    }
    public class GridColumnStylesCollection : BaseCollection, IList {
      public DataGridColumnStyle this[int index] => null;
      public DataGridColumnStyle this[string columnName] => null;
      public DataGridColumnStyle this[PropertyDescriptor propertyDesciptor] => null;
      public event CollectionChangeEventHandler CollectionChanged;
      public virtual int Add(DataGridColumnStyle column) => 0;
      public void AddRange(DataGridColumnStyle[] columns) { }
      public void Clear() { }
      public bool Contains(DataGridColumnStyle column) => false;
      public bool Contains(string name) => false;
      public bool Contains(PropertyDescriptor propertyDescriptor) => false;
      public int IndexOf(DataGridColumnStyle element) => 0;
      public void Remove(DataGridColumnStyle column) { }
      public void RemoveAt(int index) { }
      public void ResetPropertyDescriptors() { }
      bool IList.IsFixedSize => false; object IList.this[int index] { get => null; set { } } int IList.Add(object value) => 0; bool IList.Contains(object value) => false;
      int IList.IndexOf(object value) => 0; void IList.Insert(int index, object value) { } void IList.Remove(object value) { }
    }
    public class DataGridTableStyle : Component {
      public static readonly DataGridTableStyle DefaultTableStyle;
      public DataGridTableStyle() { }
      public DataGridTableStyle(bool isDefaultTableStyle) { }
      public DataGridTableStyle(CurrencyManager listManager) { }
      public virtual DataGrid DataGrid { get; set; }
      public virtual GridColumnStylesCollection GridColumnStyles => null;
      public string MappingName { get; set; }
      public Font HeaderFont { get; set; }
      public Color AlternatingBackColor { get; set; } public Color BackColor { get; set; } public Color ForeColor { get; set; } public Color GridLineColor { get; set; }
      public Color HeaderBackColor { get; set; } public Color HeaderForeColor { get; set; } public Color LinkColor { get; set; } public Color LinkHoverColor { get; set; }
      public Color SelectionBackColor { get; set; } public Color SelectionForeColor { get; set; }
      public bool AllowSorting { get; set; } public bool ColumnHeadersVisible { get; set; } public bool RowHeadersVisible { get; set; } public virtual bool ReadOnly { get; set; }
      public DataGridLineStyle GridLineStyle { get; set; }
      public int PreferredColumnWidth { get; set; } public int PreferredRowHeight { get; set; } public int RowHeaderWidth { get; set; }
      public event EventHandler AllowSortingChanged, AlternatingBackColorChanged, BackColorChanged, ColumnHeadersVisibleChanged, ForeColorChanged, GridLineColorChanged, GridLineStyleChanged,
        HeaderBackColorChanged, HeaderFontChanged, HeaderForeColorChanged, LinkColorChanged, LinkHoverColorChanged, MappingNameChanged, PreferredColumnWidthChanged, PreferredRowHeightChanged,
        ReadOnlyChanged, RowHeadersVisibleChanged, RowHeaderWidthChanged, SelectionBackColorChanged, SelectionForeColorChanged;
      public bool BeginEdit(DataGridColumnStyle gridColumn, int rowNumber) => false;
      public bool EndEdit(DataGridColumnStyle gridColumn, int rowNumber, bool shouldAbort) => false;
      public void ResetAlternatingBackColor() { } public void ResetBackColor() { } public void ResetForeColor() { } public void ResetGridLineColor() { } public void ResetHeaderBackColor() { }
      public void ResetHeaderFont() { } public void ResetHeaderForeColor() { } public void ResetLinkColor() { } public void ResetLinkHoverColor() { } public void ResetSelectionBackColor() { } public void ResetSelectionForeColor() { }
    }
    public abstract class DataGridColumnStyle : Component {
      protected DataGridColumnStyle() { }
      protected DataGridColumnStyle(PropertyDescriptor prop) { }
      public virtual DataGridTableStyle DataGridTableStyle => null;
      public virtual PropertyDescriptor PropertyDescriptor { get; set; }
      public string MappingName { get; set; }
      public virtual string HeaderText { get; set; }
      public virtual string NullText { get; set; }
      public virtual HorizontalAlignment Alignment { get; set; }
      public virtual int Width { get; set; }
      public virtual bool ReadOnly { get; set; }
      protected int FontHeight => 0;
      public event EventHandler AlignmentChanged, HeaderTextChanged, MappingNameChanged, NullTextChanged, ReadOnlyChanged, WidthChanged;
      public void ResetHeaderText() { }
      protected internal virtual object GetColumnValueAtRow(CurrencyManager source, int rowNum) => null;
      protected internal virtual void SetColumnValueAtRow(CurrencyManager source, int rowNum, object value) { }
      protected void CheckValidDataSource(CurrencyManager value) { }
      protected internal abstract void Abort(int rowNum);
      protected internal abstract bool Commit(CurrencyManager dataSource, int rowNum);
      protected internal virtual void ConcedeFocus() { }
      protected internal virtual void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly) { }
      protected internal virtual void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string displayText) { }
      protected internal abstract void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string displayText, bool cellIsVisible);
      protected internal virtual void EnterNullValue() { }
      protected internal virtual void UpdateUI(CurrencyManager source, int rowNum, string displayText) { }
      protected internal virtual void ReleaseHostedControl() { }
      protected internal abstract int GetMinimumHeight();
      protected internal abstract int GetPreferredHeight(Graphics g, object value);
      protected internal abstract Size GetPreferredSize(Graphics g, object value);
      protected internal abstract void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum);
      protected internal abstract void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight);
      protected internal virtual void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, Brush backBrush, Brush foreBrush, bool alignToRight) { }
      protected internal virtual void ColumnStartedEditing(Control editingControl) { }
      protected virtual void SetDataGridInColumn(DataGrid value) { }
      protected virtual void SetDataGrid(DataGrid value) { }
      protected virtual void Invalidate() { }
      protected void BeginUpdate() { }
      protected void EndUpdate() { }
    }
    public class DataGridTextBox : TextBox { public bool IsInEditOrNavigateMode { get; set; } public void SetDataGrid(DataGrid parentGrid) { } }
    public class DataGridTextBoxColumn : DataGridColumnStyle {
      public DataGridTextBoxColumn() { }
      public DataGridTextBoxColumn(PropertyDescriptor prop) { }
      public DataGridTextBoxColumn(PropertyDescriptor prop, bool isDefault) { }
      public DataGridTextBoxColumn(PropertyDescriptor prop, string format) { }
      public DataGridTextBoxColumn(PropertyDescriptor prop, string format, bool isDefault) { }
      public string Format { get; set; }
      public IFormatProvider FormatInfo { get; set; }
      public virtual TextBox TextBox => null;
      protected internal override void Abort(int rowNum) { }
      protected internal override bool Commit(CurrencyManager dataSource, int rowNum) => false;
      protected internal override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string displayText, bool cellIsVisible) { }
      protected internal override int GetMinimumHeight() => 0;
      protected internal override int GetPreferredHeight(Graphics g, object value) => 0;
      protected internal override Size GetPreferredSize(Graphics g, object value) => default;
      protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum) { }
      protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight) { }
      protected void EndEdit() { }
      protected void HideEditBox() { }
      protected void PaintText(Graphics g, Rectangle bounds, string text, bool alignToRight) { }
      protected void PaintText(Graphics g, Rectangle textBounds, string text, Brush backBrush, Brush foreBrush, bool alignToRight) { }
    }
    public class DataGridBoolColumn : DataGridColumnStyle {
      public DataGridBoolColumn() { }
      public DataGridBoolColumn(PropertyDescriptor prop) { }
      public DataGridBoolColumn(PropertyDescriptor prop, bool isDefault) { }
      public bool AllowNull { get; set; }
      public object TrueValue { get; set; } public object FalseValue { get; set; } public object NullValue { get; set; }
      public event EventHandler AllowNullChanged, FalseValueChanged, TrueValueChanged;
      protected internal override void Abort(int rowNum) { }
      protected internal override bool Commit(CurrencyManager dataSource, int rowNum) => false;
      protected internal override void Edit(CurrencyManager source, int rowNum, Rectangle bounds, bool readOnly, string displayText, bool cellIsVisible) { }
      protected internal override int GetMinimumHeight() => 0;
      protected internal override int GetPreferredHeight(Graphics g, object value) => 0;
      protected internal override Size GetPreferredSize(Graphics g, object value) => default;
      protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum) { }
      protected internal override void Paint(Graphics g, Rectangle bounds, CurrencyManager source, int rowNum, bool alignToRight) { }
    }
    public class DataGrid : Control, ISupportInitialize {
      public enum HitTestType { None = 0, Cell = 1, ColumnHeader = 2, RowHeader = 4, ColumnResize = 8, RowResize = 16, Caption = 32, ParentRows = 64 }
      public sealed class HitTestInfo { public static readonly HitTestInfo Nowhere; public HitTestType Type => default; public int Row => 0; public int Column => 0; }
      public void BeginInit() { }
      public void EndInit() { }
      public string CaptionText { get; set; } public bool CaptionVisible { get; set; } public Color CaptionBackColor { get; set; } public Color CaptionForeColor { get; set; } public Font CaptionFont { get; set; }
      public object DataSource { get; set; } public string DataMember { get; set; } public void SetDataBinding(object dataSource, string dataMember) { }
      public GridTableStylesCollection TableStyles => null;
      protected internal CurrencyManager ListManager { get => null; set { } }
      public bool AllowNavigation { get; set; } public bool AllowSorting { get; set; } public bool ColumnHeadersVisible { get; set; } public bool FlatMode { get; set; }
      public bool ParentRowsVisible { get; set; } public bool ReadOnly { get; set; } public bool RowHeadersVisible { get; set; }
      public Color AlternatingBackColor { get; set; } public Color BackgroundColor { get; set; } public Color GridLineColor { get; set; } public Color HeaderBackColor { get; set; } public Color HeaderForeColor { get; set; }
      public Color LinkColor { get; set; } public Color LinkHoverColor { get; set; } public Color ParentRowsBackColor { get; set; } public Color ParentRowsForeColor { get; set; } public Color SelectionBackColor { get; set; } public Color SelectionForeColor { get; set; }
      public Font HeaderFont { get; set; } public BorderStyle BorderStyle { get; set; } public DataGridLineStyle GridLineStyle { get; set; } public DataGridParentRowsLabelStyle ParentRowsLabelStyle { get; set; }
      public int PreferredColumnWidth { get; set; } public int PreferredRowHeight { get; set; } public int RowHeaderWidth { get; set; } public int CurrentRowIndex { get; set; }
      public int FirstVisibleColumn => 0; public int VisibleColumnCount => 0; public int VisibleRowCount => 0;
      public DataGridCell CurrentCell { get; set; }
      public object this[int rowIndex, int columnIndex] { get => null; set { } }
      public object this[DataGridCell cell] { get => null; set { } }
      protected ScrollBar HorizScrollBar => null; protected ScrollBar VertScrollBar => null;
      public event EventHandler AllowNavigationChanged, BackButtonClick, BackgroundColorChanged, BorderStyleChanged, CaptionVisibleChanged, CurrentCellChanged, DataSourceChanged, FlatModeChanged,
        ParentRowsLabelStyleChanged, ParentRowsVisibleChanged, ReadOnlyChanged, RowHeaderClick, Scroll, ShowParentDetailsButtonClick;
      public event NavigateEventHandler Navigate;
      public bool BeginEdit(DataGridColumnStyle gridColumn, int rowNumber) => false;
      public bool EndEdit(DataGridColumnStyle gridColumn, int rowNumber, bool shouldAbort) => false;
      public void Collapse(int row) { } public void Expand(int row) { } public bool IsExpanded(int rowNumber) => false; public void NavigateBack() { } public void NavigateTo(int rowNumber, string relationName) { }
      public Rectangle GetCellBounds(DataGridCell dgc) => default; public Rectangle GetCellBounds(int row, int col) => default; public Rectangle GetCurrentCellBounds() => default;
      public HitTestInfo HitTest(int x, int y) => null; public HitTestInfo HitTest(Point position) => null;
      public bool IsSelected(int row) => false; public void Select(int row) { } public void UnSelect(int row) { } protected void ResetSelection() { }
      public void ResetAlternatingBackColor() { } public void ResetGridLineColor() { } public void ResetHeaderBackColor() { } public void ResetHeaderFont() { } public void ResetHeaderForeColor() { }
      public void ResetLinkColor() { } public void ResetLinkHoverColor() { } public void ResetSelectionBackColor() { } public void ResetSelectionForeColor() { }
      protected virtual void CancelEditing() { }
      protected internal virtual void ColumnStartedEditing(Control editingControl) { } protected internal virtual void ColumnStartedEditing(Rectangle bounds) { }
      protected virtual DataGridColumnStyle CreateGridColumn(PropertyDescriptor prop) => null; protected virtual DataGridColumnStyle CreateGridColumn(PropertyDescriptor prop, bool isDefault) => null;
      protected virtual void GridHScrolled(object sender, ScrollEventArgs se) { } protected virtual void GridVScrolled(object sender, ScrollEventArgs se) { }
      protected virtual void OnAllowNavigationChanged(EventArgs e) { } protected void OnBackButtonClicked(object sender, EventArgs e) { } protected virtual void OnBackgroundColorChanged(EventArgs e) { }
      protected virtual void OnBorderStyleChanged(EventArgs e) { } protected virtual void OnCaptionVisibleChanged(EventArgs e) { } protected virtual void OnCurrentCellChanged(EventArgs e) { } protected virtual void OnDataSourceChanged(EventArgs e) { }
      protected virtual void OnFlatModeChanged(EventArgs e) { } protected void OnNavigate(NavigateEventArgs e) { } protected virtual void OnParentRowsLabelStyleChanged(EventArgs e) { } protected virtual void OnParentRowsVisibleChanged(EventArgs e) { }
      protected virtual void OnReadOnlyChanged(EventArgs e) { } protected void OnRowHeaderClick(EventArgs e) { } protected void OnScroll(EventArgs e) { } protected void OnShowParentDetailsButtonClicked(object sender, EventArgs e) { }
      protected bool ProcessGridKey(KeyEventArgs ke) => false; protected bool ProcessTabKey(Keys keyData) => false;
    }
    """;
}
