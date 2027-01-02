using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design;

internal sealed partial class ProjectConversion {
  private string[] ConvertSettings(string[] files) {
    var config = files.FirstOrDefault(f => Path.GetDirectoryName(f) == _folder && Path.GetFileName(f).Equals("App.config", StringComparison.OrdinalIgnoreCase));
    var settings = files.Where(f => f.EndsWith(".settings", StringComparison.OrdinalIgnoreCase)).ToList();
    XElement? configuration = null;
    if (config is not null) {
      try {
        configuration = XElement.Load(config, LoadOptions.SetLineInfo);
      } catch (XmlException ex) {
        this.Review(_xml, "App.config", $"Kept unreadable settings file. {ex.Message}");
      }
    }

    var groups = new Dictionary<string, Dictionary<string, Setting>>(StringComparer.Ordinal);
    foreach (var group in configuration?.Elements() ?? []) {
      if (group.Name.LocalName == "appSettings") {
        foreach (var entry in group.Elements("add"))
          if ((string?)entry.Attribute("key") is { } key)
            Group(this.RootNamespace + ".Properties.Settings")[key] = new(key, "System.String", false, (string?)entry.Attribute("value") ?? "");
      } else if (group.Name.LocalName is "applicationSettings" or "userSettings")
        foreach (var type in group.Elements())
          foreach (var entry in type.Elements("setting"))
            if ((string?)entry.Attribute("name") is { } key)
              Group(type.Name.LocalName)[key] = new(key, "System.String", group.Name.LocalName == "userSettings",
                entry.Element("value")?.Value ?? "", (string?)entry.Attribute("serializeAs") is not (null or "String"));
    }

    if (settings.Count == 0 && groups.Count == 0)
      return files;

    var result = files.ToList();
    foreach (var file in settings) {
      var root = XElement.Load(file, LoadOptions.SetLineInfo);
      if (root.Name.LocalName != "SettingsFile")
        continue;
      var original = this.OnDisk(Path.ChangeExtension(file, ".Designer.cs")) ?? Path.ChangeExtension(file, ".Designer.cs");
      var source = File.Exists(original) ? File.ReadAllText(original) : "";
      var declaration = CSharpSyntaxTree.ParseText(source).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>()
        .FirstOrDefault(c => c.BaseList?.Types.Any(t => DesignValue.LastIdentifier(t.Type) == "ApplicationSettingsBase") == true);
      var originalNamespace = declaration is null ? null : string.Join(".", declaration.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse().Select(t => t.Name.ToString()));
      var className = declaration?.Identifier.ValueText ?? (string?)root.Attribute("GeneratedClassName") ?? Path.GetFileNameWithoutExtension(file);
      var folder = Path.GetRelativePath(_folder, Path.GetDirectoryName(file)!);
      var ns = originalNamespace ?? (string?)root.Attribute("GeneratedClassNamespace") ?? this.RootNamespace +
        (folder == "." ? "" : "." + string.Join(".", folder.Split(Path.DirectorySeparatorChar).Select(Identifier)));
      var full = ns.Length == 0 ? className : ns + "." + className;
      if (!full.Split('.').All(CodeNames.IsValid) || source.Length > 0 && declaration is null) {
        this.Review(root, full, "Unrecognized settings class. Leave the existing settings source in place.");
        continue;
      }

      groups.Remove(full, out var values);
      values ??= new(StringComparer.Ordinal);
      foreach (var element in root.Elements().Where(e => e.Name.LocalName == "Settings").SelectMany(e => e.Elements())) {
        if ((string?)element.Attribute("Name") is not { } name)
          continue;
        var configured = values.GetValueOrDefault(name);
        var value = element.Elements().FirstOrDefault(e => e.Name.LocalName == "Value" && (string?)e.Attribute("Profile") is null or "(Default)");
        values[name] = new(name, (string?)element.Attribute("Type") ?? "System.String", (string?)element.Attribute("Scope") != "Application",
          configured?.Value ?? value?.Value ?? "", element.Attribute("Provider") is not null || configured?.Custom == true);
      }

      if (declaration is not null) {
        this.ExcludeSource(original);
        result.Remove(original);
      }
      Emit(Path.ChangeExtension(file, ".NativeForms.cs"), file, ns, className, values.Values);
    }
    foreach (var (full, values) in groups) {
      var dot = full.LastIndexOf('.');
      if (!full.Split('.').All(CodeNames.IsValid)) {
        this.Review(_xml, full, "Invalid type name in application configuration. Port these settings manually.");
        continue;
      }
      var name = full[(dot + 1)..];
      var ns = dot < 0 ? "" : full[..dot];
      Emit(Path.Combine(_folder, "Properties", name + ".NativeForms.cs"), config!, ns, name, values.Values);
    }
    return result.ToArray();

    Dictionary<string, Setting> Group(string type) {
      if (!groups.TryGetValue(type, out var group))
        groups.Add(type, group = new(StringComparer.Ordinal));
      return group;
    }

    void Emit(string destination, string file, string ns, string name, IEnumerable<Setting> values) {
      var converted = new List<Setting>();
      foreach (var setting in values) {
        if (!CodeNames.IsValid(setting.Name) || setting.Name == name || setting.Name is "Default" or "Save" or "Reset" or "Reload" or "__File" or "__Defaults") {
          Warn(setting.Name, "The name cannot be a settings property. The original value remains in the configuration.");
          continue;
        }
        if (setting.Custom || !setting.Supported)
          Warn(setting.Name, "Check the custom provider or type. Only simple settings are persisted directly. The original file is preserved.");
        if (!setting.ValidDefault()) {
          Warn(setting.Name, "Invalid setting default. Replaced with the default value of its type.");
          converted.Add(setting with { Value = "" });
        } else
          converted.Add(setting);
      }
      this.WriteSource(destination, SettingsSource.Generate(ns, name, converted));
      result.Add(destination);
      _report.Add(new(Path.GetRelativePath(_root, file), 0, name, MigrationOutcome.Adjusted,
        "Settings.Default now persists user properties as JSON in the application configuration folder. Existing user profiles are not copied.") {
        MovedTo = Path.GetRelativePath(_root, destination),
      });
      void Warn(string key, string reason) => _report.Add(new(Path.GetRelativePath(_root, file), 0, key, MigrationOutcome.NeedsAttention, reason));
    }
  }

