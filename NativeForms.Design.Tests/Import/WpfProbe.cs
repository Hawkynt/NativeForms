using System.Security;
using System.Text;
using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Asks the import itself which members it converts: one element per member, and the report's entries by line.</summary>
internal static class WpfProbe {
  private const string Space = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

  /// <summary>A file the view can show.</summary>
  private const string _picture = "picture.png";

  /// <summary>A member as it is written on an element.</summary>
  internal sealed record Use(string Owner, string Name, WpfMemberForm Form, string Value) {
    internal string Attribute => this.Form == WpfMemberForm.Attached ? $"{this.Owner}.{this.Name}" : this.Name;
  }

  /// <summary>Every member a type has, its base types' too, and every attached one, each with the values that say most.</summary>
  internal static IEnumerable<Use> Uses(WpfReference reference, WpfReference.Type type) {
    foreach (var owner in reference.All)
      foreach (var (name, form) in owner.Members)
        if (type.Is(owner.Name) || form == WpfMemberForm.Attached)
          foreach (var value in Values(owner.Symbol, name, form))
            yield return new(owner.Name, name, form, value);
  }

  private static IEnumerable<string> Values(INamedTypeSymbol owner, string name, WpfMemberForm form) {
    if (form == WpfMemberForm.Event)
      return ["Handle"];
    // Nobody writes a text for these.
    if (name is "DataContext" or "SelectedItem" or "SelectedValue")
      return ["{Binding Go}"];

    var type = form == WpfMemberForm.Property ? owner.GetMembers(name).OfType<IPropertySymbol>().First().Type : owner.GetMembers("Set" + name).OfType<IMethodSymbol>().FirstOrDefault()?.Parameters[1].Type ?? owner;
    if (type is INamedTypeSymbol { Name: "Nullable", TypeArguments: [var inner] })
      type = inner;
    return type.TypeKind == TypeKind.Enum ? type.GetMembers().OfType<IFieldSymbol>().Where(static f => f.HasConstantValue).Select(static f => f.Name) : type.Name switch {
      "Boolean" => ["True", "False"],
      "Double" or "Int32" or "Thickness" or "CornerRadius" => ["12"],
      "String" or "Object" => ["Go"],
      "FontWeight" => ["Bold", "Light"],
      "Brush" => ["Red"],
      "TextDecorationCollection" => ["Underline", "OverLine"],
      "DateTime" => ["2020-02-03"],
      "Uri" => ["https://example.com/"],
      "ImageSource" => [_picture],
      "Style" => ["{StaticResource {x:Type Button}}"],
      "ICommand" => ["Copy", "{Binding Go}"],
      "InputGesture" => ["Ctrl+G"],
      "DoubleCollection" => ["2 1"],
      "PointCollection" => ["0,0 9,9"],
      "Geometry" => ["M0,0 L9,9"],
      "Point" or "Size" => ["3,4"],
      "Rect" => ["1,2,3,4"],
      "Color" => ["Red"],
      "UIElement" or "IInputElement" => ["{Binding ElementName=Go}", "{Binding Go}"],
      "GridLength" or "DataGridLength" => ["2*"],
      _ => ["{Binding Go}"],
    };
  }

  /// <summary>The uses the import does not convert, each of which its report has.</summary>
  internal static HashSet<Use> Unread(WpfTypeMap map, IReadOnlyList<Use> uses) {
    var (type, isRoot) = (map.Name, map.Kind == WpfElementKind.Root);
    var folder = Directory.CreateTempSubdirectory("wpf-probe");
    try {
      if (!isRoot)
        return [.. Lines(type, uses, folder.FullName).Select(l => uses[l - 3])];

      return [.. uses.Where(u => Root(type, u, folder.FullName))];
    } finally {
      folder.Delete(true);
    }
  }

  private static string Written(Use use) => $"{use.Attribute}=\"{SecurityElement.Escape(use.Value)}\"";

  private static bool Root(string type, Use use, string folder) => Report($"<{type} {Space} {Written(use)}/>", folder).Any(i => Left(i, use));

