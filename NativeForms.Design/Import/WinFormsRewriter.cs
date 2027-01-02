using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.CSharp.SyntaxFactory;

namespace Hawkynt.NativeForms.Design;

/// <summary>Source-symbol rewrites shared by designer files and hand-written C#. Trivia stays on the original nodes.</summary>
internal sealed partial class WinFormsRewriter(SemanticModel model, MigrationReport report, bool designer, bool userControl, WinFormsMapping mapping) : CSharpSyntaxRewriter {
  private const string Forms = "System.Windows.Forms";
  private const string Toolkit = "Hawkynt.NativeForms";
  private const string Components = Toolkit + ".ComponentModel";
  private const string SourcePrinting = "System.Drawing.Printing";
  private const string Printing = Toolkit + ".Printing";
  private readonly WinFormsMapping Mapping = mapping;
  private readonly HashSet<string> _imports = new(StringComparer.Ordinal);
  private readonly Dictionary<string, string> _fields = new(StringComparer.Ordinal);
  private bool _initializing;
  private bool _dispose;
  private bool _metroForm;
  private HashSet<string>? _clickableLabels;

  internal string Rewrite(CompilationUnitSyntax root) {
    _namespaces = Namespaces(root);
    _metroForm = root.DescendantNodes().OfType<BaseTypeSyntax>().Any(b => b.Type.ToString() is "MetroForm" or "MetroFramework.Forms.MetroForm"
      && (b.Type is QualifiedNameSyntax || root.Usings.Any(u => u.Name?.ToString() == "MetroFramework.Forms"))
      && model.GetTypeInfo(b.Type).Type?.Locations.Any(l => l.IsInSource) != true);
    if (designer) {
      foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
        foreach (var variable in field.Declaration.Variables)
          _fields[variable.Identifier.ValueText] = this.SourceType(field.Declaration.Type) ?? DesignValue.LastIdentifier(field.Declaration.Type);
      _dispose = root.DescendantNodes().OfType<MethodDeclarationSyntax>().Any(m => DisposeOverride(m) && !this.IsDesignedComponent(m));
      _imports.Add(Toolkit);
    }
    if (this.LegacyCompat) {
      _imports.Add(WinFormsMapping.CompatNamespace);
      this.UsesCompat = true;
    }
    var rewritten = (CompilationUnitSyntax)this.Visit(root)!;
    foreach (var name in _imports.Order(StringComparer.Ordinal))
      if (!rewritten.Usings.Any(u => u.Alias is null && u.Name?.ToString() == name)) {
        var directive = UsingDirective(ParseName(name)).NormalizeWhitespace().WithTrailingTrivia(LineFeed);
        if (rewritten.Usings.LastOrDefault() is { } previous && !previous.GetTrailingTrivia().Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
          directive = directive.WithLeadingTrivia(LineFeed);
        rewritten = rewritten.AddUsings(directive);
      }

    return rewritten.ToFullString();
  }

  private void Record(SyntaxNode node, string item, string reason, MigrationOutcome outcome = MigrationOutcome.Adjusted) {
    var entry = new MigrationItem(model.SyntaxTree.FilePath, node.GetLocation().GetLineSpan().StartLinePosition.Line + 1, item, outcome, reason) {
      Original = outcome == MigrationOutcome.Mapped ? null : node.ToString(),
    };
    report.Add(entry);
    if (_drawingMethod is { } method)
      this.DrawingItems[method].Add(entry);
  }

  private static string Simple(string name) => name[(name.LastIndexOf('.') + 1)..];

  // Do not turn a user-defined Button, Timer or Application into a toolkit type.
  private string? SourceType(ExpressionSyntax syntax) {
    var symbol = model.GetSymbolInfo(syntax).Symbol;
    if (symbol is IAliasSymbol alias)
      symbol = alias.Target;
    if (symbol is INamedTypeSymbol { TypeKind: not TypeKind.Error } type)
      // A type the solution declares in a namespace below System.Windows.Forms is its own.
      return type.ToDisplayString() is var full && full.StartsWith(Forms + ".", StringComparison.Ordinal) && type.Locations.Any(static l => l.IsInSource) ? null : full;
    if (symbol is not null && symbol.Kind != SymbolKind.ErrorType)
      return null;

    var written = syntax.ToString().Replace("global::", "", StringComparison.Ordinal);
    if (written.StartsWith(Forms + ".", StringComparison.Ordinal) || written.StartsWith("System.Drawing.", StringComparison.Ordinal)
        || written.StartsWith("System.ComponentModel.", StringComparison.Ordinal))
      return written;
    if (written.Contains('.') && !WinFormsMapping.IsFramework(written) && Mapping.Resolve(written, []) is { } thirdParty)
      return thirdParty;
    if (written.Contains('.') || syntax is not IdentifierNameSyntax)
      return null;
    if (syntax.Parent is MemberAccessExpressionSyntax access && access.Name == syntax || syntax.Parent is QualifiedNameSyntax or NameEqualsSyntax)
      return null;
    var mapped = Mapping.FindType(written)?.Source ?? Mapping.FindEnum(written)?.Source;
    if (IsChartingSource(mapped) && !this.Charting)
      return this.ThirdPartyName(written);
    return mapped ?? this.ThirdPartyName(written) ?? (written switch {
      "Bitmap" or "Image" or "Font" or "FontStyle" => "System.Drawing." + written,
      "Application" or "MessageBox" or "MessageBoxButtons" or "MessageBoxIcon" or "MethodInvoker" or "Cursors" or "RowStyle" or "ColumnStyle" => Forms + "." + written,
      _ when ColumnKind(written) is not null => Forms + "." + written,
      _ when PrintingType(written) is { } printing && !printing.Contains(".PrinterSettings.", StringComparison.Ordinal) && syntax.SyntaxTree.GetCompilationUnitRoot().Usings.Any(u => u.Name?.ToString() == SourcePrinting) => SourcePrinting + "." + written,
      _ => null,
    });
  }

  private string? TargetType(string? type) {
    if (type is null)
      return null;
    if (this.DrawingTarget(type) is { } drawn)
      return drawn;
    // Without the package's chart, a type of its namespace is the solution's own (#1097).
    if (!this.Charting && IsChartingSource(type))
      return null;
    if (!WinFormsMapping.IsFramework(type))
      return Mapping.FindType(type) is { IsThirdParty: true } thirdParty ? thirdParty.FullTarget
        : Mapping.FindEnum(type) is { } thirdPartyEnum ? thirdPartyEnum.Target : null;

    if (type.StartsWith(Forms + ".", StringComparison.Ordinal)) {
      var forms = FormsTarget(Mapping, type);
      // A type the compatibility package serves (WebBrowser's HtmlDocument, its enums): the project references it.
      if (forms?.StartsWith(WinFormsMapping.CompatNamespace + ".", StringComparison.Ordinal) == true)
        this.UsesCompat = true;
      return forms;
    }

    if (type.StartsWith(SourcePrinting + ".", StringComparison.Ordinal))
      return PrintingType(Simple(type));

    return type switch {
      "System.Drawing.Font" or "System.Drawing.FontStyle" or "System.Drawing.ContentAlignment" => Toolkit + ".Drawing." + Simple(type),
      "System.Drawing.Image" or "System.Drawing.Bitmap" or "System.Drawing.Icon" => Toolkit + ".Drawing.IImage",
      "System.ComponentModel.IContainer" or "System.ComponentModel.Container" when designer => Components + "." + Simple(type),
      "System.ComponentModel.CancelEventHandler" => "System.EventHandler<global::System.ComponentModel.CancelEventArgs>",
      _ => null,
    };
  }

  /// <summary>
  /// The type converted code names for a <c>System.Windows.Forms</c> type (full name), through the mapping's types and
  /// enums, else the toolkit type of the same name. <c>docs/winforms-api-coverage.md</c> resolves types the same way.
  /// </summary>
  internal static string? FormsTarget(WinFormsMapping mapping, string type) {
    // A nested type (LinkLabel.Link) keeps its path under the mapped outer type.
    var relative = type[(Forms.Length + 1)..];
    if (AccessibleObjectTarget(relative) is { } accessible)
      return Toolkit + "." + accessible;
    // The item collections of the removed menus, tool bar and status bar are the tool strip items they become (#762).
    if (relative is "Menu.MenuItemCollection" or "ToolBar.ToolBarButtonCollection" or "StatusBar.StatusBarPanelCollection")
      return Toolkit + ".ToolStripItemCollection";
    // And a status bar panel's or a tool bar button's click is a tool strip item's (#762).
    if (relative is "StatusBarPanelClickEventArgs" or "ToolBarButtonClickEventArgs")
      return Toolkit + ".ToolStripItemClickedEventArgs";
    if (relative == "StatusBarDrawItemEventArgs")
      return Toolkit + ".StatusStripDrawItemEventArgs";
    // The children of a control and the pages of a tab control are collections of their own, not nested ones (#1175).
    if (relative is "Control.ControlCollection" or "TabControl.TabPageCollection")
      return Toolkit + "." + Simple(type);
    // The lists of items, columns, groups and layout styles are generic ones in the toolkit (#1182).
    if (ListTarget(relative) is { } list)
      return list;
    // The removed DataGrid's hit-test parts are DataGridView's, its column styles the grid's columns and its cell the
    // compatibility package's (#762).
    if (relative == "DataGrid.HitTestType")
      return Toolkit + ".DataGridViewHitTestType";
    if (relative == "GridColumnStylesCollection")
      return Toolkit + ".DataGridViewColumnCollection";
    if (relative == "DataGridCell")
      return WinFormsMapping.CompatNamespace + ".DataGridCell";
    // The bases of an application's own bindable component and read-only collection are the compatibility package's
    // where the table names no counterpart (#771).
    if (relative is "BindableComponent" or "BaseCollection" && mapping.FindType(type)?.Target is null)
      return WinFormsMapping.CompatNamespace + "." + relative;
    if (relative.IndexOf('.') is var dot and > 0 && mapping.FindType(Forms + "." + relative[..dot]) is { Target: [var first, ..] } outer && char.IsLetter(first))
      return Toolkit + "." + outer.Target + relative[dot..];
    // The toolkit keeps a list item's cell types nested as WinForms does (ListViewItem.ListViewSubItem, #765).
    if (relative.StartsWith("ListViewItem.", StringComparison.Ordinal))
      return Toolkit + "." + relative;
    // And a clipboard format nested in DataFormats (DataFormats.Format, #764).
    if (relative.StartsWith("DataFormats.", StringComparison.Ordinal))
      return Toolkit + "." + relative;

    var name = Simple(type);
    if (ColumnKind(name) is not null)
      return Toolkit + ".DataGridViewColumn";
    if (name == "MethodInvoker")
      return "System.Action";
    // The toolkit types every event as EventHandler<TArgs>, so a WinForms XEventHandler names EventHandler<XEventArgs> (#625).
    if (name.EndsWith("EventHandler", StringComparison.Ordinal) && name.Length > "EventHandler".Length
        && FormsTarget(mapping, type[..^"Handler".Length] + "Args") is { } args)
      return $"System.EventHandler<global::{args}>";
    if (name == "UserControl")
      return Toolkit + ".UserControl";
    if (name == "WindowsFormsSynchronizationContext")
      return Toolkit + ".NativeFormsSynchronizationContext";
    if (name is "DataGridViewAutoSizeModeEventArgs" or "DataGridViewAutoSizeColumnsModeEventArgs" or "PropertyTabChangedEventArgs")
      return "System.EventArgs";
    if (name is "WebBrowserNavigatedEventArgs" or "WebBrowserDocumentCompletedEventArgs")
      return Toolkit + ".WebViewNavigatedEventArgs";
    if (name is "WebBrowserNavigatingEventArgs" or "WebBrowserProgressChangedEventArgs")
      return Toolkit + ".WebView" + name["WebBrowser".Length..];
    if (name == "SelectedGridItemChangedEventArgs")
      return Toolkit + ".SelectedRowChangedEventArgs";
    if (name == "GridItem")
      return Toolkit + ".PropertyGridRow";
    if (mapping.FindEnum(type) is { } mappedEnum)
      return mappedEnum.Target;
    var mappedType = mapping.FindType(type)?.Target ?? name;
    return mappedType.StartsWith(Toolkit + ".", StringComparison.Ordinal) ? mappedType : Toolkit + "." + mappedType;
  }

  /// <summary>
  /// The toolkit's generic list for a collection type of Windows Forms, the type of <c>ListView.Items</c> and
  /// <c>Columns</c>, of the lists' <c>Items</c> and so on; <see langword="null"/> for any other type.
  /// </summary>
  private static string? ListTarget(string relative) => relative switch {
    "ListView.ListViewItemCollection" => $"{Components}.ObservableList<global::{Toolkit}.ListViewItem>",
    "ListView.ColumnHeaderCollection" => $"{Components}.ObservableList<global::{Toolkit}.ColumnHeader>",
    "ListViewGroupCollection" => $"{Components}.ObservableList<global::{Toolkit}.ListViewGroup>",
    "ListBox.ObjectCollection" or "ComboBox.ObjectCollection" or "CheckedListBox.ObjectCollection" or "DataGridViewComboBoxCell.ObjectCollection" => Components + ".ObservableList<object>",
    "DomainUpDown.DomainUpDownItemCollection" => Components + ".ObservableList<string>",
    "TableLayoutColumnStyleCollection" => $"{Toolkit}.TableLayoutStyleCollection<global::{Toolkit}.ColumnStyle>",
    "TableLayoutRowStyleCollection" => $"{Toolkit}.TableLayoutStyleCollection<global::{Toolkit}.RowStyle>",
    _ => null,
  };

  /// <summary>
  /// The toolkit's accessible object for one WinForms nests in a control (#269): every control's own is the
  /// toolkit's <c>ControlAccessibleObject</c>, every tool strip item's the item's <c>ToolStripItemAccessibleObject</c>;
  /// <see langword="null"/> for the others, which keep their path.
  /// </summary>
  private static string? AccessibleObjectTarget(string relative) => relative switch {
    "Control.ControlAccessibleObject" or "ButtonBase.ButtonBaseAccessibleObject" or "CheckBox.CheckBoxAccessibleObject"
      or "RadioButton.RadioButtonAccessibleObject" or "DateTimePicker.DateTimePickerAccessibleObject"
      or "DomainUpDown.DomainUpDownAccessibleObject" or "ToolStrip.ToolStripAccessibleObject" => "ControlAccessibleObject",
    "ToolStripDropDownItemAccessibleObject" or "ToolStripSplitButton.ToolStripSplitButtonAccessibleObject" => "ToolStripItem.ToolStripItemAccessibleObject",
    // The grid's cell classes keep their elements nested, as WinForms does (DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject).
    _ when relative.StartsWith("DataGridView", StringComparison.Ordinal) && relative.EndsWith("AccessibleObject", StringComparison.Ordinal) && relative.Contains('.') => relative,
    _ => null,
  };

  // System.Drawing.Printing keeps its shape in Hawkynt.NativeForms.Printing; its handler delegates become EventHandler<T>.
  internal static string? PrintingType(string name) => name switch {
    "PrintPageEventHandler" or "PrintEventHandler" or "QueryPageSettingsEventHandler" => $"System.EventHandler<global::{Printing}.{name[..^"Handler".Length]}Args>",
    "PrintDocument" or "PrintPageEventArgs" or "PrintEventArgs" or "QueryPageSettingsEventArgs" or "PageSettings" or "PrinterSettings"
      or "Margins" or "PaperSize" or "PaperKind" or "PrintRange" or "Duplex" or "PrintAction" or "InvalidPrinterException"
      or "PaperSource" or "PaperSourceKind" or "PrinterResolution" or "PrinterResolutionKind" or "PrinterUnit" or "PrinterUnitConvert"
      or "PrintController" or "StandardPrintController" or "PreviewPrintController" or "PreviewPageInfo" => Printing + "." + name,
    // PrinterSettings' lists stay nested in it (#767).
    "PaperSizeCollection" or "PaperSourceCollection" or "PrinterResolutionCollection" or "StringCollection" => Printing + ".PrinterSettings." + name,
    _ => null,
  };

  public override SyntaxNode? VisitUsingDirective(UsingDirectiveSyntax node) {
    if (this.SuiteUsing(node) || this.DrawingNamespace(node))
      return null;
    if (_metroForm && node.Name?.ToString() == "MetroFramework.Forms") {
      if (node.Alias is null && node.Parent?.ChildNodes().OfType<UsingDirectiveSyntax>().Any(u =>
          u.Alias is null && u.Name?.ToString() is Forms or Toolkit) == true)
        return null;
      return node.WithName(ParseName(Toolkit).WithTriviaFrom(node.Name));
    }
    if (node.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) == ChartingSource && node.Alias is null && this.Charting) {
      this.Record(node, ChartingSource, "Import the NativeForms charting namespace.");
      return node.WithName(ParseName(ChartingTarget).WithTriviaFrom(node.Name));
    }
    // The layout engine and its settings, and the UI Automation enums (#269), live in the toolkit's own namespace.
    if (node.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) is Forms + ".Layout" or Forms + ".Automation" && node.Alias is null) {
      var source = node.Name!.ToString().Replace("global::", "", StringComparison.Ordinal);
      this.Record(node, source, source == Forms + ".Layout" ? "The layout types are in the NativeForms namespace." : "The UI Automation types are in the NativeForms namespace.");
      if (node.Parent?.ChildNodes().OfType<UsingDirectiveSyntax>().Any(u => u.Alias is null && u.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) is Forms or Toolkit) == true)
        return null;
      return node.WithName(ParseName(Toolkit).WithTriviaFrom(node.Name));
    }
    if (node.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) == Forms) {
      this.Record(node, Forms, "Import the NativeForms namespace.");
      return node.WithName(ParseName(Toolkit).WithTriviaFrom(node.Name));
    }
    if (node.Alias is null && node.Name?.ToString().Replace("global::", "", StringComparison.Ordinal) == SourcePrinting) {
      this.Record(node, SourcePrinting, "Import the NativeForms printing namespace.");
      return node.WithName(ParseName(Printing).WithTriviaFrom(node.Name));
    }
    return base.VisitUsingDirective(node);
  }

  public override SyntaxNode? VisitQualifiedName(QualifiedNameSyntax node) {
    if (this.CustomColumn(node) is not null)
      return ParseName("global::" + Toolkit + ".DataGridViewColumn").WithTriviaFrom(node);
    if (this.SourceType(node) is { } source && this.TargetType(source) is { } target) {
      this.MappedThirdParty(node, source, target);
      return ParseName("global::" + target).WithTriviaFrom(node);
    }
    return base.VisitQualifiedName(node);
  }

  public override SyntaxNode? VisitIdentifierName(IdentifierNameSyntax node) {
    if (node.IsVar)
      return node;
    if (node.Parent is QualifiedNameSyntax qualified && qualified.Left == node)
      return this.KeepBinding(node) ?? node;
    if (node.Parent is QualifiedNameSyntax or AliasQualifiedNameSyntax or NameEqualsSyntax or NameColonSyntax
        || node.Parent is MemberAccessExpressionSyntax m && m.Name == node)
      return node;
    if (node.IsVar && _drawing)
      return node;
    if (this.ChartingRename(node) is { } initialized)
      return initialized;
    if ((this.TranslateRead(node, null, node.Identifier.ValueText) ?? this.DroppedRead(node, null, node.Identifier.ValueText) ?? this.CompatMember(node, null, node.Identifier.ValueText)) is { } tier)
      return tier;
    // An event of the form itself, subscribed without "this." (Closing += Ask): renamed as this.Closing would be.
    if (model.GetSymbolInfo(node).Symbol is IEventSymbol { IsStatic: false, ContainingType: { } eventOwner }
        && Mapping.FindEvent(eventOwner.ToDisplayString(), node.Identifier.ValueText) is { Kind: WinFormsMemberKind.Rename, Target: { } renamedEvent }) {
      this.Record(node, node.Identifier.ValueText, $"Renamed to {renamedEvent}.");
      return IdentifierName(renamedEvent).WithTriviaFrom(node);
    }
    // The cells of an item, from within a class derived from it: this.SubItems is translated where members are (#1175).
    if (node.Identifier.ValueText == "SubItems" && model.GetSymbolInfo(node).Symbol is IPropertySymbol { ContainingType: { } item } && item.ToDisplayString() == Forms + ".ListViewItem") {
      this.Record(node, "ListViewItem.SubItems", "Use Cells: the item's cells, its own text first, as WinForms' SubItems.");
      return IdentifierName("Cells").WithTriviaFrom(node);
    }
    var type = this.SourceType(node);
    if (type?.StartsWith("System.Drawing.", StringComparison.Ordinal) == true && Simple(type) is "Size" or "Point" or "SizeF" or "PointF" or "Rectangle" or "RectangleF" or "Color" or "SystemColors")
      _imports.Add("System.Drawing");
    if (this.CustomColumn(node) is not null)
      return ParseName("global::" + Toolkit + ".DataGridViewColumn").WithTriviaFrom(node);
    if (this.TargetType(type) is not { } target)
      return this.KeepBinding(node) ?? node;
    this.MappedThirdParty(node, type!, target);

    // Unqualified names which are unchanged stay readable and round-trip in the designer.
    if (target == Toolkit + "." + node.Identifier.ValueText && node.Identifier.ValueText is not "Timer" and not "ApplicationConfiguration") {
      _imports.Add(Toolkit);
      return node;
    }
    if (target == Printing + "." + node.Identifier.ValueText) {
      _imports.Add(Printing);
      return node;
    }
    if (target == ChartingTarget + "." + node.Identifier.ValueText) {
      _imports.Add(ChartingTarget);
      return node;
    }
    return ParseName("global::" + target).WithTriviaFrom(node);
  }

  public override SyntaxNode? VisitMemberAccessExpression(MemberAccessExpressionSyntax node) {
    if ((this.DrawingSurface(node) ?? this.DragData(node) ?? this.ChartingAlignment(node)) is { } surface)
      return surface;
    var name = node.Name.Identifier.ValueText;
    var type = this.SourceType(node.Expression);
    if (type is not null && Mapping.FindEnum(type) is { } mapped && mapped.Map(name) is { } member) {
      if (mapped.Target.StartsWith(WinFormsMapping.CompatNamespace + ".", StringComparison.Ordinal))
        this.UsesCompat = true;
      if (member != name || Simple(mapped.Target) != Simple(type))
        this.Record(node, node.ToString(), $"Use {mapped.Target}.{member}.");
      return ParseExpression("global::" + mapped.Target + "." + member).WithTriviaFrom(node);
    }

    // Enum.Parse by the name of a chart enum, which is another type now.
    if (IsChartingSource(type) && Mapping.FindEnum(type!) is { } parsed && name is "Parse" or "TryParse" or "GetNames" or "GetValues" or "IsDefined" or "GetName") {
      this.Record(node, node.ToString(), $"Use System.Enum.{name}; the names are those of {parsed.Target}.");
      return ParseExpression("global::System.Enum." + name).WithTriviaFrom(node);
    }

    if (type == Forms + ".Cursors") {
      var cursor = name switch { "WaitCursor" => "Wait", "Default" => "Arrow", _ => name };
      return ParseExpression("global::" + Toolkit + ".Cursors." + cursor).WithTriviaFrom(node);
    }

    if (this.SourceType(node) is { } written && this.TargetType(written) is { } target) {
      this.MappedThirdParty(node, written, target);
      return ParseExpression("global::" + target).WithTriviaFrom(node);
    }

    if (this.RuntimeMember(node, type, name) is { } runtime)
      return runtime;
    this.DrawingCompatMember(node);

    if ((this.TranslateRead(node, node.Expression, name) ?? this.DroppedRead(node, node.Expression, name) ?? this.CompatMember(node, node.Expression, name)) is { } tier)
      return tier;

    if (this.ThirdPartyRename(node) is { } renamedPath)
      return renamedPath;

    if (model.GetSymbolInfo(node).Symbol is { ContainingType: { } owner } symbol && !symbol.IsStatic) {
      var source = owner.ToDisplayString();
      if (source == Forms + ".DataGridView" && name == "ColumnCount" && (node.Parent is not AssignmentExpressionSyntax assignment || assignment.Left != node)) {
        this.Record(node, name, "Use the column collection count.");
        return ParseExpression($"{this.Visit(node.Expression)}.Columns.Count").WithTriviaFrom(node);
      }
      var map = symbol is IEventSymbol ? Mapping.FindEvent(source, name) : Mapping.FindProperty(source, name);
      if (map is { Kind: WinFormsMemberKind.Rename, Target: { } renamed }) {
        this.Record(node, name, $"Renamed to {renamed}.");
        return ((MemberAccessExpressionSyntax)base.VisitMemberAccessExpression(node)!).WithName(IdentifierName(renamed).WithTriviaFrom(node.Name));
      }
    }
    return this.ChartingFont(node) ?? this.ChartingColor(node) ?? this.ChartingRename(node) ?? base.VisitMemberAccessExpression(node);
  }

  public override SyntaxNode? VisitObjectCreationExpression(ObjectCreationExpressionSyntax node) {
    var source = this.SourceType(node.Type);
    if (this.TranslateCreation(node, source) is { } creation)
      return creation;
    var result = (ObjectCreationExpressionSyntax)base.VisitObjectCreationExpression(node)!;
    if (this.CopiedCellStyle(node, result) is { } copied)
      return copied;
    if (this.BindingCreation(node, result) is { } binding)
      return binding;
    if (source == Forms + ".ListViewItem" && this.ListViewItemCreation(node, result) is { } listViewItem)
      return listViewItem;
    if (this.SurfaceArguments(node, result, source) is { } surfaced)
      return surfaced;
    if (this.GridKind(node.Type) is { } kind && node.ArgumentList?.Arguments.Count is null or 0) {
      this.Record(node, node.Type.ToString(), $"Use a {kind} column. It shows its cell of an unbound row; set its selector to read a bound model.");
      var init = result.Initializer ?? InitializerExpression(SyntaxKind.ObjectInitializerExpression);
      var member = ParseExpression($"Kind = global::{Toolkit}.DataGridViewColumnKind.{kind}");
      return result.WithArgumentList(ParseArgumentList("(\"\")"))
        .WithInitializer(init.WithExpressions(init.Expressions.Insert(0, member))).WithTriviaFrom(node);
    }
    if (this.ImageCreation(node, result, source) is { } image)
      return image;
    if (source == "System.Drawing.Font" && node.ArgumentList?.Arguments is [var prototype, _] && result.ArgumentList!.Arguments is [_, var style]
        && model.GetTypeInfo(prototype.Expression).Type?.ToDisplayString() == "System.Drawing.Font") {
      this.Record(node, "Font", "Use WithStyle: a NativeForms font is immutable and derives a styled copy.");
      return ParseExpression($"({this.Visit(prototype.Expression)}).WithStyle({style.Expression})").WithTriviaFrom(node);
    }
    if (source == "System.Drawing.Font" && result.ArgumentList is { Arguments.Count: > 3 } font) {
      this.Record(node, "Font", "Keep family, point size and style. Check the original graphics unit and character set.");
      return result.WithArgumentList(font.WithArguments(SeparatedList(font.Arguments.Take(3))));
    }
    return this.ContainerDefaults(node, this.ChartingDefaults(node, result), source);
  }

  public override SyntaxNode? VisitAssignmentExpression(AssignmentExpressionSyntax node) {
    if (this.InPlacePalette(node) is { } recoloured)
      return recoloured;
    this.NoteLoss(node);
    if (this.FlowPadding(node) is { } padding)
      return node.WithLeft((ExpressionSyntax)this.Visit(node.Left)!).WithRight(padding);
    var visited = (AssignmentExpressionSyntax)base.VisitAssignmentExpression(node)!;
    if (this.SynchronizingObject(node, visited) is { } synchronized)
      return synchronized;
    if (this.CellStyleMemberAssignment(node, visited) is { } copied)
      return copied;
    if (this.ChartingAlignment(node, visited) is { } aligned)
      return aligned;
    if (this.IsFontReset(node) && visited.Left is MemberAccessExpressionSyntax or IdentifierNameSyntax) {
      this.Record(node, "Font", "Use ResetFont, which takes the font of the parent again.");
      return ParseExpression((visited.Left is MemberAccessExpressionSyntax reset ? reset.Expression.WithoutTrivia() + "." : "") + "ResetFont()").WithTriviaFrom(node);
    }
    if (node.Kind() is SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression
        && node.Right is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var method] } handler
        && (model.GetTypeInfo(handler).Type?.TypeKind == TypeKind.Delegate || designer && handler.Type.ToString().EndsWith("EventHandler", StringComparison.Ordinal)))
      return visited.WithRight(((ExpressionSyntax)this.Visit(method.Expression)!).WithTriviaFrom(node.Right));

    if (node.IsKind(SyntaxKind.SimpleAssignmentExpression) && node.Left is MemberAccessExpressionSyntax access
        && access.Name.Identifier.ValueText == "Url" && this.Owner(access.Expression) == "WebBrowser"
        && model.GetTypeInfo(node.Right).Type?.ToDisplayString() == "System.Uri")
      return visited.WithRight(ParseExpression($"({visited.Right})?.ToString()").WithTriviaFrom(node.Right));
    return visited;
  }

  // Control.Invoke(new D(m)) with a project delegate D that takes nothing: the toolkit overload takes an Action (#625).
  private bool ParameterlessCallback(InvocationExpressionSyntax call, ObjectCreationExpressionSyntax wrapper)
    => model.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: { } control } && control.ToDisplayString() == Forms + ".Control"
      && model.GetTypeInfo(wrapper).Type is INamedTypeSymbol { DelegateInvokeMethod: { Parameters.Length: 0, ReturnsVoid: true } }
      && wrapper.ArgumentList?.Arguments is [var target]
      && (target.Expression is AnonymousFunctionExpressionSyntax || model.GetSymbolInfo(target.Expression).CandidateSymbols.Concat([model.GetSymbolInfo(target.Expression).Symbol]).OfType<IMethodSymbol>().Any());

  private string? Owner(ExpressionSyntax expression) {
    if (model.GetTypeInfo(expression).Type is INamedTypeSymbol { TypeKind: not TypeKind.Error } type)
      return type.ContainingNamespace.ToDisplayString() == Forms ? type.Name : null;
    if (this.Charting && this.ChartingOwner(expression) is { } chart)
      return chart;
    return _fields.TryGetValue(DesignValue.LastIdentifier(expression), out var field) ? Simple(field) : null;
  }

  public override SyntaxNode? VisitInvocationExpression(InvocationExpressionSyntax node) {
    if (this.ApplyCellStyle(node) is { } applied)
      return applied;
    if (this.CopiedCellStyle(node) is { } cloned)
      return cloned;
    if (this.TranslateCall(node) is { } translated)
      return translated;
    if (this.ControlStyleQuery(node) is { } style)
      return style;
    if (this.InvokeWithArguments(node) is { } invoke)
      return invoke;
    if (this.CreatedGraphics(node) is { } graphics)
      return graphics;
    if (this.ChartingAdd(node) is { } added)
      return added;
    if (this.ChartingParse(node) is { } named)
      return named;
    if (this.InPlaceImageEdit(node) is { } edited)
      return edited;
    if (this.GdiPlusConverter(node) is { } converter)
      return converter;
    if (this.DataBindingValue(node) is { } binding)
      return binding;
    var visited = (InvocationExpressionSyntax)base.VisitInvocationExpression(node)!;
    if (this.ImageListDraw(node, visited) is { } drawn)
      return drawn;
    if (this.ChartingSave(node, visited) is { } saved)
      return saved;
    if (this.ChartingPrint(node, visited) is { } printed)
      return printed;
    if (this.SurfaceCall(node, visited) is { } surfaced)
      return surfaced;
    var method = DesignValue.LastIdentifier(node.Expression);
    if (method is "Invoke" or "BeginInvoke" && node.ArgumentList.Arguments is [var arg]
        && arg.Expression is ObjectCreationExpressionSyntax wrapper && (this.SourceType(wrapper.Type) == Forms + ".MethodInvoker" || this.ParameterlessCallback(node, wrapper))
        && visited.ArgumentList.Arguments[0].Expression is ObjectCreationExpressionSyntax { ArgumentList.Arguments: [var inner] }) {
      this.Record(node, method, "Pass the callback directly to the NativeForms Action overload.");
      return visited.WithArgumentList(ArgumentList(SingletonSeparatedList(inner)));
    }
    if (node.Expression is not MemberAccessExpressionSyntax call || visited.Expression is not MemberAccessExpressionSyntax next)
      return visited;

    if (method is "GetColumn" or "GetRow" && this.Owner(call.Expression) == "TableLayoutPanel") {
      this.Record(node, method, "Read the corresponding coordinate of GetCellPosition.");
      return ParseExpression($"{next.Expression}.GetCellPosition{visited.ArgumentList}.{method[3..]}").WithTriviaFrom(node);
    }
    if (method == "Add" && node.Parent is not ExpressionStatementSyntax && visited.ArgumentList.Arguments.Count == 1
        && model.GetSymbolInfo(node).Symbol is IMethodSymbol { ReturnType.SpecialType: SpecialType.System_Int32 } adder && adder.ContainingType.ToDisplayString() == Forms + ".TreeNodeCollection") {
      this.Record(node, "TreeNodeCollection.Add", "Returns the node; read its Index.");
      return ParseExpression($"{visited.WithoutTrivia()}.Index").WithTriviaFrom(node);
    }
    if (method == "GetControlFromPosition" && this.Owner(call.Expression) == "TableLayoutPanel"
        && visited.ArgumentList.Arguments is [var x, var y]) {
      this.Record(node, method, "Look up the child at the explicit cell coordinates. Check auto-positioned and spanning cells.");
      return ParseExpression($"global::System.Linq.Enumerable.FirstOrDefault({next.Expression}.Controls, __child => {next.Expression}.GetCellPosition(__child) == new global::{Toolkit}.TableLayoutPanelCellPosition({x}, {y}))").WithTriviaFrom(node);
    }
    if (call.Expression is MemberAccessExpressionSyntax collection && this.Owner(collection.Expression) is { } owner
        && Mapping.FindMethod(owner, collection.Name.Identifier.ValueText + "." + method) is { Kind: WinFormsMemberKind.Rename, Target: { } target }) {
      if (target == "TabPages.Add") {
        this.Record(node, node.ToString(), "Register the page with TabPages.");
        return visited.WithExpression(ParseExpression($"{collection.Expression}.{target}").WithTriviaFrom(node.Expression));
      }
      // A collection method the toolkit has on the owner itself (Images.SetKeyName as ImageList.SetKeyName).
      if (!target.Contains('.', StringComparison.Ordinal) && next.Expression is MemberAccessExpressionSyntax nextCollection)
        return visited.WithExpression(nextCollection.WithName(IdentifierName(target)).WithTriviaFrom(next));
    }
    return visited;
  }
}
