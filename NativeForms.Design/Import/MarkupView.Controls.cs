using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Design;

/// <summary>The controls of WPF with parts of their own (#482): menus, bars, tabs, trees, lists with columns, grids. <c>docs/designer.md</c> has the rules.</summary>
internal sealed partial class MarkupView {
  private const int _expandedHeight = 160;
  private string? _toolTip;
  private bool _hasMenu;

  /// <summary>What an element becomes where its members decide between two controls.</summary>
  private static string Chosen(ViewElement element, string target) => element.Kind switch {
    "ListView" when element.Part("View") is not { Kind: "GridView" } => "ListBox",
    "ScrollBar" when element.Get("Orientation") == "Horizontal" => "HScrollBar",
    _ => target,
  };

  private static bool IsTrue(string? value) => value is "True" or "true";

  /// <summary>A caption with WPF's access key, <c>_File</c>, as <c>&amp;File</c>; without one where the control has no mnemonic.</summary>
  internal static string AccessKey(string text, bool hasMnemonic = true) {
    var result = new StringBuilder(text.Length + 1);
    for (var i = 0; i < text.Length; ++i)
      if (text[i] == '_' && i + 1 < text.Length) {
        // Twice is one underscore, and only the first key counts.
        if (text[i + 1] == '_') {
          result.Append('_');
          ++i;
        } else if (hasMnemonic) {
          result.Append('&');
          hasMnemonic = false;
        }
      } else if (text[i] == '&')
        result.Append("&&");
      else
        result.Append(text[i]);
    return result.ToString();
  }

