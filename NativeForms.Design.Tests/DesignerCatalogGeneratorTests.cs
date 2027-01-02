using System.Collections.Immutable;
using System.Runtime.Loader;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #111: the catalog generator driven over a sample third-party assembly, which holds the equivalence
/// classes the toolkit itself does not: internal, abstract, generic and argument-only types, hidden and
/// overridden members, stated defaults, and the diagnostics for misuse.
/// </summary>
[TestFixture]
internal sealed class DesignerCatalogGeneratorTests {
  private const string Sample = """
    using System;
    using Hawkynt.NativeForms;
    using Hawkynt.NativeForms.ComponentModel;

    namespace Samples;

    [GenerateDesignerCatalog]
    public static partial class SampleCatalog;

    /// <summary>A gauge.</summary>
    [DesignerDefaultEvent("Moved")]
    public class Gauge : OwnerDrawnControl {
      /// <summary>The needle
      /// position, see <see cref="P:Samples.Gauge.Limit"/> and <see langword="null"/>.</summary>
      [DesignerCategory("Behavior")]
      public int Value { get; set; } = 3;

      [DesignerDefault(10)] public int Limit { get; set; } = 7;
      [DesignerDefault(0)] public double Scale { get; set; } = 1;
      [DesignerDefault(null)] public string? Caption { get; set; } = "x";
      [DesignerDefault(DockStyle.Fill)] public DockStyle Preferred { get; set; }
      [DesignerDefault(2)] public int? Optional { get; set; }
      [DesignerBrowsable(false)] public int Secret { get; set; }
      [DesignerBrowsable(true)] public int Shown { get; set; }
      public int ReadOnly => 1;
      public int InitOnly { get; init; }
      public Func<int>? Callback { get; set; }
      public int PrivateSetter { get; private set; }
      public static int Shared { get; set; }
      public int this[int i] { get => i; set { } }
      public int @event { get; set; }
      internal int Internal { get; set; }
      [Obsolete("use Value")] public int Old { get; set; }
      [Obsolete("gone", true)] public int Gone { get; set; }
      [Obsolete] public event EventHandler? Retired;

      /// <summary>Raised when the needle moves.</summary>
      [DesignerCategory("Action")]
      public event EventHandler<ValueEventArgs>? Moved;
      [DesignerBrowsable(false)] public event EventHandler? Hidden;
      public static event EventHandler? StaticEvent;
    }

    public sealed class ValueEventArgs : EventArgs;

    [DesignerCategory("Gauges")]
    [DesignerIcon("Table")]
    public sealed class BigGauge : Gauge {
      [DesignerBrowsable(false)] public new int Value { get; set; }
    }

    public class BaseWidget : OwnerDrawnControl {
      /// <summary>How dark.</summary>
      [DesignerCategory("Look")] public virtual int Shade { get; set; }
    }

    public class DerivedWidget : BaseWidget {
      /// <inheritdoc/>
      public override int Shade { get; set; }
    }

    public class HiddenOverride : BaseWidget {
      [DesignerBrowsable(false)] public override int Shade { get; set; }
    }

    [DesignerBrowsable(false)] public class Unlisted : OwnerDrawnControl;
    public sealed class Ticker : Component { public int Every { get; set; } = 100; }
    public abstract class AbstractGauge : OwnerDrawnControl;
    internal class InternalGauge : OwnerDrawnControl;
    public class NeedsArgs : OwnerDrawnControl { public NeedsArgs(int x) { } }
    public class PrivateCtor : OwnerDrawnControl { private PrivateCtor() { } }
    public class ProtectedCtor : OwnerDrawnControl { protected ProtectedCtor() { } }
    public class Generic<T> : OwnerDrawnControl;
    public static class Holder { public class Nested : OwnerDrawnControl; }
    internal static class Hider { public class NestedInInternal : OwnerDrawnControl; }
    public class NotAControl { public int Value { get; set; } }
    [Obsolete] public class Legacy : OwnerDrawnControl;
    public enum Mood { Calm, Angry }
    internal enum Secret { A }
    """;

  private static readonly CSharpParseOptions _ParseOptions = new(LanguageVersion.Preview, DocumentationMode.Diagnose);
  private static ImmutableArray<MetadataReference>? _references;
  private static GeneratorRun? _sample;
  private static DesignerCatalog? _catalog;

