using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>The editable C# project after applying the WinForms mapping and fallback policy.</summary>
public sealed record WinFormsConversionResult(IReadOnlyDictionary<string, string> Files, IReadOnlyList<string> Forms, MigrationReport Report) {
  /// <summary>Whether a converted file uses a member of <see cref="WinFormsMapping.CompatPackage"/>, so the project needs a reference to it.</summary>
  public bool UsesCompat { get; init; }

  /// <summary>The third-party suites whose mapped types the converted files use (#473), so the project swaps their packages.</summary>
  public IReadOnlyList<WinFormsSuite> UsesSuites { get; init; } = [];

  /// <summary>The ported controls the code, or that of a project it references, takes from a package.</summary>
  internal IReadOnlyList<WinFormsPort> Ports { get; init; } = [];

  /// <summary>Whether a converted file uses a DataVisualization chart, so the project needs a reference to <see cref="WinFormsMapping.ChartingPackage"/>.</summary>
  public bool UsesCharting { get; init; }

  /// <summary>The packages the converted FrameworkExtensions charts and diagrams need (#557), or <see langword="null"/> where the project has none.</summary>
  internal IReadOnlyList<string>? FrameworkPackages { get; init; }
}

/// <summary>Converts C# source in memory. Uses reference assemblies as metadata without running project code.</summary>
public static class WinFormsConverter {
  internal const string DesignerSuffix = ".Designer.cs";
  /// <summary>The assembly name of the referenced projects' sources compiled for binding.</summary>
  internal const string ReferencedProjects = "ReferencedProjects";
  internal static readonly Lazy<MetadataReference[]> Platform = new(() => {
    var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
    return ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
      .Where(p => Path.GetDirectoryName(p) == runtime && File.Exists(p))
      .Distinct(ProjectImporter.Paths).Select(ProjectCatalog.Reference).ToArray();
  });

  /// <summary>
  /// Converts the C# sources, keyed by their project-relative paths. The optional reference directory
  /// contains the Windows Desktop reference pack's DLLs. Otherwise the installed SDK and NuGet caches
  /// are searched, with a reported syntactic fallback when no pack is installed. The mapping defaults to
  /// <see cref="WinFormsMapping.Default"/>; <see cref="WinFormsMappingSources"/> lays mapping files over it.
  /// <paramref name="implicitUsings"/> says the project turns on the SDK's
  /// implicit usings (<c>&lt;ImplicitUsings&gt;enable&lt;/ImplicitUsings&gt;</c>, every .NET 6+ template), which the
  /// converted code still relies on.
  /// </summary>
  public static WinFormsConversionResult Convert(IReadOnlyDictionary<string, string> sources,
      string? referenceDirectory = null, MigrationReport? report = null, CancellationToken cancellationToken = default, WinFormsMapping? mapping = null,
      bool implicitUsings = false)
    => Convert(sources, [], [], referenceDirectory, report, cancellationToken, mapping, implicitUsings: implicitUsings, formsUsing: implicitUsings);

  /// <summary>
  /// Converts the C# sources of one project. <paramref name="referenced"/> holds the original sources of the
  /// projects it references, so a type they declare binds as it did before the import;
  /// <paramref name="referencedConverted"/> the converted sources of those already converted, for the check.
  /// <paramref name="accessors"/> names the resource classes the build generates, <c>global::Namespace.Name</c>: no
  /// source declares them, and a name bound to one still has to be told from a toolkit type (<c>Strings</c>).
  /// <paramref name="project"/> is the project's path for report entries about it as a whole.
  /// <paramref name="formsUsing"/> says its project file imports <c>System.Windows.Forms</c> into every source.
  /// <paramref name="symbols"/> are the constants it is compiled with: code under <c>#if</c> is converted and checked by them.
  /// </summary>
  internal static WinFormsConversionResult Convert(IReadOnlyDictionary<string, string> sources, IReadOnlyCollection<string> referenced,
      IReadOnlyCollection<string> referencedConverted,
      string? referenceDirectory = null, MigrationReport? report = null, CancellationToken cancellationToken = default, WinFormsMapping? mapping = null,
      bool keepFrameworkFont = false, bool implicitUsings = false, GeneratorInputs? generated = null, IEnumerable<string>? accessors = null, string project = "",
      bool formsUsing = false, IEnumerable<string>? symbols = null) {
    ArgumentNullException.ThrowIfNull(sources);
    var own = (symbols ?? []).ToHashSet(StringComparer.Ordinal);
    report ??= new();
    var result = Build(own, report);
    // What these constants switch off, from a conversion with those that switch it on (#1145).
    if (ConditionalCode.Builds(sources, own, report, project, cancellationToken) is not { Count: > 0 } builds)
      return result;

    var others = builds.Select(b => (Build: b, Result: Build(b.Symbols, new()))).ToArray();
    var files = new Dictionary<string, string>(result.Files, ProjectImporter.Paths);
    foreach (var (file, text) in result.Files) {
      var texts = others.Where(o => o.Result.Files.ContainsKey(file)).Select(o => (o.Build, o.Result.Files[file])).ToArray();
      if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || texts.All(t => t.Item2 == text))
        continue;
      if (ConditionalCode.Merge(text, own, texts, cancellationToken) is { } merged)
        files[file] = merged;
      else
        report.Add(new(file, 0, "#if", MigrationOutcome.NeedsAttention,
          $"Code compiled only with {string.Join(" or with ", builds.Select(b => b.Condition))} keeps its Windows Forms names: its conversion does not line up with the rest of the file. Port it by hand."));
    }

