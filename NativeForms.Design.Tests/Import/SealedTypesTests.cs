using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Classes derived from types an application can derive from in Windows Forms and not in NativeForms (#1175): each such
/// type has a decision, and no derived class fails to compile without a report entry of its own.
/// </summary>
[TestFixture]
internal sealed class SealedTypesTests {
  /// <summary>Sealed so far, to be unsealed (#1175). A type leaves this list with its seal.</summary>
  private static readonly HashSet<string> Unsealing = [
    "Charting.ChartAnnotationPositionChangingEventArgs", "Charting.ChartScaleBreakStyle",
    "ColorDialog", "ErrorProvider", "FontDialog", "HelpProvider", "Timer", "ToolStripSeparator", "ToolTip", "ColumnStyle", "FileDialogCustomPlace", "LinkLabel.Link",
    "ListViewItem.ListViewSubItem", "ListViewItem", "NumericUpDownAcceleration", "RowStyle", "TreeNode", "Printing.InvalidPrinterException", "Printing.Margins",
    "Printing.PageSettings", "Printing.PaperSize", "Printing.PaperSource", "Printing.PrinterResolution", "Printing.PrinterSettings", "CacheVirtualItemsEventArgs",
    "ColumnClickEventArgs", "ColumnReorderedEventArgs", "ColumnWidthChangedEventArgs", "ColumnWidthChangingEventArgs", "ContentsResizedEventArgs", "ControlEventArgs",
    "DataGridViewAutoSizeColumnModeEventArgs", "DataGridViewBindingCompleteEventArgs", "DataGridViewCellCancelEventArgs",
    "DataGridViewCellContextMenuStripNeededEventArgs", "DataGridViewCellEventArgs", "DataGridViewCellFormattingEventArgs", "DataGridViewCellMouseEventArgs",
    "DataGridViewCellParsingEventArgs", "DataGridViewCellStateChangedEventArgs", "DataGridViewCellValueEventArgs", "DataGridViewColumnDividerDoubleClickEventArgs",
    "DataGridViewColumnEventArgs", "DataGridViewColumnStateChangedEventArgs", "DataGridViewDataErrorEventArgs", "DataGridViewEditingControlShowingEventArgs",
    "DataGridViewRowCancelEventArgs", "DataGridViewRowContextMenuStripNeededEventArgs", "DataGridViewRowDividerDoubleClickEventArgs", "DataGridViewRowEventArgs",
    "DataGridViewRowStateChangedEventArgs", "DataGridViewRowsAddedEventArgs", "DataGridViewRowsRemovedEventArgs", "DataGridViewSortCompareEventArgs",
    "DateRangeEventArgs", "DragEventArgs", "DrawListViewColumnHeaderEventArgs", "DrawListViewItemEventArgs", "DrawListViewSubItemEventArgs", "DrawToolTipEventArgs",
    "DrawTreeNodeEventArgs", "FormClosedEventArgs", "FormClosingEventArgs", "GiveFeedbackEventArgs", "HelpEventArgs", "InputLanguageChangedEventArgs",
    "InputLanguageChangingEventArgs", "InvalidateEventArgs", "ItemCheckEventArgs", "ItemCheckedEventArgs", "ItemDragEventArgs", "KeyEventArgs", "KeyPressEventArgs",
    "LabelEditEventArgs", "LinkClickedEventArgs", "LinkLabelLinkClickedEventArgs", "ListViewGroupEventArgs", "ListViewItemMouseHoverEventArgs",
    "ListViewItemSelectionChangedEventArgs", "ListViewVirtualItemsSelectionRangeChangedEventArgs", "MaskInputRejectedEventArgs", "MeasureItemEventArgs",
    "NodeLabelEditEventArgs", "PopupEventArgs", "PreviewKeyDownEventArgs", "PropertyValueChangedEventArgs", "QueryAccessibilityHelpEventArgs",
    "QueryContinueDragEventArgs", "RetrieveVirtualItemEventArgs", "ScrollEventArgs", "SearchForVirtualItemEventArgs", "SelectedRowChangedEventArgs",
    "TableLayoutCellPaintEventArgs", "ToolStripArrowRenderEventArgs", "ToolStripGripRenderEventArgs", "ToolStripItemImageRenderEventArgs",
    "ToolStripItemTextRenderEventArgs", "ToolStripSeparatorRenderEventArgs", "TreeNodeMouseClickEventArgs", "TreeNodeMouseHoverEventArgs", "TreeViewCancelEventArgs",
    "TreeViewEventArgs", "TypeValidationEventArgs", "UICuesEventArgs", "WebViewNavigatedEventArgs", "WebViewNavigatingEventArgs", "WebViewProgressChangedEventArgs",
    "Charting.ChartArea3DStyle", "Charting.ChartBorderSkin", "Charting.ChartCursorEventArgs", "Charting.ChartElementPosition", "Charting.ChartLabelStyle",
    "Charting.ChartScrollBarEventArgs", "Charting.ChartTickMark", "Charting.ChartViewEventArgs", "Charting.ChartToolTipEventArgs", "Charting.LegendItem", "Charting.LegendMargins",
  ];

  private static bool CanDerive(INamedTypeSymbol type)
    => type is { TypeKind: TypeKind.Class, IsSealed: false, IsStatic: false, IsGenericType: false, DeclaredAccessibility: Accessibility.Public }
       && (type.ContainingType is null || type.ContainingType.DeclaredAccessibility == Accessibility.Public) && Constructor(type) is not null;

  private static IMethodSymbol? Constructor(INamedTypeSymbol type)
    => type.InstanceConstructors.Where(static c => c.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal)
      .MinBy(static c => c.Parameters.Length);

  /// <summary>The toolkit types no class can derive from while the original allows it, and the original.</summary>
  private static SortedDictionary<string, string> Underivable() {
    var reference = WinFormsReference.Instance;
    var originals = WinFormsApiCoverage.Surface(reference).ToDictionary(WinFormsApiUses.Key, StringComparer.Ordinal);
    var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var row in WinFormsApiCoverage.Classify(WinFormsMapping.Default, GdiPlusMapping.Default, reference))
      if (row.Target is { } target && originals.GetValueOrDefault(row.Type) is { } original && CanDerive(original))
        Note(target, row.Type);
    // The chart is no part of the reference pack; an application can derive from each of its classes the table maps.
    foreach (var map in WinFormsMapping.Default.Types.Where(static t => t.Source.Contains(".DataVisualization.", StringComparison.Ordinal)))
      if (map.Target is { } target)
        Note(target, map.Source);
    return found;

    void Note(string target, string source) {
      if (new WinFormsApiCoverage.Toolkit(reference.Toolkit) is var toolkit && (toolkit.Resolve(target) ?? toolkit.Resolve("Hawkynt.NativeForms." + target)) is { } type
          && type.ContainingAssembly.Name.StartsWith("Hawkynt.", StringComparison.Ordinal) && SealedTypes.Obstacle(type) is not null)
        found.TryAdd(SealedTypes.Name(type), source);
    }
  }

  [Test]
  public void Given_ATypeNobodyCanDeriveFrom_When_TheOriginalAllowsIt_Then_ThereIsADecision() {
    var found = Underivable();
    Assert.Multiple(() => {
      Assert.That(found.Where(f => !SealedTypes.Decided.Contains(f.Key) && !Unsealing.Contains(f.Key)).Select(static f => $"{f.Key} ({f.Value})"), Is.Empty,
        "sealed in NativeForms, not in Windows Forms: unseal it, or name the way out in SealedTypes");
      Assert.That(SealedTypes.Decided.Concat(Unsealing).Where(t => !found.ContainsKey(t)), Is.Empty, "no longer sealed: take it out");
      Assert.That(SealedTypes.Decided.Intersect(Unsealing), Is.Empty);
    });
  }

  [Test]
  public void Given_AClassDerivedFromEachType_When_Converted_Then_EachCompilesOrHasAnEntryThatSaysWhatToDo() {
    var reference = WinFormsReference.Instance;
    var files = new Dictionary<string, string>();
    var bases = new Dictionary<string, string>();
    foreach (var type in WinFormsApiCoverage.Surface(reference).Where(CanDerive)) {
      var arguments = string.Join(", ", Constructor(type)!.Parameters.Select(static p => p.RefKind == RefKind.None ? $"default({p.Type.ToDisplayString()})" : p.Type.ToDisplayString()));
      var file = $"Own{files.Count}.cs";
      bases[file] = type.ToDisplayString();
      files[file] = $"namespace Own;\n/// <summary>Mine.</summary>\npublic {(type.IsAbstract ? "abstract " : "")}class Own{files.Count} : {bases[file]} {{\n  protected Own{files.Count}() : base({arguments}) {{ }}\n}}\n";
    }

    // What does not compile against Windows Forms either says nothing about the import.
    foreach (var file in Broken(reference.WinForms, files))
      files.Remove(file);
    Assert.That(files, Has.Count.GreaterThan(350));

    var result = WinFormsConverter.Convert(files, referenceDirectory: reference.Folder);
    var entries = result.Report.Items.ToLookup(static i => i.File);
    var underivable = Underivable().Values.ToHashSet(StringComparer.Ordinal);
    var broken = Broken(reference.Toolkit, result.Files);
    Assert.Multiple(() => {
      foreach (var file in broken)
        Assert.That(entries[file], Is.Not.Empty, bases[file]);
      foreach (var (file, type) in bases)
        if (files.ContainsKey(file) && underivable.Contains(type) && (broken.Contains(file) || result.Files[file].Contains("#if", StringComparison.Ordinal)))
          Assert.That(entries[file].Select(static i => i.Detail), Has.Some.Contains("Original declaration kept"), type);
      Assert.That(result.Report.Items.Where(static i => i.Item is "CS0509" or "CS0122").Select(i => $"{bases[i.File]}: {i.Detail}"), Is.Empty);
    });

    static HashSet<string> Broken(CSharpCompilation compilation, IReadOnlyDictionary<string, string> sources)
      => [.. compilation.WithOptions(new(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(sources.Select(static f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
        .GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.Location.SourceTree?.FilePath).OfType<string>()];
  }

  [Test]
  public void Given_AClassInTwoParts_When_ItsBaseIsSealed_Then_BothGoAndTheEntryNamesTheWayOut() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Row.cs"] = "using System.Windows.Forms;\nnamespace Demo;\n/// <summary>A row.</summary>\npublic partial class NoteRow : DataGridViewRow {\n  public string Note;\n}\npublic class Other { }\n",
      ["Row.Designer.cs"] = "namespace Demo;\npartial class NoteRow {\n  private int more;\n}\n",
      ["Use.cs"] = "namespace Demo;\npublic class Use {\n  public NoteRow Row;\n}\n",
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var entry = result.Report.Items.Single(static i => i.Item == "NoteRow");
    Assert.Multiple(() => {
      Assert.That((entry.File, entry.Line, entry.Outcome), Is.EqualTo(("Row.cs", 4, MigrationOutcome.NeedsAttention)));
      Assert.That(entry.Detail, Does.StartWith("It derives from DataGridViewRow, which is sealed in NativeForms. The grid makes its rows"));
      Assert.That(entry.Original, Does.Contain("public string Note;"));
      Assert.That(result.Files["Row.cs"], Does.Contain("#if WINFORMS_ORIGINAL").And.Contain("#endif"));
      Assert.That(result.Files["Row.Designer.cs"], Does.Contain("#if WINFORMS_ORIGINAL"));
      Assert.That(result.Report.Items.Where(static i => i.File == "Use.cs").Select(static i => i.Detail), Is.EqualTo(new[] { "Check after restoring the project. 'NoteRow' is only there under #if WINFORMS_ORIGINAL, see its own entry." }));
    });
    WinFormsConversionTests.Compile(new Dictionary<string, string> { ["Row.cs"] = result.Files["Row.cs"], ["Row.Designer.cs"] = result.Files["Row.Designer.cs"] });
  }

  [Test]
  public void Given_AVisualBasicClass_When_ItsBaseIsSealed_Then_TheEntryNamesTheWayOut() {
    var (files, _) = VbTestConverter.ConvertProject(new Dictionary<string, string> {
      ["Row.vb"] = "Public Class NoteRow\n  Inherits System.Windows.Forms.DataGridViewRow\n  Public Note As String\nEnd Class\n",
    });
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Row.cs"] = files["Row.vb"] }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Single(static i => i.Item == "NoteRow").Detail, Does.StartWith("It derives from DataGridViewRow, which is sealed in NativeForms."));
  }

  [Test]
  public void Given_TheCollectionsOfControlsAndPages_When_NamedAsTypes_Then_TheyAreTheToolkits() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Walk.cs"] = "using System.Windows.Forms;\npublic static class Walk {\n  public static int Count(Control.ControlCollection controls, TabControl.TabPageCollection pages) => controls.Count + pages.Count;\n}\n",
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.Fallback or MigrationOutcome.NeedsAttention), Is.Empty);
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Given_AGridColumnOfTheProject_When_Converted_Then_ItHasOneEntry() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Column.cs"] = "public class NoteColumn : System.Windows.Forms.DataGridViewTextBoxColumn { }" }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Where(static i => i.Outcome == MigrationOutcome.NeedsAttention).Select(static i => i.Item), Is.EqualTo(new[] { "NoteColumn" }));
  }
}
