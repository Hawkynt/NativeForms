using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// The designer's icon set: semantic names (<c>Save</c>, <c>Undo</c>, <c>AlignLeft</c>, <c>Event</c>,
/// <c>Binding</c>, <c>Method</c>…) mapped to pre-rendered PNGs at 16, 20, 24, 32 and 48 px, embedded in
/// the tool. Command and toolbox icons come from Fluent UI System Icons (MIT) and are monochrome
/// template images, tinted with the theme's text colour; colourful accents come from Fluent Emoji (MIT,
/// Flat style). <c>Icons/icons.txt</c> lists every icon and its source, <c>Icons/rasterize.sh</c>
/// renders them, and <c>THIRD-PARTY-NOTICE.FluentUI.txt</c> / <c>.FluentEmoji.txt</c> carry the licences.
/// </summary>
/// <remarks>
/// System emoji fonts are not used for the designer's own chrome: they differ between platforms, Linux may
/// lack a colour emoji font, and Windows has no country flags. Emoji typed into a <c>Text</c> property still
/// render through the toolkit's colour-emoji path, so the surface shows them as the app will.
/// </remarks>
internal static class DesignerIcons {
  /// <summary>A monochrome icon in a severity colour; <see langword="null"/> without a backend (headless).</summary>
  public static IImage? TintedIcon(string key, Color color) {
    try {
      var backend = BackendRegistry.Resolve();
      var (width, height, argb) = ImageDecoder.DecodePng(DesignerIcons.Png(key, 16));
      var rgb = color.ToArgb() & 0x00FFFFFF;
      for (var i = 0; i < argb.Length; ++i)
        argb[i] = (argb[i] & unchecked((int)0xFF000000)) | rgb;

      return backend.CreateImage(width, height, argb);
    } catch (PlatformNotSupportedException) {
      return null;
    }
  }

  /// <summary>The pixel sizes every icon is rendered at.</summary>
  public static readonly int[] Sizes = [16, 20, 24, 32, 48];

  /// <summary>The icon a toolbox type gets when neither its <c>[DesignerIcon]</c> key nor its name maps to one.</summary>
  public const string Fallback = "Component";

  private const string Prefix = "icons.";

  /// <summary>The colour (emoji) icons; every other icon is a monochrome template.</summary>
  private static readonly HashSet<string> _Colour = new(StringComparer.Ordinal) {
    "Welcome", "Palette", "Tools", "Launch", "Idea", "Package", "World", "Puzzle", "Gear", "FolderAccent", "Page",
    "Measure", "Celebrate", "Caution", "Lightning", "Chart",
  };

  /// <summary>The toolkit's types (and the designer's own roots) by the icon they show in the toolbox and outline.</summary>
  private static readonly Dictionary<string, string> _TypeIcons = new(StringComparer.Ordinal) {
    ["Button"] = "Button", ["DropDownButton"] = "Button", ["SplitButton"] = "Button", ["MenuButton"] = "Menu",
    ["CheckBox"] = "CheckBox", ["RadioButton"] = "RadioButton", ["ToggleSwitch"] = "Toggle", ["SegmentedControl"] = "Toggle",
    ["Label"] = "Label", ["IconLabel"] = "Label", ["LinkLabel"] = "Binding", ["InfoBar"] = "Info",
    ["TextBox"] = "TextBox", ["MaskedTextBox"] = "TextBox", ["SearchBox"] = "Search", ["RichTextBox"] = "RichTextBox", ["CodeTextBox"] = "Code",
    ["ComboBox"] = "ComboBox", ["CulturePicker"] = "ResourceFile", ["FilePicker"] = "Folder", ["FolderPicker"] = "Folder", ["ColorPicker"] = "Color",
    ["ListBox"] = "ListBox", ["CheckedListBox"] = "ListBox", ["ListView"] = "ListBox", ["TokenBox"] = "Tags",
    ["TreeView"] = "TreeView", ["TreeListView"] = "TreeView", ["Breadcrumb"] = "Folder",
    ["DataGridView"] = "Table", ["PropertyGrid"] = "Properties", ["GridPicker"] = "Grid",
    ["Panel"] = "Panel", ["FlowLayoutPanel"] = "Layout", ["TableLayoutPanel"] = "Layout", ["ZoomPanel"] = "ZoomIn", ["DockPanel"] = "Panes",
    ["GroupBox"] = "GroupBox", ["TabControl"] = "Tabs", ["TabPage"] = "Tabs", ["SplitContainer"] = "Split",
    ["Expander"] = "Expander", ["Accordion"] = "Expander", ["NavigationView"] = "Menu",
    ["PictureBox"] = "Image", ["Timer"] = "Timer",
    ["MonthCalendar"] = "Calendar", ["CalendarView"] = "Calendar", ["DateTimePicker"] = "Date", ["TimePicker"] = "Time", ["ClockFace"] = "Time",
    ["NumericUpDown"] = "UpDown", ["DomainUpDown"] = "UpDown",
    ["TrackBar"] = "Slider", ["RangeSlider"] = "Slider", ["HScrollBar"] = "Slider", ["VScrollBar"] = "Slider",
    ["ProgressBar"] = "Progress", ["ProgressTile"] = "Progress",
    ["WebView"] = "Web", ["Ribbon"] = "Ribbon", ["StatusStrip"] = "StatusBar", ["ToolStrip"] = "ToolBar",
    ["MenuStrip"] = "Menu", ["ContextMenuStrip"] = "Menu", ["ToolTip"] = "Tooltip", ["NotifyIcon"] = "Info",
    ["GraphView"] = "Graph", ["Ruler"] = "Rulers",
    ["Form"] = "Form", ["UserControl"] = "UserControl",
  };

