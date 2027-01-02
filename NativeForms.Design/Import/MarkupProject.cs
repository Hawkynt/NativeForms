using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class ProjectConversion {
  internal static bool IsView(string file) => Path.GetExtension(file).ToLowerInvariant() is ".xaml" or ".aspx" or ".ascx";

  private bool ConvertViews(string[] files, List<string> forms, CancellationToken token) {
    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var views = new List<MarkupView>();
    var dictionaries = new List<(MarkupView View, int Line)>();
    MigrationItem? unreadable = null;
    var dialect = this.XamlDialectOf();
    var resources = this.ReadResources(files, dialect ?? XamlDialect.Wpf);
    var images = new ViewImages(NamespaceOf(this.RootNamespace), this.FreeClass(files, "AppImages"), this.Addressed(files));
    foreach (var file in files.Where(IsView)) {
      token.ThrowIfCancellationRequested();
      var view = new MarkupView(Path.GetRelativePath(_root, file), _report, dialect, resources) { Images = images };
      if (view.Read(file, this.RootNamespace, used))
        views.Add(view);
      unreadable ??= view.Unreadable;
      if (view.Dictionary is { } line)
        dictionaries.Add((view, line));
    }
    if (views.Count == 0 && unreadable is not null)
      throw new UnreadableViewException(unreadable);
    if (views.Count == 0 && dialect != XamlDialect.Wpf)
      throw new InvalidDataException($"No supported visual root in {_project}. Choose a window, page or user control.");

    foreach (var (view, line) in dictionaries)
      if (resources.IsMerged(view.Path))
        view.Record(line, "ResourceDictionary", $"The views have what they take from it: named values as constants of {resources.Constants!.Name}, the rest as plain ones. The file stays as it is.", MigrationOutcome.Adjusted);
      else
        view.Record(line, "ResourceDictionary", "Kept as original markup: no view and not the application merges it.");
    if (views.Count == 0)
      return this.KeepWpf(files);

    var bindings = new ViewBindings(_root, resources);
    bindings.Resolve(views, files.Where(static f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetRelativePath(_root, f)), token);
    var constants = resources.Constants!;
    constants.Report(_report);
    if (constants.Any)
      _report.Add(new(Path.GetRelativePath(_root, _path), 1, "Resources", MigrationOutcome.Adjusted,
        $"{(constants.Count == 1 ? "1 named resource is a constant" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{constants.Count} named resources are constants"))} in NativeFormsViews/{constants.Name}.cs: a change there is one for every element that has the value."));
    if (resources.Finish(views.Exists(static v => v.IsWpf)) is { } styles)
      _report.Add(new(Path.GetRelativePath(_root, _path), 1, "Styles", MigrationOutcome.Adjusted, styles));
    this.ReportReplacedResources(files, resources);

    // Keep an exact copy of the input project. An explicit compile list avoids platform
    // targets, server lifecycle code, duplicate generated sources and old entry points.
    var original = _path + ".original";
    File.Copy(_path, original);
    this.Review(_xml, "Project", $"Review references, startup, assets and build settings in {Path.GetFileName(original)}. The new project includes the converted UI and compatible C#.");
    var main = views.FirstOrDefault(v => !v.UserControl && v.ClassName == "MainWindow")
      ?? views.FirstOrDefault(v => !v.UserControl && v.ClassName is "MainPage" or "Default" or "_Default")
      ?? views.FirstOrDefault(v => !v.UserControl) ?? views[0];
    views.Remove(main);
    views.Insert(0, main);
    var folder = Path.Combine(_folder, "NativeFormsViews");
    if (Path.Exists(folder))
      throw new IOException($"The generated view folder already exists in {_project}.");
    Directory.CreateDirectory(folder);
    var hasUsings = _xml.Descendants("ImplicitUsings").Any(static e => e.Value.Trim().ToLowerInvariant() is "enable" or "true");
    var code = new ViewCode(_root, _report, bindings, hasUsings, constants) { Images = images };
    code.AddUsings(_xml.Descendants("Using").Where(static e => e.Attribute("Alias") is null && e.Attribute("Static") is null).Select(Include).Where(static n => n.Length > 0));
    code.Find(views, files.Where(static f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)).Select(f => Path.GetRelativePath(_root, f)));
    foreach (var view in views) {
      view.AddPageLinks(views);
      code.Read(view);
    }
    foreach (var file in files.Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) {
      var relative = Path.GetRelativePath(_root, file);
      if (!code.IsCodeBehind(relative))
        code.AddHelper(relative);
    }
    code.AddNeighbours();
    code.Check(views, token);
    foreach (var view in views) {
      var designer = view.ClassName + ".Designer.cs";
      var hand = view.ClassName + ".cs";
      Write(hand, code.Source(view));
      Write(designer, code.Designer(view), hand);
      forms.Add(Path.GetRelativePath(_root, Path.Combine(folder, designer)));
    }
    foreach (var (file, source) in code.NeighbourSources())
      Write(FreeName(ViewName().Replace(Path.GetFileNameWithoutExtension(file), "")), source);
    if (bindings.SharedSource is { } shared)
      Write(ViewBindings.SharedClass + ".cs", shared);
    if (code.NeedsWpfTypes)
      Write("WpfTypes.cs", ViewBindings.WpfTypes);
    if (code.NeedsWpfCommands)
      Write("WpfCommands.cs", WpfCommands.Types);
    if (code.NeedsWpfThreading)
      Write("WpfThreading.cs", WpfCode.Threading);
    if (code.NeedsWpfElements)
      Write(WpfCode.Helper + ".cs", WpfCode.HelperSource(files.Any(static f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && ViewBindings.FollowsUser(File.ReadAllText(f)))));
    if (constants.Any)
      Write(constants.Name + ".cs", code.Constants());
    if (images.All.Count > 0) {
      Write(images.Name + ".cs", images.Source());
      _items.Add(images.Items(_folder));
      _report.Add(new(Path.GetRelativePath(_root, _path), 1, "Pictures", MigrationOutcome.Adjusted,
        $"{(images.All.Count == 1 ? "1 picture is" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{images.All.Count} pictures are"))} in the program as the file it is, and NativeFormsViews/{images.Name}.cs reads it for the views."));
    }
    foreach (var file in code.Helpers.Keys)
      _items.Add(new XElement("Compile", new XAttribute("Include", Path.GetRelativePath(_folder, Path.Combine(_root, file)))));

    this.AddPackageForView("Hawkynt.NativeForms");
    _properties.Add(new XElement("TargetFramework", "net10.0"), new XElement(Marker, true),
      new XElement("EnableDefaultItems", false), new XElement("ImplicitUsings", "enable"));
    // The code was written without them where the project did not ask for them: Timer is in two of these namespaces.
    if (!hasUsings)
      _items.Add(ViewCode.LaterUsings.Select(static n => new XElement("Using", new XAttribute("Remove", n))));
    if (main.UserControl && _xml.Descendants("OutputType").FirstOrDefault(static e => e.Value.Trim().ToLowerInvariant() is "exe" or "winexe") is { } started)
      this.Review(started, "OutputType", $"No view is a window, so the project builds as a library. Put {main.Namespace}.{main.ClassName} on a form and start that.");
    if (!main.UserControl) {
      _properties.Add(new XElement("OutputType", "WinExe"), new XElement("StartupObject", "NativeFormsStartup"));
      this.AddPackageForView("Hawkynt.NativeForms.Backends.Windows");
      this.AddPackageForView("Hawkynt.NativeForms.Backends.Gtk");
      this.AddPackageForView("Hawkynt.NativeForms.Backends.MacOS");
      Write("NativeFormsStartup.g.cs", $$"""
        using Hawkynt.NativeForms;
        using Hawkynt.NativeForms.Backends;

        internal static class NativeFormsStartup {
          [System.STAThread]
          private static void Main() {
            BackendRegistry.Register(new Hawkynt.NativeForms.Backends.Windows.Win32Backend());
            BackendRegistry.Register(new Hawkynt.NativeForms.Backends.Gtk.GtkBackend());
            BackendRegistry.Register(new Hawkynt.NativeForms.Backends.MacOS.CocoaBackend());
            Application.Run(new global::{{main.Namespace}}.{{main.ClassName}}());
          }
        }
        """);
    }
    new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"), _properties, _items).Save(_path);
    return true;

    string FreeName(string name) {
      var free = name + ".Types.cs";
      for (var i = 2; File.Exists(Path.Combine(folder, free)); ++i)
        free = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{name}.Types{i}.cs");
      return free;
    }

    void Write(string file, string source, string? parent = null) {
      var path = Path.Combine(folder, file);
      using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
      using var writer = new StreamWriter(stream);
      writer.Write(source);
      _items.Add(new XElement("Compile", new XAttribute("Include", Path.GetRelativePath(_folder, path)),
        parent is null ? null : new XElement("DependentUpon", parent)));
    }
  }

  /// <summary>The <c>.xaml</c> in the name of a code file.</summary>
  [GeneratedRegex(@"\.xaml$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
  private static partial Regex ViewName();

  /// <summary>Reads the resources of the application, and gives access to the dictionaries of the project.</summary>
  private XamlResources ReadResources(string[] files, XamlDialect dialect) {
    // Windows, where the project comes from, does not mind the case of a path.
    var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var file in files.Where(static f => f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)))
      known.TryAdd(Path.GetRelativePath(_root, file).Replace('\\', '/'), file);
    var resources = new XamlResources(Read, this.Home, _xml.Descendants("AssemblyName").FirstOrDefault()?.Value.Trim() ?? Path.GetFileNameWithoutExtension(_path), _report, dialect) { Constants = new(NamespaceOf(this.RootNamespace), this.FreeClass(files, "AppResources")) };
    // MAUI has one more for each platform, deeper down.
    var application = known.Keys.Where(static f => f.Split('/')[^1].Equals("App.xaml", StringComparison.OrdinalIgnoreCase)).MinBy(static f => f.Count(static c => c == '/'))
      ?? known.Keys.FirstOrDefault(f => Read(f)!.Contains("<Application", StringComparison.Ordinal));
    if (application is not null)
      resources.ReadApplication(application);
    return resources;

    string? Read(string file) => known.TryGetValue(file, out var path) ? SourceEncoding.Decode(File.ReadAllBytes(path), 1252, xml: true).Text : null;
  }

  /// <summary>A namespace as code writes it.</summary>
  private static string NamespaceOf(string name) => string.Join('.', name.Split('.').Select(CodeNames.Escape));

  /// <summary>The project's folder from where the import starts, with slashes; empty when that is it.</summary>
  private string Home => Path.GetRelativePath(_root, _folder).Replace('\\', '/') is var home && home == "." ? "" : home;

  /// <summary>The files a view can name, by their path from where the import starts: those of the folder, and those the project links into it.</summary>
  private Dictionary<string, (string Path, string File)> Addressed(string[] files) {
    var known = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
    foreach (var file in files)
      known.TryAdd(Path.GetRelativePath(_root, file).Replace('\\', '/'), (Path.GetRelativePath(_folder, file).Replace('\\', '/'), file));
    foreach (var item in _xml.Descendants().Where(static e => e.Name.LocalName is "Resource" or "Content" or "EmbeddedResource" or "None")) {
      var include = Include(item);
      if (include.Length == 0 || include.AsSpan().ContainsAny("*?;$%@") || (item.Attribute("Link")?.Value ?? item.Elements().FirstOrDefault(static e => e.Name.LocalName == "Link")?.Value) is not { Length: > 0 } link)
        continue;
      var target = ProjectImporter.Resolve(_folder, include);
      if (ProjectImporter.Within(_root, target) && File.Exists(target))
        known.TryAdd((this.Home.Length == 0 ? "" : this.Home + "/") + (link = link.Trim().Replace('\\', '/').TrimStart('/')), (link, target));
    }
    return known;
  }

  /// <summary>The name of a class the import adds, or one after it that no file of the project has.</summary>
  private string FreeClass(string[] files, string own) {
    var texts = files.Where(static f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)).Select(File.ReadAllText).ToArray();
    var name = own;
    for (var i = 2; this.RootNamespace.Contains(name, StringComparison.Ordinal) || texts.Any(t => t.Contains(name, StringComparison.Ordinal)); ++i)
      name = own + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
    return name;
  }

  /// <summary>Reports code that replaces a resource the views have as a constant or a plain value.</summary>
  private void ReportReplacedResources(string[] files, XamlResources resources) {
    foreach (var file in files.Where(static f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))) {
      var text = File.ReadAllText(file);
      foreach (Match match in ReplacedResource().Matches(text))
        if (resources.IsDynamic(match.Groups[1].Value))
          _report.Add(new(Path.GetRelativePath(_root, file), text.AsSpan(0, match.Index).Count('\n') + 1, match.Groups[1].Value, MigrationOutcome.NeedsAttention,
            $"The code replaces this resource, whose value the views have as {(resources.Constants?.Find(match.Groups[1].Value) is { } constant ? $"the constant {constant}" : "a plain one")}. Set the properties of the controls here."));
    }
  }

  [GeneratedRegex("""\bResources\s*\[\s*"([^"]+)"\s*\]\s*=(?!=)""", RegexOptions.CultureInvariant)]
  private static partial Regex ReplacedResource();

  /// <summary>The XAML dialect the project's build settings name; <see langword="null"/> when they name none.</summary>
  private XamlDialect? XamlDialectOf() {
    // MSBuild does not mind the case of a property: Microsoft's samples say UseWpf.
    bool Sets(string property) => _xml.Descendants().Any(e => e.Name.LocalName.Equals(property, StringComparison.OrdinalIgnoreCase) && IsTrue(e));
    bool Uses(string package) => _xml.Descendants("PackageReference").Any(p => Include(p).Equals(package, StringComparison.OrdinalIgnoreCase));
    return Sets("UseMaui") || Uses("Xamarin.Forms") ? XamlDialect.Maui
      : Sets("UseWinUI") || Uses("Microsoft.WindowsAppSDK") || _xml.Descendants("TargetPlatformIdentifier").Any(p => p.Value.Trim() == "UAP") ? XamlDialect.WinUI
      : Sets("UseWPF") || _xml.Descendants("Reference").Any(e => Include(e).Split(',')[0] == "PresentationFramework") ? XamlDialect.Wpf : null;
  }

  private void AddPackageForView(string name)
    => _items.Add(new XElement("PackageReference", new XAttribute("Include", name), new XAttribute("Version", this.ToolkitVersion(name))));
}

