using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Design;

/// <summary>The designer's own rules; <c>docs/designer-rules.md</c> describes each.</summary>
internal static class BuiltinRules {
  public static IReadOnlyList<DesignRule> Create() => [
    new ImageWithoutAccessibleName(),
    new DuplicateAccessKey(),
    new OutsideContainer(),
    new ZeroSize(),
    new FastTimer(),
  ];

  private static HashSet<string> Set(params string[] names) => new(names, StringComparer.Ordinal);

  /// <summary>A component name as words for a default accessible name: <c>savePictureBox1</c> → <c>Save picture box 1</c>, <c>OKButton</c> → <c>Ok button</c>.</summary>
  internal static string Words(string name) {
    var sb = new StringBuilder();
    for (var i = 0; i < name.Length; ++i) {
      var c = name[i];
      if (c == '_') {
        sb.Append(' ');
        continue;
      }

      var boundary = i > 0 && (
        (char.IsUpper(c) && !char.IsUpper(name[i - 1]))
        || (char.IsDigit(c) && !char.IsDigit(name[i - 1]))
        || (char.IsLetter(c) && char.IsDigit(name[i - 1]))
        || (char.IsUpper(c) && char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1])));
      if (boundary && sb.Length > 0 && sb[^1] != ' ')
        sb.Append(' ');

      sb.Append(sb.Length == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
    }

