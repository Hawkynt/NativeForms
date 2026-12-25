using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// What the project binds its list controls and binding sources to, found before any file is rewritten (#445,
/// #348): the item type behind each one, and the project's classes whose members are looked up by name at run
/// time and so need the <c>[Bindable]</c> lookup.
/// </summary>
internal sealed class WinFormsListBindings {
  /// <summary>The item type of each list control or binding source, by its field, property or local.</summary>
  public Dictionary<ISymbol, ITypeSymbol> ItemTypes { get; } = new(SymbolEqualityComparer.Default);

  /// <summary>The project's classes to mark <c>[Bindable]</c>, by full name.</summary>
  public HashSet<string> Bindable { get; } = new(StringComparer.Ordinal);

  /// <summary>The grid each designer grid column is added to (<c>grid.Columns.Add</c>, <c>AddRange</c>), by the column's field.</summary>
  public Dictionary<ISymbol, ISymbol> ColumnGrids { get; } = new(SymbolEqualityComparer.Default);

  /// <summary>The combo box columns given a constant <c>DisplayMember</c>, and those given a <c>ValueMember</c>: WinForms takes either for the other.</summary>
  public HashSet<ISymbol> DisplayMembers { get; } = new(SymbolEqualityComparer.Default);

  /// <inheritdoc cref="DisplayMembers"/>
  public HashSet<ISymbol> ValueMembers { get; } = new(SymbolEqualityComparer.Default);

  /// <summary>The grids given <c>AutoGenerateColumns = false</c>, which generate no columns.</summary>
  public HashSet<ISymbol> ManualColumns { get; } = new(SymbolEqualityComparer.Default);
}

// ListControl.DisplayMember/ValueMember and BindingSource: Windows Forms binds by member name through
// reflection, NativeForms through selectors. A constant member name whose item type the project makes known
// becomes the typed SetDisplayMember/SetValueMember; a class whose members are still looked up by name
// (Sort, Filter, DataMember, a member name that is not a constant) is marked [Bindable] partial, so the
// generator writes the lookup; whatever stays unknown is reported.
internal sealed partial class WinFormsRewriter {
  private const string Bindable = "global::" + Toolkit + ".Bindable";
  private const string ComboColumn = "DataGridViewComboBoxColumn";

  /// <summary>The project's list bindings, found by <see cref="ListBindings"/>; set by the converter.</summary>
  internal WinFormsListBindings? Lists { get; init; }

  private sealed class ListBinding {
    public List<ExpressionSyntax> Sources { get; } = [];
    public string DataMember { get; set; } = string.Empty;
    public bool ByName { get; set; }
    public SemanticModel Model { get; set; } = null!;
  }

  /// <summary>
  /// Finds what each list control and binding source of the project is bound to: the <c>DataSource</c> values
  /// and <c>DataMember</c> names assigned to it anywhere, followed through binding sources bound to binding
  /// sources, into the item type the importer writes typed selectors for. Classes whose members are read by
  /// name at run time are collected for <c>[Bindable]</c>, and those it cannot mark are reported.
  /// </summary>
  internal static WinFormsListBindings ListBindings(CSharpCompilation compilation, IEnumerable<SyntaxTree> trees, MigrationReport report) {
    var bindings = new Dictionary<ISymbol, ListBinding>(SymbolEqualityComparer.Default);
    var columnGrids = new Dictionary<ISymbol, ISymbol>(SymbolEqualityComparer.Default);
    var named = new List<(ISymbol Receiver, SyntaxNode Where, SemanticModel Model)>();
    var grids = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
    var result = new WinFormsListBindings();
    foreach (var tree in trees) {
      var model = compilation.GetSemanticModel(tree);
      CollectColumnGrids(tree, model, columnGrids);
      foreach (var assignment in tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>()) {
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) || assignment.Left is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } left
            || ListKind(model, left.Expression) is not { } kind || model.GetSymbolInfo(left.Expression).Symbol is not { } receiver)
          continue;

        if (!bindings.TryGetValue(receiver, out var binding))
          bindings[receiver] = binding = new() { Model = model };