  /// <summary>Makes a field for an element: its name, or one after its type.</summary>
  private string Declare(ViewElement? element, string type) {
    var sourceName = element?.Get("Name") ?? element?.Get("ID");
    var name = sourceName;
    if (string.IsNullOrEmpty(name) || !CodeNames.IsValid(name) || CodeNames.Escape(name) != name || !_names.Add(name)) {
      var prefix = char.ToLowerInvariant(type[0]) + type[1..];
      for (var n = 1; !_names.Add(name = prefix + n.ToString(CultureInfo.InvariantCulture)); ++n) { }
    }

    this.RememberTarget(sourceName, name);
    if (element is not null)
      this.NoteElement(element, type, name, sourceName);
    _fields.AppendLine($"  private Hawkynt.NativeForms.{type} {name};");
    this.Emit($"this.{name} = new Hawkynt.NativeForms.{type}({(type == "DataGridViewColumn" ? "\"\"" : "")});");
    if (type != "ToolTip")
      this.Emit($"this.{name}.Name = {Quote(name)};");
    return name;
  }

  /// <summary>Makes a part of a control, such as an item or a page.</summary>
  private string Part(ViewElement element, string type) {
    var name = this.Declare(element, type);
    this.Record(element.Line, name, $"{element.Kind} → {type}", MigrationOutcome.Mapped);
    _converted.Add(element);
    return "this." + name;
  }

  private void Hook(ViewElement element, string source, string target, string name) {
    if (element.Get(source) is { } method)
      this.Events.Add((element.LineOf(source), target, name, method));
  }

  /// <summary>What an element cannot bring along because it is no part its container has.</summary>
  private void Leave(ViewElement element, string container)
    => this.Record(element.Line, element.Kind, $"Recreate this {element.Kind}: a {container} here has no such item.", MigrationOutcome.Fallback);

  /// <summary>What every control of WPF can have: a hint, a context menu, a name for screen readers, its place in the tab order.</summary>
  private void Common(ViewElement element, string kind, string type, string target) {
    if (!this.Arranges)
      return;

    if (element.Get("AutomationProperties.Name") is { } spoken)
      this.Emit($"{target}.AccessibleName = {this.Words(element, spoken, spoken, "AutomationProperties.Name")};");
    if (element.Get("AutomationProperties.HelpText") is { } help)
      this.Emit($"{target}.AccessibleDescription = {this.Words(element, help, help, "AutomationProperties.HelpText")};");
    if (!this.IsWpf)
      return;

    var isControl = XamlDialect.Wpf.Find(kind)?.Bases.Any(static b => b.Name == "Control") == true;
    if (isControl && element.Number("TabIndex", -1) is >= 0 and var order)
      this.Emit($"{target}.TabIndex = {order};");
    if (isControl && element.Get("IsTabStop") is { } stop)
      this.Emit($"{target}.TabStop = {(IsTrue(stop) ? "true" : "false")};");
    if (element.Get("ToolTip") is { Length: > 0 } hint) {
      _toolTip ??= this.Declare(null, "ToolTip");
      this.Emit($"this.{_toolTip}.SetToolTip({target}, {this.Words(element, hint, hint, "ToolTip")});");
    }

    if (element.Part("ContextMenu") is { Kind: "ContextMenu" } menu) {
      var strip = this.Part(menu, "ContextMenuStrip");
      this.Items(menu, strip, "Items", "context menu");
      this.Emit($"{target}.ContextMenuStrip = {strip};");
    }

    if (type == "Button" && !this.UserControl) {
      if (IsTrue(element.Get("IsDefault")))
        this.Emit($"this.AcceptButton = {target};");
      if (IsTrue(element.Get("IsCancel")))
        this.Emit($"this.CancelButton = {target};");
    }
  }

  /// <summary>
  /// The direction of a splitter that stretches across but has a width. It is centred here, which would say columns; WPF goes on
  /// to its other alignment and its shape. <see langword="null"/> where both say the same.
  /// </summary>
  private static string? ResizedDespiteItsSize(ViewElement element)
    => element.Has("Width") && Written(element, true) == "Stretch" && (Written(element, false) != "Stretch" || element.Number("Width") > element.Number("Height", int.MaxValue)) ? "Rows" : null;

  private static string Written(ViewElement element, bool horizontal)
    => element.Get(horizontal ? "HorizontalAlignment" : "VerticalAlignment") ?? element.DefaultAlignment(horizontal);

  /// <summary>The members and events of one kind of control only.</summary>
  private void Details(ViewElement element, string kind, string type, string target) {
    switch (type) {
      case "Button" when kind == "RepeatButton":
        this.Emit($"{target}.RepeatInterval = {Math.Max(1, element.Number("Interval", 50))};");
        if (element.Number("Delay", int.MinValue) is not int.MinValue and var delay)
          this.Emit($"{target}.RepeatDelay = {Math.Max(0, delay)};");
        break;

      case "TableLayoutSplitter":
        if ((element.Get("ResizeDirection") is { } direction and not "Auto" ? direction : ResizedDespiteItsSize(element)) is { } resized)
          this.Emit($"{target}.ResizeDirection = TableResizeDirection.{resized};");
        if (element.Get("ResizeBehavior") is { } behavior and not "BasedOnAlignment")
          this.Emit($"{target}.ResizeBehavior = TableResizeBehavior.{behavior};");
        foreach (var increment in (string[])["DragIncrement", "KeyboardIncrement"])
          if (element.Number(increment, int.MinValue) is not int.MinValue and var pixels)
            this.Emit($"{target}.{increment} = {Math.Max(1, pixels)};");
        break;

      case "CheckBox":
        if (kind == "ToggleButton")
          this.Emit($"{target}.Appearance = Appearance.Button;");
        if (IsTrue(element.Get("IsThreeState")))
          this.Emit($"{target}.ThreeState = true;");
        break;

      case "ComboBox" when this.IsWpf:
        if (IsTrue(element.Get("IsEditable")))
          this.Emit($"{target}.DropDownStyle = ComboBoxStyle.DropDown;");
        break;

      case "ListBox" when this.IsWpf:
        if ((element.Get("SelectionMode") ?? (kind == "ListView" ? "Extended" : "Single")) is not "Single" and var several)
          this.Emit($"{target}.SelectionMode = SelectionMode.Multi{(several == "Multiple" ? "Simple" : "Extended")};");
        break;

      case "ListView":
        this.Emit($"{target}.View = ListViewView.Details;");
        this.Emit($"{target}.FullRowSelect = true;");
        this.Emit($"{target}.MultiSelect = {(element.Get("SelectionMode") == "Single" ? "false" : "true")};");
        this.Hook(element, "SelectionChanged", target, "SelectedIndexChanged");
        break;

      case "TextBox" when kind == "TextBox":
        if (this.IsWpf && element.Number("MaxLength") is > 0 and var most)
          this.Emit($"{target}.MaxLength = {most};");
        break;

      case "RichTextBox":
        if (IsFalse(element.Get("AcceptsReturn")))
          this.Emit($"{target}.Multiline = false;");
        if (IsTrue(element.Get("IsReadOnly")))
          this.Emit($"{target}.ReadOnly = true;");
        this.Hook(element, "TextChanged", target, "TextChanged");
        break;

      case "TrackBar" or "ProgressBar" or "HScrollBar" or "VScrollBar":
        this.Range(element, type, target);
        break;

      case "DateTimePicker" when this.IsWpf:
        if (Date(element, "SelectedDate") is { } date)
          this.Emit($"{target}.Value = {date};");
        this.Hook(element, "SelectedDateChanged", target, "ValueChanged");
        break;

      case "MonthCalendar" when this.IsWpf:
        if (Date(element, "SelectedDate") is { } day)
          this.Emit($"{target}.SelectionStart = {day};");
        this.Hook(element, "SelectedDatesChanged", target, "DateChanged");
        break;

      case "WebView" when this.IsWpf:
        if (element.Get("Source") is { } address)
          this.Emit($"{target}.Url = {Quote(address)};");
        break;

      case "Expander":
        // It is as high as its header while it is closed, and opens to the height it has now.
        if (!IsTrue(element.Get("IsExpanded")))
          this.Emit($"{target}.Expanded = false;");
        break;

      case "TabControl":
        if (element.Get("TabStripPlacement") is { } side)
          this.Emit($"{target}.Alignment = TabAlignment.{side};");
        this.Hook(element, "SelectionChanged", target, "SelectedIndexChanged");
        break;

      case "Label" when kind == "Separator":
        this.Emit($"{target}.BorderStyle = BorderStyle.Fixed3D;");
        break;
    }

    if (type is "CheckBox" or "RadioButton" && this.IsWpf)
      this.Hook(element, "Click", target, "Click");
  }

  private static string? Date(ViewElement element, string name)
    => DateTime.TryParse(element.Get(name), CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? $"new System.DateTime({date.Year}, {date.Month}, {date.Day})" : null;

  private void Range(ViewElement element, string type, string target) {
    if (!this.Arranges)
      return;

    // The greatest value first: WPF's own is 10 for a slider, 100 for a progress bar and 1 for a scroll bar.
    foreach (var name in (string[])["Maximum", "Minimum", "Value"])
      if (element.Has(name)) {
        this.Emit($"{target}.{name} = {this.Length(element, element.Number(name), name)};");
        if (double.TryParse(element.Get(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) && exact != Math.Floor(exact))
          this.Record(element.LineOf(name), name, $"Review {name} = {element.Get(name)}: the control counts in whole numbers.");
      }

    if (type != "ProgressBar")
      foreach (var name in (string[])["SmallChange", "LargeChange"])
        if (element.Has(name))
          this.Emit($"{target}.{name} = {Math.Max(1, element.Number(name))};");
    if (type is "ProgressBar" or "TrackBar" && element.Get("Orientation") == "Vertical")
      this.Emit($"{target}.Orientation = Hawkynt.NativeForms.Orientation.Vertical;");
    if (type == "ProgressBar" && IsTrue(element.Get("IsIndeterminate")))
      this.Emit($"{target}.Style = ProgressBarStyle.Marquee;");
    if (type == "TrackBar") {
      this.Emit($"{target}.TickStyle = TickStyle.{element.Get("TickPlacement") ?? "None"};");
      if (element.Number("TickFrequency") is > 0 and var ticks)
        this.Emit($"{target}.TickFrequency = {ticks};");
    }

    if (type != "ProgressBar")
      this.Hook(element, "ValueChanged", target, "ValueChanged");
  }

  /// <summary>Puts the parts of a control into it; false when its children are controls.</summary>
  private bool Parts(ViewElement element, string type, string target, List<ViewElement> children, int width, int height) {
    switch (type) {
      case "MenuStrip":
        if (!_hasMenu && !this.UserControl)
          this.Emit($"this.MainMenuStrip = {target};");
        _hasMenu = true;
        this.Items(element, target, "Items", "menu");
        return true;
      case "ToolStrip":
        this.Items(element, target, "Items", "tool bar");
        return true;
      case "StatusStrip":
        this.Items(element, target, "Items", "status bar");
        return true;
      case "TabControl":
        this.Pages(element, target, children, width, height);
        return true;
      case "TreeView":
        this.Hook(element, "SelectedItemChanged", target, "AfterSelect");
        this.Nodes(target, target, children);
        return true;
      case "ListView":
        this.Columns(element.Part("View")!, target);
        foreach (var child in children)
          if (child.Caption("Content") is { Length: > 0 } text) {
            this.Emit($"{target}.Items.Add({this.Words(child, text, text, "Content")});");
            _converted.Add(child);
          } else
            this.Record(child.Line, child.Kind, "Review the item template.");
        return true;
      case "DataGridView" when element.Kind == "DataGrid" && this.IsWpf:
        this.Grid(element, target);
        return true;
      default:
        return false;
    }
  }

  /// <summary>The items of a menu or bar.</summary>
  private void Items(ViewElement parent, string target, string collection, string container) {
    foreach (var child in this.Children(parent)) {
      // What a status bar puts around each of its children, written or not.
      var item = child.Kind == "StatusBarItem" && child.Children is [var only] && child.Caption("Content") is null ? only : child;
      if (item != child)
        _converted.Add(child);
      var isMenu = container is "menu" or "context menu";
      var type = item.Kind switch {
        "Separator" => "ToolStripSeparator",
        "MenuItem" when isMenu => "ToolStripMenuItem",
        "Label" when isMenu && item is AddedElement => "ToolStripMenuItem",
        "Label" or "TextBlock" or "StatusBarItem" when !isMenu => container == "status bar" ? "ToolStripStatusLabel" : "ToolStripLabel",
        "Button" or "RepeatButton" or "ToggleButton" or "CheckBox" or "RadioButton" when !isMenu => "ToolStripButton",
        "ComboBox" when !isMenu => "ToolStripComboBox",
        "TextBox" when !isMenu => "ToolStripTextBox",
        "ProgressBar" when !isMenu => "ToolStripProgressBarItem",
        _ => null,
      };
      if (type is null) {
        this.Leave(item, container);
        continue;
      }

      var name = this.Part(item, type);
      var outer = _scope;
      var says = this.BindItem(item, type, name);
      this.Item(item, type, name, container, says);
      _scope = outer;
      this.Emit($"{target}.{collection}.Add({name});");
    }
  }

  private void Item(ViewElement item, string type, string target, string container, ItemCaption caption) {
    var face = item.Kind == "MenuItem" ? item.Part("Header") is { } header ? this.FaceOf(item, [header], true) : null
      : type == "ToolStripButton" && HoldsImage(item) ? this.FaceOf(item, item.Inner, true) : null;
    // The icon of an item comes before a picture in its caption.
    var icon = item.Part("Icon") is { Kind: "Image" } part ? this.FaceOf(item, [part], true) : null;
    var text = face is not null ? face.Caption : item.Kind == "MenuItem" ? item.Get("Header") ?? item.Part("Header")?.Caption() : item.Caption("Text", "Content");
    if (face is { Caption.Length: > 0 })
      this.Emit($"{target}.Text = {this.WordsOf(face)};");
    else if (text is { Length: > 0 })
      this.Emit($"{target}.Text = {this.Words(item, text, type is "ToolStripTextBox" or "ToolStripStatusLabel" ? text : item.Kind == "TextBlock" ? text.Replace("&", "&&", StringComparison.Ordinal) : AccessKey(text), "Header", "Text", "Content")};");
    else if (caption.Text is { } own)
      this.Emit($"{target}.Text = {Quote(own)};");
    else if (type is "ToolStripButton" or "ToolStripMenuItem" && !caption.IsOfCommand && (icon ?? face) is null)
      this.Record(item.Line, item.Kind, "Connect the original image or content; the item has no text.");
    if ((icon ?? face) is { } shown)
      this.EmitFace(shown, target);

    if (IsFalse(item.Get("IsEnabled")))
      this.Emit($"{target}.Enabled = false;");
    if (item.Get("Visibility") is "Hidden" or "Collapsed")
      this.Emit($"{target}.Visible = false;");
    if (item.Get("ToolTip") is { Length: > 0 } hint)
      this.Emit($"{target}.ToolTipText = {this.Words(item, hint, hint, "ToolTip")};");

    switch (type) {
      case "ToolStripMenuItem":
        if (IsTrue(item.Get("IsCheckable")))
          this.Emit($"{target}.CheckOnClick = true;");
        if (IsTrue(item.Get("IsChecked")))
          this.Emit($"{target}.Checked = true;");
        if (item.Get("InputGestureText") is { Length: > 0 } gesture)
          this.Emit(Shortcut(gesture) is { } keys && !this.IsBoundElsewhere(item, gesture) ? $"{target}.ShortcutKeys = {keys};" : $"{target}.ShortcutKeyDisplayString = {Quote(gesture)};");
        this.Hook(item, "Click", target, "Click");
        if (item is not AddedElement)
          this.Items(item, target, "DropDownItems", container);
        break;

      case "ToolStripButton":
        if (item.Kind is "ToggleButton" or "CheckBox" or "RadioButton") {
          this.Emit($"{target}.CheckOnClick = true;");
          if (IsTrue(item.Get("IsChecked")))
            this.Emit($"{target}.Checked = true;");
        }

        this.Hook(item, "Click", target, "Click");
        break;

      case "ToolStripComboBox":
        foreach (var entry in this.Children(item))
          if (entry.Caption("Content", "Text") is { Length: > 0 } value) {
            this.Emit($"{target}.Items.Add({this.Words(entry, value, value, "Content", "Text")});");
            _converted.Add(entry);
          }
        this.Hook(item, "SelectionChanged", target, "SelectedIndexChanged");
        break;

      case "ToolStripProgressBarItem":
        foreach (var name in (string[])["Maximum", "Minimum", "Value"])
          if (item.Has(name))
            this.Emit($"{target}.{name} = {this.Length(item, item.Number(name), name)};");
        break;
    }
  }

  private static bool IsFalse(string? value) => value is "False" or "false";

  /// <summary>The keys of <c>Ctrl+Shift+S</c>, where they can be a shortcut; WPF only shows the text and binds the keys elsewhere.</summary>
  internal static string? Shortcut(string gesture) {
    var parts = gesture.Split('+', StringSplitOptions.TrimEntries);
    var modifiers = new List<string>();
    foreach (var part in parts[..^1])
      if (part.ToUpperInvariant() switch { "CTRL" or "CONTROL" or "STRG" => "Control", "SHIFT" => "Shift", "ALT" => "Alt", _ => null } is { } modifier)
        modifiers.Add("Keys." + modifier);
      else
        return null;

    var name = parts[^1].ToUpperInvariant() switch {
      [>= '0' and <= '9' and var digit] => "D" + digit,
      "DEL" => "Delete", "INS" => "Insert", "ESC" => "Escape", "RETURN" => "Enter", "PGUP" => "PageUp", "PGDN" => "PageDown", "BACKSPACE" => "Back",
      _ => parts[^1],
    };
    if (!Enum.TryParse<Keys>(name, true, out var key) || !Enum.IsDefined(key) || name.All(char.IsDigit) || key is Keys.None or Keys.Control or Keys.Shift or Keys.Alt)
      return null;

    // A letter alone is typed, no shortcut.
    if (!modifiers.Exists(static m => m != "Keys.Shift") && key is not (>= Keys.F1 and <= Keys.F12) and not Keys.Delete and not Keys.Insert)
      return null;

    return string.Join(" | ", modifiers.Append("Keys." + key));
  }

  private void Pages(ViewElement element, string target, List<ViewElement> children, int width, int height) {
    var selected = element.Number("SelectedIndex", -1);
    var index = 0;
    foreach (var child in children) {
      if (child.Kind != "TabItem") {
        this.Leave(child, "tab control");
        continue;
      }

      var page = this.Part(child, "TabPage");
      _colours[page] = _colours.GetValueOrDefault(target);
      if ((child.Get("Header") ?? child.Part("Header")?.Caption()) is { } header)
        this.Emit($"{page}.Text = {this.Words(child, header, AccessKey(header, false).Replace("&&", "&", StringComparison.Ordinal), "Header")};");
      else
        this.Record(child.LineOf("Header"), "TabItem.Header", "Give the page a caption; its header is no text.");
      if (IsFalse(child.Get("IsEnabled")))
        this.Emit($"{page}.Enabled = false;");
      if (IsTrue(child.Get("IsSelected")))
        selected = index;
      this.Emit($"{target}.TabPages.Add({page});");
      ++index;
      foreach (var content in this.Children(child, page))
        this.Add(content, page, "Fill", Math.Max(1, width - 8), Math.Max(1, height - 32), 0);
    }

    if (selected >= 0 && selected < index)
      this.Emit($"{target}.SelectedIndex = {selected};");
  }

  private void Nodes(string tree, string parent, IEnumerable<ViewElement> children) {
    foreach (var child in children) {
      if (child.Kind != "TreeViewItem" && child is not AddedElement) {
        this.Leave(child, "tree");
        continue;
      }

      var node = this.Part(child, "TreeNode");
      if ((child is AddedElement ? child.Caption() : child.Get("Header") ?? child.Part("Header")?.Caption()) is { } text)
        this.Emit($"{node}.Text = {this.Words(child, text, text, "Header")};");
      else
        this.Record(child.Line, child.Kind, "Review the item template.");
      this.Emit($"{parent}.Nodes.Add({node});");
      this.Nodes(tree, node, this.Children(child));
      if (IsTrue(child.Get("IsExpanded")))
        this.Emit($"{node}.Expand();");
      if (IsTrue(child.Get("IsSelected")))
        this.Emit($"{tree}.SelectedNode = {node};");
    }
  }

  private void Columns(ViewElement view, string target) {
    _converted.Add(view);
    foreach (var child in this.Children(view)) {
      var column = this.Part(child, "ColumnHeader");
      if ((child.Get("Header") ?? child.Part("Header")?.Caption("Content")) is { } header)
        this.Emit($"{column}.Text = {this.Words(child, header, header, "Header")};");
      if (child.Number("Width") is > 0 and var width)
        this.Emit($"{column}.Width = {this.Length(child, width, "Width")};");
      this.Emit($"{target}.Columns.Add({column});");
    }
  }

  private void Grid(ViewElement element, string target) {
    foreach (var (source, name) in ((string, string)[])[
        ("AutoGenerateColumns", "AutoGenerateColumns"), ("IsReadOnly", "ReadOnly"), ("CanUserAddRows", "AllowUserToAddRows"), ("CanUserDeleteRows", "AllowUserToDeleteRows"),
        ("CanUserReorderColumns", "AllowUserToOrderColumns"), ("CanUserResizeColumns", "AllowUserToResizeColumns"), ("CanUserResizeRows", "AllowUserToResizeRows")])
      if (element.Get(source) is { } value)
        this.Emit($"{target}.{name} = {(IsTrue(value) ? "true" : "false")};");
    if (element.Get("HeadersVisibility") is { } headers) {
      this.Emit($"{target}.ShowColumnHeaders = {(headers is "All" or "Column" ? "true" : "false")};");
      this.Emit($"{target}.ShowRowHeaders = {(headers is "All" or "Row" ? "true" : "false")};");
    }

    if (element.Get("SelectionMode") is { } mode)
      this.Emit($"{target}.MultiSelect = {(mode == "Single" ? "false" : "true")};");
    this.Hook(element, "SelectionChanged", target, "SelectionChanged");

    foreach (var child in element.Parts("Columns")) {
      var kind = child.Kind switch { "DataGridTextColumn" => "Text", "DataGridCheckBoxColumn" => "Check", "DataGridComboBoxColumn" => "ComboBox", "DataGridHyperlinkColumn" => "Link", "DataGridTemplateColumn" => "Text", _ => null };
      if (kind is null) {
        this.Leave(child, "grid");
        continue;
      }

      var column = this.Part(child, "DataGridViewColumn");
      this.Emit($"{column}.Kind = DataGridViewColumnKind.{kind};");
      if ((child.Get("Header") ?? child.Part("Header")?.Caption()) is { } header)
        this.Emit($"{column}.HeaderText = {this.Words(child, header, header, "Header")};");
      if (child.Path(kind == "ComboBox" ? "SelectedItemBinding" : "Binding") is { } path)
        this.Emit($"{column}.DataPropertyName = {Quote(path)};");
      if (child.Get("Width") is { } size)
        this.Measure(child, column, size);
      if (child.Number("MinWidth") is > 0 and var least)
        this.Emit($"{column}.MinimumWidth = {this.Length(child, least, "MinWidth")};");
      if (child.Get("IsReadOnly") is { } locked)
        this.Emit($"{column}.ReadOnly = {(IsTrue(locked) ? "true" : "false")};");
      if (child.Get("Visibility") is "Hidden" or "Collapsed")
        this.Emit($"{column}.Visible = false;");
      if (IsFalse(child.Get("CanUserSort")))
        this.Emit($"{column}.SortMode = DataGridViewColumnSortMode.NotSortable;");
      if (child.Get("CanUserResize") is { } resizable)
        this.Emit($"{column}.Resizable = DataGridViewTriState.{(IsTrue(resizable) ? "True" : "False")};");
      this.Emit($"{target}.Columns.Add({column});");
    }
  }

  /// <summary>The width of a grid's column: stars share what is left, <c>Auto</c> and its like measure the cells.</summary>
  private void Measure(ViewElement column, string target, string size) {
    if (size.EndsWith('*') && (size.Length == 1 ? 1 : double.TryParse(size[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var weight) ? weight : 0) is > 0 and var share) {
      this.Emit($"{target}.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;");
      this.Emit(FormattableString.Invariant($"{target}.FillWeight = {(float)(share * 100)}F;"));
    } else if (size is "Auto" or "SizeToCells" or "SizeToHeader")
      this.Emit($"{target}.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;");
    else if (column.Number("Width") is > 0 and var pixels)
      this.Emit($"{target}.Width = {this.Length(column, pixels, "Width")};");
  }
}
