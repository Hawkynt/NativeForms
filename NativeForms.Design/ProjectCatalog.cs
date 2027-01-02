using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Xml.Linq;
using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The design-time catalog of a project's own controls and components, read with Roslyn from its sources,
/// the sources of the projects it references and the assemblies its restored packages compile against.
/// Nothing is loaded or instantiated: each type is replayed onto its nearest toolkit base, so the
/// designer shows a <c>Gauge : Panel</c> as a <c>Panel</c> with the <c>Gauge</c>'s own properties in the grid.
/// </summary>
/// <remarks>
/// <para>
/// Listed, as the generator does it (<see cref="GenerateDesignerCatalogAttribute"/>): every public,
/// non-abstract, non-generic, non-obsolete <c>Control</c> or <c>Component</c> outside the toolkit with a
/// public parameterless constructor. <c>[DesignerBrowsable(false)]</c> keeps a type out of the toolbox,
/// <c>[DesignerCategory]</c> names its toolbox group; without one the group is the assembly's name, or
/// <c>Project</c> for a user control with a <c>.Designer.cs</c>: <see cref="Read"/> also returns those files,
/// so a <see cref="DesignScene"/> shows such a user control with its own design.
/// </para>
/// <para>
/// The type's own browsable properties (public getter and setter) and events come first, then those of
/// its toolkit base. Its own properties have no effect on the stand-in; their values live beside it, so
/// the grid shows and edits them and the file keeps them. A type whose nearest toolkit base is not
/// designable itself (<c>OwnerDrawnControl</c>) stands in as a <c>Panel</c>, a non-visual one as a plain
/// component in the tray.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var catalog = DesignerCatalog.Combine(ToolkitCatalog.Catalog, ProjectCatalog.Load("App/App.csproj"));
/// </code>
/// </example>
public static class ProjectCatalog {
  /// <summary>The toolbox group of a project's user controls that have a designer file.</summary>
  public const string UserControlCategory = "Project";

  private const string ToolkitAssembly = "Hawkynt.NativeForms";
  // The chart and diagram packages are catalogued with the toolkit (ToolkitCatalog), so a project referencing them does not list them again.
  private const string ChartingAssembly = "Hawkynt.NativeForms.Charting";
  private const string DiagramsAssembly = "Hawkynt.NativeForms.Diagrams";
  private const string UserControlType = "Hawkynt.NativeForms.UserControl";
  private const string ControlType = "Hawkynt.NativeForms.Control";
  private const string ComponentType = "Hawkynt.NativeForms.ComponentModel.Component";
  private const string BrowsableAttribute = "Hawkynt.NativeForms.ComponentModel.DesignerBrowsableAttribute";
  private const string CategoryAttribute = "Hawkynt.NativeForms.ComponentModel.DesignerCategoryAttribute";
  private const string DefaultAttribute = "Hawkynt.NativeForms.ComponentModel.DesignerDefaultAttribute";
  private const string IconAttribute = "Hawkynt.NativeForms.ComponentModel.DesignerIconAttribute";
  private const string DefaultEventAttribute = "Hawkynt.NativeForms.ComponentModel.DesignerDefaultEventAttribute";
  private static readonly HashSet<string> _SkippedFolders = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj", ".git", ".vs", "node_modules" };

  /// <summary>Reads the catalog of a project; see the type's remarks for what it lists.</summary>
  /// <param name="projectPath">The <c>.csproj</c>.</param>
  /// <param name="toolkit">The toolkit's catalog the types are replayed onto; <see langword="null"/> means <see cref="ToolkitCatalog.Catalog"/>.</param>
  /// <param name="references">Assemblies to compile against besides the platform's and the toolkit's (a test passes a library here); <see langword="null"/> for none.</param>
  /// <returns>The catalog; empty when the project has no such types.</returns>
  /// <exception cref="FileNotFoundException">The project does not exist.</exception>
  public static DesignerCatalog Load(string projectPath, DesignerCatalog? toolkit = null, IEnumerable<string>? references = null)
    => Read(projectPath, toolkit, references).Catalog;

