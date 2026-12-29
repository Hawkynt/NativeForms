namespace Hawkynt.NativeForms.Design;

internal sealed partial class WpfMapping {
  private static readonly WpfTypeMap[] _defaultTypes = [
    new("Window", "Form") { Kind = WpfElementKind.Root },
    new("Page", "Form") { Kind = WpfElementKind.Root },
    new("NavigationWindow", "Form", "Buttons open the pages; there is no history (#490).") { Kind = WpfElementKind.Root },
    new("UserControl", "UserControl") { Kind = WpfElementKind.Root },

    new("Border", "Panel", "Without its line and background."),
    new("Canvas", "Panel"),
    new("DockPanel", "Panel", "The children are placed one below the other, not docked."),
    new("Grid", "TableLayoutPanel"),
    new("RowDefinition", "RowStyle") { Kind = WpfElementKind.Part },
    new("ColumnDefinition", "ColumnStyle") { Kind = WpfElementKind.Part },
    new("ScrollViewer", "Panel", "Scrolls both ways when needed, whatever the visibility of its bars says."),
    new("StackPanel", "FlowLayoutPanel", "Scrolls when its children do not fit."),
    new("WrapPanel", "FlowLayoutPanel", "Scrolls when its children do not fit."),

    new("Button", "Button"),
    new("Calendar", "MonthCalendar"),
    new("CheckBox", "CheckBox"),
    new("ComboBox", "ComboBox"),
    new("ComboBoxItem", "an item of the list, its text") { Kind = WpfElementKind.Part },
    new("DataGrid", "DataGridView", "Without columns and rows."),
    new("DatePicker", "DateTimePicker"),
    new("GroupBox", "GroupBox"),
    new("Image", "PictureBox", "Without the picture (#492)."),
    new("Label", "Label"),
    new("ListBox", "ListBox"),
    new("ListBoxItem", "an item of the list, its text") { Kind = WpfElementKind.Part },
    new("ListView", "ListBox", "Without the columns of a GridView."),
    new("ListViewItem", "an item of the list, its text") { Kind = WpfElementKind.Part },
    new("PasswordBox", "TextBox"),
    new("ProgressBar", "ProgressBar"),
    new("RadioButton", "RadioButton"),
    new("Slider", "TrackBar"),
    new("TextBlock", "Label"),
    new("TextBox", "TextBox"),
    new("ToggleButton", "CheckBox", "Looks like a check box."),

    new("Bold", "the text of the caption") { Kind = WpfElementKind.Text },
    new("Hyperlink", "the text of the caption") { Kind = WpfElementKind.Text },
    new("Italic", "the text of the caption") { Kind = WpfElementKind.Text },
    new("LineBreak", "a line break in the caption") { Kind = WpfElementKind.Text },
    new("Run", "the text of the caption") { Kind = WpfElementKind.Text },
    new("Span", "the text of the caption") { Kind = WpfElementKind.Text },
    new("Underline", "the text of the caption") { Kind = WpfElementKind.Text },
  ];

  private static readonly string[] _items = ["ComboBoxItem", "ListBoxItem", "ListViewItem"];
  private static readonly string[] _lists = ["ComboBox", "ListBox", "ListView"];
  private static readonly string[] _toggles = ["CheckBox", "RadioButton", "ToggleButton"];
  private static readonly string[] _texts = ["Label", "TextBlock"];

  private const string OnlyBold = "Bold and heavier are bold, normal is regular; the report has any other weight.";
  private const string OfText = "Aligns the text in the label.";