    return sb.ToString().Trim();
  }

  /// <summary>NFD1001: an image-only control (a picture box, or a button with an image and no text) has no accessible name, so a screen reader announces nothing useful.</summary>
  private sealed class ImageWithoutAccessibleName() : DesignRule("NFD1001", "Image-only control without an accessible name", "Accessibility", DesignRuleSeverity.Warning) {
    private static readonly HashSet<string> _Properties = Set("Text", "Image", "ImageIndex", "ImageKey", "AccessibleName");

    public override IReadOnlySet<string> Properties => _Properties;

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      if (context.ControlOf(component.Name) is not { } control || component.Name == DesignDocument.RootName)
        yield break;

      var imageOnly = control switch {
        PictureBox => true,
        Button or CheckBox or RadioButton or Label or DropDownButtonBase => string.IsNullOrEmpty(control.Text)
          && context.Document.Statements.Any(s => s.Target == component.Name
            && s.Kind is DesignStatementKind.Property or DesignStatementKind.Opaque
            && s.Member is "Image" or "ImageIndex" or "ImageKey"),
        _ => false,
      };
      if (!imageOnly || !string.IsNullOrWhiteSpace(control.AccessibleName))
        yield break;

      var name = Words(component.Name);
      yield return this.Finding(component, "AccessibleName",
        $"{component.Name} shows only an image; give it an AccessibleName so screen readers can announce it.",
        new DesignFix($"Set AccessibleName to \"{name}\"", "property.set", new() {
          ["component"] = component.Name,
          ["property"] = "AccessibleName",
          ["value"] = name,
        }));
    }
  }

  /// <summary>The access key of a text: the character after a single <c>&amp;</c> (<c>&amp;&amp;</c> is a literal ampersand), upper-cased; <see langword="null"/> without one.</summary>
  internal static char? AccessKey(string? text) {
    if (text is null)
      return null;

    for (var i = 0; i < text.Length - 1; ++i)
      if (text[i] == '&') {
        if (text[i + 1] == '&') {
          ++i;
          continue;
        }

        return char.ToUpperInvariant(text[i + 1]);
      }

    return null;
  }

  /// <summary>A text with its access key moved to the first letter or digit that is not taken, or <see langword="null"/> when every one is.</summary>
  internal static string? WithFreeAccessKey(string text, IReadOnlySet<char> taken) {
    // The text without its access-key marker, and where each of its characters came from.
    var plain = new StringBuilder();
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] == '&') {
        if (i + 1 < text.Length && text[i + 1] == '&') {
          plain.Append("&&");
          ++i;
        }

        continue;
      }

      plain.Append(text[i]);
    }

    var s = plain.ToString();
    for (var i = 0; i < s.Length; ++i) {
      if (s[i] == '&') {
        ++i;
        continue;
      }

      if (char.IsLetterOrDigit(s[i]) && !taken.Contains(char.ToUpperInvariant(s[i])))
        return s[..i] + "&" + s[i..];
    }

    return null;
  }

  /// <summary>
  /// NFD1002: two controls of a form share an access key (<c>&amp;Save</c> and <c>&amp;Search</c>), so Alt+S
  /// reaches only one of them. A label's key counts too: it moves the focus to the control after it.
  /// Every control after the first that uses the key is reported, with a free letter of its text.
  /// </summary>
  private sealed class DuplicateAccessKey() : DesignRule("NFD1002", "Access key used twice", "Accessibility", DesignRuleSeverity.Warning) {
    private static readonly HashSet<string> _Properties = Set("Text");

    public override IReadOnlySet<string> Properties => _Properties;

    public override bool WatchesForm => true;

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      if (component.Name == DesignDocument.RootName || context.ControlOf(component.Name) is not { } control || AccessKey(control.Text) is not { } key)
        yield break;

      var keys = context.Document.Components
        .Where(c => c.Name != DesignDocument.RootName)
        .Select(c => (c.Name, Key: context.ControlOf(c.Name) is { } other ? AccessKey(other.Text) : null))
        .Where(c => c.Key is not null)
        .ToList();
      var first = keys.First(k => k.Key == key).Name;
      if (first == component.Name)
        yield break;

      var taken = keys.Where(k => k.Name != component.Name).Select(k => k.Key!.Value).ToHashSet();
      var label = $"Alt+{key}";
      List<DesignFix> fixes = [];
      if (WithFreeAccessKey(control.Text, taken) is { } fixedText)
        fixes.Add(new($"Set Text to \"{fixedText}\" (Alt+{AccessKey(fixedText)})", "property.set", new() {
          ["component"] = component.Name,
          ["property"] = "Text",
          ["value"] = fixedText,
        }));

      yield return this.Finding(component, "Text",
        $"{component.Name} (\"{control.Text}\") and {first} both use {label}; only one of them gets it." + (fixes.Count > 0 ? $" Free: Alt+{AccessKey(((string)fixes[0].Arguments["value"]!))}." : " Every letter of its text is taken."),
        [.. fixes]);
    }
  }

  /// <summary>NFD2001: an undocked control reaches past its container's client area, so part of it is clipped.</summary>
  private sealed class OutsideContainer() : DesignRule("NFD2001", "Control outside its container", "Layout", DesignRuleSeverity.Warning) {
    private static readonly HashSet<string> _Properties = Set("Location", "Size", "ClientSize", "Bounds", "Left", "Top", "Width", "Height", "Dock", "Padding", "Visible", "AutoSize", "Controls");

    public override IReadOnlySet<string> Properties => _Properties;

    public override bool WatchesRelatives => true;

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      if (component.Name == DesignDocument.RootName
          || context.ControlOf(component.Name) is not { Parent: { } parent } control
          || control.Dock != DockStyle.None)
        yield break;

      var client = parent.Size;
      var bounds = control.Bounds;
      if (client.Width <= 0 || client.Height <= 0 || new Rectangle(Point.Empty, client).Contains(bounds))
        yield break;

      var container = context.Scene.ParentOf(component.Name) is { } owner && owner != DesignDocument.RootName ? owner : "the form";
      List<DesignFix> fixes = [];
      if (bounds.Width <= client.Width && bounds.Height <= client.Height) {
        var x = Math.Clamp(bounds.X, 0, client.Width - bounds.Width);
        var y = Math.Clamp(bounds.Y, 0, client.Height - bounds.Height);
        fixes.Add(new($"Move inside {container}", "component.move", new() {
          ["moves"] = new JsonArray(new JsonObject { ["component"] = component.Name, ["x"] = x, ["y"] = y }),
        }));
      }

      var left = Math.Clamp(bounds.X, 0, client.Width - 1);
      var top = Math.Clamp(bounds.Y, 0, client.Height - 1);
      fixes.Add(new($"Shrink to fit {container}", "component.resize", new() {
        ["changes"] = new JsonArray(new JsonObject {
          ["component"] = component.Name,
          ["x"] = left,
          ["y"] = top,
          ["width"] = Math.Max(1, Math.Min(bounds.Width, client.Width - left)),
          ["height"] = Math.Max(1, Math.Min(bounds.Height, client.Height - top)),
        }),
      }));

      yield return this.Finding(component, "Location",
        string.Create(CultureInfo.InvariantCulture, $"{component.Name} ({bounds.X}, {bounds.Y}, {bounds.Width}×{bounds.Height}) reaches outside {container} ({client.Width}×{client.Height}); the part outside is clipped."),
        [.. fixes]);
    }
  }

  /// <summary>NFD2002: a visible control has no width or no height, so it cannot be seen or clicked.</summary>
  private sealed class ZeroSize() : DesignRule("NFD2002", "Control with zero width or height", "Layout", DesignRuleSeverity.Warning) {
    private static readonly HashSet<string> _Properties = Set("Size", "ClientSize", "Bounds", "Width", "Height", "Dock", "AutoSize", "Visible");

    public override IReadOnlySet<string> Properties => _Properties;

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      if (component.Name == DesignDocument.RootName
          || context.ControlOf(component.Name) is not { } control
          || control.Dock != DockStyle.None
          || component.Properties.All(p => p.Name != "Size")
          || (control.Width > 0 && control.Height > 0))
        yield break;

      yield return this.Finding(component, "Size",
        $"{component.Name} is {control.Width}×{control.Height}, so it cannot be seen or clicked.",
        new DesignFix("Reset Size", "property.reset", new() { ["component"] = component.Name, ["property"] = "Size" }));
    }
  }

  /// <summary>NFD3001: a timer ticks faster than a 60 Hz screen refreshes, which keeps the CPU awake for nothing visible.</summary>
  private sealed class FastTimer() : DesignRule("NFD3001", "Timer faster than the screen", "Resources", DesignRuleSeverity.Suggestion) {
    internal const int Minimum = 16;
    private static readonly HashSet<string> _Properties = Set("Interval");

    public override IReadOnlySet<string> Properties => _Properties;

    public override bool AppliesTo(DesignComponent component, DesignRuleContext context)
      => DesignScene.Resolve(context.Catalog, component.TypeName) is { } type && type.Type == typeof(Timer);

    public override IEnumerable<DesignFinding> Check(DesignComponent component, DesignRuleContext context) {
      if (DesignRuleContext.ValueOf(component, "Interval") is not { } value
          || !int.TryParse(value.Plain.Code, NumberStyles.Integer, CultureInfo.InvariantCulture, out var interval)
          || interval >= Minimum)
        yield break;

      yield return this.Finding(component, "Interval",
        string.Create(CultureInfo.InvariantCulture, $"{component.Name} ticks every {interval} ms, faster than a 60 Hz screen refreshes; {Minimum} ms looks the same and wakes the CPU less."),
        new DesignFix(string.Create(CultureInfo.InvariantCulture, $"Set Interval to {Minimum}"), "property.set", new() {
          ["component"] = component.Name,
          ["property"] = "Interval",
          ["value"] = Minimum,
        }));
    }
  }
}
