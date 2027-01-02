using System.Drawing;
using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms;

// Saving and restoring where a form's tool strips are (#349), as Windows Forms' ToolStripManager.SaveSettings/LoadSettings.
public static partial class ToolStripManager {
  /// <summary>The folder the settings files go to instead of the user's, for tests.</summary>
  internal static string? SettingsFolder;

  /// <summary>Saves where every named tool strip of <paramref name="targetForm"/> is, under the form's type name.</summary>
  public static void SaveSettings(Form targetForm) {
    ArgumentNullException.ThrowIfNull(targetForm);
    SaveSettings(targetForm, KeyOf(targetForm));
  }

  /// <summary>
  /// Saves where every named tool strip of <paramref name="targetForm"/> is, under <paramref name="key"/>: its panel, its
  /// location, whether it is shown, and the order of its named items. A strip without a <see cref="Control.Name"/> is skipped.
  /// </summary>
  public static void SaveSettings(Form targetForm, string key) {
    ArgumentNullException.ThrowIfNull(targetForm);
    ArgumentException.ThrowIfNullOrEmpty(key);
    StringBuilder text = new();
    foreach (var strip in StripsOf(targetForm)) {
      text.Append(Escape(strip.Name)).Append('\t')
          .Append(Escape(strip.Parent is ToolStripPanel panel ? PanelKey(panel) : string.Empty)).Append('\t')
          .Append(strip.Left.ToString(CultureInfo.InvariantCulture)).Append('\t')
          .Append(strip.Top.ToString(CultureInfo.InvariantCulture)).Append('\t')
          .Append(strip.IsVisibleLocal ? '1' : '0').Append('\t');
      var items = strip.Items;
      for (var i = 0; i < items.Count; ++i) {
        if (i > 0)
          text.Append(',');

        text.Append(Escape(items[i].Name ?? string.Empty));
      }

      text.Append('\n');
    }

    File.WriteAllText(PathOf(key), text.ToString(), Encoding.UTF8);
  }

  /// <summary>Restores the tool strips of <paramref name="targetForm"/> saved under the form's type name.</summary>
  public static void LoadSettings(Form targetForm) {
    ArgumentNullException.ThrowIfNull(targetForm);
    LoadSettings(targetForm, KeyOf(targetForm));
  }

  /// <summary>
  /// Restores the tool strips of <paramref name="targetForm"/> saved under <paramref name="key"/>: each named strip
  /// rejoins its panel at its location (or moves there outside a panel) and is shown or hidden as it was; a strip
  /// that lets its items be reordered (<see cref="ToolStripBase.AllowItemReorder"/>) gets their order back. Nothing
  /// saved under the key, nothing changes.
  /// </summary>
  public static void LoadSettings(Form targetForm, string key) {
    ArgumentNullException.ThrowIfNull(targetForm);
    ArgumentException.ThrowIfNullOrEmpty(key);
    var path = PathOf(key);
    if (!File.Exists(path))
      return;

    var strips = StripsOf(targetForm);
    var panels = PanelsOf(targetForm);
    foreach (var line in File.ReadAllLines(path, Encoding.UTF8)) {
      var fields = line.Split('\t');
      if (fields.Length < 6
          || !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var x)
          || !int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var y))
        continue;

      var name = Unescape(fields[0]);
      var strip = strips.Find(s => s.Name == name);
      if (strip is null)
        continue;

      strip.Visible = fields[4] == "1";
      var panelKey = Unescape(fields[1]);
      if (panelKey.Length > 0 && panels.Find(p => PanelKey(p) == panelKey) is { } panel)
        panel.Join(strip, x, y);
      else if (strip.Parent is not ToolStripPanel)
        strip.Location = new Point(x, y);

      if (strip.AllowItemReorder && fields[5].Length > 0)
        Reorder(strip, fields[5].Split(','));
    }
  }

  /// <summary>Puts the strip's items with the saved names in the saved order; items not named keep their places after them.</summary>
  private static void Reorder(ToolStripBase strip, string[] names) {
    var items = strip.Items;
    var at = 0;
    foreach (var escaped in names) {
      var name = Unescape(escaped);
      if (name.Length == 0)
        continue;

      for (var i = at; i < items.Count; ++i) {
        if (items[i].Name != name)
          continue;

        if (i != at) {
          var item = items[i];
          items.RemoveAt(i);
          items.Insert(at, item);
        }

        ++at;
        break;
      }
    }
  }

  /// <summary>The default key: the form's type name, as in Windows Forms.</summary>
  private static string KeyOf(Form form) => form.GetType().FullName ?? form.GetType().Name;

  private static string PathOf(string key) {
    var folder = SettingsFolder ?? Path.Join(Application.LocalUserAppDataPath, "ToolStripSettings");
    Directory.CreateDirectory(folder);
    StringBuilder file = new(key.Length + 10);
    foreach (var c in key)
      file.Append(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_');

    return Path.Join(folder, file.Append(".toolstrips").ToString());
  }

  /// <summary>A panel's name; a container's edge panel by the container's name and its edge.</summary>
  private static string PanelKey(ToolStripPanel panel) {
    if (panel.Parent is ToolStripContainer container) {
      var edge = ReferenceEquals(panel, container.TopToolStripPanel) ? "Top"
        : ReferenceEquals(panel, container.BottomToolStripPanel) ? "Bottom"
        : ReferenceEquals(panel, container.LeftToolStripPanel) ? "Left"
        : "Right";
      return container.Name + "." + edge;
    }

    return panel.Name;
  }

  /// <summary>The named strips on <paramref name="form"/>, top to bottom of its control tree.</summary>
  private static List<ToolStripBase> StripsOf(Form form) {
    List<ToolStripBase> strips = [];
    Walk(form, c => {
      if (c is ToolStripBase { Name.Length: > 0 } strip)
        strips.Add(strip);
    });
    return strips;
  }

  private static List<ToolStripPanel> PanelsOf(Form form) {
    List<ToolStripPanel> panels = [];
    Walk(form, c => {
      if (c is ToolStripPanel panel)
        panels.Add(panel);
    });
    return panels;
  }

  private static void Walk(Control control, Action<Control> visit) {
    var children = control.Controls;
    for (var i = 0; i < children.Count; ++i) {
      visit(children[i]);
      Walk(children[i], visit);
    }
  }

  private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace(",", "\\c");

  private static string Unescape(string value) {
    if (value.IndexOf('\\') < 0)
      return value;

    StringBuilder text = new(value.Length);
    for (var i = 0; i < value.Length; ++i) {
      if (value[i] != '\\' || i + 1 == value.Length) {
        text.Append(value[i]);
        continue;
      }

      text.Append(value[++i] switch { 't' => '\t', 'n' => '\n', 'c' => ',', var c => c });
    }

    return text.ToString();
  }
}