        switch (member) {
          case "DataSource":
            binding.Sources.Add(assignment.Right);
            binding.Model = model;
            if (kind == "DataGridView")
              grids.Add(receiver);
            break;
          case "DataMember" when kind is "BindingSource" or "DataGridView" && model.GetConstantValue(assignment.Right).Value is string dataMember:
            binding.DataMember = dataMember;
            break;
          case "AutoGenerateColumns" when kind == "DataGridView" && model.GetConstantValue(assignment.Right).Value is false:
            result.ManualColumns.Add(receiver);
            break;
          case "DisplayMember" or "ValueMember" when kind == ComboColumn && model.GetConstantValue(assignment.Right).Value is string { Length: > 0 }:
            (member == "DisplayMember" ? result.DisplayMembers : result.ValueMembers).Add(receiver);
            break;
          case "Sort" or "Filter" when kind == "BindingSource":
          case "DisplayMember" or "ValueMember" when kind != "BindingSource" && model.GetConstantValue(assignment.Right).Value is not string:
            binding.ByName = true;
            named.Add((receiver, assignment, model));
            break;
        }
      }
    }

    foreach (var (column, grid) in columnGrids)
      result.ColumnGrids[column] = grid;

    var resolving = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
    foreach (var receiver in bindings.Keys)
      if (ItemType(receiver, bindings, compilation, resolving, result) is { } item)
        result.ItemTypes[receiver] = item;

    foreach (var (receiver, where, model) in named)
      MarkByName(result.ItemTypes.GetValueOrDefault(receiver), where, model, result, report);

    // A grid that generates its columns reads its items' member list, which the [Bindable] lookup serves.
    foreach (var grid in grids)
      if (!result.ManualColumns.Contains(grid) && BindableClass(result.ItemTypes.GetValueOrDefault(grid)) is { } bindable)
        result.Bindable.Add(bindable);

    CollectDataBindings(compilation, trees, result);

    return result;
  }

  /// <summary>Whether <paramref name="receiver"/> is a WinForms list control (its type's name) or a binding source; <see langword="null"/> otherwise.</summary>
  private static string? ListKind(SemanticModel model, ExpressionSyntax receiver) {
    var type = model.GetTypeInfo(receiver).Type;
    if (type is null or { TypeKind: TypeKind.Error })
      return type?.Name is "ListBox" or "ComboBox" or "CheckedListBox" or "BindingSource" or "DataGridView" or ComboColumn ? type.Name : null; // no reference pack: go by the name

    for (var t = type; t is not null; t = t.BaseType)
      if (t.ContainingNamespace?.ToDisplayString() == Forms && t.Name is "ListControl" or "BindingSource" or "DataGridView" or ComboColumn)
        return t.Name;

    return null;
  }

  /// <summary>Notes the grid of each column a <c>grid.Columns.Add(column)</c> or <c>grid.Columns.AddRange(new[] { … })</c> adds.</summary>
  private static void CollectColumnGrids(SyntaxTree tree, SemanticModel model, Dictionary<ISymbol, ISymbol> into) {
    foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>()) {
      if (invocation.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Add" or "AddRange" or "Insert" } call
          || call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Columns" } columns
          || ListKind(model, columns.Expression) != "DataGridView" || model.GetSymbolInfo(columns.Expression).Symbol is not { } grid)
        continue;

      foreach (var argument in invocation.ArgumentList.Arguments) {
        IEnumerable<ExpressionSyntax> added = argument.Expression switch {
          ArrayCreationExpressionSyntax { Initializer: { } initializer } => initializer.Expressions,
          ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions,
          CollectionExpressionSyntax collection => collection.Elements.OfType<ExpressionElementSyntax>().Select(static e => e.Expression),
          var single => [single],
        };
        foreach (var column in added)
          if (model.GetSymbolInfo(column).Symbol is IFieldSymbol or IPropertySymbol or ILocalSymbol && model.GetSymbolInfo(column).Symbol is { } symbol)
            into.TryAdd(symbol, grid);
      }
    }
  }

  private static ITypeSymbol? ItemType(ISymbol receiver, Dictionary<ISymbol, ListBinding> bindings, CSharpCompilation compilation, HashSet<ISymbol> resolving, WinFormsListBindings result) {
    if (!bindings.TryGetValue(receiver, out var binding) || !resolving.Add(receiver))
      return null;

    try {
      ITypeSymbol? found = null;
      foreach (var source in binding.Sources) {
        var item = SourceItemType(source, binding, bindings, compilation, resolving, result);
        if (item is null)
          continue;
        if (found is not null && !SymbolEqualityComparer.Default.Equals(found, item))
          return null; // bound to lists of different items: no one type to write selectors for

        found = item;
      }

      return found;
    } finally {
      resolving.Remove(receiver);
    }
  }

  /// <summary>The item type one <c>DataSource</c> value gives, through the binding's <c>DataMember</c>.</summary>
  private static ITypeSymbol? SourceItemType(ExpressionSyntax source, ListBinding binding, Dictionary<ISymbol, ListBinding> bindings, CSharpCompilation compilation, HashSet<ISymbol> resolving, WinFormsListBindings result) {
    var model = compilation.GetSemanticModel(source.SyntaxTree);
    ITypeSymbol? owner;
    bool isList;
    if (source is TypeOfExpressionSyntax typeOf) {
      owner = model.GetTypeInfo(typeOf.Type).Type;
      isList = true;
    } else if (source.IsKind(SyntaxKind.NullLiteralExpression)) {
      return null;
    } else if (model.GetSymbolInfo(source).Symbol is { } symbol && bindings.ContainsKey(symbol) && ListKind(model, source) == "BindingSource") {
      owner = ItemType(symbol, bindings, compilation, resolving, result);
      isList = true;
    } else {
      var type = model.GetTypeInfo(source).Type;
      if (type is null or { TypeKind: TypeKind.Error })
        return null;
      if (IsData(type, "DataSet"))
        return binding.DataMember.Length > 0 ? compilation.GetTypeByMetadataName("System.Data.DataRowView") : null;

      var element = ElementType(type, compilation);
      owner = element ?? type;
      isList = element is not null;
      if (binding.DataMember.Length == 0)
        return element;
    }

    if (owner is null)
      return null;
    if (binding.DataMember.Length == 0)
      return isList ? owner : null;

    // DataMember names a list-valued property of the item (or of the single object): it is looked up by name.
    if (BindableClass(owner) is { } name)
      result.Bindable.Add(name);

    return FindProperty(owner, binding.DataMember) is { } property ? ElementType(property.Type, compilation) : null;
  }

  /// <summary>The item type of a list type: an array's element, the <c>T</c> of <c>IEnumerable&lt;T&gt;</c>, a <c>DataRowView</c> for a <c>DataTable</c> or <c>DataView</c>.</summary>
  private static ITypeSymbol? ElementType(ITypeSymbol type, CSharpCompilation compilation) {
    if (type.SpecialType == SpecialType.System_String)
      return null;
    if (type is IArrayTypeSymbol { Rank: 1 } array)
      return Named(array.ElementType);
    if (IsData(type, "DataTable") || IsData(type, "DataView"))
      return compilation.GetTypeByMetadataName("System.Data.DataRowView");

    var enumerable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T } self
      ? self
      : type.AllInterfaces.FirstOrDefault(static i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T);
    return enumerable is null ? null : Named(enumerable.TypeArguments[0]);

    static ITypeSymbol? Named(ITypeSymbol item) => item.SpecialType == SpecialType.System_Object || item.TypeKind is TypeKind.Error or TypeKind.TypeParameter || item.IsAnonymousType ? null : item;
  }

  private static bool IsData(ITypeSymbol type, string name) {
    for (var t = type; t is not null; t = t.BaseType)
      if (t.Name == name && t.ContainingNamespace?.ToDisplayString() == "System.Data")
        return true;

    return false;
  }

  /// <summary>A public readable instance property of the type, its bases or, for an interface, the interfaces it extends.</summary>
  private static IPropertySymbol? FindProperty(ITypeSymbol type, string name) {
    foreach (var t in (IEnumerable<ITypeSymbol>)[type, .. Bases(type), .. type.AllInterfaces])
      if (t.GetMembers(name).OfType<IPropertySymbol>().FirstOrDefault(static p => !p.IsStatic && !p.IsIndexer && p.GetMethod?.DeclaredAccessibility == Accessibility.Public) is { } found)
        return found;

    return null;

    static IEnumerable<ITypeSymbol> Bases(ITypeSymbol type) {
      for (var t = type.BaseType; t is not null; t = t.BaseType)
        yield return t;
    }
  }

  /// <summary>The full name of a class the <c>[Bindable]</c> generator can serve: a top-level, non-generic, non-static class declared in the project's sources.</summary>
  private static string? BindableClass(ITypeSymbol? type)
    => type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsStatic: false, IsGenericType: false, ContainingType: null, IsRecord: false } named
       && named.DeclaringSyntaxReferences.Length > 0
       && named.DeclaringSyntaxReferences.All(static r => r.GetSyntax() is ClassDeclarationSyntax)
        ? named.ToDisplayString()
        : null;

  private static void MarkByName(ITypeSymbol? item, SyntaxNode where, SemanticModel model, WinFormsListBindings result, MigrationReport report) {
    if (BindableClass(item) is { } name) {
      result.Bindable.Add(name);
      return;
    }

    report.Add(new(model.SyntaxTree.FilePath, where.GetLocation().GetLineSpan().StartLinePosition.Line + 1, where.ToString(), MigrationOutcome.NeedsAttention,
      $"Members are looked up by name at run time, through the items' [Bindable] lookup; the item type ({item?.ToDisplayString() ?? "not known here"}) is not a class of this project the importer can mark, so implement IBindableItem on it or bind with a typed selector.") {
      Original = where.ToString(),
    });
  }

  /// <summary>
  /// A list-binding statement in the form the toolkit binds without a lookup, or <see langword="null"/> to
  /// leave it as it is: <c>DisplayMember</c>/<c>ValueMember</c> with a constant name over a known item type
  /// become <c>SetDisplayMember</c>/<c>SetValueMember</c>; a binding source's <c>DataSource = typeof(T)</c>
  /// gains the <c>NewItemFactory</c> Windows Forms' <c>AddNew</c> stands in for.
  /// </summary>
  private string[]? ListBindingStatement(ExpressionSyntax expression) {
    if (expression is not AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression, Left: MemberAccessExpressionSyntax { Name.Identifier.ValueText: var member } left } assignment)
      return null;
    if (member == "DataPropertyName" && this.IsGridColumn(left.Expression))
      return this.DataPropertyStatement(assignment, left.Expression);
    if (member is not ("DisplayMember" or "ValueMember" or "DataSource") || ListKind(model, left.Expression) is not { } kind)
      return null;

    if (member == "DataSource")
      return kind switch {
        "BindingSource" when assignment.Right is TypeOfExpressionSyntax typeOf => this.ItemFactory(assignment, typeOf, left.Expression),
        "DataGridView" => this.GridDataSourceStatement(assignment, left.Expression),
        _ => null,
      };
    if (kind == "BindingSource" || model.GetConstantValue(assignment.Right).Value is not string name || name.Length == 0)
      return null;

    var item = model.GetSymbolInfo(left.Expression).Symbol is { } symbol ? this.Lists?.ItemTypes.GetValueOrDefault(symbol) : null;
    if (kind == ComboColumn)
      return this.ChoiceMemberStatement(assignment, left.Expression, member, name, item);

    var method = member == "DisplayMember" ? "SetDisplayMember" : "SetValueMember";
    var field = name[(name.LastIndexOf('.') + 1)..];
    if (item is null) {
      this.Record(assignment, member, $"The item type of {left.Expression} is not known here, so \"{name}\" is looked up by name at run time through the items' [Bindable] lookup; mark the item class [Bindable] (and partial), or bind with {method}<T>.", MigrationOutcome.NeedsAttention);
      return null;
    }

    var type = item.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    string read;
    if (item.ToDisplayString() == "System.Data.DataRowView")
      read = $"item[{SymbolDisplay.FormatLiteral(field, quote: true)}]";
    else if (CodeNames.IsValid(field) && FindProperty(item, field) is not null)
      read = "item." + CodeNames.Escape(field);
    else {
      this.Record(assignment, member, $"{item.ToDisplayString()} has no public readable property \"{field}\", so each item would show itself; check the member name.", MigrationOutcome.NeedsAttention);
      return null;
    }

    this.Record(assignment, member, $"Bound through a typed selector over {item.Name}, with no lookup at run time.");
    return [$"{this.Visit(left.Expression)}.{method}(static ({type} item) => {read}, {SymbolDisplay.FormatLiteral(name, quote: true)});"];
  }

  /// <summary>
  /// A combo box column's <c>DisplayMember</c> or <c>ValueMember</c> over a known choice type: the compiled
  /// <c>ItemDisplaySelector</c> or <c>ItemValueSelector</c>, and the other one too when the column names only this
  /// member, as WinForms takes either for the other. Reported, and left to the <c>[Bindable]</c> lookup, otherwise.
  /// </summary>
  private string[]? ChoiceMemberStatement(AssignmentExpressionSyntax assignment, ExpressionSyntax column, string member, string name, ITypeSymbol? item) {
    var selector = member == "DisplayMember" ? "ItemDisplaySelector" : "ItemValueSelector";
    if (item is null) {
      this.Record(assignment, member, $"The choices' item type of {column} is not known here (its DataSource is not a typed BindingSource, a typed list or a DataTable the importer can follow), so \"{name}\" resolves at run time through the choices' [Bindable] lookup: mark the item class [Bindable], or set the column's {selector}.", MigrationOutcome.NeedsAttention);
      return null;
    }

    string read;
    if (item.ToDisplayString() == "System.Data.DataRowView")
      read = $"((global::System.Data.DataRowView)item!)[{SymbolDisplay.FormatLiteral(name, quote: true)}]";
    else if (CodeNames.IsValid(name) && FindProperty(item, name) is not null)
      read = $"(({item.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})item!).{CodeNames.Escape(name)}";
    else {
      this.Record(assignment, member, $"{item.ToDisplayString()} has no public readable property \"{name}\", so each choice would stand for itself; check the member name.", MigrationOutcome.NeedsAttention);
      return null;
    }

    var target = this.Visit(column)!.ToString();
    var display = $"{target}.ItemDisplaySelector = static item => global::System.Convert.ToString({read}, global::System.Globalization.CultureInfo.CurrentCulture) ?? \"\";";
    var value = $"{target}.ItemValueSelector = static item => {read};";
    var symbol = model.GetSymbolInfo(column).Symbol;
    var other = member == "DisplayMember" ? this.Lists?.ValueMembers : this.Lists?.DisplayMembers;
    var alone = symbol is null || other?.Contains(symbol) != true;
    this.Record(assignment, member, alone
      ? $"Bound through compiled selectors over {item.Name}: the choice's {name} is its text and its value, as WinForms takes one member for the other."
      : $"Bound through a compiled {selector} over {item.Name}, with no lookup at run time.");
    return member == "DisplayMember"
      ? alone ? [display, value] : [display]
      : alone ? [value, display] : [value];
  }

  /// <summary>
  /// <c>grid.DataSource = source</c> on a grid that generates its columns (<c>AutoGenerateColumns</c>): over an item class
  /// of the project, marked <c>[Bindable]</c>, the columns are made for its type at once (<c>GenerateColumnsFor&lt;T&gt;</c>),
  /// as WinForms shows the headers of an empty typed list; a <c>DataTable</c> is generated from at run time; any other
  /// item type is reported, since the grid finds no member list for it.
  /// </summary>
  private string[]? GridDataSourceStatement(AssignmentExpressionSyntax assignment, ExpressionSyntax grid) {
    if (assignment.Right.IsKind(SyntaxKind.NullLiteralExpression) || model.GetSymbolInfo(grid).Symbol is not { } symbol || this.Lists is not { } lists
        || lists.ManualColumns.Contains(symbol))
      return null;

    var item = lists.ItemTypes.GetValueOrDefault(symbol);
    if (item?.ToDisplayString() == "System.Data.DataRowView")
      return null;

    if (BindableClass(item) is null) {
      this.Record(assignment, "AutoGenerateColumns", item is null
        ? $"The item type of {grid} is not known here, so the columns AutoGenerateColumns makes come from the items at run time: only from [Bindable] items (or a DataTable); mark the item class [Bindable], or add the columns."
        : $"{item.ToDisplayString()} is not a class of this project the importer can mark [Bindable], so AutoGenerateColumns finds no members to make columns from; implement IBindableItem on it, or add the columns.",
        MigrationOutcome.NeedsAttention);
      return null;
    }

    var type = item!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    var target = this.Visit(grid)!.ToString();
    this.Record(assignment, "AutoGenerateColumns", $"The columns of {item.Name} are generated from its [Bindable] member list, with no reflection.");
    return [$"{target}.DataSource = {this.Visit(assignment.Right)};", $"{target}.GenerateColumnsFor<{type}>();"];
  }

  /// <summary>Whether <paramref name="receiver"/> is a WinForms grid column.</summary>
  private bool IsGridColumn(ExpressionSyntax receiver) {
    for (var t = model.GetTypeInfo(receiver).Type; t is not null and not { TypeKind: TypeKind.Error }; t = t.BaseType)
      if (t.Name == "DataGridViewColumn" && t.ContainingNamespace?.ToDisplayString() == Forms)
        return true;

    return false;
  }

  /// <summary>
  /// <c>column.DataPropertyName = "Member"</c>: the column reads the member of the grid's item type through a compiled
  /// selector and stores edits through a compiled setter (<c>TextSetter</c> for a string, <c>ValueSetter</c> with
  /// <c>ValueType</c> otherwise); a <c>DataTable</c> row by column name. Reported, and left as it is, when the grid's item
  /// type is not known or has no such member; the name then resolves at run time through the items' <c>[Bindable]</c> lookup.
  /// </summary>
  private string[]? DataPropertyStatement(AssignmentExpressionSyntax assignment, ExpressionSyntax column) {
    const string Member = "DataPropertyName";
    if (model.GetConstantValue(assignment.Right).Value is not string name || name.Length == 0)
      return null;

    var target = this.Visit(column)!.ToString();
    var lists = this.Lists;
    if (model.GetSymbolInfo(column).Symbol is not { } symbol || lists?.ColumnGrids.GetValueOrDefault(symbol) is not { } grid) {
      this.Record(assignment, Member, $"{column} is not added to a grid's Columns here, so the item type it reads \"{name}\" from is not known; the name resolves at run time through the items' [Bindable] lookup: mark the item type [Bindable], or set the column's ValueSelector (and TextSetter or ValueSetter).", MigrationOutcome.NeedsAttention);
      return null;
    }

    var gridName = grid.ContainingType is not null && grid is IFieldSymbol or IPropertySymbol ? "this." + grid.Name : grid.Name;
    if (lists.ItemTypes.GetValueOrDefault(grid) is not { } item) {
      this.Record(assignment, Member, $"The item type of {gridName} is not known here (its DataSource is not a typed BindingSource, a typed list or a DataTable the importer can follow), so \"{name}\" resolves at run time through the items' [Bindable] lookup: mark the item type [Bindable], or set the column's ValueSelector (and TextSetter or ValueSetter).", MigrationOutcome.NeedsAttention);
      return null;
    }

    if (item.ToDisplayString() == "System.Data.DataRowView") {
      var key = SymbolDisplay.FormatLiteral(name, quote: true);
      const string View = "global::System.Data.DataRowView";
      const string Row = "global::System.Data.DataRow";
      this.Record(assignment, Member, $"Bound to the data row's \"{name}\" column through compiled selectors, with no lookup by reflection.");
      return [
        $"{target}.{Member} = {key};",
        $"{target}.ValueSelector = static item => item switch {{ {View} __view => __view[{key}], {Row} __row => __row[{key}], _ => null }};",
        $"{target}.ValueSetter = static (item, value) => {{ if (item is {View} __view) __view[{key}] = value ?? global::System.DBNull.Value; else if (item is {Row} __row) __row[{key}] = value ?? global::System.DBNull.Value; }};",
        $"{target}.TextSetter = static (item, text) => {{ if (item is {View} __view) __view[{key}] = text; else if (item is {Row} __row) __row[{key}] = text; }};",
      ];
    }

    if (!CodeNames.IsValid(name) || FindProperty(item, name) is not { } property) {
      this.Record(assignment, Member, $"{item.ToDisplayString()} has no public readable property \"{name}\", so the column would show nothing; check the member name.", MigrationOutcome.NeedsAttention);
      return null;
    }

    var type = item.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    var read = $"(({type})item!).{CodeNames.Escape(name)}";
    // The name stays too: the grid's generated columns leave out the fields its own columns bind by name.
    var lines = new List<string> { $"{target}.{Member} = {SymbolDisplay.FormatLiteral(name, quote: true)};", $"{target}.ValueSelector = static item => {read};" };
    var writable = property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } && !item.IsValueType;
    if (writable && property.Type.SpecialType == SpecialType.System_String) {
      lines.Add($"{target}.TextSetter = static (item, text) => {read} = text;");
      lines.Add($"{target}.ValueSetter = static (item, value) => {read} = (string)value!;");
    } else if (!writable) {
      lines.Add($"{target}.ValueSetter = null;");
      lines.Add($"{target}.TextSetter = null;");
    } else {
      var valueType = property.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat); // int, int?, global::System.DateTime
      lines.Add($"{target}.ValueType = typeof({valueType});");
      lines.Add($"{target}.ValueSetter = static (item, value) => {read} = ({valueType})value!;");
    }

    this.Record(assignment, Member, writable
      ? $"Bound to {item.Name}.{name} through a compiled selector and setter, with no lookup by reflection."
      : $"Bound to {item.Name}.{name} through a compiled selector; the property has no public setter, so the column is display-only.");
    return [.. lines];
  }

  /// <summary><c>DataSource = typeof(T)</c>, and the factory <c>AddNew</c> takes its new item from, when <c>T</c> has a public parameterless constructor.</summary>
  private string[]? ItemFactory(AssignmentExpressionSyntax assignment, TypeOfExpressionSyntax typeOf, ExpressionSyntax target) {
    if (model.GetTypeInfo(typeOf.Type).Type is not INamedTypeSymbol { TypeKind: TypeKind.Class or TypeKind.Struct, IsAbstract: false, IsStatic: false } type
        || type.TypeKind == TypeKind.Class && !type.InstanceConstructors.Any(static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public))
      return null;

    var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    var receiver = this.Visit(target)!.ToString();
    this.Record(assignment, "DataSource", $"AddNew makes a new {type.Name} through NewItemFactory, as NativeForms does not create items from their type by reflection.");
    return [$"{receiver}.DataSource = typeof({name});", $"{receiver}.NewItemFactory = static () => new {name}();"];
  }

  /// <summary>Marks <paramref name="visited"/> (the rewritten <paramref name="node"/>) <c>[Bindable]</c> and <c>partial</c> when the project looks its members up by name.</summary>
  private ClassDeclarationSyntax MarkBindable(ClassDeclarationSyntax node, ClassDeclarationSyntax visited) {
    if (this.Lists is not { Bindable.Count: > 0 } lists || model.GetDeclaredSymbol(node) is not { } symbol || !lists.Bindable.Contains(symbol.ToDisplayString()))
      return visited;

    if (!visited.Modifiers.Any(SyntaxKind.PartialKeyword)) {
      var keyword = visited.Keyword;
      var partial = Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(Space);
      visited = visited.Modifiers.Count == 0
        ? visited.WithKeyword(keyword.WithLeadingTrivia()).WithModifiers(TokenList(partial.WithLeadingTrivia(keyword.LeadingTrivia)))
        : visited.WithModifiers(visited.Modifiers.Add(partial));
    }

    // The attribute goes on one declaration only: the first, where a partial class has several.
    if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() != node
        || node.AttributeLists.SelectMany(static a => a.Attributes).Any(static a => a.Name.ToString() is "Bindable" or "BindableAttribute"))
      return visited;

    var leading = visited.GetLeadingTrivia();
    var indent = leading.Count > 0 && leading[^1].IsKind(SyntaxKind.WhitespaceTrivia) ? leading[^1] : default;
    var attribute = AttributeList(SingletonSeparatedList(Attribute(ParseName(Bindable))))
      .WithLeadingTrivia(leading).WithTrailingTrivia(indent == default ? TriviaList(LineFeed) : TriviaList(LineFeed, indent));
    this.Record(node, symbol.Name, "Marked [Bindable] so members named at run time (DataMember, Sort, Filter, a member name in a variable) resolve without reflection.");
    return visited.WithoutLeadingTrivia().WithAttributeLists(visited.AttributeLists.Insert(0, attribute));
  }
}
