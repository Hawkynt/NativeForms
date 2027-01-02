using System.Globalization;
using System.Net;
using System.Text;
using HtmlAgilityPack;
using Microsoft.CodeAnalysis.CSharp;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;

namespace Hawkynt.NativeForms.Design;

/// <summary>
/// Converts a view: XAML through the XAML model (<see cref="XamlDocument"/>), WebForms through its HTML. The view is data only;
/// no XAML object loader or ASP.NET runtime participates.
/// </summary>
/// <param name="path">The view's path for the report.</param>
/// <param name="report">Takes what was converted, and what was not.</param>
/// <param name="dialect">The dialect the project uses; without one the view decides.</param>
/// <param name="resources">The project's resources; without them the view only has its own.</param>
internal sealed partial class MarkupView(string path, MigrationReport report, XamlDialect? dialect = null, XamlResources? resources = null) {
  private readonly StringBuilder _fields = new();
  private readonly StringBuilder _body = new();
  private readonly HashSet<string> _names = new(StringComparer.Ordinal) { "InitializeComponent", "Controls", "Text", "Name", "Size", "ClientSize", ApplyTheme, "LeaveTheme", OpenAddress };
  internal readonly List<(int Line, string Target, string Event, string Method)> Events = [];
  internal readonly List<(string Button, MarkupView Destination)> Links = [];
  private readonly List<ViewElement> _converted = [];

  /// <summary>What the XAML model reports. It counts for a file that is converted: what is unknown in another one does not matter.</summary>
  private readonly MigrationReport _model = new();
  private bool _hasApart;
  private string? _hostedPage;

  /// <summary>The root of a view that is a panel or a control; the user control has it as its only child.</summary>
  private ViewElement? _rootPanel;
  private XamlResources? _own;
  internal bool IsWpf { get; private set; }
  /// <summary>Whether it is a dictionary of resources, and at which line.</summary>
  internal int? Dictionary { get; private set; }
  internal bool NavigationHost { get; private set; }
  internal string Path => path;

  /// <summary>The entry that says why the file could not be read.</summary>
  internal MigrationItem? Unreadable { get; private set; }