  private static readonly WpfMemberMap[] _defaultMembers = [
    new("UIElement", "IsEnabled", "Enabled"),
    new("UIElement", "Visibility", "Visible", Note: "Hidden and Collapsed alike."),
    new("FrameworkElement", "Name", "Name"),
    new("FrameworkElement", "Width", "Width") { IsOnRoots = true },
    new("FrameworkElement", "Height", "Height") { IsOnRoots = true },
    new("FrameworkElement", "Margin", "Margin"),
    new("FrameworkElement", "HorizontalAlignment", "TextAlign", _texts, OfText),
    new("FrameworkElement", "VerticalAlignment", "TextAlign", _texts, OfText),
    new("Control", "FontSize", "Font", Note: "In points instead of 1/96 inch."),
    new("Control", "FontWeight", "Font", Note: OnlyBold) { IsPartial = true },
    new("Control", "Padding", "Padding"),

    new("ContentControl", "Content", "Text, or the controls in it", ["Window", "NavigationWindow", "UserControl", "ScrollViewer", "Button", "GroupBox", "Label", .. _toggles, .. _items]) { IsOnRoots = true },
    new("HeaderedContentControl", "Header", "Text", ["GroupBox"]),
    new("Window", "Title", "Text") { IsOnRoots = true },
    new("Page", "Title", "Text") { IsOnRoots = true },
    new("Page", "Content", "the controls in it") { IsOnRoots = true },
    new("Decorator", "Child", "the controls in it", ["Border"]) { IsContent = true },
    new("Panel", "Children", "Controls") { IsContent = true },
    new("ItemsControl", "Items", "Items", _lists) { IsContent = true },
    new("TextBlock", "Inlines", "Text", Note: "Without its formatting.") { IsContent = true },
    new("Span", "Inlines", "Text", Note: "Without its formatting.") { IsContent = true },
    new("Run", "Text", "Text") { IsContent = true },

    new("Border", "Padding", "Padding"),
    new("Canvas", "Left", "Location"),
    new("Canvas", "Top", "Location"),
    new("Grid", "Row", "the cell"),
    new("Grid", "Column", "the cell"),
    new("Grid", "RowSpan", "SetRowSpan"),
    new("Grid", "ColumnSpan", "SetColumnSpan"),
    new("Grid", "RowDefinitions", "RowStyles") { IsContent = true },
    new("Grid", "ColumnDefinitions", "ColumnStyles") { IsContent = true },
    new("RowDefinition", "Height", "RowStyles"),
    new("ColumnDefinition", "Width", "ColumnStyles"),
    new("StackPanel", "Orientation", "FlowDirection"),
    new("WrapPanel", "Orientation", "FlowDirection", Note: "Without it the children run from top to bottom, in WPF from the left (#481)."),

    new("ButtonBase", "Click", "Click", ["Button"]),
    new("ToggleButton", "IsChecked", "Checked"),
    new("Selector", "SelectedIndex", "SelectedIndex", _lists),
    new("Selector", "SelectionChanged", "SelectedIndexChanged", _lists),
    new("TextBox", "Text", "Text"),
    new("TextBoxBase", "AcceptsReturn", "Multiline", ["TextBox"]),
    new("TextBoxBase", "IsReadOnly", "ReadOnly", ["TextBox"]),
    new("TextBoxBase", "TextChanged", "TextChanged", ["TextBox"]),
    new("TextBlock", "Text", "Text"),
    new("TextBlock", "TextAlignment", "TextAlign", ["TextBlock"], Note: "Justify becomes left, which the report says."),
    new("TextBlock", "FontSize", "Font", ["TextBlock"], Note: "In points instead of 1/96 inch."),
    new("TextBlock", "FontWeight", "Font", ["TextBlock"], Note: OnlyBold) { IsPartial = true },
    new("TextBlock", "Padding", "Padding"),
  ];

  private const string ThreeD = "A 3-D scene; the toolkit draws in two dimensions.";
  private const string Xps = "A page of an XPS document, written by a program for a viewer or printer, not a user interface.";
  private const string Obsolete = "Obsolete: WPF has ignored it since .NET 4.";
  private const string Pixels = "The toolkit places and draws on whole pixels.";
  private const string Hint = "A hint on how WPF renders or measures, without another look.";
  private const string Code = "Made and drawn by code, not in XAML.";

