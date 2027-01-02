using System.Globalization;

namespace Hawkynt.NativeForms.Design;

/// <summary>The panels of WPF and WinUI (#481): what an element wants, and where in its cell it goes. <c>docs/designer.md</c> has the rules.</summary>
internal sealed partial class MarkupView {
  /// <summary>Whether an element has as much room as it wants to an axis: in an <c>Auto</c> track, a stack, what scrolls. In a stack
  /// nothing stretches along its axis.</summary>
  private readonly record struct Room(bool Wide, bool High, bool StacksAcross = false, bool StacksDown = false);

  /// <summary>Whether the view is laid out as WPF does.</summary>
  private bool Arranges { get; set; }

  /// <summary>The padding of the containers that took the margin of their only child.</summary>
  private readonly Dictionary<string, XamlThickness> _paddings = new(StringComparer.Ordinal);

  private static readonly string[] _sizesToContent = ["Label", "LinkLabel", "Button", "CheckBox", "RadioButton"];

  private static bool IsText(ViewElement element) => element.Kind is "Label" or "TextBlock" or "AccessText" && !element.IsBox;
  private static bool IsPanel(ViewElement element) => element.Kind is "Grid" or "StackPanel" or "VirtualizingStackPanel" or "DockPanel" or "UniformGrid" or "WrapPanel" or "Border" or "ScrollViewer" or "GroupBox" or "ItemsControl" or "ToolBarTray" or "Viewbox";
  private static XamlGridLength Auto => new(1, XamlGridUnit.Auto);
  private static XamlGridLength Star => new(1, XamlGridUnit.Star);

  /// <summary>Where it goes along an axis; <c>Stretch</c> with a size of its own is centred.</summary>
  private static string Alignment(ViewElement element, bool horizontal)
    => (element.Get(horizontal ? "HorizontalAlignment" : "VerticalAlignment") ?? element.DefaultAlignment(horizontal)) is var value && value == "Stretch" && element.Has(horizontal ? "Width" : "Height") ? "Center" : value;

  /// <summary>Whether it fills its cell. A text does and aligns itself in it, unless it has a size.</summary>
  private static bool Fills(ViewElement element, bool horizontal)
    => Alignment(element, horizontal) == "Stretch" || IsText(element) && !element.Has(horizontal ? "Width" : "Height");

  /// <summary>What goes around an element for its container to do what WPF does; <see langword="null"/> for most.</summary>
  private AddedElement? Wrapped(ViewElement element, string container, Room room, int width, int height) {
    if (element is AddedElement)
      return null;

    // A control that is not shown has no size here, so a panel keeps its place.
    if (container is "Table" or "Flow" && (room.Wide || room.High) && !element.KeepsPlace && element.Get("Visibility") == "Hidden") {
      element.KeepsPlace = true;
      var margin = element.Spacing("Margin") ?? default;
      var hidden = new AddedElement("Border", element.Line, element) {
        Cell = element.Cell,
        Height = room.High ? element.Number("Height", NaturalHeight(element)) + (int)(margin.Top + margin.Bottom) : null,
        Width = room.Wide ? element.Number("Width", 100) + (int)(margin.Left + margin.Right) : null,
      };
      return hidden;
    }

    // The only child of a container is docked, which neither aligns nor measures it.
    if (container is not ("Form" or "Fill" or "Scroll"))
      return null;
    var measured = (room.Wide || room.High) && !IsPanel(element) && !(container == "Fill" && IsAutoSized(element));
    if (Fills(element, true) && Fills(element, false) && !measured)
      return null;

    element.Cell = (0, 0, 1, 1);
    return new("Grid", element.Line, element) { Rows = [room.High ? Auto : Star], Columns = [room.Wide ? Auto : Star] };
  }

  private static bool IsAutoSized(ViewElement element)
    => WpfMapping.Default.Find(element.Kind) is { Kind: WpfElementKind.Control } map && _sizesToContent.Contains(map.Target) && element.Kind != "Separator" && !element.Has("Width") && !element.Has("Height");

  /// <summary>What a splitter without a size gets; in WPF nothing of it shows.</summary>
  private const int _splitterThickness = 5;

