using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Classes derived from types an application can derive from in Windows Forms and not in NativeForms (#1175): each such
/// type has a decision, and no derived class fails to compile without a report entry of its own.
/// </summary>
[TestFixture]
internal sealed class SealedTypesTests {
  private static bool CanDerive(INamedTypeSymbol type)
    => type is { TypeKind: TypeKind.Class, IsSealed: false, IsStatic: false, IsGenericType: false, DeclaredAccessibility: Accessibility.Public }
       && (type.ContainingType is null || type.ContainingType.DeclaredAccessibility == Accessibility.Public) && Constructor(type) is not null;

  private static IMethodSymbol? Constructor(INamedTypeSymbol type)
    => type.InstanceConstructors.Where(static c => c.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal)
      .MinBy(static c => c.Parameters.Length);

  /// <summary>Each type an application can derive from in Windows Forms, by name, and the toolkit's for it.</summary>
  private static Dictionary<string, INamedTypeSymbol> Counterparts() {
    var reference = WinFormsReference.Instance;
    var toolkit = new WinFormsApiCoverage.Toolkit(reference.Toolkit);
    var originals = WinFormsApiCoverage.Surface(reference).ToDictionary(WinFormsApiUses.Key, StringComparer.Ordinal);
    var found = new Dictionary<string, INamedTypeSymbol>(StringComparer.Ordinal);
    foreach (var row in WinFormsApiCoverage.Classify(WinFormsMapping.Default, GdiPlusMapping.Default, reference))
      if (originals.GetValueOrDefault(row.Type) is { } original && CanDerive(original))
        Note(row.Target, row.Type);
    // The chart is no part of the reference pack; an application can derive from each of its classes the table maps.
    foreach (var map in WinFormsMapping.Default.Types.Where(static t => t.Source.Contains(".DataVisualization.", StringComparison.Ordinal)))
      Note(map.Target, map.Source);
    return found;

    void Note(string? target, string source) {
      if (target is not null && (toolkit.Resolve(target) ?? toolkit.Resolve("Hawkynt.NativeForms." + target)) is { } type && type.ContainingAssembly.Name.StartsWith("Hawkynt.", StringComparison.Ordinal))
        found[source] = type;
    }
  }

  /// <summary>The toolkit types no class can derive from while the original allows it, and the original.</summary>
  private static SortedDictionary<string, string> Underivable() {
    var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var (source, type) in Counterparts())
      if (SealedTypes.Obstacle(type) is not null)
        found.TryAdd(SealedTypes.Name(type), source);
    return found;
  }

  [Test]
  public void Given_ATypeNobodyCanDeriveFrom_When_TheOriginalAllowsIt_Then_ThereIsADecision() {
    var found = Underivable();
    Assert.Multiple(() => {
      Assert.That(found.Where(f => !SealedTypes.Decided.Contains(f.Key)).Select(static f => $"{f.Key} ({f.Value})"), Is.Empty,
        "sealed in NativeForms, not in Windows Forms: unseal it, or name the way out in SealedTypes");
      Assert.That(SealedTypes.Decided.Where(t => !found.ContainsKey(t)), Is.Empty, "no longer sealed: take it out");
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
  }

  /// <summary>The files with compiler errors.</summary>
  private static HashSet<string> Broken(CSharpCompilation compilation, IReadOnlyDictionary<string, string> sources)
    => [.. compilation.WithOptions(new(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(sources.Select(static f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
        .GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.Location.SourceTree?.FilePath).OfType<string>()];

  [Test]
  public void Given_AnOverrideOfEachMemberOfItemsEventDataAndComponents_When_Converted_Then_ItOverridesOrIsReported() {
    var reference = WinFormsReference.Instance;
    var files = new Dictionary<string, string>();
    var members = new Dictionary<string, (string Type, string Member)>();
    var counterparts = Counterparts();
    foreach (var type in WinFormsApiCoverage.Surface(reference).Where(CanDerive).Where(t => !Derives(t, "Control") && !Derives(t, "AccessibleObject") && !IsRemoved(t) && t.ContainingNamespace.ToDisplayString() == "System.Windows.Forms"
               && counterparts.GetValueOrDefault(WinFormsApiUses.Key(t)) is { } counterpart && SealedTypes.Obstacle(counterpart) is null)) {
      var arguments = string.Join(", ", Constructor(type)!.Parameters.Select(static p => $"default({p.Type.ToDisplayString()})"));
      var seen = new HashSet<string>();
      for (var declaring = type; declaring is { SpecialType: not SpecialType.System_Object }; declaring = declaring.BaseType)
        foreach (var member in declaring.GetMembers().Where(m => (m.IsVirtual || m.IsOverride) && !m.IsSealed && m is IMethodSymbol { MethodKind: MethodKind.Ordinary } or IPropertySymbol { IsIndexer: false }
                   && m.DeclaredAccessibility is Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal && seen.Add(m.Name))) {
          var file = $"Own{files.Count}.cs";
          members[file] = (type.ToDisplayString(), member.Name);
          files[file] = $"namespace Own;\npublic {(type.IsAbstract ? "abstract " : "")}class Own{files.Count} : {type.ToDisplayString()} {{\n  protected Own{files.Count}() : base({arguments}) {{ }}\n  {Override(member)}\n}}\n";
        }
    }

    foreach (var file in Broken(reference.WinForms, files))
      files.Remove(file);
    Assert.That(files, Has.Count.GreaterThan(200));

    var result = WinFormsConverter.Convert(files, referenceDirectory: reference.Folder);
    var entries = result.Report.Items.ToLookup(static i => i.File);
    Assert.That(string.Join("\n", Broken(reference.Toolkit, result.Files).Where(f => entries[f].All(i => i.Item != members[f].Member && !i.Detail.Contains("Original declaration kept", StringComparison.Ordinal)))
      .Select(f => $"{members[f]}: {string.Join(" / ", entries[f].Select(static i => i.Item + " " + i.Detail))}")), Is.Empty);

    // The menus, status bar and grid Windows Forms removed become other controls, with entries of their own.
    static bool IsRemoved(INamedTypeSymbol type) => Derives(type, "Menu") || type.Name is "DataGridTableStyle" or "StatusBarDrawItemEventArgs" or "ToolStripPanelRowCollection";

    static bool Derives(INamedTypeSymbol type, string name) {
      for (var t = type; t is not null; t = t.BaseType)
        if (t.Name == name)
          return true;
      return false;
    }

    static string Override(ISymbol member) {
      var access = member.DeclaredAccessibility == Accessibility.Public ? "public" : "protected";
      if (member is IPropertySymbol property)
        return $"{access} override {property.Type.ToDisplayString()} {property.Name} {{ {(property.GetMethod is null ? "" : $"get => base.{property.Name}; ")}{(property.SetMethod is null ? "" : $"set => base.{property.Name} = value; ")}}}";
      var method = (IMethodSymbol)member;
      return $"{access} override {method.ReturnType.ToDisplayString()} {method.Name}({string.Join(", ", method.Parameters.Select(static p => $"{p.Type.ToDisplayString()} {p.Name}"))}) => base.{method.Name}({string.Join(", ", method.Parameters.Select(static p => p.Name))});";
    }
  }

  [Test]
  public void Given_OverridesWithOtherTypesInTheToolkit_When_Converted_Then_EveryLevelTakesTheToolkits() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Items.cs"] = """
        using System.Windows.Forms;
        public class NoteItem : ListViewItem {
          public string Note;
          public override object Clone() {
            object Same(object value) { return value; }
            var copy = (NoteItem)base.Clone();
            copy.Note = this.Note;
            return this.Note == null ? copy : Same(copy);
          }
        }
        public class SubItem : NoteItem { public override object Clone() => base.Clone(); }
        public class NoteButton : ToolStripButton {
          public ToolStrip Last;
          protected override void OnParentChanged(ToolStrip oldParent, ToolStrip newParent) { base.OnParentChanged(oldParent, newParent); this.Last = newParent as ToolStrip; }
        }
        public class NoteNode : TreeNode { public override object Clone() { return base.Clone(); } }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.Fallback or MigrationOutcome.NeedsAttention), Is.Empty);
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Given_ItemsAndNodesWithStateOfTheirOwn_When_Converted_Then_ACopyRunsTheirConstructor() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Items.cs"] = """
        using System;
        using System.Windows.Forms;
        public class NoteItem : ListViewItem {
          public event EventHandler Changed;
          public void Change() { Changed?.Invoke(this, EventArgs.Empty); }
        }
        public sealed class LastItem : NoteItem { }
        public class NoteNode<T> : TreeNode { public T Value { get; set; } }
        public class PlainNode : TreeNode { }
        public class GivenNode : TreeNode {
          private readonly int size;
          public GivenNode(int size) { this.size = size; }
          public int Size { get { return size; } }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    var code = result.Files["Items.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("ListViewItem CreateCloneInstance() => this.GetType() == typeof(NoteItem) ? new NoteItem() : base.CreateCloneInstance();"));
      Assert.That(code, Does.Contain("ListViewItem CreateCloneInstance() => new LastItem();"));
      Assert.That(code, Does.Contain("TreeNode CreateCloneInstance() => this.GetType() == typeof(NoteNode<T>) ? new NoteNode<T>() : base.CreateCloneInstance();"));
      Assert.That(code, Does.Not.Contain("PlainNode()").And.Not.Contain("GivenNode()"));
    });
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Given_AnItemReadingItsOwnCells_When_Converted_Then_TheyStillStartWithItsText() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Item.cs"] = "using System.Windows.Forms;\npublic class NoteItem : ListViewItem {\n  public void Fill() { SubItems.Add(\"b\"); SubItems[1].Text = SubItems[0].Text + this.SubItems.Count + base.SubItems[1].Text; }\n}\n",
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Files["Item.cs"], Does.Contain("Cells.Add(\"b\"); Cells[1].Text = Cells[0].Text + this.Cells.Count + base.Cells[1].Text;"));
    WinFormsConversionTests.Compile(result.Files);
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