  private static readonly WpfOutOfScope[] _defaultOutOfScope = [
    .. ((string[])["Visual3D", "Model3D", "Camera", "Material", "Geometry3D", "GeneralTransform3D", "Rotation3D", "Viewport3D", "Viewport3DVisual",
      "Point3DAnimationBase", "QuaternionAnimationBase", "Rotation3DAnimationBase", "Vector3DAnimationBase",
      "Point3DKeyFrame", "QuaternionKeyFrame", "Rotation3DKeyFrame", "Vector3DKeyFrame"]).Select(static n => new WpfOutOfScope(n, ThreeD, true)),
    .. ((string[])["FixedDocument", "FixedDocumentSequence", "FixedPage", "PageContent", "DocumentReference", "Glyphs", "GlyphRun", "GlyphRunDrawing", "GlyphTypeface"]).Select(static n => new WpfOutOfScope(n, Xps)),
    new("BitmapEffect", Obsolete, true),
    new("BitmapEffectInput", Obsolete),
    new("UIElement.BitmapEffect", Obsolete),
    new("UIElement.BitmapEffectInput", Obsolete),
    new("ContainerVisual", Code),
    new("DrawingVisual", Code),
    new("HostVisual", Code),
    new("PresentationTraceSources", "A debugging aid."),
    new("UIElement.SnapsToDevicePixels", Pixels),
    new("FrameworkElement.UseLayoutRounding", Pixels),
    new("GuidelineSet", Pixels),
    new("CacheMode", Hint, true),
    new("UIElement.CacheMode", Hint),
    new("TextOptions", Hint),
    .. ((string[])["RenderOptions.CacheInvalidationThresholdMaximum", "RenderOptions.CacheInvalidationThresholdMinimum", "RenderOptions.CachingHint", "RenderOptions.ClearTypeHint", "RenderOptions.EdgeMode",
      "VirtualizingPanel.CacheLength", "VirtualizingPanel.CacheLengthUnit", "VirtualizingPanel.IsContainerVirtualizable", "VirtualizingPanel.IsVirtualizing", "VirtualizingPanel.IsVirtualizingWhenGrouping", "VirtualizingPanel.VirtualizationMode",
      "DataGrid.EnableColumnVirtualization", "DataGrid.EnableRowVirtualization"]).Select(static n => new WpfOutOfScope(n, Hint)),
  ];