/// <summary>A project whose only views cannot be read. The import reports it with its place and goes on.</summary>
internal sealed class UnreadableViewException(MigrationItem item) : Exception(item.Detail) {
  internal MigrationItem Item => item;
}

/// <summary>Check candidates together so handlers can use other methods, fields and helper files.
/// An unsupported member stays in its original file with a report entry at its original line.</summary>
internal sealed partial class ViewCode(string root, MigrationReport report, ViewBindings bindings, bool hasUsings, ViewConstants constants) {
  /// <summary>Two more usings of the SDK, which a converted project only has when the original asked for the SDK's.</summary>
  internal static readonly string[] LaterUsings = ["System.Net.Http", "System.Threading"];

  /// <summary>The usings every converted project has.</summary>
  internal const string Imports = "global using System; global using System.Linq; global using System.Collections.Generic; global using System.Threading.Tasks; global using System.IO;";
  private const string _notifies = "PropertyChanged";
  private const string _input = "System.Windows.Input";

  /// <summary>The collections WPF's elements have themselves, as the view's own code uses them.</summary>
  private static readonly string[] _collections = ["CommandBindings", "InputBindings"];
  private sealed record Member(string File, int Line, string Name, string Source);
  private readonly Dictionary<MarkupView, List<Member>> _members = [];

