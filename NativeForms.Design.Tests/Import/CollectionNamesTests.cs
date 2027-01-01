using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Code that names the type of a control's collection, as a parameter, field or return type (#1182).</summary>
[TestFixture]
internal sealed class CollectionNamesTests {
  [Test]
  public void Given_AHelperTakingAControlsCollection_When_Converted_Then_ThePropertyFitsIt() {
    var reference = WinFormsReference.Instance;
    var files = new Dictionary<string, string>();
    var names = new Dictionary<string, string>();
    foreach (var type in WinFormsApiCoverage.Surface(reference).Where(static t => t is { TypeKind: TypeKind.Class, IsStatic: false, DeclaredAccessibility: Accessibility.Public } && t.ContainingNamespace.ToDisplayString() == "System.Windows.Forms"))
      foreach (var property in type.GetMembers().OfType<IPropertySymbol>().Where(static p => p is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, IsOverride: false }
                 && p.Type.Name.EndsWith("Collection", StringComparison.Ordinal) && p.Type.ContainingNamespace.ToDisplayString() == "System.Windows.Forms")) {
        var file = $"Use{files.Count}.cs";
        names[file] = $"{type.ToDisplayString()}.{property.Name}";
        files[file] = $"namespace Own;\npublic static class Use{files.Count} {{\n  static int Size({property.Type.ToDisplayString()} list) => list.Count;\n  public static int Of({type.ToDisplayString()} owner) => Size(owner.{property.Name});\n}}\n";
      }

    // The property tabs and the abstract Menu have no counterpart; a group's items are a view on the list's, of another type.
    foreach (var (file, name) in names)
      if (name is "System.Windows.Forms.PropertyGrid.PropertyTabs" or "System.Windows.Forms.Menu.MenuItems" or "System.Windows.Forms.ListViewGroup.Items")
        files.Remove(file);
    foreach (var file in Broken(reference.WinForms, files))
      files.Remove(file);
    Assert.That(files, Has.Count.GreaterThan(25));
    var result = WinFormsConverter.Convert(files, referenceDirectory: reference.Folder);
    var entries = result.Report.Items.ToLookup(static i => i.File);
    Assert.That(string.Join("\n", Broken(reference.Toolkit, result.Files).Select(f => $"{names[f]}: {string.Join(" / ", entries[f].Select(static i => i.Item + " " + i.Detail))}")), Is.Empty);