  private static readonly Lazy<HashSet<string>> _Keys = new(() => {
    HashSet<string> keys = new(StringComparer.Ordinal);
    foreach (var name in typeof(DesignerIcons).Assembly.GetManifestResourceNames())
      if (name.StartsWith(Prefix, StringComparison.Ordinal) && name.EndsWith("_16.png", StringComparison.Ordinal))
        keys.Add(name[Prefix.Length..^"_16.png".Length]);

    return keys;
  });

  /// <summary>Every icon in the set.</summary>
  public static IReadOnlyCollection<string> Keys => _Keys.Value;

  /// <summary>Whether the set has an icon.</summary>
  public static bool Contains(string key) => _Keys.Value.Contains(key);

  /// <summary>Whether an icon is a full-colour accent (Fluent Emoji) rather than a tinted template.</summary>
  public static bool IsColour(string key) => _Colour.Contains(key);

  /// <summary>The PNG of an icon at one of <see cref="Sizes"/>.</summary>
  /// <exception cref="KeyNotFoundException">The set has no such icon or size.</exception>
  public static byte[] Png(string key, int size) {
    ArgumentNullException.ThrowIfNull(key);
    using var stream = typeof(DesignerIcons).Assembly.GetManifestResourceStream($"{Prefix}{key}_{size}.png")
      ?? throw new KeyNotFoundException($"The designer has no icon '{key}' at {size} px.");
    using var bytes = new MemoryStream();
    stream.CopyTo(bytes);
    return bytes.ToArray();
  }

  /// <summary>
  /// The icon a toolbox type shows: its <c>[DesignerIcon]</c> key (<see cref="DesignerTypeInfo.IconKey"/>)
  /// when the set has it, else the icon for its name or the nearest toolkit base the catalog knows, else
  /// <see cref="Fallback"/>.
  /// </summary>
  public static string ToolboxKey(DesignerTypeInfo type) {
    ArgumentNullException.ThrowIfNull(type);
    if (Contains(type.IconKey))
      return type.IconKey;
    if (_TypeIcons.TryGetValue(type.IconKey, out var mapped) || _TypeIcons.TryGetValue(type.Name, out mapped))
      return mapped;

    for (var t = type.Type; t is not null; t = t.BaseType)
      if (_TypeIcons.TryGetValue(t.Name, out mapped))
        return mapped;

    return Fallback;
  }

  /// <summary>
  /// An image list of icons at <paramref name="size"/> pixels, with the larger renders as per-DPI variants
  /// (1.25×, 1.5×, 2× and 3× where the set has them), so 150 % and 200 % displays and Retina draw crisp
  /// icons. Monochrome icons are template images: they paint in the theme's text colour (selection and
  /// disabled colours in those states) and follow a theme switch.
  /// </summary>
  /// <param name="size">The 1× size: one of <see cref="Sizes"/>.</param>
  /// <param name="keys">The icons to load, as the list's keys; all of them by default.</param>
  public static ImageList CreateImageList(int size = 16, IEnumerable<string>? keys = null) {
    if (Array.IndexOf(Sizes, size) < 0)
      throw new ArgumentOutOfRangeException(nameof(size), size, "The icons are rendered at 16, 20, 24, 32 and 48 px.");

    var list = new ImageList(size);
    foreach (var key in (keys ?? _Keys.Value.Order(StringComparer.Ordinal)).Distinct(StringComparer.Ordinal)) {
      var index = list.AddPng(key, Png(key, size), 1);
      foreach (var variant in Sizes)
        if (variant > size)
          list.AddPng(key, Png(key, variant), (double)variant / size);

      if (!IsColour(key))
        list.SetTemplate(index);
    }

    return list;
  }
}