  /// <summary>Reads the catalog of a project and the designer files of its user controls.</summary>
  /// <param name="projectPath">The <c>.csproj</c>.</param>
  /// <param name="toolkit">The toolkit's catalog the types are replayed onto; <see langword="null"/> means <see cref="ToolkitCatalog.Catalog"/>.</param>
  /// <param name="references">Assemblies to compile against besides the platform's and the toolkit's; <see langword="null"/> for none.</param>
  /// <returns>The catalog, and the <c>.Designer.cs</c> of each listed user control by its full type name (for <see cref="DesignUserControls"/>).</returns>
  /// <exception cref="FileNotFoundException">The project does not exist.</exception>
  public static ProjectCatalogContents Read(string projectPath, DesignerCatalog? toolkit = null, IEnumerable<string>? references = null) {
    ArgumentException.ThrowIfNullOrEmpty(projectPath);
    var full = Path.GetFullPath(projectPath);
    if (!File.Exists(full))
      throw new FileNotFoundException($"The project '{projectPath}' does not exist.", full);

    toolkit ??= ToolkitCatalog.Catalog;
    var metadata = PlatformReferences(full, references);
    var compilations = new Dictionary<string, CSharpCompilation>(StringComparer.OrdinalIgnoreCase);
    var main = Compile(full, metadata, compilations, []);

    var builder = new Builder(toolkit, [.. compilations.Values]);
    foreach (var compilation in compilations.Values)
      builder.AddAssembly(compilation.Assembly);
    foreach (var reference in main.References)
      if (main.GetAssemblyOrModuleSymbol(reference) is IAssemblySymbol assembly && builder.IsLibrary(assembly))
        builder.AddAssembly(assembly);

    return new(builder.Build(), builder.UserControlFiles);
  }

  /// <summary>The sources of a project: every <c>.cs</c> below its folder, skipping <c>bin</c>, <c>obj</c> and folders of other projects.</summary>
  internal static List<string> Sources(string projectPath) {
    var folder = Path.GetDirectoryName(projectPath)!;
    List<string> files = [];
    void Walk(string dir, bool root) {
      string[] entries, subfolders;
      try {
        if (!root && Directory.GetFiles(dir, "*.csproj").Length > 0)
          return;
        entries = Directory.GetFiles(dir, "*.cs");
        subfolders = Directory.GetDirectories(dir);
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        return;
      }

      files.AddRange(entries);
      foreach (var sub in subfolders)
        if (!_SkippedFolders.Contains(Path.GetFileName(sub)))
          Walk(sub, false);
    }

    Walk(folder, true);
    files.Sort(StringComparer.Ordinal);
    return files;
  }