    var known = report.Items.ToHashSet();
    foreach (var (build, other) in others) {
      foreach (var entry in ConditionalCode.Entries(other.Report, known, build, own, sources, other.Files, cancellationToken))
        report.Add(entry);
      known.UnionWith(other.Report.Items);
    }
    return result with {
      Files = files,
      UsesCompat = result.UsesCompat || others.Any(o => o.Result.UsesCompat),
      UsesCharting = result.UsesCharting || others.Any(o => o.Result.UsesCharting),
      UsesSuites = [.. result.UsesSuites.Union(others.SelectMany(o => o.Result.UsesSuites))],
    };

    WinFormsConversionResult Build(IReadOnlyCollection<string> constants, MigrationReport entries)
      => ConvertBuild(sources, referenced, referencedConverted, referenceDirectory, entries, cancellationToken, mapping, keepFrameworkFont, implicitUsings, generated, accessors, project, formsUsing, constants);
  }

  /// <summary>Converts the sources as one build compiles them, with <paramref name="symbols"/> defined.</summary>
  private static WinFormsConversionResult ConvertBuild(IReadOnlyDictionary<string, string> sources, IReadOnlyCollection<string> referenced,
      IReadOnlyCollection<string> referencedConverted, string? referenceDirectory, MigrationReport report, CancellationToken cancellationToken, WinFormsMapping? mapping,
      bool keepFrameworkFont, bool implicitUsings, GeneratorInputs? generated, IEnumerable<string>? accessors, string project, bool formsUsing, IReadOnlyCollection<string> symbols) {
    var options = CSharpParseOptions.Default.WithPreprocessorSymbols(symbols);
    mapping ??= WinFormsMapping.Default;
    // A suite imported as source keeps its own types, here and in the projects that reference it (#1018).
    var declared = WinFormsThirdParty.Declared(sources.Where(s => s.Key.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Select(s => s.Value).Concat(referenced), cancellationToken);
    WinFormsThirdParty.ReportOwn(project, mapping, declared, report);
    var references = SourceReferences(referenceDirectory ?? LocateReferencePack(), report).ToList();
    var assumed = CSharpSyntaxTree.ParseText("global using System; global using System.Drawing; global using System.Windows.Forms;"
      + (implicitUsings ? ImportDiagnostics.SdkImplicitUsings.Replace("global using global::System;", "", StringComparison.Ordinal) : ""));
    // Its charts and diagrams get the toolkit's names first; from here on the code binds against those.
    var framework = FrameworkControls.AreUsed(declared, sources.Values.Concat(referenced));
    if (framework) {
      var converted = FrameworkControls.Convert(sources, referenced, references, assumed, options, report, cancellationToken);
      sources = converted.Files;
      referenced = [.. converted.Referenced, converted.Declarations];
    }
    // A suite the toolkit ports: its public API stands in for the package, so the code binds like that of a referenced project (#755).
    var ports = WinFormsPort.Used(mapping, declared, [.. sources.Values, .. referenced]);
    if (ports.Count > 0) {
      referenced = [.. referenced, .. ports.Select(p => p.Api)];
      declared.UnionWith(WinFormsThirdParty.Declared(ports.Select(p => p.Api), cancellationToken));
    }
    mapping = mapping.Without(declared);
    WinFormsThirdParty.Report(sources, mapping, declared, report);
    var files = new Dictionary<string, string>(sources, ProjectImporter.Paths);
    var forms = new List<string>();
    var controls = new HashSet<string>(ProjectImporter.Paths);

    // A single-file form (.NET 1.x) gets the .Designer.cs the designer reads and writes (#476).
    foreach (var (file, text) in sources.OrderBy(s => s.Key, StringComparer.Ordinal)) {
      cancellationToken.ThrowIfCancellationRequested();
      if (!file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || file.EndsWith(DesignerSuffix, StringComparison.OrdinalIgnoreCase))
        continue;
      var designerFile = LegacyDesignerCode.DesignerFileOf(file);
      if (files.Keys.Any(k => k.Equals(designerFile, StringComparison.OrdinalIgnoreCase)) || !LegacyDesignerCode.DeclaresInitializeComponent(text)
          || LegacyDesignerCode.Split(file, text, report) is not { } split)
        continue;
      files[file] = split.CodeBehind;
      files[designerFile] = split.Designer;
    }

    var keeps = WinFormsLegacy.Keep(files, referenced, report, formsUsing, cancellationToken, options);

    // After the split, so a single-file form counts as designed too.
    var designed = keepFrameworkFont ? DesignedTypes(files) : null;
    var inheritance = Inheritance(files);
    foreach (var file in files.Keys.Order(StringComparer.Ordinal).ToList()) {
      cancellationToken.ThrowIfCancellationRequested();
      var designer = files[file];
      if (!file.EndsWith(DesignerSuffix, StringComparison.OrdinalIgnoreCase) || !designer.Contains("InitializeComponent", StringComparison.Ordinal))
        continue;

      var codeFile = file[..^DesignerSuffix.Length] + ".cs";
      // A project written on Windows can spell the pair in different cases.
      if (!files.ContainsKey(codeFile) && sources.Keys.FirstOrDefault(k => k.Equals(codeFile, StringComparison.OrdinalIgnoreCase)) is { } partner)
        codeFile = partner;
      var code = files.GetValueOrDefault(codeFile, "");
      (designer, code) = LegacyDesignerCode.Normalize(file, LegacyDesignerCode.BreakLines(designer), codeFile, code, report);
      files[file] = designer;
      if (code.Length > 0)
        files[codeFile] = code;
      var model = DesignDocument.Parse(designer);
      var rootType = CodeBehind.RootType(code, model.Header) ?? model.RootType;
      if (!model.HasInitializeComponent)
        continue;
      if (model.HasErrors) {
        foreach (var error in model.Diagnostics.Where(d => d.IsError))
          report.Add(new(file, error.Line, error.Id, MigrationOutcome.NeedsAttention, error.Message));
        continue;
      }

      var inherited = inheritance.GetValueOrDefault(file);
      if (rootType == "UserControl" || inherited?.RootType == Forms + "UserControl")
        controls.Add(file);
      forms.Add(file);
      // The form's own defaults only where it derives from Form itself: a base class of the project's or a library's sets its own.
      var directBase = inherited is null && CodeBehind.BaseTypeName(code, model.Header) is "Form" or "UserControl" ? rootType : null;
      var withDefaults = WinFormsDefaults.Apply(file, designer, mapping, report, directBase);
      var fallback = WinFormsFallbacks.Apply(file, withDefaults, codeFile, code, mapping, report, inherited, keeps.Grids ? WinFormsLegacy.KeptTypes : null);
      files[file] = fallback.Designer;
      if (fallback.CodeBehind.Length > 0)
        files[codeFile] = fallback.CodeBehind;
      if (designed is not null && rootType != "UserControl" && KeepFrameworkFont(file, files[file], files.GetValueOrDefault(codeFile, ""), designed, report) is { } kept)
        files[file] = kept;
    }

    var removedBars = files.Select(f => (f.Key, Bars: WinFormsRewriter.RemovedBarsOf(f.Value, options))).Where(f => f.Bars.Count > 0).ToDictionary(f => f.Key, f => f.Bars, ProjectImporter.Paths);
    var legacyCompat = WinFormsLegacy.Apply(files, report, keeps, formsUsing, cancellationToken, options);
    var lateBound = files.Values.Any(ComparesLateBound);
    if (lateBound)
      references.Add(ImportDiagnostics.Compat);
    var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Value, options, f.Key, cancellationToken: cancellationToken)).ToArray();
    if (referenced.Count > 0)
      references.Add(CSharpCompilation.Create(ReferencedProjects,
        [.. referenced.Select(code => CSharpSyntaxTree.ParseText(code, cancellationToken: cancellationToken)), assumed],
        references, new(OutputKind.DynamicallyLinkedLibrary)).ToMetadataReference());
    var original = CSharpCompilation.Create("BeforeImport", [.. trees, assumed, .. (accessors ?? []).Select(Declaration), .. keeps.Grids || keeps.Panels ? [CSharpSyntaxTree.ParseText(WinFormsLegacy.Shape(keeps), cancellationToken: cancellationToken)] : Array.Empty<SyntaxTree>()], references, new(OutputKind.DynamicallyLinkedLibrary));
    var clashes = new HashSet<string>(StringComparer.Ordinal);
    var formSet = new HashSet<string>(forms, ProjectImporter.Paths);
    var usesCompat = lateBound || keeps.Grids || keeps.Panels;
    var described = WinFormsRewriter.DescribedTypes(original, trees, report);
    var lists = WinFormsRewriter.ListBindings(original, trees, report);
    var planned = WinFormsRewriter.Plan(original, trees, formSet);
    var suites = new List<WinFormsSuite>();
    var charting = !WinFormsRewriter.DeclaresChart(declared) && trees.Any(t => t.GetText(cancellationToken).ToString().Contains(WinFormsRewriter.ChartingMarker, StringComparison.Ordinal));
    var drawing = new Dictionary<string, List<string>>(ProjectImporter.Paths);
    var drawingItems = new Dictionary<string, Dictionary<string, List<MigrationItem>>>(ProjectImporter.Paths);
    foreach (var tree in trees) {
      cancellationToken.ThrowIfCancellationRequested();
      var rewriter = new WinFormsRewriter(original.GetSemanticModel(tree), report, formSet.Contains(tree.FilePath), controls.Contains(tree.FilePath), mapping) {
        Described = described,
        Clashes = clashes,
        Lists = lists,
        Planned = planned,
        Charting = charting,
        LegacyCompat = legacyCompat.Contains(tree.FilePath),
        RemovedBars = removedBars.GetValueOrDefault(tree.FilePath) ?? [],
      };
      var rewritten = rewriter.Rewrite(tree.GetCompilationUnitRoot(cancellationToken));
      usesCompat |= rewriter.UsesCompat;
      foreach (var suite in rewriter.UsedSuites)
        if (!suites.Contains(suite))
          suites.Add(suite);
      if (rewriter.DrawingMethods.Count > 0) {
        drawing[tree.FilePath] = rewriter.DrawingMethods;
        drawingItems[tree.FilePath] = rewriter.DrawingItems;
      }
      var before = files[tree.FilePath];
      if (rewritten != before)
        files[tree.FilePath] = rewritten.ReplaceLineEndings(before.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n");
    }

    var unparsed = sources.Where(s => CSharpSyntaxTree.ParseText(s.Value, options, cancellationToken: cancellationToken).GetDiagnostics(cancellationToken).Any(d => d.Severity == DiagnosticSeverity.Error))
      .Select(s => s.Key).ToHashSet(ProjectImporter.Paths);
    ImportDiagnostics.Check(files, Platform.Value, report, cancellationToken, unparsed, referencedConverted, drawing, implicitUsings, generated,
      [.. ports.Select(p => p.Reference), .. framework ? FrameworkControls.References : []], options);
    // A method kept whole: what the conversion did inside it no longer happens.
    foreach (var (file, methods) in drawingItems)
      foreach (var (method, items) in methods)
        if (!drawing[file].Contains(method))
          report.Remove(items);
    // Converted drawing needs the package only where it is compiled, not where it ended up kept under #if.
    usesCompat |= files.Values.Any(UsesDrawingShim);
    var packages = framework ? FrameworkControls.PackagesUsed(files.Values) : null;
    return new(files, forms, report) {
      UsesCompat = usesCompat || framework && files.Values.Any(FrameworkControls.UsesCompat), UsesSuites = suites, UsesCharting = charting, Ports = ports, FrameworkPackages = packages,
    };

    static SyntaxTree Declaration(string type) {
      var name = type.Replace("global::", "", StringComparison.Ordinal);
      var dot = name.LastIndexOf('.');
      return CSharpSyntaxTree.ParseText($"namespace {name[..dot]} {{ internal static partial class {name[(dot + 1)..]} {{ }} }}");
    }
  }

  /// <summary>Whether code converted from Visual Basic compares an <c>Object</c> through the compatibility package.</summary>
  internal static bool ComparesLateBound(string text) => text.Contains("using " + VisualBasic.VbSemanticRepair.LateBoundNamespace + ";", StringComparison.Ordinal);

  private static bool UsesDrawingShim(string text) {
    const string prefix = "global::" + GdiPlusMapping.ShimNamespace + ".";
    return text.Contains(prefix, StringComparison.Ordinal) && CSharpSyntaxTree.ParseText(text).GetRoot().DescendantNodes()
      .Any(n => n is QualifiedNameSyntax or MemberAccessExpressionSyntax && n.ToString().StartsWith(prefix, StringComparison.Ordinal));
  }

  /// <summary>The font every form of a .NET Framework project was designed and run in: its default there.</summary>
  internal const string FrameworkDefaultFont = "new System.Drawing.Font(\"Microsoft Sans Serif\", 8.25F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)))";

  /// <summary>
  /// A form of a .NET Framework project that relies on the default font gets it written out, as
  /// Microsoft's own migration advice does with <c>Application.SetDefaultFont</c>: its
  /// <c>AutoScaleDimensions</c> were measured in that font, and only the same font scales by 1.
  /// A form on a third-party base (<c>MetroForm</c>, <c>DockContent</c>) gets it as well: that base ran in
  /// the same default. A form derived from another designed type of the project and a user control
  /// inherit it from the form they derive from or sit on.
  /// </summary>
  private static string? KeepFrameworkFont(string file, string designer, string code, HashSet<string> designed, MigrationReport report) {
    var doc = DesignDocument.Parse(designer);
    if (doc.HasErrors || !doc.HasInitializeComponent)
      return null;

    var baseType = CodeBehind.BaseTypeName(code, doc.Header)
      ?? (doc.Header.BaseType.Length > 0 ? CodeBehind.SimpleTypeName(doc.Header.BaseType) : null);
    if (baseType is null || designed.Contains(baseType) || doc.Statements.Any(s => s.Kind is DesignStatementKind.Property or DesignStatementKind.Opaque && s.Target == DesignDocument.RootName && s.Member == "Font"))
      return null;

    doc.SetProperty(DesignDocument.RootName, "Font", new(DesignValueKind.Constructed, FrameworkDefaultFont));
    report.Add(new(file, 0, "Font", MigrationOutcome.Adjusted,
      "Kept Microsoft Sans Serif 8.25 pt, the .NET Framework default font the form was designed in, so AutoScaleMode.Font does not rescale it."));
    return doc.Write();
  }

  /// <summary>The names of the types the project's designer files design.</summary>
  private static HashSet<string> DesignedTypes(IReadOnlyDictionary<string, string> sources) {
    var names = new HashSet<string>(StringComparer.Ordinal);
    foreach (var (file, designer) in sources)
      if (file.EndsWith(DesignerSuffix, StringComparison.OrdinalIgnoreCase) && designer.Contains("InitializeComponent", StringComparison.Ordinal))
        names.Add(DesignDocument.Parse(designer).Header.Name);

    return names;
  }

  private const string Forms = "System.Windows.Forms.";

  private sealed record Designed(string File, string Name, string FullName, string? Base, IReadOnlyList<(string Name, string Type, bool Reachable)> Fields);

  /// <summary>
  /// The forms and user controls of the project that derive from another one of them (EditForm : BaseForm), by
  /// designer file: the WinForms type the chain ends in and the bases' designer fields they can reach. A derived
  /// designer file only sets inherited controls (this.okButton.Text = …); their types come from the base's file.
  /// </summary>
  private static Dictionary<string, WinFormsInheritance> Inheritance(IReadOnlyDictionary<string, string> sources) {
    List<Designed> designed = [];
    foreach (var (file, text) in sources) {
      if (!file.EndsWith(DesignerSuffix, StringComparison.OrdinalIgnoreCase) || !text.Contains("InitializeComponent", StringComparison.Ordinal))
        continue;
      var type = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
        .FirstOrDefault(c => c.Members.OfType<MethodDeclarationSyntax>().Any(m => m.Identifier.ValueText == "InitializeComponent"));
      if (type is null)
        continue;
      var ns = string.Join('.', type.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(n => n.Name.ToString()));
      var code = sources.GetValueOrDefault(file[..^DesignerSuffix.Length] + ".cs", "");
      var baseType = type.BaseList?.Types.FirstOrDefault()?.Type
        ?? CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
          .FirstOrDefault(c => c.Identifier.ValueText == type.Identifier.ValueText && c.BaseList is not null)?.BaseList!.Types[0].Type;
      var fields = type.Members.OfType<FieldDeclarationSyntax>().SelectMany(f => f.Declaration.Variables.Select(v => (
        v.Identifier.ValueText, f.Declaration.Type.ToString().Replace("global::", "", StringComparison.Ordinal),
        f.Modifiers.Any(m => m.Kind() is SyntaxKind.ProtectedKeyword or SyntaxKind.InternalKeyword or SyntaxKind.PublicKeyword)))).ToList();
      designed.Add(new(file, type.Identifier.ValueText, ns.Length == 0 ? type.Identifier.ValueText : ns + "." + type.Identifier.ValueText,
        baseType?.ToString().Replace("global::", "", StringComparison.Ordinal), fields));
    }

    Designed? Find(Designed of, string name)
      => designed.FirstOrDefault(d => d != of && d.FullName == name) ?? designed.FirstOrDefault(d => d != of && (d.Name == name || d.FullName.EndsWith("." + name, StringComparison.Ordinal)));

    Dictionary<string, WinFormsInheritance> result = new(ProjectImporter.Paths);
    foreach (var type in designed) {
      if (type.Base is not { } name || Find(type, name) is null)
        continue;
      Dictionary<string, string> fields = new(StringComparer.Ordinal);
      var current = type;
      var root = Forms + "Form";
      for (var depth = 0; depth < 16 && current.Base is { } next; ++depth) {
        if (Find(current, next) is not { } parent) {
          var simple = next[(next.LastIndexOf('.') + 1)..];
          root = simple is "Form" or "UserControl" ? Forms + simple : next;
          break;
        }
        foreach (var (field, fieldType, reachable) in parent.Fields)
          if (reachable)
            fields.TryAdd(field, fieldType);
        current = parent;
      }
      result[type.File] = new(root, fields);
    }
    return result;
  }

  internal static IEnumerable<MetadataReference> SourceReferences(string? directory, MigrationReport report) {
    if (directory is null || !File.Exists(Path.Combine(directory, "System.Windows.Forms.dll"))) {
      report.Add(new("", 0, "Microsoft.WindowsDesktop.App.Ref", MigrationOutcome.NeedsAttention,
        "Windows Desktop reference pack not found. Unresolved WinForms names use the syntax mapping. Check aliases and custom types."));
      return Platform.Value;
    }

    var refs = Directory.GetFiles(directory, "*.dll");
    var names = refs.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return Platform.Value.Where(r => !names.Contains(Path.GetFileName(r.Display))).Concat(refs.Select(ProjectCatalog.Reference));
  }

  /// <summary>The runtime and, when installed, the Windows Desktop reference pack: what sources are bound against.</summary>
  internal static IEnumerable<MetadataReference> DesktopReferences() {
    var directory = LocateReferencePack();
    if (directory is null || !File.Exists(Path.Combine(directory, "System.Windows.Forms.dll")))
      return Platform.Value;
    var refs = Directory.GetFiles(directory, "*.dll");
    var names = refs.Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return Platform.Value.Where(r => !names.Contains(Path.GetFileName(r.Display))).Concat(refs.Select(ProjectCatalog.Reference));
  }

  internal static string? LocateReferencePack() {
    var cache = Environment.GetEnvironmentVariable("NUGET_PACKAGES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
    var packs = new[] {
      Path.GetFullPath("../../../packs/Microsoft.WindowsDesktop.App.Ref", Path.GetDirectoryName(typeof(object).Assembly.Location)!),
      Path.Combine(cache, "microsoft.windowsdesktop.app.ref"),
    };
    return packs.Where(Directory.Exists).SelectMany(Directory.EnumerateDirectories)
      .Select(p => (Path: p, Version: Version.TryParse(Path.GetFileName(p), out var version) ? version : null))
      .Where(p => p.Version?.Major is >= 6 and <= 10).OrderByDescending(p => p.Version)
      .Select(p => Path.Combine(p.Path, "ref", $"net{p.Version!.Major}.0"))
      .FirstOrDefault(p => File.Exists(Path.Combine(p, "System.Windows.Forms.dll")));
  }
}