  private sealed record GeneratorRun(Compilation Output, ImmutableArray<Diagnostic> Diagnostics, string Source);

  private static GeneratorRun SampleRun => _sample ??= Run(Sample);

  private static DesignerCatalog SampleCatalog => _catalog ??= Load(SampleRun.Output, "Samples.SampleCatalog");

  private static DesignerTypeInfo Type(string name) => SampleCatalog.Find(name) ?? throw new AssertionException(name + " is not catalogued");

  // --- Which types ---------------------------------------------------------------------------------

  [Test]
  public void Given_TheSample_When_Generated_Then_ItCompilesCleanly() {
    // Errors anywhere, and warnings in the generated file (an obsolete member would put one there).
    var errors = SampleRun.Output.GetDiagnostics()
      .Where(d => d.Severity == DiagnosticSeverity.Error
                  || d.Severity == DiagnosticSeverity.Warning && d.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true)
      .ToList();
    Assert.Multiple(() => {
      Assert.That(SampleRun.Diagnostics, Is.Empty);
      Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors));
    });
  }

  [Test]
  public void Given_TheSample_When_Catalogued_Then_ExactlyTheDesignableTypesAreListed()
    => Assert.That(SampleCatalog.Types.Select(t => t.FullName), Is.EqualTo(new[] {
      "Samples.BaseWidget", "Samples.BigGauge", "Samples.DerivedWidget", "Samples.Gauge", "Samples.HiddenOverride",
      "Samples.Holder.Nested", "Samples.Ticker", "Samples.Unlisted",
    }));

  [Test]
  public void Given_Parts_When_Catalogued_Then_TheyAndTheirHoldersAreListedWithTypedAccess() {
    var run = Run("""
      using System;
      using System.Collections.Generic;
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;

      namespace Samples;

      [GenerateDesignerCatalog(Parts = [typeof(Piece)])]
      public static partial class PartCatalog;

      public abstract class Piece { public string Name { get; set; } = ""; public object? Tag { get; set; } }
      public sealed class Axis : Piece { [DesignerBrowsable(false)] public int Length { get; set; } internal Axis() { } }
      public class Row : Piece { public Axis Axis { get; } = new(); [Obsolete] public int Old { get; set; } }
      internal sealed class Hidden : Row;
      public sealed class Plot : OwnerDrawnControl { public List<Row> Rows { get; } = []; public List<string> Names { get; } = []; }
      public sealed class Plain : OwnerDrawnControl;
      """);
    var catalog = Load(run.Output, "Samples.PartCatalog");
    var plot = catalog.Find("Plot")!.CreateInstance();
    var rows = catalog.FindPart(plot.GetType())!.FindMember("Rows")!;
    var row = catalog.FindPart("global::Samples.Row")!;
    var added = row.Factory!();
    rows.Add!(rows.GetValue(plot)!, added);
    var axis = catalog.FindPart("Axis")!;
    axis.FindProperty("Length")!.SetValue(row.FindMember("Axis")!.GetValue(added)!, 5);

    Assert.Multiple(() => {
      Assert.That(run.Diagnostics, Is.Empty);
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
      Assert.That(catalog.Parts.Select(p => p.Name), Is.EqualTo(new[] { "Axis", "Plot", "Row" }));
      Assert.That(catalog.Types.Select(t => t.Name), Is.EqualTo(new[] { "Plain", "Plot" }), "parts are no toolbox items");
      Assert.That(axis.Factory, Is.Null, "no public constructor");
      Assert.That(rows.ElementType!.Name, Is.EqualTo("Row"));
      Assert.That(((System.Collections.ICollection)rows.GetValue(plot)!), Has.Count.EqualTo(1));
      Assert.That(axis.FindProperty("Length")!.GetValue(row.FindMember("Axis")!.GetValue(added)!), Is.EqualTo(5));
      Assert.That(row.FindProperty("Name"), Is.Not.Null);
      Assert.That(row.FindProperty("Old"), Is.Null);
      Assert.That(DesignerCatalog.Combine(SampleCatalog, catalog).Parts, Has.Count.EqualTo(3));
    });
  }

  [Test]
  public void Given_ADefaultEvent_When_Catalogued_Then_TheTypeAndItsDerivedTypesNameIt()
    => Assert.That((Type("Gauge").DefaultEvent, Type("BigGauge").DefaultEvent, Type("BaseWidget").DefaultEvent), Is.EqualTo(("Moved", "Moved", (string?)null)));

  [TestCase("InternalGauge", TestName = "an internal type is not in the toolbox")]
  [TestCase("NestedInInternal", TestName = "a public type nested in an internal one is not in the toolbox")]
  [TestCase("AbstractGauge", TestName = "an abstract type is not in the toolbox")]
  [TestCase("NeedsArgs", TestName = "a type without a parameterless constructor is not in the toolbox")]
  [TestCase("PrivateCtor", TestName = "a private parameterless constructor does not count")]
  [TestCase("ProtectedCtor", TestName = "a protected parameterless constructor does not count")]
  [TestCase("Generic", TestName = "a generic type is not in the toolbox")]
  [TestCase("NotAControl", TestName = "a plain class is not in the toolbox")]
  [TestCase("ValueEventArgs", TestName = "event arguments are not in the toolbox")]
  [TestCase("Legacy", TestName = "an obsolete type is not in the toolbox")]
  public void Given_ATypeTheDesignerCannotPlace_When_Catalogued_Then_ItIsAbsent(string name)
    => Assert.That(SampleCatalog.Find(name), Is.Null);

  [Test]
  public void Given_DesignerBrowsableFalseOnAType_When_Catalogued_Then_ItIsKnownButNotInTheToolbox() {
    var unlisted = Type("Unlisted");
    Assert.Multiple(() => {
      Assert.That(unlisted.IsToolboxItem, Is.False);
      Assert.That(SampleCatalog.Toolbox, Does.Not.Contain(unlisted));
      Assert.That(SampleCatalog.Toolbox, Does.Contain(Type("Gauge")));
    });
  }

  [Test]
  public void Given_Categories_When_Catalogued_Then_TheToolboxGroupsFollowThem() {
    Assert.Multiple(() => {
      Assert.That(Type("Gauge").Category, Is.EqualTo("Controls"));
      Assert.That(Type("BigGauge").Category, Is.EqualTo("Gauges"));
      Assert.That(Type("Ticker").Category, Is.EqualTo("Components"));
      Assert.That(Type("Gauge").IconKey, Is.EqualTo("Gauge"));
      Assert.That(Type("BigGauge").IconKey, Is.EqualTo("Table"), "[DesignerIcon] names the key");
    });
  }

  [Test]
  public void Given_TheFactory_When_Called_Then_ItCreatesTheType()
    => Assert.That(Type("Gauge").CreateInstance().GetType().FullName, Is.EqualTo("Samples.Gauge"));

  // --- Which members -------------------------------------------------------------------------------

  [TestCase("Value")]
  [TestCase("Limit")]
  [TestCase("Shown", TestName = "[DesignerBrowsable(true)] is the same as none")]
  [TestCase("event", TestName = "a keyword-named property")]
  [TestCase("Text", TestName = "an inherited toolkit property")]
  public void Given_ASettablePublicProperty_When_Catalogued_Then_ItIsListed(string name)
    => Assert.That(Type("Gauge").FindProperty(name), Is.Not.Null);

  [TestCase("Secret", TestName = "[DesignerBrowsable(false)] hides the property")]
  [TestCase("ReadOnly", TestName = "a read-only property is not listed")]
  [TestCase("InitOnly", TestName = "an init-only property is not listed")]
  [TestCase("Callback", TestName = "a delegate-typed property is not listed")]
  [TestCase("PrivateSetter", TestName = "a property with a private setter is not listed")]
  [TestCase("Shared", TestName = "a static property is not listed")]
  [TestCase("Item", TestName = "an indexer is not listed")]
  [TestCase("Internal", TestName = "an internal property is not listed")]
  [TestCase("Old", TestName = "an obsolete property is not listed")]
  [TestCase("Gone", TestName = "an obsolete-as-error property is not listed (the generated file still compiles)")]
  public void Given_APropertyTheDesignerCannotWrite_When_Catalogued_Then_ItIsAbsent(string name)
    => Assert.That(Type("Gauge").FindProperty(name), Is.Null);

  [Test]
  public void Given_AHidingRedeclaration_When_Catalogued_Then_TheBasePropertyDoesNotComeBack() {
    Assert.Multiple(() => {
      Assert.That(Type("BigGauge").FindProperty("Value"), Is.Null);
      Assert.That(Type("BigGauge").FindProperty("Limit"), Is.Not.Null, "everything else is inherited");
    });
  }

  [Test]
  public void Given_AnOverride_When_Catalogued_Then_ItInheritsCategoryAndDescriptionUnlessItHides() {
    var derived = Type("DerivedWidget").FindProperty("Shade");
    Assert.That(derived, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(derived!.Category, Is.EqualTo("Look"));
      Assert.That(derived.Description, Is.EqualTo("How dark."));
      Assert.That(Type("HiddenOverride").FindProperty("Shade"), Is.Null);
    });
  }

  [Test]
  public void Given_TheXmlSummary_When_Catalogued_Then_ItIsThePlainTextDescription() {
    var value = Type("Gauge").FindProperty("Value")!;
    Assert.Multiple(() => {
      Assert.That(value.Description, Is.EqualTo("The needle position, see Limit and null."));
      Assert.That(value.Category, Is.EqualTo("Behavior"));
      Assert.That(Type("Gauge").FindProperty("Limit")!.Description, Is.Null, "no comment, no description");
      Assert.That(Type("Gauge").FindProperty("Limit")!.Category, Is.EqualTo("Misc"));
    });
  }

  [Test]
  public void Given_Events_When_Catalogued_Then_BrowsableInstanceEventsAreListedWithTheirSignature() {
    var gauge = Type("Gauge");
    var moved = gauge.FindEvent("Moved");
    Assert.That(moved, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(moved!.ArgumentsTypeName, Is.EqualTo("Samples.ValueEventArgs"));
      Assert.That(moved.HandlerType.Name, Is.EqualTo("EventHandler`1"));
      Assert.That(moved.Category, Is.EqualTo("Action"));
      Assert.That(moved.Description, Is.EqualTo("Raised when the needle moves."));
      Assert.That(gauge.FindEvent("Hidden"), Is.Null, "[DesignerBrowsable(false)]");
      Assert.That(gauge.FindEvent("StaticEvent"), Is.Null, "static");
      Assert.That(gauge.FindEvent("Retired"), Is.Null, "[Obsolete]");
      Assert.That(gauge.FindEvent("Click"), Is.Not.Null, "inherited");
      Assert.That(Type("Ticker").FindEvent("Disposed"), Is.Not.Null, "a component's events");
    });
  }

  // --- Defaults ------------------------------------------------------------------------------------

  [TestCase("Value", 3, TestName = "without the attribute, the default is a fresh instance's value")]
  [TestCase("Limit", 10, TestName = "[DesignerDefault] overrides the constructor's value")]
  [TestCase("Scale", 0d, TestName = "an int literal on a double property boxes a double")]
  [TestCase("Caption", null, TestName = "a null default on a reference property")]
  [TestCase("Preferred", DockStyle.Fill, TestName = "an enum default")]
  [TestCase("Optional", 2, TestName = "a default on a nullable value property")]
  public void Given_AProperty_When_ItsDefaultIsRead_Then_ItIsTheStatedOrConstructedOne(string name, object? expected) {
    var gauge = Type("Gauge");
    var value = gauge.GetDefaultValue(gauge.FindProperty(name)!);
    Assert.That(value, Is.EqualTo(expected));
    if (expected is not null)
      Assert.That(value!.GetType(), Is.EqualTo(expected.GetType()));
  }

  [Test]
  public void Given_AStatedDefault_When_AFreshInstanceDiffers_Then_ItIsSerialized() {
    var gauge = Type("Gauge");
    var instance = gauge.CreateInstance();
    Assert.Multiple(() => {
      Assert.That(gauge.ShouldSerialize(instance, gauge.FindProperty("Limit")!), Is.True, "7 is not the stated 10");
      Assert.That(gauge.ShouldSerialize(instance, gauge.FindProperty("Value")!), Is.False);
    });

    gauge.FindProperty("Limit")!.SetValue(instance, 10);
    Assert.That(gauge.ShouldSerialize(instance, gauge.FindProperty("Limit")!), Is.False);
  }

  [Test]
  public void Given_EnumTypes_When_Catalogued_Then_PublicAndUsedOnesAreKnown() {
    Assert.Multiple(() => {
      Assert.That(SampleCatalog.IsEnumType("Mood"), Is.True, "a public enum of the assembly");
      Assert.That(SampleCatalog.IsEnumType("DockStyle"), Is.True, "an enum a property uses");
      Assert.That(SampleCatalog.IsEnumType("Secret"), Is.False, "an internal enum");
      Assert.That(SampleCatalog.IsEnumType("Gauge"), Is.False);
    });
  }

  // --- No reflection -------------------------------------------------------------------------------

  [Test]
  public void Given_TheGeneratedSource_When_Bound_Then_NoReflectionApiIsUsed() {
    var tree = SampleRun.Output.SyntaxTrees.Single(t => t.FilePath.EndsWith("SampleCatalog.DesignerCatalog.g.cs", StringComparison.Ordinal));
    var model = SampleRun.Output.GetSemanticModel(tree);
    var used = new HashSet<string>(StringComparer.Ordinal);
    foreach (var node in tree.GetRoot().DescendantNodes())
      if (model.GetSymbolInfo(node).Symbol is { } symbol)
        used.Add(symbol.ContainingNamespace?.ToDisplayString() + "|" + symbol.ContainingType?.Name + "." + symbol.Name);

    Assert.That(used.Where(u => u.StartsWith("System.Reflection", StringComparison.Ordinal)
                                || u.Contains("|Activator.", StringComparison.Ordinal)
                                || u.Contains(".GetType", StringComparison.Ordinal)
                                || u.Contains("|Type.Get", StringComparison.Ordinal)
                                || u.Contains("|TypeDescriptor.", StringComparison.Ordinal)), Is.Empty);
  }

  // --- Misuse --------------------------------------------------------------------------------------

  [TestCase("[GenerateDesignerCatalog] public static class Plain;", TestName = "a non-partial target")]
  [TestCase("public static partial class Outer { [GenerateDesignerCatalog] public static partial class Inner; }", TestName = "a nested target")]
  public void Given_AnUnusableTarget_When_Generated_Then_NFG010IsReported(string declaration) {
    var run = Run("using Hawkynt.NativeForms.ComponentModel;\nnamespace Samples;\n" + declaration);
    Assert.That(run.Diagnostics.Select(d => d.Id), Is.EqualTo(new[] { "NFG010" }));
  }

  [Test]
  public void Given_ADefaultOfTheWrongType_When_Generated_Then_NFG011IsReportedAndTheFreshValueIsUsed() {
    var run = Run("""
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;
      namespace Samples;
      [GenerateDesignerCatalog] public static partial class C;
      public class Odd : OwnerDrawnControl {
        [DesignerDefault("ten")] public int Count { get; set; }
        [DesignerDefault(null)] public int Size2 { get; set; }
        [DesignerDefault(DockStyle.Fill)] public AnchorStyles Edge { get; set; }
      }
      """);

    Assert.Multiple(() => {
      Assert.That(run.Diagnostics.Select(d => d.Id), Is.EqualTo(new[] { "NFG011", "NFG011", "NFG011" }));
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    });
  }

  [Test]
  public void Given_ProvidePropertyAttributes_When_Generated_Then_EachGetSetPairIsAnExtender_AndAMissingPairIsNFG012() {
    var run = Run("""
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;
      using System.Collections.Generic;
      namespace Samples;
      [GenerateDesignerCatalog] public static partial class C;
      [DesignerProvideProperty("Hint", typeof(Control))]
      [DesignerProvideProperty("Level", typeof(Button))]
      [DesignerProvideProperty("Missing", typeof(Control))]
      public sealed class Hints : Component {
        private readonly Dictionary<Control, string> _hints = [];
        private readonly Dictionary<Control, int> _levels = [];
        public string GetHint(Control control) => _hints.GetValueOrDefault(control, "");
        /// <summary>The hint shown for the control.</summary>
        public void SetHint(Control control, string? hint) => _hints[control] = hint ?? "";
        public int GetLevel(Control control) => _levels.GetValueOrDefault(control, 3);
        public void SetLevel(Control control, int level) => _levels[control] = level;
        public string GetMissing(Control control) => "";
      }
      """);

    var hints = Load(run.Output, "Samples.C").Find("Hints")!;
    var hint = hints.FindExtender("Hint")!;
    var level = hints.FindExtender("Level")!;
    var provider = hints.CreateInstance();
    var button = new Button();
    hint.SetValue(provider, button, "Saves the file");
    Assert.Multiple(() => {
      Assert.That(run.Diagnostics.Select(d => d.Id), Is.EqualTo(new[] { "NFG012" }));
      Assert.That(hints.Extenders.Select(e => e.Name), Is.EqualTo(new[] { "Hint", "Level" }));
      Assert.That(hint.PropertyType, Is.EqualTo(typeof(string)));
      Assert.That(hint.SetMethod, Is.EqualTo("SetHint"));
      Assert.That(hint.Description, Is.EqualTo("The hint shown for the control."));
      Assert.That(hint.GetValue(provider, button), Is.EqualTo("Saves the file"), "the delegates call the pair");
      Assert.That(level.PropertyType, Is.EqualTo(typeof(int)));
      Assert.That(level.CanExtend(typeof(Button)), Is.True);
      Assert.That(level.CanExtend(typeof(Label)), Is.False, "the extendee type limits what gets the property");
      Assert.That(hints.GetExtenderDefault(level, ToolkitCatalog.Catalog.Find("Button")!), Is.EqualTo(3));
    });
  }

  [Test]
  public void Given_NamedAssemblies_When_Generated_Then_TheirTypesAreCataloguedInstead() {
    var run = Run("""
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;
      namespace Samples;
      [GenerateDesignerCatalog(typeof(Button), typeof(Label))] public static partial class C;
      public class Mine : OwnerDrawnControl;
      """);

    var catalog = Load(run.Output, "Samples.C");
    Assert.Multiple(() => {
      Assert.That(catalog.Find("Button"), Is.Not.Null);
      Assert.That(catalog.Find("Mine"), Is.Null, "the declaring assembly is catalogued only when no type is named");
      Assert.That(catalog.Types.Count, Is.EqualTo(ToolkitCatalog.Catalog.Types.Count(static t => !t.FullName.StartsWith("Hawkynt.NativeForms.Charting.", StringComparison.Ordinal) && !t.FullName.StartsWith("Hawkynt.NativeForms.Diagrams.", StringComparison.Ordinal))),
        "an assembly named twice is catalogued once (the toolkit's catalog names the chart and diagram packages as well)");
    });
  }

  [Test]
  public void Given_NoOptIn_When_Generated_Then_NothingIsEmitted() {
    var run = Run("namespace Samples; public static partial class Plain;");
    Assert.That(run.Output.SyntaxTrees.Count(), Is.EqualTo(1));
  }

  // --- Plumbing ------------------------------------------------------------------------------------

  private static GeneratorRun Run(string source) {
    var compilation = CSharpCompilation.Create(
        "Sample" + Guid.NewGuid().ToString("N"),
        [CSharpSyntaxTree.ParseText(source, _ParseOptions)],
        References(),
        new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    GeneratorDriver driver = CSharpGeneratorDriver.Create([new DesignerCatalogGenerator().AsSourceGenerator()], parseOptions: _ParseOptions);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
    var generated = output.SyntaxTrees.Skip(1).FirstOrDefault()?.ToString() ?? string.Empty;
    return new(output, diagnostics, generated);
  }

  private static ImmutableArray<MetadataReference> References() => _references ??= BuildReferences();

  private static ImmutableArray<MetadataReference> BuildReferences() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return [.. paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))];
  }

  /// <summary>Emits the compilation and reads its generated <c>Catalog</c>; the toolkit resolves from the test's own load context.</summary>
  private static DesignerCatalog Load(Compilation compilation, string typeName) {
    using var stream = new MemoryStream();
    var result = compilation.Emit(stream);
    Assert.That(result.Success, Is.True, string.Join(Environment.NewLine, result.Diagnostics));
    stream.Position = 0;
    var assembly = new AssemblyLoadContext(typeName + Guid.NewGuid().ToString("N"), isCollectible: true).LoadFromStream(stream);
    return (DesignerCatalog)assembly.GetType(typeName, throwOnError: true)!.GetProperty("Catalog")!.GetValue(null)!;
  }
}
