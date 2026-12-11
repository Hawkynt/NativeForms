using System.Text;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The severity of each designer rule for one designer file, read from <c>.editorconfig</c> keys:
/// <code>
/// [*.Designer.cs]
/// nativeforms_designer.rule.NFD2001.severity = error
/// nativeforms_designer.rule.NFD1001.severity = none
/// </code>
/// Values are <c>none</c> (or <c>silent</c>), <c>suggestion</c> (or <c>info</c>), <c>warning</c>,
/// <c>error</c>, and <c>default</c> for the rule's own. Files are read as EditorConfig does: from the
/// file's folder upwards until one says <c>root = true</c>, the closer file and the later section winning.
/// Section globs support <c>*</c>, <c>**</c>, <c>?</c>, <c>[…]</c> and <c>{a,b}</c>.
/// </summary>
public sealed class DesignRuleSettings {
  private const string KeyPrefix = "nativeforms_designer.rule.";
  private const string KeySuffix = ".severity";

  private readonly Dictionary<string, DesignRuleSeverity> _severities;

  private DesignRuleSettings(Dictionary<string, DesignRuleSeverity> severities) => _severities = severities;

  /// <summary>No configuration: every rule at its default severity.</summary>
  public static DesignRuleSettings Default { get; } = new(new(StringComparer.OrdinalIgnoreCase));

  /// <summary>The configured rule ids and their severities.</summary>
  public IReadOnlyDictionary<string, DesignRuleSeverity> Severities => _severities;

  /// <summary>The severity a rule runs at: the configured one, else its default.</summary>
  public DesignRuleSeverity SeverityOf(DesignRule rule) {
    ArgumentNullException.ThrowIfNull(rule);
    return _severities.TryGetValue(rule.Id, out var severity) ? severity : rule.DefaultSeverity;
  }

  /// <summary>The settings one <c>.editorconfig</c> text gives a file.</summary>
  /// <param name="editorConfig">The file's text.</param>
  /// <param name="relativePath">The designer file's path relative to the <c>.editorconfig</c>'s folder, with <c>/</c> separators (<c>Forms/MainForm.Designer.cs</c>).</param>
  public static DesignRuleSettings Parse(string editorConfig, string relativePath) {
    ArgumentNullException.ThrowIfNull(editorConfig);
    ArgumentNullException.ThrowIfNull(relativePath);
    Dictionary<string, DesignRuleSeverity> result = new(StringComparer.OrdinalIgnoreCase);
    Apply(editorConfig, relativePath, result, out _);
    return new(result);
  }

  /// <summary>The settings of a designer file from the <c>.editorconfig</c> files above it.</summary>
  /// <param name="designerFile">The designer file's path.</param>
  public static DesignRuleSettings Load(string designerFile) {
    ArgumentNullException.ThrowIfNull(designerFile);
    var full = Path.GetFullPath(designerFile);
    List<(string Text, string Relative)> files = [];
    for (var dir = Path.GetDirectoryName(full); dir is not null; dir = Path.GetDirectoryName(dir)) {
      var config = Path.Combine(dir, ".editorconfig");
      if (!File.Exists(config))
        continue;

      string text;
      try {
        text = File.ReadAllText(config);
      } catch (IOException) {
        continue;
      } catch (UnauthorizedAccessException) {
        continue;
      }

      files.Add((text, Path.GetRelativePath(dir, full).Replace('\\', '/')));
      if (IsRoot(text))
        break;
    }

    Dictionary<string, DesignRuleSeverity> result = new(StringComparer.OrdinalIgnoreCase);
    for (var i = files.Count - 1; i >= 0; --i)
      Apply(files[i].Text, files[i].Relative, result, out _);

    return new(result);
  }

  private static bool IsRoot(string text) {
    Apply(text, string.Empty, new(StringComparer.OrdinalIgnoreCase), out var root);
    return root;
  }

  private static void Apply(string text, string relativePath, Dictionary<string, DesignRuleSeverity> result, out bool root) {
    root = false;
    bool? inSection = null;
    foreach (var raw in text.Split('\n')) {
      var line = raw.Trim();
      if (line.Length == 0 || line[0] is '#' or ';')
        continue;

      if (line[0] == '[') {
        var end = line.LastIndexOf(']');
        inSection = end > 1 && Matches(line[1..end], relativePath);
        continue;
      }

      var equals = line.IndexOf('=');
      if (equals <= 0)
        continue;

      var key = line[..equals].Trim().ToLowerInvariant();
      var value = line[(equals + 1)..].Trim().ToLowerInvariant();
      if (inSection is null) {
        if (key == "root")
          root = value == "true";

        continue;
      }

      if (inSection != true || !key.StartsWith(KeyPrefix, StringComparison.Ordinal) || !key.EndsWith(KeySuffix, StringComparison.Ordinal))
        continue;

      var id = key[KeyPrefix.Length..^KeySuffix.Length].ToUpperInvariant();
      if (id.Length == 0)
        continue;

      switch (value) {
        case "none" or "silent":
          result[id] = DesignRuleSeverity.None;
          break;
        case "suggestion" or "info":
          result[id] = DesignRuleSeverity.Suggestion;
          break;
        case "warning":
          result[id] = DesignRuleSeverity.Warning;
          break;
        case "error":
          result[id] = DesignRuleSeverity.Error;
          break;
        case "default":
          result.Remove(id);
          break;
      }
    }
  }

  /// <summary>Whether an EditorConfig section glob matches a path relative to its file's folder.</summary>
  internal static bool Matches(string glob, string relativePath) {
    // A glob without a slash matches the file name in any folder; with one, the path from the file's folder.
    if (glob.StartsWith('/'))
      glob = glob[1..];
    else if (!glob.Contains('/'))
      glob = "**/" + glob;

    return Regex.IsMatch(relativePath, "^" + ToRegex(glob) + "$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
  }

  private static string ToRegex(string glob) {
    var sb = new StringBuilder();
    var braces = 0;
    for (var i = 0; i < glob.Length; ++i) {
      var c = glob[i];
      switch (c) {
        case '*' when i + 1 < glob.Length && glob[i + 1] == '*':
          ++i;
          if (i + 1 < glob.Length && glob[i + 1] == '/') {
            ++i;
            sb.Append("(?:.*/)?");
          } else
            sb.Append(".*");

          break;
        case '*':
          sb.Append("[^/]*");
          break;
        case '?':
          sb.Append("[^/]");
          break;
        case '[': {
          var close = glob.IndexOf(']', i + 1);
          if (close < 0) {
            sb.Append(@"\[");
            break;
          }

          var set = glob[(i + 1)..close];
          sb.Append('[').Append(set.StartsWith('!') ? "^" + Regex.Escape(set[1..]) : Regex.Escape(set)).Append(']');
          i = close;
          break;
        }
        case '{':
          ++braces;
          sb.Append("(?:");
          break;
        case '}' when braces > 0:
          --braces;
          sb.Append(')');
          break;
        case ',' when braces > 0:
          sb.Append('|');
          break;
        case '\\' when i + 1 < glob.Length:
          sb.Append(Regex.Escape(glob[++i].ToString()));
          break;
        default:
          sb.Append(Regex.Escape(c.ToString()));
          break;
      }
    }

    return sb.ToString();
  }
}