    static HashSet<string> Broken(CSharpCompilation compilation, IReadOnlyDictionary<string, string> sources)
      => [.. compilation.WithOptions(new(OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(sources.Select(static f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
        .GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).Select(static d => d.Location.SourceTree?.FilePath).OfType<string>()];
  }

  private const string Code = """
    using System.Collections;
    using System.Windows.Forms;
    public class Fill {
      private readonly ListView.ListViewItemCollection items;
      private ListBox.ObjectCollection last;
      public Fill(ListView list) { this.items = list.Items; }
      public ListView.ListViewItemCollection Items { get { return items; } }
      public static ComboBox.ObjectCollection Of(ComboBox box) { return box.Items; }
      public void Add(ListView.ColumnHeaderCollection columns, ListBox.ObjectCollection names, DomainUpDown.DomainUpDownItemCollection steps, ListViewGroupCollection groups, TableLayoutColumnStyleCollection widths) {
        widths.Add(new ColumnStyle(SizeType.Percent, 50F));
        widths[0].Width = 60;
        columns.Add("Name", 100);
        columns.Add("Size", 60, HorizontalAlignment.Right);
        ListViewItem item = items.Add("a");
        items.Add("key", "b", 0);
        items.AddRange(new ListViewItem[] { new ListViewItem("c") });
        foreach (ListViewItem each in items) each.Checked = true;
        if (items.ContainsKey("key")) items.RemoveByKey("key");
        names.Add("x");
        names.AddRange(new object[] { 1, "y" });
        foreach (object name in names) steps.Add(name.ToString());
        groups.Add(new ListViewGroup("g"));
        item.Group = groups[0];
        last = names;
        items[0].Selected = last.Count > 0 && ((ListBox.ObjectCollection)last).Contains("x");
        var list = items as IList;
        list.Clear();
      }
    }
    """;

  [Test]
  public void Given_CodeWorkingOnTheCollections_When_Converted_Then_ItsCallsAreTranslatedAsOnTheControl() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Fill.cs"] = Code }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.Fallback or MigrationOutcome.NeedsAttention).Select(static i => i.Detail), Is.Empty);
    WinFormsConversionTests.Compile(result.Files);
  }

  [Test]
  public void Given_VisualBasicCodeNamingThem_When_Converted_Then_ItCompiles() {
    var (files, _) = VbTestConverter.ConvertProject(new Dictionary<string, string> {
      ["Fill.vb"] = """
        Public Module Fill
          Public Sub Add(items As ListView.ListViewItemCollection, names As ComboBox.ObjectCollection)
            items.Add("a").Checked = True
            For Each item As ListViewItem In items
              names.Add(item.Text)
            Next
          End Sub
        End Module
        """,
    });
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Fill.cs"] = files["Fill.vb"] }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Where(static i => i.Outcome is MigrationOutcome.Fallback or MigrationOutcome.NeedsAttention).Select(static i => i.Detail), Is.Empty);
    WinFormsConversionTests.Compile(result.Files);
  }

  [TestCase("public static class Use { static int Size(ListView.ListViewItemCollection items) { return items.Count; } public static int Of(ListViewGroup group) { return Size(group.Items); } }")]
  [TestCase("public static class Use { static void Mark(ListView.ListViewItemCollection items) { items[0].Checked = true; } public static void Of(ListViewGroup group) { Mark(group.Items); } }")]
  [TestCase("public static class Use { public static ListView.ListViewItemCollection Of(ListViewGroup group) { return group.Items; } }")]
  [TestCase("public class Use { ListView.ListViewItemCollection items; public void Of(ListViewGroup group) { items = group.Items; } }")]
  public void Given_AGroupsItemsPassedAsTheListsCollection_When_Converted_Then_TheReportNamesTheCase(string code) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Use.cs"] = "using System.Windows.Forms;\n" + code + "\n" }, referenceDirectory: WinFormsReference.Instance.Folder);
    var entry = result.Report.Items.Single(static i => i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.Multiple(() => {
      Assert.That(entry.Item, Is.EqualTo("ListViewGroup.Items"));
      Assert.That(entry.Detail, Does.Contain("read-only view of the list's items").And.Contain("IReadOnlyList<ListViewItem>").And.Not.Contain("cannot convert"));
      Assert.That(entry.Line, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_AMemberTheListLacks_When_Converted_Then_ItIsReportedByName() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Own.cs"] = "using System.Windows.Forms;\npublic class Own : ListView.ListViewItemCollection { public Own(ListView owner) : base(owner) { } }\n",
    }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.That(result.Report.Items.Single(static i => i.Outcome == MigrationOutcome.NeedsAttention).Detail, Does.StartWith("It derives from ComponentModel.ObservableList"));
  }

  [TestCase("ListBox.ObjectCollection c) { int i = c.Add(1); }", "ListBox.ObjectCollection")]
  [TestCase("ListBox.ObjectCollection c) { var i = c.Add(1); }", "ListBox.ObjectCollection")]
  [TestCase("ComboBox.ObjectCollection c) { if (c.Add(1) == 0) c.Clear(); }", "ComboBox.ObjectCollection")]
  [TestCase("ListBox list) { list.SelectedIndex = list.Items.Add(1); }", "on the control itself")]
  [TestCase("ListBox.ObjectCollection c) { System.Math.Abs(c.Add(1)); }", "as an argument")]
  [TestCase("ListView.ColumnHeaderCollection c) { int i = c.Add(new ColumnHeader()); }", "columns")]
  [TestCase("TableLayoutRowStyleCollection c) { int i = c.Add(new RowStyle()); }", "styles")]
  public void Given_ThePositionAddReturns_When_Converted_Then_TheReportNamesAddAndWhereToReadIt(string code, string what) {
    var entry = Attention(code);
    Assert.Multiple(() => {
      Assert.That(entry.Item, Does.EndWith(".Add"), what);
      Assert.That(entry.Detail, Does.Contain("returns nothing").And.Contain("Count - 1").And.Contain("IndexOf").And.Not.Contain("void"), what);
      Assert.That(entry.Line, Is.EqualTo(2), what);
    });
  }

  [TestCase("ListView.ListViewItemCollection c) { ListViewItem i = c.Add(new ListViewItem()); }")]
  [TestCase("ListView.ListViewItemCollection c) { c.Add(new ListViewItem()).Checked = true; }")]
  public void Given_TheItemAddReturns_When_Converted_Then_TheReportNamesAdd(string code) {
    var entry = Attention(code);
    Assert.Multiple(() => {
      Assert.That(entry.Item, Does.EndWith(".Add"));
      Assert.That(entry.Detail, Does.Contain("returns nothing").And.Contain("the item itself").And.Not.Contain("Count - 1"));
    });
  }

  [TestCase("ListBox.ObjectCollection c) { new System.Collections.Generic.List<int>().ForEach(n => c.Add(n)); int wrong = \"\"; }")]
  public void Given_AnotherErrorBesideAnAdd_When_Converted_Then_ItKeepsItsOwnText(string code) => Assert.That(Attention(code).Item, Is.EqualTo("CS0029"));

  private static MigrationItem Attention(string parameterAndBody)
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Use.cs"] = "using System.Windows.Forms;\npublic static class Use { public static void Of(" + parameterAndBody + " }\n" }, referenceDirectory: WinFormsReference.Instance.Folder)
      .Report.Items.Single(static i => i.Outcome == MigrationOutcome.NeedsAttention);
}