  private static IEnumerable<int> Lines(string type, IReadOnlyList<Use> uses, string folder) {
    var (before, after) = type switch {
      "ListBoxItem" => ("<ListBox>", "</ListBox>"), "ListViewItem" => ("<ListView>", "</ListView>"), "ComboBoxItem" => ("<ComboBox>", "</ComboBox>"),
      "RowDefinition" => ("<Grid><Grid.RowDefinitions>", "</Grid.RowDefinitions></Grid>"), "ColumnDefinition" => ("<Grid><Grid.ColumnDefinitions>", "</Grid.ColumnDefinitions></Grid>"),
      "BitmapImage" => ("<Image><Image.Source>", "</Image.Source></Image>"),
      "MenuItem" => ("<Menu>", "</Menu>"), "TabItem" => ("<TabControl>", "</TabControl>"), "TreeViewItem" => ("<TreeView>", "</TreeView>"), "StatusBarItem" => ("<StatusBar>", "</StatusBar>"),
      "KeyBinding" or "MouseBinding" => ("<Button><Button.InputBindings>", "</Button.InputBindings></Button>"), "CommandBinding" => ("<Button><Button.CommandBindings>", "</Button.CommandBindings></Button>"),
      "ContextMenu" => ("<Button><Button.ContextMenu>", "</Button.ContextMenu></Button>"),
      "GridView" => ("<ListView><ListView.View>", "</ListView.View></ListView>"), "GridViewColumn" => ("<ListView><ListView.View><GridView>", "</GridView></ListView.View></ListView>"),
      _ when type.StartsWith("DataGrid", StringComparison.Ordinal) && type.EndsWith("Column", StringComparison.Ordinal) => ("<DataGrid><DataGrid.Columns>", "</DataGrid.Columns></DataGrid>"),
      "LinearGradientBrush" or "RadialGradientBrush" => ("<Rectangle><Rectangle.Fill>", "</Rectangle.Fill></Rectangle>"),
      "GradientStop" => ("<Rectangle><Rectangle.Fill><LinearGradientBrush>", "</LinearGradientBrush></Rectangle.Fill></Rectangle>"),
      "PathFigure" => ("<Path><Path.Data><PathGeometry>", "</PathGeometry></Path.Data></Path>"),
      _ when type.EndsWith("Segment", StringComparison.Ordinal) => ("<Path><Path.Data><PathGeometry><PathFigure>", "</PathFigure></PathGeometry></Path.Data></Path>"),
      _ when type.EndsWith("Geometry", StringComparison.Ordinal) || type == "GeometryGroup" => ("<Path><Path.Data>", "</Path.Data></Path>"),
      "Run" or "Bold" or "Italic" or "Underline" or "Span" or "Hyperlink" or "LineBreak" => ("<TextBlock>", "</TextBlock>"),
      _ => ("", ""),
    };
    var text = new StringBuilder($"<Window {Space}>\n<Canvas>\n");
    // An item without a text is only reported as a whole.
    var content = type is "ListBoxItem" or "ListViewItem" or "ComboBoxItem" or "StatusBarItem" ? "Content=\"x\" "
      // And there is nothing to round without a rectangle.
      : type == "RectangleGeometry" ? "Rect=\"1,2,3,4\" " : "";
    foreach (var use in uses)
      text.Append($"{before}<{type} {(use.Name is "Content" or "Rect" ? "" : content)}{Written(use)}/>{after}\n");
    text.Append("</Canvas>\n</Window>");
    foreach (var item in Report(text.ToString(), folder))
      if (item.Line >= 3 && item.Line - 3 < uses.Count && Left(item, uses[item.Line - 3]))
        yield return item.Line;
  }

  private static bool Left(MigrationItem item, Use use) => item.Outcome != MigrationOutcome.Mapped && item.Item.EndsWith(use.Name, StringComparison.Ordinal)
    && (item.Detail.StartsWith("Review ", StringComparison.Ordinal) || item.Detail.StartsWith("Recreate ", StringComparison.Ordinal) || item.Detail.StartsWith("Left out", StringComparison.Ordinal));

  internal static IReadOnlyList<MigrationItem> Report(string markup, string folder) => Report(markup, folder, XamlDialect.Wpf);

  internal static IReadOnlyList<MigrationItem> Report(string markup, string folder, XamlDialect dialect) {
    var file = Path.Combine(folder, "View.xaml");
    File.WriteAllText(file, markup);
    var picture = Path.Combine(folder, _picture);
    if (!File.Exists(picture))
      File.WriteAllBytes(picture, PngWriter.EncodeRgba(1, 1, [-1]));
    var report = new MigrationReport();
    new MarkupView("View.xaml", report, dialect) { Images = new("Store", "AppImages", new Dictionary<string, (string, string)> { [_picture] = (_picture, picture) }) }.Read(file, "Store", new(StringComparer.Ordinal));
    return report.Items;
  }
}