  /// <summary>The views whose code names types of WPF's input.</summary>
  private readonly HashSet<MarkupView> _usesInput = [];
  internal readonly Dictionary<string, string> Helpers = new(ProjectImporter.Paths);

  /// <summary>The pictures the views show.</summary>
  internal required ViewImages Images { get; init; }

  internal void Read(MarkupView view) {
    _members[view] = [];
    foreach (var file in _files[view])
      this.Read(view, file);
  }

  private void Read(MarkupView view, string file) {
    var members = _members[view];
    var path = Path.Combine(root, file);
    if (!File.Exists(path))
      return;
    var syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetCompilationUnitRoot();
    var classes = syntax.DescendantNodes().OfType<ClassDeclarationSyntax>().ToArray();
    var type = classes.FirstOrDefault(t => t.Identifier.ValueText == view.ClassName) ?? classes.FirstOrDefault();
    if (syntax.DescendantNodes().OfType<UsingDirectiveSyntax>().Any(static u => u.Alias is null && u.Name?.ToString() == _input))
      _usesInput.Add(view);
    this.ReadUsings(view, syntax);
    var own = WpfCode.NamesIn(syntax);
    var (elements, variables) = (new WpfElements(view, this.TypesBeside(syntax)), WpfElements.TypesIn(syntax));
    report.Add(new(file, 1, "Code-behind", MigrationOutcome.Adjusted,
      "Original code retained. Review constructors, imports, inheritance and lifecycle calls in the converted class."));
    if (type is null)
      return;
    var types = PartsOf(view, classes, type);
    this.NoteNotifier(view, types);
    _taken[file] = [.. _taken.GetValueOrDefault(file, []), .. types.Select(static t => t.Span)];
    foreach (var (member, condition) in types.SelectMany(MembersOf)) {
      var line = member.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
      var name = member switch {
        MethodDeclarationSyntax m => m.Identifier.ValueText,
        // A view that is its own view model tells its bindings what changed.
        EventFieldDeclarationSyntax { Declaration.Variables: [{ Identifier.ValueText: _notifies }] } when _notifying.Contains(view) => _notifies,
        _ => member.Kind().ToString(),
      };
      var obstacle = Obstacle(member, condition);
      if (name != _notifies && member is not (MethodDeclarationSyntax or FieldDeclarationSyntax or PropertyDeclarationSyntax or ConstructorDeclarationSyntax)
          || member is ConstructorDeclarationSyntax ctor && (ctor.ParameterList.Parameters.Count > 0 || ctor.Identifier.ValueText != view.ClassName
              || !ctor.DescendantNodes().OfType<InvocationExpressionSyntax>().Any(call => call.Expression.ToString() is "InitializeComponent" or "this.InitializeComponent"))
          || HasErrors(member) || name == "InitializeComponent" || obstacle is not null) {
        this.Attention(file, line, name, obstacle ?? "Review this original declaration.");
        if (member is MethodDeclarationSyntax)
          _refused.TryAdd((view, name), string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The handler is in {file}, line {line}, and was not taken. {obstacle}").TrimEnd());
        continue;
      }
      var rewritten = member;
      if (view.IsWpf) {
        rewritten = WpfCode.Convert(member, own, elements, variables, out var notes);
        foreach (var note in notes)
          report.Add(new(file, line, name, MigrationOutcome.Adjusted, note));
      }
      if (rewritten is MethodDeclarationSyntax method && view.Events.Any(e => e.Method == name) && method.ParameterList.Parameters.Count == 2 &&
          method.ParameterList.Parameters[1].Type is { } eventType && eventType.ToString().Split('<')[0].EndsWith("EventArgs", StringComparison.Ordinal))
        rewritten = view.Events.Any(e => e.Method == name && e.Event == "LinkClicked") && LinkHandler.Convert(method) is var link && link != method ? link : method.ReplaceNode(eventType, SyntaxFactory.ParseTypeName("EventArgs").WithTriviaFrom(eventType));
      // A form has a property of that name.
      if (_usesInput.Contains(view))
        rewritten = rewritten.ReplaceNodes(rewritten.DescendantNodes().OfType<IdentifierNameSyntax>().Where(static i => i.Identifier.ValueText == "ModifierKeys" && (i.Parent is not MemberAccessExpressionSyntax access || access.Expression == i) && i.Parent is not QualifiedNameSyntax),
          static (_, i) => SyntaxFactory.ParseTypeName(_input + ".ModifierKeys").WithTriviaFrom(i));
      members.Add(new(file, line, name, rewritten.ToString()));
    }
  }

  internal void AddHelper(string file) {
    var text = File.ReadAllText(Path.Combine(root, file));
    var syntax = CSharpSyntaxTree.ParseText(text).GetCompilationUnitRoot();
    if (file.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(file) is "AssemblyInfo.cs" or "Program.cs" or "MauiProgram.cs"
        || file.Contains(".xaml.", StringComparison.OrdinalIgnoreCase) || syntax.Members.OfType<GlobalStatementSyntax>().Any()
        || !syntax.DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Any() || file.IndexOfAny(['*', '?', ';', '$', '%', '@']) >= 0)
      this.Attention(file, 1, "Source", "Original source kept outside compilation.");
    else
      this.Helpers.Add(file, text);
  }

  private void Attention(string file, int line, string name, string reason)
    => report.Add(new(file, line, name, MigrationOutcome.NeedsAttention, $"Review {name} in the original source. {reason}"));

  internal string Source(MarkupView view) {
    var members = _members[view];
    var ctor = members.Any(m => m.Name == "ConstructorDeclaration") ? "" : $"  public {view.ClassName}() {{ InitializeComponent(); }}";
    var notifies = members.Exists(static m => m.Name == _notifies);
    return $$"""
      using System;{{this.UsingsOf(view)}}
      using Hawkynt.NativeForms;

      namespace {{view.Namespace}};

      public partial class {{view.ClassName}} : {{this.InFull(view, "Hawkynt")}}.NativeForms.{{(view.UserControl ? "UserControl" : "Form")}}{{(notifies ? ", INotifyPropertyChanged" : "")}} {
      {{ctor}}
      {{string.Join("\n\n", members.Select(m => "  " + m.Source))}}
      {{string.Join("\n", view.Links.Select(l => $"  private void {l.Button}_Click(object sender, EventArgs e) => new global::{l.Destination.Namespace}.{l.Destination.ClassName}().Show();"))}}{{string.Concat(_collections.Where(n => members.Exists(m => m.Source.Contains(n, StringComparison.Ordinal))).Select(static n => $"\n  private {WpfCommands.Space}.{n[..^1]}Collection {n} => {WpfCommands.Space}.ControlCommands.Get{n}(this);"))}}
      }
      """;
  }

  internal string Designer(MarkupView view) => this.Unshadowed(view, view.Designer(view.Events.Select(e => $"{e.Target}.{e.Event} += this.{e.Method};")
    .Concat(view.Links.Select(l => $"this.{l.Button}.Click += this.{l.Button}_Click;"))));

  /// <summary>The class of the values the views share.</summary>
  internal string Constants() => this.Unshadowed(constants, constants.Source());

  internal void Check(List<MarkupView> views, CancellationToken token) {
    foreach (var view in views)
      foreach (var hook in view.Events.ToArray())
        if (!CodeNames.IsValid(hook.Method) || !_members[view].Any(m => m.Name == hook.Method)) {
          this.Attention(view.Path, hook.Line, hook.Method, this.WhyMissing(view, hook.Method));
          view.Events.Remove(hook);
        }
    MetadataReference[] references = [..WinFormsConverter.Platform.Value.Where(IsInTarget), MetadataReference.CreateFromFile(typeof(Control).Assembly.Location)];
    SyntaxTree[] common = [CSharpSyntaxTree.ParseText(Imports + (hasUsings ? string.Concat(LaterUsings.Select(static n => $" global using {n};")) : "")), CSharpSyntaxTree.ParseText(ViewBindings.WpfTypes), CSharpSyntaxTree.ParseText(WpfCommands.Types)];
    // What a directive hides from one build is checked in the other.
    for (var build = 0; ;) {
      token.ThrowIfCancellationRequested();
      var options = _configurations[build];
      var trees = new List<SyntaxTree>(common);
      var shared = bindings.SharedSource is { } source ? CSharpSyntaxTree.ParseText(source, options, cancellationToken: token) : null;
      if (shared is not null)
        trees.Add(shared);
      var owners = new Dictionary<SyntaxTree, (MarkupView View, bool Designer)>();
      trees.Add(CSharpSyntaxTree.ParseText(WpfCode.Threading, cancellationToken: token));
      trees.Add(CSharpSyntaxTree.ParseText(WpfCode.HelperSource(false), cancellationToken: token));
      foreach (var view in views) {
        foreach (var designer in new[] { false, true }) {
          var tree = CSharpSyntaxTree.ParseText(designer ? this.Designer(view) : this.Source(view), options, cancellationToken: token);
          trees.Add(tree);
          owners.Add(tree, (view, designer));
        }
      }
      if (constants.Any)
        trees.Add(CSharpSyntaxTree.ParseText(this.Constants(), options, cancellationToken: token));
      if (this.Images.All.Count > 0)
        trees.Add(CSharpSyntaxTree.ParseText(this.Images.Source(), options, cancellationToken: token));
      trees.AddRange(this.Helpers.Concat(this.Neighbours).Select(h => CSharpSyntaxTree.ParseText(h.Value, options, h.Key, cancellationToken: token)));
      var compilation = CSharpCompilation.Create("ViewConversion", trees, references, new(OutputKind.DynamicallyLinkedLibrary));
      if (this.FindShadows(views, compilation))
        continue; // the designer code is another one now
      var errors = compilation.GetDiagnostics(token).Where(d => d.Severity == DiagnosticSeverity.Error && d.Location.IsInSource);
      var changed = false;
      foreach (var group in errors.GroupBy(e => e.Location.SourceTree!)) {
        var tree = group.Key;
        if (this.Helpers.Remove(tree.FilePath)) {
          this.Attention(tree.FilePath, group.First().Location.GetLineSpan().StartLinePosition.Line + 1, "Source", group.First().GetMessage());
          changed = true;
          continue;
        }
        if (this.Neighbours.ContainsKey(tree.FilePath)) {
          this.DropNeighbours(tree, [.. group]);
          changed = true;
          continue;
        }
        if (tree == shared) {
          // Without the type of an object, what reads from it goes in the next round.
          foreach (var error in group)
            if (tree.GetRoot(token).FindNode(error.Location.SourceSpan).FirstAncestorOrSelf<VariableDeclarationSyntax>()?.Variables[0].Identifier.ValueText is { } field)
              changed |= bindings.Shared.RemoveAll(f => f.Name == field) > 0;
          continue;
        }
        if (!owners.TryGetValue(tree, out var owner))
          continue;
        var view = owner.View;
        var syntax = tree.GetCompilationUnitRoot(token);
        // What is missing without a using, or has two meanings, is there in the next round.
        if (!owner.Designer && this.CorrectUsings(view, syntax, group, compilation)) {
          changed = true;
          continue;
        }

        var declarations = syntax.DescendantNodes().OfType<ClassDeclarationSyntax>().First().Members;
        var list = _members[view];
        // The synthesized constructor precedes original declarations. Navigation handlers follow them.
        var skip = list.Any(m => m.Name == "ConstructorDeclaration") ? 0 : 1;
        var members = list.ToArray();
        var dropped = new HashSet<int>();
        foreach (var error in group) {
          var node = syntax.FindNode(error.Location.SourceSpan);
          if (owner.Designer) {
            if (Bound(node) is { } index) {
              if (dropped.Add(index))
                this.Recreate(view, view.BindingStatements[index], error.GetMessage());
              continue;
            }

            if (node.FirstAncestorOrSelf<FieldDeclarationSyntax>()?.Declaration.Variables[0].Identifier.ValueText is { } lost && view.ResourceFields.RemoveAll(f => f.Name == lost) > 0) {
              changed = true;
              continue;
            }

            var assignment = node.AncestorsAndSelf().OfType<AssignmentExpressionSyntax>().FirstOrDefault();
            var hook = view.Events.FindIndex(e => assignment?.Right.ToString() == "this." + e.Method && assignment.Left.ToString() == e.Target + "." + e.Event);
            if (hook >= 0) {
              var item = view.Events[hook];
              this.Attention(view.Path, item.Line, item.Method, error.GetMessage());
              view.Events.RemoveAt(hook);
              changed = true;
            }
          } else if (node.AncestorsAndSelf().OfType<MemberDeclarationSyntax>().FirstOrDefault() is { } declaration
              && declarations.IndexOf(declaration) - skip is >= 0 and var i && i < members.Length && list.Remove(members[i])) {
            this.Attention(members[i].File, members[i].Line, members[i].Name, error.GetMessage());
            changed = true;
          }
        }

        foreach (var index in dropped.OrderDescending())
          view.BindingStatements.RemoveAt(index);
        changed |= dropped.Count > 0;

        // The statements of the bindings are the last ones.
        int? Bound(SyntaxNode node)
          => node.AncestorsAndSelf().OfType<StatementSyntax>().LastOrDefault(static s => s is not BlockSyntax) is { Parent: BlockSyntax block } statement
            && block.Statements.IndexOf(statement) - (block.Statements.Count - view.BindingStatements.Count) is >= 0 and var at && block.Parent is MethodDeclarationSyntax { Identifier.ValueText: "InitializeComponent" } ? at : null;
      }
      if (changed)
        build = 0;
      else if (++build == _configurations.Length || !trees.Exists(t => t.GetRoot(token).ContainsDirectives))
        break;
    }

    foreach (var view in views)
      foreach (var bound in view.BindingStatements)
        if (bound.Result is { } result)
          view.Record(bound.Line, bound.Item, $"{bound.Source} → {result}", MigrationOutcome.Mapped);
    this.NeedsWpfTypes = this.Helpers.Values.Concat(this.Neighbours.Values).Any(static h => h.Contains("System.Windows", StringComparison.Ordinal))
      || views.Exists(static v => v.BindingStatements.Exists(static b => b.Code.Contains("System.Windows.", StringComparison.Ordinal)));
    this.NeedsWpfThreading = this.Helpers.Values.Concat(this.Neighbours.Values).Concat(views.Where(static v => v.IsWpf).Select(this.Source)).Any(WpfCode.UsesThreading);
    this.NeedsWpfElements = views.Exists(v => v.IsWpf && this.Source(v).Contains(WpfCode.Helper + ".", StringComparison.Ordinal));
    this.NeedsWpfCommands = this.Helpers.Values.Concat(this.Neighbours.Values).Any(WpfCommands.AreUsedIn)
      || views.Exists(v => WpfCommands.AreUsedIn(this.Source(v)) || v.BindingStatements.Exists(static b => WpfCommands.AreUsedIn(b.Code)));
  }

  /// <summary>Whether the kept code uses <see cref="WpfCommands.Types"/>.</summary>
  internal bool NeedsWpfCommands { get; private set; }

  /// <summary>Whether the kept code uses <see cref="WpfCode.Threading"/>.</summary>
  internal bool NeedsWpfThreading { get; private set; }

  /// <summary>Whether the kept code uses <see cref="WpfCode.HelperSource"/>.</summary>
  internal bool NeedsWpfElements { get; private set; }

  /// <summary>Whether the kept code uses <see cref="ViewBindings.WpfTypes"/>.</summary>
  internal bool NeedsWpfTypes { get; private set; }

  /// <summary>Reports a binding whose code does not compile.</summary>
  private void Recreate(MarkupView view, BindingStatement statement, string why)
    => view.Record(statement.Line, statement.Item, $"Recreate the binding, resource or expression {statement.Source}. {why}");
}