internal sealed partial class ProjectConversion {
  /// <summary>The project's <c>AdditionalFiles</c> as the build will see them, the converted <c>.resx</c> files among them.</summary>
  private IEnumerable<string> AdditionalFiles()
    => _xml.Descendants("AdditionalFiles").Concat(_items.Elements("AdditionalFiles"))
      .SelectMany(e => Include(e).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
      .Where(p => !p.Contains('*', StringComparison.Ordinal) && !p.Contains("$(", StringComparison.Ordinal))
      .Select(p => ProjectImporter.Resolve(_folder, p)).Distinct(ProjectImporter.Paths);

  private void ConvertWinForms(IEnumerable<string> files, List<string> forms, CancellationToken token) {
    var sources = new Dictionary<string, string>(ProjectImporter.Paths);
    var encodings = new Dictionary<string, Encoding>(ProjectImporter.Paths);
    foreach (var file in files.Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) {
      token.ThrowIfCancellationRequested();
      var relative = Path.GetRelativePath(_root, file);
      // Staging saved every source as UTF-8. One that no encoding decodes was reported there and stays as it is.
      try {
        using var reader = new StreamReader(file, SourceEncoding.Utf8, detectEncodingFromByteOrderMarks: true);
        sources[relative] = reader.ReadToEnd();
        encodings[relative] = reader.CurrentEncoding;
      } catch (DecoderFallbackException) {
      }
    }
    if (sources.Count == 0)
      return;

    var mapping = this.LoadMapping();
    var prepared = this.RewriteResources(sources, token);
    var own = sources.Keys.Select(f => Path.Combine(_root, f)).ToArray();
    var implicitUsings = _xml.Descendants("ImplicitUsings").Any(e => e.Value.Trim().ToLowerInvariant() is "enable" or "true");
    var result = WinFormsConverter.Convert(prepared, _solution?.Referenced(_project, own) ?? [], _solution?.ReferencedConverted(_project, own) ?? [],
      report: _report, cancellationToken: token, mapping: mapping, keepFrameworkFont: _netFramework, implicitUsings: implicitUsings,
      generated: GeneratorInputs.FromFiles(this.AdditionalFiles(), this.RootNamespace, _folder), accessors: _resourceManagers.Values, project: _project, formsUsing: _formsUsing, symbols: Symbols(_xml));
    this.SwapSuitePackages(mapping, result);
    if (result.Report.Items.Any(i => i.Item == "MetroForm" && i.Outcome == MigrationOutcome.Fallback && sources.ContainsKey(i.File))
        && !result.Files.Values.Any(t => t.Contains("MetroFramework.", StringComparison.Ordinal)))
      foreach (var package in _items.Elements("PackageReference").Concat(_xml.Descendants("PackageReference"))
                   .Where(p => Include(p) is "MetroFramework" or "MetroFramework.RunTime" or "MetroFramework.Design" or "MetroFramework.Fonts").ToList())
        this.Remove(package, "MetroForm replaced by NativeForms Form.");
    forms.AddRange(result.Forms);
    _usesCompat |= result.UsesCompat;
    _usesCharting |= result.UsesCharting;
    _frameworkPackages = result.FrameworkPackages;
    foreach (var (file, converted) in result.Files) {
      var text = converted;
      if (_formResources.TryGetValue(file, out var resources) && resources.Localizable) {
        var doc = DesignDocument.Parse(converted);
        if (!doc.HasErrors && doc.SetAppliesCultureResources(true))
          text = doc.Write();
      }
      if (sources.GetValueOrDefault(file) != text)
        File.WriteAllText(Path.Combine(_root, file), text, encodings.GetValueOrDefault(file, new UTF8Encoding(false)));
    }
    this.AddBehavior(result.Files.Values);
  }
}
