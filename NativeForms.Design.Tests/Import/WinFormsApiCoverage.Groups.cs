namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsApiCoverage {
  /// <summary>A group of missing members and the issue that closes it.</summary>
  /// <param name="Name">What the group is about.</param>
  /// <param name="Issue">The GitHub issue that builds or translates it.</param>
  /// <param name="Types">
  /// The types it takes: a full name takes that type and every type whose name starts with it (nested types and
  /// <c>TreeNode</c>'s <c>TreeNodeCollection</c> alike); <c>*Name</c> takes every type whose last name segment ends with it.
  /// </param>
  internal sealed record Group(string Name, int Issue, string[] Types) {
    public bool Takes(string type) => this.Types.Any(pattern => pattern.StartsWith('*')
      ? type[(type.LastIndexOf('.') + 1)..].EndsWith(pattern[1..], StringComparison.Ordinal)
      : type.StartsWith(pattern, StringComparison.Ordinal));
  }

  private const string Drawing = "System.Drawing.";

  /// <summary>
  /// The missing groups in the order they are matched: the first group that takes a row's type takes the row, and the
  /// last takes every row no other does.
  /// </summary>
  internal static readonly Group[] Groups = [
    new("DataGridView", 715, [Forms + "DataGridView", Forms + "IDataGridViewEditingControl"]),
    new("Data binding", 716, [Forms + "Binding", Forms + "ControlBindingsCollection", Forms + "CurrencyManager", Forms + "PropertyManager",
      Forms + "ConvertEventArgs", Forms + "ICurrencyManagerProvider", Forms + "IBindableComponent", Forms + "DataSourceUpdateMode",
      Forms + "ListBindingConverter", Forms + "ListBindingHelper"]),
    new("WebBrowser and the HTML document", 544, [Forms + "WebBrowser", Forms + "Html"]),
    new("Accessibility objects", 269, ["*AccessibleObject", Forms + "Accessible", Forms + "AccessibleEvents"]),
    new("ToolStripContainer and its panels", 349, [Forms + "ToolStripContainer", Forms + "ToolStripContentPanel", Forms + "ToolStripPanel"]),
    new("ToolStrip, menus and their renderers", 761, [Forms + "ToolStrip", Forms + "MenuStrip", Forms + "StatusStrip", Forms + "ContextMenuStrip",
      Forms + "ProfessionalColor", Forms + "ArrowDirection"]),
    new("Removed .NET Framework controls (Menu, DataGrid, StatusBar, ToolBar)", 762, [Forms + "Menu", Forms + "MainMenu", Forms + "ContextMenu",
      Forms + "Shortcut", Forms + "DataGrid", Forms + "GridColumnStylesCollection", Forms + "GridTableStylesCollection", Forms + "GridTablesFactory",
      Forms + "IDataGridEditingService", Forms + "StatusBar", Forms + "ToolBar"]),
    new("Visual styles and control renderers", 763, [Forms + "VisualStyles.", "*Renderer"]),
    new("Drag and drop and the clipboard", 764, [Forms + "Drag", Forms + "DropImageType", Forms + "DataObject", Forms + "DataFormats",
      Forms + "IDataObject", Forms + "Clipboard", Forms + "GiveFeedbackEventArgs", Forms + "QueryContinueDragEventArgs", Forms + "TextDataFormat",
      Forms + "IDropTarget", Forms + "ItemDragEventArgs"]),
    new("Lists, trees and image lists", 765, [Forms + "TreeNode", Forms + "TreeView", Forms + "ListView", Forms + "ListBox", Forms + "CheckedListBox",
      Forms + "ComboBox", Forms + "ListControl", Forms + "ImageList", Forms + "ColumnHeader", Forms + "ItemCheck", Forms + "DrawItem", Forms + "MeasureItem",
      Forms + "DrawListView", Forms + "DrawTreeNode", Forms + "NodeLabelEdit", Forms + "LabelEdit", Forms + "ColumnClick", Forms + "ColumnReordered",
      Forms + "ColumnWidthChang", Forms + "RetrieveVirtualItem", Forms + "CacheVirtualItems", Forms + "SearchForVirtualItem", Forms + "View",
      Forms + "DomainUpDown", Forms + "ListViewAlignment", Forms + "SelectionMode", Forms + "SortOrder", Forms + "TreeViewAction"]),
    new("Text editing (TextBoxBase, RichTextBox, MaskedTextBox, IME)", 766, [Forms + "TextBox", Forms + "RichTextBox", Forms + "MaskedTextBox",
      Forms + "MaskInputRejected", Forms + "TypeValidation", Forms + "LinkClickedEventArgs", Forms + "ContentsResizedEventArgs", Forms + "Ime",
      Forms + "AutoComplete", Forms + "CharacterCasing", Forms + "InsertKeyMode", Forms + "RightToLeft"]),
    new("Printing", 767, [Drawing + "Printing.", Forms + "PrintPreview", Forms + "PrintDialog", Forms + "PageSetupDialog", Forms + "PrintControllerWithStatusDialog"]),
    new("GDI+ drawing, imaging and fonts", 768, [Drawing]),
    new("Application, input and system services", 769, [Forms + "Application", Forms + "SystemInformation", Forms + "Screen", Forms + "SendKeys",
      Forms + "InputLanguage", Forms + "Cursor", Forms + "Help", Forms + "IMessageFilter", Forms + "Message", Forms + "HighDpiMode", Forms + "Keys",
      Forms + "KeyEventArgs", Forms + "KeyPressEventArgs", Forms + "PreviewKeyDownEventArgs", Forms + "MouseEventArgs", Forms + "MouseButtons",
      Forms + "Timer", Forms + "NotifyIcon", Forms + "ToolTip", Forms + "ErrorProvider", Forms + "PowerStatus", Forms + "SystemParameter",
      Forms + "OSFeature", Forms + "FeatureSupport", Forms + "WindowsFormsSynchronizationContext", Forms + "SecurityIDType", Forms + "MessageBox",
      Forms + "CommonDialog", Forms + "FileDialog", Forms + "OpenFileDialog", Forms + "SaveFileDialog", Forms + "FolderBrowserDialog",
      Forms + "ColorDialog", Forms + "FontDialog", Forms + "TaskDialog", Forms + "ThreadExceptionDialog", Forms + "IWin32Window", Forms + "Theming",
      Forms + "SystemColorMode", Forms + "UnhandledExceptionMode", Forms + "HelpNavigator", Forms + "HelpEventArgs"]),
    new("Control, form and layout members", 770, [Forms + "Control", Forms + "ContainerControl", Forms + "ScrollableControl", Forms + "Form",
      Forms + "UserControl", Forms + "Panel", Forms + "TableLayout", Forms + "FlowLayout", Forms + "SplitContainer", Forms + "Splitter",
      Forms + "TabControl", Forms + "TabPage", Forms + "TabDraw", Forms + "GroupBox", Forms + "Padding", Forms + "BoundsSpecified", Forms + "Layout",
      Forms + "ScrollProperties", Forms + "HScrollProperties", Forms + "VScrollProperties", Forms + "ScrollableControl", Forms + "PaintEventArgs",
      Forms + "InvalidateEventArgs", Forms + "ControlPaint", Forms + "TextRenderer", Forms + "TextFormatFlags", Forms + "ScrollEvent", Forms + "ScrollBar",
      Forms + "HScrollBar", Forms + "VScrollBar", Forms + "AutoScale", Forms + "AutoSize", Forms + "DockStyle", Forms + "AnchorStyles", Forms + "BorderStyle",
      Forms + "ImageLayout", Forms + "MdiClient", Forms + "MdiLayout", Forms + "FormClos", Forms + "FormBorderStyle", Forms + "FormStartPosition",
      Forms + "FormWindowState", Forms + "SizeGripStyle", Forms + "DpiChangedEventArgs", Forms + "UICues", Forms + "QueryAccessibilityHelp",
      Forms + "ControlEventArgs", Forms + "Orientation"]),
    new("Remaining controls and types", 771, [""]),
  ];

  /// <summary>The group that takes a missing row, by its type.</summary>
  internal static Group GroupOf(string type) => Groups.First(g => g.Takes(type));

  /// <summary>
  /// Members of a type in one group that another issue closes, because they take or persist that issue's types:
  /// the renderer's and the manager's <c>ToolStripPanel</c> / <c>ToolStripContentPanel</c> members wait for #349, which
  /// builds the panels. Keyed by type and member name (every overload).
  /// </summary>
  private static readonly (string Type, string Member, int Issue)[] MemberGroups = [
    (Forms + "ToolStripRenderer", "DrawToolStripPanelBackground", 349),
    (Forms + "ToolStripRenderer", "DrawToolStripContentPanelBackground", 349),
    (Forms + "ToolStripRenderer", "OnRenderToolStripPanelBackground", 349),
    (Forms + "ToolStripRenderer", "OnRenderToolStripContentPanelBackground", 349),
    (Forms + "ToolStripRenderer", "RenderToolStripPanelBackground", 349),
    (Forms + "ToolStripRenderer", "RenderToolStripContentPanelBackground", 349),
    (Forms + "ToolStripRenderer", "InitializePanel", 349),
    (Forms + "ToolStripRenderer", "InitializeContentPanel", 349),
    (Forms + "ToolStripManager", "LoadSettings", 349),
    (Forms + "ToolStripManager", "SaveSettings", 349),
    (Forms + "ToolStrip", "LayoutSettings", 770),
    (Forms + "ToolStrip", "CreateLayoutSettings", 770),
    (Forms + "ToolStripItemTextRenderEventArgs", "TextFormat", 770),
    (Forms + "ToolStripTextBox", "GetCharFromPosition", 766),
    (Forms + "ToolStripTextBox", "GetCharIndexFromPosition", 766),
    (Forms + "ToolStripTextBox", "GetFirstCharIndexFromLine", 766),
    (Forms + "ToolStripTextBox", "GetFirstCharIndexOfCurrentLine", 766),
    (Forms + "ToolStripTextBox", "GetLineFromCharIndex", 766),
    (Forms + "ToolStripTextBox", "GetPositionFromCharIndex", 766),
    // The setter forwards to TextBox's, which text editing adds.
    (Forms + "ToolStripTextBox", "AutoCompleteCustomSource", 766),
    // The drag-image overload (Bitmap, cursor offset, layered) waits with Control's own.
    (Forms + "ToolStripItem", "DoDragDrop", 770),
  ];

  /// <summary>The group that takes a missing row: its member's own group where <see cref="MemberGroups"/> names one, else its type's.</summary>
  internal static Group GroupOf(Row row) {
    var paren = row.Id.IndexOf('(', StringComparison.Ordinal);
    var member = paren < 0 ? row.Id : row.Id[..paren].TrimEnd();
    foreach (var (type, name, issue) in MemberGroups)
      if (type == row.Type && name == member)
        return Groups.First(g => g.Issue == issue);

    return GroupOf(row.Type);
  }
}
