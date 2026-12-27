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
    (Forms + "Control", "GetStyle", null, "`true` for the styles the canvas always has; any other is reported"),
    (Forms + "Control", "Invoke", "Invoke(Delegate, params object[])", "the generic overload, each argument cast to its parameter's type"),
    (Forms + "Control", "BeginInvoke", "BeginInvoke(Delegate, params object[])", "the generic overload, each argument cast to its parameter's type"),
    (Forms + "Control", "CreateGraphics", null, "the compatibility package's `Graphics` around the control's `ControlGraphics`"),
    (Forms + "KeyEventArgs", "Modifiers", null, "the modifier bits of `KeyData`"),
    (Forms + "KeyEventArgs", "KeyValue", null, "`(int)KeyCode`"),
    (Forms + "WebBrowserNavigatedEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "WebBrowserNavigatingEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "WebBrowserDocumentCompletedEventArgs", "Url", null, "a `Uri` of the address `WebView` passes"),
    (Forms + "DataGridView", "ColumnCount", null, "read: `Columns.Count`"),
    (Forms + "Cursors", "WaitCursor", null, "`Cursors.Wait`"),
    (Forms + "Cursors", "Default", null, "`Cursors.Arrow`"),
    (Forms + "ImageList", "ImageStream", null, "in `InitializeComponent`: the resource rewriter makes the stream the list's images"),
    (Forms + "ImageListStreamer", "*", TypeId, "the cast of the `ImageStream` resource in `InitializeComponent`, which goes with the stream the resource rewriter makes the list's images"),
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
    ("System.Drawing.Font", ".ctor", ".ctor(Font, FontStyle)", "`WithStyle`: a NativeForms font is immutable and derives a styled copy"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit)", "family, point size and style kept; the unit is dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit, byte)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(string, float, FontStyle, GraphicsUnit, byte, bool)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit)", "family, point size and style kept; the unit is dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit, byte)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Font", ".ctor", ".ctor(FontFamily, float, FontStyle, GraphicsUnit, byte, bool)", "family, point size and style kept; the unit and character set are dropped"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(int, int)", "in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height)`"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(string)", "the compatibility package's `Bitmaps.FromFile`: the loaded image"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(string, bool)", "the compatibility package's `Bitmaps.FromFile`; colour management is not applied"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Stream)", "the compatibility package's `Bitmaps.FromStream`: the loaded image"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Stream, bool)", "the compatibility package's `Bitmaps.FromStream`; colour management is not applied"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image)", "the compatibility package's off-screen `Bitmaps.Create(image)`"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image, Size)", "the compatibility package's off-screen `Bitmaps.Create(image, size)`, the image scaled"),
    ("System.Drawing.Bitmap", ".ctor", ".ctor(Image, int, int)", "the compatibility package's off-screen `Bitmaps.Create(image, width, height)`, the image scaled"),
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

  /// <summary>Why a whole type is out of scope, or <see langword="null"/>.</summary>
  private static string? OutOfScopeType(INamedTypeSymbol type) {
    var name = WinFormsApiUses.Key(type);
    var ns = type.ContainingNamespace.ToDisplayString();
    if (ns is "System.Windows.Forms.Design" or "System.Windows.Forms.ComponentModel.Com2Interop" or "System.Windows.Forms.PropertyGridInternal" or "System.Drawing.Design")
      return DesignTime;
    if (ns == "System.Drawing.Interop")
      return "Win32 interop structures for P/Invoke";
    if (name == Forms + "AxHost" || name.StartsWith(Forms + "AxHost.", StringComparison.Ordinal) || name is Forms + "WebBrowserSiteBase")
      return ActiveX;
    if (name == Forms + "CreateParams")
      return WindowClass;
    if (name is Forms + "Form.ControlCollection" or Forms + "MdiClient.ControlCollection" or Forms + "TabControl.ControlCollection" or Forms + "TabPage.TabPageControlCollection")
      return ChildCollection;
    if (name is Forms + "ColumnHeaderConverter" or Forms + "ListViewItemConverter" or Forms + "ListViewItemStateImageIndexConverter"
        or Forms + "TreeNodeConverter" or Forms + "TreeViewImageIndexConverter" or Forms + "TreeViewImageKeyConverter")
      return "a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor";
    if (name == Forms + "NativeWindow")
      return "Win32 window subclassing; a NativeForms control has no window procedure of its own to replace";

    return null;
  }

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

  private const string CellKindSettings = "a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them";

  /// <summary>The WinForms cell classes NativeForms hands out as views by the column's kind (#715).</summary>
  private static bool IsKindCell(string name) => name is Forms + "DataGridViewTextBoxCell" or Forms + "DataGridViewCheckBoxCell"
      or Forms + "DataGridViewComboBoxCell" or Forms + "DataGridViewButtonCell" or Forms + "DataGridViewLinkCell" or Forms + "DataGridViewImageCell";

  /// <summary>Why one member is out of scope, or <see langword="null"/>.</summary>
  private static string? OutOfScope(INamedTypeSymbol type, ISymbol member, string id) {
    var name = WinFormsApiUses.Key(type);
    if ((IsKindCell(name) || (name == Forms + "DataGridViewCell" && member.Name == "ValueType")) && member is IPropertySymbol && id.EndsWith("(set)", StringComparison.Ordinal))
      return CellKindSettings;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor, Parameters: [{ Type.Name: "SerializationInfo" }, { Type.Name: "StreamingContext" }] }
        || member is IMethodSymbol { Name: "GetObjectData" or "Serialize" or "Deserialize", Parameters: [{ Type.Name: "SerializationInfo" }, { Type.Name: "StreamingContext" }] })
      return Serialization;
    if (name == Forms + "TreeNode" && member.Name is "Handle" or "FromHandle")
      return "the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none";
    if (name == Forms + "Form" && FormOutOfScope(member.Name) is { } formReason)
      return formReason;
    if (member is IMethodSymbol { MethodKind: MethodKind.Constructor } && name is Forms + "Control.ControlCollection" or Forms + "TableLayoutControlCollection")
      return ChildCollection;
    if (member.Name == "CreateControlsInstance" && name.StartsWith(Forms, StringComparison.Ordinal))
      return ChildCollection;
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
    if (name == Forms + "TableLayoutPanel" && member.Name == "LayoutSettings")
      return "the designer's serialized grid of a localizable form; NativeForms keeps the grid in `ColumnCount`, `RowCount` and the styles, which the import writes out";
    if (name == Forms + "ImageList" && member.Name is "Handle" or "HandleCreated" or "RecreateHandle")
      return "the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend";
    if (name == Forms + "ListView" && member.Name is "RealizeProperties" or "UpdateExtendedStyles")
      return "copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties";
    if (name == Forms + "ListBox" && member.Name is "WmReflectCommand")
      return "the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself";
    if (name == Forms + "ListControl" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them";
    if (name == Forms + "TreeView" && member.Name is "GetItemRenderStyles")
      return "the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode";
    if (name is Forms + "ListBox" or Forms + "ComboBox" && member.Name is "AddItemsCore")
      return "obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items";
    if (name == Forms + "ListBox" && member.Name is "CreateItemCollection"
        || name == Forms + "ListBox.ObjectCollection" && member is IMethodSymbol { MethodKind: MethodKind.Constructor })
      return "a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`";
    if (name == Forms + "ImageListStreamer" && member.Name is "Dispose")
      return "a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images";
    if (name == Forms + "PaintEventArgs" && member is IMethodSymbol { Name: "Dispose", Parameters.Length: 1 })
      return "the disposer a derived arguments class overrides; NativeForms' PaintEventArgs is sealed and borrows its graphics, so `Dispose()` is all there is";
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
    if (GdiPlusMapping.IsDrawingType(name) && GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name)?.Note is GdiPlusMapping.NoCmyk or GdiPlusMapping.NoPalettes)
      return "CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB";
    // The Internal handle members and SetNativeBrush are hidden from the reference pack, so the GDI+ table cannot list them.
    if (GdiPlusMapping.IsDrawingType(name) && (GdiPlusMapping.Default.FindType(name)?.Members.FirstOrDefault(m => m.Source == member.Name) is { Note: GdiPlusMapping.Win32Handles }
        || member.Name is "FromHdcInternal" or "FromHwndInternal" or "ReleaseHdcInternal" or "SetNativeBrush"))
      return "Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects";
    if (member.Name is "GetLifetimeService" or "InitializeLifetimeService" or "CreateObjRef")
      return "remoting, removed from .NET";
    if (GroupOf(name).Issue == 761 && IsRetiredRedeclaration(type, member))
      return RetiredOnStrips;

    return null;
  }
}