  /// <summary>About the height WPF gives a control of one line.</summary>
  private static int NaturalHeight(ViewElement element) {
    var line = (int)Math.Ceiling(Math.Clamp(element.Number("FontSize", 12), 1, 256) * 1.35);
    return element.TextHeight ?? (element.Natural is { } picture ? (int?)Math.Round(picture.Height) : null) ?? WpfMapping.Default.Find(element.Kind)?.Target switch {
      _ when element.Kind == "Separator" => 2,
      "MenuStrip" or "ToolStrip" or "StatusStrip" => 26,
      "Expander" => _expandedHeight,
      "TabControl" => 200,
      "ListView" or "TreeView" or "RichTextBox" or "WebView" or "VScrollBar" => 100,
      "Label" or "CheckBox" or "RadioButton" => line + 4,
      "ProgressBar" => 20,
      "TableLayoutSplitter" => _splitterThickness,
      "ListBox" or "DataGridView" or "PictureBox" => 100,
      "MonthCalendar" => 170,
      _ => line + 10,
    };
  }

  /// <summary>Gives an element its size and its place, and says how much room it has for what is in it.</summary>
  private (int Width, int Height) Arrange(ViewElement element, string target, string type, bool nested, string parent, string container, string? caption, int availableWidth, int availableHeight, int index, Room room) {
    // Every element can have what only some containers ask for.
    var (left, top, right, bottom) = (element.Number("Canvas.Left", int.MinValue), element.Number("Canvas.Top", int.MinValue), element.Number("Canvas.Right", int.MinValue), element.Number("Canvas.Bottom", int.MinValue));
    _ = element.Get("DockPanel.Dock");
    _ = element.Get("Panel.ZIndex");
    if (element.Get("Grid.IsSharedSizeScope") == "True")
      this.Emit($"{target}.IsSharedSizeScope = true;");
    var (ownWidth, ownHeight) = (element.Has("Width") || element is AddedElement { Width: not null }, element.Has("Height") || element is AddedElement { Height: not null });
    var (fillsWidth, fillsHeight) = (Fills(element, true) && !ownWidth, Fills(element, false) && !ownHeight);
    var (wantsWidth, wantsHeight) = (!ownWidth && (room.Wide || !fillsWidth), !ownHeight && (room.High || !fillsHeight));

    // A panel takes the size of what is in it; an expander has one of its own to open to.
    var holds = nested && type != "Expander";
    var fit = type == "PictureBox" && this.PictureOf(element, "Source")?.Image is { } image
      ? Fit(element, image, RoomOf(element, true, room.Wide ? double.PositiveInfinity : availableWidth), RoomOf(element, false, room.High ? double.PositiveInfinity : availableHeight)) : ((double Width, double Height)?)null;
    var width = Math.Clamp(element.Number("Width", wantsWidth && !holds ? fit is { } wide ? (int)Math.Round(wide.Width) : type == "ShapeBox" && element.Natural is { } shape ? (int)shape.Width : type == "TableLayoutSplitter" ? _splitterThickness : Math.Max(100, (caption?.Length ?? 0) * 7 + 24) : availableWidth), 1, 32000);
    if (element.IsBox)
      element.TextHeight = this.TextOf(element)!.Height(width, element.Number("FontSize", 12), Wraps(element));
    var height = Math.Clamp(element.Number("Height", wantsHeight && !holds ? fit is { } high ? (int)Math.Round(high.Height) : NaturalHeight(element) : availableHeight), 1, 32000);
    var (minWidth, minHeight, maxWidth, maxHeight) = (element.Number("MinWidth"), element.Number("MinHeight"), element.Number("MaxWidth"), element.Number("MaxHeight"));

    // A text that breaks is as high as its lines; one that is cut stays as it is.
    var wraps = Wraps(element) && type is "Label" or "LinkLabel";

    // A canvas wants no room of its own, and neither does what stands for an unknown element.
    var measures = nested ? IsPanel(element) : _sizesToContent.Contains(type) && element.Kind != "Separator" && !ownHeight && (wraps ? element is not AddedElement : !ownWidth && (!Trims(element) || wantsWidth));
    if ((wantsWidth || wantsHeight) && measures) {
      this.Emit($"{target}.AutoSize = true;");
      if (nested || type == "Button")
        this.Emit($"{target}.AutoSizeMode = AutoSizeMode.GrowAndShrink;");
      if (ownWidth)
        minWidth = maxWidth = width;
      if (ownHeight)
        minHeight = maxHeight = height;
    }

    // A bar docks itself where nothing else places it.
    if (type is "MenuStrip" or "ToolStrip" or "StatusStrip" && container is "Canvas" or "Panel" or "Flow")
      this.Emit($"{target}.Dock = DockStyle.None;");
    if (container is "Form" or "Fill")
      this.Emit($"{target}.Dock = DockStyle.Fill;");
    else if (container == "Scroll")
      this.Emit($"{target}.Dock = DockStyle.{(!room.Wide ? "Top" : !room.High ? "Left" : "None")};");
    else if (container == "Table" && fillsWidth && fillsHeight && !room.StacksAcross && !room.StacksDown)
      this.Emit($"{target}.Dock = DockStyle.Fill;");
    else if (container == "Table")
      this.Emit($"{target}.Anchor = {Anchors(Edges(Alignment(element, true), fillsWidth, room is { StacksAcross: true, Wide: true }, "Left", "Right"), Edges(Alignment(element, false), fillsHeight, room is { StacksDown: true, High: true }, "Top", "Bottom"))};");

    var (x, y) = (left, top);
    if (container == "Canvas") {
      if (left == int.MinValue && right != int.MinValue)
        x = availableWidth - right - width;
      if (top == int.MinValue && bottom != int.MinValue)
        y = availableHeight - bottom - height;
      if (x != left || y != top)
        this.Emit($"{target}.Anchor = {Anchors(x != left ? ["Right"] : ["Left"], y != top ? ["Bottom"] : ["Top"])};");
    } else if (container == "Panel")
      y = index * 36;
    this.Emit($"{target}.Location = new Point({(x == int.MinValue ? 0 : x) + element.Offset.X}, {(y == int.MinValue ? 0 : y) + element.Offset.Y});");
    this.Emit($"{target}.Size = new Size({this.Length(element, width, "Width")}, {this.Length(element, height, "Height")});");
    if (minWidth > 0 || minHeight > 0)
      this.Emit($"{target}.MinimumSize = new Size({this.Length(element, minWidth, "MinWidth", "Width")}, {this.Length(element, minHeight, "MinHeight", "Height")});");
    if (maxWidth > 0 || maxHeight > 0)
      this.Emit($"{target}.MaximumSize = new Size({this.Length(element, maxWidth, "MaxWidth", "Width")}, {this.Length(element, maxHeight, "MaxHeight", "Height")});");

    this.Space(element, target, type, parent, container);
    return (width, height);

    static string[] Edges(string alignment, bool fills, bool stacks, string near, string far)
      => stacks ? [near] : fills ? [near, far] : alignment switch { "Left" or "Top" => [near], "Right" or "Bottom" => [far], "Center" => [], _ => [near, far] };

    static string Anchors(string[] horizontal, string[] vertical)
      => string.Join(" | ", vertical.Concat(horizontal).DefaultIfEmpty("None").Select(static a => "AnchorStyles." + a));
  }