  /// <summary>The class <c>x:Class</c> names, with its namespace; <see langword="null"/> where the view names none.</summary>
  internal string? CodeClass { get; private set; }
  internal string ClassName { get; private set; } = "";
  internal string Namespace { get; private set; } = "";
  internal bool UserControl { get; private set; }
  internal bool Web => !path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);

  internal void Record(int line, string item, string detail, MigrationOutcome outcome = MigrationOutcome.NeedsAttention)
    => report.Add(new(path, line, item, outcome, detail));

  private static string Quote(string text) => SymbolDisplay.FormatLiteral(text, true);

  /// <summary>A value as code: the constant of the resource an element has it from, else the value itself.</summary>
  /// <param name="element">The element.</param>
  /// <param name="type">The type of the value.</param>
  /// <param name="code">The value.</param>
  /// <param name="member">The member that has it.</param>
  private string Shared(ViewElement element, string type, string code, string member)
    => resources?.Constants is { } constants && element.From(member) is { } from ? constants.Use(from, type, code, this.Namespace) : code;

  /// <summary>A length as code: the constant when one of the members has it, and the view did not limit or compute another.</summary>
  private string Length(ViewElement element, int value, params ReadOnlySpan<string> members) {
    var code = value.ToString(CultureInfo.InvariantCulture);
    foreach (var member in members)
      if (element.Has(member) && element.Number(member, int.MinValue) == value)
        return this.Shared(element, "int", code, member);
    return code;
  }

  /// <summary>A text as code, also where the view writes it in another way than XAML.</summary>
  /// <param name="element">The element.</param>
  /// <param name="text">The text it has.</param>
  /// <param name="written">The text as the control takes it.</param>
  /// <param name="members">The members that could have it.</param>
  private string Words(ViewElement element, string text, string written, params ReadOnlySpan<string> members) {
    if (resources?.Constants is { } constants)
      foreach (var member in members)
        if (element.Has(member) && element.From(member, text) is { } from)
          return constants.Use(from, "string", Quote(written), this.Namespace);
    return Quote(written);
  }

  private void Emit(string statement) => _body.Append("    ").AppendLine(statement);

  internal bool Read(string file, string defaultNamespace, HashSet<string> used) {
    var root = this.Web ? this.Html(file) : this.Xaml(file);
    if (root is null)
      return false;

    this.CodeClass = this.Web ? null : root.Get("Class");
    var parts = root.Get("Class")?.Split('.');
    this.Namespace = string.Join('.', (parts is { Length: > 1 } && parts.All(CodeNames.IsValid) ? parts[..^1] : defaultNamespace.Split('.')).Select(CodeNames.Escape));
    var name = parts?.Last() ?? System.IO.Path.GetFileNameWithoutExtension(path);
    if (!CodeNames.IsValid(name) || CodeNames.Escape(name) != name || name == "NativeFormsStartup")
      name = "ImportedView";
    this.ClassName = name;
    for (var i = 2; !used.Add(this.ClassName); ++i)
      this.ClassName = name + i.ToString(CultureInfo.InvariantCulture);
    _names.Add(this.ClassName);
    this.UserControl = _rootPanel is not null || root.Kind is "ContentView" or "UserControl" || path.EndsWith(".ascx", StringComparison.OrdinalIgnoreCase);
    this.Record(root.Line, root.Kind, $"Converted to {this.Namespace}.{this.ClassName}{(_rootPanel is null ? "" : $", a user control with the {root.Kind} in it")}. Review sizing and platform-specific behavior.", MigrationOutcome.Adjusted);
    var width = Math.Max(160, root.Number("Width", root.Number("WidthRequest", 720)));
    var height = Math.Max(100, root.Number("Height", root.Number("HeightRequest", 520)));
    if (_rootPanel?.Spacing("Margin") is { } around)
      (width, height) = (width + (int)Math.Round(around.Left + around.Right), height + (int)Math.Round(around.Top + around.Bottom));
    this.Emit($"this.{(this.UserControl ? "Size" : "ClientSize")} = new Size({this.Length(root, width, "Width", "WidthRequest")}, {this.Length(root, height, "Height", "HeightRequest")});");
    this.Emit($"this.Text = {(root.Get("Title") is { } title ? this.Words(root, title, title, "Title") : Quote(name))};");
    if (!this.UserControl && this.PictureOf(root, "Icon")?.Image is { } icon)
      this.Emit($"this.Icon = {this.Images!.Use(icon, this.Namespace)};");
    this.Bind(root, "Form", "this", null);
    if (_rootPanel is not null)
      root = new AddedElement("UserControl", root.Line, root);
    _converted.Add(root);
    this.Paint(root, "this", "Form", "");
    if (root.Get("Grid.IsSharedSizeScope") == "True")
      this.Emit("this.IsSharedSizeScope = true;");
    var children = this.Children(root, "this").ToList();
    if (children.Count == 1)
      _hostedPage = children[0].Kind;
    if (this.Web || children.Count > 1)
      children = [new AddedElement("StackPanel", root.Line, children)];
    foreach (var child in children)
      this.Add(child, "this", "Form", width, height, 0);
    this.EmitPopups();
    this.EmitLabelled();
    if (this.IsWpf)
      this.Hook(_rootPanel ?? root, "Loaded", "this", "Load");
    foreach (var element in _converted)
      element.Review(this);
    foreach (var item in _model.Items)
      report.Add(item);
    if (resources is null)
      _own?.Finish(this.IsWpf);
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
    using Hawkynt.NativeForms;{{(this.BindingStatements.Count == 0 ? "" : "\nusing Hawkynt.NativeForms.ComponentModel;")}}

    namespace {{this.Namespace}};

    partial class {{this.ClassName}} {
    {{_fields}}{{string.Concat(this.ResourceFields.Select(static f => $"  private {f.Type} {f.Name};\n"))}}
      private void InitializeComponent() {
    {{_body}}{{this.FollowTheme}}{{string.Concat(hooks.Select(h => "    " + h + "\n"))}}{{string.Concat(this.ResourceFields.Select(static f => $"    this.{f.Name} = {f.Value};\n"))}}{{string.Concat(this.BindingStatements.Select(static b => "    " + b.Code + "\n"))}}  }
    {{this.ThemeMethods}}{{this.LinkMethods}}}
    """;

  /// <summary>Reads a XAML file; <see langword="null"/> when it is no view, which the report then says.</summary>
  private XamlViewElement? Xaml(string file) {
    var document = XamlDocument.Read(new StringReader(SourceEncoding.Decode(File.ReadAllBytes(file), 1252, xml: true).Text), path, _model, dialect);
    this.IsWpf = document.Dialect == XamlDialect.Wpf;
    this.Arranges = this.IsWpf || document.Dialect == XamlDialect.WinUI;
    var isView = document.Root?.Type.Name is "Window" or "Page" or "ContentPage" or "ContentView" or "UserControl" or "NavigationWindow" or "FlyoutPage" or "TabbedPage";
    if (document.Root is { Type.Name: "ResourceDictionary" } dictionary) {
      this.Dictionary = dictionary.Position.Line;
      return null;
    }
    var isPanel = !isView && document.Root is { } panel && panel.Directive("Class") is not null && IsShown(document.Dialect.Find(panel.Type));
    if (document.Root is { } root && !isView && !isPanel) {
      this.Record(root.Position.Line, root.Type.Name, "Kept as original markup. Review application startup, resources and navigation separately.");
      return null;
    }

    if (document.Root is not null) {
      var view = new XamlViewElement(document, document.Root, _own = resources ?? new(static _ => null, "", "", report, document.Dialect), _own.Application);
      if (isPanel)
        _rootPanel = view;
      return view;
    }

    this.Unreadable = _model.Items[0];
    report.Add(this.Unreadable);
    return null;
  }

  /// <summary>Whether it is a panel or a control, which a view can have as its root instead of a window, a page or a user control.</summary>
  private static bool IsShown(XamlTypeInfo? type)
    => type?.Bases.Any(static b => b.Name is "UIElement" or "View") == true && !type.Bases.Any(static b => b.Name is "Page" or "Window");

  /// <summary>Says once per view that it has design-time members.</summary>
  internal void ReportApart(int line) {
    if (!_hasApart)
      this.Record(line, "Design time", "Design-time and ignorable markup, such as d:DesignWidth, stays in the original view.", MigrationOutcome.Adjusted);
    _hasApart = true;
  }

  private ViewElement Html(string file) {
    var document = new HtmlDocument { OptionMaxNestedChildNodes = 150 };
    var markup = File.ReadAllText(file);
    document.LoadHtml(markup);
    this.Record(1, "WebForms", "Review server code, page lifecycle, validation, master pages, HTML styling and postbacks. Only the local UI is converted.");
    return new HtmlViewElement("Page", 1, new(), Nodes(document.DocumentNode).ToList(), "");

    IEnumerable<ViewElement> Nodes(HtmlNode parent) {
      foreach (var node in parent.ChildNodes) {
        if (node.NodeType == HtmlNodeType.Comment)
          continue;
        if (node.NodeType == HtmlNodeType.Text) {
          var text = WebUtility.HtmlDecode(node.InnerText).Trim();
          if (text.Length != 0 && !text.Contains("<%", StringComparison.Ordinal))
            yield return new HtmlViewElement("Label", node.Line, new(), [], text);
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
        yield return new HtmlViewElement(kind, node.Line, attrs, leaf ? [] : Nodes(node).ToList(), caption);
      }
    }
  }

  private IEnumerable<ViewElement> Children(ViewElement element, string? parent = null) {
    foreach (var child in element.Children)
      if (this.CollectPopup(child, parent))
        continue;
      else if (child.Kind == "BoxView" && child.Number("HeightRequest", 10) <= 2)
        this.Record(child.Line, "BoxView", "Omitted a decorative separator.", MigrationOutcome.Adjusted);
      else if (child.Kind is "ResourceDictionary" or "Style" or "DataTemplate" or "ControlTemplate")
        this.Record(child.Line, child.Kind, "Review this property or template in the original view.");
      else {
        this.TextOf(child);
        yield return child;
      }
  }

  private void GroupOverlappingLabels(List<ViewElement> children) {
    foreach (var group in children.Where(c => c.Kind is "Label" or "TextBlock").GroupBy(c => c.Cell).Where(g => g.Count() > 1).ToList()) {
      var first = group.First();
      var grid = new AddedElement("Grid", first.Line, group.ToArray()) {
        Cell = group.Key, Rows = group.Select(c => new XamlGridLength(Math.Max(16, c.Number("FontSize", 16)), XamlGridUnit.Star)).ToArray(),
      };
      children.Insert(children.IndexOf(first), grid);
      var row = 0;
      foreach (var label in group.ToArray()) {
        children.Remove(label);
        label.Cell = (row++, 0, 1, 1);
      }

      this.Record(first.Line, "Grid", "Stacked labels sharing the same cell so each remains visible.", MigrationOutcome.Adjusted);
    }
  }

  private string Place(ViewElement element, string? parent, string container, int availableWidth, int availableHeight, int index, Room room = default) {
    if (element.Kind == "Image")
      this.PictureOf(element, "Source"); // its size counts already for what goes around it
    if (this.Arranges && this.Wrapped(element, container, room, availableWidth, availableHeight) is { } wrapped)
      element = wrapped;
    var kind = element.Kind;
    this.NavigationHost |= kind == "NavigationView";
    var type = this.IsWpf ? WpfMapping.Default.Find(kind) is { Kind: WpfElementKind.Control } known ? known.Target : "" : kind switch {
      "Run" => "Label", "HyperlinkButton" => "Button",
      "Entry" or "Editor" or "SearchBar" => "TextBox",
      "ToggleSwitch" or "Switch" => "CheckBox",
      "Picker" => "ComboBox", "CollectionView" => "ListBox", "GridView" => "DataGridView",
      "StackLayout" or "HorizontalStackLayout" or "VerticalStackLayout" or "FlexLayout" => "FlowLayoutPanel",
      "AbsoluteLayout" or "ScrollView" or "Frame" or "ContentView" or "Panel" => "Panel",
      "StackPanel" when !this.Arranges => "FlowLayoutPanel",
      // The other names WPF has too.
      _ => WpfMapping.Default.Find(kind) is { Kind: WpfElementKind.Control } shared ? shared.Target : "",
    };
    var fallback = type.Length == 0;
    if (fallback)
      type = "Panel";
    type = Chosen(element, type);
    var text = this.TextOf(element);
    if (text is not null) {
      element.TakeInner();
      type = element.IsBox ? "RichTextBox" : text.Links.Count > 0 ? "LinkLabel" : "Label";
    } else if (this.IsWpf && type == "RichTextBox" && element.Inner is [{ Kind: "FlowDocument" }])
      element.TakeInner();

    var name = this.Declare(element, type);
    var target = "this." + name;
    this.Record(element.Line, name, $"{kind} → {type}{(fallback && this.IsWpf && WpfMapping.Default.WhyNot(kind) is { } why ? ". " + why : "")}", fallback ? MigrationOutcome.Fallback : MigrationOutcome.Mapped);
    _converted.Add(element);
    this.Bind(element, type, target, parent);
    // The text of a caption is no child, and neither is a picture a control has as its own.
    var face = text is null && type is "Button" or "CheckBox" or "RadioButton" or "Label" && kind != "Separator" && HoldsImage(element) ? this.FaceOf(element, element.Inner, false) : null;
    var caption = face is not null ? face.Caption : text is not null ? text.Plain : type switch {
      "TextBox" => element.Caption("Text", "Value"),
      "Label" or "Button" or "CheckBox" or "RadioButton" => element.Caption("Text", "Content", "Header", "Value"),
      "GroupBox" => element.Get("Header"),
      "Expander" => element.Get("Header") ?? element.Part("Header")?.Caption(),
      _ => null,
    };
    var children = this.Children(element, target).ToList();
    if (kind == "Grid")
      this.GroupOverlappingLabels(children);
    var horizontal = kind == "HorizontalStackLayout" || type == "FlowLayoutPanel" && (element.Get("Orientation") ?? (kind is "WrapPanel" or "ToolBarTray" && this.Arranges ? "Horizontal" : null)) == "Horizontal";
    var nested = type is "Panel" or "GroupBox" or "FlowLayoutPanel" or "TableLayoutPanel" or "Expander" or "Viewbox";
    var drawn = type == "ShapeBox" ? this.Shape(element, target, container) : null;
    int width, height;
    if (this.Arranges)
      (width, height) = this.Arrange(element, target, type, nested, parent ?? "", container, caption, availableWidth, availableHeight, index, room);
    else {
      height = Math.Clamp(element.Number("Height", element.Number("HeightRequest", nested ? Math.Max(48, children.Count * 42) : 32)), 1, 32000);
      width = Math.Clamp(element.Number("Width", element.Number("WidthRequest", container == "Horizontal" ? 120 : availableWidth - 12)), 1, 32000);
      if (this.Web && type == "Label" && caption?.Length > 60) {
        this.Emit($"{target}.UseNativeWidget = false;");
        height = Math.Max(height, 22 * Math.Min(100, 1 + caption.Length / Math.Max(1, width / 9)));
      }
      if (container is "Form" or "TableLayoutPanel" or "Fill") {
        height = availableHeight;
        width = availableWidth;
        this.Emit($"{target}.Dock = DockStyle.Fill;");
      }
      var x = element.Number("Canvas.Left");
      var y = element.Number("Canvas.Top", container == "Panel" ? index * 36 : 0);
      this.Emit($"{target}.Location = new Point({x}, {y});");
      this.Emit($"{target}.Size = new Size({this.Length(element, width, "Width", "WidthRequest")}, {this.Length(element, height, "Height", "HeightRequest")});");
    }
    foreach (var statement in drawn ?? [])
      this.Emit(statement);
    if (type is "Label" or "LinkLabel") {
      var horizontalText = (element.Get("HorizontalTextAlignment") ?? element.Get("TextAlignment") ?? element.Get("HorizontalAlignment")) switch {
        "Center" => "Center", "Right" or "End" => "Right", _ => "Left",
      };
      var verticalText = (element.Get("VerticalTextAlignment") ?? element.Get("VerticalAlignment")) switch {
        "Center" => "Middle", "Bottom" or "End" => "Bottom", _ => "Top",
      };
      if (element.Get("HorizontalTextAlignment") == "Justify" || element.Get("TextAlignment") == "Justify")
        this.Record(element.Line, "Justify", "Labels have no justified text; it is aligned to the left.");
      this.Emit($"{target}.TextAlign = Hawkynt.NativeForms.Drawing.ContentAlignment.{verticalText}{horizontalText};");
    }
    var attributes = element.Get("FontAttributes") ?? "";
    var bold = element.Get("FontWeight") == "Bold" || attributes.Contains("Bold", StringComparison.Ordinal);
    var italic = attributes.Contains("Italic", StringComparison.Ordinal);
    var font = element.Number("FontSize");
    if (font is < 0 or > 256)
      this.Record(element.LineOf("FontSize"), "FontSize", $"Review the font size {font}.");
    var size = font is > 0 and <= 256 ? font * 0.75f : 0;
    var style = (bold ? FontStyle.Bold : 0) | (italic ? FontStyle.Italic : 0);
    var family = "Segoe UI";
    if (this.IsWpf && kind is "TextBlock" or "AccessText")
      style = ViewText.Decorated(element, style);
    // The parts of a box have their own; those of a label have one.
    if (element.IsBox)
      style = FontStyle.Regular;
    else if (text?.Uniform is { } uniform)
      (style, size, family) = (uniform.Style, uniform.FontSize > 0 ? uniform.FontSize : size, uniform.FontFamily ?? family);
    if (style != FontStyle.Regular || size > 0 || family != "Segoe UI") {
      var points = FormattableString.Invariant($"{(size > 0 ? size : 11f)}F");
      // The parts of a box have the size themselves, so a constant in its font would change nothing.
      if (!element.IsBox && font is > 0 and <= 256 && size == font * 0.75f)
        points = this.Shared(element, ViewConstants.Points, points, "FontSize");
      this.Emit($"{target}.Font = new Hawkynt.NativeForms.Drawing.Font({Quote(family)}, {points}, {Written(style)});");
    }
    this.Paint(element, target, type, parent ?? "");
    if (!element.IsBox && text?.Uniform is { } coloured) {
      if (!coloured.Color.IsEmpty)
        this.Emit($"{target}.ForeColor = {Name(coloured.Color)};");
      if (!coloured.BackColor.IsEmpty)
        this.Emit($"{target}.BackColor = {Name(coloured.BackColor)};");
    }

    foreach (var side in this.Arranges ? [] : new[] { "Padding", "Margin" })
      if (element.Spacing(side) is { } space) {
        var numbers = new[] { space.Left, space.Top, space.Right, space.Bottom }.Select(v => (int)Math.Round(v)).ToArray();
        this.Emit($"{target}.{side} = {this.Shared(element, "Padding", $"new Padding({(numbers.Distinct().Count() == 1 ? numbers[0].ToString(CultureInfo.InvariantCulture) : string.Join(", ", numbers))})", side)};");
      }

    if (text is not null && element.IsBox)
      this.Box(element, text, target);
    else if (caption is { Length: > 0 } && kind != "PasswordBox") {
      var words = caption;
      if (type == "LinkLabel" && caption.Contains('&'))
        this.Emit($"{target}.UseMnemonic = false;"); // the ranges of the links count what the text has
      else if (type != "TextBox" && text is not null)
        caption = caption.Replace("&", "&&", StringComparison.Ordinal);
      else if (type != "TextBox")
        caption = type == "Expander" ? AccessKey(caption, false).Replace("&&", "&", StringComparison.Ordinal)
          : this.IsWpf && kind != "TextBlock" ? AccessKey(caption) : caption.Replace("&", "&&", StringComparison.Ordinal);
      this.Emit($"{target}.Text = {(face is null ? this.Words(element, words, caption, "Text", "Content", "Header", "Value") : this.WordsOf(face))};");
    }
    if (face is not null)
      this.EmitFace(face, target);
    if (type == "LinkLabel")
      this.Link(text!, target);
    if (text is not null)
      this.Say(text, target);
    if (this.Arranges && type is "Label" or "LinkLabel" && Trims(element))
      this.Emit($"{target}.AutoEllipsis = true;");
    if (kind == "Label" && this.IsWpf && element.Has("Target"))
      _labelled.Add((element, target));
    if (element.Get("IsEnabled") is "False" or "false" || element.Get("Enabled") is "False" or "false")
      this.Emit($"{target}.Enabled = false;");
    if ((element.Get("Visibility") ?? element.Get("IsVisible") ?? element.Get("Visible")) is "Hidden" or "Collapsed" or "False" or "false")
      this.Emit($"{target}.Visible = false;");
    if (type is "CheckBox" or "RadioButton" && (element.Get("IsChecked") ?? (this.Web ? element.Get("Checked") : element.Get("IsToggled") ?? element.Get("IsOn"))) is "True" or "true" or "checked")
      this.Emit($"{target}.Checked = true;");
    if (type == "TextBox") {
      var breaks = kind == "Editor" || element.Get("AcceptsReturn") is "True" or "true";
      var wraps = this.IsWpf && kind == "TextBox" && Wraps(element);
      if (breaks || wraps)
        this.Emit($"{target}.Multiline = true;");
      if (breaks && this.IsWpf) {
        this.Emit($"{target}.AcceptsReturn = true;");
        if (!wraps)
          this.Emit($"{target}.WordWrap = false;");
      }

      if ((element.Get("IsReadOnly") ?? element.Get("ReadOnly")) is "True" or "true")
        this.Emit($"{target}.ReadOnly = true;");
      if (kind == "PasswordBox")
        this.Emit($"{target}.PasswordChar = '*';");
      if ((element.Get("Placeholder") ?? element.Get("PlaceholderText")) is { } hint)
        this.Emit($"{target}.PlaceholderText = {this.Words(element, hint, hint, "Placeholder", "PlaceholderText")};");
    }

    var eventName = type switch {
      "Button" => "Click", "TextBox" => "TextChanged", "ComboBox" or "ListBox" => "SelectedIndexChanged",
      "CheckBox" or "RadioButton" => "CheckedChanged", _ => "",
    };
    if (eventName.Length > 0)
      foreach (var source in new[] { eventName, "On" + eventName, eventName switch { "Click" => "Clicked", "SelectedIndexChanged" => "SelectionChanged", _ => "" } })
        if (source.Length > 0 && element.Get(source) is { } method) {
          this.Events.Add((element.LineOf(source), target, eventName, method));
          break;
        }

    if (this.Arranges && kind == "Image")
      this.Show(element, target, width, height);
    this.Details(element, kind, type, target);
    if (this.IsWpf && type == "RichTextBox" && text is null)
      this.Flow(element, target, width);
    this.Common(element, kind, type, target);

    // What a canvas places from its right or bottom edge needs the size it has before it is laid out itself.
    var joins = parent is null ? null : $"{parent}.Controls.Add({target});";
    if (this.Arranges && kind == "Canvas") {
      // The last one added is on top.
      children = [.. children.OrderBy(static c => c.Number("Panel.ZIndex", c.Number("Canvas.ZIndex")))];
      for (var i = 0; i < children.Count; ++i)
        this.Add(children[i], target, "Canvas", width, height, i, new(true, true));
      if (joins is not null)
        this.Emit(joins);
    } else if (joins is not null)
      this.Emit(joins);
    if (parent is not null && container is "TableLayoutPanel" or "Table") {
      var (col, row) = (Math.Clamp(element.Cell.Column, 0, 255), Math.Clamp(element.Cell.Row, 0, 255));
      this.Emit($"{parent}.SetCellPosition({target}, {col}, {row});");
      foreach (var (axis, span) in new[] { ("Column", element.Cell.ColumnSpan), ("Row", element.Cell.RowSpan) })
        if (span is > 1 and <= 256)
          this.Emit($"{parent}.Set{axis}Span({target}, {span});");
    }
    if (this.Parts(element, type, target, children, width, height))
      return target;
    if (type is "ComboBox" or "ListBox") {
      foreach (var child in children) {
        var value = child.Caption("Content", "Text");
        if (string.IsNullOrEmpty(value)) {
          this.Record(child.Line, child.Kind, "Review the item template.");
          continue;
        }

        this.Emit($"{target}.Items.Add({this.Words(child, value, value, "Content", "Text")});");
        if (!this.Web)
          _converted.Add(child);
      }
      if (element.Number("SelectedIndex", -1) is >= 0 and var selected && selected < children.Count)
        this.Emit($"{target}.SelectedIndex = {selected};");
      return target;
    }
    if (!nested) {
      if (kind == "Separator")
        return target;
      if (children.Count > 0 || type is "DataGridView" || type == "PictureBox" && this.PictureOf(element, "Source") is null)
        this.Record(element.Line, name, "Connect the original data, image or nested content.");
      return target;
    }

    if (this.Arranges) {
      if (kind != "Canvas")
        this.Fill(element, target, type, children, horizontal, width, height, room, container);
      return target;
    }

    var layout = children.Count == 1 && kind != "Canvas" ? "Fill" : "Panel";
    if (type == "FlowLayoutPanel") {
      layout = horizontal ? "Horizontal" : "Vertical";
      this.Emit($"{target}.FlowDirection = FlowDirection.{(horizontal ? "LeftToRight" : "TopDown")};");
      this.Emit($"{target}.WrapContents = {(kind == "WrapPanel" ? "true" : "false")};");
      this.Emit($"{target}.AutoScroll = true;");
    } else if (type == "TableLayoutPanel") {
      layout = type;
      width /= Axis("Column");
      height /= Axis("Row");
    } else if (kind is "ScrollViewer" or "ScrollView")
      this.Emit($"{target}.AutoScroll = true;");

    for (var i = 0; i < children.Count; ++i)
      this.Add(children[i], target, layout, Math.Max(width, 1), Math.Max(height, 1), i);
    return target;

    int Axis(string axis) {
      var specs = element.Tracks(axis);
      var count = Math.Clamp(Math.Max(specs.Count, children.Select(c => axis == "Row" ? c.Cell.Row + c.Cell.RowSpan : c.Cell.Column + c.Cell.ColumnSpan).DefaultIfEmpty(1).Max()), 1, 256);
      this.Emit($"{target}.{axis}Count = {count};");
      for (var i = 0; i < count; ++i) {
        var spec = i < specs.Count ? specs[i].Length : new(1, XamlGridUnit.Star);
        var mode = spec.Unit switch { XamlGridUnit.Auto => "AutoSize", XamlGridUnit.Star => "Percent", _ => "Absolute" };
        this.Emit(FormattableString.Invariant($"{target}.{axis}Styles.Add(new {axis}Style(SizeType.{mode}, {(float)(double.IsFinite(spec.Value) ? Math.Clamp(spec.Value, 0, 32000) : 1)}F));"));
      }
      return count;
    }
  }
}