  /// <summary>
  /// The <c>AdditionalFiles</c> items a project file names (<c>Resources\Strings*.resx</c>): plain paths, and
  /// wildcards in the file name or a <c>**</c> folder segment; MSBuild properties are not evaluated.
  /// </summary>
  internal static List<string> AdditionalFiles(string projectPath) {
    var folder = Path.GetDirectoryName(projectPath)!;
    List<string> files = [];
    try {
      foreach (var item in XDocument.Load(projectPath).Root!.Descendants().Where(e => e.Name.LocalName == "AdditionalFiles"))
        foreach (var include in (item.Attribute("Include")?.Value ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
          if (!include.Contains('$') && !include.Contains('@') && !include.Contains('%'))
            files.AddRange(Expand(folder, include.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException) {
    }

    return [.. files.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    static IEnumerable<string> Expand(string folder, string include) {
      var full = Path.GetFullPath(Path.Combine(folder, include));
      var deep = full.IndexOf(Path.DirectorySeparatorChar + "**" + Path.DirectorySeparatorChar, StringComparison.Ordinal);
      var directory = deep >= 0 ? full[..deep] : Path.GetDirectoryName(full)!;
      var pattern = Path.GetFileName(full);
      if (deep < 0 && pattern.IndexOfAny(['*', '?']) < 0)
        return File.Exists(full) ? [full] : [];

      try {
        return Directory.Exists(directory) ? Directory.GetFiles(directory, pattern, deep >= 0 ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly) : [];
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
        return [];
      }
    }
  }

  private static CSharpCompilation Compile(string projectPath, List<MetadataReference> metadata, Dictionary<string, CSharpCompilation> done, HashSet<string> visiting) {
    if (done.TryGetValue(projectPath, out var existing))
      return existing;

    visiting.Add(projectPath);
    var project = ReadProject(projectPath);
    List<MetadataReference> references = [.. metadata];
    foreach (var referenced in project.ProjectReferences)
      if (File.Exists(referenced) && !visiting.Contains(referenced))
        references.Add(Compile(referenced, metadata, done, visiting).ToMetadataReference());
    foreach (var hint in project.HintPaths)
      if (File.Exists(hint))
        references.Add(MetadataReference.CreateFromFile(hint));

    var options = new CSharpParseOptions(LanguageVersion.Preview, DocumentationMode.Parse);
    List<SyntaxTree> trees = [];
    foreach (var file in Sources(projectPath))
      try {
        trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file));
      } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      }

    // The SDK's implicit usings; a project without them still compiles, the extra usings are harmless.
    trees.Add(CSharpSyntaxTree.ParseText("""
      global using global::System;
      global using global::System.Collections.Generic;
      global using global::System.IO;
      global using global::System.Linq;
      global using global::System.Threading;
      global using global::System.Threading.Tasks;
      """, options, "ImplicitUsings.g.cs"));

    var compilation = CSharpCompilation.Create(project.AssemblyName, trees, references,
      new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable, allowUnsafe: true));
    done[projectPath] = compilation;
    visiting.Remove(projectPath);
    return compilation;
  }

  private sealed record ProjectFile(string AssemblyName, List<string> ProjectReferences, List<string> HintPaths);

  private static ProjectFile ReadProject(string projectPath) {
    var folder = Path.GetDirectoryName(projectPath)!;
    var name = Path.GetFileNameWithoutExtension(projectPath);
    List<string> projects = [], hints = [];
    try {
      var root = XDocument.Load(projectPath).Root!;
      foreach (var e in root.Descendants()) {
        switch (e.Name.LocalName) {
          case "AssemblyName" when e.Value.Trim().Length > 0 && !e.Value.Contains('$'):
            name = e.Value.Trim();
            break;
          case "ProjectReference" when e.Attribute("Include")?.Value is { Length: > 0 } include:
            projects.Add(Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar))));
            break;
          case "HintPath" when e.Value.Trim().Length > 0:
            hints.Add(Path.GetFullPath(Path.Combine(folder, e.Value.Trim().Replace('\\', Path.DirectorySeparatorChar))));
            break;
        }
      }
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException) {
    }

    return new(name, projects, hints);
  }

  /// <summary>
  /// The platform's reference assemblies, the compile assets of the project's restored packages
  /// (<c>obj/project.assets.json</c>), the extra ones given, and the toolkit next to the designer when no
  /// package brought it.
  /// </summary>
  internal static List<MetadataReference> PlatformReferences(string? projectPath, IEnumerable<string>? extra) {
    var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var path in (projectPath is null ? [] : PackageAssets(projectPath)).Concat(extra ?? []))
      if (File.Exists(path))
        byName.TryAdd(Path.GetFileName(path), path);

    var platform = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
    // The ports and the compatibility package the importer checks against lie beside the designer too. A project has a
    // port only from its own packages, and the compatibility package once it names it, restored or not.
    var compat = projectPath is null || ReferencesPackage(projectPath, WinFormsMapping.CompatPackage);
    foreach (var path in platform.Where(p => Path.GetFileNameWithoutExtension(p) is var name
                 && !WinFormsPort.All.Any(port => port.Package == name) && (compat || name != WinFormsMapping.CompatPackage)))
      byName.TryAdd(Path.GetFileName(path), path);

    var toolkit = Path.Combine(AppContext.BaseDirectory, ToolkitAssembly + ".dll");
    if (File.Exists(toolkit))
      byName.TryAdd(Path.GetFileName(toolkit), toolkit);

    return [.. byName.Values.Select(Reference)];
  }

  private static bool ReferencesPackage(string projectPath, string package) {
    try {
      return XElement.Load(projectPath).Descendants().Any(e => e.Name.LocalName is "PackageReference" or "ProjectReference"
        && Path.GetFileName(((string?)e.Attribute("Include") ?? "").Replace('\\', '/')) is var name
        && (name.Equals(package, StringComparison.OrdinalIgnoreCase) || name.Equals(package + ".csproj", StringComparison.OrdinalIgnoreCase)));
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Xml.XmlException) {
      return false;
    }
  }

  /// <summary>A reference to an assembly, with its XML documentation when the file lies beside it (packages and reference packs ship one).</summary>
  internal static MetadataReference Reference(string path) {
    var xml = Path.ChangeExtension(path, ".xml");
    return MetadataReference.CreateFromFile(path, documentation: File.Exists(xml) ? XmlDocumentationProvider.CreateFromFile(xml) : null);
  }

  /// <summary>The compile assets of the first target in <c>obj/project.assets.json</c>, as full paths.</summary>
  internal static IEnumerable<string> PackageAssets(string projectPath) => ReadAssets(projectPath, analyzers: false);

  /// <summary>
  /// The C# analyzers and source generators of the packages in <c>obj/project.assets.json</c>
  /// (<c>analyzers/dotnet/cs/*.dll</c> and <c>analyzers/dotnet/*.dll</c>), as full paths.
  /// </summary>
  internal static IEnumerable<string> PackageAnalyzers(string projectPath) => ReadAssets(projectPath, analyzers: true);

  private static IEnumerable<string> ReadAssets(string projectPath, bool analyzers) {
    var assets = Path.Combine(Path.GetDirectoryName(projectPath)!, "obj", "project.assets.json");
    if (!File.Exists(assets))
      return [];

    try {
      using var json = JsonDocument.Parse(File.ReadAllText(assets));
      var root = json.RootElement;
      var folders = root.TryGetProperty("packageFolders", out var pf) ? pf.EnumerateObject().Select(p => p.Name).ToList() : [];
      if (!root.TryGetProperty("targets", out var targets) || !root.TryGetProperty("libraries", out var libraries))
        return [];

      List<string> result = [];
      foreach (var target in targets.EnumerateObject().Take(1))
        foreach (var library in target.Value.EnumerateObject()) {
          if (!library.Value.TryGetProperty("type", out var type) || type.GetString() != "package"
              || !libraries.TryGetProperty(library.Name, out var info) || !info.TryGetProperty("path", out var pathElement))
            continue;

          IEnumerable<string> names;
          if (analyzers)
            names = info.TryGetProperty("files", out var files)
              ? files.EnumerateArray().Select(f => f.GetString() ?? "").Where(IsCSharpAnalyzer)
              : [];
          else if (library.Value.TryGetProperty("compile", out var compile))
            names = compile.EnumerateObject().Select(a => a.Name).Where(n => !n.EndsWith("/_._", StringComparison.Ordinal));
          else
            continue;

          foreach (var name in names) {
            foreach (var folder in folders) {
              var candidate = Path.GetFullPath(Path.Combine(folder, pathElement.GetString()!, name));
              if (File.Exists(candidate)) {
                result.Add(candidate);
                break;
              }
            }
          }
        }

      return result;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) {
      return [];
    }

    static bool IsCSharpAnalyzer(string file) {
      if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".resources.dll", StringComparison.OrdinalIgnoreCase))
        return false;

      var slash = file.LastIndexOf('/');
      return slash > 0 && file[..slash] is "analyzers/dotnet/cs" or "analyzers/dotnet";
    }
  }

  /// <summary>A non-visual project type whose toolkit base is abstract stands in as this.</summary>
  internal sealed class StandInComponent : Component;

  /// <summary>Values of the properties a stand-in does not have, kept beside the instance.</summary>
  private static readonly ConditionalWeakTable<object, Dictionary<string, object?>> _Values = [];

  private sealed class Builder(DesignerCatalog toolkit, IReadOnlyList<CSharpCompilation> compilations) {
    private readonly List<DesignerTypeInfo> _types = [];
    private readonly List<string> _enums = [];
    private readonly Dictionary<string, Type> _knownTypes = KnownTypes(toolkit);
    private readonly Dictionary<string, Type> _knownHandlers = toolkit.Types.SelectMany(t => t.Events).Select(e => e.HandlerType)
      .Where(t => t.FullName is not null).DistinctBy(t => t.FullName).ToDictionary(t => t.FullName!, t => t);
    private readonly HashSet<IAssemblySymbol> _seen = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, string> _userControlFiles = new(StringComparer.Ordinal);

    /// <summary>The <c>.Designer.cs</c> of each listed user control, by full type name.</summary>
    public IReadOnlyDictionary<string, string> UserControlFiles => _userControlFiles;

    /// <summary>Whether a referenced assembly is a library that can hold controls: it references the toolkit and is not the toolkit.</summary>
    public bool IsLibrary(IAssemblySymbol assembly)
      => assembly.Name is not (ToolkitAssembly or ChartingAssembly or DiagramsAssembly) && assembly.Modules.Any(m => m.ReferencedAssemblies.Any(r => r.Name == ToolkitAssembly));

    public void AddAssembly(IAssemblySymbol assembly) {
      if (!_seen.Add(assembly) || assembly.Name is ToolkitAssembly or ChartingAssembly or DiagramsAssembly)
        return;

      foreach (var type in AllTypes(assembly.GlobalNamespace)) {
        if (type.TypeKind == TypeKind.Enum && IsPublic(type)) {
          _enums.Add(FullName(type));
          continue;
        }

        if (this.Describe(type, assembly) is { } info)
          _types.Add(info);
      }
    }

    public DesignerCatalog Build() => new(_types, _enums);

    private static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns) {
      foreach (var member in ns.GetMembers())
        if (member is INamespaceSymbol child) {
          foreach (var t in AllTypes(child))
            yield return t;
        } else if (member is INamedTypeSymbol type) {
          yield return type;
          foreach (var nested in Nested(type))
            yield return nested;
        }
    }

    private static IEnumerable<INamedTypeSymbol> Nested(INamedTypeSymbol type) {
      foreach (var nested in type.GetTypeMembers()) {
        yield return nested;
        foreach (var deeper in Nested(nested))
          yield return deeper;
      }
    }

    private static bool IsPublic(INamedTypeSymbol type) {
      for (ISymbol? s = type; s is INamedTypeSymbol t; s = t.ContainingType)
        if (t.DeclaredAccessibility != Accessibility.Public)
          return false;
      return true;
    }

    private DesignerTypeInfo? Describe(INamedTypeSymbol type, IAssemblySymbol assembly) {
      if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsStatic || type.IsGenericType || !IsPublic(type) || IsObsolete(type))
        return null;
      if (!type.InstanceConstructors.Any(c => c.DeclaredAccessibility == Accessibility.Public && c.Parameters.Length == 0))
        return null;

      // The nearest toolkit type up the chain, and the nearest one the toolkit's catalog can create.
      INamedTypeSymbol? toolkitBase = null;
      DesignerTypeInfo? standIn = null;
      for (var b = type.BaseType; b is not null; b = b.BaseType) {
        if (b.ContainingAssembly?.Name != ToolkitAssembly)
          continue;

        toolkitBase ??= b;
        if (toolkit.Find(FullName(b)) is { } found) {
          standIn = found;
          break;
        }
      }

      if (toolkitBase is null || !DerivesFrom(type, ControlType) && !DerivesFrom(type, ComponentType))
        return null;

      var isControl = DerivesFrom(type, ControlType);
      Func<object> factory;
      DesignerPropertyInfo[] inherited;
      DesignerEventInfo[] inheritedEvents;
      Type runtimeType;
      if (standIn is not null) {
        factory = standIn.Factory;
        inherited = [.. standIn.Properties];
        inheritedEvents = [.. standIn.Events];
        runtimeType = standIn.Type;
      } else if (isControl && toolkit.Find("Panel") is { } panel) {
        factory = panel.Factory;
        var names = this.SettableNames(toolkitBase);
        inherited = [.. panel.Properties.Where(p => names.Contains(p.Name))];
        inheritedEvents = [.. panel.Events];
        runtimeType = panel.Type;
      } else {
        factory = static () => new StandInComponent();
        inherited = [];
        inheritedEvents = [];
        runtimeType = typeof(StandInComponent);
      }

      var browsable = BoolArgument(type, BrowsableAttribute) ?? true;
      // A user control designed in a .Designer.cs part shows its design on other forms, and has its own group.
      var designerFile = isControl && DerivesFrom(type, UserControlType)
        ? type.DeclaringSyntaxReferences.Select(r => r.SyntaxTree.FilePath).FirstOrDefault(p => p.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
        : null;
      if (designerFile is not null)
        _userControlFiles[FullName(type)] = designerFile;

      var category = StringArgument(type, CategoryAttribute) ?? (designerFile is not null ? UserControlCategory : assembly.Name);
      var own = this.OwnProperties(type, toolkitBase);
      var ownEvents = this.OwnEvents(type, toolkitBase);
      string? defaultEvent = null;
      for (var t = type; t is not null && defaultEvent is null && t.ContainingAssembly?.Name != ToolkitAssembly; t = t.BaseType)
        defaultEvent = StringArgument(t, DefaultEventAttribute);
      return new(
        FullName(type), runtimeType, category, StringArgument(type, IconAttribute) ?? type.Name, browsable, factory,
        [.. own, .. inherited.Where(p => !own.Exists(o => o.Name == p.Name))],
        [.. ownEvents, .. inheritedEvents.Where(e => !ownEvents.Exists(o => o.Name == e.Name))]) {
        DefaultEvent = defaultEvent ?? standIn?.DefaultEvent,
      };
    }

    private HashSet<string> SettableNames(INamedTypeSymbol type) {
      HashSet<string> names = new(StringComparer.Ordinal);
      for (var t = type; t is not null; t = t.BaseType)
        foreach (var p in t.GetMembers().OfType<IPropertySymbol>())
          if (IsBrowsableProperty(p))
            names.Add(p.Name);
      return names;
    }

    private static bool IsBrowsableProperty(IPropertySymbol p)
      => p.DeclaredAccessibility == Accessibility.Public && !p.IsStatic && !p.IsIndexer
        && p.GetMethod is { DeclaredAccessibility: Accessibility.Public }
        && p.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false }
        && p.Type.TypeKind != TypeKind.Delegate
        && !IsObsolete(p) && (BoolArgument(p, BrowsableAttribute) ?? true);

    /// <summary>The browsable properties the type and its bases declare below the toolkit base, most derived first.</summary>
    private List<DesignerPropertyInfo> OwnProperties(INamedTypeSymbol type, INamedTypeSymbol toolkitBase) {
      List<DesignerPropertyInfo> result = [];
      HashSet<string> seen = new(StringComparer.Ordinal);
      for (var t = type; t is not null && !SymbolEqualityComparer.Default.Equals(t, toolkitBase); t = t.BaseType)
        foreach (var p in t.GetMembers().OfType<IPropertySymbol>()) {
          if (!seen.Add(p.Name) || !IsBrowsableProperty(p))
            continue;

          var propertyType = this.RuntimeType(p.Type);
          var (hasDefault, defaultValue) = this.DefaultOf(p, propertyType);
          var name = p.Name;
          result.Add(new(
            name,
            propertyType,
            component => _Values.TryGetValue(component, out var values) && values.TryGetValue(name, out var v) ? v : defaultValue,
            (component, value) => _Values.GetOrCreateValue(component)[name] = value,
            StringArgument(p, CategoryAttribute) ?? "Misc",
            Summary(p),
            hasDefault,
            defaultValue));
        }

      return result;
    }

    private List<DesignerEventInfo> OwnEvents(INamedTypeSymbol type, INamedTypeSymbol toolkitBase) {
      List<DesignerEventInfo> result = [];
      HashSet<string> seen = new(StringComparer.Ordinal);
      for (var t = type; t is not null && !SymbolEqualityComparer.Default.Equals(t, toolkitBase); t = t.BaseType)
        foreach (var e in t.GetMembers().OfType<IEventSymbol>()) {
          if (!seen.Add(e.Name) || e.DeclaredAccessibility != Accessibility.Public || e.IsStatic || IsObsolete(e) || !(BoolArgument(e, BrowsableAttribute) ?? true))
            continue;

          var handler = e.Type is INamedTypeSymbol d && _knownHandlers.TryGetValue(MetadataName(d), out var known) ? known : typeof(EventHandler);
          var args = (e.Type as INamedTypeSymbol)?.DelegateInvokeMethod?.Parameters is [_, var second] ? FullName(second.Type) : "System.EventArgs";
          result.Add(new(e.Name, handler, args, StringArgument(e, CategoryAttribute) ?? "Misc", Summary(e)));
        }

      return result;
    }

    /// <summary>The runtime type of a property: a primitive, or a type a toolkit property uses; anything else is <see cref="object"/> (read-only in the grid).</summary>
    private Type RuntimeType(ITypeSymbol type) {
      if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
          && this.RuntimeType(nullable.TypeArguments[0]) is var inner && inner != typeof(object))
        return _knownTypes.TryGetValue("?" + inner.FullName, out var n) ? n : typeof(object);

      return type.SpecialType switch {
        SpecialType.System_Boolean => typeof(bool),
        SpecialType.System_Char => typeof(char),
        SpecialType.System_SByte => typeof(sbyte),
        SpecialType.System_Byte => typeof(byte),
        SpecialType.System_Int16 => typeof(short),
        SpecialType.System_UInt16 => typeof(ushort),
        SpecialType.System_Int32 => typeof(int),
        SpecialType.System_UInt32 => typeof(uint),
        SpecialType.System_Int64 => typeof(long),
        SpecialType.System_UInt64 => typeof(ulong),
        SpecialType.System_Single => typeof(float),
        SpecialType.System_Double => typeof(double),
        SpecialType.System_Decimal => typeof(decimal),
        SpecialType.System_String => typeof(string),
        _ => _knownTypes.GetValueOrDefault(MetadataName(type), typeof(object)),
      };
    }

    /// <summary>The types the toolkit's own properties use, by full name (a nullable one as <c>?Name</c>).</summary>
    private static Dictionary<string, Type> KnownTypes(DesignerCatalog toolkit) {
      Dictionary<string, Type> result = new(StringComparer.Ordinal);
      foreach (var p in toolkit.Types.SelectMany(t => t.Properties))
        if (Nullable.GetUnderlyingType(p.PropertyType) is { FullName: { } innerName } inner) {
          result.TryAdd("?" + innerName, p.PropertyType);
          result.TryAdd(innerName, inner);
        } else if (p.PropertyType.FullName is { } name)
          result.TryAdd(name, p.PropertyType);
      return result;
    }

    /// <summary>The design-time default: <c>[DesignerDefault]</c>, else a constant initializer, else the type's zero value.</summary>
    private (bool, object?) DefaultOf(IPropertySymbol p, Type type) {
      if (p.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == DefaultAttribute) is { ConstructorArguments: [var argument] })
        return (true, Coerce(argument.Kind == TypedConstantKind.Array ? null : argument.Value, type));

      foreach (var reference in p.DeclaringSyntaxReferences)
        if (reference.GetSyntax() is PropertyDeclarationSyntax { Initializer.Value: { } initializer } declaration
            && compilations.FirstOrDefault(c => c.ContainsSyntaxTree(declaration.SyntaxTree)) is { } owner
            && owner.GetSemanticModel(declaration.SyntaxTree).GetConstantValue(initializer) is { HasValue: true } constant)
          return (true, Coerce(constant.Value, type));

      return (true, ZeroOf(type));
    }

    private static object? Coerce(object? value, Type type) {
      if (value is null)
        return null;

      var target = Nullable.GetUnderlyingType(type) ?? type;
      try {
        if (target.IsEnum)
          return Enum.ToObject(target, value);
        if (target == typeof(object) || target.IsInstanceOfType(value))
          return value;
        return value is IConvertible ? Convert.ChangeType(value, target, System.Globalization.CultureInfo.InvariantCulture) : null;
      } catch (Exception e) when (e is InvalidCastException or FormatException or OverflowException or ArgumentException) {
        return null;
      }
    }

    private static object? ZeroOf(Type type) {
      if (Nullable.GetUnderlyingType(type) is not null || !type.IsValueType)
        return null;
      if (type.IsEnum)
        return Enum.ToObject(type, 0);

      return Type.GetTypeCode(type) switch {
        TypeCode.Boolean => false,
        TypeCode.Char => '\0',
        TypeCode.SByte => (sbyte)0,
        TypeCode.Byte => (byte)0,
        TypeCode.Int16 => (short)0,
        TypeCode.UInt16 => (ushort)0,
        TypeCode.Int32 => 0,
        TypeCode.UInt32 => 0u,
        TypeCode.Int64 => 0L,
        TypeCode.UInt64 => 0ul,
        TypeCode.Single => 0f,
        TypeCode.Double => 0d,
        TypeCode.Decimal => 0m,
        _ => null,
      };
    }

    private static bool DerivesFrom(INamedTypeSymbol type, string fullName) {
      for (var b = type.BaseType; b is not null; b = b.BaseType)
        if (FullName(b) == fullName && b.ContainingAssembly?.Name == ToolkitAssembly)
          return true;
      return false;
    }

    private static bool IsObsolete(ISymbol symbol) => symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ObsoleteAttribute");

    private static bool? BoolArgument(ISymbol symbol, string attribute)
      => symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == attribute) is { ConstructorArguments: [{ Value: bool value }] } ? value : null;

    private static string? StringArgument(ISymbol symbol, string attribute)
      => symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == attribute) is { ConstructorArguments: [{ Value: string value }] } ? value : null;

    private static string FullName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted)).Replace("?", "");

    /// <summary>The name as <see cref="Type.FullName"/> writes it: nested types with <c>+</c>.</summary>
    private static string MetadataName(ITypeSymbol type) {
      if (type.ContainingType is { } outer)
        return MetadataName(outer) + "+" + type.MetadataName;
      var ns = type.ContainingNamespace is { IsGlobalNamespace: false } n ? n.ToDisplayString() + "." : "";
      return ns + type.MetadataName;
    }

    /// <summary>The <c>&lt;summary&gt;</c> of a member's documentation as plain text.</summary>
    private static string? Summary(ISymbol symbol) {
      var xml = symbol.GetDocumentationCommentXml();
      if (string.IsNullOrWhiteSpace(xml))
        return null;

      try {
        var summary = XElement.Parse(xml).Element("summary");
        if (summary is null)
          return null;

        var text = string.Concat(summary.Nodes().Select(n => n switch {
          XText t => t.Value,
          XElement e when e.Attribute("cref")?.Value is { } cref => cref[(cref.IndexOf(':') + 1)..].Split('.').Last(),
          XElement e when e.Attribute("langword")?.Value is { } word => word,
          XElement e => e.Value,
          _ => "",
        }));
        return string.Join(' ', text.Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
      } catch (System.Xml.XmlException) {
        return null;
      }
    }
  }
}

/// <summary>What <see cref="ProjectCatalog.Read"/> found in a project.</summary>
/// <param name="Catalog">The project's controls and components.</param>
/// <param name="UserControlFiles">The <c>.Designer.cs</c> of each user control in <paramref name="Catalog"/> that has one, by full type name.</param>
public sealed record ProjectCatalogContents(DesignerCatalog Catalog, IReadOnlyDictionary<string, string> UserControlFiles);