  /// <summary>The padding of an element, with the line of a border, and its margin, which a container of one child has as padding.</summary>
  private void Space(ViewElement element, string target, string type, string parent, string container) {
    var padding = element.Spacing("Padding");
    if (element.Kind == "Border" && element.Spacing("BorderThickness") is { } line && line != default) {
      var drawn = element.Has("BorderBrush") ? 1 : 0;
      if (drawn > 0)
        this.Emit($"{target}.BorderStyle = BorderStyle.FixedSingle;");
      padding = Sum(padding ?? default, new(Math.Max(0, line.Left - drawn), Math.Max(0, line.Top - drawn), Math.Max(0, line.Right - drawn), Math.Max(0, line.Bottom - drawn)));
    }

    if (padding is { } inner && (inner != default || element.Has("Padding"))) {
      _paddings[target] = inner;
      this.Emit($"{target}.Padding = {(inner == element.Spacing("Padding") ? this.Shared(element, "Padding", Written(inner), "Padding") : Written(inner))};");
    }

    var margin = element.Spacing("Margin");
    if (container is "Form" or "Fill" or "Scroll") {
      if (margin is { } outer && outer != default) {
        var sum = _paddings[parent] = Sum(_paddings.GetValueOrDefault(parent), outer);
        this.Emit($"{parent}.Padding = {(sum == outer ? this.Shared(element, "Padding", Written(sum), "Margin") : Written(sum))};");
      }
    } else if (margin is not null || container == "Table")
      this.Emit($"{target}.Margin = {this.Shared(element, "Padding", Written(margin ?? default), "Margin")};");

    static XamlThickness Sum(XamlThickness a, XamlThickness b) => new(a.Left + b.Left, a.Top + b.Top, a.Right + b.Right, a.Bottom + b.Bottom);
    static string Written(XamlThickness sides) {
      var numbers = new[] { sides.Left, sides.Top, sides.Right, sides.Bottom }.Select(static v => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture)).ToArray();
      return $"new Padding({(numbers.Distinct().Count() == 1 ? numbers[0] : string.Join(", ", numbers))})";
    }
  }

  /// <summary>Puts the children of a container into it.</summary>
  private void Fill(ViewElement element, string target, string type, List<ViewElement> children, bool horizontal, int width, int height, Room room, string container) {
    var inner = new Room(room.Wide && !element.Has("Width"), room.High && !element.Has("Height"));
    if (container == "Table") {
      // Aligned, it is as large as what is in it.
      inner = new(inner.Wide || !element.Has("Width") && !Fills(element, true), inner.High || !element.Has("Height") && !Fills(element, false));
    }

    if (type == "FlowLayoutPanel") {
      this.Emit($"{target}.FlowDirection = FlowDirection.{(horizontal ? "LeftToRight" : "TopDown")};");
      this.Emit($"{target}.WrapContents = {(element.Kind == "WrapPanel" ? "true" : "false")};");
      if (!inner.High && !inner.Wide)
        this.Emit($"{target}.AutoScroll = true;");
      for (var i = 0; i < children.Count; ++i)
        this.Add(children[i], target, "Flow", width, height, i, new(true, true));
      return;
    }

    if (type == "Viewbox") {
      if (element.Get("Stretch") is { } stretch && stretch != "Uniform")
        this.Emit($"{target}.Stretch = Stretch.{stretch};");
      if (element.Get("StretchDirection") is { } direction && direction != "Both")
        this.Emit($"{target}.StretchDirection = StretchDirection.{direction};");
      for (var i = 0; i < children.Count; ++i)
        this.Add(children[i], target, "Viewbox", width, height, i, new(true, true));
      return;
    }

    if (type == "TableLayoutPanel") {
      this.Table(element, target, children, width, height, inner);
      return;
    }

    var layout = children.Count == 1 ? "Fill" : "Panel";
    if (element.Kind == "ScrollViewer") {
      var (across, down) = (this.Scrolls(element, "Horizontal", "Disabled"), this.Scrolls(element, "Vertical", "Visible"));
      if (across || down) {
        this.Emit($"{target}.AutoScroll = true;");
        (layout, inner) = (children.Count == 1 ? "Scroll" : "Panel", new(across, down));
      }
    }

    for (var i = 0; i < children.Count; ++i)
      this.Add(children[i], target, layout, width, height, i, layout == "Panel" ? new(true, true) : inner);
  }

  private bool Scrolls(ViewElement element, string axis, string initial) {
    var name = axis + "ScrollBarVisibility";
    var value = element.Get(name) ?? element.Get("ScrollViewer." + name) ?? initial;
    if (value == "Hidden")
      this.Record(element.LineOf(name), name, "Review the bar: it is shown while there is something to scroll.");
    return value != "Disabled";
  }

  private void Table(ViewElement element, string target, List<ViewElement> children, int width, int height, Room room) {
    var (columns, rows) = this.Tracks(element, children, room);
    var sharing = children.Where(static c => !IsText(c) && c.Kind != "GridSplitter").GroupBy(static c => (c.Cell.Row, c.Cell.Column)).FirstOrDefault(static g => g.Count() > 1);
    if (sharing is not null)
      this.Record(sharing.ElementAt(1).Line, "Grid", $"{sharing.Count()} elements share a cell, where WPF lays them over each other. The table moves them apart.");

    // The cells of Windows Forms measure what is in them and leave hidden controls out.
    if (columns.Concat(rows).Any(static t => EffectiveUnit(t) == XamlGridUnit.Auto) || children.Any(static c => !Fills(c, true) || !Fills(c, false) || c.Get("Visibility") == "Collapsed"))
      this.Emit($"{target}.CellLayout = TableLayoutPanelCellLayout.WindowsForms;");
    if (element.Get("ShowGridLines") == "True")
      this.Emit($"{target}.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;");
    if (element.Kind is "StackPanel" or "VirtualizingStackPanel" or "ItemsControl" && !room.Wide && !room.High)
      this.Emit($"{target}.AutoScroll = true;");

    Write("Column", columns);
    Write("Row", rows);
    var stacks = element.Kind is "StackPanel" or "VirtualizingStackPanel" or "ItemsControl";
    var across = element.Get("Orientation") == "Horizontal";
    for (var i = 0; i < children.Count; ++i) {
      var cell = children[i].Cell;
      // A star has nothing to share where the table is as large as what is in it.
      var free = new Room(room.Wide || IsAuto(columns, cell.Column, cell.ColumnSpan), room.High || IsAuto(rows, cell.Row, cell.RowSpan), stacks && across, stacks && !across);
      this.Add(children[i], target, "Table", Math.Max(1, Extent(columns, cell.Column, cell.ColumnSpan, width)), Math.Max(1, Extent(rows, cell.Row, cell.RowSpan, height)), i, free);
    }

    void Write(string axis, IReadOnlyList<XamlTrack> tracks) {
      this.Emit($"{target}.{axis}Count = {tracks.Count};");
      foreach (var track in tracks) {
        var mode = EffectiveUnit(track) switch { XamlGridUnit.Auto => "AutoSize", XamlGridUnit.Star => "Percent", _ => "Absolute" };
        var amount = (float)(double.IsFinite(track.Length.Value) ? Math.Clamp(track.Length.Value, 0, 32000) : 1);
        var parts = new List<string>(3);
        if (track.MinimumSize > 0)
          parts.Add(FormattableString.Invariant($"MinimumSize = {track.MinimumSize}"));
        if (track.MaximumSize > 0)
          parts.Add(FormattableString.Invariant($"MaximumSize = {track.MaximumSize}"));
        if (track.SharedSizeGroup is { Length: > 0 } group)
          parts.Add($"SharedSizeGroup = {Quote(group)}");
        var initializer = parts.Count == 0 ? "" : " { " + string.Join(", ", parts) + " }";
        var length = FormattableString.Invariant($"{amount}F");
        if (mode == "Absolute" && track.Definition is { } definition)
          length = this.Shared(definition, "float", length, axis == "Row" ? "Height" : "Width");
        this.Emit($"{target}.{axis}Styles.Add(new {axis}Style(SizeType.{mode}, {length}){initializer});");
      }
    }

    // In WPF a star track with SharedSizeGroup sizes as Auto.
    static XamlGridUnit EffectiveUnit(XamlTrack track) => track.SharedSizeGroup is { Length: > 0 } && track.Length.Unit == XamlGridUnit.Star ? XamlGridUnit.Auto : track.Length.Unit;
    static IEnumerable<XamlTrack> Of(IReadOnlyList<XamlTrack> tracks, int first, int span) => tracks.Skip(first).Take(Math.Max(1, span));
    static bool IsAuto(IReadOnlyList<XamlTrack> tracks, int first, int span) => Of(tracks, first, span).All(static t => EffectiveUnit(t) != XamlGridUnit.Star) && Of(tracks, first, span).Any(static t => EffectiveUnit(t) == XamlGridUnit.Auto);

    // About the room of a cell: the lengths as they are, the rest by weight.
    static int Extent(IReadOnlyList<XamlTrack> tracks, int first, int span, int room) {
      var rest = Math.Max(0, room - tracks.Where(static t => EffectiveUnit(t) == XamlGridUnit.Pixel).Sum(static t => t.Length.Value));
      var weights = Math.Max(1e-6, tracks.Where(static t => EffectiveUnit(t) == XamlGridUnit.Star).Sum(static t => t.Length.Value));
      return (int)Math.Min(room, Of(tracks, first, span).Sum(t => EffectiveUnit(t) switch { XamlGridUnit.Pixel => t.Length.Value, XamlGridUnit.Star => rest * t.Length.Value / weights, _ => rest }));
    }
  }

  /// <summary>The columns and rows a panel stands for. Each child gets its cell.</summary>
  private (IReadOnlyList<XamlTrack> Columns, IReadOnlyList<XamlTrack> Rows) Tracks(ViewElement element, List<ViewElement> children, Room room) {
    var auto = new XamlTrack(Auto);
    var star = new XamlTrack(Star);
    switch (element.Kind) {
      case "StackPanel" or "VirtualizingStackPanel" or "ItemsControl": {
        var horizontal = element.Get("Orientation") == "Horizontal";
        for (var i = 0; i < children.Count; ++i)
          children[i].Cell = horizontal ? (0, i, 1, 1) : (i, 0, 1, 1);
        var along = Enumerable.Repeat(auto, children.Count).ToList();
        if (along.Count == 0 || !(horizontal ? room.Wide : room.High))
          along.Add(star);
        IReadOnlyList<XamlTrack> across = [star];
        return horizontal ? (along, across) : (across, along);
      }

      case "DockPanel": {
        var fills = element.Get("LastChildFill") != "False";
        var docked = children.Take(fills ? Math.Max(0, children.Count - 1) : children.Count).Select(static c => (Child: c, Edge: c.Get("DockPanel.Dock") ?? "Left")).ToArray();
        var columns = Enumerable.Repeat(auto, docked.Count(static d => d.Edge is "Left" or "Right") + 1).ToArray();
        var rows = Enumerable.Repeat(auto, docked.Count(static d => d.Edge is "Top" or "Bottom") + 1).ToArray();
        var (left, top, right, bottom) = (0, 0, columns.Length, rows.Length);
        foreach (var (child, edge) in docked)
          child.Cell = edge switch {
            "Top" => (top++, left, 1, right - left),
            "Bottom" => (--bottom, left, 1, right - left),
            "Right" => (top, --right, bottom - top, 1),
            _ => (top, left++, bottom - top, 1),
          };
        columns[left] = rows[top] = star;
        if (fills && children.Count > 0)
          children[^1].Cell = (top, left, 1, 1);
        return (columns, rows);
      }

      case "UniformGrid": {
        var shown = children.Where(static c => c.Get("Visibility") != "Collapsed").ToArray();
        var count = Math.Max(1, shown.Length);
        var (columns, rows, first) = (Math.Clamp(element.Number("Columns"), 0, 256), Math.Clamp(element.Number("Rows"), 0, 256), Math.Max(0, element.Number("FirstColumn")));
        if (first >= columns)
          first = 0;
        if (rows == 0 && columns > 0)
          rows = (count + first + columns - 1) / columns;
        else if (rows == 0)
          rows = columns = (int)Math.Ceiling(Math.Sqrt(count));
        else if (columns == 0)
          columns = (count + rows - 1) / rows;
        foreach (var child in children)
          child.Cell = (0, 0, 1, 1);
        for (var i = 0; i < shown.Length; ++i)
          shown[i].Cell = ((i + first) / columns, (i + first) % columns, 1, 1);
        return (Enumerable.Repeat(star, columns).ToArray(), Enumerable.Repeat(star, rows).ToArray());
      }

      default: {
        var (columns, rows) = (Defined("Column", static c => c.Cell.Column + Math.Max(1, c.Cell.ColumnSpan)), Defined("Row", static c => c.Cell.Row + Math.Max(1, c.Cell.RowSpan)));
        return (columns, rows);
      }
    }

    XamlTrack[] Defined(string axis, Func<ViewElement, int> end) {
      var given = element.Tracks(axis);
      var count = Math.Clamp(Math.Max(given.Count, children.Select(end).DefaultIfEmpty(1).Max()), 1, 256);
      return Enumerable.Range(0, count).Select(i => i < given.Count ? given[i] : star).ToArray();
    }
  }
}
