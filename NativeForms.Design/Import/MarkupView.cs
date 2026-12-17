using System.Globalization;
using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using HtmlAgilityPack;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design;

/// <summary>Read the view as data only. No XAML object loader or ASP.NET runtime participates.</summary>
internal sealed class MarkupView(string path, MigrationReport report) {
  internal sealed record Element(string Kind, int Line, Dictionary<string, string> Attributes, List<Element> Children, string Text) {
    internal string? Get(string name) => this.Attributes.GetValueOrDefault(name);
    internal int Number(string name, int fallback = 0) {
      var text = this.Get(name)?.Trim();
      if (text?.EndsWith("px", StringComparison.OrdinalIgnoreCase) == true)
        text = text[..^2];
      return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
        ? (int)Math.Clamp(Math.Round(value), -32000, 32000) : fallback;
    }
  }

  private readonly StringBuilder _fields = new();
  private readonly StringBuilder _body = new();
  private readonly HashSet<string> _names = new(StringComparer.Ordinal) { "InitializeComponent", "Controls", "Text", "Name", "Size", "ClientSize" };
  internal readonly List<(int Line, string Target, string Event, string Method)> Events = [];
  internal readonly List<(string Button, MarkupView Destination)> Links = [];
  private string? _hostedPage;
  internal bool NavigationHost { get; private set; }
  internal string Path => path;
  internal string ClassName { get; private set; } = "";
  internal string Namespace { get; private set; } = "";
  internal bool UserControl { get; private set; }
  internal bool Web => !path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);

  private void Record(int line, string item, string detail, MigrationOutcome outcome = MigrationOutcome.NeedsAttention)
    => report.Add(new(path, line, item, outcome, detail));

  private static string Quote(string text) => SymbolDisplay.FormatLiteral(text, true);
  private void Emit(string statement) => _body.Append("    ").AppendLine(statement);

  internal bool Read(string file, string defaultNamespace, HashSet<string> used) {
    var root = this.Web ? this.Html(file) : Xml(file);
    if (!this.Web && root.Kind is not ("Window" or "Page" or "ContentPage" or "ContentView" or "UserControl" or "NavigationWindow" or "FlyoutPage" or "TabbedPage")) {
      this.Record(root.Line, root.Kind, "Kept as original markup. Review application startup, resources and navigation separately.");
      return false;
    }

    var parts = root.Get("Class")?.Split('.');
    this.Namespace = string.Join('.', (parts is { Length: > 1 } && parts.All(CodeNames.IsValid) ? parts[..^1] : defaultNamespace.Split('.')).Select(CodeNames.Escape));
    var name = parts?.Last() ?? System.IO.Path.GetFileNameWithoutExtension(path);
    if (!CodeNames.IsValid(name) || CodeNames.Escape(name) != name || name == "NativeFormsStartup")
      name = "ImportedView";
    this.ClassName = name;
    for (var i = 2; !used.Add(this.ClassName); ++i)
      this.ClassName = name + i.ToString(CultureInfo.InvariantCulture);
    _names.Add(this.ClassName);
    this.UserControl = root.Kind is "ContentView" or "UserControl" || path.EndsWith(".ascx", StringComparison.OrdinalIgnoreCase);
    this.Record(root.Line, root.Kind, $"Converted to {this.Namespace}.{this.ClassName}. Review sizing and platform-specific behavior.", MigrationOutcome.Adjusted);
    var width = Math.Max(160, root.Number("Width", root.Number("WidthRequest", 720)));
    var height = Math.Max(100, root.Number("Height", root.Number("HeightRequest", 520)));
    this.Emit($"this.{(this.UserControl ? "Size" : "ClientSize")} = new Size({width}, {height});");
    this.Emit($"this.Text = {Quote(root.Get("Title") ?? name)};");
    this.Review(root);
    var children = this.Children(root).ToList();
    if (children.Count == 1)
      _hostedPage = children[0].Kind;
    if (this.Web || children.Count > 1)
      children = [new("StackPanel", root.Line, new(), children, "")];
    foreach (var child in children)
      this.Add(child, "this", "Form", width, height, 0);
    return true;
  }

  internal void AddPageLinks(List<MarkupView> views) {
    if (this.UserControl || (!this.NavigationHost && !views.Any(v => !v.UserControl && v.ClassName == _hostedPage)))
      return;
    var destinations = views.Where(v => !v.UserControl && v != this && !v.NavigationHost && v._hostedPage != this.ClassName).ToList();
    if (destinations.Count == 0)
      return;
    this.Record(1, "Navigation", "Added links to converted pages. Review navigation state and back-stack behavior.", MigrationOutcome.Fallback);
    this.Emit("this.importedPages = new Hawkynt.NativeForms.FlowLayoutPanel();");
    _fields.AppendLine("  private Hawkynt.NativeForms.FlowLayoutPanel importedPages;");
    this.Emit("this.importedPages.Dock = DockStyle.Top;");
    this.Emit("this.importedPages.Size = new Size(720, 88);");
    this.Emit("this.importedPages.AutoScroll = true;");
    this.Emit("this.Controls.Add(this.importedPages);");
    foreach (var view in destinations) {
      var button = "open" + view.ClassName;
      while (!_names.Add(button))
        button += "_";
      _fields.AppendLine($"  private Hawkynt.NativeForms.Button {button};");
      this.Emit($"this.{button} = new Hawkynt.NativeForms.Button();");
      this.Emit($"this.{button}.Text = {Quote(view.ClassName)};");
      this.Emit($"this.{button}.Size = new Size(216, 36);");
      this.Emit($"this.importedPages.Controls.Add(this.{button});");
      this.Links.Add((button, view));
    }
  }

  internal string Designer(IEnumerable<string> hooks) => $$"""
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace {{this.Namespace}};

    partial class {{this.ClassName}} {
    {{_fields}}
      private void InitializeComponent() {
    {{_body}}{{string.Concat(hooks.Select(h => "    " + h + "\n"))}}  }
    }
    """;

  private static Element Xml(string file) {
    using var reader = XmlReader.Create(file, new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
    return Convert(XElement.Load(reader, LoadOptions.SetLineInfo), 0);
    static Element Convert(XElement node, int depth) {
      if (depth > 150)
        throw new InvalidDataException("View nesting exceeds 150 levels.");
      var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
      foreach (var a in node.Attributes())
        if (!a.IsNamespaceDeclaration && a.Name.NamespaceName is not ("http://schemas.microsoft.com/expression/blend/2008" or "http://schemas.openxmlformats.org/markup-compatibility/2006"))
          attributes[a.Name.LocalName] = a.Value;
      return new(node.Name.LocalName, ((IXmlLineInfo)node).LineNumber, attributes,
        node.Elements().Select(e => Convert(e, depth + 1)).ToList(), string.Concat(node.Nodes().OfType<XText>().Select(t => t.Value)).Trim());
    }
  }

  private Element Html(string file) {
    var document = new HtmlDocument { OptionMaxNestedChildNodes = 150 };
    var markup = File.ReadAllText(file);
    document.LoadHtml(markup);
    this.Record(1, "WebForms", "Review server code, page lifecycle, validation, master pages, HTML styling and postbacks. Only the local UI is converted.");
    return new("Page", 1, new(), Nodes(document.DocumentNode).ToList(), "");

    IEnumerable<Element> Nodes(HtmlNode parent) {
      foreach (var node in parent.ChildNodes) {
        if (node.NodeType == HtmlNodeType.Comment)
          continue;
        if (node.NodeType == HtmlNodeType.Text) {
          var text = WebUtility.HtmlDecode(node.InnerText).Trim();
          if (text.Length != 0 && !text.Contains("<%", StringComparison.Ordinal))
            yield return new("Label", node.Line, new(), [], text);
          continue;
        }
        var attrs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in node.Attributes)
          attrs[a.Name] = WebUtility.HtmlDecode(a.Value) ?? "";
        var tag = node.Name.ToLowerInvariant();
        if (tag is "head" or "script" or "style" or "br" or "link" or "meta" or "title" || tag.StartsWith("<%", StringComparison.Ordinal))
          continue;
        if (tag is "html" or "body" or "form" or "asp:content" or "asp:contentplaceholder" || tag == "div" && !attrs.ContainsKey("id")) {
          foreach (var child in Nodes(node))
            yield return child;
          continue;
        }

        var kind = tag switch {
          "asp:textbox" or "textarea" => "TextBox",
          "input" => attrs.GetValueOrDefault("type")?.ToLowerInvariant() switch {
            "button" or "submit" or "reset" => "Button", "checkbox" => "CheckBox", "radio" => "RadioButton",
            "password" => "PasswordBox", "hidden" => "Hidden", _ => "TextBox",
          },
          "button" or "asp:button" or "asp:linkbutton" or "asp:imagebutton" => "Button",
          "asp:radiobutton" => "RadioButton", "asp:checkbox" => "CheckBox",
          "asp:listbox" => "ListBox", "asp:dropdownlist" or "select" => "ComboBox",
          "asp:listitem" or "option" => "ListBoxItem", "asp:gridview" or "asp:datagrid" => "DataGrid",
          "asp:image" or "img" => "Image", "asp:calendar" => "Calendar",
          "label" or "asp:label" or "asp:literal" or "asp:hyperlink" or "p" or "span" or "a" or "h1" or "h2" or "h3" when !node.ChildNodes.Any(c => c.Name.StartsWith("asp:", StringComparison.Ordinal)) => "Label",
          "div" or "asp:panel" or "section" or "fieldset" or "table" or "td" or "tbody" or "ul" or "li" => "StackPanel",
          "tr" => "HorizontalStackLayout",
          _ => tag,
        };
        if (kind == "Hidden")
          continue;
        if (tag == "textarea" || attrs.GetValueOrDefault("TextMode") == "MultiLine")
          attrs["AcceptsReturn"] = "true";
        if (attrs.GetValueOrDefault("TextMode") == "Password")
          kind = "PasswordBox";
        var leaf = kind is "Label" or "Button" or "CheckBox" or "RadioButton" or "ListBoxItem" or "TextBox" or "PasswordBox";
        var caption = leaf ? string.Join(" ", WebUtility.HtmlDecode(node.InnerText).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) : "";
        if (tag is "h1" or "h2" or "h3")
          attrs["FontWeight"] = "Bold";
        yield return new(kind, node.Line, attrs, leaf ? [] : Nodes(node).ToList(), caption);
      }
    }
  }

  private IEnumerable<Element> Children(Element element) {
    foreach (var child in element.Children) {
      if (child.Kind is "Grid.RowDefinitions" or "Grid.ColumnDefinitions")
        continue;
      if (child.Kind == "BoxView" && child.Number("HeightRequest", 10) <= 2) {
        this.Record(child.Line, "BoxView", "Omitted a decorative separator.", MigrationOutcome.Adjusted);
        continue;
      }
      if (child.Kind.EndsWith(".Content", StringComparison.Ordinal) || child.Kind.EndsWith(".Children", StringComparison.Ordinal)) {
        foreach (var nested in child.Children)
          yield return nested;
      } else if (child.Kind.Contains('.') || child.Kind is "ResourceDictionary" or "Style" or "DataTemplate" or "ControlTemplate") {
        this.Record(child.Line, child.Kind, "Review this property or template in the original view.");
      } else
        yield return child;
    }
  }

  private void Review(Element element) {
    foreach (var (name, value) in element.Attributes) {
      if (value.StartsWith('{') || value.Contains("<%", StringComparison.Ordinal)) {
        this.Record(element.Line, name, $"Recreate the binding, resource or expression {value}.");
        continue;
      }
      switch (name.ToLowerInvariant()) {
        case "name" or "class" or "id" or "runat" or "title" or "text" or "content" or "value" or "header" or "width" or "height"
          or "widthrequest" or "heightrequest" or "grid.row" or "grid.column" or "grid.rowspan" or "grid.columnspan" or "rowdefinitions"
          or "columndefinitions" or "orientation" or "isenabled" or "enabled" or "isvisible" or "visibility" or "visible" or "ischecked"
          or "istoggled" or "checked" or "isreadonly" or "readonly" or "acceptsreturn" or "placeholder" or "placeholdertext" or "textmode"
          or "canvas.left" or "canvas.top" or "click" or "onclick" or "clicked" or "textchanged" or "ontextchanged" or "selectedindexchanged"
          or "onselectedindexchanged" or "selectionchanged" or "checkedchanged" or "oncheckedchanged" or "selectedindex" or "margin" or "padding":
          break;
        default:
          this.Record(element.Line, name, $"Review {element.Kind}.{name} = {value} in the original view.");
          break;
      }
    }
  }

  private static string? Literal(string? text) => text is null || text.StartsWith('{') || text.Contains("<%", StringComparison.Ordinal) ? null : text;

  private void GroupOverlappingLabels(List<Element> children) {
    var labels = children.Where(c => c.Kind is "Label" or "TextBlock")
      .GroupBy(c => (c.Number("Grid.Row"), c.Number("Grid.Column"), c.Number("Grid.RowSpan", 1), c.Number("Grid.ColumnSpan", 1)));
    foreach (var group in labels.Where(g => g.Count() > 1).ToList()) {
      var first = group.First();
      var placement = first.Attributes.Where(a => a.Key.StartsWith("Grid.", StringComparison.Ordinal)).ToDictionary();
      placement["RowDefinitions"] = string.Join(",", group.Select(c => Math.Max(16, c.Number("FontSize", 16)) + "*"));
      var nested = new List<Element>();
      foreach (var label in group) {
        var attributes = label.Attributes.Where(a => !a.Key.StartsWith("Grid.", StringComparison.Ordinal)).ToDictionary(StringComparer.OrdinalIgnoreCase);
        attributes["Grid.Row"] = nested.Count.ToString(CultureInfo.InvariantCulture);
        nested.Add(label with { Attributes = attributes });
      }
      var position = children.IndexOf(first);
      foreach (var label in group)
        children.Remove(label);
      children.Insert(position, new("Grid", first.Line, placement, nested, ""));
      this.Record(first.Line, "Grid", "Stacked labels sharing the same cell so each remains visible.", MigrationOutcome.Adjusted);
    }
  }

  private void Add(Element element, string parent, string container, int availableWidth, int availableHeight, int index) {
    var kind = element.Kind;
    this.NavigationHost |= kind == "NavigationView";
    var type = kind switch {
      "TextBlock" or "Label" or "Run" => "Label",
      "Button" or "HyperlinkButton" => "Button",
      "TextBox" or "Entry" or "Editor" or "SearchBar" or "PasswordBox" => "TextBox",
      "ToggleSwitch" or "Switch" or "ToggleButton" or "CheckBox" => "CheckBox",
      "RadioButton" => "RadioButton", "Image" => "PictureBox",
      "ComboBox" or "Picker" => "ComboBox",
      "ListView" or "ListBox" or "CollectionView" => "ListBox",
      "Slider" => "TrackBar", "ProgressBar" => "ProgressBar",
      "DatePicker" => "DateTimePicker", "Calendar" => "MonthCalendar",
      "DataGrid" or "GridView" => "DataGridView",
      "Grid" => "TableLayoutPanel",
      "StackPanel" or "StackLayout" or "HorizontalStackLayout" or "VerticalStackLayout" or "WrapPanel" or "FlexLayout" => "FlowLayoutPanel",
      "GroupBox" => "GroupBox",
      "Border" or "Canvas" or "AbsoluteLayout" or "ScrollViewer" or "ScrollView" or "Frame" or "ContentView" or "Panel" or "DockPanel" => "Panel",
      _ => "",
    };
    var fallback = type.Length == 0;
    if (fallback)
      type = "Panel";
    var sourceName = element.Get("Name") ?? element.Get("ID");
    var name = sourceName;
    if (string.IsNullOrEmpty(name) || !CodeNames.IsValid(name) || CodeNames.Escape(name) != name || !_names.Add(name)) {
      var prefix = char.ToLowerInvariant(type[0]) + type[1..];
      for (var n = 1; !_names.Add(name = prefix + n.ToString(CultureInfo.InvariantCulture)); ++n) { }
    }
    var target = "this." + name;
    this.Record(element.Line, name, $"{kind} → {type}", fallback ? MigrationOutcome.Fallback : MigrationOutcome.Mapped);
    this.Review(element);
    _fields.AppendLine($"  private Hawkynt.NativeForms.{type} {name};");
    this.Emit($"{target} = new Hawkynt.NativeForms.{type}();");
    this.Emit($"{target}.Name = {Quote(name)};");
    var children = this.Children(element).ToList();
    if (kind == "Grid")
      this.GroupOverlappingLabels(children);
    var horizontal = kind == "HorizontalStackLayout" || element.Get("Orientation") == "Horizontal";
    var nested = type is "Panel" or "GroupBox" or "FlowLayoutPanel" or "TableLayoutPanel";
    var height = Math.Clamp(element.Number("Height", element.Number("HeightRequest", nested ? Math.Max(48, children.Count * 42) : 32)), 1, 32000);
    var width = Math.Clamp(element.Number("Width", element.Number("WidthRequest", container == "Horizontal" ? 120 : availableWidth - 12)), 1, 32000);
    if (this.Web && type == "Label" && element.Text.Length > 60) {
      this.Emit($"{target}.UseNativeWidget = false;");
      height = Math.Max(height, 22 * Math.Min(100, 1 + element.Text.Length / Math.Max(1, width / 9)));
    }
    if (container is "Form" or "TableLayoutPanel" or "Fill") {
      height = availableHeight;
      width = availableWidth;
      this.Emit($"{target}.Dock = DockStyle.Fill;");
    }
    var x = element.Number("Canvas.Left");
    var y = element.Number("Canvas.Top", container == "Panel" ? index * 36 : 0);
    this.Emit($"{target}.Location = new Point({x}, {y});");
    this.Emit($"{target}.Size = new Size({width}, {height});");
    if (type == "Label") {
      var horizontalText = (element.Get("HorizontalTextAlignment") ?? element.Get("TextAlignment") ?? element.Get("HorizontalAlignment")) switch {
        "Center" => "Center", "Right" or "End" => "Right", _ => "Left",
      };
      var verticalText = (element.Get("VerticalTextAlignment") ?? element.Get("VerticalAlignment")) switch {
        "Center" => "Middle", "Bottom" or "End" => "Bottom", _ => "Top",
      };
      this.Emit($"{target}.TextAlign = Hawkynt.NativeForms.Drawing.ContentAlignment.{verticalText}{horizontalText};");
    }
    var bold = element.Get("FontWeight") == "Bold" || element.Get("FontAttributes") == "Bold";
    var font = element.Number("FontSize");
    if (bold || font is > 0 and <= 256) {
      var size = font is > 0 and <= 256 ? font * 0.75f : 11f;
      var style = bold ? "Bold" : "Regular";
      this.Emit(FormattableString.Invariant($"{target}.Font = new Hawkynt.NativeForms.Drawing.Font(\"Segoe UI\", {size}F, Hawkynt.NativeForms.Drawing.FontStyle.{style});"));
    }
    foreach (var side in new[] { "Padding", "Margin" }) {
      if (element.Get(side) is not { } raw)
        continue;
      var numbers = raw.Split(',').Select(s => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v is >= 0 and <= 10000 ? v : -1).ToArray();
      if (numbers.Length == 2)
        numbers = [..numbers, ..numbers];
      if ((numbers.Length == 1 || numbers.Length == 4) && numbers.All(v => v >= 0))
        this.Emit($"{target}.{side} = new Padding({string.Join(", ", numbers)});");
      else
        this.Record(element.Line, side, "Review spacing " + raw);
    }

    var caption = Literal(element.Get("Text") ?? element.Get("Content") ?? element.Get("Header") ?? element.Get("Value") ?? element.Text);
    if (caption is { Length: > 0 } && type is "Label" or "Button" or "CheckBox" or "RadioButton" or "TextBox" or "GroupBox" && kind != "PasswordBox") {
      if (type != "TextBox")
        caption = caption.Replace("&", "&&", StringComparison.Ordinal);
      this.Emit($"{target}.Text = {Quote(caption)};");
    }
    if (element.Get("IsEnabled") is "False" or "false" || element.Get("Enabled") is "False" or "false")
      this.Emit($"{target}.Enabled = false;");
    if ((element.Get("Visibility") ?? element.Get("IsVisible") ?? element.Get("Visible")) is "Hidden" or "Collapsed" or "False" or "false")
      this.Emit($"{target}.Visible = false;");
    if (type is "CheckBox" or "RadioButton" && (element.Get("IsChecked") ?? element.Get("Checked") ?? element.Get("IsToggled")) is "True" or "true" or "checked")
      this.Emit($"{target}.Checked = true;");
    if (type == "TextBox") {
      if (kind == "Editor" || element.Get("AcceptsReturn") is "True" or "true")
        this.Emit($"{target}.Multiline = true;");
      if ((element.Get("IsReadOnly") ?? element.Get("ReadOnly")) is "True" or "true")
        this.Emit($"{target}.ReadOnly = true;");
      if (kind == "PasswordBox")
        this.Emit($"{target}.PasswordChar = '*';");
      if (Literal(element.Get("Placeholder") ?? element.Get("PlaceholderText")) is { } hint)
        this.Emit($"{target}.PlaceholderText = {Quote(hint)};");
    }

    var eventName = type switch {
      "Button" => "Click", "TextBox" => "TextChanged", "ComboBox" or "ListBox" => "SelectedIndexChanged",
      "CheckBox" or "RadioButton" => "CheckedChanged", _ => "",
    };
    if (eventName.Length > 0 && (element.Get(eventName) ?? element.Get("On" + eventName)
        ?? (eventName == "Click" ? element.Get("Clicked") : eventName == "SelectedIndexChanged" ? element.Get("SelectionChanged") : null)) is { } method)
      this.Events.Add((element.Line, target, eventName, method));

    this.Emit($"{parent}.Controls.Add({target});");
    if (container == "TableLayoutPanel") {
      var col = Math.Clamp(element.Number("Grid.Column"), 0, 255);
      var row = Math.Clamp(element.Number("Grid.Row"), 0, 255);
      this.Emit($"{parent}.SetCellPosition({target}, {col}, {row});");
      foreach (var axis in new[] { "Column", "Row" })
        if (element.Number("Grid." + axis + "Span") is > 1 and <= 256 and var span)
          this.Emit($"{parent}.Set{axis}Span({target}, {span});");
    }
    if (type is "ComboBox" or "ListBox") {
      foreach (var child in children) {
        var value = Literal(child.Get("Content") ?? child.Get("Text") ?? child.Text);
        if (!string.IsNullOrEmpty(value))
          this.Emit($"{target}.Items.Add({Quote(value)});");
        else
          this.Record(child.Line, child.Kind, "Review the item template.");
      }
      if (element.Number("SelectedIndex", -1) is >= 0 and var selected && selected < children.Count)
        this.Emit($"{target}.SelectedIndex = {selected};");
      return;
    }
    if (!nested) {
      if (children.Count > 0 || type is "DataGridView" or "PictureBox")
        this.Record(element.Line, name, "Connect the original data, image or nested content.");
      return;
    }

    var layout = children.Count == 1 && kind != "Canvas" ? "Fill" : "Panel";
    if (type == "FlowLayoutPanel") {
      layout = horizontal ? "Horizontal" : "Vertical";
      this.Emit($"{target}.FlowDirection = FlowDirection.{(horizontal ? "LeftToRight" : "TopDown")};");
      this.Emit($"{target}.WrapContents = {(kind == "WrapPanel" ? "true" : "false")};");
      this.Emit($"{target}.AutoScroll = true;");
    } else if (type == "TableLayoutPanel") {
      layout = type;
      width /= Axis("Column", "Width");
      height /= Axis("Row", "Height");
    } else if (kind is "ScrollViewer" or "ScrollView")
      this.Emit($"{target}.AutoScroll = true;");

    for (var i = 0; i < children.Count; ++i)
      this.Add(children[i], target, layout, Math.Max(width, 1), Math.Max(height, 1), i);

    int Axis(string axis, string measure) {
      var key = axis + "Definitions";
      var specs = element.Get(key)?.Split(',') ?? element.Children.FirstOrDefault(e => e.Kind == "Grid." + key)?.Children
        .Select(e => e.Get(measure) ?? "*").ToArray() ?? [];
      var count = Math.Clamp(Math.Max(specs.Length, children.Select(c => c.Number("Grid." + axis) + c.Number("Grid." + axis + "Span", 1)).DefaultIfEmpty(1).Max()), 1, 256);
      this.Emit($"{target}.{axis}Count = {count};");
      for (var i = 0; i < count; ++i) {
        var spec = i < specs.Length ? specs[i].Trim() : "*";
        var mode = spec == "Auto" ? "AutoSize" : spec.EndsWith('*') ? "Percent" : "Absolute";
        if (!float.TryParse(spec.TrimEnd('*'), NumberStyles.Float, CultureInfo.InvariantCulture, out var size) || !float.IsFinite(size) || size is < 0 or > 32000)
          size = 1;
        this.Emit(FormattableString.Invariant($"{target}.{axis}Styles.Add(new {axis}Style(SizeType.{mode}, {size}F));"));
      }
      return count;
    }
  }
}
