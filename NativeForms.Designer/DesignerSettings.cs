using System.Drawing;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hawkynt.NativeForms.Designer;

/// <summary>Which theme a part of the designer shows.</summary>
internal enum DesignerThemeChoice {
  /// <summary>The desktop's: light or dark as it is, high contrast when it is.</summary>
  System,

  /// <summary>Light.</summary>
  Light,

  /// <summary>Dark.</summary>
  Dark,
}

/// <summary>
/// The designer's per-user settings: the chrome theme, the accent colour, the form preview's theme, the
/// pane layout and the recently opened forms.
/// They live in <c>settings.json</c> under the user's application-data folder
/// (<c>NativeForms/Designer</c>), or at <c>NATIVEFORMS_DESIGNER_SETTINGS</c> when that is set. A missing
/// or unreadable file gives the defaults: System, the desktop's accent, System.
/// </summary>
internal sealed class DesignerSettings {
  /// <summary>The environment variable that points the settings at another file (tests, portable installs).</summary>
  public const string PathVariable = "NATIVEFORMS_DESIGNER_SETTINGS";

  /// <summary>The designer chrome's theme.</summary>
  public DesignerThemeChoice Theme { get; set; } = DesignerThemeChoice.System;

  /// <summary>The accent colour, or <see langword="null"/> for the desktop's.</summary>
  public Color? Accent { get; set; }

  /// <summary>The theme the design surface previews the form in; System is the theme the app will run in.</summary>
  public DesignerThemeChoice FormPreview { get; set; } = DesignerThemeChoice.System;

  /// <summary>
  /// The translation-suggestion provider the resource editor offers (#234), by name (<c>pseudo</c>);
  /// <see langword="null"/>, the default, offers none and calls nothing.
  /// </summary>
  public string? TranslationProvider { get; set; }

  /// <summary>The panes' arrangement as <see cref="DockPanel.SaveLayout"/> wrote it, or <see langword="null"/> for the default layout.</summary>
  public string? Layout { get; set; }

  /// <summary>The recently opened forms as <see cref="RecentItems.Save"/> wrote them, or <see langword="null"/>.</summary>
  public string? Recent { get; set; }

  /// <summary>Whether rulers frame the design surface; on by default.</summary>
  public bool ShowRulers { get; set; } = true;

  /// <summary>Whether the layout grid shows as dots on the form; off by default.</summary>
  public bool ShowGrid { get; set; }

  /// <summary>Whether the selected control shows its margin, border, padding, anchors and dock; on by default.</summary>
  public bool ShowBoxModel { get; set; } = true;

  /// <summary>The layout grid's pitch in pixels, for the dots and for snapping to the grid; 8 by default.</summary>
  public int GridSize { get; set; } = 8;

  /// <summary>The settings file: <see cref="PathVariable"/>, else <c>settings.json</c> in the user's application-data folder.</summary>
  public static string DefaultPath
    => Environment.GetEnvironmentVariable(PathVariable) is { Length: > 0 } path
      ? path
      : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NativeForms", "Designer", "settings.json");

  /// <summary>Reads settings; the defaults for a missing, unreadable or malformed file, and per unknown value.</summary>
  public static DesignerSettings Load(string path) {
    ArgumentNullException.ThrowIfNull(path);
    var settings = new DesignerSettings();
    JsonObject? root;
    try {
      root = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
      root = null;
    }

    if (root is null)
      return settings;

    settings.Theme = Choice(root["theme"], settings.Theme);
    settings.FormPreview = Choice(root["formPreview"], settings.FormPreview);
    settings.Accent = ParseColor(Text(root["accent"]));
    settings.TranslationProvider = Text(root["translationProvider"]) is { Length: > 0 } provider ? provider : null;
    settings.Layout = Raw(root["layout"]);
    settings.Recent = Raw(root["recent"]);
    settings.ShowRulers = Flag(root["rulers"], settings.ShowRulers);
    settings.ShowGrid = Flag(root["grid"], settings.ShowGrid);
    settings.ShowBoxModel = Flag(root["boxModel"], settings.ShowBoxModel);
    settings.GridSize = root["gridSize"] is JsonValue size && size.TryGetValue<int>(out var pitch) && pitch is >= 2 and <= 100 ? pitch : settings.GridSize;
    return settings;
  }

  private static bool Flag(JsonNode? node, bool fallback)
    => node is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : fallback;

  /// <summary>Writes the settings, creating the folder; failures are swallowed, as a lost preference is no reason to fail.</summary>
  /// <returns>Whether the file was written.</returns>
  public bool Save(string path) {
    ArgumentNullException.ThrowIfNull(path);
    var root = new JsonObject {
      ["theme"] = Name(this.Theme),
      ["accent"] = this.Accent is { } accent ? FormatColor(accent) : null,
      ["formPreview"] = Name(this.FormPreview),
      ["layout"] = this.Layout,
      ["recent"] = this.Recent,
      ["rulers"] = this.ShowRulers,
      ["grid"] = this.ShowGrid,
      ["boxModel"] = this.ShowBoxModel,
      ["gridSize"] = this.GridSize,
    };
    if (this.TranslationProvider is { Length: > 0 } provider)
      root["translationProvider"] = provider;

    try {
      if (System.IO.Path.GetDirectoryName(path) is { Length: > 0 } folder)
        Directory.CreateDirectory(folder);

      File.WriteAllText(path, root.ToJsonString(new() { WriteIndented = true }) + Environment.NewLine);
      return true;
    } catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
      return false;
    }
  }

  /// <summary><c>#RRGGBB</c>.</summary>
  public static string FormatColor(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

  /// <summary>An opaque colour from <c>#RRGGBB</c>, or <see langword="null"/>.</summary>
  public static Color? ParseColor(string? text)
    => text is { Length: 7 } && text[0] == '#' && int.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
      ? Color.FromArgb(unchecked((int)0xFF000000) | rgb)
      : null;

  private static string Name(DesignerThemeChoice choice) => choice switch {
    DesignerThemeChoice.Light => "light",
    DesignerThemeChoice.Dark => "dark",
    _ => "system",
  };

  private static DesignerThemeChoice Choice(JsonNode? node, DesignerThemeChoice fallback) => Text(node)?.ToLowerInvariant() switch {
    "system" => DesignerThemeChoice.System,
    "light" => DesignerThemeChoice.Light,
    "dark" => DesignerThemeChoice.Dark,
    _ => fallback,
  };

  private static string? Raw(JsonNode? node)
    => node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0 ? text : null;

  private static string? Text(JsonNode? node)
    => node is JsonValue value && value.TryGetValue<string>(out var text) ? text.Trim() : null;
}