  private sealed record Setting(string Name, string Type, bool User, string Value, bool Custom = false) {
    /// <summary>The type as the hand-written settings class names it, for a type the conversion does not persist.</summary>
    public string? Written { get; init; }

    public string? Conversion => this.Type switch {
      "System.String" => "String",
      "System.Drawing.Color" => "Color",
      "System.Byte" or "System.SByte" or "System.Int16" or "System.UInt16" or "System.Int32" or "System.UInt32" or
      "System.Int64" or "System.UInt64" or "System.Boolean" or "System.Decimal" or "System.Single" or "System.Double" or
      "System.Char" or "System.Guid" or "System.TimeSpan" or "System.DateTime" or "System.DateTimeOffset" => this.Type[7..],
      _ => null,
    };
    public bool Supported => this.Conversion is not null;
    public string Identifier => CodeNames.Escape(this.Name);
    public string TypeName => this.Supported ? "global::" + this.Type : this.Written ?? "string";

    public bool ValidDefault() {
      if (this.Value.Length == 0 || !this.Supported)
        return true;
      try {
        return this.Conversion switch {
          "TimeSpan" => TimeSpan.TryParse(this.Value, CultureInfo.InvariantCulture, out _),
          "Guid" => Guid.TryParse(this.Value, out _),
          "DateTimeOffset" => DateTimeOffset.TryParse(this.Value, CultureInfo.InvariantCulture, out _),
          "Color" => SettingsSource.IsColor(this.Value),
          _ => Enum.TryParse<TypeCode>(this.Conversion, out var type)
            && System.Convert.ChangeType(this.Value, type, CultureInfo.InvariantCulture) is not null,
        };
      } catch (Exception ex) when (ex is OverflowException or FormatException or InvalidCastException) {
        return false;
      }
    }
  }

