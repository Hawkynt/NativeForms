using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class ProjectConversion {
  private readonly Dictionary<string, FormResources> _formResources = new(ProjectImporter.Paths);
  private readonly Dictionary<string, string> _imageProperties = new(StringComparer.Ordinal);
  // Accessor properties of byte-array resources: WinForms' return an array, the generated ones a span over the data.
  private readonly HashSet<string> _byteProperties = new(StringComparer.Ordinal);
  // Manifest name a ResourceManager would look a converted .resx up by → the generated accessor type.
  private readonly Dictionary<string, string> _resourceManagers = new(StringComparer.Ordinal);

  private string[] ConvertResources(string[] files, CancellationToken token) {
    var result = files.ToList();
    var own = files.ToHashSet(ProjectImporter.Paths);
    foreach (var file in files.Where(f => f.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))) {
      token.ThrowIfCancellationRequested();
      var set = ResxCultureSet.Of(file);
      set = set with { Cultures = set.Cultures.Where(c => own.Contains(c.Value)).ToDictionary() };
      if (set.NeutralPath is null || !ProjectImporter.Paths.Equals(set.NeutralPath, file))
        continue;

      var designer = this.OnDisk(Path.ChangeExtension(file, ".Designer.cs")) ?? Path.ChangeExtension(file, ".Designer.cs");
      var source = File.Exists(designer) ? File.ReadAllText(designer) : "";
      var form = source.Contains("InitializeComponent", StringComparison.Ordinal);
      var accessor = source.Contains("ResourceManager", StringComparison.Ordinal) && !form;
      if (!form && !accessor && !set.BaseName.Equals("Resources", StringComparison.OrdinalIgnoreCase))
        continue;
      if (accessor) {
        this.ExcludeSource(designer);
        result.Remove(designer);
      }
      if (!form) {
        var ns = this.ResourceNamespace(set.Directory);
        _resourceManagers[ns.Replace("@", "", StringComparison.Ordinal) + "." + set.BaseName] = "global::" + ns + "." + CodeNames.Escape(Identifier(set.BaseName));
      }
      var data = ResxDocument.Load(file);
      var relative = Path.GetRelativePath(_root, designer);
      var localize = form && (set.Cultures.Count > 0 || source.Contains(".ApplyResources(", StringComparison.Ordinal)
        || data.FindMetadata(DesignLocalization.LocalizableKey)?.Value?.Equals("true", StringComparison.OrdinalIgnoreCase) == true);
      FormResources? resources = null;
      if (form) {
        resources = new(file, data, localize) { ClassName = set.BaseName };
        _formResources.Add(relative, resources);
        data.SetMetadata(new(DesignLocalization.LocalizableKey, localize ? "True" : "False", TypeName: "System.Boolean, mscorlib"));
      }
      this.ConvertEntries(set, file, data, resources, neutral: true, token);
      if (resources is not null)
        resources.Entries = [.. data.Entries];
      foreach (var satellite in set.Cultures.Values) {
        token.ThrowIfCancellationRequested();
        this.ConvertEntries(set, satellite, ResxDocument.Load(satellite), resources, neutral: false, token);
      }
    }
    return result.ToArray();
  }

  private void ConvertEntries(ResxCultureSet set, string file, ResxDocument data, FormResources? form, bool neutral, CancellationToken token) {
    var relative = Path.GetRelativePath(_root, file);
    var assetName = set.BaseName + "Assets";
    var ns = this.ResourceNamespace(set.Directory);
    var assets = ResxDocument.CreateEmpty(data.NewLine);
    foreach (var entry in data.Entries) {
      token.ThrowIfCancellationRequested();
      if (entry.Kind is not (ResxValueKind.FileReference or ResxValueKind.Serialized or ResxValueKind.ByteArray))
        continue;

      try {
        if (this.EmbedFile(file, data, entry) is { } embedded) {
          _report.Add(new(relative, 0, entry.Name, MigrationOutcome.Adjusted, embedded));
          if (form is null && neutral && entry.FileReference?.TypeName.Split(',')[0].Trim() == "System.Byte[]")
            _byteProperties.Add($"{ns}.{set.BaseName}.{CodeNames.Escape(Identifier(entry.Name))}");
          continue;
        }
        if (entry.Kind == ResxValueKind.Serialized && this.SerializedObject(relative, entry, form, neutral))
          continue;
        var bytes = this.ImageData(file, entry);
        if (bytes is null) {
          if (form is null && neutral && entry.Kind == ResxValueKind.ByteArray)
            _byteProperties.Add($"{ns}.{set.BaseName}.{CodeNames.Escape(Identifier(entry.Name))}");
          continue;
        }
        var decoded = LegacyImages.Decode(bytes);
        var list = decoded.Kind == "ImageList";
        var type = "global::" + ns + "." + CodeNames.Escape(Identifier(form is null ? set.BaseName : assetName));
        var keys = new List<string>();
        var target = form is null ? data : assets;
        for (var i = 0; i < decoded.Images.Count; ++i) {
          var key = list ? Identifier(entry.Name) + "_" + i : form is null ? entry.Name : Identifier(entry.Name);
          if ((form is not null || list) && target.Contains(key))
            throw new InvalidDataException($"Duplicate resource name '{key}' after migration.");
          if (!list && form is null && !entry.IsEditable)
            data.Remove(entry.Name);
          target.Set(ResxEntry.Bytes(key, decoded.Images[i], comment: entry.Comment));
          keys.Add(type + "." + CodeNames.Escape(Identifier(key)));
        }
        if (form is not null || list)
          data.Remove(entry.Name);
        if (neutral) {
          if (form is not null)
            form.Images[entry.Name] = new(decoded.Width, decoded.Height, keys, list);
          else if (!list) {
            var key = CodeNames.Escape(Identifier(entry.Name));
            _imageProperties[$"{ns}.{set.BaseName}.{key}"] = keys[0];
          }
        }
        _report.Add(new(relative, 0, entry.Name, MigrationOutcome.Adjusted,
          list ? $"Extracted {keys.Count} PNGs in index order{Depth(decoded.ColorDepth)}." : $"Converted {decoded.Kind} to typed image bytes.") {
          MovedTo = form is null ? null : assetName + ".resx",
        });
      } catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) {
        _report.Add(new(relative, 0, entry.Name, MigrationOutcome.NeedsAttention, $"Original resource retained. {ex.Message}"));
      }
    }

    if (assets.Entries.Count > 0) {
      var culture = ResxCultureSet.Split(Path.GetFileName(file)).Culture;
      var path = Path.Combine(set.Directory, assetName + (culture is null ? "" : "." + culture) + ".resx");
      using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
        stream.Write(assets.ToBytes());
      this.UseGenerator(path);
    }

    if ((!neutral || form is null) && data.IsModified)
      data.Save(file);
    this.UseGenerator(file);
  }

  private static bool IsImageType(string? type) => type is "System.Drawing.Bitmap" or "System.Drawing.Image" or "System.Drawing.Icon"
    or "System.Drawing.Imaging.Metafile" or "System.Windows.Forms.Cursor";

  private static string Depth(int bits) => bits == 0 ? "" : $" from a {bits}-bit strip";

  private byte[]? ImageData(string file, ResxEntry entry) {
    if (entry.Kind == ResxValueKind.FileReference) {
      if (entry.FileReference is not { } link)
        throw new FormatException("Invalid resource link.");
      if (!IsImageType(link.TypeName.Split(',')[0].Trim()))
        throw new FormatException($"Check the linked resource's type ({link.TypeName}) and path.");
      return this.LinkedFile(file, link);
    }
    if (entry.Value is null)
      throw new FormatException("Resource is empty.");
    if (entry.Kind == ResxValueKind.ByteArray && !IsImageType(entry.TypeFullName)
        && !entry.Name.EndsWith(".Image", StringComparison.Ordinal) && !entry.Name.EndsWith(".ImageStream", StringComparison.Ordinal))
      return null;
    return System.Convert.FromBase64String(entry.Value);
  }

  private byte[] LinkedFile(string file, ResxFileRef link) {
    var path = ProjectImporter.Resolve(Path.GetDirectoryName(file)!, link.Path);
    if (!ProjectImporter.Within(_root, path) || !File.Exists(path))
      throw new FormatException("Linked file is outside the imported tree or missing.");
    if (new FileInfo(path).Length > 64 * 1024 * 1024)
      throw new FormatException("Linked file is too large.");
    return File.ReadAllBytes(path);
  }

  /// <summary>
  /// Embeds a linked text, byte-array or stream file in place of its <c>ResXFileRef</c>, which the toolkit's
  /// generator does not follow; returns the report text, or <see langword="null"/> for any other entry.
  /// </summary>
  private string? EmbedFile(string file, ResxDocument data, ResxEntry entry) {
    if (entry.Kind != ResxValueKind.FileReference || entry.FileReference is not { } link)
      return null;
    var type = link.TypeName.Split(',')[0].Trim();
    if (type is not ("System.String" or "System.Byte[]" or "System.IO.MemoryStream"))
      return null;
    var bytes = this.LinkedFile(file, link);
    if (type == "System.String") {
      System.Text.Encoding encoding;
      System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
      try {
        encoding = link.Encoding is { Length: > 0 } name ? System.Text.Encoding.GetEncoding(name) : System.Text.Encoding.UTF8;
      } catch (ArgumentException) {
        throw new FormatException($"Unknown text encoding '{link.Encoding}'.");
      }
      // A byte-order mark wins over the declared encoding, as StreamReader reads it in ResXFileRef.
      using var reader = new StreamReader(new MemoryStream(bytes, writable: false), encoding, detectEncodingFromByteOrderMarks: true);
      data.Set(ResxEntry.String(entry.Name, reader.ReadToEnd(), entry.Comment));
      return $"Embedded the text of {link.Path}.";
    }
    data.Set(ResxEntry.Bytes(entry.Name, bytes, comment: entry.Comment));
    return type == "System.Byte[]" ? $"Embedded the bytes of {link.Path}." : $"Embedded the bytes of {link.Path}; the accessor is a byte array, wrap it in a MemoryStream.";
  }

  /// <summary>
  /// Leaves a serialized object that is not an image to the code rewrite, which reads it where the form uses
  /// it, and reports what nothing reads: values of culture files and of application resources.
  /// </summary>
  private bool SerializedObject(string relative, ResxEntry entry, FormResources? form, bool neutral) {
    var payload = entry.Value is null ? null : TryBase64(entry.Value);
    if (payload is null || SerializedValues.TypeOf(payload) is not { } type || LegacyImages.DataMember(type) is not null)
      return false;
    if (form is not null && neutral)
      return true;
    var reason = form is null
      ? "Application resources only carry text and bytes; build the value in code."
      : "Culture files only carry text and typed values; set the translated value in code.";
    _report.Add(new(relative, 0, entry.Name, MigrationOutcome.NeedsAttention, $"Serialized {type} ({payload.Length} bytes) kept as it is. {reason}"));
    return true;
  }

  private static byte[]? TryBase64(string text) {
    try {
      return System.Convert.FromBase64String(text);
    } catch (FormatException) {
      return null;
    }
  }

  private string ResourceNamespace(string folder) {
    var path = Path.GetRelativePath(_folder, folder);
    return CodeNames.EscapePath(this.RootNamespace) + (path == "." ? "" : "." +
      string.Join('.', path.Split(Path.DirectorySeparatorChar).Select(s => CodeNames.Escape(Identifier(s)))));
  }

  private void UseGenerator(string path) {
    var relative = Path.GetRelativePath(_folder, path);
    // Keep the .resx files editable and let the toolkit's generators read them. MSBuild's standard
    // resgen would load Windows-only types and cannot process old serialized objects on .NET 10.
    _items.Add(new XElement("EmbeddedResource", new XAttribute("Remove", relative)));
    if (_xml.Descendants("AdditionalFiles").Any())
      _items.Add(new XElement("AdditionalFiles", new XAttribute("Remove", relative)));
    _items.Add(new XElement("AdditionalFiles", new XAttribute("Include", relative)));
  }

  private Dictionary<string, string> RewriteResources(Dictionary<string, string> sources, CancellationToken token) {
    var result = new Dictionary<string, string>(sources, ProjectImporter.Paths);
    HashSet<string>? forms = null;
    foreach (var (file, source) in sources) {
      token.ThrowIfCancellationRequested();
      var form = _formResources.GetValueOrDefault(file);
      if (form is null && file.EndsWith(WinFormsConverter.DesignerSuffix, StringComparison.OrdinalIgnoreCase) && source.Contains("ImageList", StringComparison.Ordinal))
        form = new("", ResxDocument.CreateEmpty(), false);
      if (form is null && _imageProperties.Count == 0 && _byteProperties.Count == 0 && (_resourceManagers.Count + _formResources.Count == 0 || !source.Contains("ResourceManager", StringComparison.Ordinal)))
        continue;
      var tree = CSharpSyntaxTree.ParseText(source, path: file, cancellationToken: token);
      forms ??= FormClasses(sources.Values, token);
      var rewriter = new ResourceRewriter(file, form, _imageProperties, _resourceManagers, forms, _report) {
        ByteProperties = _byteProperties,
        // Two forms of one name in different folders: the one next to the code.
        FormNamed = name => _formResources.Where(f => f.Value.ClassName == name).ToList() is { Count: > 0 } named
          ? named is [var only] ? only.Value : named.FirstOrDefault(f => Path.GetDirectoryName(f.Key) == Path.GetDirectoryName(file)).Value : null,
      };
      result[file] = rewriter.Rewrite(tree.GetCompilationUnitRoot(token));
      if (form is { Path.Length: > 0 } && form.Data.IsModified)
        form.Data.Save(form.Path);
    }
    return result;
  }

  /// <summary>Names of the project's classes that derive from Form, directly or through one another.</summary>
  private static HashSet<string> FormClasses(IEnumerable<string> sources, CancellationToken token) {
    var bases = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
    foreach (var source in sources)
      foreach (var type in CSharpSyntaxTree.ParseText(source, cancellationToken: token).GetCompilationUnitRoot(token).DescendantNodes().OfType<ClassDeclarationSyntax>())
        if (type.BaseList is { } list) {
          if (!bases.TryGetValue(type.Identifier.ValueText, out var names))
            bases[type.Identifier.ValueText] = names = new(StringComparer.Ordinal);
          foreach (var name in list.Types)
            names.Add(DesignValue.LastIdentifier(name.Type));
        }
    var forms = new HashSet<string>(StringComparer.Ordinal) { "Form" };
    for (var changed = true; changed;) {
      changed = false;
      foreach (var (name, names) in bases)
        if (!forms.Contains(name) && names.Overlaps(forms))
          changed = forms.Add(name);
    }
    return forms;
  }
}

internal sealed record FormResources(string Path, ResxDocument Data, bool Localizable) {
  public Dictionary<string, ImportedImages> Images { get; } = new(StringComparer.Ordinal);

  /// <summary>The form's own class: its designer file's name.</summary>
  public string ClassName { get; init; } = "";

  /// <summary>The entries before the form's designer code took any, for code that reads them elsewhere.</summary>
  public IReadOnlyList<ResxEntry> Entries { get; set; } = [];
}

internal sealed record ImportedImages(int Width, int Height, IReadOnlyList<string> Keys, bool IsList);
