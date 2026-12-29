using Microsoft.CodeAnalysis;

namespace Hawkynt.NativeForms.Design.Tests;

internal static partial class WinFormsApiCoverage {
  private const string Forms = "System.Windows.Forms.";

  /// <summary>
  /// What the code-behind rewriter writes instead of the call, where no mapping row says so (#471, #578):
  /// <c>WinFormsRewriter.Runtime</c>, <c>.Statements</c>, <c>.Custom</c> and <c>.Drawing</c>. A member with an id
  /// applies to that overload only. The converter tests (<c>WinFormsRuntimeApiTests</c>, <c>WinFormsCodeTests</c>,
  /// <c>WinFormsDrawingConversionTests</c>) hold the rewrites themselves; this table only names them.
  /// </summary>
  private static readonly (string Type, string Member, string? Id, string How)[] Rewrites = [
    (Forms + "Application", "EnableVisualStyles", null, "dropped: the backend supplies the theme"),
    (Forms + "Application", "SetHighDpiMode", null, "dropped: the backend supplies high DPI"),
    (Forms + "Application", "SetCompatibleTextRenderingDefault", null, "dropped: the backend renders text"),
    (Forms + "Application", "Run", null, "the Win32, GTK and Cocoa backends are registered before the form runs"),
    (Forms + "HighDpiMode", "*", null, "goes with the `Application.SetHighDpiMode` call it is an argument of"),
    (Forms + "Control", "SetStyle", null, "dropped: the canvas paints through OnPaint, double-buffered, and repaints when resized"),
    (Forms + "Control", "UpdateStyles", null, "dropped: the canvas has no styles to apply"),
    (Forms + "Control", "DoubleBuffered", null, "dropped: the canvas is always double-buffered"),
    (Forms + "Control", "ResizeRedraw", null, "dropped: the canvas repaints when resized"),
    (Forms + "PropertyGrid", "OnSelectedGridItemChanged", null, "an override becomes one of `OnSelectedRowChanged`, its `base` call too, taking `SelectedRowChangedEventArgs` whose selections are rows"),
    (Forms + "Control", "OnContextMenuChanged", null, "an override becomes one of `OnContextMenuStripChanged`, its `base` call too: the .NET Framework ContextMenu is a ContextMenuStrip (#468)"),
    (Forms + "Control", "GetStyle", null, "`true` for the styles the canvas always has; any other is reported"),
    (Forms + "Control", "Invoke", "Invoke(Delegate, params object[])", "the generic overload, each argument cast to its parameter's type"),
    (Forms + "Control", "BeginInvoke", "BeginInvoke(Delegate, params object[])", "the generic overload, each argument cast to its parameter's type"),
    (Forms + "Control", "CreateGraphics", null, "the compatibility package's `Graphics` around the control's `ControlGraphics`"),
    (Forms + "Day", "Default", null, "the culture's first day of the week, `CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek`"),
    (Forms + "KeyEventArgs", "Modifiers", null, "the modifier bits of `KeyData`"),
    (Forms + "KeyEventArgs", "KeyValue", null, "`(int)KeyCode`"),
    (Forms + "WebBrowserNavigatedEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "WebBrowserNavigatingEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "WebBrowserDocumentCompletedEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "DataGridView", "ColumnCount", null, "read: `Columns.Count`"),
    (Forms + "Cursors", "WaitCursor", null, "`Cursors.Wait`"),
    (Forms + "Cursors", "Default", null, "`Cursors.Arrow`"),
    (Forms + "ImageList", "ImageStream", null, "in `InitializeComponent`: the resource rewriter makes the stream the list's images"),
    (Forms + "ScrollableControl", "*", TypeId, "as a base class: a project's class deriving from it derives from `Panel`, which scrolls and contains controls; the shared scrolling base of `Panel`, `Form` and `ToolStrip` has no NativeForms type of its own, so a variable is declared as one of those"),
    (Forms + "ImageListStreamer", "*", TypeId, "the cast of the `ImageStream` resource in `InitializeComponent`, which goes with the stream the resource rewriter makes the list's images"),
    (Forms + "BindingManagerBase", "GetItemProperties", "GetItemProperties(Type, int, ArrayList, ArrayList)", "describes a list type through reflection (TypeDescriptor); NativeForms describes the items themselves through their [Bindable] lookup, `GetItemProperties()` and `GetItemProperties(dataSources, listAccessors)` (#716)"),
    (Forms + "ListViewItem", "SubItems", null, "`Cells`: the item's cells, its own text first, as WinForms' `SubItems` (NativeForms' `SubItems` are the texts after the first)"),
    (Forms + "ListViewItem", ".ctor", ".ctor(string, string)", "the label, with `ImageKey` set: NativeForms' two-string constructor takes the second column's text"),
    (Forms + "ListViewItem", ".ctor", ".ctor(string, string, ListViewGroup)", "the label, with `ImageKey` and `Group` set"),
    (Forms + "ListView.ListViewItemCollection", "this[]", "this[string]", "`Items.ItemByKey(key)`: NativeForms' `Items` is indexed by position only"),
    (Forms + "ListView.ColumnHeaderCollection", "this[]", "this[string]", "`Columns.ColumnByKey(key)`: NativeForms' `Columns` is indexed by position only"),
    (Forms + "ListViewGroupCollection", "this[]", "this[string]", "`Groups.GroupByKey(key)`: NativeForms' `Groups` is indexed by position only"),
    (Forms + "ControlStyles", "*", null, "goes with the `SetStyle` or `GetStyle` call it is an argument of"),
    (Forms + "Timer", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: created, then added to the form's component container"),
    (Forms + "NotifyIcon", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: created, then added to the form's component container"),
    (Forms + "ToolTip", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: created, then added to the form's component container"),
    (Forms + "ContextMenuStrip", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: created, then added to the form's component container"),
    (Forms + "ErrorProvider", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: created, then added to the form's component container"),
    (Forms + "DataGridViewColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text"),
    (Forms + "DataGridViewTextBoxColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text"),
    (Forms + "DataGridViewCheckBoxColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Check"),
    (Forms + "DataGridViewComboBoxColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` ComboBox"),
    (Forms + "DataGridViewButtonColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Button"),
    (Forms + "DataGridViewLinkColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Link"),
    (Forms + "DataGridViewImageColumn", ".ctor", ".ctor()", "in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Image"),
    (Forms + "Menu", "MenuItems", null, "with `Add` or `AddRange` on a main menu, context menu or menu item: the `Items` or `DropDownItems` of its tool strip successor (#468)"),
    (Forms + "Menu.MenuItemCollection", "Add", "Add(MenuItem)", "`Add` on the tool strip successor's items (#468)"),
    (Forms + "Menu.MenuItemCollection", "Add", "Add(string)", "`Add` of a new `ToolStripMenuItem`, or of a `ToolStripSeparator` for \"-\" (#468)"),
    (Forms + "Menu.MenuItemCollection", "Add", "Add(string, EventHandler)", "`Add` of a new `ToolStripMenuItem` with the handler (#468)"),
    (Forms + "Menu.MenuItemCollection", "Add", "Add(int, MenuItem)", "`Insert` on the tool strip successor's items (#468)"),
    (Forms + "Menu.MenuItemCollection", "AddRange", null, "`AddRange` on the tool strip successor's items (#468)"),
    (Forms + "Shortcut", "*", null, "converted to `Keys` where a menu item takes it (#468)"),
    (Forms + "Menu", "*", TypeId, "written as `object` where it types a variable, a parameter or a cast: the menu strip, the context menu strip and the menu item it becomes share no base (#762)"),
    (Forms + "Menu.MenuItemCollection", "Add", "Add(string, MenuItem[])", "`Add` of a new `ToolStripMenuItem` with the items as its drop-down items (#762)"),
    (Forms + "Menu", "CloneMenu", null, "a subclass's call is the compatibility package's `CloneMenu(source)` on the strip or item it derives from now, which copies the source's items into it (#762)"),
    (Forms + "Menu", "FindMergePosition", null, "a subclass's call is the compatibility package's `FindMergePosition(order)` on the strip or item it derives from now (#762)"),
    (Forms + "StatusBar.StatusBarPanelCollection", "this[]", "this[int]", "`this[i]` reads the label; assigning one replaces the label at the index (`RemoveAt`, then `Insert`) (#762)"),
    (Forms + "ToolBar.ToolBarButtonCollection", "this[]", "this[int]", "`this[i]` reads the item; assigning one replaces the item at the index (`RemoveAt`, then `Insert`) (#762)"),
    // The removed DataGrid (#762): what the conversion writes for members no mapping row carries.
    (Forms + "NavigateEventArgs", "*", TypeId, "written as `EventArgs`, so a handler of the dropped `Navigate` still compiles (#762)"),
    (Forms + "NavigateEventHandler", "*", TypeId, "written as `EventHandler` (#762)"),
    (Forms + "DataGrid", "this[]", "this[int, int]", "the value of the cell at `[column, row]`: `grid[column, row].Value`, read or assigned (#762)"),
    (Forms + "DataGrid", "this[]", "this[DataGridCell]", "the value of the cell at the `DataGridCell`'s column and row: `grid[cell.ColumnNumber, cell.RowNumber].Value`, read or assigned (#762)"),
    (Forms + "DataGrid", "CancelEditing", null, "a subclass's call is `CancelEdit()`; that is not virtual, so an override of it overrides nothing (#762)"),
    (Forms + "DataGrid", "ResetSelection", null, "a subclass's call is `ClearSelection()` (#762)"),
    (Forms + "DataGrid", "RowHeaderClick", null, "a subclass's subscription goes to `RowHeaderMouseClick`, raised for the same clicks, whose arguments are an `EventArgs` the handler takes (#762)"),
    (Forms + "DataGridTextBoxColumn", ".ctor", ".ctor()", "`new DataGridViewTextBoxColumn()`: a text column of the grid (#468)"),
    (Forms + "DataGridBoolColumn", ".ctor", ".ctor()", "`new DataGridViewCheckBoxColumn()`: a check column of the grid (#468)"),
    (Forms + "DataGrid.HitTestInfo", "Row", null, "`RowIndex` of DataGridView's hit-test info (#762)"),
    (Forms + "DataGrid.HitTestInfo", "Column", null, "`ColumnIndex` of DataGridView's hit-test info (#762)"),
    (Forms + "GridTableStylesCollection", "this[]", null, "the grid itself: the table style that applies is folded into it (#762)"),
    (Forms + "MainMenu", ".ctor", ".ctor(IContainer)", "in `InitializeComponent`: a `MenuStrip`, which the form holds, without the container (#468)"),
    (Forms + "MainMenu", ".ctor", ".ctor(MenuItem[])", "`new MenuStrip { Items = { … } }` (#468)"),
    (Forms + "ContextMenu", ".ctor", ".ctor(MenuItem[])", "`new ContextMenuStrip { Items = { … } }` (#468)"),
    (Forms + "MainMenu", "OnCollapse", null, "an override becomes one of `OnMenuDeactivate`, its `base` call too (#762)"),
    (Forms + "ContextMenu", "OnPopup", null, "an override becomes one of `OnOpening`, its `base` call too; the argument is a `CancelEventArgs` (#762)"),
    (Forms + "ContextMenu", "OnCollapse", null, "an override becomes one of `OnClosed`, its `base` call too; the argument is a `ToolStripDropDownClosedEventArgs` (#762)"),
    (Forms + "MenuItem", "OnPopup", null, "an override becomes one of `OnDropDownOpening`, its `base` call too (#762)"),
    (Forms + "MenuItem", "OnInitMenuPopup", null, "an override becomes one of `OnDropDownOpening`, which runs where Windows' WM_INITMENUPOPUP did (#762)"),
    (Forms + "StatusBar", "OnPanelClick", null, "an override becomes one of `OnItemClicked`, its `base` call too; the strip calls it for every click on a label (#762)"),
    (Forms + "StatusBarPanelClickEventArgs", ".ctor", null, "`new ToolStripItemClickedEventArgs(panel)`: the button, the click count and the position are not passed (#762)"),
    (Forms + "StatusBarPanelClickEventArgs", "StatusBarPanel", null, "read as `ClickedItem`, the clicked label (#762)"),
    (Forms + "MenuItem", "OnSelect", null, "an override becomes one of `OnHighlighted`, its `base` call too (#762)"),
    (Forms + "ToolBar", "OnButtonClick", null, "an override becomes one of `OnItemClicked`, its `base` call too; the strip calls it for every click on an item (#762)"),
    (Forms + "ToolBar", "OnButtonDropDown", null, "an override becomes one of `OnItemDropDownOpening`, its `base` call too; the strip calls it before a drop-down button opens (#762)"),
    (Forms + "ToolBarButtonClickEventArgs", ".ctor", null, "`new ToolStripItemClickedEventArgs(button)` (#762)"),
    (Forms + "ToolBarButtonClickEventArgs", "Button", null, "read as `ClickedItem`, the clicked item (#762)"),
    ("System.Drawing.Font", ".ctor", ".ctor(Font, FontStyle)", "`WithStyle`: a NativeForms font is immutable and derives a styled copy"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit)", "family, point size and style kept; the unit is dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit, byte)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit, byte, bool)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit)", "family, point size and style kept; the unit is dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit, byte)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit, byte, bool)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(int, int)", "in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height)`"),
    ("System.Drawing.Image", "RotateFlip", "RotateFlip(RotateFlipType)", "as a statement on an assignable image: `image = image.RotateFlipped(type)`, the package's turned copy"),
    ("System.Drawing.Bitmap", "MakeTransparent", "MakeTransparent()", "as a statement on an assignable bitmap: `bitmap = bitmap.MadeTransparent()`, the package's copy keyed on the bottom-left pixel"),
    ("System.Drawing.Bitmap", "MakeTransparent", "MakeTransparent(Color)", "as a statement on an assignable bitmap: `bitmap = bitmap.MadeTransparent(color)`, the package's keyed copy"),
    ("System.Drawing.Bitmap", "ApplyEffect", null, "as a statement on an assignable bitmap: `bitmap = bitmap.WithEffect(effect, area)`; elsewhere the off-screen bitmap is edited in place"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(int, int, PixelFormat)", "in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height, format)`, drawn as 32-bit pixels, with the format, palette and indices kept beside them"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(int, int, Graphics)", "in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height, graphics)`, at 96 DPI as every surface"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(string)", "the compatibility package's `Bitmaps.FromFile`: the loaded image"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(string, bool)", "the compatibility package's `Bitmaps.FromFile`; colour management is not applied"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Stream)", "the compatibility package's `Bitmaps.FromStream`: the loaded image"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Stream, bool)", "the compatibility package's `Bitmaps.FromStream`; colour management is not applied"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Type, string)", "the compatibility package's `Bitmaps.FromResource`: the image in the resource"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(int, int, int, PixelFormat, nint)", "the compatibility package's off-screen `Bitmaps.Create(width, height, stride, format, scan0)`, which takes up the pixels there when it is drawn or read; `Bitmaps.Refresh` for a control that shows it"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Type, string)", "the compatibility package's `Icons.FromResource`: the icon in the resource"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image)", "the compatibility package's off-screen `Bitmaps.Create(image)`"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image, Size)", "the compatibility package's off-screen `Bitmaps.Create(image, size)`, the image scaled"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image, int, int)", "the compatibility package's off-screen `Bitmaps.Create(image, width, height)`, the image scaled"),
    ("System.Drawing.Icon", ".ctor", ".ctor(string)", "the compatibility package's `Icons.FromFile(filename)`: the largest entry"),
    ("System.Drawing.Icon", ".ctor", ".ctor(string, Size)", "the compatibility package's `Icons.FromFile(filename, size)`: the entry closest to the size"),
    ("System.Drawing.Icon", ".ctor", ".ctor(string, int, int)", "the compatibility package's `Icons.FromFile(filename, width, height)`: the entry closest to the width"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Stream)", "the compatibility package's `Icons.FromStream(stream)`: the largest entry"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Stream, Size)", "the compatibility package's `Icons.FromStream(stream, size)`: the entry closest to the size"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Stream, int, int)", "the compatibility package's `Icons.FromStream(stream, width, height)`: the entry closest to the width"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Icon, Size)", "the compatibility package's `Icons.Create(original, size)`: the icon scaled"),
    ("System.Drawing.Icon", ".ctor", ".ctor(Icon, int, int)", "the compatibility package's `Icons.Create(original, width, height)`: the icon scaled"),
  ];

  /// <summary>How the rewriter replaces a member (or, with <paramref name="member"/> <see langword="null"/>, a type), or <see langword="null"/>.</summary>
  private static string? Rewrite(string type, string? member, string id) {
    foreach (var (owner, name, overload, how) in Rewrites)
      if (owner == type && (name == "*" || name == member) && (overload is null || overload == id))
        return how;

    return null;
  }

  private const string DesignTime = "design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)";
  private const string ActiveX = "ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls";
  private const string WindowClass = "Win32 window class and style bits; each backend creates its own native widgets";
  private const string ChildCollection = "a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it";
  private const string Serialization = "binary serialization, obsolete in .NET (SYSLIB0051)";

  /// <summary>Why a <c>Form</c> member is out of scope, or <see langword="null"/>.</summary>
  private static string? FormOutOfScope(string member) => member switch {
    "IsRestrictedWindow" => "partial-trust (Code Access Security) windows; .NET runs no partially trusted code",
    "ApplyAutoScaling" or "GetAutoScaleSize" => "the .NET 1.x font scaling; the import translates AutoScaleBaseSize to AutoScaleDimensions",
    "OnGetDpiScaledSize" => "the Win32 WM_GETDPISCALEDSIZE hook; each backend sizes the window for a new display scale itself",
    "ShowAsync" or "ShowDialogAsync" => "the experimental asynchronous show (WFO5002); NativeForms shows through Show and ShowDialog",
    "MergedMenu" or "OnMenuStart" or "OnMenuComplete" => "the native menu of the removed MainMenu; the import turns it into a MenuStrip, which merges through ToolStripManager and raises MenuActivate and MenuDeactivate",
    _ => null,
  };

  /// <summary>
  /// Why naming a type is out of scope although its members are mapped through the types derived from it, or
  /// <see langword="null"/>; unlike <see cref="OutOfScopeType"/> it leaves the members' rows alone.
  /// </summary>
  private static string? OutOfScopeTypeName(string name) => name switch {
    Forms + "Layout.ArrangedElementCollection" => "the shared base of `Control.ControlCollection` and `ToolStripItemCollection`, which NativeForms keeps as two separate collections: declare the variable as either, whose members are all mapped",
    Forms + "WebBrowserBase" => "the ActiveX hosting base of `WebBrowser`, " + ActiveX + ": `WebBrowser` maps to `WebView`, which has the control members listed here",
    _ => null,
  };
  private const string WindowMessages = "Win32 message preprocessing; a NativeForms control gets its input as events from the backend (WndProc sees only the synthesized input messages): handle KeyDown, KeyPress and the mouse events, or override ProcessCmdKey, IsInputKey and ProcessDialogKey";
  private const string ImeModes = "the per-control Win32 IME mode; the platform's input method handles text entry, and the import drops ImeMode";

  /// <summary>Why a <c>Control</c> member is out of scope, or <see langword="null"/>.</summary>
  private static string? ControlOutOfScope(ISymbol member) => member.Name switch {
    "PreProcessMessage" or "PreProcessControlMessage" or "ProcessKeyEventArgs" or "ReflectMessage" or "ProcessKeyPreview" => WindowMessages,
    "WindowTarget" or "OnNotifyMessage" => "the control's Win32 window procedure chain; a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages",
    "CanEnableIme" or "DefaultImeMode" or "ImeModeBase" or "PropagatingImeMode" => ImeModes,
    "CreateHandle" or "DestroyHandle" or "RecreateHandle" or "RecreatingHandle" => "the toolkit creates, re-creates and destroys the native peer itself when a property needs it; react in OnHandleCreated and OnHandleDestroyed",
    "RaiseKeyEvent" or "RaiseMouseEvent" or "RaisePaintEvent" or "RaiseDragEvent" => "raises a handler kept under a key of the component's EventHandlerList; WinForms' own keys are private, so only a derived control's events go through it, and NativeForms events have no such keys: raise yours from OnKeyDown, OnMouseDown, OnPaint or OnDragDrop",
    "IsAccessible" => "the .NET Framework 1 switch hiding a control from accessibility clients; every NativeForms control exposes its AccessibleObject",
    "RenderRightToLeft" => "obsolete in WinForms and always false; right-to-left painting follows RightToLeft and RightToLeftLayout",
    "ScaleCore" => "the .NET Framework 1 scaling hook, obsolete in WinForms; override ScaleControl",
    "ScaleBitmapLogicalToDevice" => "rescales a GDI+ bitmap in place for the monitor's DPI; NativeForms keeps images at their size and each backend scales them when it draws",
    "OnPrint" => "WM_PRINT, a native window painting itself into a device context; an owner-drawn NativeForms control paints into any graphics through DrawTo",
    "OnRegionChanged" => "raises RegionChanged, which the import drops: the compatibility package's Region raises no change event",
    "OnStyleChanged" => "raises StyleChanged, which the import drops: NativeForms has no ControlStyles to change",
    "IsAncestorSiteInDesignMode" => "the Visual Studio designer's ISite of a parent; NativeForms controls have no designer site, and the NativeForms designer hosts real controls",
    "UpdateZOrder" => "re-reads the stacking from the native windows; in NativeForms the order of Controls is the stacking and the toolkit restacks the widgets from it (BringToFront, SendToBack, SetChildIndex), so there is nothing to re-read",
    ".ctor" => "a bare Control has no native widget and no drawing of its own in NativeForms: derive from OwnerDrawnControl to paint one, or use a Panel to hold children",
    _ => null,
  };

  /// <summary>Why one of the small types no other group takes (#771) is out of scope, or <see langword="null"/>.</summary>
  private static string? RemainingTypeScope(string name) => name switch {
    Forms + "ImageIndexConverter" or Forms + "ImageKeyConverter" or Forms + "LinkConverter" or Forms + "LinkArea.LinkAreaConverter"
      or Forms + "OpacityConverter" or Forms + "SelectionRangeConverter"
      => "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor",
    Forms + "AmbientProperties" => ActiveX,
    Forms + "IComponentEditorPageSite" or Forms + "IFileReaderService" or Forms + "RelatedImageListAttribute"
      or Forms + "DockingAttribute" or Forms + "DockingBehavior" => DesignTime,
    Forms + "IWindowTarget" => "the control's Win32 window procedure chain (`Control.WindowTarget`); a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages",
    Forms + "PreProcessControlState" => WindowMessages,
    Forms + "StructFormat" => "documented by WinForms as not used: no public member takes or returns it",
    Forms + "LinkState" or Forms + "ICommandExecutor" => "no public WinForms member takes or returns it: a leftover of WinForms' internals",
    Forms + "WindowsFormsSection" => "the `<windows.forms>` section of a .NET Framework app.config, read through System.Configuration; NativeForms reads no configuration file, so set what it held (the JIT debugging switch) in code",
    Forms + "FrameStyle" => "the line of `ControlPaint.DrawReversibleFrame`: reversible drawing straight onto the screen outside any window, which Wayland and macOS give no client; draw the rubber band on the control's own canvas",
    Forms + "OwnerDrawPropertyBag" => "the result of `TreeView.GetItemRenderStyles`, the Win32 custom-draw hook, which is out of scope: set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode",
    Forms + "IDataGridViewEditingCell" => GridCustomCell,
    Forms + "IAsyncDropTarget" => "the Windows shell's asynchronous drop of virtual files (IDataObjectAsyncCapability), run off the UI thread; every NativeForms backend hands a drop over on the UI thread through DragDrop",
    _ => null,
  };

  /// <summary>Why a whole type is out of scope, or <see langword="null"/>.</summary>
  private static string? OutOfScopeType(INamedTypeSymbol type) {
    var name = WinFormsApiUses.Key(type);
    var ns = type.ContainingNamespace.ToDisplayString();
    if (ns is "System.Windows.Forms.Design" or "System.Windows.Forms.ComponentModel.Com2Interop" or "System.Windows.Forms.PropertyGridInternal" or "System.Drawing.Design")
      return DesignTime;
    if (ns == "System.Drawing.Interop")
      return "Win32 interop structures for P/Invoke";
    if (name == Forms + "AxHost" || name.StartsWith(Forms + "AxHost.", StringComparison.Ordinal) || name is Forms + "WebBrowserSiteBase" or Forms + "WebBrowser.WebBrowserSite")
      return ActiveX;
    if (name == Forms + "CreateParams")
      return WindowClass;
    if (name is Forms + "Form.ControlCollection" or Forms + "MdiClient.ControlCollection" or Forms + "TabControl.ControlCollection" or Forms + "TabPage.TabPageControlCollection")
      return ChildCollection;
    if (name is Forms + "ColumnHeaderConverter" or Forms + "ListViewItemConverter" or Forms + "ListViewItemStateImageIndexConverter"
        or Forms + "TreeNodeConverter" or Forms + "TreeViewImageIndexConverter" or Forms + "TreeViewImageKeyConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor";
    if (name is Forms + "PaddingConverter" or Forms + "Layout.TableLayoutSettingsTypeConverter")
      return "a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles";
    if (RemainingTypeScope(name) is { } remaining)
      return remaining;
    if (name.StartsWith("System.Resources.ResX", StringComparison.Ordinal))
      return "reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project";
    if (name == Forms + "TableLayoutStyleCollection")
      return "the untyped base of the column and row style collections, which NativeForms types per axis: reach the styles through `ColumnStyles` (`TableLayoutStyleCollection<ColumnStyle>`) or `RowStyles`";
    if (name is Forms + "ScrollableControl.DockPaddingEdgesConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes Padding itself, without TypeDescriptor";
    if (GdiPlusMapping.IsDrawingType(name) && GdiPlusMapping.Default.FindType(name) is { Target: null, Note: { } note } && GdiPlusMapping.OutOfScopeNotes.Contains(note))
      return Plain(note);
    if (name == Forms + "PropertyGrid.PropertyTabCollection")
      return PropertyTabs;
    if (GridTypeScope(name) is { } grid)
      return grid;
    if (name == "System.Drawing.Printing.MarginsConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes margins as `new Margins(left, right, top, bottom)`, without TypeDescriptor";
    if (name == Forms + "ListBindingConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes a binding as the `DataBindings.Add` call it is (#716)";
    if (DataGridTypeScope(name) is { } dataGrid)
      return dataGrid;
    if (name == Forms + "CursorConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes a control's cursor as the `Cursors` member it names";
    if (name is Forms + "ImeContext" or Forms + "ImeModeConversion")
      return "Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget";
    if (name is Forms + "RichTextBoxSelectionAttribute" or Forms + "RichTextBoxWordPunctuations")
      return "no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers";
    if (AccessibleTypeScope(name) is { } accessible)
      return accessible;
    if (name is Forms + "UpDownEventArgs" or Forms + "UpDownEventHandler")
      return "no public WinForms member raises or takes it: the arguments of the up-down's internal button event; a derived spinner overrides UpButton and DownButton";
    if (name is Forms + "DateBoldEventArgs" or Forms + "DateBoldEventHandler")
      return "no public WinForms member raises or takes it: the arguments of the month calendar's internal bolding request; set BoldedDates, AnnuallyBoldedDates and MonthlyBoldedDates";

    return null;
  }

  // #269: the accessible objects WinForms builds on a Win32 handle or on a type NativeForms has no control for.
  private static string? AccessibleTypeScope(string name) => name switch {
    Forms + "ComboBox.ChildAccessibleObject" => "the element of a native combo box's Win32 child window (its edit or list box), made from the child's handle; the platform's own combo box widget publishes its parts itself",
    Forms + "ToolStripDropDown.ToolStripDropDownAccessibleObject" => "the element of a drop-down window; a NativeForms `ToolStripDropDown` is a component the menu engine shows, not a control, so there is no element of its own to derive from, and its items publish `ToolStripItem.ToolStripItemAccessibleObject`s",
    Forms + "DataGridColumnStyle.DataGridColumnHeaderAccessibleObject" => DataGridHeaderElement,
    _ => null,
  };

  /// <summary>Why a member of an accessible object is out of scope, or <see langword="null"/> (#269).</summary>
  private static string? AccessibleMemberScope(string name, ISymbol member) => (name, member.Name) switch {
    (Forms + "AccessibleObject", "UseStdAccessibleObjects") => "wraps the system's standard MSAA object of a Win32 window handle; a NativeForms element answers every query itself, on each platform, and a native widget publishes its own",
    _ => null,
  };

  private const string RetiredOnStrips = "hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply";

  /// <summary>
  /// Whether <paramref name="member"/> is a re-declaration WinForms hides from code (<c>[EditorBrowsable(Never)]</c>) of a
  /// member a base type already has: <c>ToolStripDropDown.GripStyle</c>, <c>ToolStripDropDown.TabIndex</c> and the like,
  /// which exist only so the inherited one disappears from IntelliSense and the property grid.
  /// </summary>
  private static bool IsRetiredRedeclaration(INamedTypeSymbol type, ISymbol member) {
    if (!member.GetAttributes().Any(static a => a.AttributeClass?.Name == "EditorBrowsableAttribute" && a.ConstructorArguments is [{ Value: 1 }]))
      return false;

    for (var b = type.BaseType; b is not null; b = b.BaseType)
      if (!b.GetMembers(member.Name).IsEmpty)
        return true;

    return false;
  }

  // #715: what of the DataGridView group NativeForms leaves out, by kind. Each reason names what code uses instead.
  private const string GridAccessibilityInstance = "rows and cells are views the grid makes, so no derived row or cell supplies its own element: the grid's `DataGridViewAccessibleObject` makes them, and `AccessibilityObject` hands out the one in its tree";
  private const string GridBorders = "per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`";
  private const string GridBases = "a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own";
  private const string GridViews = "rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`";
  private const string GridViewOverrides = "a protected member of a cell or row: these are views of sealed kinds, so nothing derives from them; custom drawing goes through `CellPainting`/`RowPrePaint`, custom editors through `IDataGridViewEditingControl`";
  private const string GridCustomCell = "the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`)";
  private const string GridStyleValues = "cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report";
  private const string GridChildren = "the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing`";
  private const string GridThemeLook = "a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values";
  private const string GridDerivedGrid = "an internal of a derived grid: the NativeForms grid handles its keys in `OnKeyDown`, paints in `OnPaint`, and keeps selection and the current cell behind `CurrentCell`, `Selected` and `ClearSelection`";
  private const string GridArgs = "the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)";

  private const string PropertyTabs = "the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over";

  /// <summary>Why a member of the property grid or its items is out of scope, or <see langword="null"/>.</summary>
  private static string? PropertyGridOutOfScope(string name, ISymbol member) => (name, member.Name) switch {
    (Forms + "PropertyGrid", "CreatePropertyTab" or "DefaultTabType" or "OnPropertyTabChanged" or "PropertyTabs" or "RefreshTabs" or "SelectedTab" or "ShowEventsButton") => PropertyTabs,
    (Forms + "PropertyGrid.PropertyTabCollection", _) or (Forms + "PropertyTabChangedEventArgs", _) => PropertyTabs,
    (Forms + "PropertyGrid", "BrowsableAttributes") => "filters the properties TypeDescriptor reflects by their attributes; NativeForms rows come from IGridEditable without reflection, so filter them with RowFilter",
    (Forms + "PropertyGrid", "OnComComponentNameChanged") => "the COM rename notification of the Visual Studio designer's component change service; a NativeForms grid shows objects that describe themselves through IGridEditable",
    (Forms + "PropertyGrid", "OnNotifyPropertyValueUIItemsChanged") => DesignTime,
    (Forms + "PropertyGrid", "ShowPropertyPageImage") => "the picture of the Property Pages toolbar button, which WinForms shows only for a COM object with property pages; the NativeForms toolbar has the two sort buttons",
    (Forms + "PropertyGrid", "ToolStripRenderer") => "the renderer of WinForms' toolbar, which is a ToolStrip; the NativeForms grid paints its toolbar itself in the platform's theme: flatten it with DrawFlatToolbar, picture its buttons with SortByCategoryImage and SortByPropertyImage",
    (Forms + "GridItem", "PropertyDescriptor") => "the TypeDescriptor property behind the item, which needs reflection; a NativeForms row reads and writes its value through Get and Set",
    (Forms + "GridItem", ".ctor") => "the constructor of WinForms' abstract item class, which only the grid derives from; a NativeForms row is made with PropertyGridRow's constructor or the grid's AddRow",
    _ => null,
  };

  /// <summary>Why a whole type of the DataGridView group is out of scope, or <see langword="null"/> (#715).</summary>
  private static string? GridTypeScope(string name) {
    if (!name.StartsWith(Forms + "DataGridView", StringComparison.Ordinal))
      return null;
    return name switch {
      Forms + "DataGridViewTopLeftHeaderCell.DataGridViewTopLeftHeaderCellAccessibleObject" => "the top-left corner header holds no value or style in NativeForms and has no element: it paints from the theme",
      Forms + "DataGridViewAdvancedBorderStyle" or Forms + "DataGridViewAdvancedCellBorderStyle" => GridBorders,
      Forms + "DataGridViewTopLeftHeaderCell" => "the top-left corner header holds no value or style in NativeForms: it paints from the theme",
      Forms + "DataGridView.DataGridViewControlCollection" => GridChildren,
      Forms + "DataGridViewCellStyleContentChangedEventArgs" or Forms + "DataGridViewCellStyleContentChangedEventHandler" or Forms + "DataGridViewCellStyleScopes" => GridStyleValues,
      Forms + "DataGridViewCellStyleConverter" or Forms + "DataGridViewColumnDesignTimeVisibleAttribute" => DesignTime,
      _ => null,
    };
  }

  /// <summary>Why a base type whose members map through the types deriving from it has no counterpart of its own, or
  /// <see langword="null"/>: the reason holds for the type's row only, not for its members (#715).</summary>
  private static string? OutOfScopeBase(string name) => name is Forms + "DataGridViewElement" or Forms + "DataGridViewBand" or Forms + "DataGridViewHeaderCell" ? GridBases : null;

  /// <summary>Why one member of the DataGridView group is out of scope, or <see langword="null"/> (#715).</summary>
  private static string? GridMemberScope(string name, ISymbol member, string id) {
    if (!name.StartsWith(Forms + "DataGridView", StringComparison.Ordinal))
      return null;
    var protectedUse = member.DeclaredAccessibility is Accessibility.Protected or Accessibility.ProtectedOrInternal;
    var setter = id.EndsWith("(set)", StringComparison.Ordinal);
    if (member.Name is "CreateAccessibilityInstance" && name is Forms + "DataGridViewCell" or Forms + "DataGridViewRow")
      return GridAccessibilityInstance;
    if (member.Name.StartsWith("Advanced", StringComparison.Ordinal) || member.Name.StartsWith("Adjust", StringComparison.Ordinal) || member.Name is "BorderWidths")
      return GridBorders;

    if (name == Forms + "DataGridViewContentAlignment" && member.Name == "NotSet")
      return "an unset alignment is `null` in NativeForms: a style's `Alignment` is a `ContentAlignment?` that inherits while it holds no value";

    if (name == Forms + "DataGridView") {
      if (member.Name is "EditingPanel" or "HorizontalScrollBar" or "VerticalScrollBar" or "UserSetCursor")
        return GridChildren;
      if (member.Name == "TopLeftHeaderCell")
        return GridTypeScope(Forms + "DataGridViewTopLeftHeaderCell");
      if (member is IPropertySymbol { IsIndexer: true } && setter)
        return GridViews;
      if (member.Name is "CreateColumnsInstance" or "CreateRowsInstance")
        return "a collection factory of a derived grid; the grid's `Columns` and `Rows` are its own and are not replaced";
      if (member.Name == "OnRowUnshared")
        return "rows are never shared in NativeForms, so none is unshared: a row is a view of its item";
      if (member.Name == "OnCellStyleContentChanged")
        return GridStyleValues;
      if (member is IMethodSymbol { Parameters.Length: 2 } && member.Name.StartsWith("On", StringComparison.Ordinal))
        return $"NeedsAttention: a two-argument raiser; the importer relays only a one-argument `OnX(e)` override from its event, so code subscribes to `{member.Name[2..]}` instead";
      if (member.Name.StartsWith("On", StringComparison.Ordinal) && protectedUse)
        return $"NeedsAttention: the raiser of an event NativeForms renames or drops (see its mapping row); the importer relays an override only from a same-named event, so code subscribes to the event instead";
      if (protectedUse && (member.Name.StartsWith("Process", StringComparison.Ordinal) || member.Name.EndsWith("Core", StringComparison.Ordinal) || member.Name == "PaintBackground"))
        return GridDerivedGrid;
      return null;
    }

    if (name.EndsWith("EventArgs", StringComparison.Ordinal)) {
      if (member is IMethodSymbol { MethodKind: MethodKind.Constructor })
        return GridArgs;
      if (member.Name == "ClipBounds" && setter)
        return "the paint clip is the grid's: a handler narrows its drawing through `e.Graphics`";
      if (name is Forms + "DataGridViewAutoSizeModeEventArgs" or Forms + "DataGridViewAutoSizeColumnsModeEventArgs")
        return "the importer types these handlers' arguments as `EventArgs`: NativeForms raises a mode change without the previous mode, which a handler keeps itself";
      return null;
    }

    if (name == Forms + "DataGridViewElement" && member.Name is ".ctor" or "State" or "OnDataGridViewChanged" || name == Forms + "DataGridViewElement" && member.Name.StartsWith("Raise", StringComparison.Ordinal)
        || name == Forms + "DataGridViewBand" && member.Name is "DefaultHeaderCellType" or "HeaderCellCore" or "IsRow" || name == Forms + "DataGridViewHeaderCell" && member.Name is "ButtonState")
      return GridBases;
    if (name == Forms + "DataGridViewBand" && member.Name is "Clone" or "Dispose")
      return GridViews;
    if (name == Forms + "DataGridViewColumn" && member.Name is "Site" or "Disposed")
      return "a NativeForms column is no component: it has no site and is never disposed; the designer tracks columns itself";
    if (name is Forms + "DataGridViewSelectedCellCollection" or Forms + "DataGridViewSelectedRowCollection" or Forms + "DataGridViewSelectedColumnCollection"
        && member.Name is "Clear" or "Insert")
      return "read-only in WinForms too, where both throw `NotSupportedException`; `ClearSelection` and the `Selected` setters change the selection";
    if (name == Forms + "DataGridViewRowCollection" && member.Name == "List")
      return "the row list behind WinForms' collection; NativeForms keeps the rows' items in `Items`";
    if (name is Forms + "DataGridViewCellCollection" or Forms + "DataGridViewRowCollection" or Forms + "DataGridViewColumnCollection") {
      if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } || member.Name == "OnCollectionChanged")
        return GridViews;
      if (name == Forms + "DataGridViewCellCollection" && (member.Name is "Add" or "AddRange" or "Insert" or "Remove" or "RemoveAt" or "Clear" || setter))
        return GridViews;
      if (name == Forms + "DataGridViewRowCollection" && member.Name is "AddRange" or "InsertRange")
        return GridViews;
      return null;
    }

    if (name is not (Forms + "DataGridViewCell" or Forms + "DataGridViewRow") && !IsKindCell(name))
      return null;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } || member.Name is "Clone" or "Dispose" or "CreateCells" or "CreateCellsInstance")
      return GridViews;
    if (protectedUse)
      return GridViewOverrides;
    if (member.Name is "FlatStyle" or "ActiveLinkColor" or "LinkColor" or "VisitedLinkColor" or "LinkBehavior" or "LinkVisited" or "TrackVisitedState" or "ValueIsIcon")
      return GridThemeLook;
    if (member.Name.StartsWith("MeasureText", StringComparison.Ordinal))
      return "the measuring helpers of a custom-painted cell; code measures with `TextRenderer.MeasureText`";
    if (member.Name is "InitializeEditingControl" or "PositionEditingControl" or "PositionEditingPanel" or "DetachEditingControl" or "KeyEntersEditMode"
        or "ParseFormattedValue" or "GetFormattedValue" or "GetClipboardContent" or "GetPreferredSize" or "GetContentBounds" or "GetErrorIconBounds"
        or "EditingCellFormattedValue" or "EditingCellValueChanged" or "GetEditingCellFormattedValue" or "PrepareEditingCellForEdit")
      return GridCustomCell;
    return null;
  }

  private const string DropDownPopup = "the drop-down's own popup window as a Control; a NativeForms `ToolStripDropDown` is a component whose popup the menu engine opens on each backend, so window shape, layering, focus and keyboard events belong to that popup, and keys reach the items through `ProcessCmdKey`, `ProcessDialogKey` and `ProcessMnemonic`";

  /// <summary>Why a strip member (#761) is out of scope, or <see langword="null"/>.</summary>
  private static string? StripOutOfScope(string type, string member) => (type, member) switch {
    (Forms + "ToolStripDropDown", "AllowTransparency" or "Opacity" or "Region" or "RegionChanged" or "TopLevel" or "TopMost"
        or "BackgroundImageChanged" or "BackgroundImageLayoutChanged" or "ChangeUICues"
        or "ContextMenuStripChanged" or "DockChanged" or "Enter" or "Leave" or "FontChanged" or "HelpRequested"
        or "ImeModeChanged" or "KeyDown" or "KeyPress" or "KeyUp" or "StyleChanged") => DropDownPopup,
    (Forms + "ToolStrip", "SetItemParent") => "an item's parent is the strip whose `Items` hold it; NativeForms moves an item by adding it to the other strip's `Items`, which takes it out of the old one",
    (Forms + "ToolStripProgressBar", "ProgressBar") => "the hosted ProgressBar control; NativeForms' strip progress item paints its gauge itself and hosts none, so set `Value`, `Minimum`, `Maximum`, `Step` and `Style` on the item",
    _ => null,
  };

  private const string CellKindSettings = "a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them";

  /// <summary>The WinForms cell classes NativeForms hands out as views by the column's kind (#715).</summary>
  private static bool IsKindCell(string name) => name is Forms + "DataGridViewTextBoxCell" or Forms + "DataGridViewCheckBoxCell"
      or Forms + "DataGridViewComboBoxCell" or Forms + "DataGridViewButtonCell" or Forms + "DataGridViewLinkCell" or Forms + "DataGridViewImageCell";

  /// <summary>
  /// Why one member is out of scope even though the counterpart has a member of its name and arity, or <see langword="null"/>:
  /// <c>new Cursor(nint)</c> would otherwise count as <c>new Cursor(Stream)</c>.
  /// </summary>
  private static string? OutOfScopeAhead(string name, string id) => DataGridAhead(name, id) ?? (name == Forms + "Cursor" ? id switch {
    ".ctor(nint)" or "Handle" or "CopyHandle()" => "the Win32 cursor handle (HCURSOR); each backend makes its own native cursor from a `Cursor`'s shape or pixels",
    ".ctor(Type, string)" => "a manifest resource found through a type's assembly, which is reflection; read the resource as a stream and pass it to `new Cursor(stream)`",
    _ => null,
  } : null);

  /// <summary>Why a member of the removed menus, status bar or tool bar is out of scope (#762), or <see langword="null"/>.</summary>
  private static string? MenuOutOfScope(string name, ISymbol member) => (name, member.Name) switch {
    (Forms + "Menu", "Handle" or "CreateMenuHandle") or (Forms + "MenuItem", "MenuID")
      => "the Win32 menu handle (HMENU) and item id; the menu strip, the context menu strip and the menu item have none, each backend builds its own menus",
    (Forms + "Menu", "FindMenuItem" or "FindHandle" or "FindShortcut")
      => "looks an item up by its Win32 menu handle, or by its shortcut passed as a handle value; look for the `ShortcutKeys` in `Items` or `DropDownItems`",
    (Forms + "Menu" or Forms + "ContextMenu", "ProcessCmdKey")
      => "Win32 shortcut preprocessing of a menu's items; each item's `ShortcutKeys` runs it, and a form or control overrides `ProcessCmdKey` for keys of its own",
    (Forms + "Menu", ".ctor") => "the constructor of the abstract base; a project's menu derives from `MainMenu`, `ContextMenu` or `MenuItem`, which convert",
    (Forms + "Menu.MenuItemCollection", ".ctor") => "a menu creates its item collection itself; add, insert and remove items through `Items` or `DropDownItems`",
    (Forms + "StatusBar.StatusBarPanelCollection", ".ctor") => "a status strip creates its item collection itself; add, insert and remove labels through `Items`",
    (Forms + "ToolBar.ToolBarButtonCollection", ".ctor") => "a tool strip creates its item collection itself; add, insert and remove items through `Items`",
    _ => null,
  };

  // #762: what of the removed DataGrid NativeForms leaves out. The import folds the table style that applies into the grid.
  private const string GridFolded = "the table style is folded into the grid at import, so no table style exists at run time to raise, override or test this";
  private const string GridSerialization = "the Visual Studio designer's test whether to write a setting; the import writes what `InitializeComponent` sets, and the NativeForms designer writes what differs from the default itself";
  private const string GridDescriptor = "a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName`";
  private const string DataGridHeaderElement = "the column header element of the removed .NET Framework `DataGrid`; the grid converts to `DataGridView`, which publishes its column headers itself";
  private const string GridColumnContract = "the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing`";
  private const string GridNavigation = "navigation to related rows, which DataGridView does not do; code that calls or handles it keeps the grid as the compatibility package's `DataGrid`, which has it";

  /// <summary>Why a whole type of the removed DataGrid is out of scope, or <see langword="null"/> (#762).</summary>
  private static string? DataGridTypeScope(string name) => name switch {
    Forms + "DataGridPreferredColumnWidthTypeConverter" => DesignTime,
    Forms + "DataGridColumnStyle.CompModSwitches" => "a trace switch of the .NET Framework grid's own column editing, for debugging WinForms itself",
    Forms + "DataGridTextBox" => "the edit box a DataGridTextBoxColumn hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out",
    Forms + "GridTableStylesCollection" => "DataGridView is one table: the table style that applies is folded into the grid at import, so the grid holds no table styles to add, remove or look up",
    Forms + "GridTablesFactory" => "builds the table styles of a list's properties through `TypeDescriptor`; DataGridView makes its columns from its `DataSource` (`AutoGenerateColumns`)",
    Forms + "IDataGridColumnStyleEditingNotificationService" => "how the editor a DataGrid column style hosts tells the column that typing started; DataGridView hosts its editors itself, and its `CellBeginEdit` and `EditingControlShowing` report the start of an edit",
    Forms + "IDataGridEditingService" => "the editing service DataGrid offers its column styles' hosted editors; DataGridView hosts its editors itself, and `BeginEdit` and `EndEdit` are the grid's",
    _ => null,
  };

  /// <summary>Why a member of the removed DataGrid is out of scope although NativeForms has one of its name and arity, or <see langword="null"/> (#762).</summary>
  private static string? DataGridAhead(string name, string id) => name == Forms + "GridColumnStylesCollection" && id is "Contains(PropertyDescriptor)" or "this[PropertyDescriptor]" or "ResetPropertyDescriptors()"
    || name == Forms + "DataGridTextBoxColumn" && id == ".ctor(PropertyDescriptor, string, bool)" ? GridDescriptor : null;

  /// <summary>Why a member of the removed DataGrid is out of scope, or <see langword="null"/> (#762).</summary>
  private static string? DataGridOutOfScope(string name, ISymbol member) {
    if (name == Forms + "NavigateEventArgs")
      return GridNavigation;
    if (!name.StartsWith(Forms + "DataGrid", StringComparison.Ordinal) && !name.StartsWith(Forms + "Grid", StringComparison.Ordinal))
      return null;
    if (member.Name.StartsWith("ShouldSerialize", StringComparison.Ordinal))
      return name == Forms + "DataGridTableStyle" ? GridFolded : GridSerialization;
    if (member.Name is "CreateGridColumn")
      return GridDescriptor;
    return (name[Forms.Length..], member.Name) switch {
      ("DataGridTableStyle", ".ctor" or "DefaultTableStyle") => "a table style made from a binding context's `CurrencyManager`, or DataGrid's default one; the import folds the designer's table style into the grid, whose own settings are the default",
      ("DataGridTableStyle", var raiser) when raiser.StartsWith("On", StringComparison.Ordinal) => GridFolded,
      ("DataGrid", "OnAllowNavigationChanged" or "OnCaptionVisibleChanged" or "OnFlatModeChanged" or "OnParentRowsLabelStyleChanged" or "OnParentRowsVisibleChanged")
        => "the raiser of the change event of a setting the import drops or moves onto the caption label; nothing calls it",
      ("DataGrid", "OnNavigate" or "OnBackButtonClicked" or "OnShowParentDetailsButtonClicked") => GridNavigation,
      ("DataGrid", "OnRowHeaderClick" or "OnScroll")
        => "not virtual: a subclass calls it to raise the event, which the NativeForms grid raises only itself, from the mouse (`RowHeaderMouseClick`) and its scrolling (`Scroll`)",
      ("DataGrid", "GridHScrolled" or "GridVScrolled") => "the handler of the .NET Framework grid's own scroll bars; NativeForms paints its scroll bars and raises `Scroll`",
      ("DataGrid", "HorizScrollBar" or "VertScrollBar") => GridChildren,
      ("DataGrid", "ListManager") => "the `CurrencyManager` of the bound list in the form's `BindingContext`; DataGridView binds its `DataSource` itself, and its position is `SelectedRowIndex`",
      ("DataGrid", "GetOutputTextDelimiter") => "the delimiter DataGrid puts between the cells it copies; DataGridView copies tab-separated text (`ClipboardCopyMode`)",
      ("DataGrid", "ProcessGridKey" or "ProcessTabKey") => GridDerivedGrid,
      ("DataGrid" or "DataGridColumnStyle", "ColumnStartedEditing") => GridColumnContract,
      ("DataGrid.HitTestType", "Caption" or "ParentRows") => "the caption is a Label of its own and there are no parent rows, so no point of the grid is on either",
      ("DataGrid.HitTestType", "ColumnResize" or "RowResize") => "DataGridView, the successor, reports no divider either: a point on a divider is in its header, and the grid resizes the band itself",
      ("DataGridColumnStyle", "HeaderAccessibleObject" or "CreateHeaderAccessibleObject") => DataGridHeaderElement,
      ("DataGridColumnStyle", ".ctor") => "the constructor of the abstract base of custom column styles; " + GridColumnContract,
      ("DataGridColumnStyle", "Abort" or "BeginUpdate" or "CheckValidDataSource" or "Commit" or "ConcedeFocus" or "Edit" or "EndUpdate" or "EnterNullValue" or "FontHeight"
        or "GetColumnValueAtRow" or "GetMinimumHeight" or "GetPreferredHeight" or "GetPreferredSize" or "Invalidate" or "Paint" or "ReleaseHostedControl"
        or "SetColumnValueAtRow" or "SetDataGrid" or "SetDataGridInColumn" or "UpdateUI") => GridColumnContract,
      ("DataGridTextBoxColumn", "EndEdit" or "HideEditBox" or "PaintText") => GridColumnContract,
      ("DataGridTextBoxColumn", "TextBox") => "the edit box the column hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out",
      ("GridColumnStylesCollection", "OnCollectionChanged") => "the raiser of a subclass's own collection; the grid's `Columns` raise `CollectionChanged` themselves",
      _ => null,
    };
  }

  /// <summary>Why one member is out of scope, or <see langword="null"/>.</summary>
  private static string? OutOfScope(INamedTypeSymbol type, ISymbol member, string id) {
    var name = WinFormsApiUses.Key(type);
    if (OutOfScopeAhead(name, id) is { } ahead)
      return ahead;
    if (DataGridOutOfScope(name, member) is { } dataGrid)
      return dataGrid;
    if ((IsKindCell(name) || (name == Forms + "DataGridViewCell" && member.Name == "ValueType")) && member is IPropertySymbol && id.EndsWith("(set)", StringComparison.Ordinal))
      return CellKindSettings;
    if (GridMemberScope(name, member, id) is { } grid)
      return grid;
    if (AccessibleMemberScope(name, member) is { } accessible)
      return accessible;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters: [{ Type.Name: "SerializationInfo" }, { Type.Name: "StreamingContext" }] }
        || member is IMethodSymbol { Name: "GetObjectData" or "Serialize" or "Deserialize", Parameters: [{ Type.Name: "SerializationInfo" }, { Type.Name: "StreamingContext" }] })
      return Serialization;
    if (name == Forms + "TreeNode" && member.Name is "Handle" or "FromHandle")
      return "the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none";
    if (name == Forms + "ScrollProperties" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "the constructor of the abstract base of HScrollProperties and VScrollProperties, the only bars there are; construct one of those";
    if (name == Forms + "ScrollableControl" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a bare ScrollableControl is a Panel, which scrolls; a project's class deriving from it derives from Panel and calls that constructor";
    if (name == Forms + "Form" && FormOutOfScope(member.Name) is { } formReason)
      return formReason;
    if (PropertyGridOutOfScope(name, member) is { } gridReason)
      return gridReason;
    if (name == Forms + "ContainerControl" && member.Name == "ScaleMinMaxSize")
      return "the hook WinForms' container scaling calls for the minimum and maximum size; NativeForms scales a whole form at once, its MinimumSize and MaximumSize with it";
    if (name == Forms + "ContainerControl" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a bare ContainerControl holds controls as a Panel does; a project's class deriving from it derives from UserControl and calls that constructor";
    if (name == Forms + "Control" && ControlOutOfScope(member) is { } controlReason)
      return controlReason;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name is Forms + "Control.ControlCollection" or Forms + "TableLayoutControlCollection")
      return ChildCollection;
    if (member.Name == "CreateControlsInstance" && name.StartsWith(Forms, StringComparison.Ordinal))
      return ChildCollection;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name == Forms + "SplitterPanel")
      return "a split container makes its two panels itself; reach them through `Panel1` and `Panel2`";
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name == Forms + "TabControl.TabPageCollection")
      return "the tab control creates its `TabPages` itself, so add, insert and remove pages through it";
    if (name == Forms + "TabControl" && member is IMethodSymbol { Name: "GetItems", Parameters: [_] })
      return "an array of an element type known only at run time, which NativeAOT cannot create; override `GetItems()`";
    if (member.Name == "CreateParams" && name.StartsWith(Forms, StringComparison.Ordinal))
      return WindowClass;
    if (name == Forms + "WebBrowserBase" && member.Name is "AttachInterfaces" or "DetachInterfaces" or "CreateSink" or "DetachSink" or "CreateWebBrowserSiteBase" or "ActiveXInstance")
      return ActiveX;
    if (name == Forms + "WebBrowser" && member.Name is "ActiveXInstance")
      return ActiveX;
    if (name is Forms + "HtmlDocument" or Forms + "HtmlElement" or Forms + "HtmlWindow" or Forms + "HtmlHistory"
        && member.Name is "DomDocument" or "DomElement" or "DomWindow" or "DomHistory")
      return "the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember";
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name is Forms + "TableLayoutStyle" or Forms + "Layout.LayoutEngine" or Forms + "LayoutSettings")
      return "the constructor of an abstract base: ColumnStyle and RowStyle are the styles to create, a subclass of LayoutEngine the engine, and a container hands out its settings";
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name == Forms + "TableLayoutCellPaintEventArgs")
      return "the table raises CellPaint with arguments of its own, which code reads but does not create";
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name == Forms + "FormCollection")
      return "an empty collection of no use: Application.OpenForms is the collection of open forms";
    if (name == Forms + "ImageList" && member.Name is "Handle" or "HandleCreated" or "RecreateHandle")
      return "the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend";
    if (name == Forms + "ListView" && member.Name is "RealizeProperties" or "UpdateExtendedStyles")
      return "copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties";
    if (name == Forms + "ListBox" && member.Name is "WmReflectCommand")
      return "the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself";
    if (name == Forms + "ListControl" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them";
    if (name == Forms + "ScrollBar" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "the constructor of the abstract base; HScrollBar and VScrollBar are the bars to create";
    if (name == Forms + "Control" && member.Name is "OnImeModeChanged")
      return "raises ImeModeChanged, which NativeForms has no per-control IME mode to raise";
    if (name == Forms + "TreeView" && member.Name is "GetItemRenderStyles")
      return "the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode";
    if (name is Forms + "ListBox" or Forms + "ComboBox" && member.Name is "AddItemsCore")
      return "obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items";
    if (name == Forms + "ListBox" && member.Name is "CreateItemCollection"
        || name == Forms + "ListBox.ObjectCollection" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`";
    if (name == Forms + "ImageListStreamer" && member.Name is "Dispose")
      return "a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images";
    if (name == Forms + "NativeWindow" && member.Name is "CreateHandle" or "DestroyHandle")
      return "creates a bare Win32 window from a class name and styles; a NativeForms window follows the handle of a control, which the toolkit creates and destroys";
    if (name == Forms + "NativeWindow" && member.Name is "WmDpiChangedBeforeParent" or "WmDpiChangedAfterParent")
      return "handles the Win32 DPI messages of a child window; NativeForms rescales a form's controls itself";
    if (name == Forms + "NativeWindow" && member.Name is "OnThreadException")
      return "gets the exceptions of the Win32 window procedure; NativeForms hands every one to Application.ThreadException";
    if (name is Forms + "CommonDialog" or Forms + "FileDialog" or Forms + "ColorDialog" or Forms + "FontDialog" && member.Name is "HookProc" or "OwnerWndProc")
      return "the Win32 hook procedure of a common dialog's window; a NativeForms dialog raises HelpRequest, FileOk and Apply itself";
    if (name is Forms + "FileDialog" or Forms + "ColorDialog" or Forms + "FontDialog" && member.Name is "Instance" or "Options")
      return "the module handle and the OFN_/CC_/CF_ flags of a Win32 common dialog structure; each backend builds its own dialog from the dialog's properties";
    if (name is Forms + "FileDialog" or Forms + "FontDialog" && member.Name is "EventFileOk" or "EventApply")
      return "the key of an event in Component.Events; a NativeForms dialog keeps FileOk and Apply as events of their own: subscribe to them, or override OnFileOk";
    if (name == Forms + "RichTextBox" && member.Name is "CreateRichEditOleCallback")
      return "the COM IRichEditOleCallback for OLE objects embedded in the text; NativeForms embeds no OLE objects";
    if (name == Forms + "RichTextBox" && member.Name is "OnImeChange")
      return "raises ImeChange, which only Rich Edit 1.0 sent; the import drops the event";
    if (name == Forms + "RichTextBox" && member.Name is "DrawToBitmap")
      return "hidden in WinForms because Rich Edit does not paint into a bitmap, so the call never drew the text";
    if (name == Forms + "Application" && member.Name is "OleRequired")
      return "COM OLE initialization of the UI thread; no backend needs it";
    if (name == Forms + "Message" && member is IMethodSymbol { Name: "GetLParam", Parameters: [{ Type.Name: "Type" }] })
      return "marshals the lParam into an object of a type named at run time (`Marshal.PtrToStructure(nint, Type)`), which trimming and NativeAOT cannot keep; read `LParam` as a pointer to the unmanaged structure instead (`*(T*)m.LParam`)";
    if (name == Forms + "TaskDialog" && member.Name is "ShowDialogAsync")
      return "the experimental asynchronous show (WFO5002); NativeForms shows a task dialog through ShowDialog";
    if (name == Forms + "TaskDialog" && member.Name is "Handle")
      return "the Win32 window handle of the dialog while it shows; the dialog the toolkit composes where the platform has none owns no such handle, and NativeForms changes a shown dialog through its page";
    if (name == Forms + "TaskDialogIcon" && member.Name is "IconHandle")
      return "the Win32 icon handle (HICON) of a custom icon; a NativeForms TaskDialogIcon carries an image that each backend turns into its own icon";
    if (name == "System.Drawing.Image" && member is IMethodSymbol { Name: "Dispose", Parameters: [_] })
      return "the protected half of the dispose pattern; Image has no constructor outside its assembly and Bitmap and Metafile are sealed, so no app can override or call it";
    if (GdiPlusMapping.IsDrawingType(name) && GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name)?.Note is { } scoped
        && scoped is not (GdiPlusMapping.NoCmyk or GdiPlusMapping.Win32Handles) && GdiPlusMapping.OutOfScopeNotes.Contains(scoped))
      return Plain(scoped);
    if (GdiPlusMapping.IsDrawingType(name) && GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name)?.Note is GdiPlusMapping.NoCmyk)
      return "CMYK output channels and ICC profiles; every backend draws 32-bit ARGB";
    if (GdiPlusMapping.IsDrawingType(name) && GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name)?.Note is GdiPlusMapping.ScreenDrawing)
      return "reversible drawing straight onto the screen outside any window; Wayland and macOS give no client the screen, so draw the rubber band on the control's own canvas";
    // The Internal handle members and SetNativeBrush are hidden from the reference pack, so the GDI+ table cannot list them.
    if (GdiPlusMapping.IsDrawingType(name) && (GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name) is { Note: GdiPlusMapping.Win32Handles }
        || member.Name is "FromHdcInternal" or "FromHwndInternal" or "ReleaseHdcInternal" or "SetNativeBrush"
        || name.StartsWith("System.Drawing.BufferedGraphics", StringComparison.Ordinal) && member is IMethodSymbol { Parameters: [{ Type.SpecialType: SpecialType.System_IntPtr }, ..] }))
      return "Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects";
    if (name is "System.Drawing.Printing.PageSettings" or "System.Drawing.Printing.PrinterSettings"
        && member.Name is "GetHdevmode" or "SetHdevmode" or "CopyToHdevmode" or "GetHdevnames" or "SetHdevnames")
      return "the Win32 DEVMODE and DEVNAMES blocks in global memory that a printer driver and COMDLG32 exchange; each backend builds its printer's settings from PrinterSettings and PageSettings";
    if (member.Name is "GetLifetimeService" or "InitializeLifetimeService" or "CreateObjRef")
      return "remoting, removed from .NET";
    if (GroupOf(name).Issue == 761 && IsRetiredRedeclaration(type, member))
      return RetiredOnStrips;
    if (StripOutOfScope(name, member.Name) is { } stripReason)
      return stripReason;
    if (MenuOutOfScope(name, member) is { } menuReason)
      return menuReason;

    return null;
  }
}
