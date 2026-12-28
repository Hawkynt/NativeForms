# WinForms runtime API coverage

<!-- Generated from the WinForms reference assemblies, WinFormsMapping, GdiPlusMapping and the import corpus
     baselines by WinFormsMappingTests; do not edit. Regenerate with NATIVEFORMS_REGENERATE_DOCS=1. -->

What becomes of every public and protected member of `System.Windows.Forms` and of the `System.Drawing` types
WinForms code uses (#435), beyond what the designer sets ([the mapping](winforms-import.md)). The members are read
from `Microsoft.WindowsDesktop.App.Ref` 10.0.14 (`System.Windows.Forms`, `System.Windows.Forms.Primitives`,
`System.Drawing.Common`, `System.Drawing.Primitives`); an override counts for the member it overrides.

- **mapped**: converted code uses the member as it is, renamed or with a converted value, on the NativeForms
  counterpart of its type, from the compatibility package `Hawkynt.NativeForms.WinForms` or on its GDI+ shim. The
  counterpart has a member of the same kind and staticness and a fitting number of parameters; a property WinForms
  sets needs a setter, so a read-only one has a second row for its assignments;
- **rewritten**: the importer writes other code for it: a translation rule, a rewritten call, an override that
  runs from the event, or nothing where nothing is lost;
- **out of scope**: deliberately not carried over, for the reason given;
- **missing**: not carried over yet; converted code keeps it under `#if WINFORMS_ORIGINAL`. Each missing member
  belongs to a group, and each group to the issue that closes it.

*Uses* are call sites in the import corpus (`tests/import-corpus`): every name, constructor, indexer, operator,
override and interface implementation in a converted sample's sources that binds to the member, counted per sample
in its baseline (48 samples counted). A test keeps the statuses from getting worse
(`WinFormsApiCoverage.baseline`).

## Summary

| Status | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| mapped | 1,088 | 10,386 | 115,005 |
| rewritten | 8 | 665 | 2,439 |
| out of scope | 148 | 1,546 | 127 |
| missing | 43 | 265 | 0 |
| **all** | 1,287 | 12,862 | 117,571 |

The rewritten uses include 18 of properties that are not mapped, read to call a method a mapping row rewrites (`DataGrid.TableStyles.Add`).

## Build first

Up to 50 missing members (or types), the ones the corpus uses most first.

| Member | Uses | Samples | Group | Why |
| --- | ---: | ---: | --- | --- |

## Missing groups

| Group | Issue | Types | Members | Uses |
| --- | --- | ---: | ---: | ---: |
| GDI+ drawing, imaging and fonts | #768 | 53 | 265 | 0 |

## Out of scope

| Reason | Types | Members | Uses |
| --- | ---: | ---: | ---: |
| Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back. | 10 | 387 | 0 |
| design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md) | 31 | 155 | 58 |
| ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls | 13 | 116 | 2 |
| reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project | 6 | 64 | 0 |
| a protected member of a cell or row: these are views of sealed kinds, so nothing derives from them; custom drawing goes through `CellPainting`/`RowPrePaint`, custom editors through `IDataGridViewEditingControl` | 0 | 48 | 0 |
| Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects | 0 | 40 | 22 |
| rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value` | 0 | 36 | 2 |
| Indexed colour palettes have no counterpart: every image is 32-bit ARGB. | 4 | 27 | 0 |
| the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing` | 0 | 31 | 0 |
| an internal of a derived grid: the NativeForms grid handles its keys in `OnKeyDown`, paints in `OnPaint`, and keeps selection and the current cell behind `CurrentCell`, `Selected` and `ClearSelection` | 0 | 27 | 0 |
| per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle` | 2 | 23 | 0 |
| Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows. | 1 | 21 | 1 |
| the drop-down's own popup window as a Control; a NativeForms `ToolStripDropDown` is a component whose popup the menu engine opens on each backend, so window shape, layering, focus and keyboard events belong to that popup, and keys reach the items through `ProcessCmdKey`, `ProcessDialogKey` and `ProcessMnemonic` | 0 | 20 | 0 |
| the table style is folded into the grid at import, so no table style exists at run time to raise, override or test this | 0 | 20 | 0 |
| a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them | 0 | 19 | 0 |
| hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply | 0 | 19 | 0 |
| the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over | 1 | 17 | 0 |
| Win32 interop structures for P/Invoke | 2 | 15 | 0 |
| a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own | 3 | 13 | 0 |
| A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own. | 3 | 12 | 5 |
| Win32 window class and style bits; each backend creates its own native widgets | 1 | 14 | 16 |
| cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report | 3 | 12 | 0 |
| the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`) | 1 | 14 | 2 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor | 6 | 8 | 0 |
| the Visual Studio designer's test whether to write a setting; the import writes what `InitializeComponent` sets, and the NativeForms designer writes what differs from the default itself | 0 | 14 | 0 |
| A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves. | 6 | 6 | 0 |
| The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it. | 3 | 9 | 10 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor | 6 | 6 | 0 |
| a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it | 4 | 7 | 0 |
| CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB | 0 | 10 | 0 |
| DataGridView is one table: the table style that applies is folded into the grid at import, so the grid holds no table styles to add, remove or look up | 1 | 9 | 0 |
| Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget | 2 | 8 | 0 |
| a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values | 0 | 10 | 0 |
| the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing` | 1 | 9 | 0 |
| No public member takes a StringUnit: text is measured and drawn in pixels. | 1 | 8 | 0 |
| Win32 message preprocessing; a NativeForms control gets its input as events from the backend (WndProc sees only the synthesized input messages): handle KeyDown, KeyPress and the mouse events, or override ProcessCmdKey, IsInputKey and ProcessDialogKey | 1 | 8 | 0 |
| no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers | 2 | 7 | 0 |
| the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments) | 0 | 9 | 0 |
| Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set. | 1 | 7 | 0 |
| a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName` | 0 | 8 | 0 |
| GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state. | 1 | 6 | 0 |
| binary serialization, obsolete in .NET (SYSLIB0051) | 0 | 7 | 0 |
| no public WinForms member takes or returns it: a leftover of WinForms' internals | 2 | 5 | 0 |
| the Win32 DEVMODE and DEVNAMES blocks in global memory that a printer driver and COMDLG32 exchange; each backend builds its printer's settings from PrinterSettings and PageSettings | 0 | 7 | 0 |
| read-only in WinForms too, where both throw `NotSupportedException`; `ClearSelection` and the `Selected` setters change the selection | 0 | 6 | 0 |
| the column header element of the removed .NET Framework `DataGrid`; the grid converts to `DataGridView`, which publishes its column headers itself | 1 | 5 | 0 |
| the result of `TreeView.GetItemRenderStyles`, the Win32 custom-draw hook, which is out of scope: set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode | 1 | 5 | 0 |
| the untyped base of the column and row style collections, which NativeForms types per axis: reach the styles through `ColumnStyles` (`TableLayoutStyleCollection<ColumnStyle>`) or `RowStyles` | 1 | 5 | 0 |
| navigation to related rows, which DataGridView does not do: it shows one table | 0 | 5 | 0 |
| no public WinForms member raises or takes it: the arguments of the month calendar's internal bolding request; set BoldedDates, AnnuallyBoldedDates and MonthlyBoldedDates | 2 | 3 | 0 |
| the measuring helpers of a custom-painted cell; code measures with `TextRenderer.MeasureText` | 0 | 5 | 0 |
| the module handle and the OFN_/CC_/CF_ flags of a Win32 common dialog structure; each backend builds its own dialog from the dialog's properties | 0 | 5 | 0 |
| the raiser of the change event of a setting the import drops or moves onto the caption label; nothing calls it | 0 | 5 | 0 |
| a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles | 2 | 2 | 0 |
| a bare Control has no native widget and no drawing of its own in NativeForms: derive from OwnerDrawnControl to paint one, or use a Panel to hold children | 0 | 4 | 0 |
| documented by WinForms as not used: no public member takes or returns it | 1 | 3 | 0 |
| no public WinForms member raises or takes it: the arguments of the up-down's internal button event; a derived spinner overrides UpButton and DownButton | 2 | 2 | 0 |
| raises a handler kept under a key of the component's EventHandlerList; WinForms' own keys are private, so only a derived control's events go through it, and NativeForms events have no such keys: raise yours from OnKeyDown, OnMouseDown, OnPaint or OnDragDrop | 0 | 4 | 0 |
| the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember | 0 | 4 | 0 |
| the edit box a DataGridTextBoxColumn hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out | 1 | 3 | 0 |
| the per-control Win32 IME mode; the platform's input method handles text entry, and the import drops ImeMode | 0 | 4 | 0 |
| the toolkit creates, re-creates and destroys the native peer itself when a property needs it; react in OnHandleCreated and OnHandleDestroyed | 0 | 4 | 0 |
| a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged` | 0 | 3 | 0 |
| a table style made from a binding context's `CurrencyManager`, or DataGrid's default one; the import folds the designer's table style into the grid, whose own settings are the default | 0 | 3 | 0 |
| a trace switch of the .NET Framework grid's own column editing, for debugging WinForms itself | 1 | 2 | 0 |
| looks an item up by its Win32 menu handle, or by its shortcut passed as a handle value; look for the `ShortcutKeys` in `Items` or `DropDownItems` | 0 | 3 | 0 |
| reversible drawing straight onto the screen outside any window; Wayland and macOS give no client the screen, so draw the rubber band on the control's own canvas | 0 | 3 | 0 |
| the Win32 cursor handle (HCURSOR); each backend makes its own native cursor from a `Cursor`'s shape or pixels | 0 | 3 | 0 |
| the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend | 0 | 3 | 0 |
| the Win32 menu handle (HMENU) and item id; the menu strip, the context menu strip and the menu item have none, each backend builds its own menus | 0 | 3 | 0 |
| the `<windows.forms>` section of a .NET Framework app.config, read through System.Configuration; NativeForms reads no configuration file, so set what it held (the JIT debugging switch) in code | 1 | 2 | 0 |
| the control's Win32 window procedure chain (`Control.WindowTarget`); a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages | 1 | 2 | 0 |
| the editing service DataGrid offers its column styles' hosted editors; DataGridView hosts its editors itself, and `BeginEdit` and `EndEdit` are the grid's | 1 | 2 | 0 |
| the experimental asynchronous show (WFO5002); NativeForms shows a task dialog through ShowDialog | 0 | 3 | 0 |
| the experimental asynchronous show (WFO5002); NativeForms shows through Show and ShowDialog | 0 | 3 | 0 |
| the line of `ControlPaint.DrawReversibleFrame`: reversible drawing straight onto the screen outside any window, which Wayland and macOS give no client; draw the rubber band on the control's own canvas | 1 | 2 | 0 |
| the native menu of the removed MainMenu; the import turns it into a MenuStrip, which merges through ToolStripManager and raises MenuActivate and MenuDeactivate | 0 | 3 | 0 |
| the top-left corner header holds no value or style in NativeForms: it paints from the theme | 1 | 2 | 0 |
| DataGridView, the successor, reports no divider either: a point on a divider is in its header, and the grid resizes the band itself | 0 | 2 | 0 |
| Icons inside executables and DLLs are Win32 resources; IImage.ExtractAssociatedIcon gives a file's own icon on every platform. | 0 | 2 | 1 |
| NeedsAttention: the raiser of an event NativeForms renames or drops (see its mapping row); the importer relays an override only from a same-named event, so code subscribes to the event instead | 0 | 2 | 0 |
| Win32 shortcut preprocessing of a menu's items; each item's `ShortcutKeys` runs it, and a form or control overrides `ProcessCmdKey` for keys of its own | 0 | 2 | 0 |
| a NativeForms column is no component: it has no site and is never disposed; the designer tracks columns itself | 0 | 2 | 0 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes a control's cursor as the `Cursors` member it names | 1 | 1 | 0 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes margins as `new Margins(left, right, top, bottom)`, without TypeDescriptor | 1 | 1 | 0 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes Padding itself, without TypeDescriptor | 1 | 1 | 0 |
| a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes a binding as the `DataBindings.Add` call it is (#716) | 1 | 1 | 0 |
| a collection factory of a derived grid; the grid's `Columns` and `Rows` are its own and are not replaced | 0 | 2 | 0 |
| builds the table styles of a list's properties through `TypeDescriptor`; DataGridView makes its columns from its `DataSource` (`AutoGenerateColumns`) | 1 | 1 | 0 |
| character preprocessing before KeyPress; NativeForms preprocesses keys (ProcessCmdKey, IsInputKey, ProcessDialogKey) and hands every character to the focused control's KeyPress, mnemonics coming from Alt with the key | 0 | 2 | 0 |
| copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties | 0 | 2 | 0 |
| creates a bare Win32 window from a class name and styles; a NativeForms window follows the handle of a control, which the toolkit creates and destroys | 0 | 2 | 0 |
| handles the Win32 DPI messages of a child window; NativeForms rescales a form's controls itself | 0 | 2 | 0 |
| how the editor a DataGrid column style hosts tells the column that typing started; DataGridView hosts its editors itself, and its `CellBeginEdit` and `EditingControlShowing` report the start of an edit | 1 | 1 | 0 |
| not virtual: a subclass calls it to raise the event, which the NativeForms grid raises only itself, from the mouse (`RowHeaderMouseClick`) and its scrolling (`Scroll`) | 0 | 2 | 0 |
| obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items | 0 | 2 | 0 |
| rows and cells are views the grid makes, so no derived row or cell supplies its own element: the grid's `DataGridViewAccessibleObject` makes them, and `AccessibilityObject` hands out the one in its tree | 0 | 2 | 0 |
| the .NET 1.x font scaling; the import translates AutoScaleBaseSize to AutoScaleDimensions | 0 | 2 | 0 |
| the Win32 hook procedure of a common dialog's window; a NativeForms dialog raises HelpRequest, FileOk and Apply itself | 0 | 2 | 0 |
| the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none | 0 | 2 | 0 |
| the Windows shell's asynchronous drop of virtual files (IDataObjectAsyncCapability), run off the UI thread; every NativeForms backend hands a drop over on the UI thread through DragDrop | 1 | 1 | 0 |
| the caption is a Label of its own and there are no parent rows, so no point of the grid is on either | 0 | 2 | 0 |
| the constructor of an abstract base: ColumnStyle and RowStyle are the styles to create, a subclass of LayoutEngine the engine, and a container hands out its settings | 0 | 2 | 0 |
| the control's Win32 window procedure chain; a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages | 0 | 2 | 0 |
| the element of a drop-down window; a NativeForms `ToolStripDropDown` is a component the menu engine shows, not a control, so there is no element of its own to derive from, and its items publish `ToolStripItem.ToolStripItemAccessibleObject`s | 1 | 1 | 0 |
| the element of a native combo box's Win32 child window (its edit or list box), made from the child's handle; the platform's own combo box widget publishes its parts itself | 1 | 1 | 0 |
| the handler of the .NET Framework grid's own scroll bars; NativeForms paints its scroll bars and raises `Scroll` | 0 | 2 | 0 |
| the importer types these handlers' arguments as `EventArgs`: NativeForms raises a mode change without the previous mode, which a handler keeps itself | 0 | 2 | 0 |
| the key of an event in Component.Events; a NativeForms dialog keeps FileOk and Apply as events of their own: subscribe to them, or override OnFileOk | 0 | 2 | 0 |
| the paint clip is the grid's: a handler narrows its drawing through `e.Graphics` | 0 | 2 | 0 |
| the top-left corner header holds no value or style in NativeForms and has no element: it paints from the theme | 1 | 1 | 0 |
| wraps the system's standard MSAA object of a Win32 window handle; a NativeForms element answers every query itself, on each platform, and a native widget publishes its own | 0 | 2 | 0 |
| A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH) has no counterpart: each backend owns its native objects. | 1 | 0 | 8 |
| COM OLE initialization of the UI thread; no backend needs it | 0 | 1 | 0 |
| NeedsAttention: a two-argument raiser; the importer relays only a one-argument `OnX(e)` override from its event, so code subscribes to `DataError` instead | 0 | 1 | 0 |
| NeedsAttention: a two-argument raiser; the importer relays only a one-argument `OnX(e)` override from its event, so code subscribes to `RowStateChanged` instead | 0 | 1 | 0 |
| WM_PRINT, a native window painting itself into a device context; an owner-drawn NativeForms control paints into any graphics through DrawTo | 0 | 1 | 0 |
| a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images | 0 | 1 | 0 |
| a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them | 0 | 1 | 0 |
| a bare ScrollableControl is a Panel, which scrolls; a project's class deriving from it derives from Panel and calls that constructor | 0 | 1 | 0 |
| a manifest resource found through a type's assembly, which is reflection; read the resource as a stream and pass it to `new Cursor(stream)` | 0 | 1 | 0 |
| a menu creates its item collection itself; add, insert and remove items through `Items` or `DropDownItems` | 0 | 1 | 0 |
| a split container makes its two panels itself; reach them through `Panel1` and `Panel2` | 0 | 1 | 0 |
| a status strip creates its item collection itself; add, insert and remove labels through `Items` | 0 | 1 | 0 |
| a tool strip creates its item collection itself; add, insert and remove items through `Items` | 0 | 1 | 0 |
| an array of an element type known only at run time, which NativeAOT cannot create; override `GetItems()` | 0 | 1 | 0 |
| an empty collection of no use: Application.OpenForms is the collection of open forms | 0 | 1 | 0 |
| an item's parent is the strip whose `Items` hold it; NativeForms moves an item by adding it to the other strip's `Items`, which takes it out of the old one | 0 | 1 | 0 |
| an unset alignment is `null` in NativeForms: a style's `Alignment` is a `ContentAlignment?` that inherits while it holds no value | 0 | 1 | 0 |
| filters the properties TypeDescriptor reflects by their attributes; NativeForms rows come from IGridEditable without reflection, so filter them with RowFilter | 0 | 1 | 0 |
| gets the exceptions of the Win32 window procedure; NativeForms hands every one to Application.ThreadException | 0 | 1 | 0 |
| marshals the lParam into an object of a type named at run time (`Marshal.PtrToStructure(nint, Type)`), which trimming and NativeAOT cannot keep; read `LParam` as a pointer to the unmanaged structure instead (`*(T*)m.LParam`) | 0 | 1 | 0 |
| obsolete in WinForms and always false; right-to-left painting follows RightToLeft and RightToLeftLayout | 0 | 1 | 0 |
| partial-trust (Code Access Security) windows; .NET runs no partially trusted code | 0 | 1 | 0 |
| raises ImeChange, which only Rich Edit 1.0 sent; the import drops the event | 0 | 1 | 0 |
| raises ImeModeChanged, which NativeForms has no per-control IME mode to raise | 0 | 1 | 0 |
| raises RegionChanged, which the import drops: the compatibility package's Region raises no change event | 0 | 1 | 0 |
| raises StyleChanged, which the import drops: NativeForms has no ControlStyles to change | 0 | 1 | 0 |
| re-reads the stacking from the native windows; in NativeForms the order of Controls is the stacking and the toolkit restacks the widgets from it (BringToFront, SendToBack, SetChildIndex), so there is nothing to re-read | 0 | 1 | 0 |
| rescales a GDI+ bitmap in place for the monitor's DPI; NativeForms keeps images at their size and each backend scales them when it draws | 0 | 1 | 0 |
| rows are never shared in NativeForms, so none is unshared: a row is a view of its item | 0 | 1 | 0 |
| the .NET Framework 1 scaling hook, obsolete in WinForms; override ScaleControl | 0 | 1 | 0 |
| the .NET Framework 1 switch hiding a control from accessibility clients; every NativeForms control exposes its AccessibleObject | 0 | 1 | 0 |
| the ActiveX hosting base of `WebBrowser`, ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls: `WebBrowser` maps to `WebView`, which has the control members listed here | 1 | 0 | 0 |
| the COM IRichEditOleCallback for OLE objects embedded in the text; NativeForms embeds no OLE objects | 0 | 1 | 0 |
| the COM rename notification of the Visual Studio designer's component change service; a NativeForms grid shows objects that describe themselves through IGridEditable | 0 | 1 | 0 |
| the TypeDescriptor property behind the item, which needs reflection; a NativeForms row reads and writes its value through Get and Set | 0 | 1 | 0 |
| the Visual Studio designer's ISite of a parent; NativeForms controls have no designer site, and the NativeForms designer hosts real controls | 0 | 1 | 0 |
| the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself | 0 | 1 | 0 |
| the Win32 WM_GETDPISCALEDSIZE hook; each backend sizes the window for a new display scale itself | 0 | 1 | 0 |
| the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode | 0 | 1 | 0 |
| the Win32 icon handle (HICON) of a custom icon; a NativeForms TaskDialogIcon carries an image that each backend turns into its own icon | 0 | 1 | 0 |
| the Win32 window handle of the dialog while it shows; the dialog the toolkit composes where the platform has none owns no such handle, and NativeForms changes a shown dialog through its page | 0 | 1 | 0 |
| the `CurrencyManager` of the bound list in the form's `BindingContext`; DataGridView binds its `DataSource` itself, and its position is `SelectedRowIndex` | 0 | 1 | 0 |
| the constructor of WinForms' abstract item class, which only the grid derives from; a NativeForms row is made with PropertyGridRow's constructor or the grid's AddRow | 0 | 1 | 0 |
| the constructor of the abstract base of HScrollProperties and VScrollProperties, the only bars there are; construct one of those | 0 | 1 | 0 |
| the constructor of the abstract base of custom column styles; the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing` | 0 | 1 | 0 |
| the constructor of the abstract base; a project's menu derives from `MainMenu`, `ContextMenu` or `MenuItem`, which convert | 0 | 1 | 0 |
| the delimiter DataGrid puts between the cells it copies; DataGridView copies tab-separated text (`ClipboardCopyMode`) | 0 | 1 | 0 |
| the edit box the column hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out | 0 | 1 | 0 |
| the hook WinForms' container scaling calls for the minimum and maximum size; NativeForms scales a whole form at once, its MinimumSize and MaximumSize with it | 0 | 1 | 0 |
| the hosted ProgressBar control; NativeForms' strip progress item paints its gauge itself and hosts none, so set `Value`, `Minimum`, `Maximum`, `Step` and `Style` on the item | 0 | 1 | 0 |
| the picture of the Property Pages toolbar button, which WinForms shows only for a COM object with property pages; the NativeForms toolbar has the two sort buttons | 0 | 1 | 0 |
| the raiser of a subclass's own collection; the grid's `Columns` raise `CollectionChanged` themselves | 0 | 1 | 0 |
| the renderer of WinForms' toolbar, which is a ToolStrip; the NativeForms grid paints its toolbar itself in the platform's theme: flatten it with DrawFlatToolbar, picture its buttons with SortByCategoryImage and SortByPropertyImage | 0 | 1 | 0 |
| the row list behind WinForms' collection; NativeForms keeps the rows' items in `Items` | 0 | 1 | 0 |
| the shared base of `Control.ControlCollection` and `ToolStripItemCollection`, which NativeForms keeps as two separate collections: declare the variable as either, whose members are all mapped | 1 | 0 | 0 |
| the tab control creates its `TabPages` itself, so add, insert and remove pages through it | 0 | 1 | 0 |
| the table raises CellPaint with arguments of its own, which code reads but does not create | 0 | 1 | 0 |

## By type

Each type with its status and counterpart; under it the members that are not mapped, grouped by what becomes of
them, then the mapped ones. A number in parentheses is the uses; where every member shares one status, only the
used ones are named.

### System.Drawing

#### `Bitmap` (652)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5):

- `.ctor(Type, string)`, `.ctor(int, int, int, PixelFormat, nint)`, `ApplyEffect(Effect, Rectangle)`, `ConvertFormat(PixelFormat)`, `ConvertFormat(PixelFormat, DitherType, PaletteType, ColorPalette, float)`: `Drawing.IImage` has no such member

Out of scope (5):

- `FromHicon(nint)`, `FromResource(nint, string)`, `GetHbitmap()`, `GetHbitmap(Color)`, `GetHicon()` (1): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (12):

- `MakeTransparent()`: as a statement on an assignable bitmap: `bitmap = bitmap.MadeTransparent()`, the package's copy keyed on the bottom-left pixel
- `MakeTransparent(Color)`: as a statement on an assignable bitmap: `bitmap = bitmap.MadeTransparent(color)`, the package's keyed copy
- `.ctor(int, int)` (23): in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height)`
- `.ctor(int, int, PixelFormat)` (2): in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height, format)`, 32-bit whatever the format
- `.ctor(int, int, Graphics)` (1): in drawing code: the compatibility package's off-screen `Bitmaps.Create(width, height, graphics)`, at 96 DPI as every surface
- `.ctor(string)` (12): the compatibility package's `Bitmaps.FromFile`: the loaded image
- `.ctor(string, bool)`: the compatibility package's `Bitmaps.FromFile`; colour management is not applied
- `.ctor(Stream)` (2): the compatibility package's `Bitmaps.FromStream`: the loaded image
- `.ctor(Stream, bool)`: the compatibility package's `Bitmaps.FromStream`; colour management is not applied
- `.ctor(Image)` (8): the compatibility package's off-screen `Bitmaps.Create(image)`
- `.ctor(Image, Size)` (1): the compatibility package's off-screen `Bitmaps.Create(image, size)`, the image scaled
- `.ctor(Image, int, int)`: the compatibility package's off-screen `Bitmaps.Create(image, width, height)`, the image scaled

Mapped (8): `Clone(Rectangle, PixelFormat)`, `Clone(RectangleF, PixelFormat)`, `GetPixel(int, int)` (23), `LockBits(Rectangle, ImageLockMode, PixelFormat)` (6), `LockBits(Rectangle, ImageLockMode, PixelFormat, BitmapData)`, `SetPixel(int, int, Color)` (4), `SetResolution(float, float)`, `UnlockBits(BitmapData)` (6)

#### `BitmapSuffixInSameAssemblyAttribute`

out of scope: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

Out of scope (1):

- `.ctor()`: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

#### `BitmapSuffixInSatelliteAssemblyAttribute`

out of scope: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

Out of scope (1):

- `.ctor()`: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

#### `Brush` (90)

mapped: → `WinForms.Drawing.Brush`

Out of scope (1):

- `SetNativeBrush(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (4): `.ctor()`, `Clone()`, `Dispose()` (24), `Dispose(bool)`

#### `Brushes` (60)

mapped: → `WinForms.Drawing.Brushes`

Mapped (141): every member; used: `Black` (13), `Blue` (7), `Brown` (4), `BurlyWood` (1), `Crimson` (1), `DodgerBlue` (1), `ForestGreen` (1), `Gray` (4), `Green` (5), `Magenta` (2), `Maroon` (3), `Navy` (1), `Orange` (1), `Pink` (1), `Purple` (1), `Red` (8), `RoyalBlue` (1), `White` (4), `Yellow` (1)

#### `BufferedGraphics` (1)

mapped: → `WinForms.Drawing.BufferedGraphics`

Out of scope (1):

- `Render(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (4): `Dispose()` (2), `Graphics` (1), `Render()` (8), `Render(Graphics)`

#### `BufferedGraphicsContext` (1)

mapped: → `WinForms.Drawing.BufferedGraphicsContext`

Out of scope (1):

- `Allocate(nint, Rectangle)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (5): `.ctor()`, `Allocate(Graphics, Rectangle)` (1), `Dispose()`, `Invalidate()`, `MaximumBuffer` (1)

#### `BufferedGraphicsManager` (2)

mapped: → `WinForms.Drawing.BufferedGraphicsManager`

Mapped (1): every member; used: `Current` (2)

#### `CharacterRange`

mapped: → `WinForms.Drawing.CharacterRange`

Mapped (6): every member

#### `Color` (4,498)

mapped

Mapped (166): every member; used: `A` (16), `AliceBlue` (7), `Aqua` (1), `B` (26), `Black` (195), `Blue` (14), `CornflowerBlue` (1), `DarkBlue` (1), `DarkGray` (11), `DarkGreen` (9), `DarkKhaki` (4), `DarkOrange` (1), `DarkRed` (4), `DarkSeaGreen` (1), `DarkTurquoise` (1), `DimGray` (3), `DodgerBlue` (10), `Empty` (35), `Equals(Color)` (3), `Firebrick` (1), `ForestGreen` (7), `FromArgb(int)` (13), `FromArgb(int, Color)` (55), `FromArgb(int, int, int)` (621), `FromArgb(int, int, int, int)` (1,416), `FromKnownColor(KnownColor)` (1), `FromName(string)` (76), `Fuchsia` (3), `G` (26), `Gainsboro` (26), `Gold` (14), `Goldenrod` (1), `Gray` (39), `Green` (7), `IndianRed` (3), `Indigo` (1), `IsEmpty` (9), `IsKnownColor` (1), `IsSystemColor` (1), `Khaki` (2), `LightBlue` (3), `LightGray` (4), `LightPink` (1), `LightSkyBlue` (3), `LightSteelBlue` (3), `Lime` (3), `LimeGreen` (6), `Magenta` (55), `Maroon` (5), `MediumPurple` (2), `MidnightBlue` (1), `Name` (2), `Navy` (3), `OldLace` (50), `Orange` (4), `OrangeRed` (10), `PaleGoldenrod` (4), `PaleGreen` (1), `PaleTurquoise` (1), `PaleVioletRed` (1), `Pink` (1), `PowderBlue` (1), `Purple` (1), `R` (26), `Red` (44), `SeaGreen` (1), `Silver` (18), `SkyBlue` (1), `SlateGray` (1), `Tan` (1), `Teal` (9), `ToArgb()` (46), `Tomato` (1), `Transparent` (514), `White` (426), `WhiteSmoke` (67), `Yellow` (2), `op_Equality(Color, Color)` (17), `op_Inequality(Color, Color)` (13)

#### `ColorTranslator` (499)

mapped

Mapped (6): every member; used: `FromHtml(string)` (493), `ToHtml(Color)` (2), `ToWin32(Color)` (4)

#### `ContentAlignment` (992)

mapped: → `Drawing.ContentAlignment`

Mapped (9): every member; used: `BottomCenter` (2), `BottomLeft` (6), `BottomRight` (1), `MiddleCenter` (30), `MiddleLeft` (242), `MiddleRight` (638), `TopCenter` (8), `TopLeft` (15), `TopRight` (44)

#### `CopyPixelOperation`

out of scope: Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.

Out of scope (17):

- `Blackness`, `CaptureBlt`, `DestinationInvert`, `MergeCopy`, `MergePaint`, `NoMirrorBitmap`, `NotSourceCopy`, `NotSourceErase`, `PatCopy`, `PatInvert`, `PatPaint`, `SourceAnd`, `SourceCopy`, `SourceErase`, `SourceInvert`, `SourcePaint`, `Whiteness`: Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.

#### `Font` (1,337)

mapped: → `Drawing.Font`

Out of scope (11):

- `FromHdc(nint)`, `FromHfont(nint)`, `FromLogFont(in LOGFONT)`, `FromLogFont(in LOGFONT, nint)`, `FromLogFont(object)` (1), `FromLogFont(object, nint)`, `ToHfont()` (2), `ToLogFont(object)` (1), `ToLogFont(object, Graphics)`, `ToLogFont(out LOGFONT)`, `ToLogFont(out LOGFONT, Graphics)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (7):

- `.ctor(Font, FontStyle)` (26): `WithStyle`: a NativeForms font is immutable and derives a styled copy
- `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte)`, `.ctor(FontFamily, float, FontStyle, GraphicsUnit, byte, bool)`, `.ctor(string, float, FontStyle, GraphicsUnit, byte)` (510), `.ctor(string, float, FontStyle, GraphicsUnit, byte, bool)` (1): family, point size and style kept; the unit and character set are dropped
- `.ctor(FontFamily, float, FontStyle, GraphicsUnit)` (1), `.ctor(string, float, FontStyle, GraphicsUnit)` (12): family, point size and style kept; the unit is dropped

Mapped (27): `.ctor(FontFamily, float)` (21), `.ctor(FontFamily, float, FontStyle)` (3), `.ctor(FontFamily, float, GraphicsUnit)`, `.ctor(string, float)` (130), `.ctor(string, float, FontStyle)` (538), `.ctor(string, float, GraphicsUnit)`, `Bold` (3), `Clone()` (1), `Dispose()` (9), `FontFamily` (13), `GdiCharSet` (1), `GdiVerticalFont` (1), `GetHeight()`, `GetHeight(Graphics)`, `GetHeight(float)`, `Height` (54), `IsSystemFont`, `Italic` (3), `Name` (6), `OriginalFontName`, `Size` (6), `SizeInPoints` (6), `Strikeout` (3), `Style` (4), `SystemFontName`, `Underline` (3), `Unit` (1)

#### `FontConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `FontConverter.FontNameConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `FontConverter.FontUnitConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `FontFamily` (21)

mapped: → `WinForms.Drawing.FontFamily`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3):

- `GetCellAscent(FontStyle)`, `GetCellDescent(FontStyle)`: The backends measure a line, not the ascent and descent of a face.
- `.ctor(string, FontCollection)`: `WinForms.Drawing.FontFamily` has no such member

Out of scope (2):

- `Families` (5), `GetFamilies(Graphics)`: The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

Mapped (11): `.ctor(GenericFontFamilies)`, `.ctor(string)`, `Dispose()`, `GenericMonospace` (6), `GenericSansSerif` (3), `GenericSerif`, `GetEmHeight(FontStyle)`, `GetLineSpacing(FontStyle)`, `GetName(int)`, `IsStyleAvailable(FontStyle)` (1), `Name` (6)

#### `FontStyle` (1,185)

mapped: → `Drawing.FontStyle`

Mapped (5): every member; used: `Bold` (603), `Italic` (18), `Regular` (519), `Strikeout` (5), `Underline` (12)

#### `Graphics` (276)

mapped: → `WinForms.Drawing.Graphics`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `MeasureStringInternal(ReadOnlySpan<char>, Font, RectangleF, StringFormat, out int, out int)`: not in the GDI+ table

Out of scope (54):

- `GetHalftonePalette()`: CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB
- `CopyFromScreen(Point, Point, Size)`, `CopyFromScreen(Point, Point, Size, CopyPixelOperation)`, `CopyFromScreen(int, int, int, int, Size)` (1), `CopyFromScreen(int, int, int, int, Size, CopyPixelOperation)`: Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.
- `DrawCachedBitmap(CachedBitmap, int, int)`, `GetContextInfo()`, `GetContextInfo(out PointF)`, `GetContextInfo(out PointF, out Region)`: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.
- `AddMetafileComment(byte[])`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, PointF[], RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Point[], Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, Rectangle, Rectangle, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint)`, `EnumerateMetafile(Metafile, RectangleF, RectangleF, GraphicsUnit, Graphics.EnumerateMetafileProc, nint, ImageAttributes)`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.
- `FromHdc(nint)`, `FromHdc(nint, nint)`, `FromHdcInternal(nint)`, `FromHwndInternal(nint)`, `GetHdc()` (3), `ReleaseHdc()`, `ReleaseHdc(nint)` (3), `ReleaseHdcInternal(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (242): `BeginContainer()`, `BeginContainer(Rectangle, Rectangle, GraphicsUnit)`, `BeginContainer(RectangleF, RectangleF, GraphicsUnit)`, `Clear(Color)` (22), `Clip` (1), `ClipBounds` (2), `CompositingMode`, `CompositingQuality`, `Dispose()` (8), `DpiX` (13), `DpiY` (6), `DrawArc(Pen, Rectangle, float, float)` (2), `DrawArc(Pen, RectangleF, float, float)` (1), `DrawArc(Pen, float, float, float, float, float, float)`, `DrawArc(Pen, int, int, int, int, int, int)`, `DrawBezier(Pen, Point, Point, Point, Point)`, `DrawBezier(Pen, PointF, PointF, PointF, PointF)`, `DrawBezier(Pen, float, float, float, float, float, float, float, float)`, `DrawBeziers(Pen, params PointF[])`, `DrawBeziers(Pen, params Point[])`, `DrawBeziers(Pen, params ReadOnlySpan<Point>)`, `DrawBeziers(Pen, params ReadOnlySpan<PointF>)`, `DrawClosedCurve(Pen, PointF[], float, FillMode)`, `DrawClosedCurve(Pen, Point[], float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<Point>, float, FillMode)`, `DrawClosedCurve(Pen, ReadOnlySpan<PointF>, float, FillMode)`, `DrawClosedCurve(Pen, params PointF[])`, `DrawClosedCurve(Pen, params Point[])`, `DrawClosedCurve(Pen, params ReadOnlySpan<Point>)`, `DrawClosedCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawCurve(Pen, PointF[], float)`, `DrawCurve(Pen, PointF[], int, int)`, `DrawCurve(Pen, PointF[], int, int, float)`, `DrawCurve(Pen, Point[], float)`, `DrawCurve(Pen, Point[], int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, float)`, `DrawCurve(Pen, ReadOnlySpan<Point>, int, int, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, float)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int)`, `DrawCurve(Pen, ReadOnlySpan<PointF>, int, int, float)`, `DrawCurve(Pen, params PointF[])`, `DrawCurve(Pen, params Point[])` (2), `DrawCurve(Pen, params ReadOnlySpan<Point>)`, `DrawCurve(Pen, params ReadOnlySpan<PointF>)`, `DrawEllipse(Pen, Rectangle)` (2), `DrawEllipse(Pen, RectangleF)`, `DrawEllipse(Pen, float, float, float, float)`, `DrawEllipse(Pen, int, int, int, int)` (1), `DrawIcon(Icon, Rectangle)` (14), `DrawIcon(Icon, int, int)`, `DrawIconUnstretched(Icon, Rectangle)`, `DrawImage(Image, Effect)`, `DrawImage(Image, Effect, RectangleF, Matrix, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Point)` (1), `DrawImage(Image, PointF)`, `DrawImage(Image, PointF[])`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, PointF[], RectangleF, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Point[])` (2), `DrawImage(Image, Point[], Rectangle, GraphicsUnit)` (1), `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes)` (2), `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Point[], Rectangle, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, int)`, `DrawImage(Image, Rectangle)` (6), `DrawImage(Image, Rectangle, Rectangle, GraphicsUnit)` (1), `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, float, float, float, float, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes)` (18), `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort)`, `DrawImage(Image, Rectangle, int, int, int, int, GraphicsUnit, ImageAttributes, Graphics.DrawImageAbort, nint)`, `DrawImage(Image, RectangleF)` (1), `DrawImage(Image, RectangleF, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float)`, `DrawImage(Image, float, float, RectangleF, GraphicsUnit)`, `DrawImage(Image, float, float, float, float)`, `DrawImage(Image, int, int)` (7), `DrawImage(Image, int, int, Rectangle, GraphicsUnit)`, `DrawImage(Image, int, int, int, int)`, `DrawImageUnscaled(Image, Point)` (9), `DrawImageUnscaled(Image, Rectangle)`, `DrawImageUnscaled(Image, int, int)` (21), `DrawImageUnscaled(Image, int, int, int, int)`, `DrawImageUnscaledAndClipped(Image, Rectangle)` (1), `DrawLine(Pen, Point, Point)` (23), `DrawLine(Pen, PointF, PointF)` (16), `DrawLine(Pen, float, float, float, float)` (2), `DrawLine(Pen, int, int, int, int)` (100), `DrawLines(Pen, params PointF[])` (14), `DrawLines(Pen, params Point[])` (9), `DrawLines(Pen, params ReadOnlySpan<Point>)`, `DrawLines(Pen, params ReadOnlySpan<PointF>)`, `DrawPath(Pen, GraphicsPath)` (16), `DrawPie(Pen, Rectangle, float, float)`, `DrawPie(Pen, RectangleF, float, float)`, `DrawPie(Pen, float, float, float, float, float, float)`, `DrawPie(Pen, int, int, int, int, int, int)`, `DrawPolygon(Pen, params PointF[])` (2), `DrawPolygon(Pen, params Point[])`, `DrawPolygon(Pen, params ReadOnlySpan<Point>)`, `DrawPolygon(Pen, params ReadOnlySpan<PointF>)`, `DrawRectangle(Pen, Rectangle)` (38), `DrawRectangle(Pen, RectangleF)`, `DrawRectangle(Pen, float, float, float, float)` (1), `DrawRectangle(Pen, int, int, int, int)` (9), `DrawRectangles(Pen, params ReadOnlySpan<Rectangle>)`, `DrawRectangles(Pen, params ReadOnlySpan<RectangleF>)`, `DrawRectangles(Pen, params RectangleF[])`, `DrawRectangles(Pen, params Rectangle[])`, `DrawRoundedRectangle(Pen, Rectangle, Size)`, `DrawRoundedRectangle(Pen, RectangleF, SizeF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, PointF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF)`, `DrawString(ReadOnlySpan<char>, Font, Brush, RectangleF, StringFormat)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float)`, `DrawString(ReadOnlySpan<char>, Font, Brush, float, float, StringFormat)`, `DrawString(string, Font, Brush, PointF)` (24), `DrawString(string, Font, Brush, PointF, StringFormat)`, `DrawString(string, Font, Brush, RectangleF)` (3), `DrawString(string, Font, Brush, RectangleF, StringFormat)` (42), `DrawString(string, Font, Brush, float, float)` (8), `DrawString(string, Font, Brush, float, float, StringFormat)` (4), `EndContainer(GraphicsContainer)`, `ExcludeClip(Rectangle)`, `ExcludeClip(Region)`, `FillClosedCurve(Brush, PointF[], FillMode)`, `FillClosedCurve(Brush, PointF[], FillMode, float)`, `FillClosedCurve(Brush, Point[], FillMode)`, `FillClosedCurve(Brush, Point[], FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<Point>, FillMode, float)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillClosedCurve(Brush, ReadOnlySpan<PointF>, FillMode, float)`, `FillClosedCurve(Brush, params PointF[])`, `FillClosedCurve(Brush, params Point[])`, `FillClosedCurve(Brush, params ReadOnlySpan<Point>)`, `FillClosedCurve(Brush, params ReadOnlySpan<PointF>)`, `FillEllipse(Brush, Rectangle)` (7), `FillEllipse(Brush, RectangleF)` (1), `FillEllipse(Brush, float, float, float, float)`, `FillEllipse(Brush, int, int, int, int)` (4), `FillPath(Brush, GraphicsPath)` (28), `FillPie(Brush, Rectangle, float, float)`, `FillPie(Brush, RectangleF, float, float)`, `FillPie(Brush, float, float, float, float, float, float)`, `FillPie(Brush, int, int, int, int, int, int)`, `FillPolygon(Brush, PointF[], FillMode)` (1), `FillPolygon(Brush, Point[])` (1), `FillPolygon(Brush, Point[], FillMode)`, `FillPolygon(Brush, ReadOnlySpan<Point>, FillMode)`, `FillPolygon(Brush, ReadOnlySpan<PointF>, FillMode)`, `FillPolygon(Brush, params PointF[])` (5), `FillPolygon(Brush, params ReadOnlySpan<Point>)`, `FillPolygon(Brush, params ReadOnlySpan<PointF>)`, `FillRectangle(Brush, Rectangle)` (127), `FillRectangle(Brush, RectangleF)` (7), `FillRectangle(Brush, float, float, float, float)`, `FillRectangle(Brush, int, int, int, int)` (33), `FillRectangles(Brush, params ReadOnlySpan<Rectangle>)`, `FillRectangles(Brush, params ReadOnlySpan<RectangleF>)`, `FillRectangles(Brush, params RectangleF[])`, `FillRectangles(Brush, params Rectangle[])` (4), `FillRegion(Brush, Region)`, `FillRoundedRectangle(Brush, Rectangle, Size)`, `FillRoundedRectangle(Brush, RectangleF, SizeF)`, `Flush()` (1), `Flush(FlushIntention)`, `FromHwnd(nint)` (11), `FromImage(Image)` (25), `GetNearestColor(Color)`, `InterpolationMode`, `IntersectClip(Rectangle)`, `IntersectClip(RectangleF)`, `IntersectClip(Region)`, `IsClipEmpty`, `IsVisible(Point)`, `IsVisible(PointF)`, `IsVisible(Rectangle)`, `IsVisible(RectangleF)`, `IsVisible(float, float)`, `IsVisible(float, float, float, float)`, `IsVisible(int, int)`, `IsVisible(int, int, int, int)`, `IsVisibleClipEmpty`, `MeasureCharacterRanges(ReadOnlySpan<char>, Font, RectangleF, StringFormat)`, `MeasureCharacterRanges(string, Font, RectangleF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font)`, `MeasureString(ReadOnlySpan<char>, Font, PointF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat)`, `MeasureString(ReadOnlySpan<char>, Font, SizeF, StringFormat, out int, out int)`, `MeasureString(ReadOnlySpan<char>, Font, int)`, `MeasureString(ReadOnlySpan<char>, Font, int, StringFormat)`, `MeasureString(string, Font)` (32), `MeasureString(string, Font, PointF, StringFormat)`, `MeasureString(string, Font, SizeF)` (1), `MeasureString(string, Font, SizeF, StringFormat)`, `MeasureString(string, Font, SizeF, StringFormat, out int, out int)` (2), `MeasureString(string, Font, int)`, `MeasureString(string, Font, int, StringFormat)`, `MultiplyTransform(Matrix)` (6), `MultiplyTransform(Matrix, MatrixOrder)`, `PageScale`, `PageUnit` (6), `PixelOffsetMode`, `RenderingOrigin`, `ResetClip()` (1), `ResetTransform()` (9), `Restore(GraphicsState)` (3), `RotateTransform(float)` (5), `RotateTransform(float, MatrixOrder)`, `Save()` (3), `ScaleTransform(float, float)` (5), `ScaleTransform(float, float, MatrixOrder)`, `SetClip(Graphics)`, `SetClip(Graphics, CombineMode)`, `SetClip(GraphicsPath)`, `SetClip(GraphicsPath, CombineMode)`, `SetClip(Rectangle)` (14), `SetClip(Rectangle, CombineMode)`, `SetClip(RectangleF)`, `SetClip(RectangleF, CombineMode)`, `SetClip(Region, CombineMode)`, `SmoothingMode` (42), `TextContrast`, `TextRenderingHint` (15), `Transform` (25), `TransformElements`, `TransformPoints(CoordinateSpace, CoordinateSpace, params PointF[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params Point[])`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<Point>)`, `TransformPoints(CoordinateSpace, CoordinateSpace, params ReadOnlySpan<PointF>)`, `TranslateClip(float, float)`, `TranslateClip(int, int)`, `TranslateTransform(float, float)` (5), `TranslateTransform(float, float, MatrixOrder)`, `VisibleClipBounds` (2)

#### `Graphics.DrawImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `Graphics.EnumerateMetafileProc`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `GraphicsUnit` (555)

mapped: → `WinForms.Drawing.GraphicsUnit`

Mapped (7): every member; used: `Inch` (6), `Millimeter` (1), `Pixel` (24), `Point` (520), `World` (2)

#### `IDeviceContext` (8)

out of scope: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH) has no counterpart: each backend owns its native objects.

Out of scope (2):

- `GetHdc()` (2), `ReleaseHdc()` (2): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

#### `Icon` (55)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `.ctor(Type, string)`: `Drawing.IImage` has no such member

Out of scope (4):

- `ExtractIcon(string, int, bool)`, `ExtractIcon(string, int, int)` (1): Icons inside executables and DLLs are Win32 resources; IImage.ExtractAssociatedIcon gives a file's own icon on every platform.
- `FromHandle(nint)` (2), `Handle` (3): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (8):

- `.ctor(Icon, Size)`: the compatibility package's `Icons.Create(original, size)`: the icon scaled
- `.ctor(Icon, int, int)` (2): the compatibility package's `Icons.Create(original, width, height)`: the icon scaled
- `.ctor(string)` (2): the compatibility package's `Icons.FromFile(filename)`: the largest entry
- `.ctor(string, Size)`: the compatibility package's `Icons.FromFile(filename, size)`: the entry closest to the size
- `.ctor(string, int, int)`: the compatibility package's `Icons.FromFile(filename, width, height)`: the entry closest to the width
- `.ctor(Stream)` (1): the compatibility package's `Icons.FromStream(stream)`: the largest entry
- `.ctor(Stream, Size)`: the compatibility package's `Icons.FromStream(stream, size)`: the entry closest to the size
- `.ctor(Stream, int, int)`: the compatibility package's `Icons.FromStream(stream, width, height)`: the entry closest to the width

Mapped (8): `Clone()` (1), `Dispose()`, `ExtractAssociatedIcon(string)` (2), `Height`, `Save(Stream)`, `Size`, `ToBitmap()` (9), `Width`

#### `IconConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `Image` (192)

mapped: → `Drawing.IImage`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14):

- `Dispose(bool)`, `Flags`, `FrameDimensionsList`, `GetEncoderParameterList(Guid)`, `GetFrameCount(FrameDimension)`, `GetPropertyItem(int)`, `Palette`, `PropertyIdList`, `PropertyItems`, `RemovePropertyItem(int)`, `SaveAdd(EncoderParameters)`, `SaveAdd(Image, EncoderParameters)`, `SelectActiveFrame(FrameDimension, int)`, `SetPropertyItem(PropertyItem)`: `Drawing.IImage` has no such member

Out of scope (2):

- `FromHbitmap(nint)`, `FromHbitmap(nint, nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Rewritten (1):

- `RotateFlip(RotateFlipType)` (4): as a statement on an assignable image: `image = image.RotateFlipped(type)`, the package's turned copy

Mapped (27): `Clone()` (30), `Dispose()` (21), `FromFile(string)` (22), `FromFile(string, bool)`, `FromStream(Stream)`, `FromStream(Stream, bool)`, `FromStream(Stream, bool, bool)`, `GetBounds(ref GraphicsUnit)`, `GetPixelFormatSize(PixelFormat)`, `GetThumbnailImage(int, int, Image.GetThumbnailImageAbort, nint)`, `Height` (88), `HorizontalResolution`, `IsAlphaPixelFormat(PixelFormat)`, `IsCanonicalPixelFormat(PixelFormat)`, `IsExtendedPixelFormat(PixelFormat)`, `PhysicalDimension`, `PixelFormat`, `RawFormat`, `Save(Stream, ImageCodecInfo, EncoderParameters)`, `Save(Stream, ImageFormat)`, `Save(string)` (1), `Save(string, ImageCodecInfo, EncoderParameters)`, `Save(string, ImageFormat)` (3), `Size` (6), `Tag`, `VerticalResolution`, `Width` (119)

#### `Image.GetThumbnailImageAbort`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

#### `ImageAnimator` (3)

mapped: → `WinForms.Drawing.ImageAnimator`

Mapped (5): every member; used: `Animate(Image, EventHandler)` (1), `CanAnimate(Image)` (1), `UpdateFrames()` (1)

#### `ImageConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `ImageFormatConverter`

out of scope: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

Out of scope (1):

- `.ctor()`: A TypeDescriptor converter serves reflection-based property grids and designer serialization; NativeForms uses no reflection, and its designer and importer convert fonts, icons and images themselves.

#### `KnownColor` (23)

mapped

Mapped (175): every member; used: `Highlight` (1)

#### `Pen` (240)

mapped: → `WinForms.Drawing.Pen`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3):

- `CompoundArray`: No compound lines.
- `CustomEndCap`, `CustomStartCap`: No custom caps.

Mapped (30): `.ctor(Brush)`, `.ctor(Brush, float)` (2), `.ctor(Color)` (76), `.ctor(Color, float)` (39), `Alignment`, `Brush`, `Clone()`, `Color` (31), `DashCap`, `DashOffset` (1), `DashPattern` (9), `DashStyle` (29), `Dispose()` (8), `EndCap` (9), `LineJoin`, `MiterLimit`, `MultiplyTransform(Matrix)`, `MultiplyTransform(Matrix, MatrixOrder)`, `PenType`, `ResetTransform()`, `RotateTransform(float)`, `RotateTransform(float, MatrixOrder)`, `ScaleTransform(float, float)`, `ScaleTransform(float, float, MatrixOrder)`, `SetLineCap(LineCap, LineCap, DashCap)`, `StartCap` (2), `Transform`, `TranslateTransform(float, float)`, `TranslateTransform(float, float, MatrixOrder)`, `Width` (20)

#### `Pens` (8)

mapped: → `WinForms.Drawing.Pens`

Mapped (141): every member; used: `Black` (3), `Gray` (1), `Maroon` (1), `Red` (3)

#### `Point` (3,609)

mapped

Mapped (21): every member; used: `.ctor(int)` (1), `.ctor(int, int)` (3,274), `Empty` (23), `IsEmpty` (1), `Offset(int, int)` (39), `X` (297), `Y` (298), `op_Addition(Point, Size)` (2), `op_Equality(Point, Point)` (1), `op_Inequality(Point, Point)` (2)

#### `PointF` (189)

mapped

Mapped (20): every member; used: `.ctor(float, float)` (55), `Empty` (8), `X` (164), `Y` (161), `op_Subtraction(PointF, SizeF)` (1)

#### `Rectangle` (1,281)

mapped

Mapped (33): every member; used: `.ctor(Point, Size)` (63), `.ctor(int, int, int, int)` (315), `Bottom` (214), `Contains(Point)` (113), `Contains(Rectangle)` (16), `Contains(int, int)` (6), `Empty` (83), `FromLTRB(int, int, int, int)` (3), `Height` (601), `Inflate(Rectangle, int, int)` (1), `Inflate(int, int)` (11), `Intersect(Rectangle)` (24), `IntersectsWith(Rectangle)` (15), `IsEmpty` (18), `Left` (290), `Location` (68), `Offset(int, int)` (7), `Right` (291), `Round(RectangleF)` (1), `Size` (26), `Top` (313), `Width` (562), `X` (354), `Y` (301), `op_Equality(Rectangle, Rectangle)` (14), `op_Inequality(Rectangle, Rectangle)` (4)

#### `RectangleF` (76)

mapped

Mapped (35): every member; used: `.ctor(PointF, SizeF)` (8), `.ctor(float, float, float, float)` (14), `Bottom` (2), `Empty` (1), `Height` (68), `Inflate(float, float)` (2), `Left` (8), `Location` (3), `Right` (2), `Top` (7), `Width` (76), `X` (36), `Y` (37)

#### `Region` (21)

mapped: → `WinForms.Drawing.Region`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2):

- `GetRegionData()`: No native regions.
- `Equals(Region, Graphics)`: not in the GDI+ table

Out of scope (3):

- `FromHrgn(nint)`, `GetHrgn(Graphics)`, `ReleaseHrgn(nint)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (51): `.ctor()`, `.ctor(GraphicsPath)` (6), `.ctor(Rectangle)` (8), `.ctor(RectangleF)`, `.ctor(RegionData)`, `Clone()`, `Complement(GraphicsPath)`, `Complement(Rectangle)`, `Complement(RectangleF)`, `Complement(Region)`, `Dispose()` (7), `Exclude(GraphicsPath)`, `Exclude(Rectangle)` (1), `Exclude(RectangleF)`, `Exclude(Region)`, `GetBounds(Graphics)`, `GetRegionScans(Matrix)`, `Intersect(GraphicsPath)`, `Intersect(Rectangle)`, `Intersect(RectangleF)`, `Intersect(Region)`, `IsEmpty(Graphics)`, `IsInfinite(Graphics)`, `IsVisible(Point)`, `IsVisible(Point, Graphics)`, `IsVisible(PointF)`, `IsVisible(PointF, Graphics)`, `IsVisible(Rectangle)`, `IsVisible(Rectangle, Graphics)`, `IsVisible(RectangleF)`, `IsVisible(RectangleF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(float, float, float, float)`, `IsVisible(float, float, float, float, Graphics)`, `IsVisible(int, int, Graphics)`, `IsVisible(int, int, int, int)`, `IsVisible(int, int, int, int, Graphics)`, `MakeEmpty()`, `MakeInfinite()`, `Transform(Matrix)`, `Translate(float, float)`, `Translate(int, int)`, `Union(GraphicsPath)` (1), `Union(Rectangle)` (5), `Union(RectangleF)`, `Union(Region)`, `Xor(GraphicsPath)`, `Xor(Rectangle)`, `Xor(RectangleF)`, `Xor(Region)`

#### `RotateFlipType` (4)

mapped: → `WinForms.Drawing.RotateFlipType`

Mapped (16): every member; used: `Rotate270FlipNone` (1), `Rotate90FlipNone` (1), `RotateNoneFlipY` (2)

#### `Size` (4,010)

mapped

Mapped (24): every member; used: `.ctor(int, int)` (3,923), `Height` (103), `Width` (137), `op_Inequality(Size, Size)` (1)

#### `SizeF` (201)

mapped

Mapped (24): every member; used: `.ctor(float, float)` (164), `Height` (35), `ToSize()` (1), `Width` (41), `op_Inequality(SizeF, SizeF)` (1)

#### `SolidBrush` (373)

mapped: → `WinForms.Drawing.SolidBrush`

Mapped (2): every member; used: `.ctor(Color)` (217), `Color` (17)

#### `StockIconId` (3)

mapped: → `WinForms.Drawing.StockIconId`

Mapped (93): every member; used: `DesktopPC` (2), `Shield` (1)

#### `StockIconOptions` (1)

mapped: → `WinForms.Drawing.StockIconOptions`

Mapped (5): every member; used: `SmallIcon` (1)

#### `StringAlignment` (145)

mapped: → `WinForms.Drawing.StringAlignment`

Mapped (3): every member; used: `Center` (79), `Far` (15), `Near` (34)

#### `StringDigitSubstitute`

out of scope: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.

Out of scope (4):

- `National`, `None`, `Traditional`, `User`: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.

#### `StringFormat` (94)

mapped: → `WinForms.Drawing.StringFormat`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2):

- `GetTabStops(out float)`, `SetTabStops(float, float[])`: Tabs are drawn as the platform draws them.

Out of scope (3):

- `DigitSubstitutionLanguage`, `DigitSubstitutionMethod`, `SetDigitSubstitution(int, StringDigitSubstitute)`: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.

Mapped (14): `.ctor()` (42), `.ctor(StringFormat)` (1), `.ctor(StringFormatFlags)` (2), `.ctor(StringFormatFlags, int)`, `Alignment` (45), `Clone()`, `Dispose()` (4), `FormatFlags` (33), `GenericDefault` (1), `GenericTypographic` (4), `HotkeyPrefix`, `LineAlignment` (48), `SetMeasurableCharacterRanges(CharacterRange[])`, `Trimming` (19)

#### `StringFormatFlags` (39)

mapped: → `WinForms.Drawing.StringFormatFlags`

Mapped (9): every member; used: `DirectionRightToLeft` (13), `DirectionVertical` (5), `LineLimit` (5), `MeasureTrailingSpaces` (1), `NoWrap` (15)

#### `StringTrimming` (19)

mapped: → `WinForms.Drawing.StringTrimming`

Mapped (6): every member; used: `EllipsisCharacter` (13), `None` (6)

#### `StringUnit`

out of scope: No public member takes a StringUnit: text is measured and drawn in pixels.

Out of scope (8):

- `Display`, `Document`, `Em`, `Inch`, `Millimeter`, `Pixel`, `Point`, `World`: No public member takes a StringUnit: text is measured and drawn in pixels.

#### `SystemBrushes` (3)

mapped: → `WinForms.Drawing.SystemBrushes`

Mapped (34): every member; used: `Control` (2), `FromSystemColor(Color)` (1)

#### `SystemColors` (284)

mapped: → `WinForms.Drawing.SystemColors`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1):

- `UseAlternativeColorSet`: Dark mode follows the NativeForms theme.

Mapped (33): `ActiveBorder`, `ActiveCaption` (5), `ActiveCaptionText` (4), `AppWorkspace`, `ButtonFace` (1), `ButtonHighlight`, `ButtonShadow`, `Control` (69), `ControlDark`, `ControlDarkDark` (11), `ControlLight` (22), `ControlLightLight` (7), `ControlText` (8), `Desktop`, `GradientActiveCaption` (3), `GradientInactiveCaption` (3), `GrayText` (1), `Highlight` (8), `HighlightText` (3), `HotTrack`, `InactiveBorder` (1), `InactiveCaption` (3), `InactiveCaptionText` (3), `Info` (2), `InfoText` (1), `Menu`, `MenuBar`, `MenuHighlight`, `MenuText`, `ScrollBar` (1), `Window` (64), `WindowFrame`, `WindowText` (59)

#### `SystemFonts` (7)

mapped: → `WinForms.Drawing.SystemFonts`

Mapped (9): every member; used: `IconTitleFont` (2), `MenuFont` (2), `MessageBoxFont` (1)

#### `SystemIcons` (6)

mapped: → `Drawing.SystemIcons`

Mapped (12): every member; used: `Application` (2), `GetStockIcon(StockIconId, StockIconOptions)` (3), `Shield` (1)

#### `SystemPens` (22)

mapped: → `WinForms.Drawing.SystemPens`

Mapped (34): every member; used: `ActiveCaptionText` (1), `ControlDark` (4), `ControlDarkDark` (5), `ControlLightLight` (2), `ControlText` (2), `GrayText` (8)

#### `TextureBrush` (3)

mapped: → `WinForms.Drawing.TextureBrush`

Mapped (20): every member; used: `.ctor(Image)` (2)

#### `ToolboxBitmapAttribute`

out of scope: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

Out of scope (10):

- `.ctor(Type)` (2), `.ctor(Type, string)` (3), `.ctor(string)`, `Default`, `GetImage(Type)`, `GetImage(Type, bool)`, `GetImage(Type, string, bool)`, `GetImage(object)`, `GetImage(object, bool)`, `GetImageFromResource(Type, string, bool)`: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

### System.Drawing.Design

#### `CategoryNameCollection`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `.ctor(CategoryNameCollection)`, `.ctor(string[])`, `Contains(string)`, `CopyTo(string[], int)`, `IndexOf(string)`, `this[int]`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IPropertyValueUIService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `AddPropertyValueUIHandler(PropertyValueUIHandler)`, `GetPropertyUIValueItems(ITypeDescriptorContext, PropertyDescriptor)`, `NotifyPropertyValueUIItemsChanged()`, `PropertyUIValueItemsChanged`, `RemovePropertyValueUIHandler(PropertyValueUIHandler)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PaintValueEventArgs`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor(ITypeDescriptorContext, object, Graphics, Rectangle)`, `Bounds`, `Context`, `Graphics`, `Value`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIHandler`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIItem`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor(Image, PropertyValueUIItemInvokeHandler, string)`, `Image`, `InvokeHandler`, `Reset()`, `ToolTip`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyValueUIItemInvokeHandler`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `UITypeEditor` (28)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (10):

- `.ctor()`, `EditValue(IServiceProvider, object)`, `EditValue(ITypeDescriptorContext, IServiceProvider, object)` (3), `GetEditStyle()`, `GetEditStyle(ITypeDescriptorContext)` (4), `GetPaintValueSupported()`, `GetPaintValueSupported(ITypeDescriptorContext)`, `IsDropDownResizable`, `PaintValue(PaintValueEventArgs)`, `PaintValue(object, Graphics, Rectangle)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `UITypeEditorEditStyle` (6)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `DropDown` (2), `Modal` (1), `None`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Drawing.Drawing2D

#### `AdjustableArrowCap`

missing: No custom caps.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6):

- `.ctor(float, float)`, `.ctor(float, float, bool)`, `Filled`, `Height`, `MiddleInset`, `Width`: No custom caps.

#### `Blend` (11)

mapped: → `WinForms.Drawing.Blend`

Mapped (4): every member; used: `.ctor(int)` (4), `Factors` (8), `Positions` (8)

#### `ColorBlend`

mapped: → `WinForms.Drawing.ColorBlend`

Mapped (4): every member

#### `CombineMode`

mapped: → `WinForms.Drawing.CombineMode`

Mapped (6): every member

#### `CompositingMode`

mapped: → `WinForms.Drawing.CompositingMode`

Mapped (2): every member

#### `CompositingQuality`

mapped: → `WinForms.Drawing.CompositingQuality`

Mapped (6): every member

#### `CoordinateSpace`

mapped: → `WinForms.Drawing.CoordinateSpace`

Mapped (3): every member

#### `CustomLineCap`

missing: No custom caps.; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (12):

- `.ctor(GraphicsPath, GraphicsPath)`, `.ctor(GraphicsPath, GraphicsPath, LineCap)`, `.ctor(GraphicsPath, GraphicsPath, LineCap, float)`, `BaseCap`, `BaseInset`, `Clone()`, `Dispose()`, `Dispose(bool)`, `GetStrokeCaps(out LineCap, out LineCap)`, `SetStrokeCaps(LineCap, LineCap)`, `StrokeJoin`, `WidthScale`: No custom caps.

#### `DashCap`

mapped: → `WinForms.Drawing.DashCap`

Mapped (3): every member

#### `DashStyle` (70)

mapped: → `Drawing.DashStyle`

Mapped (6): every member; used: `Custom` (9), `Dash` (8), `Dot` (6), `Solid` (41)

#### `FillMode` (1)

mapped: → `Drawing.FillMode`

Mapped (2): every member; used: `Winding` (1)

#### `FlushIntention`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `GraphicsContainer`

mapped: → `WinForms.Drawing.GraphicsContainer`

#### `GraphicsPath` (158)

mapped: → `WinForms.Drawing.GraphicsPath`; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14):

- `ClearMarkers()`, `SetMarkers()`: No markers.
- `Warp(PointF[], RectangleF)`, `Warp(PointF[], RectangleF, Matrix)`, `Warp(PointF[], RectangleF, Matrix, WarpMode)`, `Warp(PointF[], RectangleF, Matrix, WarpMode, float)`, `Warp(ReadOnlySpan<PointF>, RectangleF, Matrix, WarpMode, float)`: No warping.
- `Widen(Pen)`, `Widen(Pen, Matrix)`, `Widen(Pen, Matrix, float)`: No widening.
- `AddString(string, FontFamily, int, float, Point, StringFormat)`, `AddString(string, FontFamily, int, float, PointF, StringFormat)`, `AddString(string, FontFamily, int, float, Rectangle, StringFormat)`, `AddString(string, FontFamily, int, float, RectangleF, StringFormat)`: Text outlines have no counterpart.

Mapped (104): `.ctor()` (32), `.ctor(FillMode)`, `.ctor(PointF[], byte[])`, `.ctor(PointF[], byte[], FillMode)`, `.ctor(Point[], byte[])`, `.ctor(Point[], byte[], FillMode)`, `.ctor(ReadOnlySpan<Point>, ReadOnlySpan<byte>, FillMode)`, `.ctor(ReadOnlySpan<PointF>, ReadOnlySpan<byte>, FillMode)`, `AddArc(Rectangle, float, float)` (13), `AddArc(RectangleF, float, float)` (8), `AddArc(float, float, float, float, float, float)` (8), `AddArc(int, int, int, int, float, float)` (8), `AddBezier(Point, Point, Point, Point)`, `AddBezier(PointF, PointF, PointF, PointF)`, `AddBezier(float, float, float, float, float, float, float, float)`, `AddBezier(int, int, int, int, int, int, int, int)`, `AddBeziers(params PointF[])`, `AddBeziers(params Point[])`, `AddBeziers(params ReadOnlySpan<Point>)`, `AddBeziers(params ReadOnlySpan<PointF>)`, `AddClosedCurve(PointF[], float)`, `AddClosedCurve(Point[], float)`, `AddClosedCurve(ReadOnlySpan<Point>, float)`, `AddClosedCurve(ReadOnlySpan<PointF>, float)`, `AddClosedCurve(params PointF[])`, `AddClosedCurve(params Point[])`, `AddClosedCurve(params ReadOnlySpan<Point>)`, `AddClosedCurve(params ReadOnlySpan<PointF>)`, `AddCurve(PointF[], float)`, `AddCurve(PointF[], int, int, float)`, `AddCurve(Point[], float)`, `AddCurve(Point[], int, int, float)`, `AddCurve(ReadOnlySpan<Point>)`, `AddCurve(ReadOnlySpan<Point>, float)`, `AddCurve(ReadOnlySpan<PointF>, float)`, `AddCurve(params PointF[])`, `AddCurve(params Point[])`, `AddCurve(params ReadOnlySpan<PointF>)`, `AddEllipse(Rectangle)`, `AddEllipse(RectangleF)` (2), `AddEllipse(float, float, float, float)`, `AddEllipse(int, int, int, int)`, `AddLine(Point, Point)`, `AddLine(PointF, PointF)`, `AddLine(float, float, float, float)` (8), `AddLine(int, int, int, int)` (137), `AddLines(params PointF[])`, `AddLines(params Point[])` (3), `AddLines(params ReadOnlySpan<Point>)`, `AddLines(params ReadOnlySpan<PointF>)`, `AddPath(GraphicsPath, bool)` (8), `AddPie(Rectangle, float, float)`, `AddPie(float, float, float, float, float, float)`, `AddPie(int, int, int, int, float, float)`, `AddPolygon(params PointF[])` (2), `AddPolygon(params Point[])`, `AddPolygon(params ReadOnlySpan<Point>)`, `AddPolygon(params ReadOnlySpan<PointF>)`, `AddRectangle(Rectangle)` (14), `AddRectangle(RectangleF)` (1), `AddRectangles(params ReadOnlySpan<Rectangle>)`, `AddRectangles(params ReadOnlySpan<RectangleF>)`, `AddRectangles(params RectangleF[])`, `AddRectangles(params Rectangle[])`, `AddRoundedRectangle(Rectangle, Size)`, `AddRoundedRectangle(RectangleF, SizeF)`, `Clone()` (1), `CloseAllFigures()`, `CloseFigure()` (8), `Dispose()` (1), `FillMode`, `Flatten()`, `Flatten(Matrix)`, `Flatten(Matrix, float)`, `GetBounds()` (9), `GetBounds(Matrix)`, `GetBounds(Matrix, Pen)`, `GetLastPoint()`, `GetPathPoints(Span<PointF>)`, `GetPathTypes(Span<byte>)`, `IsOutlineVisible(Point, Pen)`, `IsOutlineVisible(Point, Pen, Graphics)`, `IsOutlineVisible(PointF, Pen)`, `IsOutlineVisible(PointF, Pen, Graphics)`, `IsOutlineVisible(float, float, Pen)`, `IsOutlineVisible(float, float, Pen, Graphics)`, `IsOutlineVisible(int, int, Pen)`, `IsOutlineVisible(int, int, Pen, Graphics)`, `IsVisible(Point)` (7), `IsVisible(Point, Graphics)`, `IsVisible(PointF)` (1), `IsVisible(PointF, Graphics)`, `IsVisible(float, float)`, `IsVisible(float, float, Graphics)`, `IsVisible(int, int)`, `IsVisible(int, int, Graphics)`, `PathData`, `PathPoints`, `PathTypes`, `PointCount`, `Reset()` (8), `Reverse()`, `StartFigure()`, `Transform(Matrix)` (3)

#### `GraphicsPathIterator`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15): every member

#### `GraphicsState` (3)

mapped: → `WinForms.Drawing.GraphicsState`

#### `HatchBrush` (3)

mapped: → `WinForms.Drawing.HatchBrush`

Mapped (5): every member; used: `.ctor(HatchStyle, Color, Color)` (2)

#### `HatchStyle` (2)

mapped: → `WinForms.Drawing.HatchStyle`

Mapped (56): every member; used: `DiagonalCross` (1), `OutlinedDiamond` (1)

#### `InterpolationMode`

mapped: → `WinForms.Drawing.InterpolationMode`

Mapped (9): every member

#### `LineCap` (8)

mapped: → `WinForms.Drawing.LineCap`

Mapped (11): every member; used: `ArrowAnchor` (5), `NoAnchor` (3)

#### `LineJoin`

mapped: → `WinForms.Drawing.LineJoin`

Mapped (4): every member

#### `LinearGradientBrush` (42)

mapped: → `WinForms.Drawing.LinearGradientBrush`

Mapped (28): every member; used: `.ctor(Point, Point, Color, Color)` (2), `.ctor(Rectangle, Color, Color, LinearGradientMode)` (14), `.ctor(Rectangle, Color, Color, float)` (6), `.ctor(RectangleF, Color, Color, LinearGradientMode)` (1), `Blend` (3)

#### `LinearGradientMode` (36)

mapped: → `WinForms.Drawing.LinearGradientMode`

Mapped (4): every member; used: `Horizontal` (3), `Vertical` (11)

#### `Matrix` (52)

mapped: → `WinForms.Drawing.Matrix`

Mapped (37): every member; used: `.ctor()` (17), `.ctor(Rectangle, params Point[])` (3), `Dispose()` (2), `Invert()` (1), `Multiply(Matrix)` (2), `Reset()` (5), `RotateAt(float, PointF)` (8), `Scale(float, float)` (7), `TransformPoints(params PointF[])` (5), `Translate(float, float)` (9)

#### `MatrixOrder`

mapped: → `WinForms.Drawing.MatrixOrder`

Mapped (2): every member

#### `PathData`

mapped: → `WinForms.Drawing.PathData`

Mapped (3): every member

#### `PathGradientBrush` (4)

mapped: → `WinForms.Drawing.PathGradientBrush`

Mapped (31): every member; used: `.ctor(GraphicsPath)` (2), `CenterColor` (2), `SurroundColors` (2)

#### `PathPointType`

mapped: → `WinForms.Drawing.PathPointType`

Mapped (8): every member

#### `PenAlignment`

mapped: → `WinForms.Drawing.PenAlignment`

Mapped (5): every member

#### `PenType`

mapped: → `WinForms.Drawing.PenType`

Mapped (5): every member

#### `PixelOffsetMode`

mapped: → `WinForms.Drawing.PixelOffsetMode`

Mapped (6): every member

#### `QualityMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `RegionData`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `SmoothingMode` (40)

mapped: → `WinForms.Drawing.SmoothingMode`

Mapped (6): every member; used: `AntiAlias` (16), `Default` (1), `HighQuality` (8), `HighSpeed` (1), `None` (12)

#### `WarpMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `WrapMode`

mapped: → `WinForms.Drawing.WrapMode`

Mapped (5): every member

### System.Drawing.Imaging

#### `BitmapData` (6)

mapped: → `WinForms.Drawing.BitmapData`

Mapped (7): every member; used: `Scan0` (6), `Stride` (6)

#### `CachedBitmap`

out of scope: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.

Out of scope (2):

- `.ctor(Bitmap, Graphics)`, `Dispose()`: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.

#### `ColorAdjustType` (3)

mapped: → `WinForms.Drawing.ColorAdjustType`

Mapped (7): every member; used: `Bitmap` (2), `Default` (1)

#### `ColorChannelFlag`

mapped: → `WinForms.Drawing.ColorChannelFlag`

Mapped (5): every member

#### `ColorMap` (19)

mapped: → `WinForms.Drawing.ColorMap`

Mapped (3): every member; used: `.ctor()` (8), `NewColor` (8), `OldColor` (8)

#### `ColorMapType`

mapped: → `WinForms.Drawing.ColorMapType`

Mapped (2): every member

#### `ColorMatrix`

mapped: → `WinForms.Drawing.ColorMatrix`

Mapped (29): every member

#### `ColorMatrixFlag`

mapped: → `WinForms.Drawing.ColorMatrixFlag`

Mapped (3): every member

#### `ColorMode`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ColorPalette`

out of scope: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

Out of scope (5):

- `.ctor(PaletteType)`, `.ctor(params Color[])`, `CreateOptimalPalette(int, bool, Bitmap)`, `Entries`, `Flags`: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

#### `DitherType`

out of scope: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

Out of scope (10):

- `DualSpiral4x4`, `DualSpiral8x8`, `ErrorDiffusion`, `None`, `Ordered16x16`, `Ordered4x4`, `Ordered8x8`, `Solid`, `Spiral4x4`, `Spiral8x8`: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

#### `EmfPlusRecordType`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (253):

- `BeginContainer`, `BeginContainerNoParams`, `Clear`, `Comment`, `DrawArc`, `DrawBeziers`, `DrawClosedCurve`, `DrawCurve`, `DrawDriverString`, `DrawEllipse`, `DrawImage`, `DrawImagePoints`, `DrawLines`, `DrawPath`, `DrawPie`, `DrawRects`, `DrawString`, `EmfAbortPath`, `EmfAlphaBlend`, `EmfAngleArc`, `EmfArcTo`, `EmfBeginPath`, `EmfBitBlt`, `EmfChord`, `EmfCloseFigure`, `EmfColorCorrectPalette`, `EmfColorMatchToTargetW`, `EmfCreateBrushIndirect`, `EmfCreateColorSpace`, `EmfCreateColorSpaceW`, `EmfCreateDibPatternBrushPt`, `EmfCreateMonoBrush`, `EmfCreatePalette`, `EmfCreatePen`, `EmfDeleteColorSpace`, `EmfDeleteObject`, `EmfDrawEscape`, `EmfEllipse`, `EmfEndPath`, `EmfEof`, `EmfExcludeClipRect`, `EmfExtCreateFontIndirect`, `EmfExtCreatePen`, `EmfExtEscape`, `EmfExtFloodFill`, `EmfExtSelectClipRgn`, `EmfExtTextOutA`, `EmfExtTextOutW`, `EmfFillPath`, `EmfFillRgn`, `EmfFlattenPath`, `EmfForceUfiMapping`, `EmfFrameRgn`, `EmfGdiComment`, `EmfGlsBoundedRecord`, `EmfGlsRecord`, `EmfGradientFill`, `EmfHeader`, `EmfIntersectClipRect`, `EmfInvertRgn`, `EmfLineTo`, `EmfMaskBlt`, `EmfMax`, `EmfMin`, `EmfModifyWorldTransform`, `EmfMoveToEx`, `EmfNamedEscpae`, `EmfOffsetClipRgn`, `EmfPaintRgn`, `EmfPie`, `EmfPixelFormat`, `EmfPlgBlt`, `EmfPlusRecordBase`, `EmfPolyBezier`, `EmfPolyBezier16`, `EmfPolyBezierTo`, `EmfPolyBezierTo16`, `EmfPolyDraw`, `EmfPolyDraw16`, `EmfPolyLineTo`, `EmfPolyPolygon`, `EmfPolyPolygon16`, `EmfPolyPolyline`, `EmfPolyPolyline16`, `EmfPolyTextOutA`, `EmfPolyTextOutW`, `EmfPolygon`, `EmfPolygon16`, `EmfPolyline`, `EmfPolyline16`, `EmfPolylineTo16`, `EmfRealizePalette`, `EmfRectangle`, `EmfReserved069`, `EmfReserved117`, `EmfResizePalette`, `EmfRestoreDC`, `EmfRoundArc`, `EmfRoundRect`, `EmfSaveDC`, `EmfScaleViewportExtEx`, `EmfScaleWindowExtEx`, `EmfSelectClipPath`, `EmfSelectObject`, `EmfSelectPalette`, `EmfSetArcDirection`, `EmfSetBkColor`, `EmfSetBkMode`, `EmfSetBrushOrgEx`, `EmfSetColorAdjustment`, `EmfSetColorSpace`, `EmfSetDIBitsToDevice`, `EmfSetIcmMode`, `EmfSetIcmProfileA`, `EmfSetIcmProfileW`, `EmfSetLayout`, `EmfSetLinkedUfis`, `EmfSetMapMode`, `EmfSetMapperFlags`, `EmfSetMetaRgn`, `EmfSetMiterLimit`, `EmfSetPaletteEntries`, `EmfSetPixelV`, `EmfSetPolyFillMode`, `EmfSetROP2`, `EmfSetStretchBltMode`, `EmfSetTextAlign`, `EmfSetTextColor`, `EmfSetTextJustification`, `EmfSetViewportExtEx`, `EmfSetViewportOrgEx`, `EmfSetWindowExtEx`, `EmfSetWindowOrgEx`, `EmfSetWorldTransform`, `EmfSmallTextOut`, `EmfStartDoc`, `EmfStretchBlt`, `EmfStretchDIBits`, `EmfStrokeAndFillPath`, `EmfStrokePath`, `EmfTransparentBlt`, `EmfWidenPath`, `EndContainer`, `EndOfFile`, `FillClosedCurve`, `FillEllipse`, `FillPath`, `FillPie`, `FillPolygon`, `FillRects`, `FillRegion`, `GetDC`, `Header`, `Invalid`, `Max`, `Min`, `MultiFormatEnd`, `MultiFormatSection`, `MultiFormatStart`, `MultiplyWorldTransform`, `Object`, `OffsetClip`, `ResetClip`, `ResetWorldTransform`, `Restore`, `RotateWorldTransform`, `Save`, `ScaleWorldTransform`, `SetAntiAliasMode`, `SetClipPath`, `SetClipRect`, `SetClipRegion`, `SetCompositingMode`, `SetCompositingQuality`, `SetInterpolationMode`, `SetPageTransform`, `SetPixelOffsetMode`, `SetRenderingOrigin`, `SetTextContrast`, `SetTextRenderingHint`, `SetWorldTransform`, `Total`, `TranslateWorldTransform`, `WmfAnimatePalette`, `WmfArc`, `WmfBitBlt`, `WmfChord`, `WmfCreateBrushIndirect`, `WmfCreateFontIndirect`, `WmfCreatePalette`, `WmfCreatePatternBrush`, `WmfCreatePenIndirect`, `WmfCreateRegion`, `WmfDeleteObject`, `WmfDibBitBlt`, `WmfDibCreatePatternBrush`, `WmfDibStretchBlt`, `WmfEllipse`, `WmfEscape`, `WmfExcludeClipRect`, `WmfExtFloodFill`, `WmfExtTextOut`, `WmfFillRegion`, `WmfFloodFill`, `WmfFrameRegion`, `WmfIntersectClipRect`, `WmfInvertRegion`, `WmfLineTo`, `WmfMoveTo`, `WmfOffsetCilpRgn`, `WmfOffsetViewportOrg`, `WmfOffsetWindowOrg`, `WmfPaintRegion`, `WmfPatBlt`, `WmfPie`, `WmfPolyPolygon`, `WmfPolygon`, `WmfPolyline`, `WmfRealizePalette`, `WmfRecordBase`, `WmfRectangle`, `WmfResizePalette`, `WmfRestoreDC`, `WmfRoundRect`, `WmfSaveDC`, `WmfScaleViewportExt`, `WmfScaleWindowExt`, `WmfSelectClipRegion`, `WmfSelectObject`, `WmfSelectPalette`, `WmfSetBkColor`, `WmfSetBkMode`, `WmfSetDibToDev`, `WmfSetLayout`, `WmfSetMapMode`, `WmfSetMapperFlags`, `WmfSetPalEntries`, `WmfSetPixel`, `WmfSetPolyFillMode`, `WmfSetROP2`, `WmfSetRelAbs`, `WmfSetStretchBltMode`, `WmfSetTextAlign`, `WmfSetTextCharExtra`, `WmfSetTextColor`, `WmfSetTextJustification`, `WmfSetViewportExt`, `WmfSetViewportOrg`, `WmfSetWindowExt`, `WmfSetWindowOrg`, `WmfStretchBlt`, `WmfStretchDib`, `WmfTextOut`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `EmfType`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (3):

- `EmfOnly`, `EmfPlusDual`, `EmfPlusOnly`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `Encoder`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (15): every member

#### `EncoderParameter`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (22): every member

#### `EncoderParameterValueType`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `EncoderParameters`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `EncoderValue`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (24): every member

#### `FrameDimension`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (5): every member

#### `ImageAttributes` (36)

mapped: → `WinForms.Drawing.ImageAttributes`

Out of scope (9):

- `ClearOutputChannel()`, `ClearOutputChannel(ColorAdjustType)`, `ClearOutputChannelColorProfile()`, `ClearOutputChannelColorProfile(ColorAdjustType)`, `GetAdjustedPalette(ColorPalette, ColorAdjustType)`, `SetOutputChannel(ColorChannelFlag)`, `SetOutputChannel(ColorChannelFlag, ColorAdjustType)`, `SetOutputChannelColorProfile(string)`, `SetOutputChannelColorProfile(string, ColorAdjustType)`: CMYK output channels, ICC profiles and indexed palettes; every backend draws 32-bit ARGB

Mapped (42): `.ctor()` (17), `ClearBrushRemapTable()`, `ClearColorKey()`, `ClearColorKey(ColorAdjustType)`, `ClearColorMatrix()`, `ClearColorMatrix(ColorAdjustType)`, `ClearGamma()`, `ClearGamma(ColorAdjustType)`, `ClearNoOp()`, `ClearNoOp(ColorAdjustType)`, `ClearRemapTable()`, `ClearRemapTable(ColorAdjustType)`, `ClearThreshold()`, `ClearThreshold(ColorAdjustType)`, `Clone()`, `Dispose()` (2), `SetBrushRemapTable(params ColorMap[])`, `SetBrushRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetBrushRemapTable(params ReadOnlySpan<ColorMap>)`, `SetColorKey(Color, Color)`, `SetColorKey(Color, Color, ColorAdjustType)` (3), `SetColorMatrices(ColorMatrix, ColorMatrix)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag)`, `SetColorMatrices(ColorMatrix, ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetColorMatrix(ColorMatrix)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag)`, `SetColorMatrix(ColorMatrix, ColorMatrixFlag, ColorAdjustType)`, `SetGamma(float)`, `SetGamma(float, ColorAdjustType)`, `SetNoOp()`, `SetNoOp(ColorAdjustType)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(ColorAdjustType, params ReadOnlySpan<ColorMap>)`, `SetRemapTable(ColorMap[], ColorAdjustType)`, `SetRemapTable(params ColorMap[])` (6), `SetRemapTable(params ReadOnlySpan<(Color OldColor, Color NewColor)>)`, `SetRemapTable(params ReadOnlySpan<ColorMap>)`, `SetThreshold(float)`, `SetThreshold(float, ColorAdjustType)`, `SetWrapMode(WrapMode)`, `SetWrapMode(WrapMode, Color)`, `SetWrapMode(WrapMode, Color, bool)`

#### `ImageCodecFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (9): every member

#### `ImageCodecInfo`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (13): every member

#### `ImageFlags`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (14): every member

#### `ImageFormat` (7)

mapped: → `WinForms.Drawing.ImageFormat`

Mapped (14): every member; used: `Bmp` (4), `Png` (1), `Tiff` (1)

#### `ImageLockMode` (6)

mapped: → `WinForms.Drawing.ImageLockMode`

Mapped (4): every member; used: `ReadOnly` (4), `WriteOnly` (2)

#### `MetaHeader`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (8):

- `.ctor()`, `HeaderSize`, `MaxRecord`, `NoObjects`, `NoParameters`, `Size`, `Type`, `Version`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `Metafile`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (46):

- `.ctor(Stream)`, `.ctor(Stream, nint)`, `.ctor(Stream, nint, EmfType)`, `.ctor(Stream, nint, EmfType, string)`, `.ctor(Stream, nint, Rectangle)`, `.ctor(Stream, nint, Rectangle, MetafileFrameUnit)`, `.ctor(Stream, nint, Rectangle, MetafileFrameUnit, EmfType)`, `.ctor(Stream, nint, Rectangle, MetafileFrameUnit, EmfType, string)`, `.ctor(Stream, nint, RectangleF)`, `.ctor(Stream, nint, RectangleF, MetafileFrameUnit)`, `.ctor(Stream, nint, RectangleF, MetafileFrameUnit, EmfType)`, `.ctor(Stream, nint, RectangleF, MetafileFrameUnit, EmfType, string)`, `.ctor(nint, EmfType)`, `.ctor(nint, EmfType, string)`, `.ctor(nint, Rectangle)`, `.ctor(nint, Rectangle, MetafileFrameUnit)`, `.ctor(nint, Rectangle, MetafileFrameUnit, EmfType)`, `.ctor(nint, Rectangle, MetafileFrameUnit, EmfType, string)`, `.ctor(nint, RectangleF)`, `.ctor(nint, RectangleF, MetafileFrameUnit)`, `.ctor(nint, RectangleF, MetafileFrameUnit, EmfType)`, `.ctor(nint, RectangleF, MetafileFrameUnit, EmfType, string)`, `.ctor(nint, WmfPlaceableFileHeader)`, `.ctor(nint, WmfPlaceableFileHeader, bool)`, `.ctor(nint, bool)`, `.ctor(string)`, `.ctor(string, nint)`, `.ctor(string, nint, EmfType)`, `.ctor(string, nint, EmfType, string)`, `.ctor(string, nint, Rectangle)`, `.ctor(string, nint, Rectangle, MetafileFrameUnit)`, `.ctor(string, nint, Rectangle, MetafileFrameUnit, EmfType)`, `.ctor(string, nint, Rectangle, MetafileFrameUnit, EmfType, string)`, `.ctor(string, nint, Rectangle, MetafileFrameUnit, string)`, `.ctor(string, nint, RectangleF)`, `.ctor(string, nint, RectangleF, MetafileFrameUnit)`, `.ctor(string, nint, RectangleF, MetafileFrameUnit, EmfType)`, `.ctor(string, nint, RectangleF, MetafileFrameUnit, EmfType, string)`, `.ctor(string, nint, RectangleF, MetafileFrameUnit, string)`, `GetHenhmetafile()`, `GetMetafileHeader()`, `GetMetafileHeader(Stream)`, `GetMetafileHeader(nint)`, `GetMetafileHeader(nint, WmfPlaceableFileHeader)`, `GetMetafileHeader(string)`, `PlayRecord(EmfPlusRecordType, int, int, byte[])`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `MetafileFrameUnit`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (6):

- `Document`, `GdiCompatible`, `Inch`, `Millimeter`, `Pixel`, `Point`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `MetafileHeader`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (18):

- `Bounds`, `DpiX`, `DpiY`, `EmfPlusHeaderSize`, `IsDisplay()`, `IsEmf()`, `IsEmfOrEmfPlus()`, `IsEmfPlus()`, `IsEmfPlusDual()`, `IsEmfPlusOnly()`, `IsWmf()`, `IsWmfPlaceable()`, `LogicalDpiX`, `LogicalDpiY`, `MetafileSize`, `Type`, `Version`, `WmfHeader`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `MetafileType`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (6):

- `Emf`, `EmfPlusDual`, `EmfPlusOnly`, `Invalid`, `Wmf`, `WmfPlaceable`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `PaletteFlags`

out of scope: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

Out of scope (3):

- `GrayScale`, `Halftone`, `HasAlpha`: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

#### `PaletteType`

out of scope: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

Out of scope (9):

- `Custom`, `FixedBlackAndWhite`, `FixedHalftone125`, `FixedHalftone216`, `FixedHalftone252`, `FixedHalftone256`, `FixedHalftone27`, `FixedHalftone64`, `FixedHalftone8`: Indexed colour palettes have no counterpart: every image is 32-bit ARGB.

#### `PixelFormat` (8)

mapped: → `WinForms.Drawing.PixelFormat`

Mapped (23): every member; used: `Format32bppArgb` (8)

#### `PlayRecordCallback`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

#### `PropertyItem`

missing: not in the GDI+ table; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `WmfPlaceableFileHeader`

out of scope: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

Out of scope (10):

- `.ctor()`, `BboxBottom`, `BboxLeft`, `BboxRight`, `BboxTop`, `Checksum`, `Hmf`, `Inch`, `Key`, `Reserved`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

### System.Drawing.Imaging.Effects

#### `BlackSaturationCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `BlurEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `BrightnessContrastEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `ColorBalanceEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `ColorCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ColorLookupTableEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (6): every member

#### `ColorMatrixEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ContrastCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `CurveChannel`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `DensityCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `Effect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `ExposureCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `GrayScaleEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `HighlightCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `InvertEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `LevelsEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `MidtoneCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `SepiaEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `ShadowCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

#### `SharpenEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (3): every member

#### `TintEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (4): every member

#### `VividEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (1): every member

#### `WhiteSaturationCurveEffect`

missing: no NativeForms counterpart; missing ones: GDI+ drawing, imaging and fonts (#768)

Missing (2): every member

### System.Drawing.Interop

#### `LOGFONT`

out of scope: Win32 interop structures for P/Invoke

Out of scope (14):

- `lfCharSet`, `lfClipPrecision`, `lfEscapement`, `lfFaceName`, `lfHeight`, `lfItalic`, `lfOrientation`, `lfOutPrecision`, `lfPitchAndFamily`, `lfQuality`, `lfStrikeOut`, `lfUnderline`, `lfWeight`, `lfWidth`: Win32 interop structures for P/Invoke

#### `LOGFONT.<_lfFaceName>e__FixedBuffer`

out of scope: Win32 interop structures for P/Invoke

Out of scope (1):

- `FixedElementField`: Win32 interop structures for P/Invoke

### System.Drawing.Printing

#### `Duplex`

mapped: → `Printing.Duplex`

Mapped (4): every member

#### `InvalidPrinterException`

mapped: → `Printing.InvalidPrinterException`

Mapped (2): every member

#### `Margins` (1)

mapped: → `Printing.Margins`

Mapped (9): every member; used: `.ctor(int, int, int, int)` (1)

#### `MarginsConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes margins as `new Margins(left, right, top, bottom)`, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes margins as `new Margins(left, right, top, bottom)`, without TypeDescriptor

#### `PageSettings`

mapped: → `Printing.PageSettings`

Out of scope (2):

- `CopyToHdevmode(nint)`, `SetHdevmode(nint)`: the Win32 DEVMODE and DEVNAMES blocks in global memory that a printer driver and COMDLG32 exchange; each backend builds its printer's settings from PrinterSettings and PageSettings

Mapped (14): `.ctor()`, `.ctor(PrinterSettings)`, `Bounds`, `Clone()`, `Color`, `HardMarginX`, `HardMarginY`, `Landscape`, `Margins`, `PaperSize`, `PaperSource`, `PrintableArea`, `PrinterResolution`, `PrinterSettings`

#### `PaperKind`

mapped: → `Printing.PaperKind`

Mapped (117): every member

#### `PaperSize`

mapped: → `Printing.PaperSize`

Mapped (7): every member

#### `PaperSource`

mapped: → `Printing.PaperSource`

Mapped (4): every member

#### `PaperSourceKind`

mapped: → `Printing.PaperSourceKind`

Mapped (14): every member

#### `PreviewPageInfo`

mapped: → `Printing.PreviewPageInfo`

Mapped (3): every member

#### `PreviewPrintController`

mapped: → `Printing.PreviewPrintController`

Mapped (3): every member

#### `PrintAction`

mapped: → `Printing.PrintAction`

Mapped (3): every member

#### `PrintController`

mapped: → `Printing.PrintController`

Mapped (6): every member

#### `PrintDocument` (13)

mapped: → `Printing.PrintDocument`

Mapped (15): every member; used: `.ctor()` (8), `DocumentName` (4), `EndPrint` (1), `Print()` (4), `PrintPage` (4)

#### `PrintEventArgs` (1)

mapped: → `Printing.PrintEventArgs`

Mapped (2): every member

#### `PrintEventHandler` (1)

mapped: → `System.EventHandler<Printing.PrintEventArgs>`

#### `PrintPageEventArgs` (6)

mapped: → `Printing.PrintPageEventArgs`

Mapped (7): every member; used: `Graphics` (11), `HasMorePages` (5), `MarginBounds` (15)

#### `PrintPageEventHandler` (7)

mapped: → `System.EventHandler<Printing.PrintPageEventArgs>`

#### `PrintRange`

mapped: → `Printing.PrintRange`

Mapped (4): every member

#### `PrinterResolution` (2)

mapped: → `Printing.PrinterResolution`

Mapped (4): every member; used: `Kind` (2)

#### `PrinterResolutionKind` (1)

mapped: → `Printing.PrinterResolutionKind`

Mapped (5): every member; used: `Low` (1)

#### `PrinterSettings`

mapped: → `Printing.PrinterSettings`

Out of scope (5):

- `GetHdevmode()`, `GetHdevmode(PageSettings)`, `GetHdevnames()`, `SetHdevmode(nint)`, `SetHdevnames(nint)`: the Win32 DEVMODE and DEVNAMES blocks in global memory that a printer driver and COMDLG32 exchange; each backend builds its printer's settings from PrinterSettings and PageSettings

Mapped (31): `.ctor()`, `CanDuplex`, `Clone()`, `Collate`, `Copies`, `CreateMeasurementGraphics()`, `CreateMeasurementGraphics(PageSettings)`, `CreateMeasurementGraphics(PageSettings, bool)`, `CreateMeasurementGraphics(bool)`, `DefaultPageSettings`, `Duplex`, `FromPage`, `InstalledPrinters`, `IsDefaultPrinter`, `IsDirectPrintingSupported(Image)`, `IsDirectPrintingSupported(ImageFormat)`, `IsPlotter`, `IsValid`, `LandscapeAngle`, `MaximumCopies`, `MaximumPage`, `MinimumPage`, `PaperSizes`, `PaperSources`, `PrintFileName`, `PrintRange`, `PrintToFile`, `PrinterName`, `PrinterResolutions`, `SupportsColor`, `ToPage`

#### `PrinterSettings.PaperSizeCollection`

mapped: → `Printing.PrinterSettings.PaperSizeCollection`

Mapped (6): every member

#### `PrinterSettings.PaperSourceCollection`

mapped: → `Printing.PrinterSettings.PaperSourceCollection`

Mapped (6): every member

#### `PrinterSettings.PrinterResolutionCollection`

mapped: → `Printing.PrinterSettings.PrinterResolutionCollection`

Mapped (6): every member

#### `PrinterSettings.StringCollection`

mapped: → `Printing.PrinterSettings.StringCollection`

Mapped (6): every member

#### `PrinterUnit`

mapped: → `Printing.PrinterUnit`

Mapped (4): every member

#### `PrinterUnitConvert`

mapped: → `Printing.PrinterUnitConvert`

Mapped (6): every member

#### `QueryPageSettingsEventArgs`

mapped: → `Printing.QueryPageSettingsEventArgs`

Mapped (2): every member

#### `QueryPageSettingsEventHandler`

mapped: → `System.EventHandler<Printing.QueryPageSettingsEventArgs>`

#### `StandardPrintController`

mapped: → `Printing.StandardPrintController`

Mapped (1): every member

### System.Drawing.Text

#### `FontCollection`

out of scope: The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

Out of scope (3):

- `Dispose()`, `Dispose(bool)`, `Families` (1): The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

#### `GenericFontFamilies`

mapped: → `WinForms.Drawing.GenericFontFamilies`

Mapped (3): every member

#### `HotkeyPrefix`

mapped: → `WinForms.Drawing.HotkeyPrefix`

Mapped (3): every member

#### `InstalledFontCollection`

out of scope: The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

Out of scope (1):

- `.ctor()`: The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

#### `PrivateFontCollection` (2)

out of scope: The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

Out of scope (3):

- `.ctor()` (1), `AddFontFile(string)`, `AddMemoryFont(nint, int)` (1): The backends offer no list of installed or private font families: a font is named by its family, and the platform finds it.

#### `TextRenderingHint` (15)

mapped: → `WinForms.Drawing.TextRenderingHint`

Mapped (6): every member; used: `AntiAlias` (8), `AntiAliasGridFit` (3), `ClearTypeGridFit` (4)

### System.Resources

#### `ResXDataNode`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (12):

- `.ctor(string, ResXFileRef)`, `.ctor(string, ResXFileRef, Func<Type, string>)`, `.ctor(string, object)`, `.ctor(string, object, Func<Type, string>)`, `Comment`, `FileRef`, `GetNodePosition()`, `GetValue(AssemblyName[])`, `GetValue(ITypeResolutionService)`, `GetValueTypeName(AssemblyName[])`, `GetValueTypeName(ITypeResolutionService)`, `Name`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

#### `ResXFileRef`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (5):

- `.ctor(string, string)`, `.ctor(string, string, Encoding)`, `FileName`, `TextFileEncoding`, `TypeName`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

#### `ResXFileRef.Converter`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (1):

- `.ctor()`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

#### `ResXResourceReader`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (18):

- `.ctor(Stream)`, `.ctor(Stream, AssemblyName[])`, `.ctor(Stream, ITypeResolutionService)`, `.ctor(TextReader)`, `.ctor(TextReader, AssemblyName[])`, `.ctor(TextReader, ITypeResolutionService)`, `.ctor(string)`, `.ctor(string, AssemblyName[])`, `.ctor(string, ITypeResolutionService)`, `BasePath`, `Close()`, `Dispose(bool)`, `FromFileContents(string)`, `FromFileContents(string, AssemblyName[])`, `FromFileContents(string, ITypeResolutionService)`, `GetEnumerator()`, `GetMetadataEnumerator()`, `UseResXDataNodes`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

#### `ResXResourceSet`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (2):

- `.ctor(Stream)`, `.ctor(string)`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

#### `ResXResourceWriter`

out of scope: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

Out of scope (26):

- `.ctor(Stream)`, `.ctor(Stream, Func<Type, string>)`, `.ctor(TextWriter)`, `.ctor(TextWriter, Func<Type, string>)`, `.ctor(string)`, `.ctor(string, Func<Type, string>)`, `AddAlias(string, AssemblyName)`, `AddMetadata(string, byte[])`, `AddMetadata(string, object)`, `AddMetadata(string, string)`, `AddResource(ResXDataNode)`, `AddResource(string, byte[])`, `AddResource(string, object)`, `AddResource(string, string)`, `BasePath`, `BinSerializedObjectMimeType`, `ByteArraySerializedObjectMimeType`, `Close()`, `DefaultSerializedObjectMimeType`, `Dispose()`, `Dispose(bool)`, `Generate()`, `ResMimeType`, `ResourceSchema`, `SoapSerializedObjectMimeType`, `Version`: reads and writes .resx files at run time, whose nodes name their types for a TypeConverter or BinaryFormatter to create: reflection, which NativeAOT forbids; the importer turns the project's .resx files into NativeForms resources when it converts the project

### System.Windows.Forms

#### `AccessibleEvents`

mapped: → `AccessibleEvent`

Mapped (42): every member

#### `AccessibleNavigation`

mapped: → `AccessibleNavigation`

Mapped (8): every member

#### `AccessibleObject` (19)

mapped: → `AccessibleObject`

Out of scope (2):

- `UseStdAccessibleObjects(nint)`, `UseStdAccessibleObjects(nint, int)`: wraps the system's standard MSAA object of a Win32 window handle; a NativeForms element answers every query itself, on each platform, and a native widget publishes its own

Mapped (22): `.ctor()`, `Bounds` (3), `DefaultAction`, `Description`, `DoDefaultAction()`, `GetChild(int)` (3), `GetChildCount()` (3), `GetFocused()`, `GetHelpTopic(out string)`, `GetSelected()`, `Help`, `HitTest(int, int)` (2), `KeyboardShortcut`, `Name` (2), `Navigate(AccessibleNavigation)`, `Parent` (3), `RaiseAutomationNotification(AutomationNotificationKind, AutomationNotificationProcessing, string)`, `RaiseLiveRegionChanged()`, `Role` (5), `Select(AccessibleSelection)`, `State`, `Value`

#### `AccessibleRole` (13)

mapped: → `AccessibleRole`

Mapped (66): every member; used: `CheckButton` (1), `Indicator` (1), `PageTab` (2), `PageTabList` (2), `Table` (1), `Window` (1)

#### `AccessibleSelection`

mapped: → `AccessibleSelection`

Mapped (6): every member

#### `AccessibleStates`

mapped: → `AccessibleStates`

Mapped (34): every member

#### `AmbientProperties`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (5):

- `.ctor()`, `BackColor`, `Cursor`, `Font`, `ForeColor`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AnchorStyles` (741)

mapped: → `AnchorStyles`

Mapped (5): every member; used: `Bottom` (66), `Left` (161), `None` (3), `Right` (170), `Top` (160)

#### `Appearance` (15)

mapped: → `Appearance`

Mapped (2): every member; used: `Button` (11)

#### `Application` (168)

mapped: → `Application`

Out of scope (1):

- `OleRequired()`: COM OLE initialization of the UI thread; no backend needs it

Rewritten (6):

- `SetCompatibleTextRenderingDefault(bool)` (28): dropped: the backend renders text
- `SetHighDpiMode(HighDpiMode)` (7): dropped: the backend supplies high DPI
- `EnableVisualStyles()` (30): dropped: the backend supplies the theme
- `Run()`, `Run(ApplicationContext)` (3), `Run(Form)` (38): the Win32, GTK and Cocoa backends are registered before the form runs

Mapped (47): `AddMessageFilter(IMessageFilter)` (5), `AllowQuit`, `ApplicationExit` (1), `ColorMode`, `CommonAppDataPath`, `CommonAppDataRegistry`, `CompanyName`, `CurrentCulture`, `CurrentInputLanguage`, `DoEvents()` (5), `EnterThreadModal`, `ExecutablePath` (9), `Exit()` (12), `Exit(CancelEventArgs)`, `ExitThread()`, `FilterMessage(ref Message)`, `HighDpiMode`, `Idle` (2), `IsDarkModeEnabled`, `LeaveThreadModal`, `LocalUserAppDataPath`, `MessageLoop` (1), `OnThreadException(Exception)`, `OpenForms` (1), `ProductName` (4), `ProductVersion` (1), `RaiseIdle(EventArgs)`, `RegisterMessageLoop(Application.MessageLoopCallback)`, `RemoveMessageFilter(IMessageFilter)` (1), `RenderWithVisualStyles` (3), `Restart()`, `SafeTopLevelCaptionFormat`, `SetColorMode(SystemColorMode)` (1), `SetDefaultFont(Font)`, `SetSuspendState(PowerState, bool, bool)`, `SetUnhandledExceptionMode(UnhandledExceptionMode)` (1), `SetUnhandledExceptionMode(UnhandledExceptionMode, bool)`, `StartupPath` (11), `SystemColorMode`, `ThreadException` (2), `ThreadExit`, `UnregisterMessageLoop()`, `UseVisualStyles`, `UseWaitCursor`, `UserAppDataPath`, `UserAppDataRegistry`, `VisualStyleState`

#### `Application.MessageLoopCallback`

mapped: → `MessageLoopCallback`

#### `ApplicationContext` (3)

mapped: → `ApplicationContext`

Mapped (10): every member; used: `.ctor(Form)` (1), `ExitThread()` (1), `ExitThreadCore()` (2), `MainForm` (1), `OnMainFormClosed(object, EventArgs)` (2)

#### `ArrangeDirection`

mapped: → `ArrangeDirection`

Mapped (4): every member

#### `ArrangeStartingPosition`

mapped: → `ArrangeStartingPosition`

Mapped (5): every member

#### `ArrowDirection`

mapped: → `ArrowDirection`

Mapped (4): every member

#### `AutoCompleteMode`

mapped: → `AutoCompleteMode`

Mapped (4): every member

#### `AutoCompleteSource`

mapped: → `AutoCompleteSource`

Mapped (9): every member

#### `AutoCompleteStringCollection`

mapped: → `AutoCompleteStringCollection`

Mapped (18): every member

#### `AutoScaleMode` (173)

mapped: → `AutoScaleMode`

Mapped (4): every member; used: `Dpi` (18), `Font` (154), `None` (1)

#### `AutoSizeMode` (15)

mapped: → `AutoSizeMode`

Mapped (2): every member; used: `GrowAndShrink` (15)

#### `AutoValidate`

mapped: → `AutoValidate`

Mapped (4): every member

#### `AxHost` (1)

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (86):

- `.ctor(string)`, `.ctor(string, int)`, `AttachInterfaces()`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginInit()`, `BindingContextChanged`, `ChangeUICues`, `Click`, `ContainingControl`, `CreateInstanceCore(Guid)`, `CreateSink()`, `CursorChanged`, `DetachSink()`, `DoVerb(int)`, `DoubleClick`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `DrawToBitmap(Bitmap, Rectangle)`, `EditMode`, `Enabled`, `EnabledChanged`, `EndInit()`, `FontChanged`, `ForeColorChanged`, `GetColorFromOleColor(uint)`, `GetFontFromIFont(object)`, `GetFontFromIFontDisp(object)`, `GetIFontDispFromFont(Font)`, `GetIFontFromFont(Font)`, `GetIPictureDispFromPicture(Image)`, `GetIPictureFromCursor(Cursor)`, `GetIPictureFromPicture(Image)`, `GetOADateFromTime(DateTime)`, `GetOcx()`, `GetOleColorFromColor(Color)`, `GetPictureFromIPicture(object)`, `GetPictureFromIPictureDisp(object)`, `GetTimeFromOADate(double)`, `GiveFeedback`, `HasAboutBox`, `HasPropertyPages()`, `HelpRequested`, `ImeMode`, `ImeModeChanged`, `InvokeEditMode()`, `KeyDown`, `KeyPress`, `KeyUp`, `Layout`, `MakeDirty()`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `MouseWheel`, `OcxState`, `OnInPlaceActive()`, `Paint`, `PropsValid()`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `RaiseOnMouseDown(object, object, object, object)`, `RaiseOnMouseDown(short, short, float, float)`, `RaiseOnMouseDown(short, short, int, int)`, `RaiseOnMouseMove(object, object, object, object)`, `RaiseOnMouseMove(short, short, float, float)`, `RaiseOnMouseMove(short, short, int, int)`, `RaiseOnMouseUp(object, object, object, object)`, `RaiseOnMouseUp(short, short, float, float)`, `RaiseOnMouseUp(short, short, int, int)`, `RightToLeft`, `RightToLeftChanged`, `SetAboutBoxDelegate(AxHost.AboutBoxDelegate)`, `ShowAboutBox()`, `ShowPropertyPages()`, `ShowPropertyPages(Control)`, `StyleChanged`, `TextChanged`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.AboutBoxDelegate`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ActiveXInvokeKind`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (3):

- `MethodInvoke`, `PropertyGet`, `PropertySet`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.AxComponentEditor`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (1):

- `.ctor()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ClsidAttribute`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(string)`, `Value`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.ConnectionPointCookie`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(object, object, Type)`, `Disconnect()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.InvalidActiveXStateException`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor()`, `.ctor(string, AxHost.ActiveXInvokeKind)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.State` (1)

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (4):

- `.ctor(Stream, int, bool, string)`, `Dispose()`, `Dispose(bool)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls
- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `AxHost.StateConverter`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (1):

- `.ctor()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `AxHost.TypeLibraryTimeStampAttribute`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `.ctor(string)`, `Value`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `BaseCollection`

mapped: → `WinForms.BaseCollection`

Mapped (8): every member; used: `Count` (5)

#### `BatteryChargeStatus`

mapped: → `BatteryChargeStatus`

Mapped (6): every member

#### `BindableComponent`

mapped: → `WinForms.BindableComponent`

Mapped (5): every member

#### `Binding` (3)

mapped: → `Binding`

Mapped (28): every member; used: `.ctor(string, object, string)` (1), `BindingManagerBase` (2)

#### `BindingCompleteContext` (2)

mapped: → `BindingCompleteContext`

Mapped (2): every member; used: `DataSourceUpdate` (2)

#### `BindingCompleteEventArgs` (2)

mapped: → `BindingCompleteEventArgs`

Mapped (9): every member; used: `Binding` (2), `BindingCompleteContext` (2), `Exception` (2)

#### `BindingCompleteEventHandler` (4)

mapped: → `System.EventHandler<BindingCompleteEventArgs>`

#### `BindingCompleteState`

mapped: → `BindingCompleteState`

Mapped (3): every member

#### `BindingContext` (3)

mapped: → `BindingContext`

Mapped (15): every member; used: `.ctor()` (1)

#### `BindingManagerBase`

mapped: → `BindingManagerBase`

Rewritten (1):

- `GetItemProperties(Type, int, ArrayList, ArrayList)`: describes a list type through reflection (TypeDescriptor); NativeForms describes the items themselves through their [Bindable] lookup, `GetItemProperties()` and `GetItemProperties(dataSources, listAccessors)` (#716)

Mapped (29): `.ctor()`, `AddNew()`, `BindingComplete`, `Bindings`, `CancelCurrentEdit()`, `Count` (1), `Current`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `EndCurrentEdit()` (2), `GetItemProperties()`, `GetItemProperties(ArrayList, ArrayList)`, `GetListName(ArrayList)`, `IsBindingSuspended`, `OnBindingComplete(BindingCompleteEventArgs)`, `OnCurrentChanged(EventArgs)`, `OnCurrentItemChanged(EventArgs)`, `OnDataError(Exception)`, `Position` (5), `PositionChanged` (1), `PullData()`, `PushData()`, `RemoveAt(int)`, `ResumeBinding()`, `SuspendBinding()`, `UpdateIsBinding()`, `onCurrentChangedHandler`, `onPositionChangedHandler`

#### `BindingManagerDataErrorEventArgs`

mapped: → `BindingManagerDataErrorEventArgs`

Mapped (2): every member

#### `BindingManagerDataErrorEventHandler`

mapped: → `System.EventHandler<BindingManagerDataErrorEventArgs>`

#### `BindingMemberInfo`

mapped: → `BindingMemberInfo`

Mapped (7): every member

#### `BindingNavigator`

mapped: → `BindingNavigator`

Mapped (21): every member

#### `BindingSource` (12)

mapped: → `BindingSource`

Rewritten (10):

- `OnAddingNew(AddingNewEventArgs)`: an override runs from the `AddingNew` event
- `OnBindingComplete(BindingCompleteEventArgs)`: an override runs from the `BindingComplete` event
- `OnCurrentChanged(EventArgs)`: an override runs from the `CurrentChanged` event
- `OnCurrentItemChanged(EventArgs)`: an override runs from the `CurrentItemChanged` event
- `OnDataError(BindingManagerDataErrorEventArgs)`: an override runs from the `DataError` event
- `OnDataMemberChanged(EventArgs)`: an override runs from the `DataMemberChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnListChanged(ListChangedEventArgs)`: an override runs from the `ListChanged` event
- `OnPositionChanged(EventArgs)`: an override runs from the `PositionChanged` event
- `ListChanged`: translated: The source reports NativeForms' ListChangedEventArgs; the handler receives the System.ComponentModel arguments made from them (schema changes are never reported).

Mapped (71): `.ctor()` (4), `.ctor(IContainer)` (2), `.ctor(object, string)`, `Add(object)`, `AddNew()`, `AddingNew`, `AllowEdit`, `AllowNew`, `AllowRemove`, `ApplySort(ListSortDescriptionCollection)`, `ApplySort(PropertyDescriptor, ListSortDirection)`, `BindingComplete` (4), `CancelEdit()`, `Clear()`, `Contains(object)`, `CopyTo(Array, int)`, `Count` (1), `CurrencyManager`, `Current`, `CurrentChanged` (1), `CurrentItemChanged`, `DataError`, `DataMember` (3), `DataMemberChanged`, `DataSource` (8), `DataSourceChanged`, `EndEdit()`, `Filter`, `Find(PropertyDescriptor, object)`, `Find(string, object)` (1), `GetEnumerator()`, `GetItemProperties(PropertyDescriptor[])`, `GetListName(PropertyDescriptor[])`, `GetRelatedCurrencyManager(string)` (1), `IndexOf(object)`, `Insert(int, object)`, `IsBindingSuspended`, `IsFixedSize`, `IsReadOnly`, `IsSorted`, `IsSynchronized`, `List`, `MoveFirst()`, `MoveLast()`, `MoveNext()` (1), `MovePrevious()`, `Position` (2), `PositionChanged` (1), `RaiseListChangedEvents`, `Remove(object)`, `RemoveAt(int)`, `RemoveCurrent()`, `RemoveFilter()`, `RemoveSort()`, `ResetAllowNew()`, `ResetBindings(bool)`, `ResetCurrentItem()`, `ResetItem(int)`, `ResumeBinding()`, `Sort`, `SortDescriptions`, `SortDirection`, `SortProperty`, `SupportsAdvancedSorting`, `SupportsChangeNotification`, `SupportsFiltering`, `SupportsSearching`, `SupportsSorting`, `SuspendBinding()`, `SyncRoot`, `this[int]`

#### `BindingsCollection`

mapped: → `BindingsCollection`

Mapped (13): every member

#### `BootMode`

mapped: → `BootMode`

Mapped (3): every member

#### `Border3DSide`

mapped: → `WinForms.Drawing.Border3DSide`

Mapped (6): every member

#### `Border3DStyle`

mapped: → `Border3DStyle`

Mapped (10): every member

#### `BorderStyle` (64)

mapped: → `BorderStyle`

Mapped (3): every member; used: `Fixed3D` (12), `FixedSingle` (39), `None` (10)

#### `BoundsSpecified` (4)

mapped: → `BoundsSpecified`

Mapped (8): every member

#### `Button` (619)

mapped: → `Button`

Mapped (7): every member; used: `.ctor()` (299), `AutoSizeMode` (12), `DialogResult` (41), `NotifyDefault(bool)` (4), `PerformClick()` (3)

#### `ButtonBase` (2)

mapped: → `ButtonBase`

Rewritten (4):

- `UseVisualStyleBackColor` (359): dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.
- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `UseCompatibleTextRendering` (1): dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (24): `.ctor()`, `AutoEllipsis` (4), `AutoSizeChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance` (14), `FlatStyle` (32), `Image` (48), `ImageAlign` (10), `ImageIndex` (6), `ImageKey` (2), `ImageList` (12), `IsDefault`, `OnCommandCanExecuteChanged(EventArgs)`, `OnCommandChanged(EventArgs)`, `OnCommandParameterChanged(EventArgs)`, `OnRequestCommandExecute(EventArgs)`, `ResetFlagsandPaint()`, `TextAlign` (123), `TextImageRelation` (4), `UseMnemonic`

#### `ButtonBase.ButtonBaseAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `ButtonBorderStyle` (8)

mapped: → `WinForms.Drawing.ButtonBorderStyle`

Mapped (6): every member; used: `Inset` (1), `Outset` (3), `Solid` (3)

#### `ButtonRenderer`

mapped: → `WinForms.Drawing.ButtonRenderer`

Mapped (10): every member

#### `ButtonState` (6)

mapped: → `WinForms.Drawing.ButtonState`

Mapped (6): every member; used: `Normal` (2), `Pushed` (2)

#### `CacheVirtualItemsEventArgs`

mapped: → `CacheVirtualItemsEventArgs`

Mapped (3): every member

#### `CacheVirtualItemsEventHandler`

mapped: → `System.EventHandler<CacheVirtualItemsEventArgs>`

#### `CaptionButton`

mapped: → `WinForms.Drawing.CaptionButton`

Mapped (5): every member

#### `CharacterCasing` (2)

mapped: → `CharacterCasing`

Mapped (3): every member; used: `Lower` (1), `Upper` (1)

#### `CheckBox` (504)

mapped: → `CheckBox`

Mapped (15): every member; used: `.ctor()` (250), `Appearance` (12), `CheckAlign` (98), `CheckState` (71), `CheckStateChanged` (14), `Checked` (533), `CheckedChanged` (171), `ThreeState` (2)

#### `CheckBox.CheckBoxAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `CheckBoxRenderer`

mapped: → `WinForms.Drawing.CheckBoxRenderer`

Mapped (9): every member

#### `CheckState` (121)

mapped: → `CheckState`

Mapped (3): every member; used: `Checked` (93), `Indeterminate` (14), `Unchecked` (9)

#### `CheckedListBox` (14)

mapped: → `CheckedListBox`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (23): `.ctor()` (7), `CheckOnClick`, `CheckedIndices`, `CheckedItems`, `Click` (1), `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `DrawItem`, `GetItemCheckState(int)` (1), `GetItemChecked(int)` (3), `ItemCheck` (4), `Items` (15), `MeasureItem`, `MouseClick`, `OnItemCheck(ItemCheckEventArgs)`, `Padding`, `SetItemCheckState(int, CheckState)` (5), `SetItemChecked(int, bool)` (2), `ThreeDCheckBoxes`, `ValueMember`, `ValueMemberChanged`

#### `CheckedListBox.CheckedIndexCollection`

mapped: → `CheckedListBox.CheckedIndexCollection`

Mapped (7): every member

#### `CheckedListBox.CheckedItemCollection`

mapped: → `CheckedListBox.CheckedItemCollection`

Mapped (7): every member

#### `CheckedListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `CheckedListBox.Items`)

Mapped (3): every member; used: `Add(object, CheckState)` (3), `Add(object, bool)` (1)

#### `Clipboard` (24)

mapped: → `Clipboard`

Mapped (28): every member; used: `Clear()` (2), `ContainsText()` (4), `GetDataObject()` (3), `GetText()` (4), `GetText(TextDataFormat)` (1), `SetDataObject(object)` (6), `SetDataObject(object, bool, int, int)` (1), `SetText(string)` (2), `SetText(string, TextDataFormat)` (1)

#### `CloseReason` (2)

mapped: → `CloseReason`

Mapped (7): every member; used: `UserClosing` (2)

#### `ColorDepth` (2)

mapped: → `ColorDepth`

Mapped (5): every member; used: `Depth24Bit` (1), `Depth8Bit` (1)

#### `ColorDialog` (10)

mapped: → `ColorDialog`

Out of scope (2):

- `Instance`, `Options`: the module handle and the OFN_/CC_/CF_ flags of a Win32 common dialog structure; each backend builds its own dialog from the dialog's properties

Mapped (8): `.ctor()` (4), `AllowFullOpen` (1), `AnyColor`, `Color` (18), `CustomColors` (1), `FullOpen`, `ShowHelp`, `SolidColorOnly` (1)

#### `ColumnClickEventArgs`

mapped: → `ColumnClickEventArgs`

Mapped (2): every member

#### `ColumnClickEventHandler`

mapped: → `System.EventHandler<ColumnClickEventArgs>`

#### `ColumnHeader` (48)

mapped: → `ColumnHeader`

Mapped (16): every member; used: `.ctor()` (19), `ImageIndex` (3), `Text` (19), `Width` (14)

#### `ColumnHeaderAutoResizeStyle` (2)

mapped: → `ColumnHeaderAutoResizeStyle`

Mapped (3): every member; used: `HeaderSize` (2)

#### `ColumnHeaderConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ColumnHeaderStyle` (3)

mapped: → `ColumnHeaderStyle`

Mapped (3): every member; used: `Nonclickable` (3)

#### `ColumnReorderedEventArgs`

mapped: → `ColumnReorderedEventArgs`

Mapped (4): every member

#### `ColumnReorderedEventHandler`

mapped: → `System.EventHandler<ColumnReorderedEventArgs>`

#### `ColumnStyle` (28)

mapped: → `ColumnStyle`

Mapped (4): every member; used: `.ctor(SizeType)` (3), `.ctor(SizeType, float)` (25), `Width` (3)

#### `ColumnWidthChangedEventArgs`

mapped: → `ColumnWidthChangedEventArgs`

Mapped (2): every member

#### `ColumnWidthChangedEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangedEventArgs>`

#### `ColumnWidthChangingEventArgs`

mapped: → `ColumnWidthChangingEventArgs`

Mapped (4): every member

#### `ColumnWidthChangingEventHandler`

mapped: → `System.EventHandler<ColumnWidthChangingEventArgs>`

#### `ComboBox` (672)

mapped: → `ComboBox`

Out of scope (1):

- `AddItemsCore(object[])`: obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items

Mapped (53): `.ctor()` (335), `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginUpdate()` (1), `DataSource` (4), `DoubleClick`, `DrawItem` (3), `DrawMode` (17), `DropDown`, `DropDownClosed`, `DropDownHeight` (6), `DropDownStyle` (329), `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()` (1), `FindString(string)` (1), `FindString(string, int)`, `FindStringExact(string)` (7), `FindStringExact(string, int)`, `FlatStyle` (12), `GetItemHeight(int)`, `IntegralHeight` (9), `ItemHeight` (3), `Items` (427), `MaxDropDownItems` (6), `MaxLength`, `MeasureItem` (6), `OnDrawItem(DrawItemEventArgs)` (3), `OnDropDown(EventArgs)`, `OnDropDownClosed(EventArgs)`, `OnDropDownStyleChanged(EventArgs)`, `OnMeasureItem(MeasureItemEventArgs)` (2), `OnSelectedItemChanged(EventArgs)`, `OnSelectionChangeCommitted(EventArgs)` (2), `OnTextUpdate(EventArgs)` (2), `Padding` (1), `PaddingChanged`, `Paint`, `PreferredHeight`, `Select(int, int)`, `SelectAll()`, `SelectedIndexChanged` (289), `SelectedItem` (375), `SelectedText` (4), `SelectionChangeCommitted` (2), `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ComboBox.ChildAccessibleObject`

out of scope: the element of a native combo box's Win32 child window (its edit or list box), made from the child's handle; the platform's own combo box widget publishes its parts itself

Out of scope (1):

- `.ctor(ComboBox, nint)`: the element of a native combo box's Win32 child window (its edit or list box), made from the child's handle; the platform's own combo box widget publishes its parts itself

#### `ComboBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ComboBox.Items`)

Mapped (14): every member; used: `Add(object)` (126), `AddRange(params object[])` (268), `Clear()` (16), `Count` (5), `IndexOf(object)` (19), `RemoveAt(int)` (3), `this[int]` (3)

#### `ComboBoxRenderer`

mapped: → `WinForms.Drawing.ComboBoxRenderer`

Mapped (7): every member

#### `ComboBoxStyle` (337)

mapped: → `ComboBoxStyle`

Mapped (3): every member; used: `DropDown` (1), `DropDownList` (326), `Simple` (8)

#### `CommonDialog` (3)

mapped: → `CommonDialog`

Out of scope (2):

- `HookProc(nint, int, nint, nint)`, `OwnerWndProc(nint, int, nint, nint)`: the Win32 hook procedure of a common dialog's window; a NativeForms dialog raises HelpRequest, FileOk and Apply itself

Mapped (8): `.ctor()`, `HelpRequest` (3), `OnHelpRequest(EventArgs)` (2), `Reset()` (9), `RunDialog(nint)` (3), `ShowDialog()` (54), `ShowDialog(IWin32Window)` (10), `Tag`

#### `ContainerControl`

mapped: → `Control?` (through `ErrorProvider.ContainerControl`)

Out of scope (1):

- `ScaleMinMaxSize(float, float, bool)`: the hook WinForms' container scaling calls for the minimum and maximum size; NativeForms scales a whole form at once, its MinimumSize and MaximumSize with it

Rewritten (3):

- `PerformAutoScale()`: dropped: NativeForms scales a whole form at once, so the controls in a user control or split container scale with its form; only Form.PerformAutoScale scales.
- `AutoScaleDimensions` (151), `AutoScaleMode` (171): dropped: NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.

Mapped (14): `.ctor()`, `ActiveControl` (4), `AutoScaleFactor`, `AutoValidate`, `AutoValidateChanged`, `CurrentAutoScaleDimensions`, `OnAutoValidateChanged(EventArgs)`, `ParentForm` (14), `ProcessTabKey(bool)`, `UpdateDefaultButton()`, `Validate()` (2), `Validate(bool)`, `ValidateChildren()`, `ValidateChildren(ValidationConstraints)`

#### `ContentsResizedEventArgs`

mapped: → `ContentsResizedEventArgs`

Mapped (2): every member

#### `ContentsResizedEventHandler`

mapped: → `System.EventHandler<ContentsResizedEventArgs>`

#### `ContextMenu` (4)

mapped: → `ContextMenuStrip`

Out of scope (1):

- `ProcessCmdKey(ref Message, Keys, Control)`: Win32 shortcut preprocessing of a menu's items; each item's `ShortcutKeys` runs it, and a form or control overrides `ProcessCmdKey` for keys of its own

Rewritten (3):

- `.ctor(MenuItem[])`: `new ContextMenuStrip { Items = { … } }` (#468)
- `OnCollapse(EventArgs)`: an override becomes one of `OnClosed`, its `base` call too; the argument is a `ToolStripDropDownClosedEventArgs` (#762)
- `OnPopup(EventArgs)`: an override becomes one of `OnOpening`, its `base` call too; the argument is a `CancelEventArgs` (#762)

Mapped (7): `.ctor()` (2), `Collapse`, `Popup` (2), `RightToLeft`, `Show(Control, Point)`, `Show(Control, Point, LeftRightAlignment)`, `SourceControl`

#### `ContextMenuStrip` (49)

mapped: → `ContextMenuStrip`

Rewritten (1):

- `.ctor(IContainer)` (11): in `InitializeComponent`: created, then added to the form's component container

Mapped (2): `.ctor()` (7), `SourceControl`

#### `Control` (226)

mapped: → `Control`

Out of scope (37):

- `OnPrint(PaintEventArgs)`: WM_PRINT, a native window painting itself into a device context; an owner-drawn NativeForms control paints into any graphics through DrawTo
- `PreProcessControlMessage(ref Message)`, `PreProcessMessage(ref Message)`, `ProcessKeyEventArgs(ref Message)`, `ProcessKeyPreview(ref Message)`, `ReflectMessage(nint, ref Message)`: Win32 message preprocessing; a NativeForms control gets its input as events from the backend (WndProc sees only the synthesized input messages): handle KeyDown, KeyPress and the mouse events, or override ProcessCmdKey, IsInputKey and ProcessDialogKey
- `CreateParams` (6): Win32 window class and style bits; each backend creates its own native widgets
- `.ctor(Control, string)`, `.ctor(Control, string, int, int, int, int)`, `.ctor(string)`, `.ctor(string, int, int, int, int)`: a bare Control has no native widget and no drawing of its own in NativeForms: derive from OwnerDrawnControl to paint one, or use a Panel to hold children
- `CreateControlsInstance()`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it
- `IsInputChar(char)`, `ProcessDialogChar(char)`: character preprocessing before KeyPress; NativeForms preprocesses keys (ProcessCmdKey, IsInputKey, ProcessDialogKey) and hands every character to the focused control's KeyPress, mnemonics coming from Alt with the key
- `RenderRightToLeft`: obsolete in WinForms and always false; right-to-left painting follows RightToLeft and RightToLeftLayout
- `OnImeModeChanged(EventArgs)`: raises ImeModeChanged, which NativeForms has no per-control IME mode to raise
- `OnRegionChanged(EventArgs)`: raises RegionChanged, which the import drops: the compatibility package's Region raises no change event
- `OnStyleChanged(EventArgs)`: raises StyleChanged, which the import drops: NativeForms has no ControlStyles to change
- `RaiseDragEvent(object, DragEventArgs)`, `RaiseKeyEvent(object, KeyEventArgs)`, `RaiseMouseEvent(object, MouseEventArgs)`, `RaisePaintEvent(object, PaintEventArgs)`: raises a handler kept under a key of the component's EventHandlerList; WinForms' own keys are private, so only a derived control's events go through it, and NativeForms events have no such keys: raise yours from OnKeyDown, OnMouseDown, OnPaint or OnDragDrop
- `UpdateZOrder()`: re-reads the stacking from the native windows; in NativeForms the order of Controls is the stacking and the toolkit restacks the widgets from it (BringToFront, SendToBack, SetChildIndex), so there is nothing to re-read
- `ScaleBitmapLogicalToDevice(ref Bitmap)`: rescales a GDI+ bitmap in place for the monitor's DPI; NativeForms keeps images at their size and each backend scales them when it draws
- `ScaleCore(float, float)`: the .NET Framework 1 scaling hook, obsolete in WinForms; override ScaleControl
- `IsAccessible`: the .NET Framework 1 switch hiding a control from accessibility clients; every NativeForms control exposes its AccessibleObject
- `IsAncestorSiteInDesignMode`: the Visual Studio designer's ISite of a parent; NativeForms controls have no designer site, and the NativeForms designer hosts real controls
- `OnNotifyMessage(Message)`, `WindowTarget`: the control's Win32 window procedure chain; a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages
- `CanEnableIme`, `DefaultImeMode`, `ImeModeBase`, `PropagatingImeMode`: the per-control Win32 IME mode; the platform's input method handles text entry, and the import drops ImeMode
- `CreateHandle()`, `DestroyHandle()`, `RecreateHandle()`, `RecreatingHandle`: the toolkit creates, re-creates and destroys the native peer itself when a property needs it; react in OnHandleCreated and OnHandleDestroyed

Rewritten (20):

- `GetStyle(ControlStyles)` (1): `true` for the styles the canvas always has; any other is reported
- `OnContextMenuChanged(EventArgs)`: an override becomes one of `OnContextMenuStripChanged`, its `base` call too: the .NET Framework ContextMenu is a ContextMenuStrip (#468)
- `OnDoubleClick(EventArgs)` (1): an override runs from the `DoubleClick` event
- `OnLayout(LayoutEventArgs)` (46): an override runs from the `Layout` event
- `OnMouseDoubleClick(MouseEventArgs)` (7): an override runs from the `MouseDoubleClick` event
- `OnMouseEnter(EventArgs)` (8): an override runs from the `MouseEnter` event
- `OnPreviewKeyDown(PreviewKeyDownEventArgs)` (2): an override runs from the `PreviewKeyDown` event
- `CheckForIllegalCrossThreadCalls` (2): dropped: NativeForms does not check the calling thread of a control call; marshal to the UI thread with Invoke or BeginInvoke, as WinForms requires anyway.
- `StyleChanged` (2): dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `ImeModeChanged` (2): dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `RegionChanged` (2): dropped: The compatibility package's Region raises no change event, so a handler never runs.
- `ResetImeMode()`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode to reset.
- `ImeMode` (8): dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UpdateStyles()`: dropped: the canvas has no styles to apply
- `DoubleBuffered` (5): dropped: the canvas is always double-buffered
- `SetStyle(ControlStyles, bool)` (80): dropped: the canvas paints through OnPaint, double-buffered, and repaints when resized
- `ResizeRedraw` (2): dropped: the canvas repaints when resized
- `CreateGraphics()` (32): the compatibility package's `Graphics` around the control's `ControlGraphics`
- `BeginInvoke(Delegate, params object[])` (2), `Invoke(Delegate, params object[])`: the generic overload, each argument cast to its parameter's type

Mapped (333): `.ctor()`, `AccessibilityNotifyClients(AccessibleEvents, int)`, `AccessibilityNotifyClients(AccessibleEvents, int, int)`, `AccessibilityObject`, `AccessibleDefaultActionDescription`, `AccessibleDescription` (6), `AccessibleName` (6), `AccessibleRole` (2), `AllowDrop` (25), `Anchor` (212), `AutoScrollOffset`, `AutoSize` (412), `AutoSizeChanged`, `BackColor` (486), `BackColorChanged` (4), `BackgroundImage` (33), `BackgroundImageChanged`, `BackgroundImageLayout` (5), `BackgroundImageLayoutChanged`, `BeginInvoke(Action)` (4), `BeginInvoke(Delegate)` (6), `BindingContext`, `BindingContextChanged` (2), `Bottom` (13), `Bounds` (68), `BringToFront()` (13), `CanFocus`, `CanSelect`, `Capture` (14), `CausesValidation` (1), `CausesValidationChanged` (2), `ChangeUICues` (2), `Click` (327), `ClientRectangle` (357), `ClientSize` (86), `ClientSizeChanged` (3), `CompanyName`, `Contains(Control)` (9), `ContainsFocus` (11), `ContextMenu` (2), `ContextMenuChanged` (2), `ContextMenuStrip` (19), `ContextMenuStripChanged` (2), `ControlAdded` (3), `ControlRemoved` (3), `Controls` (3,017), `CreateAccessibilityInstance()` (2), `CreateControl()`, `Created` (1), `Cursor` (311), `CursorChanged` (2), `DataBindings` (7), `DataContext`, `DataContextChanged`, `DefWndProc(ref Message)` (1), `DefaultBackColor`, `DefaultCursor`, `DefaultFont` (3), `DefaultForeColor`, `DefaultMargin`, `DefaultMaximumSize`, `DefaultMinimumSize`, `DefaultPadding`, `DefaultSize` (3), `DeviceDpi` (6), `DisplayRectangle` (1), `Disposing` (2), `DoDragDrop(object, DragDropEffects)` (2), `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)` (1), `DoDragDropAsJson<T>(T, DragDropEffects)`, `DoDragDropAsJson<T>(T, DragDropEffects, Bitmap, Point, bool)`, `Dock` (338), `DockChanged` (2), `DoubleClick` (5), `DpiChangedAfterParent` (1), `DpiChangedBeforeParent`, `DragDrop` (10), `DragEnter` (11), `DragLeave` (2), `DragOver` (5), `DrawToBitmap(Bitmap, Rectangle)`, `Enabled` (414), `EnabledChanged` (2), `EndInvoke(IAsyncResult)`, `Enter` (7), `FindForm()` (7), `Focus()` (38), `Focused` (16), `Font` (720), `FontChanged` (2), `FontHeight` (1), `ForeColor` (247), `ForeColorChanged` (2), `FromChildHandle(nint)` (3), `FromHandle(nint)` (1), `GetAccessibilityObjectById(int)`, `GetAutoSizeMode()`, `GetChildAtPoint(Point)` (1), `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GetContainerControl()`, `GetNextControl(Control, bool)`, `GetPreferredSize(Size)` (7), `GetScaledBounds(Rectangle, SizeF, BoundsSpecified)`, `GetTopLevel()`, `GiveFeedback` (7), `GotFocus` (5), `Handle` (76), `HandleCreated` (6), `HandleDestroyed` (5), `HasChildren`, `Height` (200), `HelpRequested` (2), `Hide()` (11), `InitLayout()`, `Invalidate()` (229), `Invalidate(Rectangle)` (9), `Invalidate(Rectangle, bool)` (1), `Invalidate(Region)`, `Invalidate(Region, bool)`, `Invalidate(bool)` (1), `Invalidated` (2), `Invoke(Action)` (2), `Invoke(Delegate)`, `Invoke<T>(Func<T>)`, `InvokeAsync(Action, CancellationToken)` (2), `InvokeAsync(Func<CancellationToken, ValueTask>, CancellationToken)` (2), `InvokeAsync<T>(Func<CancellationToken, ValueTask<T>>, CancellationToken)`, `InvokeAsync<T>(Func<T>, CancellationToken)`, `InvokeGotFocus(Control, EventArgs)`, `InvokeLostFocus(Control, EventArgs)`, `InvokeOnClick(Control, EventArgs)`, `InvokePaint(Control, PaintEventArgs)`, `InvokePaintBackground(Control, PaintEventArgs)`, `InvokeRequired` (4), `IsDisposed` (37), `IsHandleCreated` (5), `IsInputKey(Keys)` (2), `IsKeyLocked(Keys)`, `IsMirrored`, `IsMnemonic(char, string)`, `KeyDown` (17), `KeyPress` (80), `KeyUp` (5), `Layout` (4), `LayoutEngine`, `Leave` (4), `Left` (71), `Location` (2,863), `LocationChanged` (3), `LogicalToDeviceUnits(Size)`, `LogicalToDeviceUnits(int)`, `LostFocus` (7), `Margin` (231), `MarginChanged` (2), `MaximumSize` (11), `MinimumSize` (30), `ModifierKeys` (29), `MouseButtons` (3), `MouseCaptureChanged` (2), `MouseClick`, `MouseDoubleClick` (4), `MouseDown` (27), `MouseEnter` (8), `MouseHover` (2), `MouseLeave` (7), `MouseMove` (12), `MousePosition` (40), `MouseUp` (13), `MouseWheel` (4), `Move` (2), `Name` (3,191), `NotifyInvalidate(Rectangle)`, `OnAutoSizeChanged(EventArgs)`, `OnBackColorChanged(EventArgs)` (2), `OnBackgroundImageChanged(EventArgs)` (1), `OnBackgroundImageLayoutChanged(EventArgs)`, `OnBindingContextChanged(EventArgs)`, `OnCausesValidationChanged(EventArgs)`, `OnChangeUICues(UICuesEventArgs)`, `OnClick(EventArgs)` (8), `OnClientSizeChanged(EventArgs)` (2), `OnContextMenuStripChanged(EventArgs)`, `OnControlAdded(ControlEventArgs)`, `OnControlRemoved(ControlEventArgs)`, `OnCreateControl()` (20), `OnCursorChanged(EventArgs)`, `OnDataContextChanged(EventArgs)`, `OnDockChanged(EventArgs)`, `OnDpiChangedAfterParent(EventArgs)`, `OnDpiChangedBeforeParent(EventArgs)`, `OnDragDrop(DragEventArgs)` (2), `OnDragEnter(DragEventArgs)` (2), `OnDragLeave(EventArgs)` (2), `OnDragOver(DragEventArgs)` (4), `OnEnabledChanged(EventArgs)` (2), `OnEnter(EventArgs)` (6), `OnFontChanged(EventArgs)` (2), `OnForeColorChanged(EventArgs)`, `OnGiveFeedback(GiveFeedbackEventArgs)`, `OnGotFocus(EventArgs)` (16), `OnHandleCreated(EventArgs)` (9), `OnHandleDestroyed(EventArgs)`, `OnHelpRequested(HelpEventArgs)`, `OnInvalidated(InvalidateEventArgs)` (2), `OnKeyDown(KeyEventArgs)` (14), `OnKeyPress(KeyPressEventArgs)` (4), `OnKeyUp(KeyEventArgs)` (6), `OnLeave(EventArgs)` (2), `OnLocationChanged(EventArgs)`, `OnLostFocus(EventArgs)` (16), `OnMarginChanged(EventArgs)`, `OnMouseCaptureChanged(EventArgs)` (8), `OnMouseClick(MouseEventArgs)` (6), `OnMouseDown(MouseEventArgs)` (56), `OnMouseHover(EventArgs)` (6), `OnMouseLeave(EventArgs)` (34), `OnMouseMove(MouseEventArgs)` (52), `OnMouseUp(MouseEventArgs)` (45), `OnMouseWheel(MouseEventArgs)` (5), `OnMove(EventArgs)`, `OnPaddingChanged(EventArgs)`, `OnPaint(PaintEventArgs)` (107), `OnPaintBackground(PaintEventArgs)` (23), `OnParentBackColorChanged(EventArgs)`, `OnParentBackgroundImageChanged(EventArgs)`, `OnParentBindingContextChanged(EventArgs)`, `OnParentChanged(EventArgs)` (4), `OnParentCursorChanged(EventArgs)`, `OnParentDataContextChanged(EventArgs)`, `OnParentEnabledChanged(EventArgs)`, `OnParentFontChanged(EventArgs)`, `OnParentForeColorChanged(EventArgs)`, `OnParentRightToLeftChanged(EventArgs)`, `OnParentVisibleChanged(EventArgs)`, `OnQueryContinueDrag(QueryContinueDragEventArgs)`, `OnResize(EventArgs)` (32), `OnRightToLeftChanged(EventArgs)` (18), `OnSizeChanged(EventArgs)` (11), `OnSystemColorsChanged(EventArgs)`, `OnTabIndexChanged(EventArgs)` (2), `OnTabStopChanged(EventArgs)` (2), `OnTextChanged(EventArgs)` (19), `OnValidated(EventArgs)`, `OnValidating(CancelEventArgs)`, `OnVisibleChanged(EventArgs)` (2), `Padding` (101), `PaddingChanged`, `Paint` (23), `Parent` (69), `ParentChanged` (3), `PerformLayout()` (214), `PerformLayout(Control, string)`, `PointToClient(Point)` (62), `PointToScreen(Point)` (65), `PreferredSize`, `PreviewKeyDown` (2), `ProcessCmdKey(ref Message, Keys)` (6), `ProcessDialogKey(Keys)` (6), `ProcessKeyMessage(ref Message)` (2), `ProcessMnemonic(char)` (3), `ProductName`, `ProductVersion`, `QueryAccessibilityHelp` (2), `QueryContinueDrag` (2), `RectangleToClient(Rectangle)` (7), `RectangleToScreen(Rectangle)` (40), `Refresh()` (19), `Region` (31), `RescaleConstantsForDpi(int, int)`, `ResetBackColor()` (3), `ResetBindings()`, `ResetCursor()`, `ResetFont()`, `ResetForeColor()`, `ResetMouseEventArgs()` (3), `ResetRightToLeft()`, `ResetText()`, `Resize` (13), `ResumeLayout()` (30), `ResumeLayout(bool)` (644), `Right` (25), `RightToLeft` (230), `RightToLeftChanged` (2), `RtlTranslateAlignment(ContentAlignment)`, `RtlTranslateAlignment(HorizontalAlignment)`, `RtlTranslateAlignment(LeftRightAlignment)`, `RtlTranslateContent(ContentAlignment)`, `RtlTranslateHorizontal(HorizontalAlignment)`, `RtlTranslateLeftRight(LeftRightAlignment)`, `Scale(SizeF)` (2), `Scale(float)`, `Scale(float, float)` (1), `ScaleChildren`, `ScaleControl(SizeF, BoundsSpecified)` (4), `Select()` (10), `Select(bool, bool)`, `SelectNextControl(Control, bool, bool, bool, bool)` (1), `SendToBack()` (11), `SetAutoSizeMode(AutoSizeMode)`, `SetBounds(int, int, int, int)`, `SetBounds(int, int, int, int, BoundsSpecified)`, `SetBoundsCore(int, int, int, int, BoundsSpecified)` (4), `SetClientSizeCore(int, int)`, `SetTopLevel(bool)`, `SetVisibleCore(bool)`, `Show()` (55), `ShowFocusCues`, `ShowKeyboardCues`, `Size` (3,014), `SizeChanged` (9), `SizeFromClientSize(Size)`, `SuspendLayout()` (670), `SystemColorsChanged` (2), `TabIndex` (2,758), `TabIndexChanged` (2), `TabStop` (11), `TabStopChanged` (2), `Tag` (113), `Text` (3,127), `TextChanged` (110), `Top` (49), `TopLevelControl`, `Update()` (10), `UpdateBounds()`, `UpdateBounds(int, int, int, int)`, `UpdateBounds(int, int, int, int, int, int)`, `UseWaitCursor`, `Validated` (2), `Validating` (2), `Visible` (181), `VisibleChanged` (4), `Width` (244), `WndProc(ref Message)` (37)

#### `Control.ControlAccessibleObject` (2)

mapped: → `ControlAccessibleObject`

Mapped (6): every member; used: `.ctor(Control)` (2)

#### `Control.ControlCollection`

mapped: → `ControlCollection` (through `Control.Controls`)

Out of scope (1):

- `.ctor(Control)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Mapped (17): `Add(Control)` (2,847), `AddRange(params Control[])` (50), `Clear()` (1), `Contains(Control)` (1), `ContainsKey(string)`, `Find(string, bool)`, `GetChildIndex(Control)`, `GetChildIndex(Control, bool)`, `IndexOf(Control)` (1), `IndexOfKey(string)`, `Owner`, `Remove(Control)` (10), `RemoveAt(int)` (4), `RemoveByKey(string)`, `SetChildIndex(Control, int)` (10), `this[int]` (67), `this[string]` (2)

#### `ControlBindingsCollection` (3)

mapped: → `ControlBindingsCollection`

Mapped (15): every member; used: `.ctor(IBindableComponent)` (1), `Add(Binding)` (3), `Add(string, object, string, bool, DataSourceUpdateMode)` (4)

#### `ControlEventArgs`

mapped: → `ControlEventArgs`

Mapped (2): every member

#### `ControlEventHandler` (2)

mapped: → `System.EventHandler<ControlEventArgs>`

#### `ControlPaint` (5)

mapped: → `WinForms.Drawing.ControlPaint`

Out of scope (6):

- `CreateHBitmap16Bit(Bitmap, Color)`, `CreateHBitmapColorMask(Bitmap, nint)`, `CreateHBitmapTransparencyMask(Bitmap)`: Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects
- `DrawReversibleFrame(Rectangle, Color, FrameStyle)`, `DrawReversibleLine(Point, Point, Color)`, `FillReversibleRectangle(Rectangle, Color)`: reversible drawing straight onto the screen outside any window; Wayland and macOS give no client the screen, so draw the rubber band on the control's own canvas

Mapped (46): `ContrastControlDark`, `Dark(Color)`, `Dark(Color, float)`, `DarkDark(Color)`, `DrawBorder(Graphics, Rectangle, Color, ButtonBorderStyle)`, `DrawBorder(Graphics, Rectangle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle, Color, int, ButtonBorderStyle)` (1), `DrawBorder3D(Graphics, Rectangle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle)`, `DrawBorder3D(Graphics, Rectangle, Border3DStyle, Border3DSide)`, `DrawBorder3D(Graphics, int, int, int, int)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle)`, `DrawBorder3D(Graphics, int, int, int, int, Border3DStyle, Border3DSide)`, `DrawButton(Graphics, Rectangle, ButtonState)` (2), `DrawButton(Graphics, int, int, int, int, ButtonState)`, `DrawCaptionButton(Graphics, Rectangle, CaptionButton, ButtonState)`, `DrawCaptionButton(Graphics, int, int, int, int, CaptionButton, ButtonState)`, `DrawCheckBox(Graphics, Rectangle, ButtonState)`, `DrawCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawComboButton(Graphics, Rectangle, ButtonState)`, `DrawComboButton(Graphics, int, int, int, int, ButtonState)`, `DrawContainerGrabHandle(Graphics, Rectangle)`, `DrawFocusRectangle(Graphics, Rectangle)`, `DrawFocusRectangle(Graphics, Rectangle, Color, Color)`, `DrawGrabHandle(Graphics, Rectangle, bool, bool)`, `DrawGrid(Graphics, Rectangle, Size, Color)`, `DrawImageDisabled(Graphics, Image, int, int, Color)` (2), `DrawLockedFrame(Graphics, Rectangle, bool)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph)`, `DrawMenuGlyph(Graphics, Rectangle, MenuGlyph, Color, Color)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph)`, `DrawMenuGlyph(Graphics, int, int, int, int, MenuGlyph, Color, Color)`, `DrawMixedCheckBox(Graphics, Rectangle, ButtonState)`, `DrawMixedCheckBox(Graphics, int, int, int, int, ButtonState)`, `DrawRadioButton(Graphics, Rectangle, ButtonState)`, `DrawRadioButton(Graphics, int, int, int, int, ButtonState)`, `DrawScrollButton(Graphics, Rectangle, ScrollButton, ButtonState)`, `DrawScrollButton(Graphics, int, int, int, int, ScrollButton, ButtonState)`, `DrawSelectionFrame(Graphics, bool, Rectangle, Rectangle, Color)`, `DrawSizeGrip(Graphics, Color, Rectangle)`, `DrawSizeGrip(Graphics, Color, int, int, int, int)`, `DrawStringDisabled(Graphics, string, Font, Color, RectangleF, StringFormat)`, `DrawStringDisabled(IDeviceContext, string, Font, Color, Rectangle, TextFormatFlags)`, `DrawVisualStyleBorder(Graphics, Rectangle)`, `Light(Color)`, `Light(Color, float)`, `LightLight(Color)`

#### `ControlStyles` (159)

rewritten: goes with the `SetStyle` or `GetStyle` call it is an argument of

Rewritten (18):

- `AllPaintingInWmPaint` (22), `ApplyThemingImplicitly`, `CacheText`, `ContainerControl`, `DoubleBuffer` (7), `EnableNotifyMessage`, `FixedHeight`, `FixedWidth`, `Opaque` (1), `OptimizedDoubleBuffer` (36), `ResizeRedraw` (37), `Selectable` (14), `StandardClick`, `StandardDoubleClick`, `SupportsTransparentBackColor` (5), `UseTextForAccessibility`, `UserMouse` (2), `UserPaint` (35): goes with the `SetStyle` or `GetStyle` call it is an argument of

#### `ControlUpdateMode`

mapped: → `ControlUpdateMode`

Mapped (2): every member

#### `ConvertEventArgs`

mapped: → `ConvertEventArgs`

Mapped (3): every member

#### `ConvertEventHandler`

mapped: → `System.EventHandler<ConvertEventArgs>`

#### `CreateParams` (6)

out of scope: Win32 window class and style bits; each backend creates its own native widgets

Out of scope (12):

- `.ctor()`, `Caption`, `ClassName`, `ClassStyle`, `ExStyle` (1), `Height`, `Param`, `Parent`, `Style` (3), `Width`, `X`, `Y`: Win32 window class and style bits; each backend creates its own native widgets

#### `CurrencyManager` (5)

mapped: → `CurrencyManager`

Mapped (11): every member; used: `ListChanged` (1)

#### `Cursor` (79)

mapped: → `Cursor`

Out of scope (4):

- `.ctor(Type, string)`: a manifest resource found through a type's assembly, which is reflection; read the resource as a stream and pass it to `new Cursor(stream)`
- `.ctor(nint)`, `CopyHandle()`, `Handle`: the Win32 cursor handle (HCURSOR); each backend makes its own native cursor from a `Cursor`'s shape or pixels

Mapped (15): `.ctor(Stream)` (5), `.ctor(string)`, `Clip`, `Current` (9), `Dispose()`, `Draw(Graphics, Rectangle)`, `DrawStretched(Graphics, Rectangle)`, `Hide()` (1), `HotSpot`, `Position` (50), `Show()` (1), `Size`, `Tag`, `op_Equality(Cursor, Cursor)` (1), `op_Inequality(Cursor, Cursor)` (3)

#### `CursorConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes a control's cursor as the `Cursors` member it names

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes a control's cursor as the `Cursors` member it names

#### `Cursors` (312)

mapped: → `Cursors`

Rewritten (2):

- `Default` (140): `Cursors.Arrow`
- `WaitCursor` (7): `Cursors.Wait`

Mapped (26): `AppStarting`, `Arrow` (3), `Cross` (1), `HSplit` (2), `Hand` (16), `Help`, `IBeam` (104), `No` (6), `NoMove2D` (1), `NoMoveHoriz`, `NoMoveVert`, `PanEast` (1), `PanNE` (1), `PanNW` (1), `PanNorth` (1), `PanSE` (1), `PanSW` (1), `PanSouth` (1), `PanWest` (1), `SizeAll` (5), `SizeNESW` (5), `SizeNS` (5), `SizeNWSE` (2), `SizeWE` (5), `UpArrow`, `VSplit` (2)

#### `DataFormats` (27)

mapped: → `DataFormats`

Mapped (23): every member; used: `FileDrop` (15), `Html` (1), `OemText` (1), `Rtf` (3), `Text` (5), `UnicodeText` (2)

#### `DataFormats.Format`

mapped: → `DataFormats.Format`

Mapped (3): every member

#### `DataGrid`

mapped: → `DataGridView`

Out of scope (36):

- `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`: a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName`
- `ProcessGridKey(KeyEventArgs)`, `ProcessTabKey(Keys)`: an internal of a derived grid: the NativeForms grid handles its keys in `OnKeyDown`, paints in `OnPaint`, and keeps selection and the current cell behind `CurrentCell`, `Selected` and `ClearSelection`
- `OnBackButtonClicked(object, EventArgs)`, `OnNavigate(NavigateEventArgs)`, `OnShowParentDetailsButtonClicked(object, EventArgs)`: navigation to related rows, which DataGridView does not do: it shows one table
- `OnRowHeaderClick(EventArgs)`, `OnScroll(EventArgs)`: not virtual: a subclass calls it to raise the event, which the NativeForms grid raises only itself, from the mouse (`RowHeaderMouseClick`) and its scrolling (`Scroll`)
- `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackgroundColor()`, `ShouldSerializeCaptionBackColor()`, `ShouldSerializeCaptionForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderFont()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializeParentRowsBackColor()`, `ShouldSerializeParentRowsForeColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`: the Visual Studio designer's test whether to write a setting; the import writes what `InitializeComponent` sets, and the NativeForms designer writes what differs from the default itself
- `ListManager`: the `CurrencyManager` of the bound list in the form's `BindingContext`; DataGridView binds its `DataSource` itself, and its position is `SelectedRowIndex`
- `GetOutputTextDelimiter()`: the delimiter DataGrid puts between the cells it copies; DataGridView copies tab-separated text (`ClipboardCopyMode`)
- `HorizScrollBar`, `VertScrollBar`: the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing`
- `GridHScrolled(object, ScrollEventArgs)`, `GridVScrolled(object, ScrollEventArgs)`: the handler of the .NET Framework grid's own scroll bars; NativeForms paints its scroll bars and raises `Scroll`
- `ColumnStartedEditing(Control)`, `ColumnStartedEditing(Rectangle)`: the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing`
- `OnAllowNavigationChanged(EventArgs)`, `OnCaptionVisibleChanged(EventArgs)`, `OnFlatModeChanged(EventArgs)`, `OnParentRowsLabelStyleChanged(EventArgs)`, `OnParentRowsVisibleChanged(EventArgs)`: the raiser of the change event of a setting the import drops or moves onto the caption label; nothing calls it

Rewritten (63):

- `CancelEditing()`: a subclass's call is `CancelEdit()`; that is not virtual, so an override of it overrides nothing (#762)
- `ResetSelection()`: a subclass's call is `ClearSelection()` (#762)
- `RowHeaderClick`: a subclass's subscription goes to `RowHeaderMouseClick`, raised for the same clicks, whose arguments are an `EventArgs` the handler takes (#762)
- `OnBackgroundColorChanged(EventArgs)`: an override runs from the `BackgroundColorChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `BackButtonClick`, `Navigate`, `ShowParentDetailsButtonClick`: dropped: DataGridView shows one table and never navigates to related rows, so nothing raises it.
- `Collapse(int)`, `Expand(int)`, `NavigateBack()`, `NavigateTo(int, string)`: dropped: DataGridView shows one table and never navigates to related rows.
- `AllowNavigation`: dropped: DataGridView shows one table and offers no links to related rows, which is what AllowNavigation = false asks for.
- `BeginInit()`, `EndInit()`: dropped: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
- `LinkColor`, `LinkHoverColor`, `ResetLinkColor()`, `ResetLinkHoverColor()`: dropped: No links to related rows are shown.
- `ParentRowsBackColor`, `ParentRowsForeColor`, `ParentRowsLabelStyle`, `ParentRowsVisible`: dropped: Parent rows only show after navigating to related rows, which DataGridView does not do.
- `SubObjectsSiteChange(bool)`: dropped: Sites the table and column styles in the Visual Studio designer's container; the import folds them into the grid.
- `FlatMode`: dropped: The grid is drawn flat, in the theme.
- `AllowNavigationChanged`, `FlatModeChanged`, `ParentRowsLabelStyleChanged`, `ParentRowsVisibleChanged`: dropped: The setting is dropped, so it never changes.
- `this[int, int]`: the value of the cell at `[column, row]`: `grid[column, row].Value`, read or assigned (#762)
- `this[DataGridCell]`: the value of the cell at the `DataGridCell`'s column and row: `grid[cell.ColumnNumber, cell.RowNumber].Value`, read or assigned (#762)
- `AllowSorting`, `AlternatingBackColor`, `CaptionBackColor`, `CaptionFont`, `CaptionForeColor`, `CaptionText`, `CaptionVisible`, `CaptionVisibleChanged`, `CurrentRowIndex`, `DataMember`, `FirstVisibleColumn`, `PreferredColumnWidth`, `Select(int)`, `SetDataBinding(object, string)`, `TableStyles`: translated
- `Scroll`: translated: DataGridView's Scroll passes ScrollEventArgs, an EventArgs, so the handler method takes it; a handler held in an EventHandler variable does not convert.
- `SelectionBackColor`, `SelectionForeColor`: translated: The cells' default style; unset, the theme's.
- `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`: translated: The column and row headers' cell styles; unset, the theme's (the grid's font).
- `VisibleColumnCount`: translated: The columns on screen, the last one perhaps in part.
- `VisibleRowCount`: translated: The rows on screen, the last one perhaps in part.
- `CurrentCell`: translated: The selected row and the current column, as a DataGridCell of the compatibility package.
- `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`: translated: The theme's again.
- `ResetGridLineColor()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`: translated: The theme's colour.

Mapped (32): `.ctor()`, `BackgroundColor`, `BackgroundColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginEdit(DataGridColumnStyle, int)`, `BorderStyle`, `BorderStyleChanged`, `ColumnHeadersVisible`, `CurrentCellChanged`, `CursorChanged`, `DataSource`, `DataSourceChanged`, `EndEdit(DataGridColumnStyle, int, bool)`, `GetCellBounds(DataGridCell)`, `GetCellBounds(int, int)`, `GetCurrentCellBounds()`, `GridLineColor`, `GridLineStyle`, `HitTest(Point)`, `HitTest(int, int)`, `IsExpanded(int)`, `IsSelected(int)`, `OnCurrentCellChanged(EventArgs)`, `PreferredRowHeight`, `ReadOnly`, `ReadOnlyChanged`, `ResetAlternatingBackColor()`, `RowHeaderWidth`, `RowHeadersVisible`, `TextChanged`, `UnSelect(int)`

#### `DataGrid.HitTestInfo`

mapped: → `DataGridView.HitTestInfo`

Rewritten (2):

- `Column`: `ColumnIndex` of DataGridView's hit-test info (#762)
- `Row`: `RowIndex` of DataGridView's hit-test info (#762)

Mapped (2): `Nowhere`, `Type`

#### `DataGrid.HitTestType`

mapped: → `DataGridViewHitTestType`

Out of scope (4):

- `ColumnResize`, `RowResize`: DataGridView, the successor, reports no divider either: a point on a divider is in its header, and the grid resizes the band itself
- `Caption`, `ParentRows`: the caption is a Label of its own and there are no parent rows, so no point of the grid is on either

Mapped (4): `Cell`, `ColumnHeader`, `None`, `RowHeader`

#### `DataGridBoolColumn`

mapped: → `DataGridViewColumn`

Rewritten (8):

- `.ctor()`: `new DataGridViewCheckBoxColumn()`: a check column of the grid (#468)
- `AllowNull`: dropped: A check column has two states, which is what AllowNull = false asks for; a DBNull cell shows unchecked.
- `AllowNullChanged`, `FalseValueChanged`, `TrueValueChanged`: dropped: The setting is folded into the column's selectors at import, so it never changes.
- `FalseValue`, `NullValue`, `TrueValue`: translated

Mapped (2): `.ctor(PropertyDescriptor)`, `.ctor(PropertyDescriptor, bool)`

#### `DataGridCell`

mapped: → `WinForms.DataGridCell`

Mapped (3): every member

#### `DataGridColumnStyle`

mapped: → `DataGridViewColumn`

Out of scope (28):

- `CreateHeaderAccessibleObject()`, `HeaderAccessibleObject`: the column header element of the removed .NET Framework `DataGrid`; the grid converts to `DataGridView`, which publishes its column headers itself
- `.ctor()`: the constructor of the abstract base of custom column styles; the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing`
- `Abort(int)`, `BeginUpdate()`, `CheckValidDataSource(CurrencyManager)`, `ColumnStartedEditing(Control)`, `Commit(CurrencyManager, int)`, `ConcedeFocus()`, `Edit(CurrencyManager, int, Rectangle, bool)`, `Edit(CurrencyManager, int, Rectangle, bool, string)`, `Edit(CurrencyManager, int, Rectangle, bool, string, bool)`, `EndUpdate()`, `EnterNullValue()`, `FontHeight`, `GetColumnValueAtRow(CurrencyManager, int)`, `GetMinimumHeight()`, `GetPreferredHeight(Graphics, object)`, `GetPreferredSize(Graphics, object)`, `Invalidate()`, `Paint(Graphics, Rectangle, CurrencyManager, int)`, `Paint(Graphics, Rectangle, CurrencyManager, int, Brush, Brush, bool)`, `Paint(Graphics, Rectangle, CurrencyManager, int, bool)`, `ReleaseHostedControl()`, `SetColumnValueAtRow(CurrencyManager, int, object)`, `SetDataGrid(DataGrid)`, `SetDataGridInColumn(DataGrid)`, `UpdateUI(CurrencyManager, int, string)`: the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing`

Rewritten (13):

- `FontChanged`: dropped: A column style has no font of its own: the grid's font applies to every column.
- `PropertyDescriptor`: dropped: Set by the grid at run time from MappingName; the column reads the field by name.
- `PropertyDescriptorChanged`: dropped: The column reads the field by MappingName and is given no property descriptor, so this never changes.
- `MappingNameChanged`, `NullTextChanged`: dropped: The setting is folded into the column's selectors at import, so it never changes.
- `AlignmentChanged`, `HeaderTextChanged`, `MappingName`, `NullText`, `ReadOnlyChanged`, `ResetHeaderText()`, `WidthChanged`: translated
- `DataGridTableStyle`: translated: The grid the column is in, which the table style is folded into.

Mapped (5): `.ctor(PropertyDescriptor)`, `Alignment`, `HeaderText`, `ReadOnly`, `Width`

#### `DataGridColumnStyle.CompModSwitches`

out of scope: a trace switch of the .NET Framework grid's own column editing, for debugging WinForms itself

Out of scope (2):

- `.ctor()`, `DGEditColumnEditing`: a trace switch of the .NET Framework grid's own column editing, for debugging WinForms itself

#### `DataGridColumnStyle.DataGridColumnHeaderAccessibleObject`

out of scope: the column header element of the removed .NET Framework `DataGrid`; the grid converts to `DataGridView`, which publishes its column headers itself

Out of scope (3):

- `.ctor()`, `.ctor(DataGridColumnStyle)`, `Owner`: the column header element of the removed .NET Framework `DataGrid`; the grid converts to `DataGridView`, which publishes its column headers itself

#### `DataGridLineStyle`

mapped: → `WinForms.DataGridLineStyle`

Mapped (2): every member

#### `DataGridParentRowsLabelStyle`

mapped: → `WinForms.DataGridParentRowsLabelStyle`

Mapped (4): every member

#### `DataGridPreferredColumnWidthTypeConverter`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `DataGridTableStyle`

mapped: → `DataGridView`

Out of scope (25):

- `CreateGridColumn(PropertyDescriptor)`, `CreateGridColumn(PropertyDescriptor, bool)`: a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName`
- `.ctor(CurrencyManager)`, `.ctor(bool)`, `DefaultTableStyle`: a table style made from a binding context's `CurrencyManager`, or DataGrid's default one; the import folds the designer's table style into the grid, whose own settings are the default
- `OnAllowSortingChanged(EventArgs)`, `OnAlternatingBackColorChanged(EventArgs)`, `OnColumnHeadersVisibleChanged(EventArgs)`, `OnGridLineStyleChanged(EventArgs)`, `OnLinkColorChanged(EventArgs)`, `OnLinkHoverColorChanged(EventArgs)`, `OnMappingNameChanged(EventArgs)`, `OnPreferredColumnWidthChanged(EventArgs)`, `OnRowHeadersVisibleChanged(EventArgs)`, `ShouldSerializeAlternatingBackColor()`, `ShouldSerializeBackColor()`, `ShouldSerializeForeColor()`, `ShouldSerializeGridLineColor()`, `ShouldSerializeHeaderBackColor()`, `ShouldSerializeHeaderForeColor()`, `ShouldSerializeLinkColor()`, `ShouldSerializeLinkHoverColor()`, `ShouldSerializePreferredRowHeight()`, `ShouldSerializeSelectionBackColor()`, `ShouldSerializeSelectionForeColor()`: the table style is folded into the grid at import, so no table style exists at run time to raise, override or test this

Rewritten (43):

- `OnHeaderBackColorChanged(EventArgs)`, `OnHeaderFontChanged(EventArgs)`, `OnHeaderForeColorChanged(EventArgs)`: an override runs from the `ColumnHeaderDefaultCellStyleChanged` event
- `OnSelectionBackColorChanged(EventArgs)`, `OnSelectionForeColorChanged(EventArgs)`: an override runs from the `DefaultCellStyleChanged` event
- `OnGridLineColorChanged(EventArgs)`: an override runs from the `GridColorChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `OnRowHeaderWidthChanged(EventArgs)`: an override runs from the `RowHeaderWidthChanged` event
- `OnPreferredRowHeightChanged(EventArgs)`: an override runs from the `RowHeightChanged` event
- `LinkColor`, `LinkHoverColor`, `ResetLinkColor()`, `ResetLinkHoverColor()`: dropped: No links to related rows are shown.
- `AllowSortingChanged`, `AlternatingBackColorChanged`, `ColumnHeadersVisibleChanged`, `GridLineStyleChanged`, `LinkColorChanged`, `LinkHoverColorChanged`, `MappingNameChanged`, `PreferredColumnWidthChanged`, `RowHeadersVisibleChanged`: dropped: The table style is folded into the grid at import, which raises no event for this setting.
- `AllowSorting`, `AlternatingBackColor`, `DataGrid`, `MappingName`, `PreferredColumnWidth`: translated
- `BackColor`, `ForeColor`, `SelectionBackColor`, `SelectionForeColor`: translated: The cells' default style; unset, the theme's.
- `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`: translated: The column and row headers' cell styles; unset, the theme's (the grid's font).
- `GridColumnStyles`: translated: The grid's columns, in order; the designer's AddRange adds them.
- `ResetHeaderBackColor()`, `ResetHeaderFont()`, `ResetHeaderForeColor()`: translated: The theme's again.
- `ResetBackColor()`, `ResetForeColor()`, `ResetGridLineColor()`, `ResetSelectionBackColor()`, `ResetSelectionForeColor()`: translated: The theme's colour.

Mapped (24): `.ctor()`, `BackColorChanged`, `BeginEdit(DataGridColumnStyle, int)`, `ColumnHeadersVisible`, `EndEdit(DataGridColumnStyle, int, bool)`, `ForeColorChanged`, `GridLineColor`, `GridLineColorChanged`, `GridLineStyle`, `HeaderBackColorChanged`, `HeaderFontChanged`, `HeaderForeColorChanged`, `OnBackColorChanged(EventArgs)`, `OnForeColorChanged(EventArgs)`, `PreferredRowHeight`, `PreferredRowHeightChanged`, `ReadOnly`, `ReadOnlyChanged`, `ResetAlternatingBackColor()`, `RowHeaderWidth`, `RowHeaderWidthChanged`, `RowHeadersVisible`, `SelectionBackColorChanged`, `SelectionForeColorChanged`

#### `DataGridTextBox`

out of scope: the edit box a DataGridTextBoxColumn hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out

Out of scope (3):

- `.ctor()`, `IsInEditOrNavigateMode`, `SetDataGrid(DataGrid)`: the edit box a DataGridTextBoxColumn hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out

#### `DataGridTextBoxColumn`

mapped: → `DataGridViewColumn`

Out of scope (6):

- `.ctor(PropertyDescriptor, string, bool)`: a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName`
- `TextBox`: the edit box the column hosts; DataGridView hosts its own editor, which `EditingControlShowing` hands out
- `EndEdit()`, `HideEditBox()`, `PaintText(Graphics, Rectangle, string, Brush, Brush, bool)`, `PaintText(Graphics, Rectangle, string, bool)`: the painting and editing contract of a custom column style, which DataGrid drives with its `CurrencyManager`; a NativeForms column takes its cells' look and editor from its `Kind`, and custom drawing and editing go through the grid's `CellPainting` and `EditingControlShowing`

Rewritten (3):

- `.ctor()`: `new DataGridViewTextBoxColumn()`: a text column of the grid (#468)
- `Format`, `FormatInfo`: translated

Mapped (3): `.ctor(PropertyDescriptor)`, `.ctor(PropertyDescriptor, bool)`, `.ctor(PropertyDescriptor, string)`

#### `DataGridView` (38)

mapped: → `DataGridView`

Out of scope (45):

- `OnDataError(bool, DataGridViewDataErrorEventArgs)`: NeedsAttention: a two-argument raiser; the importer relays only a one-argument `OnX(e)` override from its event, so code subscribes to `DataError` instead
- `OnRowStateChanged(int, DataGridViewRowStateChangedEventArgs)`: NeedsAttention: a two-argument raiser; the importer relays only a one-argument `OnX(e)` override from its event, so code subscribes to `RowStateChanged` instead
- `OnColumnDividerWidthChanged(DataGridViewColumnEventArgs)`, `OnRowDividerHeightChanged(DataGridViewRowEventArgs)`: NeedsAttention: the raiser of an event NativeForms renames or drops (see its mapping row); the importer relays an override only from a same-named event, so code subscribes to the event instead
- `CreateColumnsInstance()`, `CreateRowsInstance()`: a collection factory of a derived grid; the grid's `Columns` and `Rows` are its own and are not replaced
- `PaintBackground(Graphics, Rectangle, Rectangle)`, `ProcessAKey(Keys)`, `ProcessControlShiftF10Keys(Keys)`, `ProcessDataGridViewKey(KeyEventArgs)`, `ProcessDeleteKey(Keys)`, `ProcessDownKey(Keys)`, `ProcessEndKey(Keys)`, `ProcessEnterKey(Keys)`, `ProcessEscapeKey(Keys)`, `ProcessF2Key(Keys)`, `ProcessF3Key(Keys)`, `ProcessHomeKey(Keys)`, `ProcessInsertKey(Keys)`, `ProcessLeftKey(Keys)`, `ProcessNextKey(Keys)`, `ProcessPriorKey(Keys)`, `ProcessRightKey(Keys)`, `ProcessSpaceKey(Keys)`, `ProcessTabKey(Keys)`, `ProcessUpKey(Keys)`, `ProcessZeroKey(Keys)`, `SetCurrentCellAddressCore(int, int, bool, bool, bool)`, `SetSelectedCellCore(int, int, bool)`, `SetSelectedColumnCore(int, bool)`, `SetSelectedRowCore(int, bool)`: an internal of a derived grid: the NativeForms grid handles its keys in `OnKeyDown`, paints in `OnPaint`, and keeps selection and the current cell behind `CurrentCell`, `Selected` and `ClearSelection`
- `OnCellStyleContentChanged(DataGridViewCellStyleContentChangedEventArgs)`: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report
- `AdjustColumnHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool)`, `AdjustedTopLeftHeaderBorderStyle`, `AdvancedCellBorderStyle`, `AdvancedColumnHeadersBorderStyle`, `AdvancedRowHeadersBorderStyle`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`
- `OnRowUnshared(DataGridViewRowEventArgs)`: rows are never shared in NativeForms, so none is unshared: a row is a view of its item
- `this[int, int] (set)`, `this[string, int] (set)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`
- `EditingPanel`, `HorizontalScrollBar`, `UserSetCursor`, `VerticalScrollBar`: the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing`
- `TopLeftHeaderCell`: the top-left corner header holds no value or style in NativeForms: it paints from the theme

Rewritten (69):

- `OnAllowUserToAddRowsChanged(EventArgs)`: an override runs from the `AllowUserToAddRowsChanged` event
- `OnAllowUserToDeleteRowsChanged(EventArgs)`: an override runs from the `AllowUserToDeleteRowsChanged` event
- `OnAllowUserToOrderColumnsChanged(EventArgs)`: an override runs from the `AllowUserToOrderColumnsChanged` event
- `OnAllowUserToResizeColumnsChanged(EventArgs)`: an override runs from the `AllowUserToResizeColumnsChanged` event
- `OnAllowUserToResizeRowsChanged(EventArgs)`: an override runs from the `AllowUserToResizeRowsChanged` event
- `OnAlternatingRowsDefaultCellStyleChanged(EventArgs)`: an override runs from the `AlternatingRowsDefaultCellStyleChanged` event
- `OnAutoGenerateColumnsChanged(EventArgs)`: an override runs from the `AutoGenerateColumnsChanged` event
- `OnAutoSizeColumnModeChanged(DataGridViewAutoSizeColumnModeEventArgs)`: an override runs from the `AutoSizeColumnModeChanged` event
- `OnAutoSizeColumnsModeChanged(DataGridViewAutoSizeColumnsModeEventArgs)`: an override runs from the `AutoSizeColumnsModeChanged` event
- `OnAutoSizeRowsModeChanged(DataGridViewAutoSizeModeEventArgs)`: an override runs from the `AutoSizeRowsModeChanged` event
- `OnBackgroundColorChanged(EventArgs)`: an override runs from the `BackgroundColorChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnCellBorderStyleChanged(EventArgs)`: an override runs from the `CellBorderStyleChanged` event
- `OnCellContextMenuStripChanged(DataGridViewCellEventArgs)`: an override runs from the `CellContextMenuStripChanged` event
- `OnCellContextMenuStripNeeded(DataGridViewCellContextMenuStripNeededEventArgs)`: an override runs from the `CellContextMenuStripNeeded` event
- `OnCellEnter(DataGridViewCellEventArgs)`: an override runs from the `CellEnter` event
- `OnCellErrorTextChanged(DataGridViewCellEventArgs)`: an override runs from the `CellErrorTextChanged` event
- `OnCellLeave(DataGridViewCellEventArgs)`: an override runs from the `CellLeave` event
- `OnCellStateChanged(DataGridViewCellStateChangedEventArgs)`: an override runs from the `CellStateChanged` event
- `OnCellStyleChanged(DataGridViewCellEventArgs)`: an override runs from the `CellStyleChanged` event
- `OnCellToolTipTextChanged(DataGridViewCellEventArgs)`: an override runs from the `CellToolTipTextChanged` event
- `OnCellToolTipTextNeeded(DataGridViewCellToolTipTextNeededEventArgs)`: an override runs from the `CellToolTipTextNeeded` event
- `OnColumnAdded(DataGridViewColumnEventArgs)`: an override runs from the `ColumnAdded` event
- `OnColumnContextMenuStripChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnContextMenuStripChanged` event
- `OnColumnDataPropertyNameChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDataPropertyNameChanged` event
- `OnColumnDefaultCellStyleChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDefaultCellStyleChanged` event
- `OnColumnDisplayIndexChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnDisplayIndexChanged` event
- `OnColumnHeadersBorderStyleChanged(EventArgs)`: an override runs from the `ColumnHeaderBorderStyleChanged` event
- `OnColumnHeaderCellChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnHeaderCellChanged` event
- `OnColumnHeadersDefaultCellStyleChanged(EventArgs)`: an override runs from the `ColumnHeaderDefaultCellStyleChanged` event
- `OnColumnHeadersHeightChanged(EventArgs)`: an override runs from the `ColumnHeaderHeightChanged` event
- `OnColumnHeadersHeightSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`: an override runs from the `ColumnHeaderHeightSizeModeChanged` event
- `OnColumnMinimumWidthChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnMinimumWidthChanged` event
- `OnColumnNameChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnNameChanged` event
- `OnColumnRemoved(DataGridViewColumnEventArgs)`: an override runs from the `ColumnRemoved` event
- `OnColumnSortModeChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnSortModeChanged` event
- `OnColumnStateChanged(DataGridViewColumnStateChangedEventArgs)`: an override runs from the `ColumnStateChanged` event
- `OnColumnToolTipTextChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnToolTipTextChanged` event
- `OnColumnWidthChanged(DataGridViewColumnEventArgs)`: an override runs from the `ColumnWidthChanged` event
- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnDefaultCellStyleChanged(EventArgs)`: an override runs from the `DefaultCellStyleChanged` event
- `OnEditModeChanged(EventArgs)`: an override runs from the `EditModeChanged` event
- `OnGridColorChanged(EventArgs)`: an override runs from the `GridColorChanged` event
- `OnMultiSelectChanged(EventArgs)`: an override runs from the `MultiSelectChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `OnRowContextMenuStripChanged(DataGridViewRowEventArgs)`: an override runs from the `RowContextMenuStripChanged` event
- `OnRowContextMenuStripNeeded(DataGridViewRowContextMenuStripNeededEventArgs)`: an override runs from the `RowContextMenuStripNeeded` event
- `OnRowDefaultCellStyleChanged(DataGridViewRowEventArgs)`: an override runs from the `RowDefaultCellStyleChanged` event
- `OnRowDirtyStateNeeded(QuestionEventArgs)`: an override runs from the `RowDirtyStateNeeded` event
- `OnRowEnter(DataGridViewCellEventArgs)`: an override runs from the `RowEnter` event
- `OnRowErrorTextChanged(DataGridViewRowEventArgs)`: an override runs from the `RowErrorTextChanged` event
- `OnRowHeadersBorderStyleChanged(EventArgs)`: an override runs from the `RowHeaderBorderStyleChanged` event
- `OnRowHeaderCellChanged(DataGridViewRowEventArgs)`: an override runs from the `RowHeaderCellChanged` event
- `OnRowHeadersDefaultCellStyleChanged(EventArgs)`: an override runs from the `RowHeaderDefaultCellStyleChanged` event
- `OnRowHeadersWidthChanged(EventArgs)`: an override runs from the `RowHeaderWidthChanged` event
- `OnRowHeadersWidthSizeModeChanged(DataGridViewAutoSizeModeEventArgs)`: an override runs from the `RowHeaderWidthSizeModeChanged` event
- `OnRowHeightChanged(DataGridViewRowEventArgs)`: an override runs from the `RowHeightChanged` event
- `OnRowHeightInfoNeeded(DataGridViewRowHeightInfoNeededEventArgs)`: an override runs from the `RowHeightInfoNeeded` event
- `OnRowHeightInfoPushed(DataGridViewRowHeightInfoPushedEventArgs)`: an override runs from the `RowHeightInfoPushed` event
- `OnRowLeave(DataGridViewCellEventArgs)`: an override runs from the `RowLeave` event
- `OnRowMinimumHeightChanged(DataGridViewRowEventArgs)`: an override runs from the `RowMinimumHeightChanged` event
- `OnRowsDefaultCellStyleChanged(EventArgs)`: an override runs from the `RowsDefaultCellStyleChanged` event
- `OnScroll(ScrollEventArgs)`: an override runs from the `Scroll` event
- `CellStyleContentChanged`: dropped: A DataGridViewCellStyle is a value, so no style changes in place; a changed one is assigned whole and raises that level's style-changed event.
- `ColumnDividerWidthChanged`: dropped: Columns have no divider of their own, so it never changes.
- `StyleChanged`: dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `RowDividerHeightChanged`: dropped: Rows have no divider of their own, so it never changes.
- `RowUnshared`: dropped: The grid keeps no row objects, so no row is shared or ever unshared.
- `ColumnCount` (16): read: `Columns.Count`

Mapped (289): `.ctor()` (18), `AccessibilityNotifyCurrentCellChanged(Point)`, `AllowUserToAddRows` (4), `AllowUserToAddRowsChanged`, `AllowUserToDeleteRows` (4), `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumns` (1), `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumns` (3), `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRows` (3), `AllowUserToResizeRowsChanged`, `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AreAllCellsSelected(bool)`, `AutoGenerateColumns`, `AutoGenerateColumnsChanged`, `AutoResizeColumn(int)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode)`, `AutoResizeColumn(int, DataGridViewAutoSizeColumnMode, bool)`, `AutoResizeColumnHeadersHeight()`, `AutoResizeColumnHeadersHeight(bool, bool)`, `AutoResizeColumnHeadersHeight(int)`, `AutoResizeColumnHeadersHeight(int, bool, bool)`, `AutoResizeColumns()`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode)`, `AutoResizeColumns(DataGridViewAutoSizeColumnsMode, bool)`, `AutoResizeRow(int)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode)`, `AutoResizeRow(int, DataGridViewAutoSizeRowMode, bool)`, `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode)` (2), `AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode)`, `AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode, bool, bool)`, `AutoResizeRows()`, `AutoResizeRows(DataGridViewAutoSizeRowsMode)`, `AutoResizeRows(DataGridViewAutoSizeRowsMode, bool)`, `AutoResizeRows(int, int, DataGridViewAutoSizeRowMode, bool)`, `AutoSizeColumnModeChanged`, `AutoSizeColumnsMode`, `AutoSizeColumnsModeChanged`, `AutoSizeRowsMode` (1), `AutoSizeRowsModeChanged`, `BackColorChanged`, `BackgroundColor` (2), `BackgroundColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginEdit(bool)`, `BorderStyle` (1), `BorderStyleChanged`, `CancelEdit()`, `CancelRowEdit` (1), `CellBeginEdit` (1), `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellContentDoubleClick`, `CellContextMenuStripChanged`, `CellContextMenuStripNeeded`, `CellDoubleClick`, `CellEndEdit` (1), `CellEnter`, `CellErrorTextChanged`, `CellErrorTextNeeded`, `CellFormatting`, `CellLeave`, `CellMouseClick` (1), `CellMouseDoubleClick`, `CellMouseDown`, `CellMouseEnter`, `CellMouseLeave`, `CellMouseMove`, `CellMouseUp`, `CellPainting` (1), `CellParsing`, `CellStateChanged`, `CellStyleChanged`, `CellToolTipTextChanged`, `CellToolTipTextNeeded`, `CellValidated`, `CellValidating`, `CellValueChanged`, `CellValueNeeded` (3), `CellValuePushed` (1), `ClearSelection()`, `ClearSelection(int, int, bool)`, `ClipboardCopyMode`, `ColumnAdded`, `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnDisplayIndexChanged`, `ColumnDividerDoubleClick`, `ColumnHeaderCellChanged`, `ColumnHeaderMouseClick`, `ColumnHeaderMouseDoubleClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle` (8), `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight` (2), `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode` (14), `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible` (2), `ColumnMinimumWidthChanged`, `ColumnNameChanged`, `ColumnRemoved`, `ColumnSortModeChanged`, `ColumnStateChanged`, `ColumnToolTipTextChanged`, `ColumnWidthChanged`, `Columns` (38), `CommitEdit(DataGridViewDataErrorContexts)`, `CurrentCell` (7), `CurrentCellAddress` (1), `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `CurrentRow`, `DataBindingComplete`, `DataError`, `DataMember` (3), `DataMemberChanged`, `DataSource` (16), `DataSourceChanged`, `DefaultCellStyle` (5), `DefaultCellStyleChanged`, `DefaultValuesNeeded`, `DisplayedColumnCount(bool)`, `DisplayedRowCount(bool)`, `EditMode`, `EditModeChanged`, `EditingControl` (1), `EditingControlShowing` (1), `EnableHeadersVisualStyles`, `EndEdit()`, `EndEdit(DataGridViewDataErrorContexts)`, `FirstDisplayedCell`, `FirstDisplayedScrollingColumnHiddenWidth`, `FirstDisplayedScrollingColumnIndex`, `FirstDisplayedScrollingRowIndex`, `FontChanged`, `ForeColorChanged`, `GetCellCount(DataGridViewElementStates)`, `GetCellDisplayRectangle(int, int, bool)` (3), `GetClipboardContent()`, `GetColumnDisplayRectangle(int, bool)`, `GetRowDisplayRectangle(int, bool)`, `GridColor` (2), `GridColorChanged`, `HitTest(int, int)`, `HorizontalScrollingOffset`, `InvalidateCell(DataGridViewCell)`, `InvalidateCell(int, int)`, `InvalidateColumn(int)`, `InvalidateRow(int)`, `IsCurrentCellDirty` (1), `IsCurrentCellInEditMode` (1), `IsCurrentRowDirty`, `MultiSelect` (2), `MultiSelectChanged`, `NewRowIndex`, `NewRowNeeded` (1), `NotifyCurrentCellDirty(bool)` (1), `OnCancelRowEdit(QuestionEventArgs)`, `OnCellBeginEdit(DataGridViewCellCancelEventArgs)`, `OnCellClick(DataGridViewCellEventArgs)`, `OnCellContentClick(DataGridViewCellEventArgs)`, `OnCellContentDoubleClick(DataGridViewCellEventArgs)`, `OnCellDoubleClick(DataGridViewCellEventArgs)`, `OnCellEndEdit(DataGridViewCellEventArgs)`, `OnCellErrorTextNeeded(DataGridViewCellErrorTextNeededEventArgs)`, `OnCellFormatting(DataGridViewCellFormattingEventArgs)`, `OnCellMouseClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCellMouseDown(DataGridViewCellMouseEventArgs)`, `OnCellMouseEnter(DataGridViewCellEventArgs)`, `OnCellMouseLeave(DataGridViewCellEventArgs)`, `OnCellMouseMove(DataGridViewCellMouseEventArgs)`, `OnCellMouseUp(DataGridViewCellMouseEventArgs)`, `OnCellPainting(DataGridViewCellPaintingEventArgs)`, `OnCellParsing(DataGridViewCellParsingEventArgs)`, `OnCellValidated(DataGridViewCellEventArgs)`, `OnCellValidating(DataGridViewCellValidatingEventArgs)`, `OnCellValueChanged(DataGridViewCellEventArgs)`, `OnCellValueNeeded(DataGridViewCellValueEventArgs)`, `OnCellValuePushed(DataGridViewCellValueEventArgs)`, `OnColumnDividerDoubleClick(DataGridViewColumnDividerDoubleClickEventArgs)`, `OnColumnHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnColumnHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnCurrentCellChanged(EventArgs)`, `OnCurrentCellDirtyStateChanged(EventArgs)`, `OnDataBindingComplete(DataGridViewBindingCompleteEventArgs)`, `OnDataMemberChanged(EventArgs)`, `OnDefaultValuesNeeded(DataGridViewRowEventArgs)`, `OnEditingControlShowing(DataGridViewEditingControlShowingEventArgs)`, `OnNewRowNeeded(DataGridViewRowEventArgs)`, `OnRowDividerDoubleClick(DataGridViewRowDividerDoubleClickEventArgs)`, `OnRowErrorTextNeeded(DataGridViewRowErrorTextNeededEventArgs)`, `OnRowHeaderMouseClick(DataGridViewCellMouseEventArgs)`, `OnRowHeaderMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnRowPostPaint(DataGridViewRowPostPaintEventArgs)`, `OnRowPrePaint(DataGridViewRowPrePaintEventArgs)`, `OnRowValidated(DataGridViewCellEventArgs)`, `OnRowValidating(DataGridViewCellCancelEventArgs)`, `OnRowsAdded(DataGridViewRowsAddedEventArgs)`, `OnRowsRemoved(DataGridViewRowsRemovedEventArgs)`, `OnSelectionChanged(EventArgs)`, `OnSortCompare(DataGridViewSortCompareEventArgs)`, `OnSorted(EventArgs)`, `OnUserAddedRow(DataGridViewRowEventArgs)`, `OnUserDeletedRow(DataGridViewRowEventArgs)`, `OnUserDeletingRow(DataGridViewRowCancelEventArgs)`, `Padding`, `PaddingChanged`, `ReadOnly` (2), `ReadOnlyChanged`, `RefreshEdit()`, `RowContextMenuStripChanged`, `RowContextMenuStripNeeded`, `RowCount` (13), `RowDefaultCellStyleChanged`, `RowDirtyStateNeeded` (1), `RowDividerDoubleClick`, `RowEnter`, `RowErrorTextChanged`, `RowErrorTextNeeded`, `RowHeaderCellChanged`, `RowHeaderMouseClick`, `RowHeaderMouseDoubleClick`, `RowHeadersBorderStyle` (1), `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle` (3), `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible` (3), `RowHeadersWidth` (2), `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode` (1), `RowHeadersWidthSizeModeChanged`, `RowHeightChanged`, `RowHeightInfoNeeded`, `RowHeightInfoPushed`, `RowLeave`, `RowMinimumHeightChanged`, `RowPostPaint`, `RowPrePaint`, `RowStateChanged`, `RowTemplate` (6), `RowValidated` (1), `RowValidating`, `Rows` (51), `RowsAdded` (1), `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `RowsRemoved`, `Scroll` (1), `ScrollBars` (2), `SelectAll()`, `SelectedCells` (7), `SelectedColumns`, `SelectedRows`, `SelectionChanged`, `SelectionMode` (2), `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `Sort(DataGridViewColumn, ListSortDirection)`, `Sort(IComparer)`, `SortCompare`, `SortOrder`, `Sorted`, `SortedColumn`, `StandardTab`, `TextChanged`, `UpdateCellErrorText(int, int)`, `UpdateCellValue(int, int)`, `UpdateRowErrorText(int)`, `UpdateRowErrorText(int, int)`, `UpdateRowHeightInfo(int, bool)`, `UserAddedRow`, `UserDeletedRow`, `UserDeletingRow` (1), `VerticalScrollingOffset`, `VirtualMode` (3), `this[int, int]` (5), `this[string, int]`

#### `DataGridView.DataGridViewAccessibleObject`

mapped: → `DataGridView.DataGridViewAccessibleObject`

Mapped (1): every member

#### `DataGridView.DataGridViewControlCollection`

out of scope: the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing`

Out of scope (3):

- `.ctor(DataGridView)`, `CopyTo(Control[], int)`, `Insert(int, Control)`: the grid's WinForms child controls; NativeForms paints its scroll bars and hosts the editor itself: scroll with `FirstDisplayedScrollingRowIndex` and `HorizontalScrollingOffset`, style the editor in `EditingControlShowing`

#### `DataGridView.DataGridViewTopRowAccessibleObject`

mapped: → `DataGridView.DataGridViewTopRowAccessibleObject`

Mapped (3): every member

#### `DataGridView.HitTestInfo`

mapped: → `DataGridView.HitTestInfo`

Mapped (6): every member

#### `DataGridViewAdvancedBorderStyle`

out of scope: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`

Out of scope (6):

- `.ctor()`, `All`, `Bottom`, `Left`, `Right`, `Top`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`

#### `DataGridViewAdvancedCellBorderStyle`

out of scope: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`

Out of scope (8):

- `Inset`, `InsetDouble`, `None`, `NotSet`, `Outset`, `OutsetDouble`, `OutsetPartial`, `Single`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`

#### `DataGridViewAutoSizeColumnMode` (2)

mapped: → `DataGridViewAutoSizeColumnMode`

Mapped (8): every member; used: `Fill` (2)

#### `DataGridViewAutoSizeColumnModeEventArgs`

mapped: → `DataGridViewAutoSizeColumnModeEventArgs`

Mapped (3): every member

#### `DataGridViewAutoSizeColumnModeEventHandler`

mapped: → `System.EventHandler<DataGridViewAutoSizeColumnModeEventArgs>`

#### `DataGridViewAutoSizeColumnsMode`

mapped: → `DataGridViewAutoSizeColumnMode`

Mapped (7): every member

#### `DataGridViewAutoSizeColumnsModeEventArgs`

mapped: → `System.EventArgs`

Out of scope (2):

- `.ctor(DataGridViewAutoSizeColumnMode[])`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)
- `PreviousModes`: the importer types these handlers' arguments as `EventArgs`: NativeForms raises a mode change without the previous mode, which a handler keeps itself

#### `DataGridViewAutoSizeColumnsModeEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `DataGridViewAutoSizeModeEventArgs`

mapped: → `System.EventArgs`

Out of scope (2):

- `.ctor(bool)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)
- `PreviousModeAutoSized`: the importer types these handlers' arguments as `EventArgs`: NativeForms raises a mode change without the previous mode, which a handler keeps itself

#### `DataGridViewAutoSizeModeEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `DataGridViewAutoSizeRowMode`

mapped: → `DataGridViewAutoSizeRowMode`

Mapped (3): every member

#### `DataGridViewAutoSizeRowsMode` (1)

mapped: → `DataGridViewAutoSizeRowsMode`

Mapped (7): every member; used: `AllCells` (1)

#### `DataGridViewBand`

out of scope: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own

Out of scope (6):

- `DefaultHeaderCellType`, `HeaderCellCore`, `IsRow`: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own
- `Clone()`, `Dispose()`, `Dispose(bool)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (12): `ContextMenuStrip`, `DefaultCellStyle` (3), `Displayed`, `Frozen`, `HasDefaultCellStyle`, `Index` (7), `InheritedStyle`, `ReadOnly` (2), `Resizable` (1), `Selected` (1), `Tag`, `Visible` (3)

#### `DataGridViewBindingCompleteEventArgs`

mapped: → `DataGridViewBindingCompleteEventArgs`

Mapped (2): every member

#### `DataGridViewBindingCompleteEventHandler`

mapped: → `System.EventHandler<DataGridViewBindingCompleteEventArgs>`

#### `DataGridViewButtonCell`

mapped: → `DataGridViewButtonCell`

Out of scope (3):

- `FlatStyle`: a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values
- `UseColumnTextForButtonValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (1): `UseColumnTextForButtonValue`

#### `DataGridViewButtonCell.DataGridViewButtonCellAccessibleObject`

mapped: → `DataGridViewButtonCell.DataGridViewButtonCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewButtonColumn` (2)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The button is painted in the platform's own theme.
- `.ctor()` (1): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Button

Mapped (2): `Text` (1), `UseColumnTextForButtonValue` (1)

#### `DataGridViewCell` (6)

mapped: → `DataGridViewCell`

Out of scope (63):

- `ValueType (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `ClickUnsharesRow(DataGridViewCellEventArgs)`, `ContentClickUnsharesRow(DataGridViewCellEventArgs)`, `ContentDoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `DoubleClickUnsharesRow(DataGridViewCellEventArgs)`, `EnterUnsharesRow(int, bool)`, `GetClipboardContent(int, bool, bool, bool, bool, string)`, `GetContentBounds(Graphics, DataGridViewCellStyle, int)`, `GetErrorIconBounds(Graphics, DataGridViewCellStyle, int)`, `GetErrorText(int)`, `GetFormattedValue(object, int, ref DataGridViewCellStyle, TypeConverter, TypeConverter, DataGridViewDataErrorContexts)`, `GetPreferredSize(Graphics, DataGridViewCellStyle, int, Size)`, `GetSize(int)`, `GetValue(int)`, `KeyDownUnsharesRow(KeyEventArgs, int)`, `KeyPressUnsharesRow(KeyPressEventArgs, int)`, `KeyUpUnsharesRow(KeyEventArgs, int)`, `LeaveUnsharesRow(int, bool)`, `MouseClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDoubleClickUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseDownUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseEnterUnsharesRow(int)`, `MouseLeaveUnsharesRow(int)`, `MouseMoveUnsharesRow(DataGridViewCellMouseEventArgs)`, `MouseUpUnsharesRow(DataGridViewCellMouseEventArgs)`, `OnClick(DataGridViewCellEventArgs)`, `OnContentClick(DataGridViewCellEventArgs)`, `OnContentDoubleClick(DataGridViewCellEventArgs)`, `OnDoubleClick(DataGridViewCellEventArgs)`, `OnEnter(int, bool)`, `OnKeyDown(KeyEventArgs, int)`, `OnKeyPress(KeyPressEventArgs, int)`, `OnKeyUp(KeyEventArgs, int)`, `OnLeave(int, bool)`, `OnMouseClick(DataGridViewCellMouseEventArgs)`, `OnMouseDoubleClick(DataGridViewCellMouseEventArgs)`, `OnMouseDown(DataGridViewCellMouseEventArgs)`, `OnMouseEnter(int)`, `OnMouseLeave(int)`, `OnMouseMove(DataGridViewCellMouseEventArgs)`, `OnMouseUp(DataGridViewCellMouseEventArgs)`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, object, object, string, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle, DataGridViewPaintParts)`, `PaintBorder(Graphics, Rectangle, Rectangle, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle)`, `PaintErrorIcon(Graphics, Rectangle, Rectangle, string)`, `SetValue(int, object)`: a protected member of a cell or row: these are views of sealed kinds, so nothing derives from them; custom drawing goes through `CellPainting`/`RowPrePaint`, custom editors through `IDataGridViewEditingControl`
- `AdjustCellBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`, `BorderWidths(DataGridViewAdvancedBorderStyle)`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`
- `CreateAccessibilityInstance()`: rows and cells are views the grid makes, so no derived row or cell supplies its own element: the grid's `DataGridViewAccessibleObject` makes them, and `AccessibilityObject` hands out the one in its tree
- `.ctor()`, `Clone()`, `Dispose()`, `Dispose(bool)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`
- `DetachEditingControl()`, `InitializeEditingControl(int, object, DataGridViewCellStyle)` (2), `KeyEntersEditMode(KeyEventArgs)`, `ParseFormattedValue(object, DataGridViewCellStyle, TypeConverter, TypeConverter)`, `PositionEditingControl(bool, bool, Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`, `PositionEditingPanel(Rectangle, Rectangle, DataGridViewCellStyle, bool, bool, bool, bool)`: the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`)
- `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags)`, `MeasureTextHeight(Graphics, string, Font, int, TextFormatFlags, out bool)`, `MeasureTextPreferredSize(Graphics, string, Font, float, TextFormatFlags)`, `MeasureTextSize(Graphics, string, Font, TextFormatFlags)`, `MeasureTextWidth(Graphics, string, Font, int, TextFormatFlags)`: the measuring helpers of a custom-painted cell; code measures with `TextRenderer.MeasureText`

Mapped (36): `AccessibilityObject`, `ColumnIndex` (4), `ContentBounds`, `ContextMenuStrip`, `DefaultNewRowValue`, `Displayed`, `EditType` (1), `EditedFormattedValue`, `ErrorIconBounds`, `ErrorText`, `FormattedValue`, `FormattedValueType`, `Frozen`, `GetContentBounds(int)`, `GetEditedFormattedValue(int, DataGridViewDataErrorContexts)`, `GetInheritedContextMenuStrip(int)`, `GetInheritedState(int)`, `GetInheritedStyle(DataGridViewCellStyle, int, bool)`, `HasStyle`, `InheritedState`, `InheritedStyle`, `IsInEditMode`, `OwningColumn` (1), `OwningRow`, `PreferredSize`, `ReadOnly` (2), `Resizable`, `RowIndex` (2), `Selected`, `Size`, `Style` (5), `Tag`, `ToolTipText`, `Value` (31), `ValueType`, `Visible`

#### `DataGridViewCell.DataGridViewCellAccessibleObject`

mapped: → `DataGridViewCell.DataGridViewCellAccessibleObject`

Mapped (3): every member

#### `DataGridViewCellBorderStyle`

mapped: → `DataGridViewCellBorderStyle`

Mapped (11): every member

#### `DataGridViewCellCancelEventArgs` (1)

mapped: → `DataGridViewCellCancelEventArgs`

Mapped (3): every member; used: `ColumnIndex` (2), `RowIndex` (1)

#### `DataGridViewCellCancelEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellCancelEventArgs>`

#### `DataGridViewCellCollection`

mapped: → `DataGridViewCellCollection`

Out of scope (10):

- `.ctor(DataGridViewRow)`, `Add(DataGridViewCell)`, `AddRange(params DataGridViewCell[])`, `Clear()`, `Insert(int, DataGridViewCell)`, `OnCollectionChanged(CollectionChangeEventArgs)`, `Remove(DataGridViewCell)`, `RemoveAt(int)`, `this[int] (set)`, `this[string] (set)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Rewritten (1):

- `CollectionChanged`: dropped: A row's cells follow the grid's columns, whose CollectionChanged reports the change.

Mapped (5): `Contains(DataGridViewCell)`, `CopyTo(DataGridViewCell[], int)`, `IndexOf(DataGridViewCell)`, `this[int]` (24), `this[string]`

#### `DataGridViewCellContextMenuStripNeededEventArgs`

mapped: → `DataGridViewCellContextMenuStripNeededEventArgs`

Mapped (2): every member

#### `DataGridViewCellContextMenuStripNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellContextMenuStripNeededEventArgs>`

#### `DataGridViewCellErrorTextNeededEventArgs`

mapped: → `DataGridViewCellErrorTextNeededEventArgs`

Mapped (1): every member

#### `DataGridViewCellErrorTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellErrorTextNeededEventArgs>`

#### `DataGridViewCellEventArgs` (2)

mapped: → `DataGridViewCellEventArgs`

Mapped (3): every member; used: `ColumnIndex` (1), `RowIndex` (4)

#### `DataGridViewCellEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellEventArgs>`

#### `DataGridViewCellFormattingEventArgs`

mapped: → `DataGridViewCellFormattingEventArgs`

Out of scope (1):

- `.ctor(int, int, object, Type, DataGridViewCellStyle)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)

Mapped (4): `CellStyle`, `ColumnIndex`, `FormattingApplied`, `RowIndex`

#### `DataGridViewCellFormattingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellFormattingEventArgs>`

#### `DataGridViewCellMouseEventArgs` (1)

mapped: → `DataGridViewCellMouseEventArgs`

Out of scope (1):

- `.ctor(int, int, int, int, MouseEventArgs)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)

Mapped (2): `ColumnIndex`, `RowIndex` (1)

#### `DataGridViewCellMouseEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellMouseEventArgs>`

#### `DataGridViewCellPaintingEventArgs` (1)

mapped: → `DataGridViewCellPaintingEventArgs`

Out of scope (2):

- `AdvancedBorderStyle`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`
- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, int, DataGridViewElementStates, object, object, string, DataGridViewCellStyle, DataGridViewAdvancedBorderStyle, DataGridViewPaintParts)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)

Mapped (14): `CellBounds` (4), `CellStyle`, `ClipBounds`, `ColumnIndex` (1), `ErrorText`, `FormattedValue`, `Graphics`, `Paint(Rectangle, DataGridViewPaintParts)`, `PaintBackground(Rectangle, bool)` (1), `PaintContent(Rectangle)` (1), `PaintParts`, `RowIndex` (1), `State`, `Value`

#### `DataGridViewCellPaintingEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewCellPaintingEventArgs>`

#### `DataGridViewCellParsingEventArgs`

mapped: → `DataGridViewCellParsingEventArgs`

Mapped (5): every member

#### `DataGridViewCellParsingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellParsingEventArgs>`

#### `DataGridViewCellStateChangedEventArgs`

mapped: → `DataGridViewCellStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewCellStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewCellStateChangedEventArgs>`

#### `DataGridViewCellStyle` (6)

mapped: → `DataGridViewCellStyle`

Rewritten (2):

- `Clone()`: translated: Reading a value copies it; new DataGridViewCellStyle(other) becomes (other), or (other) with { … } with an initializer.
- `ApplyStyle(DataGridViewCellStyle)`: translated: The style takes every member the other one sets; the changed value is written back to the property, or to every property a local was read from or given to, as WinForms' shared style would change there. A field or parameter it cannot write back is reported.

Mapped (18): `.ctor()` (3), `.ctor(DataGridViewCellStyle)`, `Alignment` (5), `BackColor` (5), `DataSourceNullValue`, `Font` (14), `ForeColor` (11), `Format`, `FormatProvider`, `IsDataSourceNullValueDefault`, `IsFormatProviderDefault`, `IsNullValueDefault`, `NullValue`, `Padding`, `SelectionBackColor` (4), `SelectionForeColor` (4), `Tag`, `WrapMode` (3)

#### `DataGridViewCellStyleContentChangedEventArgs`

out of scope: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report

Out of scope (2):

- `CellStyle`, `CellStyleScope`: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report

#### `DataGridViewCellStyleContentChangedEventHandler`

out of scope: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report

#### `DataGridViewCellStyleConverter`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `DataGridViewCellStyleScopes`

out of scope: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report

Out of scope (9):

- `AlternatingRows`, `Cell`, `Column`, `ColumnHeaders`, `DataGridView`, `None`, `Row`, `RowHeaders`, `Rows`: cell styles are values: assigning one raises its owner's `…CellStyleChanged` event, so there is no in-place content change to report

#### `DataGridViewCellToolTipTextNeededEventArgs`

mapped: → `DataGridViewCellToolTipTextNeededEventArgs`

Mapped (1): every member

#### `DataGridViewCellToolTipTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewCellToolTipTextNeededEventArgs>`

#### `DataGridViewCellValidatingEventArgs`

mapped: → `DataGridViewCellValidatingEventArgs`

Mapped (3): every member

#### `DataGridViewCellValidatingEventHandler`

mapped: → `System.EventHandler<DataGridViewCellValidatingEventArgs>`

#### `DataGridViewCellValueEventArgs` (4)

mapped: → `DataGridViewCellValueEventArgs`

Mapped (4): every member; used: `ColumnIndex` (4), `RowIndex` (8), `Value` (11)

#### `DataGridViewCellValueEventHandler` (2)

mapped: → `System.EventHandler<DataGridViewCellValueEventArgs>`

#### `DataGridViewCheckBoxCell`

mapped: → `DataGridViewCheckBoxCell`

Out of scope (11):

- `FlatStyle`: a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values
- `FalseValue (set)`, `IndeterminateValue (set)`, `ThreeState (set)`, `TrueValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()`, `.ctor(bool)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`
- `EditingCellFormattedValue`, `EditingCellValueChanged`, `GetEditingCellFormattedValue(DataGridViewDataErrorContexts)`, `PrepareEditingCellForEdit(bool)`: the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`)

Mapped (4): `FalseValue`, `IndeterminateValue`, `ThreeState`, `TrueValue`

#### `DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject`

mapped: → `DataGridViewCheckBoxCell.DataGridViewCheckBoxCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewCheckBoxColumn` (6)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle`: dropped: The check box is painted in the platform's own theme.
- `.ctor()` (3): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Check

Mapped (5): `.ctor(bool)`, `FalseValue`, `IndeterminateValue`, `ThreeState` (1), `TrueValue`

#### `DataGridViewClipboardCopyMode`

mapped: → `DataGridViewClipboardCopyMode`

Mapped (4): every member

#### `DataGridViewColumn` (7)

mapped: → `DataGridViewColumn`

Out of scope (2):

- `Disposed`, `Site`: a NativeForms column is no component: it has no site and is never disposed; the designer tracks columns itself

Rewritten (3):

- `DividerWidth`: dropped: Columns have no divider of their own; the grid lines separate them.
- `CellTemplate` (8): dropped: The grid keeps no cell objects: the column's Kind, which the column type gives, and its selectors stand for the template.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (17): `.ctor(DataGridViewCell)` (1), `AutoSizeMode` (2), `CellType`, `DataPropertyName` (3), `DisplayIndex`, `FillWeight`, `GetPreferredWidth(DataGridViewAutoSizeColumnMode, bool)`, `HeaderCell` (6), `HeaderText` (37), `InheritedAutoSizeMode`, `IsDataBound`, `MinimumWidth` (1), `Name` (29), `SortMode`, `ToolTipText`, `ValueType` (1), `Width` (20)

#### `DataGridViewColumnCollection`

mapped: → `DataGridViewColumnCollection`

Out of scope (1):

- `.ctor(DataGridView)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Rewritten (1):

- `OnCollectionChanged(CollectionChangeEventArgs)`: an override runs from the `CollectionChanged` event

Mapped (23): `Add(DataGridViewColumn)` (9), `Add(string, string)` (7), `AddRange(params DataGridViewColumn[])` (5), `Clear()`, `CollectionChanged`, `Contains(DataGridViewColumn)`, `Contains(string)`, `CopyTo(DataGridViewColumn[], int)`, `DataGridView`, `GetColumnCount(DataGridViewElementStates)`, `GetColumnsWidth(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates)`, `GetFirstColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastColumn(DataGridViewElementStates, DataGridViewElementStates)`, `GetNextColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousColumn(DataGridViewColumn, DataGridViewElementStates, DataGridViewElementStates)`, `IndexOf(DataGridViewColumn)`, `Insert(int, DataGridViewColumn)`, `Remove(DataGridViewColumn)`, `Remove(string)`, `RemoveAt(int)`, `this[int]` (11), `this[string]` (4)

#### `DataGridViewColumnDesignTimeVisibleAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `.ctor()`, `.ctor(bool)`, `Default`, `No`, `Visible`, `Yes`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `DataGridViewColumnDividerDoubleClickEventArgs`

mapped: → `DataGridViewColumnDividerDoubleClickEventArgs`

Out of scope (1):

- `.ctor(int, HandledMouseEventArgs)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)

Mapped (1): `ColumnIndex`

#### `DataGridViewColumnDividerDoubleClickEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnDividerDoubleClickEventArgs>`

#### `DataGridViewColumnEventArgs`

mapped: → `DataGridViewColumnEventArgs`

Mapped (2): every member

#### `DataGridViewColumnEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnEventArgs>`

#### `DataGridViewColumnHeaderCell`

mapped: → `DataGridViewColumnHeaderCell`

Mapped (2): every member

#### `DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject`

mapped: → `DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewColumnHeadersHeightSizeMode` (14)

mapped: → `DataGridViewColumnHeadersHeightSizeMode`

Mapped (3): every member; used: `AutoSize` (13), `EnableResizing` (1)

#### `DataGridViewColumnSortMode`

mapped: → `DataGridViewColumnSortMode`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventArgs`

mapped: → `DataGridViewColumnStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewColumnStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewColumnStateChangedEventArgs>`

#### `DataGridViewComboBoxCell` (4)

mapped: → `DataGridViewComboBoxCell`

Out of scope (11):

- `FlatStyle`: a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values
- `AutoComplete (set)`, `DataSource (set)`, `DisplayMember (set)`, `DisplayStyle (set)`, `DisplayStyleForCurrentCellOnly (set)`, `DropDownWidth (set)`, `MaxDropDownItems (set)`, `Sorted (set)`, `ValueMember (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (10): `AutoComplete`, `DataSource`, `DisplayMember`, `DisplayStyle`, `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items` (6), `MaxDropDownItems`, `Sorted`, `ValueMember`

#### `DataGridViewComboBoxCell.DataGridViewComboBoxCellAccessibleObject`

mapped: → `DataGridViewComboBoxCell.DataGridViewComboBoxCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewComboBoxCell.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `DataGridViewComboBoxCell.Items`)

Mapped (15): every member; used: `Add(object)` (5), `AddRange(params object[])` (1), `Count` (3)

#### `DataGridViewComboBoxColumn` (12)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `FlatStyle` (3): dropped: The cell is painted in the platform's own theme.
- `.ctor()` (6): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` ComboBox

Mapped (10): `AutoComplete` (1), `DataSource`, `DisplayMember`, `DisplayStyle` (3), `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items` (3), `MaxDropDownItems`, `Sorted`, `ValueMember`

#### `DataGridViewComboBoxDisplayStyle` (3)

mapped: → `DataGridViewComboBoxDisplayStyle`

Mapped (3): every member; used: `ComboBox` (3)

#### `DataGridViewComboBoxEditingControl`

mapped: → `DataGridViewComboBoxEditingControl`

Mapped (11): every member

#### `DataGridViewContentAlignment` (14)

mapped: → `Drawing.ContentAlignment`

Out of scope (1):

- `NotSet`: an unset alignment is `null` in NativeForms: a style's `Alignment` is a `ContentAlignment?` that inherits while it holds no value

Mapped (9): `BottomCenter` (2), `BottomLeft` (1), `BottomRight` (1), `MiddleCenter` (1), `MiddleLeft` (4), `MiddleRight` (1), `TopCenter` (1), `TopLeft` (1), `TopRight` (1)

#### `DataGridViewDataErrorContexts` (1)

mapped: → `DataGridViewDataErrorContexts`

Mapped (11): every member

#### `DataGridViewDataErrorEventArgs`

mapped: → `DataGridViewDataErrorEventArgs`

Mapped (4): every member

#### `DataGridViewDataErrorEventHandler`

mapped: → `System.EventHandler<DataGridViewDataErrorEventArgs>`

#### `DataGridViewEditMode`

mapped: → `DataGridViewEditMode`

Mapped (5): every member

#### `DataGridViewEditingControlShowingEventArgs` (1)

mapped: → `DataGridViewEditingControlShowingEventArgs`

Mapped (3): every member; used: `Control` (1)

#### `DataGridViewEditingControlShowingEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewEditingControlShowingEventArgs>`

#### `DataGridViewElement`

out of scope: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own

Out of scope (9):

- `.ctor()`, `OnDataGridViewChanged()`, `RaiseCellClick(DataGridViewCellEventArgs)`, `RaiseCellContentClick(DataGridViewCellEventArgs)`, `RaiseCellContentDoubleClick(DataGridViewCellEventArgs)`, `RaiseCellValueChanged(DataGridViewCellEventArgs)`, `RaiseDataError(DataGridViewDataErrorEventArgs)`, `RaiseMouseWheel(MouseEventArgs)`, `State`: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own

Mapped (1): `DataGridView` (21)

#### `DataGridViewElementStates`

mapped: → `DataGridViewElementStates`

Mapped (8): every member

#### `DataGridViewHeaderBorderStyle` (1)

mapped: → `DataGridViewHeaderBorderStyle`

Mapped (5): every member; used: `None` (1)

#### `DataGridViewHeaderCell`

out of scope: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own

Out of scope (1):

- `ButtonState`: a base class of WinForms' grid elements; NativeForms rows, columns and header cells are separate views (`DataGridViewRow`, `DataGridViewColumn`, the header cells), each with the members of its own

Mapped (1): `.ctor()`

#### `DataGridViewHitTestType`

mapped: → `DataGridViewHitTestType`

Mapped (7): every member

#### `DataGridViewImageCell`

mapped: → `DataGridViewImageCell`

Out of scope (5):

- `ValueIsIcon`: a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values
- `Description (set)`, `ImageLayout (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()`, `.ctor(bool)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (2): `Description`, `ImageLayout`

#### `DataGridViewImageCell.DataGridViewImageCellAccessibleObject`

mapped: → `DataGridViewImageCell.DataGridViewImageCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewImageCellLayout`

mapped: → `DataGridViewImageCellLayout`

Mapped (4): every member

#### `DataGridViewImageColumn` (4)

mapped: → `DataGridViewColumn`

Rewritten (2):

- `ValuesAreIcons`: dropped: Icons and images are both IImage values, so the cells need not be told which.
- `.ctor()` (2): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Image

Mapped (5): `.ctor(bool)`, `Description`, `Icon`, `Image` (1), `ImageLayout`

#### `DataGridViewLinkCell`

mapped: → `DataGridViewLinkCell`

Out of scope (8):

- `ActiveLinkColor`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `TrackVisitedState`, `VisitedLinkColor`: a cell's look the platform theme decides: buttons, check boxes and links paint in its style, with no flat styles, link colours, visited-link tracking or icon values
- `UseColumnTextForLinkValue (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (1): `UseColumnTextForLinkValue`

#### `DataGridViewLinkCell.DataGridViewLinkCellAccessibleObject`

mapped: → `DataGridViewLinkCell.DataGridViewLinkCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewLinkColumn`

mapped: → `DataGridViewColumn`

Rewritten (6):

- `LinkBehavior`: dropped: Links are painted the platform's way.
- `TrackVisitedState`: dropped: Links keep no visited state.
- `ActiveLinkColor`, `LinkColor`, `VisitedLinkColor`: dropped: Links take the theme's link colour.
- `.ctor()`: in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Link

Mapped (2): `Text`, `UseColumnTextForLinkValue`

#### `DataGridViewPaintParts`

mapped: → `DataGridViewPaintParts`

Mapped (9): every member

#### `DataGridViewRow` (2)

mapped: → `DataGridViewRow`

Out of scope (10):

- `DrawFocus(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, DataGridViewCellStyle, bool)`, `Paint(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool)`, `PaintCells(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`, `PaintHeader(Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, bool, bool, DataGridViewPaintParts)`: a protected member of a cell or row: these are views of sealed kinds, so nothing derives from them; custom drawing goes through `CellPainting`/`RowPrePaint`, custom editors through `IDataGridViewEditingControl`
- `AdjustRowHeaderBorderStyle(DataGridViewAdvancedBorderStyle, DataGridViewAdvancedBorderStyle, bool, bool, bool, bool)`: per-side 3-D border styles; the grid draws the theme's lines, chosen with `CellBorderStyle`, `ColumnHeadersBorderStyle` and `RowHeadersBorderStyle`
- `CreateAccessibilityInstance()`: rows and cells are views the grid makes, so no derived row or cell supplies its own element: the grid's `DataGridViewAccessibleObject` makes them, and `AccessibilityObject` hands out the one in its tree
- `.ctor()` (1), `CreateCells(DataGridView)`, `CreateCells(DataGridView, params object[])`, `CreateCellsInstance()`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Rewritten (1):

- `DividerHeight`: dropped: Rows have no divider of their own; the grid lines separate them.

Mapped (13): `AccessibilityObject`, `Cells` (24), `DataBoundItem`, `ErrorText`, `GetContextMenuStrip(int)`, `GetErrorText(int)`, `GetPreferredHeight(int, DataGridViewAutoSizeRowMode, bool)`, `GetState(int)`, `HeaderCell` (5), `Height` (3), `IsNewRow`, `MinimumHeight`, `SetValues(params object[])`

#### `DataGridViewRow.DataGridViewRowAccessibleObject`

mapped: → `DataGridViewRow.DataGridViewRowAccessibleObject`

Mapped (3): every member

#### `DataGridViewRowCancelEventArgs` (1)

mapped: → `DataGridViewRowCancelEventArgs`

Mapped (2): every member; used: `Row` (3)

#### `DataGridViewRowCancelEventHandler`

mapped: → `System.EventHandler<DataGridViewRowCancelEventArgs>`

#### `DataGridViewRowCollection`

mapped: → `DataGridViewRowCollection`

Out of scope (5):

- `.ctor(DataGridView)`, `AddRange(params DataGridViewRow[])`, `InsertRange(int, params DataGridViewRow[])`, `OnCollectionChanged(CollectionChangeEventArgs)`: rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`
- `List`: the row list behind WinForms' collection; NativeForms keeps the rows' items in `Items`

Rewritten (1):

- `CollectionChanged`: dropped: RowsAdded and RowsRemoved report the same changes on the grid.

Mapped (31): `Add()` (1), `Add(DataGridViewRow)` (1), `Add(int)` (1), `Add(params object[])` (3), `AddCopies(int, int)`, `AddCopy(int)`, `Clear()`, `Contains(DataGridViewRow)`, `CopyTo(DataGridViewRow[], int)`, `Count` (9), `DataGridView`, `GetFirstRow(DataGridViewElementStates)`, `GetFirstRow(DataGridViewElementStates, DataGridViewElementStates)`, `GetLastRow(DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates)`, `GetNextRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates)`, `GetPreviousRow(int, DataGridViewElementStates, DataGridViewElementStates)`, `GetRowCount(DataGridViewElementStates)`, `GetRowState(int)`, `GetRowsHeight(DataGridViewElementStates)`, `IndexOf(DataGridViewRow)`, `Insert(int, DataGridViewRow)`, `Insert(int, int)`, `Insert(int, params object[])`, `InsertCopies(int, int, int)`, `InsertCopy(int, int)`, `Remove(DataGridViewRow)`, `RemoveAt(int)` (1), `SharedRow(int)` (5), `this[int]` (24)

#### `DataGridViewRowContextMenuStripNeededEventArgs`

mapped: → `DataGridViewRowContextMenuStripNeededEventArgs`

Mapped (3): every member

#### `DataGridViewRowContextMenuStripNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowContextMenuStripNeededEventArgs>`

#### `DataGridViewRowDividerDoubleClickEventArgs`

mapped: → `DataGridViewRowDividerDoubleClickEventArgs`

Out of scope (1):

- `.ctor(int, HandledMouseEventArgs)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)

Mapped (1): `RowIndex`

#### `DataGridViewRowDividerDoubleClickEventHandler`

mapped: → `System.EventHandler<DataGridViewRowDividerDoubleClickEventArgs>`

#### `DataGridViewRowErrorTextNeededEventArgs`

mapped: → `DataGridViewRowErrorTextNeededEventArgs`

Mapped (2): every member

#### `DataGridViewRowErrorTextNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowErrorTextNeededEventArgs>`

#### `DataGridViewRowEventArgs` (1)

mapped: → `DataGridViewRowEventArgs`

Mapped (2): every member

#### `DataGridViewRowEventHandler`

mapped: → `System.EventHandler<DataGridViewRowEventArgs>`

#### `DataGridViewRowHeaderCell`

mapped: → `DataGridViewRowHeaderCell`

Mapped (1): every member

#### `DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject`

mapped: → `DataGridViewRowHeaderCell.DataGridViewRowHeaderCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewRowHeadersWidthSizeMode` (3)

mapped: → `DataGridViewRowHeadersWidthSizeMode`

Mapped (5): every member; used: `AutoSizeToAllHeaders` (2), `DisableResizing` (1)

#### `DataGridViewRowHeightInfoNeededEventArgs`

mapped: → `DataGridViewRowHeightInfoNeededEventArgs`

Mapped (3): every member

#### `DataGridViewRowHeightInfoNeededEventHandler`

mapped: → `System.EventHandler<DataGridViewRowHeightInfoNeededEventArgs>`

#### `DataGridViewRowHeightInfoPushedEventArgs`

mapped: → `DataGridViewRowHeightInfoPushedEventArgs`

Mapped (3): every member

#### `DataGridViewRowHeightInfoPushedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowHeightInfoPushedEventArgs>`

#### `DataGridViewRowPostPaintEventArgs`

mapped: → `DataGridViewRowPostPaintEventArgs`

Out of scope (2):

- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, string, DataGridViewCellStyle, bool, bool)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)
- `ClipBounds (set)`: the paint clip is the grid's: a handler narrows its drawing through `e.Graphics`

Mapped (15): `ClipBounds`, `DrawFocus(Rectangle, bool)`, `ErrorText`, `Graphics`, `InheritedRowStyle`, `IsFirstDisplayedRow`, `IsLastVisibleRow`, `PaintCells(Rectangle, DataGridViewPaintParts)`, `PaintCellsBackground(Rectangle, bool)`, `PaintCellsContent(Rectangle)`, `PaintHeader(DataGridViewPaintParts)`, `PaintHeader(bool)`, `RowBounds`, `RowIndex`, `State`

#### `DataGridViewRowPostPaintEventHandler`

mapped: → `System.EventHandler<DataGridViewRowPostPaintEventArgs>`

#### `DataGridViewRowPrePaintEventArgs`

mapped: → `DataGridViewRowPrePaintEventArgs`

Out of scope (2):

- `.ctor(DataGridView, Graphics, Rectangle, Rectangle, int, DataGridViewElementStates, string, DataGridViewCellStyle, bool, bool)`: the constructor of arguments the grid makes; code raising the event itself uses the NativeForms constructor (the WinForms one takes GDI+ graphics, border styles or mouse arguments)
- `ClipBounds (set)`: the paint clip is the grid's: a handler narrows its drawing through `e.Graphics`

Mapped (16): `ClipBounds`, `DrawFocus(Rectangle, bool)`, `ErrorText`, `Graphics`, `InheritedRowStyle`, `IsFirstDisplayedRow`, `IsLastVisibleRow`, `PaintCells(Rectangle, DataGridViewPaintParts)`, `PaintCellsBackground(Rectangle, bool)`, `PaintCellsContent(Rectangle)`, `PaintHeader(DataGridViewPaintParts)`, `PaintHeader(bool)`, `PaintParts`, `RowBounds`, `RowIndex`, `State`

#### `DataGridViewRowPrePaintEventHandler`

mapped: → `System.EventHandler<DataGridViewRowPrePaintEventArgs>`

#### `DataGridViewRowStateChangedEventArgs`

mapped: → `DataGridViewRowStateChangedEventArgs`

Mapped (3): every member

#### `DataGridViewRowStateChangedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowStateChangedEventArgs>`

#### `DataGridViewRowsAddedEventArgs` (1)

mapped: → `DataGridViewRowsAddedEventArgs`

Mapped (3): every member; used: `RowIndex` (3)

#### `DataGridViewRowsAddedEventHandler` (1)

mapped: → `System.EventHandler<DataGridViewRowsAddedEventArgs>`

#### `DataGridViewRowsRemovedEventArgs`

mapped: → `DataGridViewRowsRemovedEventArgs`

Mapped (3): every member

#### `DataGridViewRowsRemovedEventHandler`

mapped: → `System.EventHandler<DataGridViewRowsRemovedEventArgs>`

#### `DataGridViewSelectedCellCollection`

mapped: → `DataGridViewSelectedCellCollection`

Out of scope (2):

- `Clear()`, `Insert(int, DataGridViewCell)`: read-only in WinForms too, where both throw `NotSupportedException`; `ClearSelection` and the `Selected` setters change the selection

Mapped (3): `Contains(DataGridViewCell)`, `CopyTo(DataGridViewCell[], int)`, `this[int]` (4)

#### `DataGridViewSelectedColumnCollection`

mapped: → `DataGridViewSelectedColumnCollection`

Out of scope (2):

- `Clear()`, `Insert(int, DataGridViewColumn)`: read-only in WinForms too, where both throw `NotSupportedException`; `ClearSelection` and the `Selected` setters change the selection

Mapped (3): `Contains(DataGridViewColumn)`, `CopyTo(DataGridViewColumn[], int)`, `this[int]`

#### `DataGridViewSelectedRowCollection`

mapped: → `DataGridViewSelectedRowCollection`

Out of scope (2):

- `Clear()`, `Insert(int, DataGridViewRow)`: read-only in WinForms too, where both throw `NotSupportedException`; `ClearSelection` and the `Selected` setters change the selection

Mapped (3): `Contains(DataGridViewRow)`, `CopyTo(DataGridViewRow[], int)`, `this[int]`

#### `DataGridViewSelectionMode` (2)

mapped: → `DataGridViewSelectionMode`

Mapped (5): every member; used: `FullRowSelect` (2)

#### `DataGridViewSortCompareEventArgs`

mapped: → `DataGridViewSortCompareEventArgs`

Mapped (7): every member

#### `DataGridViewSortCompareEventHandler`

mapped: → `System.EventHandler<DataGridViewSortCompareEventArgs>`

#### `DataGridViewTextBoxCell` (1)

mapped: → `DataGridViewTextBoxCell`

Out of scope (2):

- `MaxInputLength (set)`: a grid cell's kind settings are its column's, which all its cells share: a NativeForms cell is a view that reads them from its `DataGridViewColumn`, where code sets them
- `.ctor()` (1): rows, cells and their collections are views the grid makes for an index: nothing constructs, clones, replaces or disposes one; rows come from `Rows.Add`, `AddCopies` or `Items`, values go into `Value`

Mapped (1): `MaxInputLength`

#### `DataGridViewTextBoxCell.DataGridViewTextBoxCellAccessibleObject`

mapped: → `DataGridViewTextBoxCell.DataGridViewTextBoxCellAccessibleObject`

Mapped (1): every member

#### `DataGridViewTextBoxColumn` (35)

mapped: → `DataGridViewColumn`

Rewritten (1):

- `.ctor()` (19): in `InitializeComponent`: a `DataGridViewColumn` of `Kind` Text

Mapped (2): `MaxInputLength`, `SortMode`

#### `DataGridViewTextBoxEditingControl`

mapped: → `DataGridViewTextBoxEditingControl`

Mapped (11): every member

#### `DataGridViewTopLeftHeaderCell`

out of scope: the top-left corner header holds no value or style in NativeForms: it paints from the theme

Out of scope (1):

- `.ctor()`: the top-left corner header holds no value or style in NativeForms: it paints from the theme

#### `DataGridViewTopLeftHeaderCell.DataGridViewTopLeftHeaderCellAccessibleObject`

out of scope: the top-left corner header holds no value or style in NativeForms and has no element: it paints from the theme

Out of scope (1):

- `.ctor(DataGridViewTopLeftHeaderCell)`: the top-left corner header holds no value or style in NativeForms and has no element: it paints from the theme

#### `DataGridViewTriState` (17)

mapped: → `DataGridViewTriState`

Mapped (3): every member; used: `False` (3), `NotSet` (4), `True` (4)

#### `DataObject` (12)

mapped: → `DataObject`

Mapped (38): every member; used: `.ctor()` (2), `.ctor(string, object)` (5), `SetData(string, bool, object)` (1), `SetData(string, object)` (2)

#### `DataObjectExtensions`

mapped: → `DataObjectExtensions`

Mapped (4): every member

#### `DataSourceUpdateMode` (6)

mapped: → `DataSourceUpdateMode`

Mapped (3): every member; used: `OnPropertyChanged` (6)

#### `DateBoldEventArgs`

out of scope: no public WinForms member raises or takes it: the arguments of the month calendar's internal bolding request; set BoldedDates, AnnuallyBoldedDates and MonthlyBoldedDates

Out of scope (3):

- `DaysToBold`, `Size`, `StartDate`: no public WinForms member raises or takes it: the arguments of the month calendar's internal bolding request; set BoldedDates, AnnuallyBoldedDates and MonthlyBoldedDates

#### `DateBoldEventHandler`

out of scope: no public WinForms member raises or takes it: the arguments of the month calendar's internal bolding request; set BoldedDates, AnnuallyBoldedDates and MonthlyBoldedDates

#### `DateRangeEventArgs` (1)

mapped: → `DateRangeEventArgs`

Mapped (3): every member; used: `Start` (3)

#### `DateRangeEventHandler`

mapped: → `System.EventHandler<DateRangeEventArgs>`

#### `DateTimePicker` (15)

mapped: → `DateTimePicker`

Mapped (48): every member; used: `.ctor()` (7), `CustomFormat` (1), `Format` (4), `MaximumDateTime` (1), `MinimumDateTime` (1), `ShowCheckBox` (5), `ShowUpDown` (1), `Value` (4)

#### `DateTimePicker.DateTimePickerAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `DateTimePickerFormat` (4)

mapped: → `DateTimePickerFormat`

Mapped (4): every member; used: `Custom` (1), `Long` (1), `Short` (1), `Time` (1)

#### `Day` (1)

mapped: → `System.DayOfWeek`

Rewritten (1):

- `Default`: the culture's first day of the week, `CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek`

Mapped (7): `Friday`, `Monday`, `Saturday`, `Sunday`, `Thursday`, `Tuesday`, `Wednesday`

#### `DialogResult` (192)

mapped: → `DialogResult`

Mapped (10): every member; used: `Abort` (5), `Cancel` (37), `Ignore` (1), `No` (4), `None` (1), `OK` (95), `Retry` (3), `Yes` (17)

#### `DockStyle` (580)

mapped: → `DockStyle`

Mapped (6): every member; used: `Bottom` (57), `Fill` (192), `Left` (43), `None` (43), `Right` (46), `Top` (130)

#### `DockingAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (4):

- `.ctor()`, `.ctor(DockingBehavior)`, `Default`, `DockingBehavior`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `DockingBehavior`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `Ask`, `AutoDock`, `Never`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `DomainUpDown` (5)

mapped: → `DomainUpDown`

Mapped (10): every member; used: `.ctor()` (3), `Items` (6), `SelectedIndex` (1)

#### `DomainUpDown.DomainItemAccessibleObject`

mapped: → `DomainUpDown.DomainItemAccessibleObject`

Mapped (1): every member

#### `DomainUpDown.DomainUpDownAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `DomainUpDown.DomainUpDownItemCollection`

mapped: → `ComponentModel.ObservableList<string>` (through `DomainUpDown.Items`)

#### `DpiChangedEventArgs` (2)

mapped: → `DpiChangedEventArgs`

Mapped (3): every member; used: `DeviceDpiNew` (1), `DeviceDpiOld` (1)

#### `DpiChangedEventHandler`

mapped: → `System.EventHandler<DpiChangedEventArgs>`

#### `DragAction`

mapped: → `DragAction`

Mapped (3): every member

#### `DragDropEffects` (37)

mapped: → `DragDropEffects`

Mapped (6): every member; used: `All` (4), `Copy` (12), `Link` (4), `Move` (2), `None` (14)

#### `DragEventArgs` (24)

mapped: → `DragEventArgs`

Mapped (11): every member; used: `AllowedEffect` (3), `Data` (41), `DropImageType` (18), `Effect` (29), `Message` (15), `MessageReplacementToken` (12), `X` (3), `Y` (3)

#### `DragEventHandler` (5)

mapped: → `System.EventHandler<DragEventArgs>`

#### `DrawItemEventArgs` (5)

mapped: → `DrawItemEventArgs`

Mapped (13): every member; used: `Bounds` (10), `DrawBackground()` (3), `DrawFocusRectangle()` (3), `Font` (3), `ForeColor` (3), `Graphics` (6), `Index` (12), `State` (4)

#### `DrawItemEventHandler` (1)

mapped: → `System.EventHandler<DrawItemEventArgs>`

#### `DrawItemState` (7)

mapped: → `DrawItemState`

Mapped (12): every member; used: `Focus` (2), `NoFocusRect` (2), `Selected` (3)

#### `DrawListViewColumnHeaderEventArgs` (1)

mapped: → `DrawListViewColumnHeaderEventArgs`

Mapped (13): every member; used: `Bounds` (7), `Graphics` (2), `Header` (1)

#### `DrawListViewColumnHeaderEventHandler`

mapped: → `System.EventHandler<DrawListViewColumnHeaderEventArgs>`

#### `DrawListViewItemEventArgs` (1)

mapped: → `DrawListViewItemEventArgs`

Mapped (11): every member; used: `Bounds` (9), `Graphics` (1), `Item` (4), `State` (1)

#### `DrawListViewItemEventHandler`

mapped: → `System.EventHandler<DrawListViewItemEventArgs>`

#### `DrawListViewSubItemEventArgs`

mapped: → `DrawListViewSubItemEventArgs`

Mapped (14): every member

#### `DrawListViewSubItemEventHandler`

mapped: → `System.EventHandler<DrawListViewSubItemEventArgs>`

#### `DrawMode` (20)

mapped: → `DrawMode`

Mapped (3): every member; used: `Normal` (1), `OwnerDrawFixed` (9), `OwnerDrawVariable` (10)

#### `DrawToolTipEventArgs`

mapped: → `DrawToolTipEventArgs`

Mapped (11): every member

#### `DrawToolTipEventHandler`

mapped: → `System.EventHandler<DrawToolTipEventArgs>`

#### `DrawTreeNodeEventArgs`

mapped: → `DrawTreeNodeEventArgs`

Mapped (6): every member

#### `DrawTreeNodeEventHandler`

mapped: → `System.EventHandler<DrawTreeNodeEventArgs>`

#### `DropImageType` (16)

mapped: → `DropImageType`

Mapped (8): every member; used: `Copy` (4), `Link` (4), `None` (7), `Warning` (1)

#### `ErrorBlinkStyle`

mapped: → `ErrorBlinkStyle`

Mapped (3): every member

#### `ErrorIconAlignment`

mapped: → `ErrorIconAlignment`

Mapped (6): every member

#### `ErrorProvider` (4)

mapped: → `ErrorProvider`

Rewritten (2):

- `OnRightToLeftChanged(EventArgs)`: an override runs from the `RightToLeftChanged` event
- `.ctor(IContainer)` (2): in `InitializeComponent`: created, then added to the form's component container

Mapped (22): `.ctor()`, `.ctor(ContainerControl)`, `BindToDataAndErrors(object, string)`, `BlinkRate`, `BlinkStyle`, `CanExtend(object)`, `Clear()` (2), `ContainerControl` (2), `DataMember`, `DataSource`, `GetError(Control)`, `GetIconAlignment(Control)`, `GetIconPadding(Control)`, `HasErrors`, `Icon` (1), `RightToLeft`, `RightToLeftChanged`, `SetError(Control, string)` (2), `SetIconAlignment(Control, ErrorIconAlignment)`, `SetIconPadding(Control, int)`, `Tag`, `UpdateBinding()`

#### `FeatureSupport`

mapped: → `FeatureSupport`

Mapped (7): every member

#### `FileDialog` (2)

mapped: → `FileDialog`

Out of scope (3):

- `EventFileOk`: the key of an event in Component.Events; a NativeForms dialog keeps FileOk and Apply as events of their own: subscribe to them, or override OnFileOk
- `Instance`, `Options`: the module handle and the OFN_/CC_/CF_ flags of a Win32 common dialog structure; each backend builds its own dialog from the dialog's properties

Mapped (24): `AddExtension` (2), `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists` (4), `CheckPathExists` (3), `ClientGuid`, `CustomPlaces`, `DefaultExt` (7), `DereferenceLinks` (2), `FileName` (96), `FileNames` (4), `FileOk` (5), `Filter` (40), `FilterIndex` (12), `InitialDirectory` (9), `OkRequiresInteraction`, `OnFileOk(CancelEventArgs)`, `RestoreDirectory` (5), `ShowHelp` (2), `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions` (3), `Title` (13), `ValidateNames` (2)

#### `FileDialogCustomPlace`

mapped: → `FileDialogCustomPlace`

Mapped (4): every member

#### `FileDialogCustomPlacesCollection`

mapped: → `FileDialogCustomPlacesCollection`

Mapped (3): every member

#### `FixedPanel`

mapped: → `FixedPanel`

Mapped (3): every member

#### `FlatButtonAppearance`

mapped: → `WinForms.FlatButtonAppearance`

Mapped (5): every member; used: `BorderColor` (5), `BorderSize` (1), `MouseDownBackColor` (3), `MouseOverBackColor` (5)

#### `FlatStyle` (63)

mapped: → `FlatStyle`

Mapped (4): every member; used: `Flat` (17), `Popup` (9), `Standard` (9), `System` (16)

#### `FlowDirection` (8)

mapped: → `FlowDirection`

Mapped (4): every member; used: `LeftToRight` (2), `RightToLeft` (1), `TopDown` (5)

#### `FlowLayoutPanel` (22)

mapped: → `FlowLayoutPanel`

Mapped (5): every member; used: `.ctor()` (13), `FlowDirection` (8), `WrapContents` (2)

#### `FlowLayoutSettings`

mapped: → `FlowLayoutSettings`

Mapped (4): every member

#### `FolderBrowserDialog` (8)

mapped: → `FolderBrowserDialog`

Mapped (16): every member; used: `.ctor()` (4), `Description` (4), `InitialDirectory` (1), `RootFolder` (2), `SelectedPath` (6), `ShowNewFolderButton` (3), `UseDescriptionForTitle` (1)

#### `FontDialog`

mapped: → `FontDialog`

Out of scope (2):

- `EventApply`: the key of an event in Component.Events; a NativeForms dialog keeps FileOk and Apply as events of their own: subscribe to them, or override OnFileOk
- `Options`: the module handle and the OFN_/CC_/CF_ flags of a Win32 common dialog structure; each backend builds its own dialog from the dialog's properties

Rewritten (1):

- `OnApply(EventArgs)`: an override runs from the `Apply` event

Mapped (17): `.ctor()`, `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `Color`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`

#### `Form` (225)

mapped: → `Form`

Out of scope (10):

- `IsRestrictedWindow`: partial-trust (Code Access Security) windows; .NET runs no partially trusted code
- `ApplyAutoScaling()`, `GetAutoScaleSize(Font)`: the .NET 1.x font scaling; the import translates AutoScaleBaseSize to AutoScaleDimensions
- `OnGetDpiScaledSize(int, int, ref Size)`: the Win32 WM_GETDPISCALEDSIZE hook; each backend sizes the window for a new display scale itself
- `ShowAsync(IWin32Window)`, `ShowDialogAsync()`, `ShowDialogAsync(IWin32Window)`: the experimental asynchronous show (WFO5002); NativeForms shows through Show and ShowDialog
- `MergedMenu`, `OnMenuComplete(EventArgs)`, `OnMenuStart(EventArgs)`: the native menu of the removed MainMenu; the import turns it into a MenuStrip, which merges through ToolStripManager and raises MenuActivate and MenuDeactivate

Rewritten (6):

- `AllowTransparency` (1): dropped: Each backend makes the window translucent when Opacity or TransparencyKey asks for it; there is nothing to allow first.
- `MenuStart`: dropped: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuActivate on itself instead, so the handler never runs.
- `MenuComplete`: dropped: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuDeactivate on itself instead, so the handler never runs.
- `AutoScaleBaseSize` (13): translated: The .NET 1.x font measure becomes AutoScaleDimensions with AutoScaleMode.Font, the width scaled by 6/5 from the pangram measure to the average character width (5 × 13, MS Sans Serif 8.25, becomes 6 × 13); in InitializeComponent the import writes the literal values.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).
- `Menu` (2): translated: The MainMenu becomes a MenuStrip docked at the top of the client area. In InitializeComponent the form grows by the strip's height and its other controls move down, so the layout keeps its place (#468).

Mapped (113): `.ctor()` (13), `AcceptButton` (26), `Activate()` (9), `ActivateMdiChild(Form)`, `Activated`, `ActiveForm`, `ActiveMdiChild` (4), `AddOwnedForm(Form)`, `AutoSizeChanged`, `AutoSizeMode` (1), `AutoValidateChanged`, `CancelButton` (20), `CenterToParent()`, `CenterToScreen()` (1), `ClientSize` (193), `Close()` (52), `Closed`, `Closing` (4), `ControlBox` (23), `Deactivate`, `DesktopBounds`, `DesktopLocation`, `DialogResult` (21), `DpiChanged` (1), `FormBorderColor`, `FormBorderColorChanged`, `FormBorderStyle` (51), `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed` (3), `FormClosing` (17), `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButton` (1), `HelpButtonClicked`, `Icon` (48), `InputLanguageChanged`, `InputLanguageChanging`, `IsMdiChild`, `IsMdiContainer` (2), `KeyPreview` (3), `LayoutMdi(MdiLayout)`, `Load` (49), `Location` (26), `MainMenuStrip` (17), `Margin` (18), `MarginChanged`, `MaximizeBox` (35), `MaximizedBounds`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate` (2), `MdiChildren` (3), `MdiChildrenMinimizedAnchorBottom` (1), `MdiParent` (12), `MinimizeBox` (27), `MinimumSizeChanged`, `Modal`, `OnActivated(EventArgs)` (5), `OnClosed(EventArgs)`, `OnClosing(CancelEventArgs)` (2), `OnDeactivate(EventArgs)` (3), `OnDpiChanged(DpiChangedEventArgs)`, `OnFormBorderColorChanged(EventArgs)`, `OnFormCaptionBackColorChanged(EventArgs)`, `OnFormCaptionTextColorChanged(EventArgs)`, `OnFormClosed(FormClosedEventArgs)` (2), `OnFormClosing(FormClosingEventArgs)`, `OnFormCornerPreferenceChanged(EventArgs)`, `OnHelpButtonClicked(CancelEventArgs)`, `OnInputLanguageChanged(InputLanguageChangedEventArgs)`, `OnInputLanguageChanging(InputLanguageChangingEventArgs)`, `OnLoad(EventArgs)` (15), `OnMaximizedBoundsChanged(EventArgs)`, `OnMaximumSizeChanged(EventArgs)`, `OnMdiChildActivate(EventArgs)`, `OnMinimumSizeChanged(EventArgs)`, `OnResizeBegin(EventArgs)`, `OnResizeEnd(EventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)` (1), `OnShown(EventArgs)` (5), `Opacity` (7), `OwnedForms`, `Owner` (2), `RemoveOwnedForm(Form)`, `ResizeBegin` (1), `ResizeEnd` (1), `RestoreBounds` (1), `RightToLeftLayout` (12), `RightToLeftLayoutChanged`, `SetDesktopBounds(int, int, int, int)`, `SetDesktopLocation(int, int)`, `Show(IWin32Window)` (44), `ShowDialog()` (27), `ShowDialog(IWin32Window)` (11), `ShowIcon` (10), `ShowInTaskbar` (27), `ShowWithoutActivation` (2), `Shown` (4), `Size` (27), `SizeGripStyle` (7), `StartPosition` (42), `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TopLevel` (3), `TopMost` (23), `TransparencyKey`, `WindowState` (32)

#### `Form.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(Form)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `FormBorderStyle` (49)

mapped: → `FormBorderStyle`

Mapped (7): every member; used: `Fixed3D` (8), `FixedDialog` (15), `FixedSingle` (9), `FixedToolWindow` (6), `None` (5), `SizableToolWindow` (4)

#### `FormClosedEventArgs` (2)

mapped: → `FormClosedEventArgs`

Mapped (2): every member

#### `FormClosedEventHandler`

mapped: → `System.EventHandler<FormClosedEventArgs>`

#### `FormClosingEventArgs` (14)

mapped: → `FormClosingEventArgs`

Mapped (2): every member; used: `CloseReason` (2)

#### `FormClosingEventHandler` (8)

mapped: → `System.EventHandler<FormClosingEventArgs>`

#### `FormCollection`

mapped: → `FormCollection`

Out of scope (1):

- `.ctor()`: an empty collection of no use: Application.OpenForms is the collection of open forms

Mapped (2): `this[int]`, `this[string]`

#### `FormCornerPreference`

mapped: → `FormCornerPreference`

Mapped (4): every member

#### `FormStartPosition` (43)

mapped: → `FormStartPosition`

Mapped (5): every member; used: `CenterParent` (15), `CenterScreen` (20), `Manual` (7), `WindowsDefaultLocation` (1)

#### `FormWindowState` (28)

mapped: → `FormWindowState`

Mapped (3): every member; used: `Maximized` (6), `Minimized` (10), `Normal` (10)

#### `FrameStyle`

out of scope: the line of `ControlPaint.DrawReversibleFrame`: reversible drawing straight onto the screen outside any window, which Wayland and macOS give no client; draw the rubber band on the control's own canvas

Out of scope (2):

- `Dashed`, `Thick`: the line of `ControlPaint.DrawReversibleFrame`: reversible drawing straight onto the screen outside any window, which Wayland and macOS give no client; draw the rubber band on the control's own canvas

#### `GetChildAtPointSkip`

mapped: → `GetChildAtPointSkip`

Mapped (4): every member

#### `GiveFeedbackEventArgs` (1)

mapped: → `GiveFeedbackEventArgs`

Mapped (7): every member; used: `CursorOffset` (2), `DragImage` (2), `Effect` (1), `UseDefaultDragImage` (2)

#### `GiveFeedbackEventHandler` (1)

mapped: → `System.EventHandler<GiveFeedbackEventArgs>`

#### `GridColumnStylesCollection`

mapped: → `DataGridViewColumnCollection`

Out of scope (4):

- `Contains(PropertyDescriptor)`, `ResetPropertyDescriptors()`, `this[PropertyDescriptor]`: a `PropertyDescriptor`, which is `TypeDescriptor` reflection that trimming and NativeAOT cannot keep; a column reads its field by `MappingName`
- `OnCollectionChanged(CollectionChangeEventArgs)`: the raiser of a subclass's own collection; the grid's `Columns` raise `CollectionChanged` themselves

Mapped (11): `Add(DataGridColumnStyle)`, `AddRange(DataGridColumnStyle[])`, `Clear()`, `CollectionChanged`, `Contains(DataGridColumnStyle)`, `Contains(string)`, `IndexOf(DataGridColumnStyle)`, `Remove(DataGridColumnStyle)`, `RemoveAt(int)`, `this[int]`, `this[string]`

#### `GridItem`

mapped: → `PropertyGridRow`

Out of scope (2):

- `PropertyDescriptor`: the TypeDescriptor property behind the item, which needs reflection; a NativeForms row reads and writes its value through Get and Set
- `.ctor()`: the constructor of WinForms' abstract item class, which only the grid derives from; a NativeForms row is made with PropertyGridRow's constructor or the grid's AddRow

Mapped (9): `Expandable`, `Expanded`, `GridItemType`, `GridItems`, `Label`, `Parent`, `Select()`, `Tag`, `Value`

#### `GridItemCollection`

mapped: → `GridItemCollection`

Mapped (5): every member

#### `GridItemType`

mapped: → `GridItemType`

Mapped (4): every member

#### `GridTableStylesCollection`

out of scope: DataGridView is one table: the table style that applies is folded into the grid at import, so the grid holds no table styles to add, remove or look up

Out of scope (9):

- `Add(DataGridTableStyle)`, `AddRange(DataGridTableStyle[])`, `Clear()`, `CollectionChanged`, `Contains(DataGridTableStyle)`, `Contains(string)`, `OnCollectionChanged(CollectionChangeEventArgs)`, `Remove(DataGridTableStyle)`, `RemoveAt(int)`: DataGridView is one table: the table style that applies is folded into the grid at import, so the grid holds no table styles to add, remove or look up

Rewritten (2):

- `this[int]`, `this[string]`: the grid itself: the table style that applies is folded into it (#762)

#### `GridTablesFactory`

out of scope: builds the table styles of a list's properties through `TypeDescriptor`; DataGridView makes its columns from its `DataSource` (`AutoGenerateColumns`)

Out of scope (1):

- `CreateGridTables(DataGridTableStyle, object, string, BindingContext)`: builds the table styles of a list's properties through `TypeDescriptor`; DataGridView makes its columns from its `DataSource` (`AutoGenerateColumns`)

#### `GroupBox` (65)

mapped: → `GroupBox`

Rewritten (1):

- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (18): `.ctor()` (32), `AutoSizeChanged`, `AutoSizeMode`, `Click`, `DoubleClick`, `FlatStyle` (1), `KeyDown`, `KeyPress`, `KeyUp`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `TabStop` (32), `TabStopChanged`

#### `GroupBoxRenderer`

mapped: → `WinForms.Drawing.GroupBoxRenderer`

Mapped (8): every member

#### `HScrollBar` (6)

mapped: → `HScrollBar`

Mapped (1): every member; used: `.ctor()` (4)

#### `HScrollProperties`

mapped: → `HScrollProperties`

Mapped (1): every member

#### `HandledMouseEventArgs` (2)

mapped: → `HandledMouseEventArgs`

Mapped (3): every member; used: `Handled` (2)

#### `Help`

mapped: → `Help`

Mapped (6): every member

#### `HelpEventArgs` (1)

mapped: → `HelpEventArgs`

Mapped (3): every member; used: `.ctor(Point)` (1)

#### `HelpEventHandler` (1)

mapped: → `System.EventHandler<HelpEventArgs>`

#### `HelpNavigator` (1)

mapped: → `HelpNavigator`

Mapped (7): every member; used: `KeywordIndex` (1)

#### `HelpProvider`

mapped: → `HelpProvider`

Mapped (13): every member

#### `HighDpiMode` (7)

rewritten: goes with the `Application.SetHighDpiMode` call it is an argument of

Rewritten (5):

- `DpiUnaware`, `DpiUnawareGdiScaled`, `PerMonitor`, `PerMonitorV2` (1), `SystemAware` (6): goes with the `Application.SetHighDpiMode` call it is an argument of

#### `HorizontalAlignment` (14)

mapped: → `Drawing.ContentAlignment`

Mapped (3): every member; used: `Center` (4), `Left` (7), `Right` (2)

#### `HtmlDocument`

mapped: → `WinForms.HtmlDocument`

Out of scope (1):

- `DomDocument`: the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember

Mapped (44): `ActiveElement`, `ActiveLinkColor`, `All`, `AttachEventHandler(string, EventHandler)`, `BackColor`, `Body`, `Click`, `ContextMenuShowing`, `Cookie`, `CreateElement(string)`, `DefaultEncoding`, `DetachEventHandler(string, EventHandler)`, `Domain`, `Encoding`, `ExecCommand(string, bool, object)`, `Focus()`, `Focused`, `Focusing`, `ForeColor`, `Forms`, `GetElementById(string)`, `GetElementFromPoint(Point)`, `GetElementsByTagName(string)`, `Images`, `InvokeScript(string)`, `InvokeScript(string, object[])`, `LinkColor`, `Links`, `LosingFocus`, `MouseDown`, `MouseLeave`, `MouseMove`, `MouseOver`, `MouseUp`, `OpenNew(bool)`, `RightToLeft`, `Stop`, `Title`, `Url`, `VisitedLinkColor`, `Window`, `Write(string)`, `op_Equality(HtmlDocument, HtmlDocument)`, `op_Inequality(HtmlDocument, HtmlDocument)`

#### `HtmlElement`

mapped: → `WinForms.HtmlElement`

Out of scope (1):

- `DomElement`: the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember

Mapped (57): `All`, `AppendChild(HtmlElement)`, `AttachEventHandler(string, EventHandler)`, `CanHaveChildren`, `Children`, `Click`, `ClientRectangle`, `DetachEventHandler(string, EventHandler)`, `Document`, `DoubleClick`, `Drag`, `DragEnd`, `DragLeave`, `DragOver`, `Enabled`, `FirstChild`, `Focus()`, `Focusing`, `GetAttribute(string)`, `GetElementsByTagName(string)`, `GotFocus`, `Id`, `InnerHtml`, `InnerText`, `InsertAdjacentElement(HtmlElementInsertionOrientation, HtmlElement)`, `InvokeMember(string)`, `InvokeMember(string, params object[])`, `KeyDown`, `KeyPress`, `KeyUp`, `LosingFocus`, `LostFocus`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseOver`, `MouseUp`, `Name`, `NextSibling`, `OffsetParent`, `OffsetRectangle`, `OuterHtml`, `OuterText`, `Parent`, `RaiseEvent(string)`, `RemoveFocus()`, `ScrollIntoView(bool)`, `ScrollLeft`, `ScrollRectangle`, `ScrollTop`, `SetAttribute(string, string)`, `Style`, `TabIndex`, `TagName`, `op_Equality(HtmlElement, HtmlElement)`, `op_Inequality(HtmlElement, HtmlElement)`

#### `HtmlElementCollection`

mapped: → `WinForms.HtmlElementCollection`

Mapped (5): every member

#### `HtmlElementErrorEventArgs`

mapped: → `WinForms.HtmlElementErrorEventArgs`

Mapped (4): every member

#### `HtmlElementErrorEventHandler`

mapped: → `System.EventHandler<WinForms.HtmlElementErrorEventArgs>`

#### `HtmlElementEventArgs`

mapped: → `WinForms.HtmlElementEventArgs`

Mapped (13): every member

#### `HtmlElementEventHandler`

mapped: → `System.EventHandler<WinForms.HtmlElementEventArgs>`

#### `HtmlElementInsertionOrientation`

mapped: → `WinForms.HtmlElementInsertionOrientation`

Mapped (4): every member

#### `HtmlHistory`

mapped: → `WinForms.HtmlHistory`

Out of scope (1):

- `DomHistory`: the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember

Mapped (7): `Back(int)`, `Dispose()`, `Forward(int)`, `Go(Uri)`, `Go(int)`, `Go(string)`, `Length`

#### `HtmlWindow`

mapped: → `WinForms.HtmlWindow`

Out of scope (1):

- `DomWindow`: the MSHTML COM object (IHTMLDocument2, IHTMLElement, IHTMLWindow2, IOmHistory) behind the wrapper; WebView2, WebKitGTK and WKWebView hand out no COM DOM, so reach the page through the wrapper's members, InvokeScript or InvokeMember

Mapped (41): `Alert(string)`, `AttachEventHandler(string, EventHandler)`, `Close()`, `Confirm(string)`, `DetachEventHandler(string, EventHandler)`, `Document`, `Error`, `Focus()`, `Frames`, `GotFocus`, `History`, `IsClosed`, `Load`, `LostFocus`, `MoveTo(Point)`, `MoveTo(int, int)`, `Name`, `Navigate(Uri)`, `Navigate(string)`, `Open(Uri, string, string, bool)`, `Open(string, string, string, bool)`, `OpenNew(Uri, string)`, `OpenNew(string, string)`, `Opener`, `Parent`, `Position`, `Prompt(string, string)`, `RemoveFocus()`, `Resize`, `ResizeTo(Size)`, `ResizeTo(int, int)`, `Scroll`, `ScrollTo(Point)`, `ScrollTo(int, int)`, `Size`, `StatusBarText`, `Unload`, `Url`, `WindowFrameElement`, `op_Equality(HtmlWindow, HtmlWindow)`, `op_Inequality(HtmlWindow, HtmlWindow)`

#### `HtmlWindowCollection`

mapped: → `WinForms.HtmlWindowCollection`

Mapped (4): every member

#### `IAsyncDropTarget`

out of scope: the Windows shell's asynchronous drop of virtual files (IDataObjectAsyncCapability), run off the UI thread; every NativeForms backend hands a drop over on the UI thread through DragDrop

Out of scope (1):

- `OnAsyncDragDrop(DragEventArgs)`: the Windows shell's asynchronous drop of virtual files (IDataObjectAsyncCapability), run off the UI thread; every NativeForms backend hands a drop over on the UI thread through DragDrop

#### `IBindableComponent` (1)

mapped: → `IBindableComponent`

Mapped (2): every member; used: `BindingContext` (2), `DataBindings` (2)

#### `IButtonControl` (2)

mapped: → `IButtonControl`

Mapped (3): every member

#### `ICommandExecutor`

out of scope: no public WinForms member takes or returns it: a leftover of WinForms' internals

Out of scope (1):

- `Execute()`: no public WinForms member takes or returns it: a leftover of WinForms' internals

#### `IComponentEditorPageSite`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (2):

- `GetControl()`, `SetDirty()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IContainerControl`

mapped: → `IContainerControl`

Mapped (2): every member

#### `ICurrencyManagerProvider`

mapped: → `ICurrencyManagerProvider`

Mapped (2): every member

#### `IDataGridColumnStyleEditingNotificationService`

out of scope: how the editor a DataGrid column style hosts tells the column that typing started; DataGridView hosts its editors itself, and its `CellBeginEdit` and `EditingControlShowing` report the start of an edit

Out of scope (1):

- `ColumnStartedEditing(Control)`: how the editor a DataGrid column style hosts tells the column that typing started; DataGridView hosts its editors itself, and its `CellBeginEdit` and `EditingControlShowing` report the start of an edit

#### `IDataGridEditingService`

out of scope: the editing service DataGrid offers its column styles' hosted editors; DataGridView hosts its editors itself, and `BeginEdit` and `EndEdit` are the grid's

Out of scope (2):

- `BeginEdit(DataGridColumnStyle, int)`, `EndEdit(DataGridColumnStyle, int, bool)`: the editing service DataGrid offers its column styles' hosted editors; DataGridView hosts its editors itself, and `BeginEdit` and `EndEdit` are the grid's

#### `IDataGridViewEditingCell`

out of scope: the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`)

Out of scope (4):

- `EditingCellFormattedValue`, `EditingCellValueChanged`, `GetEditingCellFormattedValue(DataGridViewDataErrorContexts)`, `PrepareEditingCellForEdit(bool)`: the extension API of a custom cell class: NativeForms cells take their kind from the column, and the grid itself edits, formats, parses and copies them (`CellFormatting`, `CellParsing`, `EditingControlShowing`)

#### `IDataGridViewEditingControl` (1)

mapped: → `IDataGridViewEditingControl`

Mapped (10): every member; used: `ApplyCellStyleToEditingControl(DataGridViewCellStyle)` (1), `EditingControlDataGridView` (1), `EditingControlFormattedValue` (1), `EditingControlRowIndex` (1), `EditingControlValueChanged` (1), `EditingControlWantsInputKey(Keys, bool)` (1), `EditingPanelCursor` (1), `GetEditingControlFormattedValue(DataGridViewDataErrorContexts)` (1), `PrepareEditingControlForEdit(bool)` (1), `RepositionEditingControlOnValueChange` (1)

#### `IDataObject`

mapped: → `IDataObject`

Mapped (12): every member; used: `GetData(string)` (11), `GetDataPresent(string)` (24), `GetDataPresent(string, bool)` (2)

#### `IDropTarget`

mapped: → `IDropTarget`

Mapped (4): every member

#### `IFeatureSupport`

mapped: → `IFeatureSupport`

Mapped (3): every member

#### `IFileReaderService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `OpenFileFromSource(string)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IMessageFilter` (6)

mapped: → `IMessageFilter`

Mapped (1): every member; used: `PreFilterMessage(ref Message)` (5)

#### `ITypedDataObject`

mapped: → `ITypedDataObject`

Mapped (4): every member

#### `IWin32Window` (20)

mapped: → `IWin32Window`

Mapped (1): every member; used: `Handle` (9)

#### `IWindowTarget`

out of scope: the control's Win32 window procedure chain (`Control.WindowTarget`); a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages

Out of scope (2):

- `OnHandleChange(nint)`, `OnMessage(ref Message)`: the control's Win32 window procedure chain (`Control.WindowTarget`); a NativeForms control has no window of its own to subclass, and WndProc sees only the synthesized input messages

#### `ImageIndexConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (2):

- `.ctor()`, `IncludeNoneAsStandardValue`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `ImageKeyConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (2):

- `.ctor()`, `IncludeNoneAsStandardValue`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `ImageLayout` (5)

mapped: → `ImageLayout`

Mapped (5): every member; used: `Center` (2), `Zoom` (1)

#### `ImageList` (37)

mapped: → `ImageList`

Out of scope (3):

- `Handle`, `HandleCreated`, `RecreateHandle`: the Win32 image list handle (HIMAGELIST); a NativeForms image list keeps its images and draws them through the backend

Rewritten (1):

- `ImageStream` (11): translated: A stream from the .resx becomes one AddPng per image, keyed by Images.SetKeyName; in code the stream is the list itself, and assigning one copies its images.

Mapped (10): `.ctor()` (3), `.ctor(IContainer)` (14), `ColorDepth` (2), `Draw(Graphics, Point, int)`, `Draw(Graphics, int, int, int)`, `Draw(Graphics, int, int, int, int, int)`, `ImageSize` (1), `Images` (63), `Tag`, `TransparentColor` (12)

#### `ImageList.ImageCollection`

mapped: → `ImageList.ImageCollection`

Mapped (23): every member; used: `Add(Image)` (10), `Add(string, Image)` (3), `Clear()` (1), `SetKeyName(int, string)` (45), `this[int]` (4)

#### `ImageListStreamer` (11)

rewritten: the cast of the `ImageStream` resource in `InitializeComponent`, which goes with the stream the resource rewriter makes the list's images

Out of scope (2):

- `Dispose()`: a NativeForms image list has no stream object: the designer's `ImageStream` resource becomes the list's images
- `GetObjectData(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

#### `ImeContext`

out of scope: Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget

Out of scope (6):

- `Disable(nint)`, `Enable(nint)`, `GetImeMode(nint)`, `IsOpen(nint)`, `SetImeStatus(ImeMode, nint)`, `SetOpenStatus(bool, nint)`: Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget

#### `ImeMode` (8)

mapped: → `ImeMode`

Mapped (14): every member; used: `Disable` (3), `Hiragana` (1), `NoControl` (1), `Off` (2), `On` (1)

#### `ImeModeConversion`

out of scope: Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget

Out of scope (2):

- `ImeModeConversionBits`, `IsCurrentConversionTableSupported`: Win32 IMM32 calls on a window handle (ImmGetContext, conversion-mode tables); the platform's input method serves every NativeForms text widget

#### `InputLanguage`

mapped: → `InputLanguage`

Mapped (7): every member

#### `InputLanguageChangedEventArgs`

mapped: → `InputLanguageChangedEventArgs`

Mapped (5): every member

#### `InputLanguageChangedEventHandler`

mapped: → `System.EventHandler<InputLanguageChangedEventArgs>`

#### `InputLanguageChangingEventArgs`

mapped: → `InputLanguageChangingEventArgs`

Mapped (5): every member

#### `InputLanguageChangingEventHandler`

mapped: → `System.EventHandler<InputLanguageChangingEventArgs>`

#### `InputLanguageCollection`

mapped: → `InputLanguageCollection`

Mapped (4): every member

#### `InsertKeyMode`

mapped: → `InsertKeyMode`

Mapped (3): every member

#### `InvalidateEventArgs` (5)

mapped: → `InvalidateEventArgs`

Mapped (2): every member; used: `.ctor(Rectangle)` (1), `InvalidRect` (2)

#### `InvalidateEventHandler` (1)

mapped: → `System.EventHandler<InvalidateEventArgs>`

#### `ItemActivation`

mapped: → `ItemActivation`

Mapped (3): every member

#### `ItemBoundsPortion`

mapped: → `ItemBoundsPortion`

Mapped (4): every member

#### `ItemChangedEventArgs`

mapped: → `ItemChangedEventArgs`

Mapped (1): every member

#### `ItemChangedEventHandler`

mapped: → `System.EventHandler<ItemChangedEventArgs>`

#### `ItemCheckEventArgs` (4)

mapped: → `ItemCheckEventArgs`

Mapped (4): every member; used: `Index` (2), `NewValue` (5)

#### `ItemCheckEventHandler` (4)

mapped: → `System.EventHandler<ItemCheckEventArgs>`

#### `ItemCheckedEventArgs` (2)

mapped: → `ItemCheckedEventArgs`

Mapped (2): every member; used: `.ctor(ListViewItem)` (1)

#### `ItemCheckedEventHandler`

mapped: → `System.EventHandler<ItemCheckedEventArgs>`

#### `ItemDragEventArgs`

mapped: → `ItemDragEventArgs`

Mapped (4): every member

#### `ItemDragEventHandler`

mapped: → `System.EventHandler<ItemDragEventArgs>`

#### `KeyEventArgs` (35)

mapped: → `KeyEventArgs`

Rewritten (2):

- `KeyValue` (1): `(int)KeyCode`
- `Modifiers` (7): the modifier bits of `KeyData`

Mapped (8): `.ctor(Keys)` (2), `Alt` (2), `Control` (5), `Handled` (8), `KeyCode` (64), `KeyData` (5), `Shift` (3), `SuppressKeyPress` (9)

#### `KeyEventHandler` (9)

mapped: → `System.EventHandler<KeyEventArgs>`

#### `KeyPressEventArgs` (26)

mapped: → `KeyPressEventArgs`

Mapped (3): every member; used: `.ctor(char)` (2), `Handled` (39), `KeyChar` (43)

#### `KeyPressEventHandler` (13)

mapped: → `System.EventHandler<KeyPressEventArgs>`

#### `Keys` (506)

mapped: → `Keys`

Mapped (194): every member; used: `A` (2), `Add` (1), `Alt` (28), `B` (3), `Back` (8), `C` (4), `Control` (95), `ControlKey` (2), `D0` (1), `Delete` (8), `Down` (15), `E` (1), `End` (7), `Enter` (5), `Escape` (12), `F` (7), `F3` (1), `F4` (4), `G` (1), `H` (1), `Home` (7), `I` (4), `Insert` (4), `K` (2), `KeyCode` (3), `L` (1), `Left` (17), `M` (1), `N` (5), `Next` (2), `None` (13), `O` (4), `OemMinus` (4), `P` (4), `PageDown` (4), `PageUp` (4), `Prior` (2), `Q` (1), `R` (6), `Return` (3), `Right` (17), `S` (3), `Shift` (56), `ShiftKey` (3), `Space` (6), `Subtract` (1), `T` (4), `Tab` (9), `U` (3), `Up` (15), `V` (1), `W` (2), `X` (2), `Y` (2), `Z` (4)

#### `KeysConverter` (8)

mapped: → `KeysConverter`

Mapped (2): every member; used: `.ctor()` (4)

#### `Label` (2,271)

mapped: → `Label`

Rewritten (3):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (27): `.ctor()` (1,137), `AutoEllipsis`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (5), `CalcImageRenderBounds(Image, Rectangle, ContentAlignment)`, `DrawImage(Graphics, Image, Rectangle, ContentAlignment)`, `FlatStyle` (2), `Image` (1), `ImageAlign` (10), `ImageIndex` (1), `ImageKey`, `ImageList` (1), `KeyDown`, `KeyPress`, `KeyUp`, `LiveSetting`, `OnTextAlignChanged(EventArgs)`, `PreferredHeight`, `PreferredWidth`, `RenderTransparent`, `TabStop`, `TabStopChanged`, `TextAlign` (679), `TextAlignChanged`, `UseMnemonic` (2)

#### `LabelEditEventArgs`

mapped: → `LabelEditEventArgs`

Mapped (5): every member

#### `LabelEditEventHandler`

mapped: → `System.EventHandler<LabelEditEventArgs>`

#### `LayoutEventArgs` (26)

mapped: → `LayoutEventArgs`

Mapped (5): every member

#### `LayoutEventHandler` (6)

mapped: → `System.EventHandler<LayoutEventArgs>`

#### `LayoutSettings`

mapped: → `LayoutSettings`

Out of scope (1):

- `.ctor()`: the constructor of an abstract base: ColumnStyle and RowStyle are the styles to create, a subclass of LayoutEngine the engine, and a container hands out its settings

Mapped (1): `LayoutEngine`

#### `LeftRightAlignment`

mapped: → `LeftRightAlignment`

Mapped (2): every member

#### `LinkArea` (1)

mapped: → `LinkArea`

Mapped (7): every member; used: `.ctor(int, int)` (1)

#### `LinkArea.LinkAreaConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `LinkBehavior` (2)

mapped: → `LinkBehavior`

Mapped (4): every member; used: `AlwaysUnderline` (1), `HoverUnderline` (1)

#### `LinkClickedEventArgs` (2)

mapped: → `LinkClickedEventArgs`

Mapped (5): every member; used: `LinkLength` (3), `LinkStart` (4), `LinkText` (1)

#### `LinkClickedEventHandler`

mapped: → `System.EventHandler<LinkClickedEventArgs>`

#### `LinkConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `LinkLabel` (13)

mapped: → `LinkLabel`

Rewritten (1):

- `UseCompatibleTextRendering` (1): dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (17): `.ctor()` (7), `ActiveLinkColor` (1), `DisabledLinkColor`, `FlatStyle`, `LinkArea` (1), `LinkBehavior` (2), `LinkClicked` (4), `LinkColor` (1), `LinkVisited`, `Links`, `OnLinkClicked(LinkLabelLinkClickedEventArgs)`, `OverrideCursor`, `Padding`, `PointInLink(int, int)`, `TabStop` (6), `TabStopChanged`, `VisitedLinkColor`

#### `LinkLabel.Link`

mapped: → `LinkLabel.Link`

Mapped (11): every member; used: `LinkData` (2)

#### `LinkLabel.LinkCollection`

mapped: → `LinkLabel.LinkCollection`

Mapped (18): every member

#### `LinkLabelLinkClickedEventArgs` (5)

mapped: → `LinkLabelLinkClickedEventArgs`

Mapped (4): every member; used: `Link` (2)

#### `LinkLabelLinkClickedEventHandler` (1)

mapped: → `System.EventHandler<LinkLabelLinkClickedEventArgs>`

#### `LinkState`

out of scope: no public WinForms member takes or returns it: a leftover of WinForms' internals

Out of scope (4):

- `Active`, `Hover`, `Normal`, `Visited`: no public WinForms member takes or returns it: a leftover of WinForms' internals

#### `ListBindingConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes a binding as the `DataBindings.Add` call it is (#716)

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes a binding as the `DataBindings.Add` call it is (#716)

#### `ListBindingHelper`

mapped: → `ListBindingHelper`

Mapped (8): every member

#### `ListBox` (32)

mapped: → `ListBox`

Out of scope (3):

- `CreateItemCollection()`: a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`
- `AddItemsCore(object[])`: obsolete in WinForms since .NET Framework 2.0, with no replacement; `Items.AddRange` adds items
- `WmReflectCommand(ref Message)`: the Win32 WM_COMMAND notification reflected to the list box; a NativeForms list box raises its events itself

Mapped (50): `.ctor()` (12), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginUpdate()` (3), `BorderStyle`, `ClearSelected()`, `Click` (3), `ColumnWidth`, `CustomTabOffsets`, `DefaultItemHeight`, `DrawItem` (2), `DrawMode` (3), `EndUpdate()` (3), `FindString(string)` (2), `FindString(string, int)`, `FindStringExact(string)`, `FindStringExact(string, int)`, `GetItemHeight(int)`, `GetItemRectangle(int)`, `GetSelected(int)`, `HorizontalExtent`, `HorizontalScrollbar` (1), `IndexFromPoint(Point)`, `IndexFromPoint(int, int)`, `IntegralHeight` (2), `ItemHeight` (5), `Items` (21), `MeasureItem` (1), `MouseClick`, `MultiColumn` (2), `NoMatches` (2), `OnDrawItem(DrawItemEventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PreferredHeight`, `ScrollAlwaysVisible`, `SelectedIndexChanged` (7), `SelectedIndices`, `SelectedItem` (11), `SelectedItems`, `SelectionMode` (1), `SetSelected(int, bool)`, `Sort()`, `Sorted`, `TextChanged`, `TopIndex` (2), `UseCustomTabOffsets`, `UseTabStops`

#### `ListBox.IntegerCollection`

mapped: → `ListBox.IntegerCollection`

Mapped (12): every member

#### `ListBox.ObjectCollection`

mapped: → `ComponentModel.ObservableList<object?>` (through `ListBox.Items`)

Out of scope (2):

- `.ctor(ListBox, ListBox.ObjectCollection)`, `.ctor(ListBox, object[])`: a subclass's own item collection; a NativeForms list box owns one observable `Items` list, which a subclass follows through its `ListChanged`

Mapped (15): `.ctor(ListBox)`, `Add(object)` (9), `AddRange(ListBox.ObjectCollection)`, `AddRange(params object[])` (7), `Clear()` (3), `Contains(object)` (1), `CopyTo(object[], int)`, `Count` (4), `GetEnumerator()`, `IndexOf(object)`, `Insert(int, object)`, `IsReadOnly`, `Remove(object)`, `RemoveAt(int)`, `this[int]` (8)

#### `ListBox.SelectedIndexCollection`

mapped: → `ListBox.SelectedIndexCollection`

Mapped (11): every member

#### `ListBox.SelectedObjectCollection`

mapped: → `ListBox.SelectedObjectCollection`

Mapped (11): every member

#### `ListControl`

mapped: → `ListControl`

Out of scope (1):

- `.ctor()`: a NativeForms list control is a ListBox or a ComboBox, whose selection and painting it shares; derive a custom list from one of them

Rewritten (8):

- `OnDataSourceChanged(EventArgs)`: an override runs from the `DataSourceChanged` event
- `OnDisplayMemberChanged(EventArgs)`: an override runs from the `DisplayMemberChanged` event
- `OnFormatInfoChanged(EventArgs)`: an override runs from the `FormatInfoChanged` event
- `OnFormatStringChanged(EventArgs)`: an override runs from the `FormatStringChanged` event
- `OnFormat(ListControlConvertEventArgs)`: an override runs from the `Format` event
- `OnFormattingEnabledChanged(EventArgs)`: an override runs from the `FormattingEnabledChanged` event
- `OnSelectedValueChanged(EventArgs)` (2): an override runs from the `SelectedValueChanged` event
- `OnValueMemberChanged(EventArgs)`: an override runs from the `ValueMemberChanged` event

Mapped (26): `AllowSelection`, `DataManager`, `DataSource`, `DataSourceChanged`, `DisplayMember` (8), `DisplayMemberChanged`, `FilterItemOnProperty(object)`, `FilterItemOnProperty(object, string)`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabled` (53), `FormattingEnabledChanged`, `GetItemText(object)` (74), `OnSelectedIndexChanged(EventArgs)` (2), `RefreshItem(int)`, `RefreshItems()`, `SelectedIndex` (507), `SelectedValue`, `SelectedValueChanged`, `SetItemCore(int, object)`, `SetItemsCore(IList)`, `ValueMember`, `ValueMemberChanged`

#### `ListControlConvertEventArgs`

mapped: → `ListControlConvertEventArgs`

Mapped (2): every member

#### `ListControlConvertEventHandler`

mapped: → `System.EventHandler<ListControlConvertEventArgs>`

#### `ListView` (18)

mapped: → `ListView`

Out of scope (2):

- `RealizeProperties()`, `UpdateExtendedStyles()`: copies the list's settings into its Win32 list-view window; a NativeForms list paints itself from its properties

Rewritten (2):

- `OnRetrieveVirtualItem(RetrieveVirtualItemEventArgs)`: an override runs from the `RetrieveVirtualItem` event
- `UseCompatibleStateImageBehavior` (6): dropped: NativeForms has one state image behaviour, WinForms' with this off (what its designer writes): StateImageList images sit before the icon, and with CheckBoxes on images 0 and 1 stand for the check box.

Mapped (112): `.ctor()` (6), `Activation`, `AfterLabelEdit`, `Alignment`, `AllowColumnReorder` (3), `ArrangeIcons()`, `ArrangeIcons(ListViewAlignment)`, `AutoArrange` (1), `AutoResizeColumn(int, ColumnHeaderAutoResizeStyle)`, `AutoResizeColumns(ColumnHeaderAutoResizeStyle)` (2), `BackgroundImageLayoutChanged`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BeginUpdate()` (1), `BorderStyle` (2), `CacheVirtualItems`, `CheckBoxes` (4), `CheckedIndices`, `CheckedItems`, `Clear()` (1), `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `Columns` (16), `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `EndUpdate()` (1), `EnsureVisible(int)` (1), `FindItemWithText(string)`, `FindItemWithText(string, bool, int)`, `FindItemWithText(string, bool, int, bool)`, `FindNearestItem(SearchDirectionHint, Point)`, `FindNearestItem(SearchDirectionHint, int, int)`, `FocusedItem` (1), `FullRowSelect` (6), `GetItemAt(int, int)` (1), `GetItemRect(int)`, `GetItemRect(int, ItemBoundsPortion)`, `GridLines` (4), `GroupCollapsedStateChanged` (1), `GroupImageList`, `GroupTaskLinkClick` (1), `Groups` (6), `HeaderStyle` (3), `HideSelection` (4), `HitTest(Point)`, `HitTest(int, int)`, `HotTracking`, `HoverSelection`, `InsertionMark` (1), `ItemActivate` (1), `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `Items` (20), `LabelEdit` (3), `LabelWrap`, `LargeImageList` (5), `ListViewItemSorter`, `MultiSelect` (2), `OnAfterLabelEdit(LabelEditEventArgs)`, `OnBeforeLabelEdit(LabelEditEventArgs)`, `OnCacheVirtualItems(CacheVirtualItemsEventArgs)`, `OnColumnClick(ColumnClickEventArgs)`, `OnColumnReordered(ColumnReorderedEventArgs)`, `OnColumnWidthChanged(ColumnWidthChangedEventArgs)`, `OnColumnWidthChanging(ColumnWidthChangingEventArgs)`, `OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs)` (1), `OnDrawItem(DrawListViewItemEventArgs)` (1), `OnDrawSubItem(DrawListViewSubItemEventArgs)`, `OnGroupCollapsedStateChanged(ListViewGroupEventArgs)`, `OnGroupTaskLinkClick(ListViewGroupEventArgs)`, `OnItemActivate(EventArgs)`, `OnItemCheck(ItemCheckEventArgs)`, `OnItemChecked(ItemCheckedEventArgs)` (1), `OnItemDrag(ItemDragEventArgs)`, `OnItemMouseHover(ListViewItemMouseHoverEventArgs)`, `OnItemSelectionChanged(ListViewItemSelectionChangedEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSearchForVirtualItem(SearchForVirtualItemEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnVirtualItemsSelectionRangeChanged(ListViewVirtualItemsSelectionRangeChangedEventArgs)`, `OwnerDraw` (2), `Padding`, `PaddingChanged`, `Paint`, `RedrawItems(int, int, bool)`, `RetrieveVirtualItem` (3), `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `SelectedIndexChanged` (2), `SelectedIndices` (4), `SelectedItems` (7), `ShowGroups`, `ShowItemToolTips`, `SmallImageList` (3), `Sort()`, `Sorting` (2), `StateImageList`, `TextChanged`, `TileSize` (2), `TopItem`, `View` (8), `VirtualItemsSelectionRangeChanged`, `VirtualListSize` (3), `VirtualMode` (3)

#### `ListView.CheckedIndexCollection`

mapped: → `ListView.CheckedIndexCollection`

Mapped (7): every member

#### `ListView.CheckedListViewItemCollection`

mapped: → `ListView.CheckedListViewItemCollection`

Mapped (11): every member

#### `ListView.ColumnHeaderCollection`

mapped: → `ComponentModel.ObservableList<ColumnHeader>` (through `ListView.Columns`)

Rewritten (1):

- `this[string]`: `Columns.ColumnByKey(key)`: NativeForms' `Columns` is indexed by position only

Mapped (30): `.ctor(ListView)`, `Add(ColumnHeader)`, `Add(string)`, `Add(string, int)`, `Add(string, int, HorizontalAlignment)` (6), `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, int, HorizontalAlignment, int)` (2), `Add(string, string, int, HorizontalAlignment, string)`, `AddRange(params ColumnHeader[])` (4), `Clear()`, `Contains(ColumnHeader)`, `ContainsKey(string)`, `Count` (2), `GetEnumerator()`, `IndexOf(ColumnHeader)`, `IndexOfKey(string)`, `Insert(int, ColumnHeader)`, `Insert(int, string)`, `Insert(int, string, int)`, `Insert(int, string, int, HorizontalAlignment)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, int, HorizontalAlignment, int)`, `Insert(int, string, string, int, HorizontalAlignment, string)`, `IsReadOnly`, `Remove(ColumnHeader)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]` (1)

#### `ListView.ListViewItemCollection`

mapped: → `ComponentModel.ObservableList<ListViewItem>` (through `ListView.Items`)

Rewritten (1):

- `this[string]`: `Items.ItemByKey(key)`: NativeForms' `Items` is indexed by position only

Mapped (29): `.ctor(ListView)`, `Add(ListViewItem)` (6), `Add(string)`, `Add(string, int)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`, `AddRange(ListView.ListViewItemCollection)`, `AddRange(params ListViewItem[])` (1), `Clear()` (1), `Contains(ListViewItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Count` (2), `Find(string, bool)`, `GetEnumerator()`, `IndexOf(ListViewItem)`, `IndexOfKey(string)`, `Insert(int, ListViewItem)`, `Insert(int, string)`, `Insert(int, string, int)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`, `IsReadOnly`, `Remove(ListViewItem)`, `RemoveAt(int)` (1), `RemoveByKey(string)`, `this[int]` (5)

#### `ListView.SelectedIndexCollection`

mapped: → `ListView.SelectedIndexCollection`

Mapped (11): every member; used: `Count` (2), `this[int]` (2)

#### `ListView.SelectedListViewItemCollection` (2)

mapped: → `ListView.SelectedListViewItemCollection`

Mapped (12): every member; used: `Count` (3), `this[int]` (6)

#### `ListViewAlignment`

mapped: → `ListViewAlignment`

Mapped (4): every member

#### `ListViewGroup` (5)

mapped: → `ListViewGroup`

Mapped (17): every member; used: `.ctor()` (3), `CollapsedState` (2), `Header` (3), `Subtitle` (1), `TaskLink` (2)

#### `ListViewGroupCollapsedState` (2)

mapped: → `ListViewGroupCollapsedState`

Mapped (3): every member; used: `Collapsed` (1), `Expanded` (1)

#### `ListViewGroupCollection`

mapped: → `ComponentModel.ObservableList<ListViewGroup>` (through `ListView.Groups`)

Rewritten (1):

- `this[string]`: `Groups.GroupByKey(key)`: NativeForms' `Groups` is indexed by position only

Mapped (14): `Add(ListViewGroup)` (3), `Add(string, string)`, `AddRange(ListViewGroupCollection)`, `AddRange(params ListViewGroup[])` (1), `Clear()`, `Contains(ListViewGroup)`, `CopyTo(Array, int)`, `Count`, `GetEnumerator()`, `IndexOf(ListViewGroup)`, `Insert(int, ListViewGroup)`, `Remove(ListViewGroup)`, `RemoveAt(int)`, `this[int]` (2)

#### `ListViewGroupEventArgs` (2)

mapped: → `ListViewGroupEventArgs`

Mapped (2): every member; used: `GroupIndex` (2)

#### `ListViewHitTestInfo`

mapped: → `ListViewHitTestInfo`

Mapped (4): every member

#### `ListViewHitTestLocations`

mapped: → `ListViewHitTestLocations`

Mapped (8): every member

#### `ListViewInsertionMark`

mapped: → `ListViewInsertionMark`

Mapped (5): every member; used: `NearestIndex(Point)` (1)

#### `ListViewItem` (28)

mapped: → `ListViewItem`

Out of scope (2):

- `Deserialize(SerializationInfo, StreamingContext)`, `Serialize(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)

Rewritten (3):

- `SubItems` (29): `Cells`: the item's cells, its own text first, as WinForms' `SubItems` (NativeForms' `SubItems` are the texts after the first)
- `.ctor(string, string, ListViewGroup)`: the label, with `ImageKey` and `Group` set
- `.ctor(string, string)`: the label, with `ImageKey` set: NativeForms' two-string constructor takes the second column's text

Mapped (49): `.ctor()` (4), `.ctor(ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], int)`, `.ctor(ListViewItem.ListViewSubItem[], int, ListViewGroup)`, `.ctor(ListViewItem.ListViewSubItem[], string)`, `.ctor(ListViewItem.ListViewSubItem[], string, ListViewGroup)`, `.ctor(SerializationInfo, StreamingContext)`, `.ctor(string)` (5), `.ctor(string, ListViewGroup)`, `.ctor(string, int)` (5), `.ctor(string, int, ListViewGroup)`, `.ctor(string[])` (1), `.ctor(string[], ListViewGroup)`, `.ctor(string[], int)`, `.ctor(string[], int, Color, Color, Font)`, `.ctor(string[], int, Color, Color, Font, ListViewGroup)`, `.ctor(string[], int, ListViewGroup)`, `.ctor(string[], string)`, `.ctor(string[], string, Color, Color, Font)`, `.ctor(string[], string, Color, Color, Font, ListViewGroup)`, `.ctor(string[], string, ListViewGroup)`, `BackColor`, `BeginEdit()`, `Bounds` (3), `Checked` (6), `Clone()` (1), `EnsureVisible()`, `FindNearestItem(SearchDirectionHint)`, `Focused`, `Font`, `ForeColor`, `GetBounds(ItemBoundsPortion)`, `GetSubItemAt(int, int)`, `Group` (3), `ImageIndex` (3), `ImageKey` (1), `ImageList`, `IndentCount`, `Index`, `ListView`, `Name` (1), `Position`, `Remove()`, `Selected`, `StateImageIndex`, `Tag`, `Text` (5), `ToolTipText`, `UseItemStyleForSubItems`

#### `ListViewItem.ListViewSubItem` (1)

mapped: → `ListViewItem.ListViewSubItem`

Mapped (11): every member; used: `Bounds` (3), `Text` (4)

#### `ListViewItem.ListViewSubItemCollection`

mapped: → `ListViewItem.ListViewSubItemCollection`

Mapped (21): every member; used: `Add(string)` (25), `this[int]` (3)

#### `ListViewItemConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ListViewItemMouseHoverEventArgs`

mapped: → `ListViewItemMouseHoverEventArgs`

Mapped (2): every member

#### `ListViewItemMouseHoverEventHandler`

mapped: → `System.EventHandler<ListViewItemMouseHoverEventArgs>`

#### `ListViewItemSelectionChangedEventArgs`

mapped: → `ListViewItemSelectionChangedEventArgs`

Mapped (4): every member

#### `ListViewItemSelectionChangedEventHandler`

mapped: → `System.EventHandler<ListViewItemSelectionChangedEventArgs>`

#### `ListViewItemStateImageIndexConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `ListViewItemStates` (1)

mapped: → `ListViewItemStates`

Mapped (9): every member; used: `Selected` (1)

#### `ListViewVirtualItemsSelectionRangeChangedEventArgs`

mapped: → `ListViewVirtualItemsSelectionRangeChangedEventArgs`

Mapped (4): every member

#### `ListViewVirtualItemsSelectionRangeChangedEventHandler`

mapped: → `System.EventHandler<ListViewVirtualItemsSelectionRangeChangedEventArgs>`

#### `MainMenu` (4)

mapped: → `MenuStrip`

Rewritten (3):

- `.ctor(MenuItem[])`: `new MenuStrip { Items = { … } }` (#468)
- `OnCollapse(EventArgs)`: an override becomes one of `OnMenuDeactivate`, its `base` call too (#762)
- `.ctor(IContainer)` (1): in `InitializeComponent`: a `MenuStrip`, which the form holds, without the container (#468)

Mapped (5): `.ctor()` (1), `CloneMenu()`, `Collapse`, `GetForm()`, `RightToLeft`

#### `MaskFormat`

mapped: → `MaskFormat`

Mapped (4): every member

#### `MaskInputRejectedEventArgs`

mapped: → `MaskInputRejectedEventArgs`

Mapped (3): every member

#### `MaskInputRejectedEventHandler`

mapped: → `System.EventHandler<MaskInputRejectedEventArgs>`

#### `MaskedTextBox` (14)

mapped: → `MaskedTextBox`

Rewritten (3):

- `OnIsOverwriteModeChanged(EventArgs)`: an override runs from the `IsOverwriteModeChanged` event
- `OnMaskChanged(EventArgs)`: an override runs from the `MaskChanged` event
- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (44): `.ctor()` (7), `.ctor(MaskedTextProvider)`, `.ctor(string)`, `AcceptsTab`, `AcceptsTabChanged`, `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `CanUndo`, `ClearUndo()`, `Culture`, `CutCopyMaskFormat`, `FormatProvider`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteMode`, `IsOverwriteModeChanged`, `Lines`, `Mask` (5), `MaskChanged`, `MaskCompleted`, `MaskFull`, `MaskInputRejected`, `MaskedTextProvider`, `MultilineChanged`, `PasswordChar` (2), `PromptChar` (1), `ReadOnly`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `ScrollToCaret()`, `SkipLiterals`, `TextAlign` (1), `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`, `Undo()`, `UseSystemPasswordChar` (1), `ValidateText()`, `ValidatingType` (3), `WordWrap`

#### `MdiClient` (3)

mapped: → `MdiClient`

Mapped (3): every member

#### `MdiClient.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(MdiClient)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `MdiLayout`

mapped: → `MdiLayout`

Mapped (4): every member

#### `MeasureItemEventArgs` (3)

mapped: → `MeasureItemEventArgs`

Mapped (6): every member; used: `Index` (2), `ItemHeight` (4)

#### `MeasureItemEventHandler`

mapped: → `System.EventHandler<MeasureItemEventArgs>`

#### `Menu`

rewritten: written as `object` where it types a variable, a parameter or a cast: the menu strip, the context menu strip and the menu item it becomes share no base (#762)

Out of scope (7):

- `ProcessCmdKey(ref Message, Keys)`: Win32 shortcut preprocessing of a menu's items; each item's `ShortcutKeys` runs it, and a form or control overrides `ProcessCmdKey` for keys of its own
- `FindHandle`, `FindMenuItem(int, nint)`, `FindShortcut`: looks an item up by its Win32 menu handle, or by its shortcut passed as a handle value; look for the `ShortcutKeys` in `Items` or `DropDownItems`
- `CreateMenuHandle()`, `Handle`: the Win32 menu handle (HMENU) and item id; the menu strip, the context menu strip and the menu item have none, each backend builds its own menus
- `.ctor(MenuItem[])`: the constructor of the abstract base; a project's menu derives from `MainMenu`, `ContextMenu` or `MenuItem`, which convert

Rewritten (3):

- `CloneMenu(Menu)`: a subclass's call is the compatibility package's `CloneMenu(source)` on the strip or item it derives from now, which copies the source's items into it (#762)
- `FindMergePosition(int)`: a subclass's call is the compatibility package's `FindMergePosition(order)` on the strip or item it derives from now (#762)
- `MenuItems` (3): with `Add` or `AddRange` on a main menu, context menu or menu item: the `Items` or `DropDownItems` of its tool strip successor (#468)

Mapped (7): `GetContextMenu()`, `GetMainMenu()`, `IsParent` (1), `MdiListItem`, `MergeMenu(Menu)`, `Name`, `Tag`

#### `Menu.MenuItemCollection`

mapped: → `ToolStripItemCollection`

Out of scope (1):

- `.ctor(Menu)`: a menu creates its item collection itself; add, insert and remove items through `Items` or `DropDownItems`

Rewritten (6):

- `AddRange(MenuItem[])` (17): `AddRange` on the tool strip successor's items (#468)
- `Add(string, EventHandler)`: `Add` of a new `ToolStripMenuItem` with the handler (#468)
- `Add(string, MenuItem[])`: `Add` of a new `ToolStripMenuItem` with the items as its drop-down items (#762)
- `Add(string)`: `Add` of a new `ToolStripMenuItem`, or of a `ToolStripSeparator` for "-" (#468)
- `Add(MenuItem)` (1): `Add` on the tool strip successor's items (#468)
- `Add(int, MenuItem)`: `Insert` on the tool strip successor's items (#468)

Mapped (15): `Clear()`, `Contains(MenuItem)`, `ContainsKey(string)`, `CopyTo(Array, int)`, `Count`, `Find(string, bool)`, `GetEnumerator()`, `IndexOf(MenuItem)`, `IndexOfKey(string)`, `IsReadOnly`, `Remove(MenuItem)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[int]` (3), `this[string]`

#### `MenuGlyph`

mapped: → `WinForms.Drawing.MenuGlyph`

Mapped (5): every member

#### `MenuItem` (168)

mapped: → `ToolStripMenuItem`

Out of scope (1):

- `MenuID`: the Win32 menu handle (HMENU) and item id; the menu strip, the context menu strip and the menu item have none, each backend builds its own menus

Rewritten (6):

- `OnPopup(EventArgs)`: an override becomes one of `OnDropDownOpening`, its `base` call too (#762)
- `OnInitMenuPopup(EventArgs)`: an override becomes one of `OnDropDownOpening`, which runs where Windows' WM_INITMENUPOPUP did (#762)
- `OnSelect(EventArgs)`: an override becomes one of `OnHighlighted`, its `base` call too (#762)
- `Index` (68): translated
- `RadioCheck`: translated: The item shows a bullet in a CheckedGroup. In InitializeComponent each run of radio items between separators is a group of its own; checking one unchecks the others, which WinForms left to the handler.
- `Parent` (1): translated: The item's owner item, or the strip it is on; read as object, as the successors share no base.

Mapped (34): `.ctor()` (69), `.ctor(MenuMerge, int, Shortcut, string, EventHandler, EventHandler, EventHandler, MenuItem[])`, `.ctor(string)`, `.ctor(string, EventHandler)`, `.ctor(string, EventHandler, Shortcut)`, `.ctor(string, MenuItem[])`, `BarBreak`, `Break`, `Checked` (7), `Click` (45), `CloneMenu()`, `CloneMenu(MenuItem)`, `DefaultItem`, `DrawItem`, `Enabled` (49), `MdiList`, `MeasureItem`, `MergeMenu()`, `MergeMenu(MenuItem)`, `MergeOrder`, `MergeType`, `Mnemonic` (1), `OnClick(EventArgs)`, `OnDrawItem(DrawItemEventArgs)`, `OnMeasureItem(MeasureItemEventArgs)`, `OwnerDraw`, `PerformClick()`, `PerformSelect()`, `Popup`, `Select`, `Shortcut` (10), `ShowShortcut`, `Text` (74), `Visible`

#### `MenuMerge`

mapped: → `MergeAction`

Mapped (4): every member

#### `MenuStrip` (33)

mapped: → `MenuStrip`

Mapped (10): every member; used: `.ctor()` (11), `GripStyle` (1), `MdiWindowListItem` (1)

#### `MergeAction` (1)

mapped: → `MergeAction`

Mapped (5): every member; used: `Insert` (1)

#### `Message` (32)

mapped: → `Message`

Out of scope (1):

- `GetLParam(Type)`: marshals the lParam into an object of a type named at run time (`Marshal.PtrToStructure(nint, Type)`), which trimming and NativeAOT cannot keep; read `LParam` as a pointer to the unmanaged structure instead (`*(T*)m.LParam`)

Mapped (9): `Create(nint, int, nint, nint)` (1), `Equals(Message)`, `HWnd` (3), `LParam` (11), `Msg` (58), `Result` (11), `WParam` (13), `op_Equality(Message, Message)`, `op_Inequality(Message, Message)`

#### `MessageBox` (163)

mapped: → `MessageBox`

Mapped (21): every member; used: `Show(IWin32Window, string)` (1), `Show(IWin32Window, string, string)` (18), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon)` (18), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton)` (2), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)` (1), `Show(IWin32Window, string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions, string, HelpNavigator, object)` (1), `Show(string)` (35), `Show(string, string)` (3), `Show(string, string, MessageBoxButtons)` (5), `Show(string, string, MessageBoxButtons, MessageBoxIcon)` (47), `Show(string, string, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, MessageBoxOptions)` (1)

#### `MessageBoxButtons` (93)

mapped: → `MessageBoxButtons`

Mapped (7): every member; used: `OK` (69), `OKCancel` (1), `RetryCancel` (2), `YesNo` (12), `YesNoCancel` (6)

#### `MessageBoxDefaultButton` (4)

mapped: → `MessageBoxDefaultButton`

Mapped (4): every member; used: `Button1` (1), `Button2` (2)

#### `MessageBoxIcon` (84)

mapped: → `MessageBoxIcon`

Mapped (9): every member; used: `Error` (38), `Exclamation` (12), `Information` (17), `Warning` (15)

#### `MessageBoxOptions` (6)

mapped: → `MessageBoxOptions`

Mapped (4): every member; used: `DefaultDesktopOnly` (1), `RightAlign` (1), `RtlReading` (1), `ServiceNotification` (1)

#### `MethodInvoker` (7)

mapped: → `System.Action`

#### `MonthCalendar` (2)

mapped: → `MonthCalendar`

Rewritten (3):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `SetDate(DateTime)`: translated

Mapped (55): `.ctor()` (1), `AddAnnuallyBoldedDate(DateTime)`, `AddBoldedDate(DateTime)` (1), `AddMonthlyBoldedDate(DateTime)`, `AnnuallyBoldedDates` (1), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BoldedDates` (2), `CalendarDimensions`, `Click`, `DateChanged`, `DateSelected` (1), `DoubleClick`, `FirstDayOfWeek` (2), `GetDisplayRange(bool)`, `HitTest(Point)`, `HitTest(int, int)`, `MaxDate` (3), `MaxSelectionCount`, `MinDate` (3), `MonthlyBoldedDates` (1), `MouseClick`, `MouseDoubleClick`, `OnDateChanged(DateRangeEventArgs)`, `OnDateSelected(DateRangeEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `RemoveAllAnnuallyBoldedDates()`, `RemoveAllBoldedDates()`, `RemoveAllMonthlyBoldedDates()`, `RemoveAnnuallyBoldedDate(DateTime)`, `RemoveBoldedDate(DateTime)` (1), `RemoveMonthlyBoldedDate(DateTime)`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionEnd`, `SelectionRange`, `SelectionStart`, `SetCalendarDimensions(int, int)`, `SetSelectionRange(DateTime, DateTime)`, `ShowToday` (2), `ShowTodayCircle`, `ShowWeekNumbers` (2), `SingleMonthSize`, `Size`, `TextChanged`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TodayDateSet`, `TrailingForeColor`, `UpdateBoldedDates()` (1)

#### `MonthCalendar.HitArea`

mapped: → `MonthCalendar.HitArea`

Mapped (13): every member

#### `MonthCalendar.HitTestInfo`

mapped: → `MonthCalendar.HitTestInfo`

Mapped (3): every member

#### `MouseButtons` (75)

mapped: → `MouseButtons`

Mapped (6): every member; used: `Left` (53), `Middle` (7), `None` (3), `Right` (8)

#### `MouseEventArgs` (156)

mapped: → `MouseEventArgs`

Mapped (7): every member; used: `.ctor(MouseButtons, int, int, int, int)` (3), `Button` (62), `Clicks` (2), `Delta` (9), `Location` (93), `X` (42), `Y` (46)

#### `MouseEventHandler` (36)

mapped: → `System.EventHandler<MouseEventArgs>`

#### `NativeWindow` (4)

mapped: → `NativeWindow`

Out of scope (5):

- `CreateHandle(CreateParams)`, `DestroyHandle()`: creates a bare Win32 window from a class name and styles; a NativeForms window follows the handle of a control, which the toolkit creates and destroys
- `OnThreadException(Exception)`: gets the exceptions of the Win32 window procedure; NativeForms hands every one to Application.ThreadException
- `WmDpiChangedAfterParent(ref Message)`, `WmDpiChangedBeforeParent(ref Message)`: handles the Win32 DPI messages of a child window; NativeForms rescales a form's controls itself

Mapped (8): `.ctor()` (1), `AssignHandle(nint)` (3), `DefWndProc(ref Message)`, `FromHandle(nint)`, `Handle`, `OnHandleChange()`, `ReleaseHandle()` (4), `WndProc(ref Message)` (4)

#### `NavigateEventArgs`

rewritten: written as `EventArgs`, so a handler of the dropped `Navigate` still compiles (#762)

Out of scope (2):

- `.ctor(bool)`, `Forward`: navigation to related rows, which DataGridView does not do: it shows one table

#### `NavigateEventHandler`

rewritten: written as `EventHandler` (#762)

#### `NodeLabelEditEventArgs`

mapped: → `NodeLabelEditEventArgs`

Mapped (5): every member

#### `NodeLabelEditEventHandler`

mapped: → `System.EventHandler<NodeLabelEditEventArgs>`

#### `NotifyIcon` (4)

mapped: → `NotifyIcon`

Rewritten (3):

- `.ctor(IContainer)`: in `InitializeComponent`: created, then added to the form's component container
- `MouseClick`, `MouseDoubleClick`: translated: Raised for the primary button only; the position is 0, 0, as in WinForms.

Mapped (19): `.ctor()` (2), `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip` (2), `DoubleClick` (2), `Icon` (2), `MouseDown`, `MouseMove`, `MouseUp`, `ShowBalloonTip(int)`, `ShowBalloonTip(int, string, string, ToolTipIcon)` (1), `Tag`, `Text` (3), `Visible` (4)

#### `NumericUpDown` (128)

mapped: → `NumericUpDown`

Mapped (17): every member; used: `.ctor()` (64), `Increment` (22), `Maximum` (53), `Minimum` (32), `Value` (182), `ValueChanged` (53)

#### `NumericUpDownAcceleration`

mapped: → `NumericUpDownAcceleration`

Mapped (3): every member

#### `NumericUpDownAccelerationCollection`

mapped: → `NumericUpDownAccelerationCollection`

Mapped (10): every member

#### `OSFeature`

mapped: → `OSFeature`

Mapped (5): every member

#### `OpacityConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `OpenFileDialog` (50)

mapped: → `OpenFileDialog`

Mapped (9): every member; used: `.ctor()` (21), `Multiselect` (6), `OpenFile()` (1), `ReadOnlyChecked` (2), `ShowReadOnly` (2)

#### `Orientation` (6)

mapped: → `Orientation`

Mapped (2): every member; used: `Horizontal` (5), `Vertical` (1)

#### `OwnerDrawPropertyBag`

out of scope: the result of `TreeView.GetItemRenderStyles`, the Win32 custom-draw hook, which is out of scope: set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode

Out of scope (6):

- `.ctor(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)
- `BackColor`, `Copy(OwnerDrawPropertyBag)`, `Font`, `ForeColor`, `IsEmpty()`: the result of `TreeView.GetItemRenderStyles`, the Win32 custom-draw hook, which is out of scope: set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode

#### `Padding` (405)

mapped: → `Padding`

Mapped (18): every member; used: `.ctor(int)` (141), `.ctor(int, int, int, int)` (251), `All` (4), `Bottom` (13), `Empty` (3), `Horizontal` (6), `Left` (38), `Right` (20), `Top` (19), `Vertical` (2), `op_Inequality(Padding, Padding)` (1)

#### `PaddingConverter`

out of scope: a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles

#### `PageSetupDialog`

mapped: → `PageSetupDialog`

Mapped (12): every member

#### `PaintEventArgs` (111)

mapped: → `PaintEventArgs`

Mapped (5): every member; used: `.ctor(Graphics, Rectangle)` (1), `ClipRectangle` (28), `Graphics` (209)

#### `PaintEventHandler` (14)

mapped: → `System.EventHandler<PaintEventArgs>`

#### `Panel` (363)

mapped: → `Panel`

Mapped (9): every member; used: `.ctor()` (177), `AutoSizeMode` (2), `BorderStyle` (7), `TabStop` (1)

#### `PictureBox` (66)

mapped: → `PictureBox`

Rewritten (2):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (34): `.ctor()` (24), `BorderStyle` (7), `CancelAsync()` (1), `CausesValidation`, `CausesValidationChanged`, `Enter`, `ErrorImage` (1), `FontChanged`, `ForeColorChanged`, `Image` (75), `ImageLocation`, `InitialImage` (5), `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Load()`, `Load(string)`, `LoadAsync()`, `LoadAsync(string)` (1), `LoadCompleted` (1), `LoadProgressChanged` (1), `OnLoadCompleted(AsyncCompletedEventArgs)`, `OnLoadProgressChanged(ProgressChangedEventArgs)`, `OnSizeModeChanged(EventArgs)`, `RightToLeftChanged`, `SizeMode` (10), `SizeModeChanged`, `TabIndex` (23), `TabIndexChanged`, `TabStop` (26), `TabStopChanged`, `TextChanged`, `WaitOnLoad` (1)

#### `PictureBoxSizeMode` (10)

mapped: → `PictureBoxSizeMode`

Mapped (5): every member; used: `AutoSize` (8), `StretchImage` (1), `Zoom` (1)

#### `PopupEventArgs` (1)

mapped: → `PopupEventArgs`

Mapped (5): every member; used: `ToolTipSize` (1)

#### `PopupEventHandler`

mapped: → `System.EventHandler<PopupEventArgs>`

#### `PowerLineStatus`

mapped: → `PowerLineStatus`

Mapped (3): every member

#### `PowerState`

mapped: → `PowerState`

Mapped (2): every member

#### `PowerStatus`

mapped: → `PowerStatus`

Mapped (5): every member

#### `PreProcessControlState`

out of scope: Win32 message preprocessing; a NativeForms control gets its input as events from the backend (WndProc sees only the synthesized input messages): handle KeyDown, KeyPress and the mouse events, or override ProcessCmdKey, IsInputKey and ProcessDialogKey

Out of scope (3):

- `MessageNeeded`, `MessageNotNeeded`, `MessageProcessed`: Win32 message preprocessing; a NativeForms control gets its input as events from the backend (WndProc sees only the synthesized input messages): handle KeyDown, KeyPress and the mouse events, or override ProcessCmdKey, IsInputKey and ProcessDialogKey

#### `PreviewKeyDownEventArgs` (1)

mapped: → `PreviewKeyDownEventArgs`

Mapped (9): every member; used: `IsInputKey` (1), `KeyCode` (1)

#### `PreviewKeyDownEventHandler` (1)

mapped: → `System.EventHandler<PreviewKeyDownEventArgs>`

#### `PrintControllerWithStatusDialog`

mapped: → `PrintControllerWithStatusDialog`

Mapped (2): every member

#### `PrintDialog` (6)

mapped: → `PrintDialog`

Mapped (11): every member; used: `.ctor()` (3), `Document` (3), `UseEXDialog` (1)

#### `PrintPreviewControl`

mapped: → `PrintPreviewControl`

Rewritten (1):

- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.

Mapped (12): `.ctor()`, `AutoZoom`, `Columns`, `Document`, `InvalidatePreview()`, `OnStartPageChanged(EventArgs)`, `Rows`, `StartPage`, `StartPageChanged`, `TabStop`, `TextChanged`, `Zoom`

#### `PrintPreviewDialog` (2)

mapped: → `PrintPreviewDialog`

Rewritten (4):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `UseAntiAlias`: dropped: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.
- `AutoScale`: translated: The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).

Mapped (62): `.ctor()` (1), `AcceptButton`, `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AutoScrollMargin` (1), `AutoScrollMinSize` (1), `AutoSizeChanged`, `AutoValidateChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CancelButton`, `CausesValidation`, `CausesValidationChanged`, `ContextMenuStripChanged`, `ControlBox`, `CursorChanged`, `DataBindings`, `DockChanged`, `DockPadding`, `Document` (2), `Enabled` (1), `EnabledChanged`, `FontChanged`, `ForeColorChanged`, `FormBorderStyle`, `HelpButton`, `Icon` (1), `IsMdiContainer`, `KeyPreview`, `Location`, `LocationChanged`, `Margin`, `MarginChanged`, `MaximizeBox`, `MaximumSize`, `MaximumSizeChanged`, `MinimizeBox`, `MinimumSize`, `MinimumSizeChanged`, `Opacity`, `Padding`, `PaddingChanged`, `PrintPreviewControl`, `RightToLeftChanged`, `RightToLeftLayoutChanged`, `ShowInTaskbar`, `Size`, `SizeChanged`, `SizeGripStyle`, `StartPosition`, `TabStop`, `TabStopChanged`, `Tag`, `TextChanged`, `TopMost`, `TransparencyKey`, `UseWaitCursor`, `Visible` (1), `VisibleChanged`, `WindowState`

#### `ProfessionalColorTable` (1)

mapped: → `ProfessionalColorTable`

Mapped (59): every member; used: `ButtonCheckedGradientBegin` (2), `ButtonCheckedGradientEnd` (2), `ButtonCheckedGradientMiddle` (2), `ButtonPressedBorder` (2), `ButtonPressedGradientBegin` (2), `ButtonPressedGradientEnd` (2), `ButtonPressedGradientMiddle` (2), `ButtonSelectedBorder` (2), `ButtonSelectedGradientBegin` (2), `ButtonSelectedGradientEnd` (2), `ButtonSelectedGradientMiddle` (2), `CheckBackground` (1), `CheckPressedBackground` (1), `CheckSelectedBackground` (1), `GripDark` (1), `GripLight` (1), `ImageMarginGradientBegin` (1), `ImageMarginGradientEnd` (1), `ImageMarginGradientMiddle` (1), `MenuBorder` (1), `MenuItemBorder` (2), `MenuItemPressedGradientBegin` (1), `MenuItemPressedGradientEnd` (1), `MenuItemPressedGradientMiddle` (1), `MenuItemSelected` (2), `MenuItemSelectedGradientBegin` (2), `MenuItemSelectedGradientEnd` (2), `MenuStripGradientBegin` (1), `MenuStripGradientEnd` (1), `OverflowButtonGradientBegin` (1), `OverflowButtonGradientEnd` (1), `OverflowButtonGradientMiddle` (1), `SeparatorDark` (1), `SeparatorLight` (1), `StatusStripGradientBegin` (1), `StatusStripGradientEnd` (1), `ToolStripBorder` (1), `ToolStripContentPanelGradientBegin` (1), `ToolStripContentPanelGradientEnd` (1), `ToolStripDropDownBackground` (1), `ToolStripGradientBegin` (1), `ToolStripGradientEnd` (1), `ToolStripGradientMiddle` (1), `ToolStripPanelGradientBegin` (1), `ToolStripPanelGradientEnd` (1)

#### `ProfessionalColors`

mapped: → `ProfessionalColors`

Mapped (57): every member

#### `ProgressBar` (11)

mapped: → `ProgressBar`

Rewritten (2):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (30): `.ctor()` (5), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `DoubleClick`, `Enter`, `FontChanged`, `Increment(int)`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MarqueeAnimationSpeed`, `Maximum` (3), `Minimum`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style` (1), `TabStop`, `TabStopChanged`, `TextChanged`, `Value` (22)

#### `ProgressBarRenderer`

mapped: → `WinForms.Drawing.ProgressBarRenderer`

Mapped (7): every member

#### `ProgressBarStyle` (1)

mapped: → `ProgressBarStyle`

Mapped (3): every member; used: `Marquee` (1)

#### `PropertyGrid` (14)

mapped: → `PropertyGrid`

Out of scope (12):

- `OnNotifyPropertyValueUIItemsChanged(object, EventArgs)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)
- `BrowsableAttributes`: filters the properties TypeDescriptor reflects by their attributes; NativeForms rows come from IGridEditable without reflection, so filter them with RowFilter
- `OnComComponentNameChanged(ComponentRenameEventArgs)`: the COM rename notification of the Visual Studio designer's component change service; a NativeForms grid shows objects that describe themselves through IGridEditable
- `ShowPropertyPageImage`: the picture of the Property Pages toolbar button, which WinForms shows only for a COM object with property pages; the NativeForms toolbar has the two sort buttons
- `CreatePropertyTab(Type)`, `DefaultTabType`, `OnPropertyTabChanged(PropertyTabChangedEventArgs)`, `PropertyTabs`, `RefreshTabs(PropertyTabScope)`, `SelectedTab`, `ShowEventsButton(bool)`: the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over
- `ToolStripRenderer`: the renderer of WinForms' toolbar, which is a ToolStrip; the NativeForms grid paints its toolbar itself in the platform's theme: flatten it with DrawFlatToolbar, picture its buttons with SortByCategoryImage and SortByPropertyImage

Rewritten (3):

- `OnSelectedGridItemChanged(SelectedGridItemChangedEventArgs)`: an override becomes one of `OnSelectedRowChanged`, its `base` call too, taking `SelectedRowChangedEventArgs` whose selections are rows
- `PropertyTabChanged`: dropped: A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over.
- `UseCompatibleTextRendering`: dropped: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

Mapped (59): `.ctor()` (7), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `CanShowCommands`, `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CollapseAllGridItems()`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsBorderColor` (3), `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisible`, `CommandsVisibleIfAvailable`, `ContextMenuDefaultLocation`, `Controls` (3), `DisabledItemForeColor`, `DrawFlatToolbar`, `ExpandAllGridItems()`, `ForeColorChanged`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `KeyDown`, `KeyPress`, `KeyUp`, `LargeButtons`, `LineColor` (1), `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseUp`, `OnPropertySortChanged(EventArgs)`, `OnPropertyValueChanged(PropertyValueChangedEventArgs)`, `OnSelectedObjectsChanged(EventArgs)`, `Padding`, `PaddingChanged`, `PropertySort` (1), `PropertySortChanged`, `PropertyValueChanged`, `ResetSelectedProperty()`, `SelectedGridItem`, `SelectedGridItemChanged`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `SelectedObject` (19), `SelectedObjects`, `SelectedObjectsChanged` (2), `SortByCategoryImage`, `SortByPropertyImage`, `TextChanged`, `ToolbarVisible`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`

#### `PropertyGrid.PropertyTabCollection`

out of scope: the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over

Out of scope (7):

- `AddTabType(Type)`, `AddTabType(Type, PropertyTabScope)`, `Clear(PropertyTabScope)`, `Count`, `GetEnumerator()`, `RemoveTabType(Type)`, `this[int]`: the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over

#### `PropertyManager`

mapped: → `PropertyManager`

Mapped (1): every member

#### `PropertySort` (1)

mapped: → `PropertySort`

Mapped (4): every member; used: `Categorized` (1)

#### `PropertyTabChangedEventArgs`

mapped: → `System.EventArgs`

Out of scope (3):

- `.ctor(PropertyTab, PropertyTab)`, `NewTab`, `OldTab`: the property tabs: a NativeForms grid has the one Properties tab; WinForms adds others (the events tab, a custom PropertyTab) only through PropertyTabs, which does not carry over

#### `PropertyTabChangedEventHandler`

mapped: → `System.EventHandler<System.EventArgs>`

#### `PropertyValueChangedEventArgs` (1)

mapped: → `PropertyValueChangedEventArgs`

Mapped (3): every member

#### `PropertyValueChangedEventHandler`

mapped: → `System.EventHandler<PropertyValueChangedEventArgs>`

#### `QueryAccessibilityHelpEventArgs`

mapped: → `QueryAccessibilityHelpEventArgs`

Mapped (5): every member

#### `QueryAccessibilityHelpEventHandler` (1)

mapped: → `System.EventHandler<QueryAccessibilityHelpEventArgs>`

#### `QueryContinueDragEventArgs`

mapped: → `QueryContinueDragEventArgs`

Mapped (4): every member

#### `QueryContinueDragEventHandler` (1)

mapped: → `System.EventHandler<QueryContinueDragEventArgs>`

#### `QuestionEventArgs` (2)

mapped: → `QuestionEventArgs`

Mapped (3): every member; used: `Response` (1)

#### `QuestionEventHandler`

mapped: → `System.EventHandler<QuestionEventArgs>`

#### `RadioButton` (94)

mapped: → `RadioButton`

Mapped (12): every member; used: `.ctor()` (47), `Appearance` (3), `CheckAlign` (8), `Checked` (82), `CheckedChanged` (30), `TabStop` (34)

#### `RadioButton.RadioButtonAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `RadioButtonRenderer`

mapped: → `WinForms.Drawing.RadioButtonRenderer`

Mapped (9): every member

#### `RelatedImageListAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (2):

- `.ctor(string)`, `RelatedImageList`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `RetrieveVirtualItemEventArgs`

mapped: → `RetrieveVirtualItemEventArgs`

Mapped (3): every member; used: `Item` (3), `ItemIndex` (3)

#### `RetrieveVirtualItemEventHandler`

mapped: → `System.EventHandler<RetrieveVirtualItemEventArgs>`

#### `RichTextBox` (36)

mapped: → `RichTextBox`

Out of scope (2):

- `OnImeChange(EventArgs)`: raises ImeChange, which only Rich Edit 1.0 sent; the import drops the event
- `CreateRichEditOleCallback()`: the COM IRichEditOleCallback for OLE objects embedded in the text; NativeForms embeds no OLE objects

Rewritten (1):

- `ImeChange`: dropped: Raised only by Rich Edit 1.0 for an IME change; the Rich Edit control NativeForms hosts never sends it, so a handler would never run.

Mapped (65): `.ctor()` (12), `AutoWordSelection`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BulletIndent`, `CanPaste(DataFormats.Format)`, `CanRedo`, `ContentsResized`, `DetectUrls` (2), `DragDrop` (2), `DragEnter` (2), `DragLeave`, `DragOver` (1), `DrawToBitmap(Bitmap, Rectangle)`, `EnableAutoDragDrop` (1), `Find(char[])`, `Find(char[], int)`, `Find(char[], int, int)`, `Find(string)` (1), `Find(string, RichTextBoxFinds)`, `Find(string, int, RichTextBoxFinds)`, `Find(string, int, int, RichTextBoxFinds)`, `GiveFeedback`, `HScroll`, `LanguageOption`, `LinkClicked` (2), `LoadFile(Stream, RichTextBoxStreamType)` (2), `LoadFile(string)`, `LoadFile(string, RichTextBoxStreamType)` (2), `OnContentsResized(ContentsResizedEventArgs)`, `OnHScroll(EventArgs)`, `OnLinkClicked(LinkClickedEventArgs)`, `OnProtected(EventArgs)`, `OnSelectionChanged(EventArgs)` (2), `OnVScroll(EventArgs)` (2), `Paste(DataFormats.Format)`, `Protected`, `QueryContinueDrag`, `Redo()`, `RedoActionName`, `RichTextShortcutsEnabled`, `RightMargin`, `Rtf` (7), `SaveFile(Stream, RichTextBoxStreamType)`, `SaveFile(string)`, `SaveFile(string, RichTextBoxStreamType)` (4), `ScrollBars` (1), `SelectedRtf` (19), `SelectionAlignment`, `SelectionBackColor`, `SelectionBullet`, `SelectionChanged` (1), `SelectionCharOffset`, `SelectionColor`, `SelectionFont` (2), `SelectionHangingIndent`, `SelectionIndent` (3), `SelectionProtected`, `SelectionRightIndent`, `SelectionTabs`, `SelectionType`, `ShowSelectionMargin`, `UndoActionName`, `VScroll` (1), `ZoomFactor` (12)

#### `RichTextBoxFinds`

mapped: → `RichTextBoxFinds`

Mapped (5): every member

#### `RichTextBoxLanguageOptions`

mapped: → `RichTextBoxLanguageOptions`

Mapped (7): every member

#### `RichTextBoxScrollBars` (1)

mapped: → `RichTextBoxScrollBars`

Mapped (7): every member; used: `Vertical` (1)

#### `RichTextBoxSelectionAttribute`

out of scope: no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers

Out of scope (3):

- `All`, `Mixed`, `None`: no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers

#### `RichTextBoxSelectionTypes`

mapped: → `RichTextBoxSelectionTypes`

Mapped (5): every member

#### `RichTextBoxStreamType` (16)

mapped: → `RichTextBoxStreamType`

Mapped (5): every member; used: `PlainText` (3), `RichNoOleObjs` (1), `RichText` (10)

#### `RichTextBoxWordPunctuations`

out of scope: no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers

Out of scope (4):

- `All`, `Custom`, `Level1`, `Level2`: no public WinForms member takes or returns it: a leftover of the Rich Edit wrapper's private helpers

#### `RightToLeft` (227)

mapped: → `RightToLeft`

Mapped (3): every member; used: `Inherit` (2), `No` (178), `Yes` (47)

#### `RowStyle` (23)

mapped: → `RowStyle`

Mapped (4): every member; used: `.ctor(SizeType)` (4), `.ctor(SizeType, float)` (19), `Height` (3)

#### `SaveFileDialog` (55)

mapped: → `SaveFileDialog`

Mapped (6): every member; used: `.ctor()` (25), `CreatePrompt` (2), `OpenFile()` (1), `OverwritePrompt` (2)

#### `Screen` (16)

mapped: → `Screen`

Mapped (17): every member; used: `AllScreens` (3), `Bounds` (5), `FromControl(Control)` (2), `GetWorkingArea(Point)` (4), `PrimaryScreen` (3), `WorkingArea` (4)

#### `ScreenCaptureMode`

mapped: → `ScreenCaptureMode`

Mapped (3): every member

#### `ScreenOrientation`

mapped: → `ScreenOrientation`

Mapped (4): every member

#### `ScrollBar` (1)

mapped: → `ScrollBar`

Rewritten (3):

- `ScaleScrollBarForDpiChange`: dropped: A NativeForms scroll bar always takes the platform's thickness for the display scale.
- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (27): `.ctor()`, `AutoSizeChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `Click`, `DoubleClick`, `FontChanged`, `ForeColorChanged`, `LargeChange` (3), `Maximum` (5), `Minimum` (2), `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `OnScroll(ScrollEventArgs)`, `OnValueChanged(EventArgs)`, `Paint`, `Scroll` (4), `SmallChange` (1), `TabStop` (1), `TextChanged`, `UpdateScrollInfo()`, `Value` (8), `ValueChanged` (1)

#### `ScrollBarRenderer`

mapped: → `WinForms.Drawing.ScrollBarRenderer`

Mapped (13): every member

#### `ScrollBars` (11)

mapped: → `ScrollBars`

Mapped (4): every member; used: `Both` (3), `None` (1), `Vertical` (7)

#### `ScrollButton`

mapped: → `WinForms.Drawing.ScrollButton`

Mapped (6): every member

#### `ScrollEventArgs` (20)

mapped: → `ScrollEventArgs`

Mapped (8): every member; used: `.ctor(ScrollEventType, int, ScrollOrientation)` (1), `.ctor(ScrollEventType, int, int, ScrollOrientation)` (5), `NewValue` (2), `ScrollOrientation` (2), `Type` (2)

#### `ScrollEventHandler` (10)

mapped: → `System.EventHandler<ScrollEventArgs>`

#### `ScrollEventType` (12)

mapped: → `ScrollEventType`

Mapped (9): every member; used: `SmallDecrement` (3), `SmallIncrement` (3), `ThumbPosition` (4), `ThumbTrack` (1)

#### `ScrollOrientation` (15)

mapped: → `ScrollOrientation`

Mapped (2): every member; used: `HorizontalScroll` (6), `VerticalScroll` (7)

#### `ScrollProperties`

mapped: → `ScrollProperties`

Out of scope (1):

- `.ctor(ScrollableControl)`: the constructor of the abstract base of HScrollProperties and VScrollProperties, the only bars there are; construct one of those

Mapped (8): `Enabled`, `LargeChange` (1), `Maximum` (13), `Minimum` (4), `ParentControl`, `SmallChange` (3), `Value` (81), `Visible` (13)

#### `ScrollableControl`

rewritten: as a base class: a project's class deriving from it derives from `Panel`, which scrolls and contains controls; the shared scrolling base of `Panel`, `Form` and `ToolStrip` has no NativeForms type of its own, so a variable is declared as one of those

Out of scope (1):

- `.ctor()`: a bare ScrollableControl is a Panel, which scrolls; a project's class deriving from it derives from Panel and calls that constructor

Mapped (23): `AdjustFormScrollbars(bool)`, `AutoScroll` (20), `AutoScrollMargin`, `AutoScrollMinSize` (10), `AutoScrollPosition`, `DockPadding` (33), `GetScrollState(int)`, `HScroll`, `HorizontalScroll` (40), `OnScroll(ScrollEventArgs)` (8), `Scroll` (5), `ScrollControlIntoView(Control)`, `ScrollStateAutoScrolling`, `ScrollStateFullDrag`, `ScrollStateHScrollVisible`, `ScrollStateUserHasScrolled`, `ScrollStateVScrollVisible`, `ScrollToControl(Control)`, `SetAutoScrollMargin(int, int)`, `SetDisplayRectLocation(int, int)`, `SetScrollState(int, bool)`, `VScroll`, `VerticalScroll` (75)

#### `ScrollableControl.DockPaddingEdges`

mapped: → `DockPaddingEdges`

Mapped (5): every member; used: `All` (3), `Bottom` (6), `Left` (9), `Right` (6), `Top` (9)

#### `ScrollableControl.DockPaddingEdgesConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes Padding itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer writes Padding itself, without TypeDescriptor

#### `SearchDirectionHint`

mapped: → `SearchDirectionHint`

Mapped (4): every member

#### `SearchForVirtualItemEventArgs`

mapped: → `SearchForVirtualItemEventArgs`

Mapped (9): every member

#### `SearchForVirtualItemEventHandler`

mapped: → `System.EventHandler<SearchForVirtualItemEventArgs>`

#### `SecurityIDType`

mapped: → `SecurityIDType`

Mapped (9): every member

#### `SelectedGridItemChangedEventArgs`

mapped: → `SelectedRowChangedEventArgs`

Mapped (3): every member

#### `SelectedGridItemChangedEventHandler`

mapped: → `System.EventHandler<SelectedRowChangedEventArgs>`

#### `SelectionMode` (1)

mapped: → `SelectionMode`

Mapped (4): every member; used: `MultiSimple` (1)

#### `SelectionRange`

mapped: → `SelectionRange`

Mapped (5): every member

#### `SelectionRangeConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes image indexes and keys, links, link areas, opacity and selection ranges itself, without TypeDescriptor

#### `SendKeys` (1)

mapped: → `SendKeys`

Mapped (3): every member; used: `Send(string)` (1)

#### `Shortcut` (10)

rewritten: converted to `Keys` where a menu item takes it (#468)

Rewritten (154):

- `Alt0`, `Alt1`, `Alt2`, `Alt3`, `Alt4`, `Alt5`, `Alt6`, `Alt7`, `Alt8`, `Alt9`, `AltBksp`, `AltDownArrow`, `AltF1`, `AltF10`, `AltF11`, `AltF12`, `AltF2`, `AltF3`, `AltF4`, `AltF5`, `AltF6`, `AltF7`, `AltF8`, `AltF9`, `AltLeftArrow`, `AltRightArrow`, `AltUpArrow`, `Ctrl0`, `Ctrl1`, `Ctrl2`, `Ctrl3`, `Ctrl4`, `Ctrl5`, `Ctrl6`, `Ctrl7`, `Ctrl8`, `Ctrl9`, `CtrlA` (1), `CtrlB`, `CtrlC`, `CtrlD`, `CtrlDel`, `CtrlE`, `CtrlF`, `CtrlF1`, `CtrlF10`, `CtrlF11`, `CtrlF12`, `CtrlF2`, `CtrlF3`, `CtrlF4`, `CtrlF5`, `CtrlF6`, `CtrlF7`, `CtrlF8`, `CtrlF9`, `CtrlG`, `CtrlH`, `CtrlI`, `CtrlIns`, `CtrlJ`, `CtrlK`, `CtrlL`, `CtrlM`, `CtrlN` (2), `CtrlO` (1), `CtrlP` (1), `CtrlQ`, `CtrlR`, `CtrlS` (2), `CtrlShift0`, `CtrlShift1`, `CtrlShift2`, `CtrlShift3`, `CtrlShift4`, `CtrlShift5`, `CtrlShift6`, `CtrlShift7`, `CtrlShift8`, `CtrlShift9`, `CtrlShiftA`, `CtrlShiftB`, `CtrlShiftC`, `CtrlShiftD`, `CtrlShiftE`, `CtrlShiftF`, `CtrlShiftF1`, `CtrlShiftF10`, `CtrlShiftF11`, `CtrlShiftF12`, `CtrlShiftF2`, `CtrlShiftF3`, `CtrlShiftF4`, `CtrlShiftF5`, `CtrlShiftF6`, `CtrlShiftF7`, `CtrlShiftF8`, `CtrlShiftF9`, `CtrlShiftG`, `CtrlShiftH`, `CtrlShiftI`, `CtrlShiftJ`, `CtrlShiftK`, `CtrlShiftL`, `CtrlShiftM`, `CtrlShiftN`, `CtrlShiftO`, `CtrlShiftP`, `CtrlShiftQ`, `CtrlShiftR`, `CtrlShiftS` (1), `CtrlShiftT`, `CtrlShiftU`, `CtrlShiftV`, `CtrlShiftW`, `CtrlShiftX`, `CtrlShiftY`, `CtrlShiftZ`, `CtrlT`, `CtrlU`, `CtrlV`, `CtrlW` (1), `CtrlX`, `CtrlY`, `CtrlZ`, `Del` (1), `F1`, `F10`, `F11`, `F12`, `F2`, `F3`, `F4`, `F5`, `F6`, `F7`, `F8`, `F9`, `Ins`, `None`, `ShiftDel`, `ShiftF1`, `ShiftF10`, `ShiftF11`, `ShiftF12`, `ShiftF2`, `ShiftF3`, `ShiftF4`, `ShiftF5`, `ShiftF6`, `ShiftF7`, `ShiftF8`, `ShiftF9`, `ShiftIns`: converted to `Keys` where a menu item takes it (#468)

#### `SizeGripStyle` (7)

mapped: → `SizeGripStyle`

Mapped (3): every member; used: `Hide` (5), `Show` (2)

#### `SizeType` (51)

mapped: → `SizeType`

Mapped (3): every member; used: `Absolute` (8), `AutoSize` (7), `Percent` (36)

#### `SortOrder` (2)

mapped: → `SortOrder`

Mapped (3): every member; used: `Ascending` (2)

#### `SplitContainer` (8)

mapped: → `SplitContainer`

Rewritten (5):

- `AutoScrollPosition`: dropped: A split container does not scroll its own content, so it stays at the origin; assigning it moves nothing.
- `BeginInit()`, `EndInit()`: dropped: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.

Mapped (30): `.ctor()` (4), `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (1), `ControlAdded`, `ControlRemoved`, `Controls`, `Dock` (2), `FixedPanel`, `IsSplitterFixed`, `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterCancelEventArgs)`, `Orientation`, `Padding`, `PaddingChanged`, `Panel1` (17), `Panel1Collapsed` (3), `Panel1MinSize`, `Panel2` (15), `Panel2Collapsed`, `Panel2MinSize`, `SplitterDistance` (7), `SplitterIncrement`, `SplitterMoved`, `SplitterMoving`, `SplitterRectangle`, `SplitterWidth` (2), `TabStop`, `TextChanged`

#### `Splitter` (12)

mapped: → `Splitter`

Rewritten (2):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (21): `.ctor()` (6), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle` (1), `Enter`, `FontChanged`, `ForeColorChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `MinExtra`, `MinSize` (3), `OnSplitterMoved(SplitterEventArgs)`, `OnSplitterMoving(SplitterEventArgs)`, `SplitPosition`, `SplitterMoved` (2), `SplitterMoving` (2), `TabStop` (6), `TabStopChanged`, `TextChanged`

#### `SplitterCancelEventArgs`

mapped: → `SplitterCancelEventArgs`

Mapped (5): every member

#### `SplitterCancelEventHandler`

mapped: → `System.EventHandler<SplitterCancelEventArgs>`

#### `SplitterEventArgs` (4)

mapped: → `SplitterEventArgs`

Mapped (5): every member; used: `SplitX` (4)

#### `SplitterEventHandler` (4)

mapped: → `System.EventHandler<SplitterEventArgs>`

#### `SplitterPanel`

mapped: → `Panel`

Out of scope (1):

- `.ctor(SplitContainer)`: a split container makes its two panels itself; reach them through `Panel1` and `Panel2`

Mapped (22): `Anchor`, `AutoSize`, `AutoSizeChanged`, `BorderStyle`, `Dock`, `DockChanged`, `DockPadding`, `Height`, `Location`, `LocationChanged`, `MaximumSize`, `MinimumSize`, `Name`, `Parent`, `Size`, `TabIndex`, `TabIndexChanged`, `TabStop`, `TabStopChanged`, `Visible`, `VisibleChanged`, `Width` (1)

#### `StatusBar` (2)

mapped: → `StatusStrip`

Rewritten (5):

- `OnPanelClick(StatusBarPanelClickEventArgs)`: an override becomes one of `OnItemClicked`, its `base` call too; the strip calls it for every click on a label (#762)
- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `PanelClick`, `ShowPanels`: translated

Mapped (11): `.ctor()` (1), `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `DrawItem`, `ForeColorChanged`, `OnDrawItem(StatusBarDrawItemEventArgs)`, `Paint`, `Panels`, `SizingGrip`, `TabStop`

#### `StatusBar.StatusBarPanelCollection`

mapped: → `ToolStripItemCollection`

Out of scope (1):

- `.ctor(StatusBar)`: a status strip creates its item collection itself; add, insert and remove labels through `Items`

Rewritten (1):

- `this[int]`: `this[i]` reads the label; assigning one replaces the label at the index (`RemoveAt`, then `Insert`) (#762)

Mapped (16): `Add(StatusBarPanel)`, `Add(string)`, `AddRange(StatusBarPanel[])`, `Clear()`, `Contains(StatusBarPanel)`, `ContainsKey(string)`, `Count`, `GetEnumerator()`, `IndexOf(StatusBarPanel)`, `IndexOfKey(string)`, `Insert(int, StatusBarPanel)`, `IsReadOnly`, `Remove(StatusBarPanel)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[string]`

#### `StatusBarDrawItemEventArgs`

mapped: → `StatusStripDrawItemEventArgs`

Mapped (3): every member

#### `StatusBarDrawItemEventHandler`

mapped: → `System.EventHandler<StatusStripDrawItemEventArgs>`

#### `StatusBarPanel`

mapped: → `ToolStripStatusLabel`

Rewritten (7):

- `BeginInit()`, `EndInit()`: dropped: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
- `Name`: dropped: NativeForms tool strip items have no Name; the field identifies the item.
- `Style`: translated: OwnerDraw makes the label an owner-drawn one, which the strip's DrawItem paints.
- `AutoSize`: translated: Spring springs, Contents sizes the label to its text and None, the default, keeps its Width (AutoSize off); in InitializeComponent each panel gets these directly.
- `BorderStyle`: translated: Sunken, the default, and Raised become a sunken or raised border on all sides; None has none.
- `Parent`: translated: The status strip the label is on.

Mapped (8): `.ctor()`, `Alignment`, `Icon`, `MinWidth`, `Tag`, `Text`, `ToolTipText`, `Width`

#### `StatusBarPanelAutoSize`

mapped: → `WinForms.StatusBarPanelAutoSize`

Mapped (3): every member

#### `StatusBarPanelBorderStyle`

mapped: → `WinForms.StatusBarPanelBorderStyle`

Mapped (3): every member

#### `StatusBarPanelClickEventArgs`

mapped: → `ToolStripItemClickedEventArgs`

Rewritten (2):

- `.ctor(StatusBarPanel, MouseButtons, int, int, int)`: `new ToolStripItemClickedEventArgs(panel)`: the button, the click count and the position are not passed (#762)
- `StatusBarPanel`: read as `ClickedItem`, the clicked label (#762)

#### `StatusBarPanelClickEventHandler`

mapped: → `System.EventHandler<ToolStripItemClickedEventArgs>`

#### `StatusBarPanelStyle`

mapped: → `WinForms.StatusBarPanelStyle`

Mapped (2): every member

#### `StatusStrip` (28)

mapped: → `StatusStrip`

Mapped (11): every member; used: `.ctor()` (10), `Padding` (4), `SizeGripBounds` (1), `SizingGrip` (3)

#### `StructFormat`

out of scope: documented by WinForms as not used: no public member takes or returns it

Out of scope (3):

- `Ansi`, `Auto`, `Unicode`: documented by WinForms as not used: no public member takes or returns it

#### `SystemColorMode` (1)

mapped: → `SystemColorMode`

Mapped (3): every member; used: `Classic` (1)

#### `SystemInformation` (13)

mapped: → `SystemInformation`

Mapped (110): every member; used: `DoubleClickSize` (3), `DoubleClickTime` (3), `DragSize` (1), `HighContrast` (1), `MenuFont` (2), `MouseHoverTime` (1), `VirtualScreen` (2)

#### `SystemParameter`

mapped: → `SystemParameter`

Mapped (11): every member

#### `TabAlignment` (1)

mapped: → `TabAlignment`

Mapped (4): every member; used: `Right` (1)

#### `TabAppearance`

mapped: → `TabAppearance`

Mapped (3): every member

#### `TabControl` (15)

mapped: → `TabControl`

Out of scope (1):

- `GetItems(Type)`: an array of an element type known only at run time, which NativeAOT cannot create; override `GetItems()`

Mapped (49): `.ctor()` (7), `Alignment` (1), `Appearance`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `DeselectTab(TabPage)`, `DeselectTab(int)`, `DeselectTab(string)`, `Deselected` (1), `Deselecting`, `DrawItem` (1), `DrawMode` (1), `ForeColorChanged`, `GetControl(int)`, `GetItems()`, `GetTabRect(int)` (1), `GetToolTipText(object)`, `HotTrack`, `ImageList`, `ItemSize` (3), `Multiline` (2), `OnDeselected(TabControlEventArgs)`, `OnDeselecting(TabControlCancelEventArgs)`, `OnDrawItem(DrawItemEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnSelected(TabControlEventArgs)`, `OnSelectedIndexChanged(EventArgs)`, `OnSelecting(TabControlCancelEventArgs)`, `Padding`, `Paint`, `RemoveAll()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `RowCount`, `SelectTab(TabPage)`, `SelectTab(int)` (4), `SelectTab(string)`, `Selected`, `SelectedIndex` (23), `SelectedIndexChanged` (1), `SelectedTab` (33), `Selecting`, `ShowToolTips` (1), `SizeMode` (1), `TabCount` (13), `TabPages` (19), `TextChanged`, `UpdateTabSelection(bool)`

#### `TabControl.ControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(TabControl)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `TabControl.TabPageCollection`

mapped: → `TabPageCollection` (through `TabControl.TabPages`)

Out of scope (1):

- `.ctor(TabControl)`: the tab control creates its `TabPages` itself, so add, insert and remove pages through it

Mapped (24): `Add(TabPage)` (1), `Add(string)`, `Add(string, string)`, `Add(string, string, int)`, `Add(string, string, string)`, `AddRange(params TabPage[])`, `Clear()`, `Contains(TabPage)`, `ContainsKey(string)`, `Count` (1), `GetEnumerator()`, `IndexOf(TabPage)` (1), `IndexOfKey(string)`, `Insert(int, TabPage)`, `Insert(int, string)`, `Insert(int, string, string)`, `Insert(int, string, string, int)`, `Insert(int, string, string, string)`, `IsReadOnly`, `Remove(TabPage)`, `RemoveAt(int)` (2), `RemoveByKey(string)`, `this[int]` (11), `this[string]`

#### `TabControlAction`

mapped: → `TabControlAction`

Mapped (4): every member

#### `TabControlCancelEventArgs`

mapped: → `TabControlCancelEventArgs`

Mapped (4): every member

#### `TabControlCancelEventHandler`

mapped: → `System.EventHandler<TabControlCancelEventArgs>`

#### `TabControlEventArgs`

mapped: → `TabControlEventArgs`

Mapped (4): every member

#### `TabControlEventHandler`

mapped: → `System.EventHandler<TabControlEventArgs>`

#### `TabDrawMode` (1)

mapped: → `TabDrawMode`

Mapped (2): every member; used: `OwnerDrawFixed` (1)

#### `TabPage` (73)

mapped: → `TabPage`

Rewritten (1):

- `UseVisualStyleBackColor` (30): dropped: NativeForms always draws in the current theme; there is no classic look to opt out of.

Mapped (20): `.ctor()` (34), `.ctor(string)`, `AutoSizeChanged`, `DockChanged`, `Enabled`, `EnabledChanged`, `GetTabPageOfComponent(object)`, `ImageIndex`, `ImageKey`, `Location` (33), `LocationChanged`, `PreferredSize`, `TabIndex` (33), `TabIndexChanged`, `TabStop`, `TabStopChanged`, `TextChanged`, `ToolTipText` (2), `Visible`, `VisibleChanged`

#### `TabPage.TabPageControlCollection`

out of scope: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Out of scope (1):

- `.ctor(TabPage)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

#### `TabRenderer`

mapped: → `WinForms.Drawing.TabRenderer`

Mapped (10): every member

#### `TabSizeMode` (1)

mapped: → `TabSizeMode`

Mapped (3): every member; used: `Fixed` (1)

#### `TableLayoutCellPaintEventArgs`

mapped: → `TableLayoutCellPaintEventArgs`

Out of scope (1):

- `.ctor(Graphics, Rectangle, Rectangle, int, int)`: the table raises CellPaint with arguments of its own, which code reads but does not create

Mapped (3): `CellBounds`, `Column`, `Row`

#### `TableLayoutCellPaintEventHandler`

mapped: → `System.EventHandler<TableLayoutCellPaintEventArgs>`

#### `TableLayoutColumnStyleCollection`

mapped: → `TableLayoutStyleCollection<ColumnStyle>` (through `TableLayoutPanel.ColumnStyles`)

Mapped (6): every member; used: `Add(ColumnStyle)` (28), `this[int]` (3)

#### `TableLayoutControlCollection`

mapped: → `TableLayoutControlCollection`

Out of scope (1):

- `.ctor(TableLayoutPanel)`: a control's own child collection class; a NativeForms control creates its `Controls` itself, so add, move and remove children through it

Mapped (2): `Add(Control, int, int)` (82), `Container`

#### `TableLayoutPanel` (30)

mapped: → `TableLayoutPanel`

Mapped (26): every member; used: `.ctor()` (17), `CellBorderStyle` (2), `ColumnCount` (13), `ColumnStyles` (31), `Controls` (84), `GetColumn(Control)` (2), `GetControlFromPosition(int, int)` (1), `GetRow(Control)` (2), `GrowStyle` (1), `RowCount` (12), `RowStyles` (26), `SetColumnSpan(Control, int)` (7), `SetRowSpan(Control, int)` (3)

#### `TableLayoutPanelCellBorderStyle` (2)

mapped: → `TableLayoutPanelCellBorderStyle`

Mapped (7): every member; used: `Inset` (1), `Single` (1)

#### `TableLayoutPanelCellPosition`

mapped: → `TableLayoutPanelCellPosition`

Mapped (6): every member

#### `TableLayoutPanelGrowStyle` (1)

mapped: → `TableLayoutPanelGrowStyle`

Mapped (3): every member; used: `FixedSize` (1)

#### `TableLayoutRowStyleCollection`

mapped: → `TableLayoutStyleCollection<RowStyle>` (through `TableLayoutPanel.RowStyles`)

Mapped (6): every member; used: `Add(RowStyle)` (23), `this[int]` (3)

#### `TableLayoutSettings`

mapped: → `TableLayoutSettings`

Mapped (15): every member

#### `TableLayoutStyle`

mapped: → `TableLayoutStyle`

Out of scope (1):

- `.ctor()`: the constructor of an abstract base: ColumnStyle and RowStyle are the styles to create, a subclass of LayoutEngine the engine, and a container hands out its settings

Mapped (1): `SizeType`

#### `TableLayoutStyleCollection`

out of scope: the untyped base of the column and row style collections, which NativeForms types per axis: reach the styles through `ColumnStyles` (`TableLayoutStyleCollection<ColumnStyle>`) or `RowStyles`

Out of scope (5):

- `Add(TableLayoutStyle)`, `Clear()`, `Count`, `RemoveAt(int)`, `this[int]`: the untyped base of the column and row style collections, which NativeForms types per axis: reach the styles through `ColumnStyles` (`TableLayoutStyleCollection<ColumnStyle>`) or `RowStyles`

#### `TaskDialog` (19)

mapped: → `TaskDialog`

Out of scope (4):

- `Handle`: the Win32 window handle of the dialog while it shows; the dialog the toolkit composes where the platform has none owns no such handle, and NativeForms changes a shown dialog through its page
- `ShowDialogAsync(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(TaskDialogPage, TaskDialogStartupLocation)`, `ShowDialogAsync(nint, TaskDialogPage, TaskDialogStartupLocation)`: the experimental asynchronous show (WFO5002); NativeForms shows a task dialog through ShowDialog

Mapped (4): `Close()`, `ShowDialog(IWin32Window, TaskDialogPage, TaskDialogStartupLocation)` (12), `ShowDialog(TaskDialogPage, TaskDialogStartupLocation)` (7), `ShowDialog(nint, TaskDialogPage, TaskDialogStartupLocation)`

#### `TaskDialogButton` (79)

mapped: → `TaskDialogButton`

Mapped (22): every member; used: `.ctor(string, bool, bool)` (6), `AllowCloseDialog` (8), `Cancel` (6), `Click` (14), `Close` (8), `Enabled` (10), `Help` (2), `No` (12), `OK` (2), `PerformClick()` (2), `ShowShieldIcon` (2), `Visible` (2), `Yes` (10), `op_Equality(TaskDialogButton, TaskDialogButton)` (12)

#### `TaskDialogButtonCollection`

mapped: → `TaskDialogButtonCollection`

Mapped (2): every member

#### `TaskDialogCommandLinkButton` (20)

mapped: → `TaskDialogCommandLinkButton`

Mapped (3): every member; used: `.ctor(string, string, bool, bool)` (16)

#### `TaskDialogControl`

mapped: → `TaskDialogControl`

Mapped (2): every member; used: `Tag` (8)

#### `TaskDialogExpander` (4)

mapped: → `TaskDialogExpander`

Mapped (8): every member; used: `.ctor()` (3), `.ctor(string)` (2), `Expanded` (2), `ExpandedChanged` (2), `Position` (4), `Text` (5)

#### `TaskDialogExpanderPosition` (4)

mapped: → `TaskDialogExpanderPosition`

Mapped (2): every member; used: `AfterFootnote` (4)

#### `TaskDialogFootnote` (2)

mapped: → `TaskDialogFootnote`

Mapped (5): every member; used: `.ctor()` (3), `Text` (3)

#### `TaskDialogIcon` (14)

mapped: → `TaskDialogIcon`

Out of scope (1):

- `IconHandle`: the Win32 icon handle (HICON) of a custom icon; a NativeForms TaskDialogIcon carries an image that each backend turns into its own icon

Mapped (14): `.ctor(Bitmap)`, `.ctor(Icon)` (2), `.ctor(nint)`, `Dispose()`, `Error`, `Information` (2), `None`, `Shield`, `ShieldBlueBar`, `ShieldErrorRedBar`, `ShieldGrayBar`, `ShieldSuccessGreenBar` (4), `ShieldWarningYellowBar` (2), `Warning` (4)

#### `TaskDialogLinkClickedEventArgs`

mapped: → `TaskDialogLinkClickedEventArgs`

Mapped (2): every member; used: `LinkHref` (1)

#### `TaskDialogPage` (35)

mapped: → `TaskDialogPage`

Mapped (27): every member; used: `.ctor()` (25), `AllowCancel` (6), `AllowMinimize` (6), `Buttons` (36), `Caption` (17), `Created` (6), `DefaultButton` (6), `Destroyed` (4), `EnableLinks` (1), `Expander` (11), `Footnote` (3), `Heading` (23), `HelpRequest` (2), `Icon` (14), `LinkClicked` (1), `Navigate(TaskDialogPage)` (6), `ProgressBar` (8), `RadioButtons` (4), `Text` (21), `Verification` (14)

#### `TaskDialogProgressBar` (6)

mapped: → `TaskDialogProgressBar`

Mapped (7): every member; used: `.ctor()` (4), `State` (8), `Value` (4)

#### `TaskDialogProgressBarState` (8)

mapped: → `TaskDialogProgressBarState`

Mapped (6): every member; used: `Marquee` (4), `Normal` (2), `Paused` (2)

#### `TaskDialogRadioButton` (4)

mapped: → `TaskDialogRadioButton`

Mapped (6): every member; used: `Checked` (4), `CheckedChanged` (4)

#### `TaskDialogRadioButtonCollection`

mapped: → `TaskDialogRadioButtonCollection`

Mapped (2): every member; used: `Add(string)` (4)

#### `TaskDialogStartupLocation`

mapped: → `TaskDialogStartupLocation`

Mapped (2): every member

#### `TaskDialogVerificationCheckBox` (8)

mapped: → `TaskDialogVerificationCheckBox`

Mapped (6): every member; used: `.ctor()` (4), `.ctor(string, bool)` (2), `Checked` (6), `CheckedChanged` (4), `Text` (4)

#### `TextBox` (453)

mapped: → `TextBox`

Rewritten (1):

- `OnTextAlignChanged(EventArgs)`: an override runs from the `TextAlignChanged` event

Mapped (13): `.ctor()` (218), `AcceptsReturn` (40), `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `CharacterCasing` (2), `PasswordChar` (4), `Paste(string)`, `PlaceholderText` (1), `ScrollBars` (9), `TextAlign` (1), `TextAlignChanged` (2), `UseSystemPasswordChar` (7)

#### `TextBoxBase`

mapped: → `TextBox`

Rewritten (2):

- `OnHideSelectionChanged(EventArgs)`: an override runs from the `HideSelectionChanged` event
- `OnModifiedChanged(EventArgs)`: an override runs from the `ModifiedChanged` event

Mapped (52): `AcceptsTab` (2), `AcceptsTabChanged` (2), `AppendText(string)`, `AutoSizeChanged` (2), `BackgroundImageChanged` (2), `BackgroundImageLayoutChanged` (2), `BorderStyle` (10), `BorderStyleChanged` (2), `CanUndo` (1), `Clear()` (5), `ClearUndo()`, `Click` (6), `ContainsNavigationKeyCode(Keys)`, `Copy()` (1), `Cut()` (1), `DeselectAll()`, `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)` (3), `GetFirstCharIndexFromLine(int)` (13), `GetFirstCharIndexOfCurrentLine()` (3), `GetLineFromCharIndex(int)` (6), `GetPositionFromCharIndex(int)` (12), `HideSelection` (1), `HideSelectionChanged` (2), `Lines` (3), `MaxLength` (102), `Modified`, `ModifiedChanged` (2), `MouseClick` (2), `Multiline` (23), `MultilineChanged` (2), `OnAcceptsTabChanged(EventArgs)`, `OnBorderStyleChanged(EventArgs)`, `OnMultilineChanged(EventArgs)`, `OnReadOnlyChanged(EventArgs)`, `Padding` (1), `PaddingChanged` (2), `Paint` (2), `Paste()` (1), `PreferredHeight`, `ReadOnly` (17), `ReadOnlyChanged` (2), `ScrollToCaret()`, `Select(int, int)` (2), `SelectAll()` (8), `SelectedText` (45), `SelectionLength` (71), `SelectionStart` (82), `ShortcutsEnabled`, `TextLength` (7), `Undo()` (1), `WordWrap` (7)

#### `TextBoxRenderer`

mapped: → `WinForms.Drawing.TextBoxRenderer`

Mapped (6): every member

#### `TextDataFormat` (2)

mapped: → `TextDataFormat`

Mapped (5): every member; used: `Text` (2)

#### `TextFormatFlags` (113)

mapped: → `Drawing.TextFormatFlags`

Mapped (28): every member; used: `EndEllipsis` (14), `HorizontalCenter` (9), `NoPadding` (1), `PathEllipsis` (1), `Right` (8), `RightToLeft` (12), `SingleLine` (15), `VerticalCenter` (16), `WordBreak` (3)

#### `TextImageRelation` (7)

mapped: → `Drawing.TextImageRelation`

Mapped (5): every member; used: `ImageAboveText` (1), `ImageBeforeText` (2), `TextAboveImage` (1), `TextBeforeImage` (1)

#### `TextRenderer` (51)

mapped: → `WinForms.Drawing.TextRenderer`

Mapped (28): every member; used: `DrawText(IDeviceContext, string, Font, Rectangle, Color, Color, TextFormatFlags)` (1), `DrawText(IDeviceContext, string, Font, Rectangle, Color, TextFormatFlags)` (28), `MeasureText(IDeviceContext, string, Font)` (1), `MeasureText(IDeviceContext, string, Font, Size, TextFormatFlags)` (2), `MeasureText(string, Font)` (11), `MeasureText(string, Font, Size, TextFormatFlags)` (7)

#### `ThreadExceptionDialog` (1)

mapped: → `ThreadExceptionDialog`

Mapped (2): every member; used: `.ctor(Exception)` (1)

#### `TickStyle` (6)

mapped: → `TickStyle`

Mapped (4): every member; used: `BottomRight` (3), `None` (3)

#### `Timer` (73)

mapped: → `Timer`

Rewritten (2):

- `OnTick(EventArgs)`: an override runs from the `Tick` event
- `.ctor(IContainer)` (13): in `InitializeComponent`: created, then added to the form's component container

Mapped (7): `.ctor()` (18), `Enabled` (54), `Interval` (41), `Start()` (10), `Stop()` (14), `Tag`, `Tick` (32)

#### `ToolBar`

mapped: → `ToolStrip`

Rewritten (12):

- `OnButtonClick(ToolBarButtonClickEventArgs)`: an override becomes one of `OnItemClicked`, its `base` call too; the strip calls it for every click on an item (#762)
- `OnButtonDropDown(ToolBarButtonClickEventArgs)`: an override becomes one of `OnItemDropDownOpening`, its `base` call too; the strip calls it before a drop-down button opens (#762)
- `Wrappable`: dropped: Items that do not fit go to the overflow button; with Wrappable = false WinForms cuts them off.
- `Divider`: dropped: NativeForms draws no line above a tool strip, which is what Divider = false asks for; the designer does not write the default.
- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.
- `ButtonClick`, `ButtonDropDown`, `DropDownArrows`, `ImageList`, `ShowToolTips`: translated
- `ImageSize`: translated: The size the strip draws the button images at.

Mapped (15): `.ctor()`, `Appearance`, `AutoSizeChanged`, `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `ButtonSize`, `Buttons`, `ForeColorChanged`, `Paint`, `RightToLeftChanged`, `TabStop`, `TextAlign`, `TextChanged`

#### `ToolBar.ToolBarButtonCollection`

mapped: → `ToolStripItemCollection`

Out of scope (1):

- `.ctor(ToolBar)`: a tool strip creates its item collection itself; add, insert and remove items through `Items`

Rewritten (1):

- `this[int]`: `this[i]` reads the item; assigning one replaces the item at the index (`RemoveAt`, then `Insert`) (#762)

Mapped (16): `Add(ToolBarButton)`, `Add(string)`, `AddRange(ToolBarButton[])`, `Clear()`, `Contains(ToolBarButton)`, `ContainsKey(string)`, `Count`, `GetEnumerator()`, `IndexOf(ToolBarButton)`, `IndexOfKey(string)`, `Insert(int, ToolBarButton)`, `IsReadOnly`, `Remove(ToolBarButton)`, `RemoveAt(int)`, `RemoveByKey(string)`, `this[string]`

#### `ToolBarAppearance`

mapped: → `WinForms.ToolBarAppearance`

Mapped (2): every member

#### `ToolBarButton`

mapped: → `ToolStripButton`

Rewritten (6):

- `Name`: dropped: NativeForms tool strip items have no Name; the field identifies the item.
- `DropDownMenu`: translated
- `Style`: translated: In InitializeComponent it picks the item type, ToggleButton with CheckOnClick; in code it reads the item's kind back and switches a button between PushButton and ToggleButton, as the item type cannot change.
- `PartialPush`: translated: Shown as the mixed check state.
- `Rectangle`: translated: The button's bounds on the strip.
- `Parent`: translated: The tool strip the item is on.

Mapped (10): `.ctor()`, `.ctor(string)`, `Enabled`, `ImageIndex`, `ImageKey`, `Pushed`, `Tag`, `Text`, `ToolTipText`, `Visible`

#### `ToolBarButtonClickEventArgs`

mapped: → `ToolStripItemClickedEventArgs`

Rewritten (2):

- `.ctor(ToolBarButton)`: `new ToolStripItemClickedEventArgs(button)` (#762)
- `Button`: read as `ClickedItem`, the clicked item (#762)

#### `ToolBarButtonClickEventHandler`

mapped: → `System.EventHandler<ToolStripItemClickedEventArgs>`

#### `ToolBarButtonStyle`

mapped: → `WinForms.ToolBarButtonStyle`

Mapped (4): every member

#### `ToolBarTextAlign`

mapped: → `WinForms.ToolBarTextAlign`

Mapped (2): every member

#### `ToolStrip` (59)

mapped: → `ToolStrip`

Out of scope (1):

- `SetItemParent(ToolStripItem, ToolStrip)`: an item's parent is the strip whose `Items` hold it; NativeForms moves an item by adding it to the other strip's `Items`, which takes it out of the old one

Rewritten (7):

- `HorizontalScroll`, `VerticalScroll`: dropped: A tool strip does not scroll its own content, so it has no scroll bars of its own.
- `AutoScrollPosition`: dropped: A tool strip does not scroll its own content, so it stays at the origin; assigning it moves nothing.
- `AllowClickThrough`: dropped: NativeForms strips always act on the click that activates their window, which is what AllowClickThrough = true asks for; the designer writes it only then.
- `AutoScrollMargin`, `AutoScrollMinSize`, `SetAutoScrollMargin(int, int)`: dropped: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.

Mapped (70): `.ctor()` (15), `.ctor(params ToolStripItem[])`, `AllowItemReorder` (2), `AllowMerge`, `AutoSizeChanged`, `BackColor` (14), `BeginDrag`, `CanOverflow` (2), `CausesValidation`, `CausesValidationChanged`, `ControlAdded`, `ControlRemoved`, `Controls`, `CreateDefaultItem(string, Image, EventHandler)`, `CreateLayoutSettings(ToolStripLayoutStyle)`, `CursorChanged`, `DefaultDock`, `DefaultDropDownDirection`, `DefaultGripMargin`, `DefaultShowItemToolTips`, `DisplayedItems`, `EndDrag`, `ForeColor` (6), `ForeColorChanged`, `GetChildAtPoint(Point)`, `GetChildAtPoint(Point, GetChildAtPointSkip)`, `GetItemAt(Point)`, `GetItemAt(int, int)`, `GetNextItem(ToolStripItem, ArrowDirection)`, `GripDisplayStyle`, `GripMargin` (3), `GripRectangle`, `GripStyle` (6), `HasChildren`, `ImageList` (1), `ImageScalingSize` (10), `IsCurrentlyDragging`, `IsDropDown`, `ItemAdded`, `ItemClicked` (1), `ItemRemoved`, `Items` (108), `LayoutCompleted`, `LayoutSettings`, `LayoutStyle` (5), `LayoutStyleChanged`, `MaxItemSize`, `OnBeginDrag(EventArgs)`, `OnEndDrag(EventArgs)`, `OnItemAdded(ToolStripItemEventArgs)`, `OnItemClicked(ToolStripItemClickedEventArgs)` (3), `OnItemRemoved(ToolStripItemEventArgs)`, `OnLayoutCompleted(EventArgs)`, `OnLayoutStyleChanged(EventArgs)`, `OnPaintGrip(PaintEventArgs)`, `OnRendererChanged(EventArgs)`, `Orientation` (3), `OverflowButton`, `PaintGrip`, `RenderMode` (18), `Renderer` (12), `RendererChanged`, `ResetMinimumSize()`, `RestoreFocus()`, `SetDisplayedItems()`, `SetItemLocation(ToolStripItem, Point)`, `ShowItemToolTips` (1), `Stretch` (1), `TabStop` (7), `TextDirection`

#### `ToolStrip.ToolStripAccessibleObject`

mapped: → `ControlAccessibleObject`

Mapped (1): every member

#### `ToolStripArrowRenderEventArgs` (4)

mapped: → `ToolStripArrowRenderEventArgs`

Mapped (6): every member; used: `ArrowColor` (2), `ArrowRectangle` (12), `Graphics` (2), `Item` (3)

#### `ToolStripArrowRenderEventHandler`

mapped: → `System.EventHandler<ToolStripArrowRenderEventArgs>`

#### `ToolStripButton` (179)

mapped: → `ToolStripButton`

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (12): `.ctor()` (82), `.ctor(Image)`, `.ctor(string)` (3), `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `AutoToolTip`, `CheckOnClick` (16), `CheckState` (8), `CheckStateChanged`, `Checked` (86), `CheckedChanged` (3)

#### `ToolStripComboBox` (14)

mapped: → `ToolStripComboBox`

Rewritten (6):

- `OnDropDownClosed(EventArgs)`: an override runs from the `DropDownClosed` event
- `OnDropDownStyleChanged(EventArgs)`: an override runs from the `DropDownStyleChanged` event
- `OnDropDown(EventArgs)`: an override runs from the `DropDown` event
- `OnSelectedIndexChanged(EventArgs)`: an override runs from the `SelectedIndexChanged` event
- `OnSelectionChangeCommitted(EventArgs)`: an override runs from the `SelectionChangeCommitted` event
- `OnTextUpdate(EventArgs)`: an override runs from the `TextUpdate` event

Mapped (37): `.ctor()` (6), `.ctor(Control)`, `.ctor(string)`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BeginUpdate()` (1), `ComboBox`, `DoubleClick`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle` (3), `DropDownStyleChanged`, `DropDownWidth`, `DroppedDown`, `EndUpdate()` (1), `FindString(string)` (1), `FindString(string, int)`, `FindStringExact(string)` (3), `FindStringExact(string, int)`, `FlatStyle`, `GetItemHeight(int)`, `IntegralHeight`, `Items` (15), `MaxDropDownItems` (1), `MaxLength`, `Select(int, int)`, `SelectAll()` (1), `SelectedIndex` (5), `SelectedIndexChanged` (3), `SelectedItem` (5), `SelectedText`, `SelectionLength`, `SelectionStart`, `Sorted`, `TextUpdate`

#### `ToolStripContainer`

mapped: → `ToolStripContainer`

Mapped (25): every member

#### `ToolStripContentPanel`

mapped: → `ToolStripContentPanel`

Mapped (20): every member

#### `ToolStripContentPanelRenderEventArgs`

mapped: → `ToolStripContentPanelRenderEventArgs`

Mapped (4): every member

#### `ToolStripContentPanelRenderEventHandler`

mapped: → `System.EventHandler<ToolStripContentPanelRenderEventArgs>`

#### `ToolStripControlHost` (8)

mapped: → `ToolStripControlHost`

Rewritten (9):

- `OnEnter(EventArgs)`: an override runs from the `Enter` event
- `OnGotFocus(EventArgs)`: an override runs from the `GotFocus` event
- `OnKeyDown(KeyEventArgs)`: an override runs from the `KeyDown` event
- `OnKeyPress(KeyPressEventArgs)`: an override runs from the `KeyPress` event
- `OnKeyUp(KeyEventArgs)`: an override runs from the `KeyUp` event
- `OnLeave(EventArgs)`: an override runs from the `Leave` event
- `OnLostFocus(EventArgs)`: an override runs from the `LostFocus` event
- `OnValidated(EventArgs)`: an override runs from the `Validated` event
- `OnValidating(CancelEventArgs)`: an override runs from the `Validating` event

Mapped (28): `.ctor(Control)` (6), `.ctor(Control, string)`, `CausesValidation`, `Control` (1), `ControlAlign`, `DisplayStyle`, `DisplayStyleChanged`, `DoubleClickEnabled`, `Enter`, `Focus()` (2), `Focused` (2), `GotFocus` (1), `ImageAlign`, `ImageScaling`, `ImageTransparentColor`, `KeyDown` (1), `KeyPress` (1), `KeyUp`, `Leave`, `LostFocus`, `OnHostedControlResize(EventArgs)`, `OnSubscribeControlEvents(Control)` (2), `OnUnsubscribeControlEvents(Control)` (2), `RightToLeftAutoMirrorImage`, `TextAlign`, `TextImageRelation`, `Validated`, `Validating`

#### `ToolStripControlHost.ToolStripHostedControlAccessibleObject`

mapped: → `ToolStripControlHost.ToolStripHostedControlAccessibleObject`

Mapped (1): every member

#### `ToolStripDropDown` (8)

mapped: → `ToolStripDropDown`

Out of scope (39):

- `AllowItemReorder`, `CanOverflow`, `ContextMenuStrip`, `ForeColorChanged`, `GiveFeedback`, `GripDisplayStyle`, `GripMargin`, `GripRectangle`, `GripStyle`, `Location`, `OverflowButton`, `Scroll`, `Stretch`, `TabIndex`, `TabIndexChanged`, `TabStopChanged`, `TextChanged`, `Validated`, `Validating`: hidden from code in WinForms (`[EditorBrowsable(Never)]`): an inherited member re-declared only to retire it on strips, drop-downs and items, where it does not apply
- `AllowTransparency`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `ChangeUICues`, `ContextMenuStripChanged`, `DockChanged`, `Enter`, `FontChanged`, `HelpRequested`, `ImeModeChanged`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Opacity`, `Region`, `RegionChanged`, `StyleChanged`, `TopLevel`, `TopMost`: the drop-down's own popup window as a Control; a NativeForms `ToolStripDropDown` is a component whose popup the menu engine opens on each backend, so window shape, layering, focus and keyboard events belong to that popup, and keys reach the items through `ProcessCmdKey`, `ProcessDialogKey` and `ProcessMnemonic`

Mapped (24): `.ctor()`, `AutoClose` (1), `BindingContextChanged`, `Close()` (1), `Close(ToolStripDropDownCloseReason)`, `Closed` (2), `Closing`, `DropShadowEnabled`, `IsAutoGenerated`, `OnClosed(ToolStripDropDownClosedEventArgs)`, `OnClosing(ToolStripDropDownClosingEventArgs)`, `OnOpened(EventArgs)`, `OnOpening(CancelEventArgs)`, `Opened`, `Opening` (5), `OwnerItem` (3), `Show()`, `Show(Control, Point)` (3), `Show(Control, Point, ToolStripDropDownDirection)` (1), `Show(Control, int, int)`, `Show(Point)` (9), `Show(Point, ToolStripDropDownDirection)` (4), `Show(int, int)`, `Visible` (7)

#### `ToolStripDropDown.ToolStripDropDownAccessibleObject`

out of scope: the element of a drop-down window; a NativeForms `ToolStripDropDown` is a component the menu engine shows, not a control, so there is no element of its own to derive from, and its items publish `ToolStripItem.ToolStripItemAccessibleObject`s

Out of scope (1):

- `.ctor(ToolStripDropDown)`: the element of a drop-down window; a NativeForms `ToolStripDropDown` is a component the menu engine shows, not a control, so there is no element of its own to derive from, and its items publish `ToolStripItem.ToolStripItemAccessibleObject`s

#### `ToolStripDropDownButton` (21)

mapped: → `ToolStripDropDownButton`

Mapped (9): every member; used: `.ctor()` (9)

#### `ToolStripDropDownCloseReason`

mapped: → `ToolStripDropDownCloseReason`

Mapped (5): every member

#### `ToolStripDropDownClosedEventArgs` (2)

mapped: → `ToolStripDropDownClosedEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosedEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosedEventArgs>`

#### `ToolStripDropDownClosingEventArgs`

mapped: → `ToolStripDropDownClosingEventArgs`

Mapped (2): every member

#### `ToolStripDropDownClosingEventHandler`

mapped: → `System.EventHandler<ToolStripDropDownClosingEventArgs>`

#### `ToolStripDropDownDirection` (11)

mapped: → `ToolStripDropDownDirection`

Mapped (7): every member; used: `AboveLeft` (1), `AboveRight` (6), `Default` (2)

#### `ToolStripDropDownItem` (5)

mapped: → `ToolStripDropDownItem`

Mapped (22): every member; used: `CreateDefaultDropDown()` (2), `DropDown` (6), `DropDownItemClicked` (3), `DropDownItems` (58), `DropDownOpening` (5), `HasDropDown` (1)

#### `ToolStripDropDownItemAccessibleObject`

mapped: → `ToolStripItem.ToolStripItemAccessibleObject`

Mapped (1): every member

#### `ToolStripDropDownMenu` (2)

mapped: → `ToolStripDropDownMenu`

Mapped (4): every member; used: `ShowCheckMargin` (1), `ShowImageMargin` (1)

#### `ToolStripGripDisplayStyle`

mapped: → `ToolStripGripDisplayStyle`

Mapped (2): every member

#### `ToolStripGripRenderEventArgs` (2)

mapped: → `ToolStripGripRenderEventArgs`

Mapped (4): every member; used: `GripBounds` (1), `GripStyle` (1)

#### `ToolStripGripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripGripRenderEventArgs>`

#### `ToolStripGripStyle` (8)

mapped: → `ToolStripGripStyle`

Mapped (2): every member; used: `Hidden` (7), `Visible` (1)

#### `ToolStripItem` (119)

mapped: → `ToolStripItem`

Mapped (163): every member; used: `AccessibleRole` (1), `Alignment` (19), `AllowDrop` (3), `AutoSize` (17), `AutoToolTip` (9), `BackColor` (5), `Bounds` (16), `Click` (241), `ContentRectangle` (8), `DefaultSize` (1), `DisplayStyle` (75), `DoDragDrop(object, DragDropEffects, Bitmap, Point, bool)` (3), `DragEnter` (3), `Enabled` (123), `Font` (7), `ForeColor` (24), `GetPreferredSize(Size)` (1), `Height` (7), `Image` (164), `ImageIndex` (10), `ImageKey` (1), `ImageScaling` (20), `ImageTransparentColor` (89), `Invalidate()` (1), `IsOnDropDown` (5), `Margin` (12), `MergeAction` (1), `MergeIndex` (5), `MouseDown` (3), `MouseUp` (3), `Name` (445), `Owner` (1), `Padding` (1), `PerformClick()` (6), `Pressed` (8), `Select()` (1), `Selected` (18), `Size` (448), `Tag` (114), `Text` (432), `TextAlign` (6), `TextChanged` (1), `ToolTipText` (30), `Visible` (7), `Width` (6)

#### `ToolStripItem.ToolStripItemAccessibleObject`

mapped: → `ToolStripItem.ToolStripItemAccessibleObject`

Mapped (2): every member

#### `ToolStripItemAlignment` (20)

mapped: → `ToolStripItemAlignment`

Mapped (2): every member; used: `Left` (1), `Right` (19)

#### `ToolStripItemClickedEventArgs` (8)

mapped: → `ToolStripItemClickedEventArgs`

Mapped (2): every member; used: `ClickedItem` (17)

#### `ToolStripItemClickedEventHandler` (1)

mapped: → `System.EventHandler<ToolStripItemClickedEventArgs>`

#### `ToolStripItemCollection` (2)

mapped: → `ToolStripItemCollection`

Mapped (21): every member; used: `Add(ToolStripItem)` (34), `Add(string)` (2), `Add(string, Image)` (4), `Add(string, Image, EventHandler)` (5), `AddRange(ToolStripItemCollection)` (1), `AddRange(params ToolStripItem[])` (87), `Clear()` (12), `Remove(ToolStripItem)` (1), `RemoveByKey(string)` (1), `this[int]` (1)

#### `ToolStripItemDisplayStyle` (75)

mapped: → `ToolStripItemDisplayStyle`

Mapped (4): every member; used: `Image` (61), `ImageAndText` (1), `Text` (13)

#### `ToolStripItemEventArgs`

mapped: → `ToolStripItemEventArgs`

Mapped (2): every member

#### `ToolStripItemEventHandler`

mapped: → `System.EventHandler<ToolStripItemEventArgs>`

#### `ToolStripItemImageRenderEventArgs` (3)

mapped: → `ToolStripItemImageRenderEventArgs`

Mapped (4): every member; used: `Image` (6), `ImageRectangle` (13)

#### `ToolStripItemImageRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemImageRenderEventArgs>`

#### `ToolStripItemImageScaling` (20)

mapped: → `ToolStripItemImageScaling`

Mapped (2): every member; used: `None` (17), `SizeToFit` (3)

#### `ToolStripItemOverflow`

mapped: → `ToolStripItemOverflow`

Mapped (3): every member

#### `ToolStripItemPlacement`

mapped: → `ToolStripItemPlacement`

Mapped (3): every member

#### `ToolStripItemRenderEventArgs` (9)

mapped: → `ToolStripItemRenderEventArgs`

Mapped (4): every member; used: `Graphics` (23), `Item` (73), `ToolStrip` (4)

#### `ToolStripItemRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemRenderEventArgs>`

#### `ToolStripItemTextRenderEventArgs` (3)

mapped: → `ToolStripItemTextRenderEventArgs`

Mapped (8): every member; used: `Text` (4), `TextFont` (1), `TextFormat` (1), `TextRectangle` (2)

#### `ToolStripItemTextRenderEventHandler`

mapped: → `System.EventHandler<ToolStripItemTextRenderEventArgs>`

#### `ToolStripLabel` (10)

mapped: → `ToolStripLabel`

Mapped (13): every member; used: `.ctor()` (5), `IsLink` (1)

#### `ToolStripLayoutStyle` (5)

mapped: → `ToolStripLayoutStyle`

Mapped (5): every member; used: `HorizontalStackWithOverflow` (3), `VerticalStackWithOverflow` (2)

#### `ToolStripManager` (4)

mapped: → `ToolStripManager`

Mapped (16): every member; used: `RenderMode` (2), `Renderer` (2)

#### `ToolStripManagerRenderMode` (3)

mapped: → `ToolStripRenderMode`

Mapped (3): every member; used: `Custom` (1)

#### `ToolStripMenuItem` (583)

mapped: → `ToolStripMenuItem`

Rewritten (2):

- `OnCheckStateChanged(EventArgs)`: an override runs from the `CheckStateChanged` event
- `OnCheckedChanged(EventArgs)`: an override runs from the `CheckedChanged` event

Mapped (18): `.ctor()` (264), `.ctor(Image)`, `.ctor(string)` (3), `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)` (6), `.ctor(string, Image, EventHandler, Keys)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`, `CheckOnClick` (18), `CheckState` (23), `CheckStateChanged`, `Checked` (73), `CheckedChanged` (6), `IsMdiWindowListEntry`, `Overflow`, `ShortcutKeyDisplayString`, `ShortcutKeys` (35), `ShowShortcutKeys`

#### `ToolStripOverflow` (1)

mapped: → `ToolStripOverflow`

Mapped (1): every member

#### `ToolStripOverflowButton`

mapped: → `ToolStripOverflowButton`

Mapped (1): every member

#### `ToolStripPanel`

mapped: → `ToolStripPanel`

Mapped (24): every member

#### `ToolStripPanel.ToolStripPanelRowCollection`

mapped: → `ToolStripPanel.ToolStripPanelRowCollection`

Mapped (13): every member

#### `ToolStripPanelRenderEventArgs`

mapped: → `ToolStripPanelRenderEventArgs`

Mapped (4): every member

#### `ToolStripPanelRenderEventHandler`

mapped: → `System.EventHandler<ToolStripPanelRenderEventArgs>`

#### `ToolStripPanelRow`

mapped: → `ToolStripPanelRow`

Mapped (17): every member

#### `ToolStripProfessionalRenderer` (5)

mapped: → `ToolStripProfessionalRenderer`

Mapped (4): every member; used: `.ctor()` (1), `.ctor(ProfessionalColorTable)` (1), `ColorTable` (16), `RoundedEdges` (1)

#### `ToolStripProgressBar` (8)

mapped: → `ToolStripProgressBarItem`

Out of scope (1):

- `ProgressBar`: the hosted ProgressBar control; NativeForms' strip progress item paints its gauge itself and hosts none, so set `Value`, `Minimum`, `Maximum`, `Step` and `Style` on the item

Rewritten (5):

- `KeyDown`, `KeyPress`, `KeyUp`, `Validated`, `Validating`: dropped: A progress bar takes no focus or keys; WinForms hides the event too.

Mapped (16): `.ctor()` (4), `.ctor(string)`, `Increment(int)`, `LocationChanged`, `MarqueeAnimationSpeed`, `Maximum` (1), `Minimum`, `OnRightToLeftLayoutChanged(EventArgs)`, `OwnerChanged`, `PerformStep()`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `TextChanged`, `Value` (6)

#### `ToolStripRenderEventArgs` (11)

mapped: → `ToolStripRenderEventArgs`

Mapped (7): every member; used: `AffectedBounds` (11), `Graphics` (9), `ToolStrip` (15)

#### `ToolStripRenderEventHandler`

mapped: → `System.EventHandler<ToolStripRenderEventArgs>`

#### `ToolStripRenderMode` (20)

mapped: → `ToolStripRenderMode`

Mapped (4): every member; used: `Custom` (7), `ManagerRenderMode` (3), `Professional` (4), `System` (3)

#### `ToolStripRenderer` (9)

mapped: → `ToolStripRenderer`

Mapped (70): every member; used: `Initialize(ToolStrip)` (4), `InitializeItem(ToolStripItem)` (4), `OnRenderArrow(ToolStripArrowRenderEventArgs)` (6), `OnRenderButtonBackground(ToolStripItemRenderEventArgs)` (3), `OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs)` (1), `OnRenderGrip(ToolStripGripRenderEventArgs)` (2), `OnRenderImageMargin(ToolStripRenderEventArgs)` (3), `OnRenderItemCheck(ToolStripItemImageRenderEventArgs)` (2), `OnRenderItemImage(ToolStripItemImageRenderEventArgs)` (1), `OnRenderItemText(ToolStripItemTextRenderEventArgs)` (3), `OnRenderMenuItemBackground(ToolStripItemRenderEventArgs)` (5), `OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs)` (3), `OnRenderSeparator(ToolStripSeparatorRenderEventArgs)` (6), `OnRenderStatusStripSizingGrip(ToolStripRenderEventArgs)` (1), `OnRenderToolStripBackground(ToolStripRenderEventArgs)` (7), `OnRenderToolStripBorder(ToolStripRenderEventArgs)` (7)

#### `ToolStripSeparator` (121)

mapped: → `ToolStripSeparator`

Mapped (16): every member; used: `.ctor()` (62)

#### `ToolStripSeparatorRenderEventArgs` (5)

mapped: → `ToolStripSeparatorRenderEventArgs`

Mapped (2): every member; used: `Vertical` (1)

#### `ToolStripSeparatorRenderEventHandler`

mapped: → `System.EventHandler<ToolStripSeparatorRenderEventArgs>`

#### `ToolStripSplitButton` (10)

mapped: → `ToolStripSplitButton`

Rewritten (1):

- `OnDefaultItemChanged(EventArgs)`: an override runs from the `DefaultItemChanged` event

Mapped (24): `.ctor()` (5), `.ctor(Image)`, `.ctor(string)`, `.ctor(string, Image)`, `.ctor(string, Image, EventHandler)`, `.ctor(string, Image, EventHandler, string)`, `.ctor(string, Image, params ToolStripItem[])`, `AutoToolTip`, `ButtonBounds`, `ButtonClick` (2), `ButtonDoubleClick`, `ButtonPressed`, `ButtonSelected`, `DefaultItem`, `DefaultItemChanged`, `DropDownButtonBounds`, `DropDownButtonPressed`, `DropDownButtonSelected`, `DropDownButtonWidth`, `OnButtonClick(EventArgs)`, `OnButtonDoubleClick(EventArgs)`, `PerformButtonClick()`, `ResetDropDownButtonWidth()`, `SplitterBounds`

#### `ToolStripSplitButton.ToolStripSplitButtonAccessibleObject`

mapped: → `ToolStripItem.ToolStripItemAccessibleObject`

Mapped (1): every member

#### `ToolStripStatusLabel` (28)

mapped: → `ToolStripStatusLabel`

Mapped (11): every member; used: `.ctor()` (14), `Spring` (3)

#### `ToolStripStatusLabelBorderSides`

mapped: → `ToolStripStatusLabelBorderSides`

Mapped (6): every member

#### `ToolStripSystemRenderer`

mapped: → `ToolStripSystemRenderer`

Mapped (1): every member

#### `ToolStripTextBox` (6)

mapped: → `ToolStripTextBox`

Rewritten (7):

- `OnAcceptsTabChanged(EventArgs)`: an override runs from the `AcceptsTabChanged` event
- `OnBorderStyleChanged(EventArgs)`: an override runs from the `BorderStyleChanged` event
- `OnHideSelectionChanged(EventArgs)`: an override runs from the `HideSelectionChanged` event
- `OnModifiedChanged(EventArgs)`: an override runs from the `ModifiedChanged` event
- `OnMultilineChanged(EventArgs)`: an override runs from the `MultilineChanged` event
- `OnReadOnlyChanged(EventArgs)`: an override runs from the `ReadOnlyChanged` event
- `Lines`: translated: The lines are the text split at its line breaks, and joined with Environment.NewLine, as in WinForms.

Mapped (48): `.ctor()` (3), `.ctor(Control)`, `.ctor(string)`, `AcceptsReturn` (1), `AcceptsTab`, `AcceptsTabChanged`, `AppendText(string)`, `AutoCompleteCustomSource`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CanUndo`, `CharacterCasing`, `Clear()`, `ClearUndo()`, `Copy()`, `Cut()`, `DeselectAll()`, `GetCharFromPosition(Point)`, `GetCharIndexFromPosition(Point)`, `GetFirstCharIndexFromLine(int)`, `GetFirstCharIndexOfCurrentLine()`, `GetLineFromCharIndex(int)`, `GetPositionFromCharIndex(int)`, `HideSelection`, `HideSelectionChanged`, `MaxLength`, `Modified`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `Paste()`, `ReadOnly`, `ReadOnlyChanged`, `ScrollToCaret()`, `Select(int, int)`, `SelectAll()`, `SelectedText`, `SelectionLength`, `SelectionStart`, `ShortcutsEnabled`, `TextBox`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextLength`, `Undo()`, `WordWrap`

#### `ToolStripTextDirection`

mapped: → `ToolStripTextDirection`

Mapped (4): every member

#### `ToolTip` (51)

mapped: → `ToolTip`

Out of scope (1):

- `CreateParams`: Win32 window class and style bits; each backend creates its own native widgets

Rewritten (2):

- `ShowAlways` (4): dropped: Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default.
- `.ctor(IContainer)` (23): in `InitializeComponent`: created, then added to the form's component container

Mapped (30): `.ctor()` (2), `Active` (10), `AutoPopDelay` (4), `AutomaticDelay` (2), `BackColor`, `CanExtend(object)`, `Draw`, `ForeColor`, `GetToolTip(Control)` (6), `Hide(IWin32Window)` (2), `InitialDelay` (3), `IsBalloon` (2), `OwnerDraw`, `Popup` (2), `RemoveAll()`, `ReshowDelay` (3), `SetToolTip(Control, string)` (48), `Show(string, IWin32Window)`, `Show(string, IWin32Window, Point)` (2), `Show(string, IWin32Window, Point, int)`, `Show(string, IWin32Window, int)`, `Show(string, IWin32Window, int, int)`, `Show(string, IWin32Window, int, int, int)` (2), `StopTimer()`, `StripAmpersands`, `Tag`, `ToolTipIcon` (1), `ToolTipTitle` (4), `UseAnimation` (1), `UseFading` (1)

#### `ToolTipIcon` (9)

mapped: → `ToolTipIcon`

Mapped (4): every member; used: `Error` (1), `Info` (4), `Warning` (1)

#### `TrackBar` (8)

mapped: → `TrackBar`

Rewritten (2):

- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (32): `.ctor()` (3), `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeginInit()`, `Click`, `DoubleClick`, `EndInit()`, `FontChanged`, `ForeColorChanged`, `LargeChange`, `Maximum` (9), `Minimum` (8), `MouseClick`, `MouseDoubleClick`, `OnRightToLeftLayoutChanged(EventArgs)`, `OnScroll(EventArgs)`, `OnValueChanged(EventArgs)`, `Orientation` (3), `Padding`, `PaddingChanged`, `Paint`, `RightToLeftLayout` (1), `RightToLeftLayoutChanged`, `Scroll` (1), `SetRange(int, int)`, `SmallChange`, `TextChanged`, `TickFrequency` (2), `TickStyle` (6), `Value` (13), `ValueChanged` (4)

#### `TrackBarRenderer`

mapped: → `WinForms.Drawing.TrackBarRenderer`

Mapped (15): every member

#### `TreeNode` (204)

mapped: → `TreeNode`

Out of scope (4):

- `Deserialize(SerializationInfo, StreamingContext)`, `Serialize(SerializationInfo, StreamingContext)`: binary serialization, obsolete in .NET (SYSLIB0051)
- `FromHandle(TreeView, nint)`, `Handle`: the Win32 tree item handle (HTREEITEM); a NativeForms tree paints its nodes itself and has none

Mapped (49): `.ctor()`, `.ctor(SerializationInfo, StreamingContext)`, `.ctor(string)` (6), `.ctor(string, TreeNode[])` (8), `.ctor(string, int, int)` (55), `.ctor(string, int, int, TreeNode[])` (7), `BackColor`, `BeginEdit()`, `Bounds`, `Checked` (4), `Clone()`, `Collapse()`, `Collapse(bool)`, `ContextMenuStrip`, `EndEdit(bool)`, `EnsureVisible()`, `Expand()`, `ExpandAll()`, `FirstNode`, `ForeColor` (5), `FullPath`, `GetNodeCount(bool)`, `ImageIndex` (68), `ImageKey`, `Index` (1), `IsEditing`, `IsExpanded`, `IsSelected`, `IsVisible`, `LastNode`, `Level`, `Name` (72), `NextNode`, `NextVisibleNode`, `NodeFont`, `Nodes` (6), `Parent`, `PrevNode`, `PrevVisibleNode`, `Remove()`, `SelectedImageIndex` (68), `SelectedImageKey`, `StateImageIndex`, `StateImageKey`, `Tag` (31), `Text` (72), `Toggle()`, `ToolTipText`, `TreeView`

#### `TreeNodeCollection` (2)

mapped: → `TreeNodeCollection`

Mapped (30): every member; used: `Add(TreeNode)` (4), `Add(string)` (1), `AddRange(params TreeNode[])` (3), `Clear()` (1), `Count` (2), `this[int]` (14)

#### `TreeNodeConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TreeNodeMouseClickEventArgs`

mapped: → `TreeNodeMouseClickEventArgs`

Mapped (2): every member

#### `TreeNodeMouseClickEventHandler`

mapped: → `System.EventHandler<TreeNodeMouseClickEventArgs>`

#### `TreeNodeMouseHoverEventArgs`

mapped: → `TreeNodeMouseHoverEventArgs`

Mapped (2): every member

#### `TreeNodeMouseHoverEventHandler`

mapped: → `System.EventHandler<TreeNodeMouseHoverEventArgs>`

#### `TreeNodeStates`

mapped: → `TreeNodeStates`

Mapped (9): every member

#### `TreeView` (14)

mapped: → `TreeView`

Out of scope (1):

- `GetItemRenderStyles(TreeNode, int)`: the Win32 custom-draw hook (NM_CUSTOMDRAW) for a node's colours and font; set the node's ForeColor, BackColor and NodeFont, or draw it in DrawNode

Mapped (78): `.ctor()` (6), `AfterCheck` (1), `AfterCollapse` (2), `AfterExpand` (2), `AfterLabelEdit`, `AfterSelect` (2), `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `BeginUpdate()` (2), `BorderStyle` (2), `CheckBoxes` (2), `CollapseAll()`, `DrawMode`, `DrawNode`, `EndUpdate()` (2), `ExpandAll()` (1), `FullRowSelect`, `GetNodeAt(Point)`, `GetNodeAt(int, int)`, `GetNodeCount(bool)`, `HideSelection` (3), `HitTest(Point)`, `HitTest(int, int)`, `HotTracking` (2), `ImageIndex` (3), `ImageKey`, `ImageList` (4), `Indent` (3), `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `Nodes` (23), `OnAfterCheck(TreeViewEventArgs)`, `OnAfterCollapse(TreeViewEventArgs)`, `OnAfterExpand(TreeViewEventArgs)`, `OnAfterLabelEdit(NodeLabelEditEventArgs)`, `OnAfterSelect(TreeViewEventArgs)`, `OnBeforeCheck(TreeViewCancelEventArgs)`, `OnBeforeCollapse(TreeViewCancelEventArgs)`, `OnBeforeExpand(TreeViewCancelEventArgs)`, `OnBeforeLabelEdit(NodeLabelEditEventArgs)`, `OnBeforeSelect(TreeViewCancelEventArgs)`, `OnDrawNode(DrawTreeNodeEventArgs)`, `OnItemDrag(ItemDragEventArgs)`, `OnNodeMouseClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseDoubleClick(TreeNodeMouseClickEventArgs)`, `OnNodeMouseHover(TreeNodeMouseHoverEventArgs)`, `OnRightToLeftLayoutChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Paint`, `PathSeparator`, `RightToLeftLayout` (1), `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageIndex` (3), `SelectedImageKey`, `SelectedNode` (18), `ShowLines` (3), `ShowNodeToolTips` (1), `ShowPlusMinus` (1), `ShowRootLines` (1), `Sort()`, `Sorted`, `StateImageList`, `TextChanged`, `TopNode`, `TreeViewNodeSorter`, `VisibleCount`

#### `TreeViewAction` (1)

mapped: → `TreeViewAction`

Mapped (5): every member; used: `Unknown` (1)

#### `TreeViewCancelEventArgs`

mapped: → `TreeViewCancelEventArgs`

Mapped (3): every member

#### `TreeViewCancelEventHandler`

mapped: → `System.EventHandler<TreeViewCancelEventArgs>`

#### `TreeViewDrawMode`

mapped: → `TreeViewDrawMode`

Mapped (3): every member

#### `TreeViewEventArgs` (7)

mapped: → `TreeViewEventArgs`

Mapped (4): every member; used: `Action` (1), `Node` (18)

#### `TreeViewEventHandler` (6)

mapped: → `System.EventHandler<TreeViewEventArgs>`

#### `TreeViewHitTestInfo`

mapped: → `TreeViewHitTestInfo`

Mapped (3): every member

#### `TreeViewHitTestLocations`

mapped: → `TreeViewHitTestLocations`

Mapped (11): every member

#### `TreeViewImageIndexConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TreeViewImageKeyConverter`

out of scope: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and CodeDOM serializer; the NativeForms designer reads and writes columns, items, nodes and image indexes itself, without TypeDescriptor

#### `TypeValidationEventArgs`

mapped: → `TypeValidationEventArgs`

Mapped (6): every member

#### `TypeValidationEventHandler`

mapped: → `System.EventHandler<TypeValidationEventArgs>`

#### `UICues`

mapped: → `UICues`

Mapped (7): every member

#### `UICuesEventArgs`

mapped: → `UICuesEventArgs`

Mapped (6): every member

#### `UICuesEventHandler` (1)

mapped: → `System.EventHandler<UICuesEventArgs>`

#### `UnhandledExceptionMode` (1)

mapped: → `UnhandledExceptionMode`

Mapped (3): every member; used: `ThrowException` (1)

#### `UpDownBase`

mapped: → `UpDownBase`

Rewritten (3):

- `AutoScrollMargin`, `AutoScrollMinSize`: dropped: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.
- `DockPadding`: dropped: WinForms hides DockPadding on an up-down control, which docks no children of its own; set Padding instead.

Mapped (27): `.ctor()`, `AutoSizeChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BorderStyle`, `ChangingText`, `DownButton()`, `InterceptArrowKeys`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `OnChanged(object, EventArgs)`, `OnTextBoxKeyDown(object, KeyEventArgs)`, `OnTextBoxKeyPress(object, KeyPressEventArgs)`, `OnTextBoxLostFocus(object, EventArgs)` (2), `OnTextBoxResize(object, EventArgs)`, `OnTextBoxTextChanged(object, EventArgs)`, `PreferredHeight`, `ReadOnly`, `Select(int, int)`, `TextAlign` (1), `UpButton()`, `UpDownAlign`, `UpdateEditText()`, `UserEdit`, `ValidateEditText()`

#### `UpDownEventArgs`

out of scope: no public WinForms member raises or takes it: the arguments of the up-down's internal button event; a derived spinner overrides UpButton and DownButton

Out of scope (2):

- `.ctor(int)`, `ButtonID`: no public WinForms member raises or takes it: the arguments of the up-down's internal button event; a derived spinner overrides UpButton and DownButton

#### `UpDownEventHandler`

out of scope: no public WinForms member raises or takes it: the arguments of the up-down's internal button event; a derived spinner overrides UpButton and DownButton

#### `UserControl` (165)

mapped: → `UserControl`

Mapped (8): every member; used: `BorderStyle` (18), `Load` (98), `OnLoad(EventArgs)` (2)

#### `VScrollBar` (6)

mapped: → `VScrollBar`

Mapped (2): every member; used: `.ctor()` (3)

#### `VScrollProperties`

mapped: → `VScrollProperties`

Mapped (1): every member

#### `ValidationConstraints`

mapped: → `ValidationConstraints`

Mapped (6): every member

#### `View` (8)

mapped: → `ListViewView`

Mapped (5): every member; used: `Details` (6), `LargeIcon` (1), `Tile` (1)

#### `WebBrowser` (52)

mapped: → `WebView`

Rewritten (4):

- `OnFileDownload(EventArgs)`: an override runs from the `DownloadStarting` event
- `OnEncryptionLevelChanged(EventArgs)`: an override runs from the `Navigated` event
- `ScriptErrorsSuppressed` (3): translated: As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines.
- `Refresh(WebBrowserRefreshOption)`: translated: Reloads the page; the refresh options are not passed.

Mapped (62): `.ctor()` (7), `AllowNavigation`, `AllowWebBrowserDrop` (1), `CanGoBack` (1), `CanGoBackChanged` (1), `CanGoForward` (1), `CanGoForwardChanged` (1), `Document`, `DocumentCompleted` (1), `DocumentStream`, `DocumentText` (2), `DocumentTitle` (4), `DocumentTitleChanged` (1), `DocumentType`, `EncryptionLevel`, `EncryptionLevelChanged`, `FileDownload`, `GoBack()` (1), `GoForward()` (1), `GoHome()` (2), `GoSearch()`, `IsBusy` (1), `IsOffline`, `IsWebBrowserContextMenuEnabled` (1), `Navigate(Uri)`, `Navigate(Uri, bool)`, `Navigate(Uri, string)`, `Navigate(Uri, string, byte[], string)`, `Navigate(string)` (10), `Navigate(string, bool)`, `Navigate(string, string)`, `Navigate(string, string, byte[], string)` (1), `Navigated` (1), `Navigating` (2), `NewWindow` (1), `ObjectForScripting`, `OnCanGoBackChanged(EventArgs)`, `OnCanGoForwardChanged(EventArgs)`, `OnDocumentCompleted(WebBrowserDocumentCompletedEventArgs)`, `OnDocumentTitleChanged(EventArgs)`, `OnNavigated(WebBrowserNavigatedEventArgs)`, `OnNavigating(WebBrowserNavigatingEventArgs)`, `OnNewWindow(CancelEventArgs)`, `OnProgressChanged(WebBrowserProgressChangedEventArgs)`, `OnStatusTextChanged(EventArgs)`, `Padding`, `PaddingChanged`, `Print()` (1), `ProgressChanged` (1), `ReadyState`, `ScrollBarsEnabled` (1), `ShowPageSetupDialog()` (2), `ShowPrintDialog()` (2), `ShowPrintPreviewDialog()` (2), `ShowPropertiesDialog()` (1), `ShowSaveAsDialog()` (1), `StatusText` (3), `StatusTextChanged` (2), `Stop()` (1), `Url` (10), `Version` (1), `WebBrowserShortcutsEnabled` (1)

#### `WebBrowser.WebBrowserSite`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (1):

- `.ctor(WebBrowser)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `WebBrowserBase`

out of scope: the ActiveX hosting base of `WebBrowser`, ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls: `WebBrowser` maps to `WebView`, which has the control members listed here

Out of scope (6):

- `ActiveXInstance`, `AttachInterfaces(object)`, `CreateSink()`, `CreateWebBrowserSiteBase()`, `DetachInterfaces()`, `DetachSink()`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Rewritten (3):

- `StyleChanged`: dropped: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.
- `ImeModeChanged`: dropped: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
- `ImeMode`: dropped: The platform's input method handles text entry; NativeForms has no per-control IME mode.

Mapped (41): `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `ChangeUICues`, `Click`, `CursorChanged`, `DoubleClick`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `DrawToBitmap(Bitmap, Rectangle)`, `Enabled`, `EnabledChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `KeyDown`, `KeyPress`, `KeyUp`, `Layout`, `Leave`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `MouseWheel`, `Paint`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `RightToLeftChanged`, `TextChanged`, `UseWaitCursor`

#### `WebBrowserDocumentCompletedEventArgs`

mapped: → `WebViewNavigatedEventArgs`

Rewritten (1):

- `Url`: a `Uri` of the address `WebView` passes

Mapped (1): `.ctor(Uri)`

#### `WebBrowserDocumentCompletedEventHandler`

mapped: → `System.EventHandler<WebViewNavigatedEventArgs>`

#### `WebBrowserEncryptionLevel`

mapped: → `WinForms.WebBrowserEncryptionLevel`

Mapped (7): every member

#### `WebBrowserNavigatedEventArgs`

mapped: → `WebViewNavigatedEventArgs`

Rewritten (1):

- `Url`: a `Uri` of the address `WebView` passes

Mapped (1): `.ctor(Uri)`

#### `WebBrowserNavigatedEventHandler`

mapped: → `System.EventHandler<WebViewNavigatedEventArgs>`

#### `WebBrowserNavigatingEventArgs` (2)

mapped: → `WebViewNavigatingEventArgs`

Rewritten (1):

- `Url` (5): a `Uri` of the address `WebView` passes

Mapped (2): `.ctor(Uri, string)`, `TargetFrameName`

#### `WebBrowserNavigatingEventHandler`

mapped: → `System.EventHandler<WebViewNavigatingEventArgs>`

#### `WebBrowserProgressChangedEventArgs`

mapped: → `WebViewProgressChangedEventArgs`

Mapped (3): every member

#### `WebBrowserProgressChangedEventHandler`

mapped: → `System.EventHandler<WebViewProgressChangedEventArgs>`

#### `WebBrowserReadyState`

mapped: → `WinForms.WebBrowserReadyState`

Mapped (5): every member

#### `WebBrowserRefreshOption`

mapped: → `WinForms.WebBrowserRefreshOption`

Mapped (4): every member

#### `WebBrowserSiteBase`

out of scope: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

Out of scope (2):

- `Dispose()`, `Dispose(bool)`: ActiveX hosting through COM, Windows only; NativeForms hosts no ActiveX controls

#### `WindowsFormsSection`

out of scope: the `<windows.forms>` section of a .NET Framework app.config, read through System.Configuration; NativeForms reads no configuration file, so set what it held (the JIT debugging switch) in code

Out of scope (2):

- `.ctor()`, `JitDebugging`: the `<windows.forms>` section of a .NET Framework app.config, read through System.Configuration; NativeForms reads no configuration file, so set what it held (the JIT debugging switch) in code

#### `WindowsFormsSynchronizationContext`

mapped: → `NativeFormsSynchronizationContext`

Mapped (4): every member

### System.Windows.Forms.Automation

#### `AutomationLiveSetting`

mapped: → `AutomationLiveSetting`

Mapped (3): every member

#### `AutomationNotificationKind`

mapped: → `AutomationNotificationKind`

Mapped (5): every member

#### `AutomationNotificationProcessing`

mapped: → `AutomationNotificationProcessing`

Mapped (5): every member

#### `IAutomationLiveRegion`

mapped: → `IAutomationLiveRegion`

Mapped (1): every member

### System.Windows.Forms.ComponentModel.Com2Interop

#### `Com2Variant`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ICom2PropertyPageDisplayService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `ShowPropertyPage(string, object, int, Guid, nint)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IComPropertyBrowser`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `ComComponentNameChanged`, `DropDownDone()`, `EnsurePendingChangesCommitted()`, `HandleF4()`, `InPropertySet`, `LoadState(RegistryKey)`, `SaveState(RegistryKey)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.Design

#### `ComponentEditorForm`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `.ctor(object, Type[])`, `AutoSizeChanged`, `OnSelChangeSelector(object, TreeViewEventArgs)`, `ShowForm()`, `ShowForm(IWin32Window)`, `ShowForm(IWin32Window, int)`, `ShowForm(int)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ComponentEditorPage`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (29):

- `.ctor()`, `Activate()`, `ApplyChanges()`, `AutoSizeChanged`, `CommitOnDeactivate`, `Component`, `Deactivate()`, `EnterLoadingMode()`, `ExitLoadingMode()`, `FirstActivate`, `GetControl()`, `GetSelectedComponent()`, `Icon`, `IsFirstActivate()`, `IsLoading()`, `IsPageMessage(ref Message)`, `LoadComponent()`, `LoadRequired`, `Loading`, `OnApplyComplete()`, `PageSite`, `ReloadComponent()`, `SaveComponent()`, `SetComponent(IComponent)`, `SetDirty()`, `SetSite(IComponentEditorPageSite)`, `ShowHelp()`, `SupportsHelp()`, `Title`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `EventsTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor(IServiceProvider)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IUIService`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (13):

- `CanShowComponentEditor(object)`, `GetDialogOwnerWindow()`, `SetUIDirty()`, `ShowComponentEditor(object, IWin32Window)`, `ShowDialog(Form)`, `ShowError(Exception)`, `ShowError(Exception, string)`, `ShowError(string)`, `ShowMessage(string)`, `ShowMessage(string, string)`, `ShowMessage(string, string, MessageBoxButtons)`, `ShowToolWindow(Guid)`, `Styles`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `IWindowsFormsEditorService` (8)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `CloseDropDown()` (1), `DropDownControl(Control)` (2), `ShowDialog(Form)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (12):

- `.ctor()`, `Bitmap`, `CanExtend(object)`, `Components`, `Dispose()`, `Dispose(bool)`, `GetDefaultProperty(object)`, `GetProperties(ITypeDescriptorContext, object, Attribute[])`, `GetProperties(object)`, `GetProperties(object, Attribute[])`, `HelpKeyword`, `TabName`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailability` (1)

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (6):

- `All`, `ContextMenuStrip`, `MenuStrip`, `None`, `StatusStrip`, `ToolStrip` (1): design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `ToolStripItemDesignerAvailabilityAttribute`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (4):

- `.ctor()`, `.ctor(ToolStripItemDesignerAvailability)` (1), `Default`, `ItemAdditionVisibility`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `WindowsFormsComponentEditor`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (5):

- `.ctor()`, `EditComponent(ITypeDescriptorContext, object, IWin32Window)`, `EditComponent(object, IWin32Window)`, `GetComponentEditorPages()`, `GetInitialComponentEditorPageIndex()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.Layout

#### `ArrangedElementCollection`

out of scope: the shared base of `Control.ControlCollection` and `ToolStripItemCollection`, which NativeForms keeps as two separate collections: declare the variable as either, whose members are all mapped

Mapped (4): every member; used: `Count` (16)

#### `LayoutEngine`

mapped: → `LayoutEngine`

Mapped (3): every member

#### `TableLayoutSettingsTypeConverter`

out of scope: a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles

Out of scope (1):

- `.ctor()`: a TypeConverter for the Visual Studio property grid and the localizable designer's resources; the NativeForms designer edits a padding itself, and the import writes a table's serialized settings out as its counts and styles

### System.Windows.Forms.PropertyGridInternal

#### `IRootGridEntry`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (3):

- `BrowsableAttributes`, `ResetBrowsableAttributes()`, `ShowCategories(bool)`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertiesTab`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (1):

- `.ctor()`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

#### `PropertyGridCommands`

out of scope: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

Out of scope (7):

- `.ctor()`, `Commands`, `Description`, `Hide`, `Reset`, `wfcMenuCommand`, `wfcMenuGroup`: design-time support of the Visual Studio designer; the NativeForms designer brings its own (docs/designer.md)

### System.Windows.Forms.VisualStyles

#### `BackgroundType`

mapped: → `WinForms.Drawing.VisualStyles.BackgroundType`

Mapped (3): every member

#### `BooleanProperty`

mapped: → `WinForms.Drawing.VisualStyles.BooleanProperty`

Mapped (13): every member

#### `BorderType`

mapped: → `WinForms.Drawing.VisualStyles.BorderType`

Mapped (3): every member

#### `CheckBoxState`

mapped: → `WinForms.Drawing.VisualStyles.CheckBoxState`

Mapped (12): every member

#### `ColorProperty`

mapped: → `WinForms.Drawing.VisualStyles.ColorProperty`

Mapped (23): every member

#### `ComboBoxState`

mapped: → `WinForms.Drawing.VisualStyles.ComboBoxState`

Mapped (5): every member

#### `ContentAlignment`

mapped: → `WinForms.Drawing.VisualStyles.ContentAlignment`

Mapped (3): every member

#### `EdgeEffects`

mapped: → `WinForms.Drawing.VisualStyles.EdgeEffects`

Mapped (5): every member

#### `EdgeStyle`

mapped: → `WinForms.Drawing.VisualStyles.EdgeStyle`

Mapped (4): every member

#### `Edges`

mapped: → `WinForms.Drawing.VisualStyles.Edges`

Mapped (5): every member

#### `EnumProperty`

mapped: → `WinForms.Drawing.VisualStyles.EnumProperty`

Mapped (15): every member

#### `FilenameProperty`

mapped: → `WinForms.Drawing.VisualStyles.FilenameProperty`

Mapped (8): every member

#### `FillType`

mapped: → `WinForms.Drawing.VisualStyles.FillType`

Mapped (5): every member

#### `FontProperty`

mapped: → `WinForms.Drawing.VisualStyles.FontProperty`

Mapped (2): every member

#### `GlyphFontSizingType`

mapped: → `WinForms.Drawing.VisualStyles.GlyphFontSizingType`

Mapped (3): every member

#### `GlyphType`

mapped: → `WinForms.Drawing.VisualStyles.GlyphType`

Mapped (3): every member

#### `GroupBoxState`

mapped: → `WinForms.Drawing.VisualStyles.GroupBoxState`

Mapped (2): every member

#### `HitTestCode`

mapped: → `WinForms.Drawing.VisualStyles.HitTestCode`

Mapped (10): every member

#### `HitTestOptions`

mapped: → `WinForms.Drawing.VisualStyles.HitTestOptions`

Mapped (10): every member

#### `HorizontalAlign`

mapped: → `WinForms.Drawing.VisualStyles.HorizontalAlign`

Mapped (3): every member

#### `IconEffect`

mapped: → `WinForms.Drawing.VisualStyles.IconEffect`

Mapped (5): every member

#### `ImageOrientation`

mapped: → `WinForms.Drawing.VisualStyles.ImageOrientation`

Mapped (2): every member

#### `ImageSelectType`

mapped: → `WinForms.Drawing.VisualStyles.ImageSelectType`

Mapped (3): every member

#### `IntegerProperty`

mapped: → `WinForms.Drawing.VisualStyles.IntegerProperty`

Mapped (24): every member

#### `MarginProperty`

mapped: → `WinForms.Drawing.VisualStyles.MarginProperty`

Mapped (3): every member

#### `OffsetType`

mapped: → `WinForms.Drawing.VisualStyles.OffsetType`

Mapped (14): every member

#### `PointProperty`

mapped: → `WinForms.Drawing.VisualStyles.PointProperty`

Mapped (8): every member

#### `PushButtonState`

mapped: → `WinForms.Drawing.VisualStyles.PushButtonState`

Mapped (5): every member

#### `RadioButtonState`

mapped: → `WinForms.Drawing.VisualStyles.RadioButtonState`

Mapped (8): every member

#### `ScrollBarArrowButtonState`

mapped: → `WinForms.Drawing.VisualStyles.ScrollBarArrowButtonState`

Mapped (16): every member

#### `ScrollBarSizeBoxState`

mapped: → `WinForms.Drawing.VisualStyles.ScrollBarSizeBoxState`

Mapped (2): every member

#### `ScrollBarState`

mapped: → `WinForms.Drawing.VisualStyles.ScrollBarState`

Mapped (4): every member

#### `SizingType`

mapped: → `WinForms.Drawing.VisualStyles.SizingType`

Mapped (3): every member

#### `StringProperty`

mapped: → `WinForms.Drawing.VisualStyles.StringProperty`

Mapped (1): every member

#### `TabItemState`

mapped: → `WinForms.Drawing.VisualStyles.TabItemState`

Mapped (4): every member

#### `TextBoxState`

mapped: → `WinForms.Drawing.VisualStyles.TextBoxState`

Mapped (6): every member

#### `TextMetrics`

mapped: → `WinForms.Drawing.VisualStyles.TextMetrics`

Mapped (20): every member

#### `TextMetricsCharacterSet`

mapped: → `WinForms.Drawing.VisualStyles.TextMetricsCharacterSet`

Mapped (19): every member

#### `TextMetricsPitchAndFamilyValues`

mapped: → `WinForms.Drawing.VisualStyles.TextMetricsPitchAndFamilyValues`

Mapped (4): every member

#### `TextShadowType`

mapped: → `WinForms.Drawing.VisualStyles.TextShadowType`

Mapped (3): every member

#### `ThemeSizeType`

mapped: → `WinForms.Drawing.VisualStyles.ThemeSizeType`

Mapped (3): every member

#### `ToolBarState`

mapped: → `WinForms.Drawing.VisualStyles.ToolBarState`

Mapped (6): every member

#### `TrackBarThumbState`

mapped: → `WinForms.Drawing.VisualStyles.TrackBarThumbState`

Mapped (4): every member

#### `TrueSizeScalingType`

mapped: → `WinForms.Drawing.VisualStyles.TrueSizeScalingType`

Mapped (3): every member

#### `VerticalAlignment`

mapped: → `WinForms.Drawing.VisualStyles.VerticalAlignment`

Mapped (3): every member

#### `VisualStyleElement` (16)

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement`

Mapped (4): every member; used: `CreateElement(string, int, int)` (4)

#### `VisualStyleElement.Button`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button`

#### `VisualStyleElement.Button.CheckBox`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button.CheckBox`

Mapped (12): every member

#### `VisualStyleElement.Button.GroupBox`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button.GroupBox`

Mapped (2): every member

#### `VisualStyleElement.Button.PushButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button.PushButton`

Mapped (5): every member

#### `VisualStyleElement.Button.RadioButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button.RadioButton`

Mapped (8): every member

#### `VisualStyleElement.Button.UserButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Button.UserButton`

Mapped (1): every member

#### `VisualStyleElement.ComboBox`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ComboBox`

#### `VisualStyleElement.ComboBox.DropDownButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ComboBox.DropDownButton`

Mapped (4): every member

#### `VisualStyleElement.ExplorerBar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar`

#### `VisualStyleElement.ExplorerBar.HeaderBackground`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.HeaderBackground`

Mapped (1): every member

#### `VisualStyleElement.ExplorerBar.HeaderClose`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.HeaderClose`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.HeaderPin`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.HeaderPin`

Mapped (6): every member

#### `VisualStyleElement.ExplorerBar.IEBarMenu`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.IEBarMenu`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupBackground`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.NormalGroupBackground`

Mapped (1): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupCollapse`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.NormalGroupCollapse`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupExpand`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.NormalGroupExpand`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.NormalGroupHead`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.NormalGroupHead`

Mapped (1): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupBackground`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.SpecialGroupBackground`

Mapped (1): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupCollapse`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.SpecialGroupCollapse`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupExpand`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.SpecialGroupExpand`

Mapped (3): every member

#### `VisualStyleElement.ExplorerBar.SpecialGroupHead`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ExplorerBar.SpecialGroupHead`

Mapped (1): every member

#### `VisualStyleElement.Header`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Header`

#### `VisualStyleElement.Header.Item`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Header.Item`

Mapped (3): every member

#### `VisualStyleElement.Header.ItemLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Header.ItemLeft`

Mapped (3): every member

#### `VisualStyleElement.Header.ItemRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Header.ItemRight`

Mapped (3): every member

#### `VisualStyleElement.Header.SortArrow`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Header.SortArrow`

Mapped (2): every member

#### `VisualStyleElement.ListView`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView`

#### `VisualStyleElement.ListView.Detail`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView.Detail`

Mapped (1): every member

#### `VisualStyleElement.ListView.EmptyText`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView.EmptyText`

Mapped (1): every member

#### `VisualStyleElement.ListView.Group`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView.Group`

Mapped (1): every member

#### `VisualStyleElement.ListView.Item`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView.Item`

Mapped (5): every member

#### `VisualStyleElement.ListView.SortedDetail`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ListView.SortedDetail`

Mapped (1): every member

#### `VisualStyleElement.Menu`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu`

#### `VisualStyleElement.Menu.BarDropDown`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.BarDropDown`

Mapped (1): every member

#### `VisualStyleElement.Menu.BarItem`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.BarItem`

Mapped (1): every member

#### `VisualStyleElement.Menu.Chevron`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.Chevron`

Mapped (1): every member

#### `VisualStyleElement.Menu.DropDown`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.DropDown`

Mapped (1): every member

#### `VisualStyleElement.Menu.Item`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.Item`

Mapped (3): every member

#### `VisualStyleElement.Menu.Separator`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Menu.Separator`

Mapped (1): every member

#### `VisualStyleElement.MenuBand`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.MenuBand`

#### `VisualStyleElement.MenuBand.NewApplicationButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.MenuBand.NewApplicationButton`

Mapped (6): every member

#### `VisualStyleElement.MenuBand.Separator`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.MenuBand.Separator`

Mapped (1): every member

#### `VisualStyleElement.Page`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Page`

#### `VisualStyleElement.Page.Down`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Page.Down`

Mapped (4): every member

#### `VisualStyleElement.Page.DownHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Page.DownHorizontal`

Mapped (4): every member

#### `VisualStyleElement.Page.Up`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Page.Up`

Mapped (4): every member

#### `VisualStyleElement.Page.UpHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Page.UpHorizontal`

Mapped (4): every member

#### `VisualStyleElement.ProgressBar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ProgressBar`

#### `VisualStyleElement.ProgressBar.Bar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ProgressBar.Bar`

Mapped (1): every member

#### `VisualStyleElement.ProgressBar.BarVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ProgressBar.BarVertical`

Mapped (1): every member

#### `VisualStyleElement.ProgressBar.Chunk`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ProgressBar.Chunk`

Mapped (1): every member

#### `VisualStyleElement.ProgressBar.ChunkVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ProgressBar.ChunkVertical`

Mapped (1): every member

#### `VisualStyleElement.Rebar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar`

#### `VisualStyleElement.Rebar.Band`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar.Band`

Mapped (1): every member

#### `VisualStyleElement.Rebar.Chevron`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar.Chevron`

Mapped (3): every member

#### `VisualStyleElement.Rebar.ChevronVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar.ChevronVertical`

Mapped (3): every member

#### `VisualStyleElement.Rebar.Gripper`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar.Gripper`

Mapped (1): every member

#### `VisualStyleElement.Rebar.GripperVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Rebar.GripperVertical`

Mapped (1): every member

#### `VisualStyleElement.ScrollBar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar`

#### `VisualStyleElement.ScrollBar.ArrowButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.ArrowButton`

Mapped (16): every member

#### `VisualStyleElement.ScrollBar.GripperHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.GripperHorizontal`

Mapped (1): every member

#### `VisualStyleElement.ScrollBar.GripperVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.GripperVertical`

Mapped (1): every member

#### `VisualStyleElement.ScrollBar.LeftTrackHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.LeftTrackHorizontal`

Mapped (4): every member

#### `VisualStyleElement.ScrollBar.LowerTrackVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.LowerTrackVertical`

Mapped (4): every member

#### `VisualStyleElement.ScrollBar.RightTrackHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.RightTrackHorizontal`

Mapped (4): every member

#### `VisualStyleElement.ScrollBar.SizeBox`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.SizeBox`

Mapped (2): every member

#### `VisualStyleElement.ScrollBar.ThumbButtonHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.ThumbButtonHorizontal`

Mapped (4): every member

#### `VisualStyleElement.ScrollBar.ThumbButtonVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.ThumbButtonVertical`

Mapped (4): every member

#### `VisualStyleElement.ScrollBar.UpperTrackVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ScrollBar.UpperTrackVertical`

Mapped (4): every member

#### `VisualStyleElement.Spin`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Spin`

#### `VisualStyleElement.Spin.Down`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Spin.Down`

Mapped (4): every member

#### `VisualStyleElement.Spin.DownHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Spin.DownHorizontal`

Mapped (4): every member

#### `VisualStyleElement.Spin.Up`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Spin.Up`

Mapped (4): every member

#### `VisualStyleElement.Spin.UpHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Spin.UpHorizontal`

Mapped (4): every member

#### `VisualStyleElement.StartPanel`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel`

#### `VisualStyleElement.StartPanel.LogOff`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.LogOff`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.LogOffButtons`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.LogOffButtons`

Mapped (3): every member

#### `VisualStyleElement.StartPanel.MorePrograms`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.MorePrograms`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.MoreProgramsArrow`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.MoreProgramsArrow`

Mapped (3): every member

#### `VisualStyleElement.StartPanel.PlaceList`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.PlaceList`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.PlaceListSeparator`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.PlaceListSeparator`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.Preview`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.Preview`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.ProgList`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.ProgList`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.ProgListSeparator`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.ProgListSeparator`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.UserPane`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.UserPane`

Mapped (1): every member

#### `VisualStyleElement.StartPanel.UserPicture`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.StartPanel.UserPicture`

Mapped (1): every member

#### `VisualStyleElement.Status`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Status`

#### `VisualStyleElement.Status.Bar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Status.Bar`

Mapped (1): every member

#### `VisualStyleElement.Status.Gripper`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Status.Gripper`

Mapped (1): every member

#### `VisualStyleElement.Status.GripperPane`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Status.GripperPane`

Mapped (1): every member

#### `VisualStyleElement.Status.Pane`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Status.Pane`

Mapped (1): every member

#### `VisualStyleElement.Tab`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab`

#### `VisualStyleElement.Tab.Body`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.Body`

Mapped (1): every member

#### `VisualStyleElement.Tab.Pane`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.Pane`

Mapped (1): every member

#### `VisualStyleElement.Tab.TabItem`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TabItem`

Mapped (4): every member

#### `VisualStyleElement.Tab.TabItemBothEdges`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TabItemBothEdges`

Mapped (1): every member

#### `VisualStyleElement.Tab.TabItemLeftEdge`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TabItemLeftEdge`

Mapped (4): every member

#### `VisualStyleElement.Tab.TabItemRightEdge`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TabItemRightEdge`

Mapped (4): every member

#### `VisualStyleElement.Tab.TopTabItem`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TopTabItem`

Mapped (4): every member

#### `VisualStyleElement.Tab.TopTabItemBothEdges`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TopTabItemBothEdges`

Mapped (1): every member

#### `VisualStyleElement.Tab.TopTabItemLeftEdge`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TopTabItemLeftEdge`

Mapped (4): every member

#### `VisualStyleElement.Tab.TopTabItemRightEdge`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Tab.TopTabItemRightEdge`

Mapped (4): every member

#### `VisualStyleElement.TaskBand`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskBand`

#### `VisualStyleElement.TaskBand.FlashButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskBand.FlashButton`

Mapped (1): every member

#### `VisualStyleElement.TaskBand.FlashButtonGroupMenu`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskBand.FlashButtonGroupMenu`

Mapped (1): every member

#### `VisualStyleElement.TaskBand.GroupCount`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskBand.GroupCount`

Mapped (1): every member

#### `VisualStyleElement.Taskbar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar`

#### `VisualStyleElement.Taskbar.BackgroundBottom`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.BackgroundBottom`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.BackgroundLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.BackgroundLeft`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.BackgroundRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.BackgroundRight`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.BackgroundTop`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.BackgroundTop`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.SizingBarBottom`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.SizingBarBottom`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.SizingBarLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.SizingBarLeft`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.SizingBarRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.SizingBarRight`

Mapped (1): every member

#### `VisualStyleElement.Taskbar.SizingBarTop`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Taskbar.SizingBarTop`

Mapped (1): every member

#### `VisualStyleElement.TaskbarClock`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskbarClock`

#### `VisualStyleElement.TaskbarClock.Time`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TaskbarClock.Time`

Mapped (1): every member

#### `VisualStyleElement.TextBox`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TextBox`

#### `VisualStyleElement.TextBox.Caret`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TextBox.Caret`

Mapped (1): every member

#### `VisualStyleElement.TextBox.TextEdit`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TextBox.TextEdit`

Mapped (7): every member

#### `VisualStyleElement.ToolBar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar`

#### `VisualStyleElement.ToolBar.Button`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.Button`

Mapped (6): every member

#### `VisualStyleElement.ToolBar.DropDownButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.DropDownButton`

Mapped (6): every member

#### `VisualStyleElement.ToolBar.SeparatorHorizontal`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.SeparatorHorizontal`

Mapped (1): every member

#### `VisualStyleElement.ToolBar.SeparatorVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.SeparatorVertical`

Mapped (1): every member

#### `VisualStyleElement.ToolBar.SplitButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.SplitButton`

Mapped (6): every member

#### `VisualStyleElement.ToolBar.SplitButtonDropDown`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolBar.SplitButtonDropDown`

Mapped (6): every member

#### `VisualStyleElement.ToolTip`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip`

#### `VisualStyleElement.ToolTip.Balloon`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip.Balloon`

Mapped (2): every member

#### `VisualStyleElement.ToolTip.BalloonTitle`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip.BalloonTitle`

Mapped (1): every member

#### `VisualStyleElement.ToolTip.Close`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip.Close`

Mapped (3): every member

#### `VisualStyleElement.ToolTip.Standard`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip.Standard`

Mapped (2): every member

#### `VisualStyleElement.ToolTip.StandardTitle`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.ToolTip.StandardTitle`

Mapped (1): every member

#### `VisualStyleElement.TrackBar`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar`

#### `VisualStyleElement.TrackBar.Thumb`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.Thumb`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.ThumbBottom`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.ThumbBottom`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.ThumbLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.ThumbLeft`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.ThumbRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.ThumbRight`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.ThumbTop`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.ThumbTop`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.ThumbVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.ThumbVertical`

Mapped (5): every member

#### `VisualStyleElement.TrackBar.Ticks`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.Ticks`

Mapped (1): every member

#### `VisualStyleElement.TrackBar.TicksVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.TicksVertical`

Mapped (1): every member

#### `VisualStyleElement.TrackBar.Track`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.Track`

Mapped (1): every member

#### `VisualStyleElement.TrackBar.TrackVertical`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrackBar.TrackVertical`

Mapped (1): every member

#### `VisualStyleElement.TrayNotify`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrayNotify`

#### `VisualStyleElement.TrayNotify.AnimateBackground`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrayNotify.AnimateBackground`

Mapped (1): every member

#### `VisualStyleElement.TrayNotify.Background`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TrayNotify.Background`

Mapped (1): every member

#### `VisualStyleElement.TreeView`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TreeView`

#### `VisualStyleElement.TreeView.Branch`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TreeView.Branch`

Mapped (1): every member

#### `VisualStyleElement.TreeView.Glyph`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TreeView.Glyph`

Mapped (2): every member

#### `VisualStyleElement.TreeView.Item`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.TreeView.Item`

Mapped (5): every member

#### `VisualStyleElement.Window` (2)

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window`

#### `VisualStyleElement.Window.Caption` (2)

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.Caption`

Mapped (3): every member; used: `Active` (2)

#### `VisualStyleElement.Window.CaptionSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.CaptionSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.CloseButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.CloseButton`

Mapped (4): every member

#### `VisualStyleElement.Window.Dialog`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.Dialog`

Mapped (1): every member

#### `VisualStyleElement.Window.FrameBottom`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameBottom`

Mapped (2): every member

#### `VisualStyleElement.Window.FrameBottomSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameBottomSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.FrameLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameLeft`

Mapped (2): every member

#### `VisualStyleElement.Window.FrameLeftSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameLeftSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.FrameRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameRight`

Mapped (2): every member

#### `VisualStyleElement.Window.FrameRightSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.FrameRightSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.HelpButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.HelpButton`

Mapped (4): every member

#### `VisualStyleElement.Window.HorizontalScroll`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.HorizontalScroll`

Mapped (4): every member

#### `VisualStyleElement.Window.HorizontalThumb`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.HorizontalThumb`

Mapped (4): every member

#### `VisualStyleElement.Window.MaxButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MaxButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MaxCaption`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MaxCaption`

Mapped (3): every member

#### `VisualStyleElement.Window.MdiCloseButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MdiCloseButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MdiHelpButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MdiHelpButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MdiMinButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MdiMinButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MdiRestoreButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MdiRestoreButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MdiSysButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MdiSysButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MinButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MinButton`

Mapped (4): every member

#### `VisualStyleElement.Window.MinCaption`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.MinCaption`

Mapped (3): every member

#### `VisualStyleElement.Window.RestoreButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.RestoreButton`

Mapped (4): every member

#### `VisualStyleElement.Window.SmallCaption`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallCaption`

Mapped (3): every member

#### `VisualStyleElement.Window.SmallCaptionSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallCaptionSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.SmallCloseButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallCloseButton`

Mapped (4): every member

#### `VisualStyleElement.Window.SmallFrameBottom`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameBottom`

Mapped (2): every member

#### `VisualStyleElement.Window.SmallFrameBottomSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameBottomSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.SmallFrameLeft`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameLeft`

Mapped (2): every member

#### `VisualStyleElement.Window.SmallFrameLeftSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameLeftSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.SmallFrameRight`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameRight`

Mapped (2): every member

#### `VisualStyleElement.Window.SmallFrameRightSizingTemplate`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallFrameRightSizingTemplate`

Mapped (1): every member

#### `VisualStyleElement.Window.SmallMaxCaption`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallMaxCaption`

Mapped (3): every member

#### `VisualStyleElement.Window.SmallMinCaption`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SmallMinCaption`

Mapped (3): every member

#### `VisualStyleElement.Window.SysButton`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.SysButton`

Mapped (4): every member

#### `VisualStyleElement.Window.VerticalScroll`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.VerticalScroll`

Mapped (4): every member

#### `VisualStyleElement.Window.VerticalThumb`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleElement.Window.VerticalThumb`

Mapped (4): every member

#### `VisualStyleInformation`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleInformation`

Mapped (15): every member

#### `VisualStyleRenderer` (9)

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleRenderer`

Out of scope (1):

- `Handle` (2): Win32 GDI handles (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH); each backend owns its native objects

Mapped (40): `.ctor(VisualStyleElement)` (4), `.ctor(string, int, int)`, `Class`, `DrawBackground(IDeviceContext, Rectangle)`, `DrawBackground(IDeviceContext, Rectangle, Rectangle)` (1), `DrawEdge(IDeviceContext, Rectangle, Edges, EdgeStyle, EdgeEffects)`, `DrawImage(Graphics, Rectangle, Image)`, `DrawImage(Graphics, Rectangle, ImageList, int)`, `DrawParentBackground(IDeviceContext, Rectangle, Control)`, `DrawText(IDeviceContext, Rectangle, string)`, `DrawText(IDeviceContext, Rectangle, string, bool)`, `DrawText(IDeviceContext, Rectangle, string, bool, TextFormatFlags)` (1), `GetBackgroundContentRectangle(IDeviceContext, Rectangle)`, `GetBackgroundExtent(IDeviceContext, Rectangle)`, `GetBackgroundRegion(IDeviceContext, Rectangle)`, `GetBoolean(BooleanProperty)`, `GetColor(ColorProperty)`, `GetEnumValue(EnumProperty)`, `GetFilename(FilenameProperty)`, `GetFont(IDeviceContext, FontProperty)`, `GetInteger(IntegerProperty)`, `GetMargins(IDeviceContext, MarginProperty)`, `GetPartSize(IDeviceContext, Rectangle, ThemeSizeType)`, `GetPartSize(IDeviceContext, ThemeSizeType)`, `GetPoint(PointProperty)`, `GetString(StringProperty)`, `GetTextExtent(IDeviceContext, Rectangle, string, TextFormatFlags)` (1), `GetTextExtent(IDeviceContext, string, TextFormatFlags)`, `GetTextMetrics(IDeviceContext)`, `HitTestBackground(Graphics, Rectangle, Region, Point, HitTestOptions)`, `HitTestBackground(IDeviceContext, Rectangle, Point, HitTestOptions)`, `HitTestBackground(IDeviceContext, Rectangle, nint, Point, HitTestOptions)`, `IsBackgroundPartiallyTransparent()`, `IsElementDefined(VisualStyleElement)`, `IsSupported` (1), `LastHResult`, `Part`, `SetParameters(VisualStyleElement)`, `SetParameters(string, int, int)`, `State`

#### `VisualStyleState`

mapped: → `WinForms.Drawing.VisualStyles.VisualStyleState`

Mapped (4): every member