  // A type goes to the first area that has it or its nearest base type; the last one has the rest.
  private static readonly WpfArea[] _defaultAreas = [
    new(481, "Layout", ["Panel", "Viewbox", "GridSplitter", "DefinitionBase", "ScrollViewer", "Border", "Decorator"],
      ["Dock", "LastChildFill", "HorizontalAlignment", "VerticalAlignment", "HorizontalContentAlignment", "VerticalContentAlignment", "MinWidth", "MaxWidth", "MinHeight", "MaxHeight",
        "Margin", "Padding", "BorderThickness", "ClipToBounds", "FlowDirection", "LayoutTransform", "HorizontalScrollBarVisibility", "VerticalScrollBarVisibility"]),
    new(483, "Styles and resources", ["Style", "StyleSelector", "ResourceDictionary", "SetterBase", "ResourceKey", "StaticResource", "DynamicResource", "ThemeDictionary",
        "x:Array", "x:Null", "x:Reference", "x:Static", "x:Type"],
      ["Style", "Resources", "FocusVisualStyle", "OverridesDefaultStyle", "ItemContainerStyle", "ItemContainerStyleSelector", "CellStyle", "RowStyle", "RowStyleSelector", "ColumnHeaderStyle", "RowHeaderStyle",
        "DragIndicatorStyle", "DropLocationIndicatorStyle", "ElementStyle", "EditingElementStyle", "HeaderStyle", "ContainerStyle", "ContainerStyleSelector", "ColumnHeaderContainerStyle", "HeaderContainerStyle",
        "CalendarStyle", "CalendarItemStyle", "CalendarButtonStyle", "CalendarDayButtonStyle", "PreviewStyle"]),
    new(484, "Data bindings", ["BindingBase", "BindingGroup", "RelativeSource", "ValidationRule", "Validation", "DataSourceProvider", "CollectionViewSource", "CollectionContainer", "PropertyGroupDescription", "XmlNamespaceMapping",
        "BooleanToVisibilityConverter", "AlternationConverter"],
      ["DataContext", "DataContextChanged", "ItemsSource", "BindingGroup", "ItemBindingGroup", "DisplayMemberPath", "SelectedValuePath", "SelectedValue", "SelectedItem", "ItemStringFormat", "ContentStringFormat", "HeaderStringFormat",
        "IsSynchronizedWithCurrentItem", "SourceUpdated", "TargetUpdated"]),
    new(485, "Commands", ["CommandBinding", "InputBinding", "RoutedCommand", "CommandManager"],
      ["Command", "CommandParameter", "CommandTarget", "CommandBindings", "InputBindings", "InputGestureText"]),
    new(486, "Templates", ["FrameworkTemplate", "TemplateKey", "TemplateBinding", "DataTemplateSelector", "GroupStyle", "GroupItem", "ContentPresenter", "ItemsPresenter",
        // What only the templates of the controls are made of.
        "AdornerDecorator", "AdornedElementPlaceholder", "BorderGapMaskConverter", "BulletDecorator", "CalendarButton", "CalendarDayButton", "CalendarItem", "DataGridCell", "DataGridCellsPanel", "DataGridCellsPresenter",
        "DataGridColumnHeader", "DataGridColumnHeadersPresenter", "DataGridRow", "DataGridRowHeader", "DataGridRowsPresenter", "DatePickerTextBox", "GridViewColumnHeader", "GridViewRowPresenterBase", "MenuScrollingVisibilityConverter", "ResizeGrip",
        "SelectiveScrollingGrid", "TabPanel", "Thumb", "TickBar", "ToolBarOverflowPanel", "ToolBarPanel", "Track"],
      ["Template", "ContentTemplate", "ContentTemplateSelector", "ItemTemplate", "ItemTemplateSelector", "ItemsPanel", "HeaderTemplate", "HeaderTemplateSelector", "GroupStyle", "GroupStyleSelector",
        "RowDetailsTemplate", "RowDetailsTemplateSelector", "RowHeaderTemplate", "RowHeaderTemplateSelector", "RowValidationErrorTemplate", "CellTemplate", "CellTemplateSelector", "CellEditingTemplate", "CellEditingTemplateSelector",
        "ColumnHeaderTemplate", "ColumnHeaderTemplateSelector", "ErrorTemplate", "ItemContainerTemplateSelector", "UsesItemContainerTemplate"]),
    new(487, "Triggers, visual states and animations", ["TriggerBase", "TriggerAction", "Condition", "Timeline", "EasingFunctionBase", "KeySpline", "VisualState", "VisualStateGroup", "VisualStateManager", "VisualTransition",
        "BooleanKeyFrame", "ByteKeyFrame", "CharKeyFrame", "ColorKeyFrame", "DecimalKeyFrame", "DoubleKeyFrame", "Int16KeyFrame", "Int32KeyFrame", "Int64KeyFrame", "MatrixKeyFrame", "ObjectKeyFrame", "PointKeyFrame", "RectKeyFrame",
        "SingleKeyFrame", "SizeKeyFrame", "StringKeyFrame", "ThicknessKeyFrame", "VectorKeyFrame"],
      ["Triggers", "VisualStateGroups", "CustomVisualStateManager"]),
    new(488, "Shapes, brushes, transforms and effects", ["Shape", "Brush", "GradientStop", "GeneralTransform", "Effect", "PixelShader", "Geometry", "PathFigure", "PathSegment", "Pen", "DashStyle", "Drawing", "DrawingImage"],
      ["Background", "Foreground", "BorderBrush", "CornerRadius", "Effect", "Opacity", "OpacityMask", "RenderTransform", "RenderTransformOrigin", "Clip", "CaretBrush", "SelectionBrush", "SelectionTextBrush", "SelectionOpacity",
        "RowBackground", "AlternatingRowBackground", "HorizontalGridLinesBrush", "VerticalGridLinesBrush"]),
    new(489, "Text", ["TextElement", "TableColumn", "FlowDocument", "FlowDocumentReader", "FlowDocumentScrollViewer", "DocumentViewerBase", "DocumentPageView", "RichTextBox", "AccessText", "TextDecoration", "TextEffect", "Typography", "NumberSubstitution",
        "SpellCheck", "ZoomPercentageConverter"],
      ["Inlines", "TextDecorations", "TextEffects", "TextTrimming", "TextWrapping", "LineHeight", "LineStackingStrategy", "BaselineOffset", "IsHyphenationEnabled"]),
    new(490, "Windows, pages and navigation", ["Window", "Page", "Frame", "Application", "JournalEntry", "JournalEntryListConverter", "JournalEntryUnifiedViewConverter", "TaskbarItemInfo", "ThumbButtonInfo", "JumpList", "WindowChrome", "NameScope"], []),
    new(492, "Images, fonts and localization", ["Image", "ImageSource", "Localization", "InputLanguageManager"],
      ["FontFamily", "FontStretch", "FontStyle", "FontWeight", "Language", "Uid", "BitmapScalingMode", "Icon"]),
    new(482, "The control set", ["Control"], []),
  ];
}