  private static class SettingsSource {
    private static string Quote(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    public static string Generate(string ns, string name, List<Setting> settings) {
      var folder = ns.Length == 0 ? name : ns;
      var type = CodeNames.Escape(name);
      var sb = new StringBuilder("#nullable enable\n");
      if (ns.Length > 0)
        sb.AppendLine($"namespace {CodeNames.EscapePath(ns)};");
      sb.AppendLine($$"""

        internal sealed partial class {{type}} {
          public static {{type}} Default { get; } = new {{type}}();
          private static string __File => global::System.IO.Path.Combine(
            global::System.Environment.GetFolderPath(global::System.Environment.SpecialFolder.ApplicationData),
            {{Quote(folder)}}, {{Quote(name + ".json")}});

          public {{type}}() => this.Reload();
        """);
      foreach (var item in settings)
        sb.AppendLine($"  public {item.TypeName} {item.Identifier} {{ get; {(item.User ? "" : "private ")}set; }} = default!;");

      sb.AppendLine("\n  private void __Defaults() {");
      foreach (var item in settings)
        sb.AppendLine($"    this.{item.Identifier} = {Read(item, Quote(item.Value))};");
      sb.AppendLine("""
          }

          public void Reset() => this.__Defaults();

          public void Reload() {
            this.__Defaults();
            if (!global::System.IO.File.Exists(__File))
              return;
            try {
              using var document = global::System.Text.Json.JsonDocument.Parse(global::System.IO.File.ReadAllBytes(__File));
              var root = document.RootElement;
              if (root.ValueKind != global::System.Text.Json.JsonValueKind.Object)
                return;
        """);
      AppendLoad(sb, settings, item => "this." + item.Identifier);
      sb.AppendLine("""
          }

          public void Save() {
        """);
      AppendSave(sb, settings, item => "this." + item.Identifier);
      AppendColors(sb, settings);
      sb.AppendLine("}");
      return sb.ToString();
    }

    /// <summary>
    /// The generated part of a hand-written settings class (#578): the values its <c>this["Name"]</c> accessors read
    /// and write, loaded on first use, and <c>Save</c>, <c>Reload</c>, <c>Reset</c> and <c>Upgrade</c>.
    /// </summary>
    public static string Store(string ns, string name, List<Setting> settings) {
      var folder = ns.Length == 0 ? name : ns;
      string Field(Setting item) => "this.__" + item.Name;
      var sb = new StringBuilder("#nullable enable\n");
      if (ns.Length > 0)
        sb.AppendLine($"namespace {CodeNames.EscapePath(ns)};");
      sb.AppendLine($$"""

        partial class {{CodeNames.Escape(name)}} {
          private static string __File => global::System.IO.Path.Combine(
            global::System.Environment.GetFolderPath(global::System.Environment.SpecialFolder.ApplicationData),
            {{Quote(folder)}}, {{Quote(name + ".json")}});

          private bool __loaded;
        """);
      foreach (var item in settings)
        sb.AppendLine($"  private {item.TypeName} __{item.Name} = default!;");
      sb.AppendLine("""

          /// <summary>The value of the setting named <paramref name="propertyName"/>.</summary>
          public object this[string propertyName] {
            get {
              this.__Load();
              return propertyName switch {
        """);
      foreach (var item in settings)
        sb.AppendLine($"        {Quote(item.Name)} => (object){Field(item)},");
      sb.AppendLine("""
                _ => throw new global::System.ArgumentException("There is no setting named " + propertyName + ".", nameof(propertyName)),
              };
            }
            set {
              this.__Load();
              switch (propertyName) {
        """);
      foreach (var item in settings)
        sb.AppendLine($"        case {Quote(item.Name)}: {Field(item)} = ({item.TypeName})value; break;");
      sb.AppendLine("""
                default: throw new global::System.ArgumentException("There is no setting named " + propertyName + ".", nameof(propertyName));
              }
            }
          }

          private void __Load() {
            if (!this.__loaded)
              this.Reload();
          }

          private void __Defaults() {
        """);
      foreach (var item in settings)
        sb.AppendLine($"    {Field(item)} = {Read(item, Quote(item.Value))};");
      sb.AppendLine("""
          }

          /// <summary>Sets every setting to its default; <see cref="Save"/> keeps it.</summary>
          public void Reset() {
            this.__loaded = true;
            this.__Defaults();
          }

          /// <summary>Nothing to do: the saved values do not depend on the application's version.</summary>
          public void Upgrade() { }

          /// <summary>Reads the saved values again, the defaults for those not saved.</summary>
          public void Reload() {
            this.__loaded = true;
            this.__Defaults();
            if (!global::System.IO.File.Exists(__File))
              return;
            try {
              using var document = global::System.Text.Json.JsonDocument.Parse(global::System.IO.File.ReadAllBytes(__File));
              var root = document.RootElement;
              if (root.ValueKind != global::System.Text.Json.JsonValueKind.Object)
                return;
        """);
      AppendLoad(sb, settings, Field);
      sb.AppendLine("""
          }

          /// <summary>Saves the user-scoped settings.</summary>
          public void Save() {
            this.__Load();
        """);
      AppendSave(sb, settings, Field);
      AppendColors(sb, settings);
      sb.AppendLine("}");
      return sb.ToString();
    }

    // The JSON reading of Reload, from inside its try block to the end of its catch.
    private static void AppendLoad(StringBuilder sb, List<Setting> settings, Func<Setting, string> member) {
      var index = 0;
      foreach (var item in settings.Where(s => s.User && (s.Supported || s.Written is null))) {
        var variable = "value" + index++;
        sb.AppendLine($"      if (root.TryGetProperty({Quote(item.Name)}, out var {variable}) && {variable}.ValueKind == global::System.Text.Json.JsonValueKind.String)");
        sb.AppendLine($"        {member(item)} = {Read(item, variable + ".GetString()!")};");
      }
      sb.AppendLine("""
            } catch (global::System.Exception error) when (error is global::System.Text.Json.JsonException or global::System.IO.IOException or global::System.UnauthorizedAccessException or global::System.FormatException or global::System.OverflowException) {
              this.__Defaults();
            }
        """);
    }

    // The body of Save after its opening line, to the end of the method.
    private static void AppendSave(StringBuilder sb, List<Setting> settings, Func<Setting, string> member) {
      sb.AppendLine("""
            var file = __File;
            global::System.IO.Directory.CreateDirectory(global::System.IO.Path.GetDirectoryName(file)!);
            var temp = file + "." + global::System.Guid.NewGuid().ToString("N");
            try {
              using (var stream = global::System.IO.File.Open(temp, global::System.IO.FileMode.CreateNew, global::System.IO.FileAccess.Write))
              using (var json = new global::System.Text.Json.Utf8JsonWriter(stream)) {
                json.WriteStartObject();
        """);
      foreach (var item in settings.Where(s => s.User && (s.Supported || s.Written is null))) {
        var expression = member(item);
        var write = item.Conversion switch {
          "String" or null => expression,
          "Color" => $"__ColorText({expression})",
          "DateTime" or "DateTimeOffset" => expression + ".ToString(\"O\", global::System.Globalization.CultureInfo.InvariantCulture)",
          _ => $"global::System.Convert.ToString({expression}, global::System.Globalization.CultureInfo.InvariantCulture)",
        };
        sb.AppendLine($"        json.WriteString({Quote(item.Name)}, {write});");
      }
      sb.AppendLine("""
                json.WriteEndObject();
              }
              global::System.IO.File.Move(temp, file, overwrite: true);
            } finally {
              global::System.IO.File.Delete(temp);
            }
          }
        """);
    }

    // A colour as the WinForms settings write it: a known colour's name, else "A, R, G, B"; both read back.
    private static void AppendColors(StringBuilder sb, List<Setting> settings) {
      if (!settings.Any(s => s.Conversion == "Color"))
        return;
      sb.AppendLine("""

          private static string __ColorText(global::System.Drawing.Color color)
            => color.IsNamedColor ? color.Name : $"{color.A}, {color.R}, {color.G}, {color.B}";

          private static global::System.Drawing.Color __Color(string text) {
            text = text.Trim();
            if (text.Length == 0)
              return default;
            if (text[0] == '#')
              return global::System.Drawing.Color.FromArgb(unchecked((int)(global::System.Convert.ToUInt32(text[1..], 16) | (text.Length <= 7 ? 0xFF000000u : 0u))));
            var parts = text.Split(',');
            if (parts.Length is 3 or 4) {
              var values = global::System.Array.ConvertAll(parts, p => int.Parse(p, global::System.Globalization.CultureInfo.InvariantCulture));
              return values.Length == 3 ? global::System.Drawing.Color.FromArgb(values[0], values[1], values[2]) : global::System.Drawing.Color.FromArgb(values[0], values[1], values[2], values[3]);
            }
            var named = global::System.Drawing.Color.FromName(text);
            return named.IsKnownColor ? named : throw new global::System.FormatException(text + " is no colour.");
          }
        """);
    }

    /// <summary>Whether <paramref name="text"/> reads as a colour the way the generated <c>__Color</c> reads it.</summary>
    public static bool IsColor(string text) {
      text = text.Trim();
      if (text.StartsWith('#'))
        return text.Length is 7 or 9 && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _);
      var parts = text.Split(',');
      if (parts.Length is 3 or 4)
        return parts.All(p => int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v is >= 0 and <= 255);
      return System.Drawing.Color.FromName(text).IsKnownColor;
    }

    private static string Read(Setting item, string expression) {
      if (item.Conversion is null)
        return item.Written is null ? expression : "default!";
      if (item.Conversion == "String")
        return expression;
      if (expression == "\"\"")
        return "default";
      if (item.Conversion == "Color")
        return $"__Color({expression})";
      var extra = item.Conversion is "Boolean" or "Char" or "Guid" ? "" : ", global::System.Globalization.CultureInfo.InvariantCulture";
      if (item.Conversion == "DateTime")
        extra += ", global::System.Globalization.DateTimeStyles.RoundtripKind";
      return $"{item.TypeName}.Parse({expression}{extra})";
    }
  }
}
