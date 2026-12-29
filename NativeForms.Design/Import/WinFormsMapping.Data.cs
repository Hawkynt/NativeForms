namespace Hawkynt.NativeForms.Design;

// The table itself. Names without a namespace are System.Windows.Forms types; members a type does not list
// fall through to its base type's entry. WinFormsMappingTests checks every name on both sides, and
// docs/winforms-import.md is generated from it (NATIVEFORMS_REGENERATE_DOCS=1 rewrites it).
public sealed partial class WinFormsMapping {
  /// <summary>The version of <see cref="Default"/>; raise it whenever a mapping changes meaning.</summary>
  public const int CurrentVersion = 1;

  private const string Forms = "System.Windows.Forms.";
  private const string Component = "System.ComponentModel.Component";
  private const string NoIsupportInitialize = "NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.";
  private const string VisualStyles = "NativeForms has no such switch: a button without a BackColor of its own has the theme's face, and one with it shows that colour.";
  private const string AutoScaleOnForms = "NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.";
  private const string TextRendering = "NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.";
  private const string Toolkit = "global::Hawkynt.NativeForms.";
  private const string Caption = "The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.";
  private const string ParentRows = "Parent rows only show after navigating to related rows, which DataGridView does not do; a grid whose code navigates stays a DataGrid and has it.";
  private const string Navigates = "Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.";
  private const string GridColours = "Grid colours and fonts follow the theme (DataGridView cell styles, #448).";
  private const string NoLinks = "DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.";
  private const string ColumnEvent = "The grid's ColumnWidthChanged, ColumnStateChanged, ColumnAlignmentChanged or ColumnHeaderTextChanged for this column, with the column as sender; the column is in its grid by then.";
  private const string RowArgs = "e.RowIndex and e.Item stand for e.Row.";
  private const string OwnerDrawGraphics = "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; the DrawBackground, DrawText and DrawDefault members carry over.";
  private const string DataBindingsNote = "Binding objects as in Windows Forms. Where Roslyn knows the data source's item type the importer gives each binding its compiled members (MemberPath), so nothing is looked up at run time; otherwise the names resolve through the items' [Bindable] lookup, and the importer marks the project's classes it binds [Bindable] (and partial).";
  private const string ChoiceMemberByName = "Where the importer knows the choices' item type it writes the column's compiled ItemDisplaySelector and ItemValueSelector instead, either member standing in for the other as in WinForms; otherwise the name resolves through the choices' [Bindable] lookup.";
  private const string MemberByName = "Where the importer knows the item type it writes the typed SetDisplayMember/SetValueMember instead; otherwise the name resolves through the item's [Bindable] lookup, and an item without one is its own text or value.";
  private const string BindingListChange = "{e}.ChangeType switch { global::Hawkynt.NativeForms.ComponentModel.ListChangeType.Added => global::System.ComponentModel.ListChangedType.ItemAdded, global::Hawkynt.NativeForms.ComponentModel.ListChangeType.Removed => global::System.ComponentModel.ListChangedType.ItemDeleted, global::Hawkynt.NativeForms.ComponentModel.ListChangeType.Replaced => global::System.ComponentModel.ListChangedType.ItemChanged, global::Hawkynt.NativeForms.ComponentModel.ListChangeType.Moved => global::System.ComponentModel.ListChangedType.ItemMoved, _ => global::System.ComponentModel.ListChangedType.Reset }";
  private const string AntiAliasedPreview = "The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.";
  private const string Charting = "System.Windows.Forms.DataVisualization.Charting.";
  private const string ChartTarget = "Hawkynt.NativeForms.Charting.";

  /// <summary>The mapping NativeForms ships.</summary>
  public static WinFormsMapping Default { get; } = new(CurrentVersion, CreateTypes(), CreateEnums());

  private const string HtmlDom = "Reading and changing it runs a script in the page and waits for the answer; its events arrive after the page's own handlers ran, and an object of an earlier document is detached.";

  private static IEnumerable<WinFormsTypeMap> CreateTypes() => [
    // Bases.
    Base("System.Object", null, null),
    Base("System.EventArgs", "System.Object", null),
    Base(Component, null, null),
    Base("BindableComponent", Component, null),
    Map("Control", Component, "Control") with {
      IsBase = true,
      Properties = [
        ..Same("AccessibleDescription", "AccessibleName", "AllowDrop", "BackColor", "CausesValidation", "ContextMenuStrip", "Enabled", "ForeColor", "Location", "Margin", "MaximumSize", "MinimumSize", "Name", "Padding", "Size", "TabIndex", "TabStop", "Tag", "Text", "Visible"),
        Enum("AccessibleRole"),
        Enum("Anchor"),
        Convert("BackgroundImage", WinFormsConversion.Image),
        Enum("BackgroundImageLayout"),
        Convert("Cursor", WinFormsConversion.Cursor),
        Enum("Dock"),
        Convert("Font", WinFormsConversion.Font),
        Enum("RightToLeft"),
        Drop("ImeMode", "The platform's input method handles text entry; NativeForms has no per-control IME mode.", Toolkit + "ImeMode.NoControl"),
        Compat("UseWaitCursor"),
        Compat("Region", "Kept on the control; no backend applies it as a shape yet, so the control stays rectangular."),
        Rename("ContextMenu", "ContextMenuStrip", "The .NET Framework ContextMenu becomes a ContextMenuStrip (#468)."),
        Drop("CheckForIllegalCrossThreadCalls", "NativeForms does not check the calling thread of a control call; marshal to the UI thread with Invoke or BeginInvoke, as WinForms requires anyway.", "false"),
      ],
      Events = [
        ..Same("Click", "DoubleClick", "DragDrop", "DragEnter", "DragLeave", "DragOver", "Enter", "HelpRequested", "KeyDown", "KeyPress", "KeyUp", "Leave", "LocationChanged", "MouseDoubleClick", "MouseDown", "MouseEnter", "MouseLeave", "MouseMove", "MouseUp", "Move", "PreviewKeyDown", "Resize", "SizeChanged", "TextChanged"),
        ..Same("BackColorChanged", "CausesValidationChanged", "ClientSizeChanged", "ContextMenuStripChanged", "ControlAdded", "ControlRemoved", "CursorChanged", "DataContextChanged", "DockChanged", "DpiChangedAfterParent", "DpiChangedBeforeParent", "EnabledChanged", "FontChanged", "ForeColorChanged", "Layout", "MarginChanged", "MouseClick", "MouseHover", "PaddingChanged", "Paint", "ParentChanged", "RightToLeftChanged", "SystemColorsChanged", "TabIndexChanged", "TabStopChanged", "VisibleChanged"),
        ..Same("Validated", "Validating"),
        ..Same("BindingContextChanged"),
        ..Same("BackgroundImageChanged", "BackgroundImageLayoutChanged", "ChangeUICues", "GiveFeedback", "MouseCaptureChanged", "QueryAccessibilityHelp", "QueryContinueDrag"),
        Drop("RegionChanged", "The compatibility package's Region raises no change event, so a handler never runs."),
        Drop("StyleChanged", "NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event."),
        Drop("ImeModeChanged", "NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event."),
        Rename("ContextMenuChanged", "ContextMenuStripChanged", "The .NET Framework ContextMenu becomes a ContextMenuStrip (#468)."),
      ],
      Methods = [
        ..Same("SuspendLayout", "ResumeLayout", "PerformLayout", "Controls.Add", "Controls.AddRange"),
        Compat("LogicalToDeviceUnits", "Control.LogicalToDevice, under the WinForms name."),
        Compat("DrawToBitmap", "Paints the owner-drawn controls of the tree into an off-screen bitmap; a native widget has no off-screen rendering and is left out."),
        SameWith("DataBindings.Add", DataBindingsNote),
        ..Same("DataBindings.Clear", "DataBindings.Remove"),
        Drop("ResetImeMode", "The platform's input method handles text entry; NativeForms has no per-control IME mode to reset."),
      ],
    },
    Map("ScrollableControl", "Control", null) with {
      IsBase = true,
      Note = "Scrolling belongs to Panel (and every panel-based container) and Form in NativeForms; controls that do not scroll drop these members.",
      Properties = [
        ..Same("AutoScroll", "AutoScrollMargin", "AutoScrollMinSize", "AutoScrollPosition", "DockPadding", "HorizontalScroll", "VerticalScroll"),
      ],
      Events = [
        ..Same("Scroll"),
      ],
      Methods = [
        ..Same("ScrollControlIntoView", "SetAutoScrollMargin"),
      ],
    },
    Map("ContainerControl", "ScrollableControl", null) with {
      IsBase = true,
      Note = "Form, UserControl and SplitContainer keep an active control and validate their controls, as a ContainerControl does; a project's class deriving from ContainerControl derives from UserControl.",
      Properties = [
        Drop("AutoScaleDimensions", AutoScaleOnForms),
        Drop("AutoScaleMode", AutoScaleOnForms),
        ..Same("ActiveControl", "CurrentAutoScaleDimensions"),
        Enum("AutoValidate"),
      ],
      Events = [
        ..Same("AutoValidateChanged"),
      ],
      Methods = [
        ..Same("Validate", "ValidateChildren"),
        Drop("PerformAutoScale", "NativeForms scales a whole form at once, so the controls in a user control or split container scale with its form; only Form.PerformAutoScale scales."),
      ],
    },
    Map("ButtonBase", "Control", "ButtonBase") with {
      IsBase = true,
      Properties = [
        ..Same("AutoEllipsis", "AutoSize", "Command", "CommandParameter", "ImageIndex", "ImageKey", "ImageList", "UseMnemonic"),
        Enum("FlatStyle"),
        Convert("Image", WinFormsConversion.Image),
        Enum("ImageAlign"),
        Enum("TextAlign"),
        Enum("TextImageRelation").DefaultDiffers(Forms + "TextImageRelation.Overlay", "Image", "ImageIndex", "ImageKey"),
        Compat("FlatAppearance", "The toolkit keeps the colours as FlatBorderColor, FlatBorderSize, FlatMouseDownBackColor, FlatMouseOverBackColor and FlatCheckedBackColor; the package's FlatAppearance writes through to them."),
        Drop("UseVisualStyleBackColor", VisualStyles, "true"),
        Drop("UseCompatibleTextRendering", TextRendering, "false"),
      ],
      Events = [
        ..Same("AutoSizeChanged", "CommandCanExecuteChanged", "CommandChanged", "CommandParameterChanged"),
      ],
    },
    // The object ButtonBase.FlatAppearance hands out: the compatibility package's view onto the button's Flat… properties.
    Map("FlatButtonAppearance", "System.Object", CompatNamespace + ".FlatButtonAppearance") with {
      Properties = [
        Compat("BorderColor", "Reads and writes the button's FlatBorderColor."),
        Compat("BorderSize", "Reads and writes the button's FlatBorderSize."),
        Compat("CheckedBackColor", "Reads and writes the button's FlatCheckedBackColor."),
        Compat("MouseDownBackColor", "Reads and writes the button's FlatMouseDownBackColor."),
        Compat("MouseOverBackColor", "Reads and writes the button's FlatMouseOverBackColor."),
      ],
    },
    Map("TextBoxBase", "Control", "TextBox") with {
      IsBase = true,
      Properties = [
        ..Same("AcceptsTab", "HideSelection", "Lines", "MaxLength", "Multiline", "ReadOnly", "ShortcutsEnabled", "WordWrap"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("AcceptsTabChanged", "BorderStyleChanged", "HideSelectionChanged", "ModifiedChanged", "MultilineChanged", "ReadOnlyChanged"),
      ],
    },
    Map("ListControl", "Control", "ListControl") with {
      IsBase = true,
      Properties = [
        ..Same("DataSource", "FormatInfo", "FormatString", "FormattingEnabled", "SelectedIndex", "SelectedValue"),
        SameWith("DisplayMember", MemberByName),
        SameWith("ValueMember", MemberByName),
      ],
      Events = [
        ..Same("DataSourceChanged", "DisplayMemberChanged", "Format", "FormatInfoChanged", "FormatStringChanged", "FormattingEnabledChanged", "SelectedValueChanged", "ValueMemberChanged"),
      ],
    },
    Map("UpDownBase", "ContainerControl", "UpDownBase") with {
      IsBase = true,
      Properties = [
        ..NoScrolling("an up-down control").Where(static m => m.Source != "Scroll"),
        ..NoContainer("an up-down control"),
        ..Same("InterceptArrowKeys", "ReadOnly"),
        Enum("BorderStyle"),
        Enum("TextAlign"),
        Enum("UpDownAlign"),
        ..Same("AutoSize"),
      ],
      Events = [
        ..NoScrolling("an up-down control").Where(static m => m.Source == "Scroll"),
        ..Same("AutoSizeChanged"),
        ..NoContainer("an up-down control", events: true),
      ],
      Methods = [
        ..NoContainer("an up-down control", methods: true),
        ..NoScrollingMethods("an up-down control"),
      ],
    },
    Map("ScrollBar", "Control", "ScrollBar") with {
      IsBase = true,
      Properties = [
        ..Same("LargeChange", "Maximum", "Minimum", "SmallChange", "Value"),
        Drop("ScaleScrollBarForDpiChange", "A NativeForms scroll bar always takes the platform's thickness for the display scale.", "true"),
      ],
      Events = [
        ..Same("Scroll", "ValueChanged"),
      ],
    },
    Map("WebBrowserBase", "Control", null) with { IsBase = true },
    Map("CommonDialog", Component, "CommonDialog") with {
      IsBase = true,
      Properties = [
        ..Same("Tag"),
      ],
      Events = [
        ..Same("HelpRequest"),
      ],
      Methods = [
        ..Same("ShowDialog"),
      ],
    },
    Map("FileDialog", "CommonDialog", "FileDialog") with {
      IsBase = true,
      Properties = [
        ..Same("AddExtension", "AddToRecent", "AutoUpgradeEnabled", "CheckFileExists", "CheckPathExists", "DefaultExt", "DereferenceLinks", "FileName", "Filter", "FilterIndex", "InitialDirectory", "OkRequiresInteraction", "RestoreDirectory", "ShowHelp", "ShowHiddenFiles", "ShowPinnedPlaces", "SupportMultiDottedExtensions", "Title", "ValidateNames"),
      ],
      Events = [
        ..Same("FileOk"),
      ],
    },
    Map("ToolStripItem", "BindableComponent", "ToolStripItem") with {
      IsBase = true,
      Properties = [
        ..Same("AccessibleDescription", "AccessibleName", "AutoSize", "AutoToolTip", "BackColor", "Command", "CommandParameter", "DoubleClickEnabled", "Enabled", "ForeColor", "ImageTransparentColor", "Margin", "MergeIndex", "Name", "Padding", "RightToLeftAutoMirrorImage", "Size", "Tag", "Text", "ToolTipText", "Visible"),
        Enum("AccessibleRole"),
        Enum("Alignment"),
        Enum("BackgroundImageLayout"),
        Enum("DisplayStyle"),
        Enum("ImageAlign"),
        Enum("ImageScaling"),
        Enum("MergeAction"),
        Enum("Overflow"),
        Enum("RightToLeft"),
        Enum("TextAlign"),
        Enum("TextDirection"),
        Enum("TextImageRelation"),
        Convert("BackgroundImage", WinFormsConversion.Image),
        Convert("Font", WinFormsConversion.Font),
        Convert("Image", WinFormsConversion.Image),
      ],
      Events = [
        ..Same("Click", "EnabledChanged", "TextChanged", "VisibleChanged"),
        ..Same("BackColorChanged", "CommandCanExecuteChanged", "CommandChanged", "CommandParameterChanged", "DisplayStyleChanged", "DoubleClick", "ForeColorChanged", "LocationChanged", "OwnerChanged", "Paint", "QueryAccessibilityHelp", "RightToLeftChanged", "SelectedChanged"),
        ..Same("MouseDown", "MouseEnter", "MouseHover", "MouseLeave", "MouseMove", "MouseUp"),
        ..Same("BindingContextChanged"),
      ],
      Methods = [
        SameWith("DataBindings.Add", DataBindingsNote),
        ..Same("DataBindings.Clear", "DataBindings.Remove"),
      ],
    },
    Map("ToolStripDropDownItem", "ToolStripItem", "ToolStripDropDownItem") with {
      IsBase = true,
      Properties = [
        ..Same("DropDown"),
      ],
      Events = [
        ..Same("DropDownClosed", "DropDownItemClicked", "DropDownOpened", "DropDownOpening"),
      ],
      Methods = [
        ..Same("DropDownItems.Add", "DropDownItems.AddRange"),
      ],
    },
    Map("ToolStripControlHost", "ToolStripItem", "ToolStripControlHost") with {
      IsBase = true,
      Properties = [
        ..Same("CausesValidation"),
      ],
      Events = [
        ..HostedControlEvents(),
      ],
    },
    Map("ToolStripDropDown", "ToolStrip", "ToolStripDropDown") with {
      IsBase = true,
      InheritsMembers = false,
      Note = "A drop-down is a window of its own in WinForms; NativeForms' ToolStripDropDown is a component, so only the members listed here carry over.",
      Properties = [
        ..Same("AllowMerge", "AutoClose", "DropShadowEnabled"),
        Enum("DefaultDropDownDirection"),
        Enum("RightToLeft"),
        ..Same("AutoSize", "BackColor", "ForeColor", "MinimumSize"),
        Convert("Font", WinFormsConversion.Font),
        Enum("RenderMode"),
      ],
      Events = [
        ..Same("Closed", "Closing", "Opened", "Opening"),
      ],
      Methods = [
        ..Same("Items.Add", "Items.AddRange"),
      ],
    },
    Map("ToolStripDropDownMenu", "ToolStripDropDown", "ToolStripDropDownMenu") with {
      IsBase = true,
      Properties = [
        ..Same("ShowCheckMargin", "ShowImageMargin"),
      ],
    },
    Base("Menu", Component, null) with {
      Note = "MainMenu, ContextMenu and MenuItem become MenuStrip, ContextMenuStrip and ToolStripMenuItem (#468); a variable typed Menu becomes object, as the three share no base.",
      Properties = [
        ..Same("Tag"),
        Compat("IsParent", "Whether the menu holds items: Items of a strip, DropDownItems of an item."),
        Compat("MdiListItem", "The menu strip's MdiWindowListItem, where it is this item or one of its drop-down items."),
        Compat("Name", "A context menu strip keeps the name for code that reads it; the menu strip and the item have their own Name."),
      ],
      Methods = [
        Compat("MergeMenu", "Copies of the other menu's items join these by their MergeAction and MergeIndex (the MergeType and MergeOrder they came from), matching items by Text."),
        Compat("GetContextMenu", "The context menu strip the item is on, through its owner items."),
        Compat("GetMainMenu", "The menu strip the item is on, through its owner items."),
      ],
    },
    Base("DataGridColumnStyle", Component, "DataGridViewColumn") with {
      Note = "A column style of the table style that applies becomes a typed DataGridView column, bound by MappingName (#468).",
      Properties = [
        ..Same("HeaderText", "ReadOnly", "Width"),
        Enum("Alignment"),
        Restructure("MappingName", "The column reads the field of this name from each DataRow or DataRowView row."),
        Restructure("NullText", "Shown for a DBNull cell; \"(null)\" unless set, as in WinForms."),
        Translate("DataGridTableStyle", new() { Get = "{target}.DataGridView" }, "The grid the column is in, which the table style is folded into."),
        Drop("PropertyDescriptor", "Set by the grid at run time from MappingName; the column reads the field by name."),
      ],
      Events = [
        Restructure("AlignmentChanged", ColumnEvent),
        Restructure("HeaderTextChanged", ColumnEvent),
        Restructure("WidthChanged", ColumnEvent),
        Restructure("ReadOnlyChanged", ColumnEvent),
        ..DroppedChangeEvents("The setting is folded into the column's selectors at import, so it never changes.", "MappingNameChanged", "NullTextChanged"),
        Drop("FontChanged", "A column style has no font of its own: the grid's font applies to every column."),
        Drop("PropertyDescriptorChanged", "The column reads the field by MappingName and is given no property descriptor, so this never changes."),
      ],
      Methods = [
        Translate("ResetHeaderText", new() { Call = "{target}.HeaderText = \"\";" }),
      ],
    },

    // Forms and containers.
    Map("Form", "ContainerControl", "Form") with {
      Properties = [
        ..Same("AutoScaleDimensions"),
        Enum("AutoScaleMode"),
        ..Same("AcceptButton", "AutoSize", "CancelButton", "ClientSize", "ControlBox", "HelpButton", "KeyPreview", "MainMenuStrip", "MaximizeBox", "MaximumSize", "MinimizeBox", "MinimumSize", "Opacity", "TopMost"),
        ..Same("FormBorderColor", "FormCaptionBackColor", "FormCaptionTextColor", "TransparencyKey"),
        SameWith("ShowIcon", "Off, only Win32 has a caption icon to hide; other window managers draw none."),
        SameWith("ShowInTaskbar", "An owned form has no taskbar button of its own either way (WinForms gives it one)."),
        Enum("AutoSizeMode"),
        Enum("FormBorderStyle"),
        Enum("FormCornerPreference"),
        Enum("FormScreenCaptureMode"),
        Enum("SizeGripStyle"),
        Enum("StartPosition").DefaultDiffers(Forms + "FormStartPosition.WindowsDefaultLocation"),
        Enum("WindowState"),
        Convert("Icon", WinFormsConversion.Image, "A resource icon becomes SetIcon with its decoded pixels."),
        Translate("AutoScaleBaseSize", new() {
          Set = "{target}.AutoScaleMode = global::Hawkynt.NativeForms.AutoScaleMode.Font; {target}.AutoScaleDimensions = new global::System.Drawing.SizeF({value.0} * 6F / 5F, {value.1});",
          Get = "new global::System.Drawing.Size((int)global::System.Math.Round({target}.AutoScaleDimensions.Width * 5F / 6F), (int){target}.AutoScaleDimensions.Height)",
        }, "The .NET 1.x font measure becomes AutoScaleDimensions with AutoScaleMode.Font, the width scaled by 6/5 from the pangram measure to the average character width (5 × 13, MS Sans Serif 8.25, becomes 6 × 13); in InitializeComponent the import writes the literal values."),
        Translate("AutoScale", new() {
          Set = "{target}.AutoScaleMode = ({value}) ? global::Hawkynt.NativeForms.AutoScaleMode.Font : global::Hawkynt.NativeForms.AutoScaleMode.None;",
          Get = "{target}.AutoScaleMode != global::Hawkynt.NativeForms.AutoScaleMode.None",
        }, "The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None)."),
        ..Same("IsMdiContainer", "MdiChildrenMinimizedAnchorBottom"),
        Enum("AutoValidate"),
        ..Same("RightToLeftLayout"),
        Drop("AllowTransparency", "Each backend makes the window translucent when Opacity or TransparencyKey asks for it; there is nothing to allow first."),
        Translate("Menu", new() {
          Set = "{value}.Dock = global::Hawkynt.NativeForms.DockStyle.Top; {target}.Controls.Add({value});",
          Get = "global::System.Linq.Enumerable.FirstOrDefault(global::System.Linq.Enumerable.OfType<global::Hawkynt.NativeForms.MenuStrip>({target}.Controls))",
        }, "The MainMenu becomes a MenuStrip docked at the top of the client area. In InitializeComponent the form grows by the strip's height and its other controls move down, so the layout keeps its place (#468)."),
      ],
      Events = [
        ..Same("Activated", "AutoSizeChanged", "AutoValidateChanged", "Deactivate", "DpiChanged", "FormClosed", "FormClosing", "HelpButtonClicked", "InputLanguageChanged", "InputLanguageChanging", "Load", "MdiChildActivate"),
        ..Same("FormBorderColorChanged", "FormCaptionBackColorChanged", "FormCaptionTextColorChanged", "FormCornerPreferenceChanged"),
        ..Same("MaximizedBoundsChanged", "MaximumSizeChanged", "MinimumSizeChanged", "ResizeBegin", "ResizeEnd", "Shown"),
        ..Same("RightToLeftLayoutChanged"),
        // The obsolete .NET Framework events: FormClosingEventArgs is a CancelEventArgs, so their handlers bind as they are.
        Rename("Closing", "FormClosing", "The obsolete Closing event is FormClosing, raised at the same point; its handler binds unchanged."),
        Rename("Closed", "FormClosed", "The obsolete Closed event is FormClosed, raised at the same point; its handler binds unchanged."),
        Drop("MenuStart", "Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuActivate on itself instead, so the handler never runs."),
        Drop("MenuComplete", "Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuDeactivate on itself instead, so the handler never runs."),
      ],
      Methods = [
        ..Same("PerformAutoScale", "Validate", "ValidateChildren"),
        ..Same("Show", "ShowDialog"),
      ],
    },
    Map("IWin32Window", null, "IWin32Window") with {
      Properties = [..Same("Handle")],
    },
    Map("UserControl", "ContainerControl", "UserControl") with {
      Note = "NativeForms' UserControl is a Panel with a designer file, so the panel's members carry over; a project's own user controls derive from it.",
      Properties = [
        ..Same("AutoSize"),
        Enum("AutoSizeMode"),
        Enum("AutoValidate"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("AutoSizeChanged", "AutoValidateChanged", "Load"),
      ],
      Methods = [
        ..Same("Validate", "ValidateChildren"),
      ],
    },
    Map("Panel", "ScrollableControl", "Panel") with {
      Properties = [
        ..Same("AutoSize"),
        Enum("AutoSizeMode"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("AutoSizeChanged"),
      ],
    },
    Map("FlowLayoutPanel", "Panel", "FlowLayoutPanel") with {
      Properties = [
        ..Same("WrapContents"),
        Enum("FlowDirection"),
      ],
    },
    Map("TableLayoutPanel", "Panel", "TableLayoutPanel") with {
      Properties = [
        ..Same("ColumnCount", "RowCount"),
        Enum("CellBorderStyle"),
        Enum("GrowStyle"),
      ],
      Events = [
        SameWith("CellPaint", "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.CellBounds, e.Column, e.Row and e.ClipRectangle carry over."),
      ],
      Methods = [
        ..Same("ColumnStyles.Add", "RowStyles.Add"),
      ],
    },
    Map("GroupBox", "Control", "GroupBox") with {
      Properties = [
        ..Same("AutoSize"),
        Plain("Padding").DefaultDiffers("new System.Windows.Forms.Padding(3)"),
        Enum("AutoSizeMode"),
        Enum("FlatStyle"),
        Drop("UseCompatibleTextRendering", TextRendering, "false"),
      ],
      Events = [
        ..Same("AutoSizeChanged"),
      ],
    },
    Map("SplitContainer", "ContainerControl", "SplitContainer") with {
      Properties = [
        ..Same("IsSplitterFixed", "Panel1Collapsed", "Panel1MinSize", "Panel2Collapsed", "Panel2MinSize", "SplitterDistance", "SplitterIncrement", "SplitterWidth"),
        Enum("BorderStyle"),
        ..NoScrolling("a split container").Where(static m => m.Source != "Scroll"),
        Enum("FixedPanel"),
        Enum("Orientation"),
      ],
      Events = [
        ..Same("SplitterMoved", "SplitterMoving"),
        ..NoScrolling("a split container").Where(static m => m.Source == "Scroll"),
      ],
      Methods = [
        ..Same("Panel1.Controls.Add", "Panel2.Controls.Add"),
        ..NoScrollingMethods("a split container"),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
        Drop("BeginInit", NoIsupportInitialize),
        Drop("EndInit", NoIsupportInitialize),
      ],
    },
    Map("Splitter", "Control", "Splitter") with {
      Properties = [
        ..Same("MinExtra", "MinSize"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("SplitterMoved", "SplitterMoving"),
      ],
    },
    Map("SplitterPanel", "Panel", "Panel") with {
      Note = "SplitContainer.Panel1 and Panel2 are plain panels in NativeForms.",
    },
    Map("TabControl", "Control", "TabControl") with {
      Properties = [
        ..Same("HotTrack", "ImageList", "ItemSize", "Multiline", "ShowToolTips"),
        Enum("Alignment"),
        Enum("Appearance"),
        Enum("DrawMode"),
        Enum("SizeMode"),
        Rename("Padding", "ItemPadding", "WinForms' TabControl.Padding is the space around each tab's caption (a Point), not the control's padding.")
          .DefaultDiffers("new System.Drawing.Point(6, 3)"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("Deselected", "Deselecting", "DrawItem", "SelectedIndexChanged", "Selected", "Selecting"),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        Rename("Controls.Add", "TabPages.Add", "A tab page is added as a page of the TabControl."),
      ],
    },
    Map("TabPage", "Panel", "TabPage") with {
      Properties = [
        ..Same("ImageIndex", "ImageKey", "ToolTipText"),
        Drop("UseVisualStyleBackColor", VisualStyles, "true"),
      ],
    },

    // Common controls.
    Map("Button", "ButtonBase", "Button") with {
      Properties = [
        Enum("AutoSizeMode"),
        Enum("DialogResult"),
      ],
    },
    Map("CheckBox", "ButtonBase", "CheckBox") with {
      Properties = [
        ..Same("AutoCheck", "Checked", "ThreeState"),
        Enum("CheckState"),
        Enum("Appearance"),
        Enum("CheckAlign"),
      ],
      Events = [
        ..Same("AppearanceChanged", "CheckedChanged", "CheckStateChanged"),
      ],
    },
    Map("RadioButton", "ButtonBase", "RadioButton") with {
      Properties = [
        ..Same("AutoCheck", "Checked"),
        Enum("Appearance"),
        Enum("CheckAlign"),
      ],
      Events = [
        ..Same("AppearanceChanged", "CheckedChanged"),
      ],
    },
    Map("Label", "Control", "Label") with {
      Properties = [
        ..Same("AutoEllipsis", "AutoSize", "ImageIndex", "ImageKey", "ImageList", "UseMnemonic"),
        Enum("BorderStyle"),
        Enum("FlatStyle"),
        Convert("Image", WinFormsConversion.Image),
        Enum("ImageAlign"),
        Enum("LiveSetting"),
        Enum("TextAlign"),
        Drop("UseCompatibleTextRendering", TextRendering, "false"),
      ],
      Events = [
        ..Same("AutoSizeChanged", "TextAlignChanged"),
      ],
    },
    Map("LinkLabel", "Label", "LinkLabel") with {
      Properties = [
        ..Same("ActiveLinkColor", "DisabledLinkColor", "LinkArea", "LinkColor", "LinkVisited", "VisitedLinkColor"),
        Enum("LinkBehavior"),
      ],
      Methods = [
        ..Same("Links.Add", "Links.Clear", "Links.Remove", "Links.RemoveAt"),
      ],
      Events = [
        ..Same("LinkClicked"),
      ],
    },
    Map("TextBox", "TextBoxBase", "TextBox") with {
      Properties = [
        ..Same("AcceptsReturn", "PasswordChar", "PlaceholderText", "UseSystemPasswordChar"),
        Plain("MaxLength").DefaultDiffers("32767"),
        Enum("AutoCompleteMode"),
        Enum("AutoCompleteSource"),
        Enum("CharacterCasing"),
        Enum("ScrollBars"),
        Enum("TextAlign"),
      ],
      Events = [
        ..Same("TextAlignChanged"),
      ],
      Methods = [
        ..Same("AutoCompleteCustomSource.Add", "AutoCompleteCustomSource.AddRange"),
      ],
    },
    Map("MaskedTextBox", "TextBoxBase", "MaskedTextBox") with {
      Properties = [
        ..Same("AllowPromptAsInput", "AsciiOnly", "BeepOnError", "Culture", "HidePromptOnLeave", "Mask", "PasswordChar", "PromptChar", "RejectInputOnFirstFailure", "ResetOnPrompt", "ResetOnSpace", "SelectedText", "SkipLiterals", "UseSystemPasswordChar"),
        Enum("CutCopyMaskFormat"),
        Enum("InsertKeyMode"),
        Enum("TextAlign"),
        Enum("TextMaskFormat"),
      ],
      Events = [
        ..Same("IsOverwriteModeChanged", "MaskChanged", "MaskInputRejected", "TextAlignChanged", "TypeValidationCompleted"),
      ],
    },
    Map("RichTextBox", "TextBoxBase", "RichTextBox") with {
      Properties = [
        ..Same("AutoWordSelection", "BulletIndent", "DetectUrls", "EnableAutoDragDrop", "RightMargin", "ShowSelectionMargin", "ZoomFactor"),
        Enum("ScrollBars"),
      ],
      Events = [
        ..Same("ContentsResized", "HScroll", "LinkClicked", "Protected", "SelectionChanged", "VScroll"),
        Drop("ImeChange", "Raised only by Rich Edit 1.0 for an IME change; the Rich Edit control NativeForms hosts never sends it, so a handler would never run."),
      ],
    },
    Map("ListBox", "ListControl", "ListBox") with {
      Properties = [
        ..Same("ColumnWidth", "HorizontalExtent", "HorizontalScrollbar", "IntegralHeight", "ItemHeight", "MultiColumn", "ScrollAlwaysVisible", "Sorted", "UseTabStops"),
        Enum("BorderStyle"),
        Enum("DrawMode"),
        Enum("SelectionMode"),
      ],
      Events = [
        ..Same("DrawItem", "MeasureItem", "SelectedIndexChanged"),
      ],
      Methods = [
        ..Same("Items.Add", "Items.AddRange"),
      ],
    },
    Map("CheckedListBox", "ListBox", "CheckedListBox") with {
      Properties = [
        ..Same("CheckOnClick", "ThreeDCheckBoxes"),
        Drop("UseCompatibleTextRendering", TextRendering, "false"),
      ],
      Events = [
        ..Same("ItemCheck"),
      ],
    },
    Map("ComboBox", "ListControl", "ComboBox") with {
      Properties = [
        ..Same("DropDownHeight", "DropDownWidth", "IntegralHeight", "ItemHeight", "MaxDropDownItems", "MaxLength", "Sorted"),
        Enum("AutoCompleteMode"),
        Enum("AutoCompleteSource").DefaultDiffers(Forms + "AutoCompleteSource.None", "AutoCompleteMode"),
        Enum("DrawMode"),
        Enum("DropDownStyle").DefaultDiffers(Forms + "ComboBoxStyle.DropDown"),
        Enum("FlatStyle"),
      ],
      Events = [
        ..Same("DrawItem", "DropDown", "DropDownClosed", "DropDownStyleChanged", "MeasureItem", "SelectedIndexChanged", "SelectionChangeCommitted", "TextUpdate"),
      ],
      Methods = [
        ..Same("AutoCompleteCustomSource.Add", "AutoCompleteCustomSource.AddRange", "Items.Add", "Items.AddRange"),
      ],
    },
    Map("NumericUpDown", "UpDownBase", "NumericUpDown") with {
      Properties = [
        ..Same("DecimalPlaces", "Hexadecimal", "Increment", "Maximum", "Minimum", "ThousandsSeparator", "Value"),
      ],
      Events = [
        ..Same("ValueChanged"),
      ],
      Methods = [
        ..Same("Accelerations.Add", "Accelerations.AddRange"),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    Map("DomainUpDown", "UpDownBase", "DomainUpDown") with {
      Properties = [
        ..Same("Sorted", "Wrap"),
      ],
      Events = [
        ..Same("SelectedItemChanged"),
      ],
      Methods = [
        ..Same("Items.Add"),
      ],
    },
    Map("PictureBox", "Control", "PictureBox") with {
      Properties = [
        Enum("BorderStyle"),
        Convert("ErrorImage", WinFormsConversion.Image),
        Convert("Image", WinFormsConversion.Image),
        ..Same("ImageLocation", "WaitOnLoad"),
        Convert("InitialImage", WinFormsConversion.Image),
        Enum("SizeMode"),
      ],
      Events = [
        ..Same("LoadCompleted", "LoadProgressChanged", "SizeModeChanged"),
      ],
      Methods = [
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    Map("ProgressBar", "Control", "ProgressBar") with {
      Properties = [
        ..Same("MarqueeAnimationSpeed", "Maximum", "Minimum", "Step", "Value"),
        Enum("Style"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("RightToLeftLayoutChanged"),
      ],
    },
    Map("TrackBar", "Control", "TrackBar") with {
      Properties = [
        Plain("AutoSize").DefaultDiffers("true"),
        ..Same("LargeChange", "Maximum", "Minimum", "SmallChange", "TickFrequency", "Value"),
        Enum("Orientation"),
        Enum("TickStyle"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("AutoSizeChanged", "Scroll", "ValueChanged"),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    Map("HScrollBar", "ScrollBar", "HScrollBar"),
    Map("VScrollBar", "ScrollBar", "VScrollBar"),
    Map("DateTimePicker", "Control", "DateTimePicker") with {
      Properties = [
        ..Same("CalendarForeColor", "CalendarMonthBackground", "CalendarTitleBackColor", "CalendarTitleForeColor", "CalendarTrailingForeColor", "Checked", "CustomFormat", "MaxDate", "MinDate", "ShowCheckBox", "ShowUpDown", "Value"),
        Convert("CalendarFont", WinFormsConversion.Font),
        Enum("DropDownAlign"),
        Enum("Format"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("CloseUp", "DropDown", "FormatChanged", "ValueChanged"),
        ..Same("RightToLeftLayoutChanged"),
      ],
    },
    Map("MonthCalendar", "Control", "MonthCalendar") with {
      Properties = [
        ..Same("AnnuallyBoldedDates", "BoldedDates", "CalendarDimensions", "MaxDate", "MaxSelectionCount", "MinDate", "MonthlyBoldedDates", "ScrollChange", "SelectionRange", "ShowToday", "ShowTodayCircle", "ShowWeekNumbers", "TitleBackColor", "TitleForeColor", "TodayDate", "TrailingForeColor"),
        Enum("FirstDayOfWeek"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("DateChanged", "DateSelected"),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        ..Same("AddAnnuallyBoldedDate", "AddBoldedDate", "AddMonthlyBoldedDate", "RemoveAllAnnuallyBoldedDates", "RemoveAllBoldedDates", "RemoveAllMonthlyBoldedDates", "RemoveAnnuallyBoldedDate", "RemoveBoldedDate", "RemoveMonthlyBoldedDate", "UpdateBoldedDates"),
        Translate("SetDate", new() { Call = "{target}.SetSelectionRange({0}, {0});" }),
      ],
    },
    Map("ListView", "Control", "ListView") with {
      Properties = [
        ..Same("AllowColumnReorder", "AutoArrange", "BackgroundImageTiled", "CheckBoxes", "GridLines", "GroupImageList", "HotTracking", "HoverSelection", "LabelEdit", "LabelWrap", "LargeImageList", "MultiSelect", "OwnerDraw", "Scrollable", "ShowGroups", "ShowItemToolTips", "SmallImageList", "StateImageList", "TileSize", "VirtualListSize", "VirtualMode"),
        Plain("FullRowSelect").DefaultDiffers("false"),
        Plain("HideSelection").DefaultDiffers("false"),
        Enum("Activation"),
        Enum("Alignment"),
        Enum("BorderStyle"),
        Enum("HeaderStyle"),
        Enum("Sorting"),
        Enum("View").DefaultDiffers(Forms + "View.LargeIcon"),
        ..Same("RightToLeftLayout"),
        Drop("UseCompatibleStateImageBehavior", "NativeForms has one state image behaviour, WinForms' with this off (what its designer writes): StateImageList images sit before the icon, and with CheckBoxes on images 0 and 1 stand for the check box.", "false"),
      ],
      Events = [
        ..Same("AfterLabelEdit", "BeforeLabelEdit", "CacheVirtualItems", "ColumnClick", "ColumnReordered", "ColumnWidthChanged", "ColumnWidthChanging", "GroupCollapsedStateChanged", "GroupTaskLinkClick", "ItemActivate", "ItemCheck", "ItemChecked", "ItemDrag", "ItemMouseHover", "ItemSelectionChanged", "RetrieveVirtualItem", "SearchForVirtualItem", "SelectedIndexChanged", "VirtualItemsSelectionRangeChanged"),
        SameWith("DrawColumnHeader", OwnerDrawGraphics),
        SameWith("DrawItem", OwnerDrawGraphics),
        SameWith("DrawSubItem", OwnerDrawGraphics + " The cell's text is e.Text (WinForms: e.SubItem.Text)."),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        ..Same("Columns.Add", "Columns.AddRange", "Groups.Add", "Groups.AddRange", "Items.Add", "Items.AddRange"),
      ],
    },
    Map("ColumnHeader", Component, "ColumnHeader") with {
      Properties = [
        ..Same("DisplayIndex", "ImageIndex", "ImageKey", "Tag", "Text", "Width"),
        Enum("TextAlign"),
      ],
    },
    Map("TreeView", "Control", "TreeView") with {
      Properties = [
        ..Same("CheckBoxes", "HideSelection", "HotTracking", "ImageIndex", "ImageKey", "ImageList", "Indent", "ItemHeight", "LabelEdit", "LineColor", "PathSeparator", "Scrollable", "SelectedImageIndex", "SelectedImageKey", "ShowLines", "ShowNodeToolTips", "ShowPlusMinus", "ShowRootLines", "StateImageList"),
        Plain("FullRowSelect").DefaultDiffers("false"),
        Enum("BorderStyle"),
        Enum("DrawMode"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("AfterCheck", "AfterCollapse", "AfterExpand", "AfterLabelEdit", "AfterSelect", "BeforeCheck", "BeforeCollapse", "BeforeExpand", "BeforeLabelEdit", "BeforeSelect", "ItemDrag", "NodeMouseClick", "NodeMouseDoubleClick", "NodeMouseHover"),
        SameWith("DrawNode", "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.Node, e.Bounds, e.State and e.DrawDefault carry over."),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        ..Same("Nodes.Add", "Nodes.AddRange"),
      ],
    },
    Map("DataGridView", "Control", "DataGridView") with {
      Properties = [
        ..Same("AllowUserToOrderColumns", "AllowUserToResizeColumns", "DataSource", "ReadOnly", "ShowCellToolTips", "VirtualMode"),
        ..Same("ShowCellErrors", "ShowEditingIcon", "ShowRowErrors", "StandardTab"),
        SameWith("DataMember", "Resolved as BindingSource.DataMember resolves it, through the data source's [Bindable] lookup or a DataSet's tables; the rows are read when DataSource or DataMember is set."),
        SameWith("AutoGenerateColumns", "Columns come from the items' [Bindable] member list (no reflection) or a DataTable's columns, with WinForms' rules; the importer marks a known item class [Bindable] and writes GenerateColumnsFor<T>, and reports an item type it cannot follow."),
        Plain("MultiSelect").DefaultDiffers("true"),
        ..Same("AllowUserToDeleteRows", "AllowUserToResizeRows", "RowCount"),
        SameWith("AllowUserToAddRows", "Typing into the new row adds the item NewItemFactory makes, or an object?[] row in an unbound grid; a bound grid shows the new row for a binding list that allows new items or with a NewItemFactory."),
        Enum("AutoSizeRowsMode") with { Note = "A row header shows one line, so the header and displayed modes size the rows as AllCells does." },
        Enum("EditMode"),
        Enum("SelectionMode"),
        Enum("ClipboardCopyMode") with { Note = "Rows carry no header value, so a copied row header cell is empty." },
        Enum("AutoSizeColumnsMode") with { Note = "Applies to the columns whose own AutoSizeMode is None; the header and displayed-cells modes measure the header and the rows, as AllCells does." },
        Enum("ScrollBars") with { Note = "A bar left out never shows; the wheel and the keyboard still scroll that way." },
        ..Same("AutoSize"),
        SameWith("SelectedRows", "Read only, as in WinForms: newest selection first; empty in the cell and column modes."),
        SameWith("SelectedCells", "Read only, as in WinForms: newest selection first, whole rows and columns before single cells."),
        SameWith("SelectedColumns", "Read only, as in WinForms: newest selection first; empty in the row modes."),
        SameWith("Rows", "Index views over Items, the new row counted as in WinForms; indexes follow Items, not the sorted order."),
        ..Same("CurrentRow"),
        SameWith("CurrentCell", "Setting a cell makes its row the selected row and its column the current column."),
        ..Same("AlternatingRowsDefaultCellStyle", "BackgroundColor", "DefaultCellStyle", "EnableHeadersVisualStyles", "GridColor", "RowTemplate", "RowsDefaultCellStyle"),
        Enum("BorderStyle"),
        Enum("CellBorderStyle"),
        Rename("ColumnHeadersDefaultCellStyle", "ColumnHeaderDefaultCellStyle"),
        Rename("RowHeadersDefaultCellStyle", "RowHeaderDefaultCellStyle"),
        Rename("ColumnHeadersHeight", "ColumnHeaderHeight"),
        Rename("ColumnHeadersVisible", "ShowColumnHeaders"),
        Rename("RowHeadersVisible", "ShowRowHeaders"),
        Rename("RowHeadersWidth", "RowHeaderWidth"),
        RenameEnum("ColumnHeadersBorderStyle", "ColumnHeaderBorderStyle"),
        RenameEnum("RowHeadersBorderStyle", "RowHeaderBorderStyle"),
        RenameEnum("ColumnHeadersHeightSizeMode", "ColumnHeaderHeightSizeMode"),
        RenameEnum("RowHeadersWidthSizeMode", "RowHeaderWidthSizeMode"),
      ],
      Events = [
        ..Same("CellBeginEdit", "CellClick", "CellContentClick", "CellDoubleClick", "CellEndEdit", "CellValidating", "ColumnHeaderMouseClick", "CurrentCellDirtyStateChanged", "DataMemberChanged", "RowValidated", "RowValidating", "SelectionChanged"),
        ..Same("CellErrorTextNeeded", "CellValidated", "CellValueChanged", "CurrentCellChanged", "RowErrorTextNeeded"),
        ..Same("DataBindingComplete", "RowsAdded", "RowsRemoved"),
        ..Same("Sorted"),
        ..Same("CellMouseDown", "CellMouseUp", "CellMouseClick", "CellMouseDoubleClick", "CellMouseMove", "CellMouseEnter", "CellMouseLeave"),
        ..Same("RowHeaderMouseClick", "RowHeaderMouseDoubleClick", "ColumnHeaderMouseDoubleClick", "CellContentDoubleClick"),
        SameWith("ColumnDividerDoubleClick", "e.ColumnIndex, e.Button, e.Modifiers and e.Handled are passed; the pointer position is not."),
        SameWith("RowDividerDoubleClick", "e.RowIndex, e.Button, e.Modifiers and e.Handled are passed; the pointer position is not."),
        SameWith("CellPainting", "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.CellBounds, e.CellStyle, e.Value, e.FormattedValue, e.State, e.Handled and PaintBackground/PaintContent/Paint carry over. A header cell paints whole for any part."),
        SameWith("RowPrePaint", "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.RowBounds, e.PaintParts, e.Handled and the Paint… methods carry over."),
        ..Same("CellEnter", "CellLeave", "RowEnter", "RowLeave", "Scroll"),
        ..Same("AllowUserToAddRowsChanged", "AllowUserToDeleteRowsChanged", "AllowUserToOrderColumnsChanged", "AllowUserToResizeColumnsChanged", "AllowUserToResizeRowsChanged"),
        ..Same("DataSourceChanged", "EditModeChanged", "MultiSelectChanged", "ReadOnlyChanged"),
        ..Same("ColumnAdded", "ColumnRemoved", "ColumnWidthChanged", "ColumnNameChanged", "ColumnDisplayIndexChanged"),
        ..Same("AutoSizeColumnModeChanged", "ColumnContextMenuStripChanged", "ColumnDataPropertyNameChanged", "ColumnDefaultCellStyleChanged", "ColumnMinimumWidthChanged", "ColumnSortModeChanged", "ColumnToolTipTextChanged"),
        SameWith("ColumnStateChanged", "Raised when a column's Frozen, ReadOnly, Resizable, Visible or Selected changes; a selection change reports what it deselected, then what it selected, before SelectionChanged."),
        SameWith("RowDefaultCellStyleChanged", RowArgs),
        SameWith("RowErrorTextChanged", RowArgs),
        SameWith("RowHeightChanged", RowArgs + " Raised when the height is set, dragged or sized to the contents."),
        SameWith("RowStateChanged", "Raised when a row's Frozen, ReadOnly, Resizable, Visible or Selected changes, for every row that freezing or thawing one changes; a selection change reports what it deselected, then what it selected."),
        Drop("ColumnDividerWidthChanged", "Columns have no divider of their own, so it never changes."),
        Drop("RowDividerHeightChanged", "Rows have no divider of their own, so it never changes."),
        Drop("RowUnshared", "The grid keeps no row objects, so no row is shared or ever unshared."),
        ..Same("CellContextMenuStripChanged", "CellErrorTextChanged", "CellStyleChanged", "CellToolTipTextChanged", "RowContextMenuStripChanged"),
        SameWith("CellStateChanged", "Raised when a cell's own ReadOnly changes, and for each cell selected or deselected on its own rather than through its row or column."),
        Drop("CellStyleContentChanged", "A DataGridViewCellStyle is a value, so no style changes in place; a changed one is assigned whole and raises that level's style-changed event."),
        SameWith("ColumnHeaderCellChanged", "Raised when a header cell is assigned whole to a column's HeaderCell, which takes its settings."),
        SameWith("RowHeaderCellChanged", RowArgs + " Raised when a header cell is assigned whole to a row's HeaderCell, which takes its settings."),
        SameWith("RowMinimumHeightChanged", RowArgs),
        SameWith("RowDirtyStateNeeded", "Raised in VirtualMode when IsCurrentRowDirty is read; Response starts as what the grid knows."),
        SameWith("RowHeightInfoNeeded", "Raised in VirtualMode or with a DataSource while AutoSizeRowsMode is None, whenever the row is laid out; one argument instance serves every row."),
        SameWith("RowHeightInfoPushed", "Raised in VirtualMode or with a DataSource when a row's Height or MinimumHeight is set or dragged; a handled push leaves nothing with the grid."),
        SameWith("CellToolTipTextNeeded", "Raised for every cell whose tip is needed, bound or not, not only in VirtualMode or with a DataSource."),
        SameWith("CellContextMenuStripNeeded", "Raised for every right-clicked cell, bound or not; the menu falls back to the row's, the column's and the grid's."),
        SameWith("RowContextMenuStripNeeded", "Raised for every right-clicked row whose cell has no menu, bound or not."),
        RenameHandler("AutoSizeColumnsModeChanged", "AutoSizeColumnsModeChanged", "EventArgs", "The previous modes are not passed; read AutoSizeColumnsMode."),
        RenameHandler("AutoSizeRowsModeChanged", "AutoSizeRowsModeChanged", "EventArgs", "The previous mode is not passed; read AutoSizeRowsMode."),
        SameWith("CellValueNeeded", "Raised in VirtualMode while no RetrieveVirtualRow handler serves row items; the virtual rows are RowCount's."),
        SameWith("CellValuePushed", "Raised in VirtualMode while no RetrieveVirtualRow handler serves row items."),
        SameWith("NewRowNeeded", "e.RowIndex stands for e.Row; the new row of a virtual grid shows while this is handled, and RowCount grows by one after it."),
        SameWith("RowPostPaint", "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.RowBounds and the Paint… methods carry over."),
        SameWith("SortCompare", "Raised in every grid that is not virtual, bound or not; a column's SortComparison decides without asking."),
        SameWith("CancelRowEdit", "Raised in every mode, when cancelling the first edit of a row the new row added removes that row again."),
        SameWith("DefaultValuesNeeded", "e.Item is the new row item, made by NewItemFactory; there is no e.Row."),
        SameWith("UserAddedRow", "e.RowIndex and e.Item stand for e.Row."),
        SameWith("UserDeletedRow", "e.RowIndex and e.Item stand for e.Row."),
        SameWith("UserDeletingRow", "e.Row is the row view; e.RowIndex and e.Item are passed too."),
        SameWith("CellFormatting", "e.DesiredType is not passed. The text a handler formats is kept until the row changes; the style it sets applies at every paint."),
        SameWith("CellParsing", "A value the handler parsed (ParsingApplied), or the text converted to the column's ValueType, is stored through its ValueSetter; otherwise the text goes to its TextSetter."),
        SameWith("DataError", "Raised when a column's setter throws while an edit is stored. Without a handler the exception propagates where WinForms shows a message box."),
        SameWith("EditingControlShowing", "e.CellStyle is a struct returned by reference; the font, colours and alignment it ends with reach the editor."),
        ..Same("AlternatingRowsDefaultCellStyleChanged", "BackgroundColorChanged", "BorderStyleChanged", "CellBorderStyleChanged", "DefaultCellStyleChanged", "GridColorChanged", "RowsDefaultCellStyleChanged"),
        Rename("ColumnHeadersBorderStyleChanged", "ColumnHeaderBorderStyleChanged"),
        Rename("ColumnHeadersDefaultCellStyleChanged", "ColumnHeaderDefaultCellStyleChanged"),
        Rename("ColumnHeadersHeightChanged", "ColumnHeaderHeightChanged"),
        RenameHandler("ColumnHeadersHeightSizeModeChanged", "ColumnHeaderHeightSizeModeChanged", "EventArgs", "Whether the previous mode sized automatically is not passed; read the mode."),
        Rename("RowHeadersBorderStyleChanged", "RowHeaderBorderStyleChanged"),
        Rename("RowHeadersDefaultCellStyleChanged", "RowHeaderDefaultCellStyleChanged"),
        Rename("RowHeadersWidthChanged", "RowHeaderWidthChanged"),
        RenameHandler("RowHeadersWidthSizeModeChanged", "RowHeaderWidthSizeModeChanged", "EventArgs", "Whether the previous mode sized automatically is not passed; read the mode."),
      ],
      Methods = [
        Rename("Columns.AddRange", "Columns.Add", "The columns are added one by one."),
        ..Same("Columns.Add"),
        ..Same("Rows.Add", "Rows.Insert", "Rows.Remove", "Rows.RemoveAt", "Rows.Clear"),
        ..Same("ClearSelection", "SelectAll"),
        ..Same("AutoResizeColumn", "AutoResizeRow"),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    // Not components: the views DataGridView.SelectedRows, SelectedCells and SelectedColumns and a row's Cells hand
    // out (#449). NativeForms keeps no row or cell objects, so each is a view over a row item and a column, made when
    // read; the collections are snapshots, the most recently selected first as in WinForms.
    Base("System.MarshalByRefObject", "System.Object", null),
    Base("BaseCollection", "System.MarshalByRefObject", null),
    Base("DataGridViewElement", "System.Object", null),
    Base("DataGridViewBand", "DataGridViewElement", null) with {
      Properties = [
        SameWith("ContextMenuStrip", "A row's is kept with the row item and starts the grid's RowContextMenuStripNeeded; a column's opens over its cells when no cell or row gives a menu."),
        SameWith("Frozen", "A frozen row freezes every row above it; frozen rows are counted in display order."),
        SameWith("ReadOnly", "Kept with the row item; a read-only grid reads true for every row, as in WinForms."),
        Enum("Resizable") with { Note = "Kept with the row item; NotSet follows the grid's AllowUserToResizeRows." },
        SameWith("Visible", "Kept with the row item, so it follows the item through sorting."),
        SameWith("Tag", "Kept with the row item, so it follows the item through sorting."),
      ],
    },
    Map("DataGridViewSelectedRowCollection", "BaseCollection", "DataGridViewSelectedRowCollection") with {
      Properties = [..Same("Count")],
    },
    Map("DataGridViewSelectedCellCollection", "BaseCollection", "DataGridViewSelectedCellCollection") with {
      Properties = [..Same("Count")],
    },
    Map("DataGridViewSelectedColumnCollection", "BaseCollection", "DataGridViewSelectedColumnCollection") with {
      Properties = [..Same("Count")],
    },
    Map("DataGridViewColumnCollection", "BaseCollection", "DataGridViewColumnCollection") with {
      Properties = [..Same("Count")],
      Methods = [..Same("Add", "AddRange", "Insert", "Remove", "RemoveAt", "Clear", "Contains", "IndexOf")],
      Events = [..Same("CollectionChanged")],
    },
    Map("DataGridViewRowCollection", "System.Object", "DataGridViewRowCollection") with {
      Properties = [..Same("Count")],
      Methods = [..Same("Add", "Insert", "Remove", "RemoveAt", "Clear", "Contains", "IndexOf")],
      Events = [Drop("CollectionChanged", "RowsAdded and RowsRemoved report the same changes on the grid.")],
    },
    Map("DataGridViewCellCollection", "BaseCollection", "DataGridViewCellCollection") with {
      Properties = [..Same("Count")],
      Events = [Drop("CollectionChanged", "A row's cells follow the grid's columns, whose CollectionChanged reports the change.")],
    },
    Map("DataGridViewRow", "DataGridViewBand", "DataGridViewRow") with {
      Properties = [
        ..Same("Cells", "DataBoundItem", "DataGridView", "Index", "IsNewRow"),
        SameWith("Selected", "Settable in FullRowSelect and RowHeaderSelect; selecting a row in the other modes throws, as in WinForms."),
        SameWith("DefaultCellStyle", "A value kept with the row item: the row level of the style chain, over the grid's RowStyleSelector."),
        SameWith("InheritedStyle", "The row's style, then on an alternating row AlternatingRowsDefaultCellStyle, RowsDefaultCellStyle and the grid's DefaultCellStyle; a member none of them sets is empty, as the theme supplies it."),
        SameWith("ErrorText", "Kept with the row item; it comes before the grid's RowErrorTextSelector."),
        SameWith("HeaderCell", "A view over the row: its Value, kept with the row item, paints in the row header; one assigned whole hands its settings over."),
        SameWith("Height", "Kept with the row item, at least its MinimumHeight; the row keeps the height the user drags it to."),
        SameWith("MinimumHeight", "Kept with the row item; 4 pixels while unset, where WinForms' default is 3."),
        Drop("DividerHeight", "Rows have no divider of their own; the grid lines separate them.", "0"),
      ],
    },
    // The column types: the rewriter turns `new DataGridViewXxxColumn()` into an unbound DataGridViewColumn of the
    // matching Kind; the members below then carry over (or not) as on any other object.
    Map("DataGridViewColumn", "DataGridViewBand", "DataGridViewColumn") with {
      Note = "One toolkit class covers every column type; DataGridViewColumnKind picks how the cells render and edit. A designer column becomes an unbound column (new DataGridViewColumn(\"\") with its Kind) that shows its cell of an unbound row until its ValueSelector is set.",
      Properties = [
        ..Same("DisplayIndex", "FillWeight", "HeaderText", "MinimumWidth", "Name", "ReadOnly", "Width"),
        SameWith("ContextMenuStrip", "Opened by a right-click on the column's cells when no CellContextMenuStripNeeded or RowContextMenuStripNeeded handler gave a menu."),
        SameWith("ValueType", "The type a text edit converts to; set by hand, as the toolkit does not read it from the bound member."),
        SameWith("Frozen", "Frozen columns form the leading display run and stay put while the rest scroll."),
        SameWith("DefaultCellStyle", "A value: the column level of the style chain."),
        Enum("AutoSizeMode") with { Note = "NotSet and None both follow the grid's AutoSizeColumnsMode; the header and displayed-cell modes measure the visible rows, as AllCells does." },
        Enum("Resizable") with { Note = "NotSet follows the grid's AllowUserToResizeColumns." },
        Enum("SortMode"),
        SameWith("DataPropertyName", "Where the importer knows the grid's item type (a typed BindingSource or list, a DataTable row by column name) it writes the column's compiled ValueSelector, with TextSetter (a string) or ValueSetter and ValueType for edits; otherwise the name resolves through the items' [Bindable] lookup, and the import reports it."),
        SameWith("Visible", "A hidden column takes no space and the current cell leaves it, as in WinForms."),
        SameWith("ToolTipText", "The header's tip, shown while ShowCellToolTips is on; the column's TooltipSelector gives the cells theirs."),
        ..Same("Tag"),
        Drop("DividerWidth", "Columns have no divider of their own; the grid lines separate them.", "0"),
        Drop("CellTemplate", "The grid keeps no cell objects: the column's Kind, which the column type gives, and its selectors stand for the template."),
        SameWith("HeaderCell", "A view over the column: its Value is HeaderText, its ToolTipText the column's; one assigned whole hands its settings over."),
      ],
    },
    Map("DataGridViewTextBoxColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind Text: the cell edits in a TextBox through TextSetter, or ValueSetter with ValueType.",
      Properties = [
        Enum("SortMode") with { Note = "Columns default to NotSortable in the toolkit (WinForms text columns: Automatic); set it to Automatic to keep header-click sorting." },
        SameWith("MaxInputLength", "Caps what the user types into the cell's editor; values code or a selector stores are not cut, as in WinForms."),
      ],
    },
    Map("DataGridViewCheckBoxColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind Check: the cell reads CheckedSelector and writes CheckedSetter.",
      Properties = [
        ..Same("ThreeState"),
        SameWith("TrueValue", "Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row."),
        SameWith("FalseValue", "Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row."),
        SameWith("IndeterminateValue", "Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row."),
        Drop("FlatStyle", "The check box is painted in the platform's own theme."),
      ],
    },
    Map("DataGridViewComboBoxColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind ComboBox: the cell offers the choices of Items or DataSource (or ItemsSelector), shown through ItemDisplaySelector, holds the ItemValueSelector member of the pick and writes it through ValueSetter.",
      Properties = [
        SameWith("DataSource", "A list is read live, an IListSource (a DataTable) through its list, any other sequence when set."),
        SameWith("DisplayMember", ChoiceMemberByName),
        SameWith("ValueMember", ChoiceMemberByName),
        SameWith("Items", "The choices while no DataSource is set."),
        SameWith("AutoComplete", "Typing while the choice popup is open moves to the first choice whose display text starts with the typed text."),
        Enum("DisplayStyle") with { Note = "ComboBox draws as DropDownButton does: the text and the drop-down arrow, in the platform's theme." },
        ..Same("DisplayStyleForCurrentCellOnly", "DropDownWidth", "MaxDropDownItems"),
        SameWith("Sorted", "Sorts the Items choices by their display text; a DataSource or ItemsSelector keeps its order."),
        Drop("FlatStyle", "The cell is painted in the platform's own theme."),
      ],
    },
    Map("DataGridViewButtonColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind Button: the cell paints a push button captioned with its value; a press raises CellContentClick.",
      Properties = [
        ..Same("Text"),
        Rename("UseColumnTextForButtonValue", "UseColumnTextForValue"),
        Drop("FlatStyle", "The button is painted in the platform's own theme."),
      ],
    },
    Map("DataGridViewImageColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind Image: the cell paints its value as an image, else the column's Image, laid out by ImageLayout; a click on it raises CellContentClick.",
      Properties = [
        Convert("Image", WinFormsConversion.Image),
        new("Icon", WinFormsMemberKind.Convert, "Image", WinFormsConversion.Image, "Icons are images too: the column's Image shows in the cells without a value."),
        Drop("ValuesAreIcons", "Icons and images are both IImage values, so the cells need not be told which."),
        Enum("ImageLayout"),
        SameWith("Description", "Names the cells' image for assistive technology."),
      ],
    },
    Map("DataGridViewLinkColumn", "DataGridViewColumn", "DataGridViewColumn") with {
      Note = "Kind Link: the cell paints its value as a link; a click raises CellContentClick.",
      Properties = [
        ..Same("Text"),
        Rename("UseColumnTextForLinkValue", "UseColumnTextForValue"),
        Drop("LinkColor", "Links take the theme's link colour."),
        Drop("ActiveLinkColor", "Links take the theme's link colour."),
        Drop("VisitedLinkColor", "Links take the theme's link colour."),
        Drop("LinkBehavior", "Links are painted the platform's way."),
        Drop("TrackVisitedState", "Links keep no visited state."),
      ],
    },
    Map("DataGridViewCell", "DataGridViewElement", "DataGridViewCell") with {
      Properties = [
        ..Same("ColumnIndex", "DataGridView", "FormattedValue", "OwningColumn", "OwningRow", "RowIndex"),
        SameWith("Value", "Stored through the column's ValueSetter, else its TextSetter, else into an unbound object[] row; a column with none of them throws NotSupportedException."),
        SameWith("Style", "A value kept with the row item and the column, at the top of the style chain over the column's CellStyleSelector; assign a whole style to change it."),
        SameWith("InheritedStyle", "The cell's style, the row's, on an alternating row AlternatingRowsDefaultCellStyle, RowsDefaultCellStyle, the column's and the grid's DefaultCellStyle; a member none of them sets is empty, as the theme supplies it."),
        SameWith("Tag", "Kept with the row item and the column, so it follows the item through sorting."),
        SameWith("ContextMenuStrip", "Kept with the row item and the column; it starts the grid's CellContextMenuStripNeeded."),
        SameWith("ErrorText", "Kept with the row item and the column; it comes before the column's ErrorTextSelector."),
        SameWith("ToolTipText", "Kept with the row item and the column; it comes before the column's TooltipSelector."),
        SameWith("ReadOnly", "Setting it sets the cell's own; reading it also reads true in a read-only grid, column or row, as in WinForms."),
      ],
    },
    // Not components: the header cells DataGridViewColumn.HeaderCell and DataGridViewRow.HeaderCell hand out, views over
    // the column and the row (#715). They are not grid cells in NativeForms, so they list what they keep themselves.
    Base("DataGridViewHeaderCell", "DataGridViewCell", null) with {
      Properties = [
        ..Same("ColumnIndex", "DataGridView", "FormattedValue", "OwningColumn", "OwningRow", "RowIndex", "Tag", "ToolTipText"),
        SameWith("ContextMenuStrip", "A right-click on the header starts CellContextMenuStripNeeded from it; the column's or row's menu, then the grid's, follow."),
        SameWith("ReadOnly", "Always true; setting it throws InvalidOperationException."),
        Drop("ValueType", "A header holds its caption as is; nothing converts to a value type."),
      ],
    },
    Map("DataGridViewColumnHeaderCell", "DataGridViewHeaderCell", "DataGridViewColumnHeaderCell") with {
      Properties = [
        SameWith("Value", "The column's HeaderText."),
        SameWith("Style", "The header's own, over the grid's ColumnHeaderDefaultCellStyle; a value, so assign a changed copy."),
        SameWith("InheritedStyle", "The header's own style, then the grid's ColumnHeaderDefaultCellStyle and DefaultCellStyle."),
        Enum("SortGlyphDirection") with { Note = "Follows the grid's sort unless code sets it; the next sort clears what code set." },
        Drop("ErrorText", "A column header shows no error glyph."),
      ],
    },
    Map("DataGridViewRowHeaderCell", "DataGridViewHeaderCell", "DataGridViewRowHeaderCell") with {
      Properties = [
        SameWith("ErrorText", "The row's ErrorText."),
        SameWith("Value", "Kept with the row item and painted as text beside the current-row marker."),
        SameWith("ToolTipText", "Shown while ShowCellToolTips is on; the row's error text comes first while ShowRowErrors is on."),
        SameWith("Style", "The header's own, over the grid's RowHeaderDefaultCellStyle; a value, so assign a changed copy."),
        SameWith("InheritedStyle", "The header's own style, then the grid's RowHeaderDefaultCellStyle and DefaultCellStyle."),
      ],
    },
    // Not a component: the value the style properties above take. A value type in NativeForms, so the importer
    // turns the designer's style locals into object initializers and `x.Style.Member = v` into `with` copies.
    Map("DataGridViewCellStyle", "System.Object", "DataGridViewCellStyle") with {
      Properties = [
        ..Same("BackColor", "ForeColor", "Format", "FormatProvider", "NullValue", "Padding", "SelectionBackColor", "SelectionForeColor", "Tag"),
        Enum("Alignment"),
        Convert("Font", WinFormsConversion.Font),
        Enum("WrapMode"),
        SameWith("DataSourceNullValue", "Stored by an edit parsed to the column's ValueType that leaves the cell showing NullValue; unset, a reference-type member gets null and any other DBNull."),
      ],
      Methods = [
        Translate("ApplyStyle", new() { Call = "{target} = ({0}).InheritFrom({target});" },
          "The style takes every member the other one sets; the changed value is written back to the property, or to every property a local was read from or given to, as WinForms' shared style would change there. A field or parameter it cannot write back is reported."),
        Translate("Clone", new() { Call = "_ = ({target});" }, "Reading a value copies it; new DataGridViewCellStyle(other) becomes (other), or (other) with { … } with an initializer."),
      ],
    },
    Map("PropertyGrid", "ContainerControl", "PropertyGrid") with {
      Properties = [
        ..Same("CanShowVisualStyleGlyphs", "CategoryForeColor", "CategorySplitterColor", "CommandsActiveLinkColor", "CommandsBackColor", "CommandsBorderColor", "CommandsDisabledLinkColor", "CommandsForeColor", "CommandsLinkColor", "CommandsVisibleIfAvailable", "DisabledItemForeColor", "HelpBackColor", "HelpBorderColor", "HelpForeColor", "HelpVisible", "LargeButtons", "LineColor", "SelectedItemWithFocusBackColor", "SelectedItemWithFocusForeColor", "ViewBackColor", "ViewBorderColor", "ViewForeColor"),
        Convert("PropertySort", WinFormsConversion.Enum, "NativeForms groups by category in the order the rows are added unless sorted; WinForms' default sorts by category and name.")
          .DefaultDiffers(Forms + "PropertySort.CategorizedAlphabetical"),
        SameWith("SelectedObject", "The object describes itself through IGridEditable instead of reflection: the importer marks each class of the project assigned to it [GridEditable] (and partial), and the class of each of its properties with an ExpandableObjectConverter, so the source generator writes its rows, and reports any other object."),
        SameWith("ToolbarVisible", "NativeForms hides the toolbar unless asked; WinForms shows it by default, and its designer writes nothing for it.").DefaultDiffers("true"),
        Drop("UseCompatibleTextRendering", TextRendering, "false"),
        ..NoScrolling("a property grid").Where(static m => m.Source != "Scroll"),
        ..NoContainer("a property grid"),
      ],
      Events = [
        ..Same("PropertySortChanged", "PropertyValueChanged", "SelectedObjectsChanged"),
        new("SelectedGridItemChanged", WinFormsMemberKind.Rename, "SelectedRowChanged", WinFormsConversion.EventArgs,
          "The handler takes SelectedRowChangedEventArgs: OldSelection and NewSelection are rows, whose Label is Name and whose value is Get().", Args: "SelectedRowChangedEventArgs"),
        Drop("PropertyTabChanged", "A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over."),
        ..NoScrolling("a property grid").Where(static m => m.Source == "Scroll"),
        ..NoContainer("a property grid", events: true),
      ],
      Methods = [
        ..NoContainer("a property grid", methods: true),
        ..NoScrollingMethods("a property grid"),
      ],
    },
    Map("WebBrowser", "WebBrowserBase", "WebView") with {
      Note = "WebView hosts the platform's browser engine instead of Internet Explorer.",
      Properties = [
        ..Same("AllowNavigation", "IsBusy", "ScrollBarsEnabled", "StatusText"),
        SameWith("ObjectForScripting", "A [ComVisible(true)] class is marked [ScriptObject] and partial, so pages reach its public methods through window.external without COM; each call returns a promise to the page."),
        Compat("EncryptionLevel", "Bit128 for an https document, Insecure for any other, Unknown without one."),
        Compat("IsOffline", "Always false: the engines have no offline mode."),
        Compat("ReadyState", "Uninitialized, Loading or Complete; the engines do not report Loaded and Interactive."),
        Rename("AllowWebBrowserDrop", "AllowExternalDrop"),
        Compat("Document", "The page's DOM through scripts the call waits for; its events arrive after the page's own handlers ran."),
        Compat("DocumentStream", "The markup as UTF-8; setting it shows the stream's text."),
        Compat("DocumentText", "Reading it asks the page for its markup and waits; setting it shows the HTML."),
        Compat("DocumentType", "HTML Document for an HTML page, else its media type."),
        Rename("IsWebBrowserContextMenuEnabled", "ContextMenuEnabled"),
        Translate("ScriptErrorsSuppressed", new() { Set = "{target}.ScriptDialogsEnabled = !{value};", Get = "!{target}.ScriptDialogsEnabled" },
          "As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines."),
        Convert("Url", WinFormsConversion.Uri),
        Compat("Version", "The engine's version (WebView2, WebKitGTK or WebKit), not Internet Explorer's."),
        Rename("WebBrowserShortcutsEnabled", "ShortcutsEnabled"),
      ],
      Events = [
        ..Same("CanGoBackChanged", "CanGoForwardChanged", "StatusTextChanged"),
        Handler("DocumentCompleted", "WebViewNavigatedEventArgs", "The address is a string; raised for the top-level document only, not for each frame."),
        new("EncryptionLevelChanged", WinFormsMemberKind.Rename, "Navigated", WinFormsConversion.EventArgs,
          "Raised after every top-level navigation, which is when the level can change; read EncryptionLevel.", Args: "WebViewNavigatedEventArgs"),
        new("FileDownload", WinFormsMemberKind.Rename, "DownloadStarting", WinFormsConversion.EventArgs,
          "The arguments carry the address and file name, and Cancel refuses the download.", Args: "WebViewDownloadStartingEventArgs"),
        Handler("Navigated", "WebViewNavigatedEventArgs", "The address is a string."),
        Handler("Navigating", "WebViewNavigatingEventArgs", "The address is a string."),
        Handler("NewWindow", "WebViewNewWindowEventArgs", "The arguments also carry the address; a request nobody cancels loads in the same view instead of a new window."),
        Handler("ProgressChanged", "WebViewProgressChangedEventArgs", "Out of 100; WebView2 reports only the start and the end of a load."),
      ],
      Methods = [
        Compat("GoHome", "Loads WebBrowserCompat.HomePage: Internet Explorer's start page on Windows unless set, else a blank page."),
        Compat("GoSearch", "Loads WebBrowserCompat.SearchPage: Internet Explorer's search page on Windows unless set, else a blank page."),
        Compat("Navigate", "A new window is a form of its own with a WebView; a frame name the page has no frame of opens one too."),
        Translate("Refresh", new() { Call = "{target}.Reload();" }, "Reloads the page; the refresh options are not passed."),
        Compat("ShowPageSetupDialog", "Opens the engine's print UI, which holds the page settings."),
        Compat("ShowPrintDialog", "Opens the engine's print UI."),
        Compat("ShowPrintPreviewDialog", "Opens the engine's print UI, which previews the pages."),
        Compat("ShowPropertiesDialog", "A message box with the title, address, protocol and connection."),
        Compat("ShowSaveAsDialog", "Saves the markup (or, as a text file, the text) where the user chooses."),
      ],
    },

    // The HTML document of a WebBrowser: the compatibility package reaches the page's DOM through scripts.
    Map("HtmlDocument", "System.Object", CompatNamespace + ".HtmlDocument") with {
      Note = HtmlDom,
      Properties = [..Compats("ActiveElement", "ActiveLinkColor", "All", "BackColor", "Body", "Cookie", "DefaultEncoding", "Domain", "Encoding", "Focused", "ForeColor", "Forms", "Images", "LinkColor", "Links", "RightToLeft", "Title", "Url", "VisitedLinkColor", "Window")],
      Events = [
        ..Compats("Click", "ContextMenuShowing", "Focusing", "LosingFocus", "MouseDown", "MouseLeave", "MouseMove", "MouseOver", "MouseUp"),
        Compat("Stop", "Never raised: Internet Explorer's onstop (the user pressed Stop) has no counterpart in the engines' documents."),
      ],
    },
    Map("HtmlElement", "System.Object", CompatNamespace + ".HtmlElement") with {
      Note = HtmlDom,
      Properties = [..Compats("All", "CanHaveChildren", "Children", "ClientRectangle", "Document", "Enabled", "FirstChild", "Id", "InnerHtml", "InnerText", "Name", "NextSibling", "OffsetParent", "OffsetRectangle", "OuterHtml", "OuterText", "Parent", "ScrollLeft", "ScrollRectangle", "ScrollTop", "Style", "TabIndex", "TagName")],
      Events = [..Compats("Click", "DoubleClick", "Drag", "DragEnd", "DragLeave", "DragOver", "Focusing", "GotFocus", "KeyDown", "KeyPress", "KeyUp", "LosingFocus", "LostFocus", "MouseDown", "MouseEnter", "MouseLeave", "MouseMove", "MouseOver", "MouseUp")],
    },
    Map("HtmlElementCollection", "System.Object", CompatNamespace + ".HtmlElementCollection") with {
      Note = "A snapshot of the elements, taken when it was asked for.",
      Properties = [..Compats("Count")],
    },
    Map("HtmlElementErrorEventArgs", "System.EventArgs", CompatNamespace + ".HtmlElementErrorEventArgs") with {
      Note = "The error has already reached the page's console, so Handled does not suppress it.",
      Properties = [..Compats("Description", "Handled", "LineNumber", "Url")],
    },
    Map("HtmlElementEventArgs", "System.EventArgs", CompatNamespace + ".HtmlElementEventArgs") with {
      Note = "The page's handlers already ran, so ReturnValue and BubbleEvent neither cancel nor stop the event.",
      Properties = [..Compats("AltKeyPressed", "BubbleEvent", "ClientMousePosition", "CtrlKeyPressed", "EventType", "FromElement", "KeyPressedCode", "MouseButtonsPressed", "MousePosition", "OffsetMousePosition", "ReturnValue", "ShiftKeyPressed", "ToElement")],
    },
    Map("HtmlHistory", "System.Object", CompatNamespace + ".HtmlHistory") with {
      Properties = [..Compats("Length")],
    },
    Map("HtmlWindow", "System.Object", CompatNamespace + ".HtmlWindow") with {
      Note = HtmlDom,
      Properties = [..Compats("Document", "Frames", "History", "IsClosed", "Name", "Opener", "Parent", "Position", "Size", "StatusBarText", "Url", "WindowFrameElement")],
      Events = [..Compats("Error", "GotFocus", "Load", "LostFocus", "Resize", "Scroll", "Unload")],
    },
    Map("HtmlWindowCollection", "System.Object", CompatNamespace + ".HtmlWindowCollection") with {
      Note = "A snapshot of the frames, taken when it was asked for.",
      Properties = [..Compats("Count")],
    },

    // Menus and tool strips.
    Map("ToolStrip", "ScrollableControl", "ToolStrip") with {
      Note = "MenuStrip and StatusStrip derive from ToolStripBase, as ToolStrip does, rather than from ToolStrip; the strip members below carry over to all three.",
      Properties = [
        ..NoScrolling("a tool strip").Where(static m => m.Source != "Scroll"),
        ..Same("AllowItemReorder", "AllowMerge", "AutoSize", "CanOverflow", "GripMargin", "ImageScalingSize", "ShowItemToolTips", "Stretch"),
        ..Same("ImageList"),
        Enum("GripStyle").DefaultDiffers(Forms + "ToolStripGripStyle.Visible"),
        Enum("LayoutStyle"),
        Enum("RenderMode"),
        Enum("TextDirection"),
        Drop("AllowClickThrough", "NativeForms strips always act on the click that activates their window, which is what AllowClickThrough = true asks for; the designer writes it only then.", "true"),
        Enum("Dock").DefaultDiffers(Forms + "DockStyle.Top"),
        Plain("Padding").DefaultDiffers("new System.Windows.Forms.Padding(0, 0, 1, 0)"),
      ],
      Events = [
        ..NoScrolling("a tool strip").Where(static m => m.Source == "Scroll"),
        ..Same("AutoSizeChanged", "BeginDrag", "EndDrag", "ItemAdded", "ItemClicked", "ItemRemoved", "LayoutCompleted", "LayoutStyleChanged", "PaintGrip", "RendererChanged"),
      ],
      Methods = [
        ..Same("Items.Add", "Items.AddRange"),
        ..NoScrollingMethods("a tool strip"),
      ],
    },
    // Tool strips docked into edge panels, in rows, moved by their grips (#349).
    Map("ToolStripContainer", "ContainerControl", "ToolStripContainer") with {
      Note = "The edge panels and the content panel are made with the container; the designer's ContentPanel.Controls.Add and TopToolStripPanel.Controls.Add go to them.",
      Properties = [
        ..Same("BottomToolStripPanel", "ContentPanel", "LeftToolStripPanel", "RightToolStripPanel", "TopToolStripPanel"),
        ..Same("BottomToolStripPanelVisible", "LeftToolStripPanelVisible", "RightToolStripPanelVisible", "TopToolStripPanelVisible"),
        ..NoContainer("a tool strip container", reason: StripPanelsNoContainer),
      ],
      Events = [
        ..NoContainer("a tool strip container", events: true, reason: StripPanelsNoContainer),
      ],
      Methods = [
        ..NoContainer("a tool strip container", methods: true, reason: StripPanelsNoContainer),
      ],
    },
    Map("ToolStripContentPanel", "Panel", "ToolStripContentPanel") with {
      Properties = [
        ..Same("Renderer"),
        Enum("RenderMode"),
      ],
      Events = [
        ..Same("Load", "RendererChanged"),
      ],
    },
    Map("ToolStripPanel", "ContainerControl", "ToolStripPanel") with {
      Properties = [
        ..Same("AutoSize", "Locked", "Renderer", "RowMargin", "Rows"),
        Enum("Orientation"),
        Enum("RenderMode"),
        ..NoContainer("a tool strip panel", reason: StripPanelsNoContainer),
      ],
      Events = [
        ..Same("AutoSizeChanged", "RendererChanged"),
        ..NoContainer("a tool strip panel", events: true, reason: StripPanelsNoContainer),
      ],
      Methods = [
        ..Same("BeginInit", "EndInit", "Join", "PointToRow"),
        ..NoContainer("a tool strip panel", methods: true, reason: StripPanelsNoContainer),
      ],
    },
    Map("ToolStripPanelRow", Component, "ToolStripPanelRow") with {
      Properties = [
        ..Same("Bounds", "Controls", "DisplayRectangle", "Margin", "Padding", "ToolStripPanel"),
        Enum("Orientation"),
      ],
      Methods = [
        ..Same("CanMove"),
      ],
    },
    Base("System.Windows.Forms.Layout.ArrangedElementCollection", "System.Object", null),
    Map("ToolStripItemCollection", "System.Windows.Forms.Layout.ArrangedElementCollection", "ToolStripItemCollection") with {
      Properties = [..Same("Count")],
      Methods = [..Same("Add", "AddRange", "Insert", "Remove", "RemoveAt", "RemoveByKey", "Clear", "Contains", "ContainsKey", "IndexOf", "IndexOfKey", "Find", "CopyTo")],
    },
    Map("MenuStrip", "ToolStrip", "MenuStrip") with {
      Properties = [
        ..Same("MdiWindowListItem"),
        Enum("GripStyle"),
        Plain("Padding").DefaultDiffers("new System.Windows.Forms.Padding(6, 2, 0, 2)"),
      ],
      Events = [
        ..Same("MenuActivate", "MenuDeactivate"),
      ],
    },
    Map("StatusStrip", "ToolStrip", "StatusStrip") with {
      Properties = [
        ..Same("SizingGrip"),
        Enum("GripStyle"),
        Enum("Dock").DefaultDiffers(Forms + "DockStyle.Bottom"),
        Plain("Padding").DefaultDiffers("new System.Windows.Forms.Padding(1, 0, 14, 0)"),
      ],
    },
    Map("ContextMenuStrip", "ToolStripDropDownMenu", "ContextMenuStrip") with {
      Note = "NativeForms' ContextMenuStrip is a component, not a control: the ToolStripDropDown members carry over, the ones it inherits from a control do not beyond its colours, font, size and renderer.",
    },
    Map("ToolStripButton", "ToolStripItem", "ToolStripButton") with {
      Properties = [
        ..Same("Checked", "CheckOnClick"),
        Enum("CheckState"),
      ],
      Events = [
        ..Same("CheckedChanged", "CheckStateChanged"),
      ],
    },
    Map("ToolStripMenuItem", "ToolStripDropDownItem", "ToolStripMenuItem") with {
      Properties = [
        ..Same("Checked", "CheckOnClick", "ShortcutKeyDisplayString", "ShowShortcutKeys"),
        Enum("CheckState"),
        Enum("ShortcutKeys"),
      ],
      Events = [
        ..Same("CheckedChanged", "CheckStateChanged"),
      ],
    },
    Map("ToolStripDropDownButton", "ToolStripDropDownItem", "ToolStripDropDownButton") with {
      Properties = [
        ..Same("ShowDropDownArrow"),
      ],
    },
    Map("ToolStripSplitButton", "ToolStripDropDownItem", "ToolStripSplitButton") with {
      Properties = [
        ..Same("DropDownButtonWidth"),
      ],
      Events = [
        ..Same("ButtonClick", "ButtonDoubleClick", "DefaultItemChanged"),
      ],
    },
    Map("ToolStripSeparator", "ToolStripItem", "ToolStripSeparator"),
    Map("ToolStripLabel", "ToolStripItem", "ToolStripLabel") with {
      Properties = [
        ..Same("ActiveLinkColor", "IsLink", "LinkColor", "LinkVisited", "VisitedLinkColor"),
        Enum("LinkBehavior"),
      ],
    },
    Map("ToolStripStatusLabel", "ToolStripLabel", "ToolStripStatusLabel") with {
      Properties = [
        ..Same("Spring"),
        Enum("BorderSides"),
        Enum("BorderStyle"),
        Enum("LiveSetting"),
      ],
    },
    Map("ToolStripComboBox", "ToolStripControlHost", "ToolStripComboBox") with {
      Properties = [
        ..Same("DropDownHeight", "DropDownWidth", "IntegralHeight", "MaxDropDownItems", "MaxLength", "Sorted"),
        Enum("AutoCompleteMode"),
        Enum("AutoCompleteSource"),
        Enum("DropDownStyle"),
        Enum("FlatStyle"),
      ],
      Events = [
        ..Same("DropDown", "DropDownClosed", "DropDownStyleChanged", "SelectedIndexChanged", "TextChanged", "TextUpdate"),
      ],
      Methods = [
        ..Same("AutoCompleteCustomSource.Add", "AutoCompleteCustomSource.AddRange", "Items.Add", "Items.AddRange"),
      ],
    },
    Map("ToolStripTextBox", "ToolStripControlHost", "ToolStripTextBox") with {
      Properties = [
        ..Same("AcceptsReturn", "AcceptsTab", "HideSelection", "MaxLength", "Multiline", "ReadOnly", "ShortcutsEnabled"),
        Enum("AutoCompleteMode"),
        Enum("AutoCompleteSource"),
        Enum("BorderStyle"),
        Enum("CharacterCasing"),
        Enum("TextBoxTextAlign"),
        Translate("Lines", new() {
          Set = "{target}.Text = string.Join(global::System.Environment.NewLine, {value});",
          Get = "({target}.Text.Length == 0 ? global::System.Array.Empty<string>() : {target}.Text.ReplaceLineEndings(\"\\n\").Split('\\n'))",
        }, "The lines are the text split at its line breaks, and joined with Environment.NewLine, as in WinForms."),
      ],
      Events = [
        ..Same("AcceptsTabChanged", "BorderStyleChanged", "HideSelectionChanged", "ModifiedChanged", "MultilineChanged", "ReadOnlyChanged", "TextBoxTextAlignChanged", "TextChanged"),
      ],
      Methods = [
        ..Same("AutoCompleteCustomSource.Add", "AutoCompleteCustomSource.AddRange"),
      ],
    },
    Map("ToolStripProgressBar", "ToolStripControlHost", "ToolStripProgressBarItem") with {
      Properties = [
        ..Same("MarqueeAnimationSpeed", "Maximum", "Minimum", "Step", "Value"),
        Enum("Style"),
        Drop("CausesValidation", "A progress bar takes no focus and holds no input, so there is nothing to validate."),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..HostedControlEvents().Select(static e => Drop(e.Source, "A progress bar takes no focus or keys; WinForms hides the event too.")),
        ..Same("RightToLeftLayoutChanged"),
      ],
    },

    // Components.
    Map("Timer", Component, "Timer") with {
      Properties = [
        ..Same("Enabled", "Interval", "Tag"),
      ],
      Events = [
        ..Same("Tick"),
      ],
    },
    Map("ToolTip", Component, "ToolTip") with {
      Properties = [
        Rename("Active", "Enabled", "The toolkit's own Active reads whether a tip is up."),
        ..Same("AutoPopDelay", "AutomaticDelay", "BackColor", "ForeColor", "InitialDelay", "IsBalloon", "OwnerDraw", "ReshowDelay", "StripAmpersands", "Tag", "ToolTipTitle", "UseAnimation", "UseFading"),
        Enum("ToolTipIcon"),
        Drop("ShowAlways", "Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default.", "true"),
      ],
      Events = [
        ..Same("Draw", "Popup"),
      ],
      Methods = [
        ..Same("SetToolTip"),
      ],
    },
    Map("HelpProvider", Component, "HelpProvider") with {
      Properties = [
        ..Same("HelpNamespace", "Tag"),
      ],
      Methods = [
        ..Same("SetHelpKeyword", "SetHelpNavigator", "SetHelpString", "SetShowHelp"),
      ],
    },
    Map("NotifyIcon", Component, "NotifyIcon") with {
      Properties = [
        ..Same("BalloonTipText", "BalloonTipTitle", "ContextMenuStrip", "Tag", "Text", "Visible"),
        Enum("BalloonTipIcon"),
        Convert("Icon", WinFormsConversion.Image),
      ],
      Events = [
        ..Same("BalloonTipClicked", "BalloonTipClosed", "BalloonTipShown", "Click", "DoubleClick"),
        SameWith("MouseDown", "The position is the pointer's on the screen; WinForms passes 0, 0."),
        SameWith("MouseMove", "The position is the pointer's on the screen; WinForms passes 0, 0. The macOS menu bar reports no movement."),
        SameWith("MouseUp", "The position is the pointer's on the screen; WinForms passes 0, 0."),
        Translate("MouseClick", new() { Event = "Click", Args = TrayMouse(1) }, "Raised for the primary button only; the position is 0, 0, as in WinForms."),
        Translate("MouseDoubleClick", new() { Event = "DoubleClick", Args = TrayMouse(2) }, "Raised for the primary button only; the position is 0, 0, as in WinForms."),
      ],
    },
    Map("ErrorProvider", Component, "ErrorProvider") with {
      Properties = [
        ..Same("BlinkRate", "RightToLeft", "Tag"),
        Enum("BlinkStyle"),
        Convert("Icon", WinFormsConversion.Image),
        SameWith("ContainerControl", "The control whose BindingContext finds the currency of DataSource; each icon still goes into the parent of the control it marks."),
        Drop("Site", "The design-time site the WinForms designer hosts the component in; NativeForms components are not sited, and InitializeComponent never sets it."),
        SameWith("DataSource", "The current item's IDataErrorInfo errors show beside the controls bound to it, through ContainerControl's BindingContext."),
        SameWith("DataMember", "The list in DataSource whose current item's errors show."),
      ],
      Events = [
        ..Same("RightToLeftChanged"),
      ],
      Methods = [
        ..Same("SetError", "SetIconAlignment", "SetIconPadding"),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    Map("ImageList", Component, "ImageList") with {
      Properties = [
        ..Same("ImageSize", "Tag", "TransparentColor"),
        Enum("ColorDepth"),
        Translate("ImageStream", new() { Set = "{target}.Clear(); {target}.AddRange({value});", Get = "{target}" },
          "A stream from the .resx becomes one AddPng per image, keyed by Images.SetKeyName; in code the stream is the list itself, and assigning one copies its images."),
      ],
      Methods = [
        Rename("Images.SetKeyName", "SetKeyName"),
      ],
    },
    Map("OpenFileDialog", "FileDialog", "OpenFileDialog") with {
      Properties = [
        ..Same("Multiselect", "ReadOnlyChecked", "SelectReadOnly", "ShowPreview", "ShowReadOnly"),
      ],
    },
    Map("SaveFileDialog", "FileDialog", "SaveFileDialog") with {
      Properties = [
        ..Same("CheckWriteAccess", "CreatePrompt", "ExpandedMode", "OverwritePrompt"),
      ],
    },
    Map("FolderBrowserDialog", "CommonDialog", "FolderBrowserDialog") with {
      Properties = [
        ..Same("AddToRecent", "AutoUpgradeEnabled", "Description", "InitialDirectory", "Multiselect", "OkRequiresInteraction", "RootFolder", "SelectedPath", "ShowHiddenFiles", "ShowNewFolderButton", "ShowPinnedPlaces", "UseDescriptionForTitle"),
      ],
    },
    Map("ColorDialog", "CommonDialog", "ColorDialog") with {
      Properties = [
        ..Same("AllowFullOpen", "AnyColor", "Color", "FullOpen", "ShowHelp", "SolidColorOnly"),
      ],
    },
    Map("ThreadExceptionDialog", "Form", "ThreadExceptionDialog") with {
      Note = "Created in code around the exception, never designed; Application.OnThreadException shows it when nobody handles Application.ThreadException (#609).",
    },
    Map("FontDialog", "CommonDialog", "FontDialog") with {
      Properties = [
        ..Same("AllowScriptChange", "AllowSimulations", "AllowVectorFonts", "AllowVerticalFonts", "Color", "FixedPitchOnly", "FontMustExist", "MaxSize", "MinSize", "ScriptsOnly", "ShowApply", "ShowColor", "ShowEffects", "ShowHelp"),
        Convert("Font", WinFormsConversion.Font),
      ],
      Events = [
        ..Same("Apply"),
      ],
    },

    // Removed from .NET (Core 3.1 and later); converted onto the tool strips and DataGridView (#468, WinFormsLegacy).
    Map("MainMenu", "Menu", "MenuStrip") with {
      Note = "Form.Menu docks it at the top of the form (see Form.Menu).",
      Properties = [
        Enum("RightToLeft"),
      ],
      Events = [
        Rename("Collapse", "MenuDeactivate"),
      ],
      Methods = [
        Rename("MenuItems.Add", "Items.Add"),
        Rename("MenuItems.AddRange", "Items.AddRange"),
        Rename("GetForm", "FindForm", "The form the strip is on, which is the form whose Menu it was."),
        Compat("CloneMenu", "A copy with copies of the items; clicking a copied item clicks the original, so its Click handlers run with the original as sender."),
      ],
    },
    Map("ContextMenu", "Menu", "ContextMenuStrip") with {
      Note = "Control.ContextMenu becomes Control.ContextMenuStrip.",
      Properties = [
        Enum("RightToLeft"),
      ],
      Events = [
        RenameHandler("Popup", "Opening", "CancelEventArgs", "The handler can also cancel the menu through e.Cancel."),
        RenameHandler("Collapse", "Closed", "ToolStripDropDownClosedEventArgs", "The handler also gets the close reason."),
      ],
      Methods = [
        Rename("MenuItems.Add", "Items.Add"),
        Rename("MenuItems.AddRange", "Items.AddRange"),
        ..Same("Show"),
      ],
    },
    Map("MenuItem", "Menu", "ToolStripMenuItem") with {
      Note = "An item whose Text is \"-\" becomes a ToolStripSeparator; new MenuItem(text, onClick[, shortcut]) and new MenuItem(text, items) become the ToolStripMenuItem constructors, and the one with merge settings and handlers an item the compatibility package sets up.",
      Properties = [
        ..Same("Checked", "Enabled", "Text", "Visible"),
        new("Shortcut", WinFormsMemberKind.Convert, "ShortcutKeys", WinFormsConversion.Shortcut),
        Rename("ShowShortcut", "ShowShortcutKeys"),
        Translate("RadioCheck", new() {
          Set = "{target}.CheckedGroup = {value} ? \"RadioCheck\" : null;",
          Get = "({target}.CheckedGroup != null)",
        }, "The item shows a bullet in a CheckedGroup. In InitializeComponent each run of radio items between separators is a group of its own; checking one unchecks the others, which WinForms left to the handler."),
        Restructure("Index", "Left out: the order of MenuItems.AddRange gives the position."),
        Compat("DefaultItem", "Shown in the bold menu font (ToolStripItem.Font); Windows also runs the default item on a double click of its parent, which the toolkit does not."),
        Compat("MdiList", "The item is its menu strip's MdiWindowListItem; in InitializeComponent the menu strip's MdiWindowListItem is set to it."),
        Compat("Mnemonic", "The uppercase letter after the & in Text, or '\\0'."),
        RenameEnum("MergeType", "MergeAction"),
        Rename("MergeOrder", "MergeIndex", "The order is the index the item is merged at, which keeps the order of items whose orders count up from 0."),
        Translate("Parent", new() { Get = "((object){target}.OwnerItem ?? {target}.Owner)" }, "The item's owner item, or the strip it is on; read as object, as the successors share no base."),
        ..Same("BarBreak", "Break", "OwnerDraw"),
      ],
      Events = [
        ..Same("Click"),
        Rename("Popup", "DropDownOpening"),
        Rename("Select", "Highlighted"),
        ..Same("DrawItem", "MeasureItem"),
      ],
      Methods = [
        Rename("MenuItems.Add", "DropDownItems.Add"),
        Rename("MenuItems.AddRange", "DropDownItems.AddRange"),
        ..Same("PerformClick"),
        Compat("CloneMenu", "A copy with copies of the items; clicking a copied item clicks the original, so its Click handlers run with the original as sender."),
        Rename("PerformSelect", "PerformHighlight"),
      ],
    },
    Map("ToolBar", "Control", "ToolStrip") with {
      Note = "Docked at the top unless it sets Dock, as a ToolBar is.",
      Properties = [
        Compat("Appearance", "Kept for code that reads it; every NativeForms tool strip draws its buttons flat, in the theme, which is what Flat asks for. In InitializeComponent it is left out."),
        Drop("AutoSize", "A NativeForms tool strip is as tall as its items."),
        Drop("Divider", "NativeForms draws no line above a tool strip, which is what Divider = false asks for; the designer does not write the default."),
        Compat("TextAlign", "Each button's TextImageRelation: Underneath, the default, puts the text under the image, Right beside it. In InitializeComponent a button with an image and text gets ImageAboveText unless the bar says Right."),
        Drop("Wrappable", "Items that do not fit go to the overflow button; with Wrappable = false WinForms cuts them off."),
        Enum("BorderStyle"),
        Compat("ButtonSize", "Every button but the separators gets that fixed size (AutoSize off); in InitializeComponent each button's Size is set."),
        Rename("Buttons", "Items", "The buttons are the strip's items."),
        Translate("ImageSize", new() { Get = "{target}.ImageScalingSize" }, "The size the strip draws the button images at."),
        Restructure("DropDownArrows", "A drop-down button becomes a ToolStripSplitButton with an arrow of its own, or without arrows a ToolStripDropDownButton that opens on a click."),
        Restructure("ImageList", "Each button gets the list as its ToolStripItem.ImageList."),
        Restructure("ShowToolTips", "Without it the buttons' ToolTipText is left out, as WinForms shows none."),
      ],
      Events = [
        ..Same("AutoSizeChanged"),
        Restructure("ButtonClick", "Each button gets a Click handler of its own: its branch of the if or switch on e.Button, or an adapter that calls the original handler with the button as e.ClickedItem."),
        Restructure("ButtonDropDown", "Each drop-down button's DropDownOpening calls the handler with the button as e.ClickedItem."),
      ],
      Methods = [
        Rename("Buttons.Add", "Items.Add"),
        Rename("Buttons.AddRange", "Items.AddRange"),
      ],
    },
    Map("ToolBarButton", Component, "ToolStripButton") with {
      Note = "Style picks the item: PushButton a ToolStripButton, ToggleButton one that checks on click, Separator a ToolStripSeparator, DropDownButton a ToolStripSplitButton or ToolStripDropDownButton (ToolBar.DropDownArrows).",
      Properties = [
        ..Same("Enabled", "ImageIndex", "ImageKey", "Tag", "Text", "ToolTipText", "Visible"),
        Rename("Pushed", "Checked"),
        Translate("PartialPush", new() {
          Set = "{target}.CheckState = {value} ? global::Hawkynt.NativeForms.CheckState.Indeterminate : {target}.CheckState == global::Hawkynt.NativeForms.CheckState.Indeterminate ? global::Hawkynt.NativeForms.CheckState.Unchecked : {target}.CheckState;",
          Get = "({target}.CheckState == global::Hawkynt.NativeForms.CheckState.Indeterminate)",
        }, "Shown as the mixed check state."),
        Translate("Style", new() {
          Set = $"if ((object){{target}} is global::Hawkynt.NativeForms.ToolStripButton) ((global::Hawkynt.NativeForms.ToolStripButton)(object){{target}}).CheckOnClick = {{value}} == {BarStyle}.ToggleButton;",
          Get = $"((object){{target}} is global::Hawkynt.NativeForms.ToolStripSeparator ? {BarStyle}.Separator : (object){{target}} is global::Hawkynt.NativeForms.ToolStripDropDownItem ? {BarStyle}.DropDownButton : ((object){{target}} as global::Hawkynt.NativeForms.ToolStripButton)?.CheckOnClick == true ? {BarStyle}.ToggleButton : {BarStyle}.PushButton)",
        }, "In InitializeComponent it picks the item type, ToggleButton with CheckOnClick; in code it reads the item's kind back and switches a button between PushButton and ToggleButton, as the item type cannot change."),
        Translate("Rectangle", new() { Get = "{target}.Bounds" }, "The button's bounds on the strip."),
        Translate("Parent", new() { Get = "({target}.Owner as global::Hawkynt.NativeForms.ToolStrip)" }, "The tool strip the item is on."),
        Restructure("DropDownMenu", "The drop-down item's DropDown."),
        Drop("Name", "NativeForms tool strip items have no Name; the field identifies the item."),
      ],
    },
    Map("StatusBar", "Control", "StatusStrip") with {
      Note = "Docked at the bottom unless it sets Dock, as a StatusBar is.",
      Properties = [
        ..Same("SizingGrip"),
        Compat("ShowPanels", "The bar shows its Text while it is false, as a new StatusBar does, and its panels are hidden; in InitializeComponent the Text goes to a spring ToolStripStatusLabel of its own, named after the bar with Text appended."),
        Rename("Panels", "Items", "The panels are the strip's status labels."),
      ],
      Events = [
        Translate("PanelClick", new() { Event = "ItemClicked" }, "In InitializeComponent each panel's Click calls the handler. It gets the panel as e.ClickedItem. The strip raises it for one click of the left button, which is what e.Button and e.Clicks read as. Where the project reads the button, the clicks or the position, the handlers keep StatusBarPanelClickEventArgs and run for every button through StatusBarCompat.AddPanelClick."),
        RenameHandler("DrawItem", "DrawItem", "StatusStripDrawItemEventArgs", "e.Panel is the label to draw."),
      ],
      Methods = [
        Rename("Panels.Add", "Items.Add"),
        Rename("Panels.AddRange", "Items.AddRange"),
      ],
    },
    Map("StatusBarPanel", Component, "ToolStripStatusLabel") with {
      Properties = [
        ..Same("Tag", "Text", "ToolTipText"),
        new("Icon", WinFormsMemberKind.Convert, "Image", WinFormsConversion.Image),
        Drop("Name", "NativeForms tool strip items have no Name; the field identifies the item."),
        Translate("AutoSize", new() {
          Set = $"{{target}}.Spring = {{value}} == {StatusSize}.Spring; {{target}}.AutoSize = {{value}} != {StatusSize}.None;",
          Get = $"({{target}}.Spring ? {StatusSize}.Spring : {{target}}.AutoSize ? {StatusSize}.Contents : {StatusSize}.None)",
        }, "Spring springs, Contents sizes the label to its text and None, the default, keeps its Width (AutoSize off); in InitializeComponent each panel gets these directly."),
        Translate("BorderStyle", new() {
          Set = $"{{target}}.BorderSides = {{value}} == {StatusBorder}.None ? global::Hawkynt.NativeForms.ToolStripStatusLabelBorderSides.None : global::Hawkynt.NativeForms.ToolStripStatusLabelBorderSides.All; {{target}}.BorderStyle = {{value}} == {StatusBorder}.Raised ? global::Hawkynt.NativeForms.Border3DStyle.RaisedInner : global::Hawkynt.NativeForms.Border3DStyle.SunkenOuter;",
          Get = $"({{target}}.BorderSides == global::Hawkynt.NativeForms.ToolStripStatusLabelBorderSides.None ? {StatusBorder}.None : {{target}}.BorderStyle == global::Hawkynt.NativeForms.Border3DStyle.RaisedInner ? {StatusBorder}.Raised : {StatusBorder}.Sunken)",
        }, "Sunken, the default, and Raised become a sunken or raised border on all sides; None has none."),
        RenameEnum("Alignment", "TextAlign"),
        Compat("MinWidth", "The narrowest a panel of a fixed width gets; in InitializeComponent the panel's Width is raised to it. A spring or Contents panel may still get narrower."),
        ..Same("Width"),
        Translate("Parent", new() { Get = "({target}.Owner as global::Hawkynt.NativeForms.StatusStrip)" }, "The status strip the label is on."),
        Translate("Style", new() {
          Set = $"{{target}}.OwnerDraw = {{value}} == {StatusStyle}.OwnerDraw;",
          Get = $"({{target}}.OwnerDraw ? {StatusStyle}.OwnerDraw : {StatusStyle}.Text)",
        }, "OwnerDraw makes the label an owner-drawn one, which the strip's DrawItem paints."),
      ],
      Methods = [
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
        Drop("BeginInit", NoIsupportInitialize),
        Drop("EndInit", NoIsupportInitialize),
      ],
    },
    Map("DataGrid", "Control", "DataGridView") with {
      Note = "One table: the table style for DataMember gives typed columns bound by name. Code that uses what only a DataGrid has (the caption, AllowSorting, ListManager, the scroll bars, several table styles, a column style of its own) or navigates to related rows keeps it as the compatibility package's DataGrid.",
      Properties = [
        ..Same("BackgroundColor", "ReadOnly", "RowHeaderWidth"),
        Enum("BorderStyle"),
        SameWith("DataSource", "A DataTable shows its rows, a DataSet the table DataMember names. A DataSet without a DataMember keeps the grid a DataGrid, which lists the tables as links."),
        Rename("ColumnHeadersVisible", "ShowColumnHeaders"),
        Rename("RowHeadersVisible", "ShowRowHeaders"),
        Rename("PreferredRowHeight", "RowHeight"),
        Rename("GridLineColor", "GridColor"),
        AlternatingBackColor(),
        Restructure("AllowSorting", "Each column's SortMode is Automatic, or NotSortable when it is false."),
        Restructure("CaptionText", Caption),
        Restructure("CaptionVisible", Caption),
        Restructure("CaptionBackColor", Caption),
        Restructure("CaptionForeColor", Caption),
        Restructure("CaptionFont", Caption),
        Restructure("DataMember", "Picks the table of a DataSet DataSource, and the table style of that name."),
        Compat("GridLineStyle", "ShowGridLines: None hides the grid lines, Solid shows them."),
        Restructure("PreferredColumnWidth", "The width of the columns that set none."),
        Restructure("TableStyles", "The table style for DataMember, or the only one, gives the columns and its settings apply to the grid; a grid with table styles for several tables keeps them (see DataGrid). In code, TableStyles[i] is the grid itself."),
        Drop("AllowNavigation", "DataGridView shows one table and offers no links to related rows, which is what AllowNavigation = false asks for. While it is not false and the project's code relates tables or reads the schema of a DataSet, the grid stays a DataGrid, which has the links."),
        Drop("FlatMode", "The grid is drawn flat, in the theme."),
        Drop("LinkColor", NoLinks),
        Drop("LinkHoverColor", NoLinks),
        Drop("ParentRowsBackColor", ParentRows),
        Drop("ParentRowsForeColor", ParentRows),
        Drop("ParentRowsLabelStyle", ParentRows),
        Drop("ParentRowsVisible", ParentRows),
        HeaderStyle("HeaderBackColor", "BackColor"),
        HeaderStyle("HeaderForeColor", "ForeColor"),
        HeaderStyle("HeaderFont", "Font"),
        RowStyle("SelectionBackColor", "SelectionBackColor"),
        RowStyle("SelectionForeColor", "SelectionForeColor"),
        Translate("CurrentRowIndex", new() { Set = "{target}.SelectedRowIndex = {value};", Get = "{target}.SelectedRowIndex" }),
        Translate("CurrentCell", new() {
          Set = "{target}.SelectedRowIndex = ({value}).RowNumber; {target}.CurrentColumnIndex = ({value}).ColumnNumber;",
          Get = "new global::Hawkynt.NativeForms.WinForms.DataGridCell({target}.SelectedRowIndex, {target}.CurrentColumnIndex)",
        }, "The selected row and the current column, as a DataGridCell of the compatibility package."),
        Translate("VisibleRowCount", new() { Get = "{target}.DisplayedRowCount(true)" }, "The rows on screen, the last one perhaps in part."),
        Translate("VisibleColumnCount", new() { Get = "{target}.DisplayedColumnCount(true)" }, "The columns on screen, the last one perhaps in part."),
        Translate("FirstVisibleColumn", new() { Get = "{target}.FirstDisplayedScrollingColumnIndex" }),
      ],
      Events = [
        Rename("CurrentCellChanged", "SelectionChanged", "Raised when the selected row changes; moving to another column of the same row does not raise it."),
        Restructure("Navigate", Navigates),
        Restructure("BackButtonClick", Navigates),
        Restructure("ShowParentDetailsButtonClick", Navigates),
        Translate("Scroll", new() { Event = "Scroll" }, "DataGridView's Scroll passes ScrollEventArgs, an EventArgs, so the handler method takes it; a handler held in an EventHandler variable does not convert."),
        ..Same("BackgroundColorChanged", "BorderStyleChanged", "DataSourceChanged", "ReadOnlyChanged"),
        Restructure("CaptionVisibleChanged", "The caption Label's VisibleChanged."),
        ..DroppedChangeEvents("The setting is dropped, so it never changes.", "AllowNavigationChanged", "FlatModeChanged", "ParentRowsLabelStyleChanged", "ParentRowsVisibleChanged"),
      ],
      Methods = [
        Restructure("SetDataBinding", "Sets DataSource and DataMember."),
        Restructure("TableStyles.Add", "See TableStyles."),
        Restructure("TableStyles.AddRange", "See TableStyles."),
        Translate("Select", new() { Call = "{target}.SelectedRowIndex = {0};" }),
        Compat("BeginEdit", "Edits the cell of the column in the row."),
        Compat("EndEdit", "Cancels the edit when it should abort, else commits it."),
        Compat("GetCellBounds", "Also of a DataGridCell."),
        Compat("GetCurrentCellBounds", "The bounds of the selected row's cell in the current column."),
        Compat("HitTest", "Also at a Point."),
        Compat("IsSelected", "Whether the row is selected."),
        Compat("UnSelect", "Takes the row out of the selection."),
        Rename("ResetAlternatingBackColor", "ResetAlternatingRowColor"),
        Translate("ResetGridLineColor", new() { Call = "{target}.GridColor = default;" }, "The theme's colour."),
        HeaderReset("ResetHeaderBackColor", "BackColor = default"),
        HeaderReset("ResetHeaderForeColor", "ForeColor = default"),
        HeaderReset("ResetHeaderFont", "Font = null"),
        Translate("ResetSelectionBackColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = default };" }, "The theme's colour."),
        Translate("ResetSelectionForeColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = default };" }, "The theme's colour."),
        Drop("ResetLinkColor", NoLinks),
        Drop("ResetLinkHoverColor", NoLinks),
        ..Navigating("Expand", "Collapse", "IsExpanded", "NavigateTo", "NavigateBack"),
        Drop("SubObjectsSiteChange", "Sites the table and column styles in the Visual Studio designer's container; the import folds them into the grid."),
        Drop("BeginInit", NoIsupportInitialize),
        Drop("EndInit", NoIsupportInitialize),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },
    Map("DataGridTableStyle", Component, "DataGridView") with {
      Note = "The table style that applies is folded into the grid and its columns at import; code reaching the style reaches the grid.",
      Properties = [
        ..Same("ReadOnly", "RowHeaderWidth"),
        Rename("ColumnHeadersVisible", "ShowColumnHeaders"),
        Rename("RowHeadersVisible", "ShowRowHeaders"),
        Rename("PreferredRowHeight", "RowHeight"),
        Rename("GridLineColor", "GridColor"),
        Translate("GridColumnStyles", new() { Get = "{target}.Columns" }, "The grid's columns, in order; the designer's AddRange adds them."),
        AlternatingBackColor(),
        Restructure("AllowSorting", "Each column's SortMode is Automatic, or NotSortable when it is false."),
        Restructure("DataGrid", "The grid the settings go to."),
        Compat("GridLineStyle", "ShowGridLines: None hides the grid lines, Solid shows them."),
        Restructure("MappingName", "Picks the table style for the grid's DataMember."),
        Restructure("PreferredColumnWidth", "The width of the columns that set none."),
        Drop("LinkColor", NoLinks),
        Drop("LinkHoverColor", NoLinks),
        RowStyle("BackColor", "BackColor"),
        RowStyle("ForeColor", "ForeColor"),
        HeaderStyle("HeaderBackColor", "BackColor"),
        HeaderStyle("HeaderForeColor", "ForeColor"),
        HeaderStyle("HeaderFont", "Font"),
        RowStyle("SelectionBackColor", "SelectionBackColor"),
        RowStyle("SelectionForeColor", "SelectionForeColor"),
      ],
      Events = [
        ..Same("ReadOnlyChanged", "RowHeaderWidthChanged"),
        Rename("GridLineColorChanged", "GridColorChanged"),
        Rename("PreferredRowHeightChanged", "RowHeightChanged", "Raised when a row's height changes, the grid's RowHeight among them."),
        ..RenameEvents("ColumnHeaderDefaultCellStyleChanged", "Raised when the header style changes, any of its settings.", "HeaderBackColorChanged", "HeaderFontChanged", "HeaderForeColorChanged"),
        ..RenameEvents("DefaultCellStyleChanged", "Raised when the cells' default style changes, any of its settings.", "BackColorChanged", "ForeColorChanged", "SelectionBackColorChanged", "SelectionForeColorChanged"),
        ..DroppedChangeEvents("The table style is folded into the grid at import, which raises no event for this setting.", "AllowSortingChanged", "AlternatingBackColorChanged", "ColumnHeadersVisibleChanged", "GridLineStyleChanged", "LinkColorChanged", "LinkHoverColorChanged", "MappingNameChanged", "PreferredColumnWidthChanged", "RowHeadersVisibleChanged"),
      ],
      Methods = [
        Restructure("GridColumnStyles.Add", "See GridColumnStyles."),
        Restructure("GridColumnStyles.AddRange", "See GridColumnStyles."),
        Compat("BeginEdit", "Edits the cell of the column in the row."),
        Compat("EndEdit", "Cancels the edit when it should abort, else commits it."),
        Rename("ResetAlternatingBackColor", "ResetAlternatingRowColor"),
        Translate("ResetBackColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { BackColor = default };" }, "The theme's colour."),
        Translate("ResetForeColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { ForeColor = default };" }, "The theme's colour."),
        Translate("ResetGridLineColor", new() { Call = "{target}.GridColor = default;" }, "The theme's colour."),
        HeaderReset("ResetHeaderBackColor", "BackColor = default"),
        HeaderReset("ResetHeaderForeColor", "ForeColor = default"),
        HeaderReset("ResetHeaderFont", "Font = null"),
        Translate("ResetSelectionBackColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = default };" }, "The theme's colour."),
        Translate("ResetSelectionForeColor", new() { Call = "{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = default };" }, "The theme's colour."),
        Drop("ResetLinkColor", NoLinks),
        Drop("ResetLinkHoverColor", NoLinks),
      ],
    },
    Map("DataGridTextBoxColumn", "DataGridColumnStyle", "DataGridViewColumn") with {
      Note = "A text column.",
      Properties = [
        Restructure("Format", "The cell shows an IFormattable value formatted with it."),
        Restructure("FormatInfo", "Values are formatted with the current culture."),
        Drop("PropertyDescriptor", "Set by the grid at run time from MappingName; the column reads the field by name."),
      ],
    },
    Map("DataGridBoolColumn", "DataGridColumnStyle", "DataGridViewColumn") with {
      Note = "A check column.",
      Properties = [
        Restructure("TrueValue", "A cell equal to it is checked; checking a cell writes it."),
        Restructure("FalseValue", "Unchecking a cell writes it."),
        Restructure("NullValue", "A cell equal to it shows unchecked."),
        Drop("AllowNull", "A check column has two states, which is what AllowNull = false asks for; a DBNull cell shows unchecked."),
      ],
      Events = [
        ..DroppedChangeEvents("The setting is folded into the column's selectors at import, so it never changes.", "AllowNullChanged", "FalseValueChanged", "TrueValueChanged"),
      ],
    },
    Map("BindingSource", Component, "BindingSource") with {
      Properties = [
        ..Same("AllowNew"),
        SameWith("DataMember", "Resolved through the data source's [Bindable] lookup, or a DataSet's table and a DataTable's relation by the data set's own typed descriptors; the importer marks the project's classes it binds through a member [Bindable] (and partial)."),
        SameWith("DataSource", "A type (the designer's typeof) is an empty list of that type; the importer adds a NewItemFactory for a type with a parameterless constructor, as NativeForms does not create items by reflection."),
        SameWith("Filter", "The DataView row-filter language, evaluated by the source over the items' [Bindable] members; Windows Forms hands it to a self-filtering list such as a DataView, and ignores it for any other list."),
        SameWith("Sort", "Members resolve through the items' [Bindable] lookup; the importer marks the project's item classes [Bindable] (and partial)."),
      ],
      Events = [
        ..Same("AddingNew", "CurrentChanged", "CurrentItemChanged", "DataError", "DataMemberChanged", "DataSourceChanged", "PositionChanged"),
        Translate("ListChanged", new() {
          Event = "ListChanged",
          Args = $"new global::System.ComponentModel.ListChangedEventArgs({BindingListChange}, {{e}}.Index, {{e}}.OldIndex)",
        }, "The source reports NativeForms' ListChangedEventArgs; the handler receives the System.ComponentModel arguments made from them (schema changes are never reported)."),
        SameWith("BindingComplete", "Raised for the Binding objects of Control.DataBindings that bind through the source, with FormattingEnabled set, as in Windows Forms."),
      ],
      Methods = [
        Drop("ISupportInitialize.BeginInit", "A NativeForms binding source binds as each property is set, so there is nothing to defer."),
        Drop("ISupportInitialize.EndInit", "A NativeForms binding source binds as each property is set, so there is nothing to defer."),
      ],
    },
    Map("BindingNavigator", "ToolStrip", "BindingNavigator") with {
      Properties = [
        ..Same("AddNewItem", "BindingSource", "CountItem", "CountItemFormat", "DeleteItem", "MoveFirstItem", "MoveLastItem", "MoveNextItem", "MovePreviousItem", "PositionItem"),
      ],
      Events = [
        ..Same("RefreshItems"),
      ],
      Methods = [
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
      ],
    },


    // Printing (#353). PrintDocument keeps its System.Drawing.Printing shape in Hawkynt.NativeForms.Printing;
    // a PrintPage handler draws through IGraphics, and GDI+ calls in its body are converted as in any paint handler (#470).
    Map("System.Drawing.Printing.PrintDocument", Component, "Printing.PrintDocument") with {
      Properties = [
        ..Same("DocumentName", "OriginAtMargins"),
      ],
      Events = [
        ..Same("BeginPrint", "EndPrint", "QueryPageSettings"),
        SameWith("PrintPage", "The handler draws on PrintPageEventArgs.Graphics, an IGraphics in hundredths of an inch; GDI+ calls in its body are converted (#470)."),
      ],
    },
    Map("PrintDialog", "CommonDialog", "PrintDialog") with {
      Properties = [
        ..Same("AllowCurrentPage", "AllowPrintToFile", "AllowSelection", "AllowSomePages", "Document", "PrintToFile", "ShowHelp", "ShowNetwork", "UseEXDialog"),
      ],
    },
    Map("PageSetupDialog", "CommonDialog", "PageSetupDialog") with {
      Properties = [
        ..Same("AllowMargins", "AllowOrientation", "AllowPaper", "AllowPrinter", "Document", "EnableMetric", "MinMargins", "ShowHelp", "ShowNetwork"),
      ],
    },
    Map("PrintPreviewControl", "Control", "PrintPreviewControl") with {
      Properties = [
        ..Same("AutoZoom", "Columns", "Document", "Rows", "StartPage", "Zoom"),
        Drop("UseAntiAlias", AntiAliasedPreview, "true"),
      ],
      Events = [
        ..Same("StartPageChanged"),
      ],
    },
    Map("PrintPreviewDialog", "Form", "PrintPreviewDialog") with {
      Properties = [
        ..Same("Document"),
        Drop("UseAntiAlias", AntiAliasedPreview, "true"),
      ],
    },
    // No NativeForms counterpart (yet).
    Map("MdiClient", "Control", "MdiClient") with {
      Note = "The client area of an MDI container; IsMdiContainer creates it, so a designer never writes one.",
    },
    Missing("ToolStripOverflowButton", "ToolStripDropDownButton", WinFormsFallback.ConditionalCode, "Created by the tool strip itself, never designed."),
    Missing("ToolStripOverflow", "ToolStripDropDown", WinFormsFallback.ConditionalCode, "Created by the tool strip itself, never designed."),
    // Handed out while a combo box cell edits; the grid's popup picks and the control follows the pick (#715).
    Map("DataGridViewComboBoxEditingControl", "ComboBox", "DataGridViewComboBoxEditingControl") with {
      Note = "The grid's popup list picks; the control is not shown, its Items are the cell's choices and SelectedIndex follows the pick (SelectedIndexChanged comes before the value is stored). DropDownStyle set on it changes nothing.",
      Properties = [..Same("EditingControlDataGridView", "EditingControlFormattedValue", "EditingControlRowIndex", "EditingControlValueChanged")],
      Methods = [..Same("GetEditingControlFormattedValue", "PrepareEditingControlForEdit")],
    },
    // Made by the grid while a text cell edits, never designed; EditingControl and EditingControlShowing hand it out.
    Map("DataGridViewTextBoxEditingControl", "TextBox", "DataGridViewTextBoxEditingControl") with {
      Properties = [..Same("EditingControlDataGridView", "EditingControlFormattedValue", "EditingControlRowIndex", "EditingControlValueChanged")],
      Methods = [..Same("GetEditingControlFormattedValue", "PrepareEditingControlForEdit")],
    },
    Missing("DataGridTextBox", "TextBox", WinFormsFallback.Placeholder, "Removed from .NET along with DataGrid. Code naming it keeps the compatibility package's DataGrid, which has it."),

    // System.Windows.Forms.DataVisualization.Charting, a package of its own on both sides: Hawkynt.NativeForms.Charting.
    Base(Charting + "ChartElement", null, ChartTarget + "ChartElement") with {
      Properties = [..Same("Tag")],
    },
    Base(Charting + "ChartNamedElement", Charting + "ChartElement", ChartTarget + "ChartNamedElement") with {
      Properties = [..Same("Name")],
    },
    Base(Charting + "DataPointCustomProperties", Charting + "ChartNamedElement", null) with {
      Note = "Series and DataPoint share these in WinForms; NativeForms lists them on ChartSeries and ChartPoint.",
    },
    Map(Charting + "Chart", "Control", ChartTarget + "Chart") with {
      Note = "Series of every 2-D type but polar, range bar, range column, error bar and three line break.",
      Properties = [
        Rename("BorderColor", "BorderlineColor"),
        Rename("BorderWidth", "BorderlineWidth"),
        Rename("BorderDashStyle", "BorderlineDashStyle"),
        ..Same("BorderlineColor", "BorderlineWidth", "BorderlineDashStyle", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "BorderSkin", "Images", "Printing", "Serializer", "DataManipulator"),
        Rename("Palette", "ColorPalette"),
        Rename("PaletteCustomColors", "CustomColors"),
        Drop("AntiAliasing", "NativeForms always draws lines, shapes and text antialiased."),
        Drop("TextAntiAliasingQuality", "Text is drawn by the platform's text engine at its quality."),
        Drop("IsSoftShadows", "NativeForms always draws shadows with soft edges."),
        Drop("SuppressExceptions", "The NativeForms chart does not throw while it lays out or paints."),
      ],
      Events = [
        ..Same("Customize", "PrePaint", "PostPaint", "GetToolTipText", "AxisViewChanging", "AxisViewChanged", "AxisScrollBarClicked", "CursorPositionChanging", "CursorPositionChanged", "SelectionRangeChanging", "SelectionRangeChanged",
          "AnnotationPositionChanging", "AnnotationPositionChanged", "AnnotationSelectionChanged", "AnnotationPlaced"),
      ],
      Methods = [
        ..Same("ChartAreas.Add", "Series.Add", "Legends.Add", "Titles.Add", "Annotations.Add", "Images.Add", "ResetAutoValues", "SaveImage", "LoadTemplate"),
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
        Drop("BeginInit", NoIsupportInitialize),
        Drop("EndInit", NoIsupportInitialize),
      ],
    },
    Map(Charting + "PrintingManager", null, ChartTarget + "ChartPrinting") with {
      Properties = [..Same("PrintDocument")],
      Methods = [..Same("Print", "PrintPreview", "PageSetup", "PrintPaint")],
    },
    Map(Charting + "ChartSerializer", null, ChartTarget + "ChartSerializer") with {
      Note = "Reads and writes the XML files and templates of Windows Forms.",
      Properties = [
        ..Same("Content", "SerializableContent", "NonSerializableContent", "IsResetWhenLoading", "IsUnknownAttributeIgnored", "IsTemplateMode"),
        Drop("Format", "A chart is always saved as XML."),
      ],
      Methods = [..Same("Save", "Load", "Reset")],
    },
    Map(Charting + "DataManipulator", null, ChartTarget + "ChartDataManipulator") with {
      Note = "Financial formulas and the export to a DataSet are not available yet.",
      Properties = [..Same("FilterSetEmptyPoints", "FilterMatchedPoints", "IsEmptyPointIgnored", "Statistics")],
      Methods = [..Same("Sort", "InsertEmptyPoints", "Filter", "FilterTopN", "Group", "GroupByAxisLabel", "CopySeriesValues")],
    },
    Map(Charting + "StatisticFormula", null, ChartTarget + "ChartStatisticFormula") with {
      Note = "The hypothesis tests and distributions are not available yet.",
      Methods = [..Same("Mean", "Median", "Variance", "Covariance", "Correlation")],
    },
    Map(Charting + "DataPointComparer", null, ChartTarget + "ChartPointComparer"),
    Map(Charting + "IDataPointFilter", null, ChartTarget + "IChartPointFilter"),
    Map(Charting + "ChartArea", Charting + "ChartNamedElement", ChartTarget + "ChartArea") with {
      Properties = [
        ..Same("BackColor", "BorderColor", "BorderWidth", "Visible", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "ShadowColor", "ShadowOffset", "BorderDashStyle"),
        Rename("AxisX", "XAxis"),
        SameWith("AxisX2", "Shows the range of AxisX; series on it are not scaled apart.") with { Kind = WinFormsMemberKind.Rename, Target = "X2Axis" },
        Rename("AxisY", "YAxis"),
        Rename("AxisY2", "Y2Axis"),
        SameWith("Position", "In percent of the chart, as in Windows Forms."),
        SameWith("InnerPlotPosition", "In percent of the area, as in Windows Forms."),
        SameWith("Area3DStyle", "Kept; the area is drawn flat so far."),
        ..Same("CursorX", "CursorY", "Axes", "AlignWithChartArea", "AlignmentOrientation", "AlignmentStyle", "IsSameFontSizeForAllAxes"),
      ],
      Methods = [..Same("RecalculateAxesScale")],
    },
    Map(Charting + "ChartArea3DStyle", null, ChartTarget + "ChartArea3DStyle") with {
      Note = "The settings are kept; NativeForms draws the area flat so far: the same series, axes and labels without depth.",
      Properties = [
        Same("Enable3D").Single() with { Loss = "The 3-D area is drawn flat: the same series, axes and labels without depth. Its settings are kept." },
        ..Same("Inclination", "Rotation", "Perspective", "IsRightAngleAxes", "IsClustered", "LightStyle", "WallWidth", "PointDepth", "PointGapDepth"),
      ],
    },
    Map(Charting + "BorderSkin", Charting + "ChartElement", ChartTarget + "ChartBorderSkin") with {
      Properties = [
        ..Same("SkinStyle", "PageColor", "BackColor", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "BorderColor", "BorderWidth"),
        Drop("BorderDashStyle", "The line around a skin is solid; its BorderWidth shows it."),
      ],
    },
    Map(Charting + "ElementPosition", null, ChartTarget + "ChartElementPosition") with {
      Properties = [..Same("Auto", "X", "Y", "Width", "Height", "Right", "Bottom", "Size")],
      Methods = [..Same("ToRectangleF", "FromRectangleF")],
    },
    // WinForms names its axes; a NativeForms axis is the area's XAxis, YAxis or Y2Axis.
    Map(Charting + "Axis", Charting + "ChartNamedElement", ChartTarget + "ChartAxis") with {
      InheritsMembers = false,
      Properties = [
        ..Same("AxisName", "Name", "Tag", "Title", "TitleAlignment", "ToolTip", "LineDashStyle", "LineColor", "LineWidth", "Minimum", "Maximum", "Enabled", "Interval", "IntervalOffset", "IntervalType", "IntervalOffsetType", "IsStartedFromZero", "IsMarginVisible", "MajorGrid", "MinorGrid", "MajorTickMark", "MinorTickMark", "CustomLabels", "ScaleView", "ScrollBar", "LabelStyle", "StripLines",
          "IsLabelAutoFit", "LabelAutoFitStyle", "LabelAutoFitMinFontSize", "LabelAutoFitMaxFontSize",
          "Crossing", "IsMarksNextToAxis", "ArrowStyle", "LogarithmBase", "IsInterlaced", "InterlacedColor", "ScaleBreakStyle"),
        SameWith("IntervalAutoMode", "Left alone, a value axis takes as many steps as it has room for (VariableCount)."),
        Convert("TitleFont", WinFormsConversion.Font),
        Rename("TitleForeColor", "TitleColor"),
        Rename("IsReversed", "Inverted"),
        Translate("IsLogarithmic", new() {
          Set = "{target}.ScaleType = {value} is true ? global::Hawkynt.NativeForms.Charting.ChartScaleType.Logarithmic : global::Hawkynt.NativeForms.Charting.ChartScaleType.Linear;",
          Get = "({target}.ScaleType == global::Hawkynt.NativeForms.Charting.ChartScaleType.Logarithmic)",
        }),
      ],
      Methods = [..Same("StripLines.Add", "CustomLabels.Add", "ValueToPixelPosition", "PixelPositionToValue", "ValueToPosition", "PositionToValue"), Rename("GetPosition", "ValueToPosition"), Drop("RoundAxisValues", "A category axis with numbers or dates always starts and ends at a whole step.")],
    },
    Map(Charting + "AxisScaleBreakStyle", null, ChartTarget + "ChartScaleBreakStyle") with {
      Properties = [..Same("Enabled", "BreakLineStyle", "Spacing", "MaxNumberOfBreaks", "CollapsibleSpaceThreshold", "StartFromZero", "LineColor", "LineWidth", "LineDashStyle")],
    },
    Map(Charting + "AxisScaleView", null, ChartTarget + "ChartScaleView") with {
      Properties = [..Same("Position", "Size", "SizeType", "MinSize", "MinSizeType", "SmallScrollSize", "SmallScrollSizeType", "SmallScrollMinSize", "SmallScrollMinSizeType", "Zoomable", "IsZoomed", "ViewMinimum", "ViewMaximum")],
      Methods = [..Same("Zoom", "ZoomReset", "Scroll")],
    },
    Map(Charting + "AxisScrollBar", null, ChartTarget + "ChartScrollBar") with {
      Properties = [..Same("Axis", "ChartArea", "Enabled", "IsVisible", "IsPositionedInside", "Size", "ButtonStyle", "BackColor", "ButtonColor", "LineColor")],
    },
    Map(Charting + "Cursor", null, ChartTarget + "ChartCursor") with {
      Properties = [..Same("AxisType", "IsUserEnabled", "IsUserSelectionEnabled", "AutoScroll", "Position", "SelectionStart", "SelectionEnd", "SelectionColor", "LineColor", "LineWidth", "LineDashStyle",
        "Interval", "IntervalType", "IntervalOffset", "IntervalOffsetType")],
      Methods = [..Same("SetCursorPosition", "SetSelectionPosition", "SetCursorPixelPosition", "SetSelectionPixelPosition")],
    },
    Map(Charting + "ViewEventArgs", null, ChartTarget + "ChartViewEventArgs") with {
      Properties = [..Same("Axis", "ChartArea", "NewPosition", "NewSize", "NewSizeType")],
    },
    Map(Charting + "CursorEventArgs", null, ChartTarget + "ChartCursorEventArgs") with {
      Properties = [..Same("Axis", "ChartArea", "NewPosition", "NewSelectionStart", "NewSelectionEnd")],
    },
    Map(Charting + "ScrollBarEventArgs", null, ChartTarget + "ChartScrollBarEventArgs") with {
      Properties = [..Same("Axis", "ChartArea", "MousePositionX", "MousePositionY", "ButtonType", "IsHandled")],
    },
    Map(Charting + "CustomLabel", Charting + "ChartNamedElement", ChartTarget + "ChartCustomLabel") with {
      Properties = [..Same("FromPosition", "ToPosition", "Text", "RowIndex", "LabelMark", "GridTicks", "ForeColor", "MarkColor", "ToolTip")],
    },
    Map(Charting + "StripLine", null, ChartTarget + "ChartStripLine") with {
      Note = "A line or band without a colour of its own takes one of the theme; in Windows Forms it stays invisible.",
      Properties = [
        ..Same("BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "Tag", "Interval", "IntervalOffset", "IntervalType", "IntervalOffsetType", "StripWidth", "StripWidthType", "BackColor", "BorderColor", "BorderWidth", "BorderDashStyle", "Text", "ForeColor", "TextOrientation"),
        Rename("TextAlignment", "Alignment"),
        Rename("TextLineAlignment", "LineAlignment"),
        Convert("Font", WinFormsConversion.Font),
      ],
    },
    Map(Charting + "Grid", null, ChartTarget + "ChartGrid") with {
      Properties = [..Same("Enabled", "LineColor", "LineWidth", "LineDashStyle", "Interval", "IntervalOffset", "IntervalType", "IntervalOffsetType")],
    },
    Map(Charting + "TickMark", Charting + "Grid", ChartTarget + "ChartTickMark") with {
      Properties = [..Same("Size", "TickMarkStyle")],
    },
    Map(Charting + "LabelStyle", null, ChartTarget + "ChartLabelStyle") with {
      Properties = [
        ..Same("Enabled", "Format", "ForeColor", "Angle", "IsStaggered", "IsEndLabelVisible", "Interval", "IntervalOffset", "IntervalType", "IntervalOffsetType"),
        Convert("Font", WinFormsConversion.Font),
      ],
    },
    Map(Charting + "Series", Charting + "DataPointCustomProperties", ChartTarget + "ChartSeries") with {
      Note = "An imported series keeps the WinForms look: a column series of 1-pixel lines without markers unless it says otherwise.",
      Properties = [
        ..Same("Palette", "LegendToolTip", "LabelToolTip", "ChartType", "ChartArea", "Legend", "LegendText", "IsVisibleInLegend", "IsValueShownAsLabel", "LabelFormat", "LabelForeColor", "Color", "BorderColor", "MarkerStyle", "MarkerSize", "MarkerColor", "ToolTip", "IsXValueIndexed", "YAxisType", "XValueType", "YValueType"),
        ..Same("BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "MarkerImage", "MarkerImageTransparentColor", "SmartLabelStyle", "EmptyPointStyle", "ShadowColor", "ShadowOffset", "MarkerBorderColor", "MarkerBorderWidth", "MarkerStep", "LabelAngle", "LabelBackColor", "LabelBorderColor", "LabelBorderWidth", "LabelBorderDashStyle", "CustomProperties", "Label", "AxisLabel"),
        Rename("BorderWidth", "LineWidth"),
        Rename("BorderDashStyle", "LineStyle"),
        Rename("Enabled", "Visible"),
        Convert("Font", WinFormsConversion.Font),
        Drop("YValuesPerPoint", "A NativeForms point holds as many values as it is given."),
      ],
      Methods = [
        ..Same("Points.Add", "Points.AddXY", "Points.AddY", "Points.DataBindXY", "Points.DataBindY", "Points.Clear"),
        ..Same("Points.FindByValue", "Points.FindAllByValue", "Points.FindMaxByValue", "Points.FindMinByValue"),
        ..Same("IsCustomPropertySet", "GetCustomProperty", "SetCustomProperty", "DeleteCustomProperty"),
      ],
    },
    Map(Charting + "DataPoint", Charting + "DataPointCustomProperties", ChartTarget + "ChartPoint") with {
      InheritsMembers = false,
      Properties = [
        ..Same("LegendToolTip", "LabelToolTip", "IsVisibleInLegend", "Tag", "XValue", "YValues", "Label", "AxisLabel", "LegendText", "ToolTip", "Color", "MarkerStyle", "IsValueShownAsLabel", "IsEmpty"),
        ..Same("BorderColor", "BorderWidth", "BorderDashStyle", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "MarkerImage", "MarkerImageTransparentColor", "MarkerSize", "MarkerColor", "MarkerBorderColor", "MarkerBorderWidth",
          "LabelFormat", "LabelForeColor", "LabelAngle", "LabelBackColor", "LabelBorderColor", "LabelBorderWidth", "LabelBorderDashStyle", "CustomProperties"),
        Convert("Font", WinFormsConversion.Font),
        Drop("Name", "A point has no name; EmptyPointStyle is one."),
      ],
      Methods = [..Same("Clone", "GetValueByName", "IsCustomPropertySet", "GetCustomProperty", "SetCustomProperty", "DeleteCustomProperty")],
    },
    Map(Charting + "Legend", Charting + "ChartNamedElement", ChartTarget + "ChartLegend") with {
      Note = "Docking is the legend's Position here, so its place in percent is ElementPosition.",
      Properties = [
        ..Same("BorderColor", "BorderWidth", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "ShadowColor", "ShadowOffset", "BorderDashStyle", "IsTextAutoFit", "AutoFitMinFontSize",
          "LegendStyle", "TableStyle", "LegendItemOrder", "Alignment", "DockedToChartArea", "IsDockedInsideChartArea", "CustomItems", "CellColumns", "IsEquallySpacedItems", "InterlacedRows", "InterlacedRowsColor",
          "Title", "TitleForeColor", "TitleBackColor", "TitleAlignment", "TitleSeparator", "TitleSeparatorColor", "HeaderSeparator", "HeaderSeparatorColor", "ItemColumnSeparator", "ItemColumnSeparatorColor"),
        Rename("Docking", "Position"),
        Rename("Position", "ElementPosition"),
        Rename("InsideChartArea", "DockedToChartArea"),
        Rename("ForeColor", "TextColor"),
        Rename("BackColor", "BackgroundColor"),
        Rename("Enabled", "Visible"),
        Convert("Font", WinFormsConversion.Font),
        Convert("TitleFont", WinFormsConversion.Font),
      ],
      Methods = [..Same("CustomItems.Add", "CellColumns.Add")],
    },
    Map(Charting + "LegendItem", null, ChartTarget + "LegendItem") with {
      InheritsMembers = false,
      Properties = [
        ..Same("Tag", "Color", "BorderColor", "BorderWidth", "BorderDashStyle", "MarkerStyle", "MarkerSize", "MarkerColor", "MarkerImage", "MarkerImageTransparentColor", "Image", "BackImageTransparentColor", "MarkerBorderColor", "ShadowColor", "ShadowOffset", "ToolTip", "Enabled", "Cells"),
        Rename("Name", "Text"),
        Rename("ImageStyle", "SymbolType"),
      ],
      Methods = [..Same("Cells.Add")],
    },
    Map(Charting + "LegendCell", Charting + "ChartNamedElement", ChartTarget + "LegendCell") with {
      Properties = [
        ..Same("CellType", "Text", "ForeColor", "BackColor", "Alignment", "CellSpan", "Image", "ImageSize", "ImageTransparentColor", "SeriesSymbolSize", "Margins", "ToolTip"),
        Convert("Font", WinFormsConversion.Font),
      ],
    },
    Map(Charting + "LegendCellColumn", Charting + "ChartNamedElement", ChartTarget + "LegendCellColumn") with {
      Properties = [
        ..Same("ColumnType", "Text", "ForeColor", "BackColor", "Alignment", "SeriesSymbolSize", "Margins", "ToolTip", "MinimumWidth", "MaximumWidth", "HeaderText", "HeaderForeColor", "HeaderBackColor", "HeaderAlignment"),
        Convert("Font", WinFormsConversion.Font),
        Convert("HeaderFont", WinFormsConversion.Font),
      ],
    },
    Base(Charting + "Annotation", Charting + "ChartNamedElement", ChartTarget + "ChartAnnotation") with {
      Properties = [
        ..Same("X", "Y", "Width", "Height", "IsSizeAlwaysRelative", "AnchorX", "AnchorY", "AnchorOffsetX", "AnchorOffsetY", "AnchorAlignment", "AnchorDataPoint", "AnchorDataPointName", "AxisX", "AxisY", "AxisXName",
          "ClipToChartArea", "BackColor", "BackHatchStyle", "BackGradientStyle", "BackSecondaryColor", "LineColor", "LineWidth", "LineDashStyle", "ForeColor", "Alignment", "TextStyle", "ShadowColor", "ShadowOffset",
          "Visible", "ToolTip", "AllowSelecting", "AllowMoving", "AllowAnchorMoving", "AllowResizing", "IsSelected", "AnnotationGroup", "SmartLabelStyle"),
        Rename("YAxisName", "AxisYName"),
        Convert("Font", WinFormsConversion.Font),
        Drop("AllowTextEditing", NoAnnotationEditing, "false") with { Loss = NoAnnotationEditing },
      ],
      Methods = [..Same("SetAnchor", "ResizeToContent", "BringToFront", "SendToBack", "BeginPlacement", "EndPlacement")],
    },
    Map(Charting + "TextAnnotation", Charting + "Annotation", ChartTarget + "TextAnnotation") with {
      Properties = [
        ..Same("Text"),
        Drop("IsMultiline", "It only says whether the user can type several lines; the text is drawn with its line breaks."),
      ],
    },
    Map(Charting + "ImageAnnotation", Charting + "Annotation", ChartTarget + "ImageAnnotation") with {
      Properties = [..Same("Image", "ImageTransparentColor", "ImageWrapMode")],
    },
    Map(Charting + "NamedImage", Charting + "ChartNamedElement", ChartTarget + "NamedImage") with {
      Properties = [..Same("Image")],
    },
    Map(Charting + "RectangleAnnotation", Charting + "TextAnnotation", ChartTarget + "RectangleAnnotation"),
    Map(Charting + "EllipseAnnotation", Charting + "TextAnnotation", ChartTarget + "EllipseAnnotation"),
    Map(Charting + "Border3DAnnotation", Charting + "RectangleAnnotation", ChartTarget + "Border3DAnnotation") with {
      Properties = [..Same("BorderSkin")],
    },
    Map(Charting + "CalloutAnnotation", Charting + "TextAnnotation", ChartTarget + "CalloutAnnotation") with {
      Properties = [..Same("CalloutStyle", "CalloutAnchorCap")],
    },
    Map(Charting + "LineAnnotation", Charting + "Annotation", ChartTarget + "LineAnnotation") with {
      Properties = [
        ..Same("StartCap", "EndCap"),
        Rename("IsInfinitive", "IsInfinite"),
      ],
    },
    Map(Charting + "VerticalLineAnnotation", Charting + "LineAnnotation", ChartTarget + "VerticalLineAnnotation"),
    Map(Charting + "HorizontalLineAnnotation", Charting + "LineAnnotation", ChartTarget + "HorizontalLineAnnotation"),
    Map(Charting + "ArrowAnnotation", Charting + "Annotation", ChartTarget + "ArrowAnnotation") with {
      Properties = [..Same("ArrowStyle", "ArrowSize")],
    },
    Map(Charting + "PolylineAnnotation", Charting + "Annotation", ChartTarget + "PolylineAnnotation") with {
      Properties = [
        ..Same("StartCap", "EndCap", "IsFreeDrawPlacement", "AllowPathEditing"),
        Rename("GraphicsPathPoints", "PathPoints"),
        Translate("GraphicsPath", new() { Set = "{target}.SetPath({value}.PathPoints, {value}.PathTypes);" }, "The points of the path are copied; later changes of the path do not reach the annotation.") with { SourceType = "global::Hawkynt.NativeForms.WinForms.Drawing.GraphicsPath" },
      ],
      Methods = [Rename("GraphicsPathPoints.Add", "PathPoints.Add")],
    },
    Map(Charting + "PolygonAnnotation", Charting + "PolylineAnnotation", ChartTarget + "PolygonAnnotation"),
    Map(Charting + "AnnotationPathPoint", null, ChartTarget + "AnnotationPathPoint") with {
      Properties = [..Same("X", "Y")],
    },
    Map(Charting + "AnnotationGroup", Charting + "Annotation", ChartTarget + "ChartAnnotationGroup") with {
      Note = "The group draws nothing itself; its look is that of its annotations.",
      Properties = [..Same("Annotations")],
      Methods = [..Same("Annotations.Add")],
    },
    Map(Charting + "AnnotationPositionChangingEventArgs", null, ChartTarget + "ChartAnnotationPositionChangingEventArgs") with {
      Properties = [..Same("Annotation", "NewLocationX", "NewLocationY", "NewSizeWidth", "NewSizeHeight", "NewAnchorLocationX", "NewAnchorLocationY", "NewPosition", "NewAnchorLocation")],
    },
    Map(Charting + "Margins", null, ChartTarget + "LegendMargins") with {
      Properties = [..Same("Top", "Bottom", "Left", "Right")],
    },
    Map(Charting + "Title", Charting + "ChartNamedElement", ChartTarget + "ChartTitle") with {
      Properties = [
        ..Same("Text", "ForeColor", "BackColor", "Docking", "Alignment", "Visible", "BorderColor", "BorderWidth", "BackGradientStyle", "BackSecondaryColor", "BackHatchStyle", "BackImage", "BackImageTransparentColor", "BackImageWrapMode", "BackImageAlignment", "ShadowColor", "ShadowOffset", "BorderDashStyle",
          "Position", "DockedToChartArea", "IsDockedInsideChartArea", "DockingOffset", "TextOrientation", "ToolTip"),
        Convert("Font", WinFormsConversion.Font),
      ],
    },
    Map(Charting + "HitTestResult", null, ChartTarget + "ChartHitTestResult") with {
      Properties = [
        ..Same("Series", "PointIndex", "ChartArea", "Axis", "Object"),
        Rename("ChartElementType", "ElementType"),
      ],
    },
    Map(Charting + "ChartPaintEventArgs", null, ChartTarget + "ChartPaintEventArgs") with {
      Properties = [..Same("Chart", "ChartElement", "ChartGraphics", "Position")],
    },
    Map(Charting + "SmartLabelStyle", null, ChartTarget + "ChartSmartLabelStyle") with {
      Properties = [
        ..Same("Enabled", "IsMarkerOverlappingAllowed", "IsOverlappedHidden", "MovingDirection", "MinMovingDistance", "MaxMovingDistance", "AllowOutsidePlotArea",
          "CalloutStyle", "CalloutLineColor", "CalloutLineDashStyle", "CalloutBackColor", "CalloutLineWidth", "CalloutLineAnchorCapStyle"),
      ],
    },
    Map(Charting + "ChartGraphics", null, ChartTarget + "ChartGraphics") with {
      Note = "GDI+ drawing on its Graphics goes through the compatibility package.",
      Properties = [..Same("Graphics")],
      Methods = [..Same("GetRelativePoint", "GetRelativeSize", "GetRelativeRectangle", "GetAbsolutePoint", "GetAbsoluteSize", "GetAbsoluteRectangle", "GetPositionFromAxis")],
    },
    Map(Charting + "ToolTipEventArgs", null, ChartTarget + "ChartToolTipEventArgs") with {
      Properties = [..Same("X", "Y", "Text", "HitTestResult")],
    },
  ];

  private static IEnumerable<WinFormsEnumMap> CreateEnums() => [
    EnumMap("AccessibleRole", "AccessibleRole", "Default", "None", "TitleBar", "MenuBar", "ScrollBar", "Grip", "Sound", "Cursor", "Caret", "Alert", "Window", "Client", "MenuPopup", "MenuItem", "ToolTip", "Application", "Document", "Pane", "Chart", "Dialog", "Border", "Grouping", "Separator", "ToolBar", "StatusBar", "Table", "ColumnHeader", "RowHeader", "Column", "Row", "Cell", "Link", "HelpBalloon", "Character", "List", "ListItem", "Outline=Tree", "OutlineItem=TreeItem", "PageTab", "PropertyPage", "Indicator", "Graphic", "StaticText", "Text", "PushButton", "CheckButton", "RadioButton", "ComboBox", "DropList=ComboBox", "ProgressBar", "Dial", "HotkeyField", "Slider", "SpinButton", "Diagram", "Animation", "Equation", "ButtonDropDown=PushButton", "ButtonMenu=PushButton", "ButtonDropDownGrid=PushButton", "WhiteSpace", "PageTabList", "Clock", "SplitButton=PushButton", "IpAddress", "OutlineButton"),
    EnumMap("AccessibleEvents", "AccessibleEvent", "SystemSound", "SystemAlert", "SystemForeground", "SystemMenuStart", "SystemMenuEnd", "SystemMenuPopupStart", "SystemMenuPopupEnd", "SystemCaptureStart", "SystemCaptureEnd", "SystemMoveSizeStart", "SystemMoveSizeEnd", "SystemContextHelpStart", "SystemContextHelpEnd", "SystemDragDropStart", "SystemDragDropEnd", "SystemDialogStart", "SystemDialogEnd", "SystemScrollingStart", "SystemScrollingEnd", "SystemSwitchStart", "SystemSwitchEnd", "SystemMinimizeStart", "SystemMinimizeEnd", "Create", "Destroy", "Show", "Hide", "Reorder", "Focus", "Selection", "SelectionAdd", "SelectionRemove", "SelectionWithin", "StateChange", "LocationChange", "NameChange", "DescriptionChange", "ValueChange", "ParentChange", "HelpChange", "DefaultActionChange", "AcceleratorChange"),
    EnumMap("ToolBarAppearance", "WinForms.ToolBarAppearance", "Normal", "Flat"),
    EnumMap("ToolBarTextAlign", "WinForms.ToolBarTextAlign", "Underneath", "Right"),
    EnumMap("ToolBarButtonStyle", "WinForms.ToolBarButtonStyle", "PushButton", "ToggleButton", "Separator", "DropDownButton"),
    EnumMap("StatusBarPanelAutoSize", "WinForms.StatusBarPanelAutoSize", "None", "Spring", "Contents"),
    EnumMap("StatusBarPanelStyle", "WinForms.StatusBarPanelStyle", "Text", "OwnerDraw"),
    EnumMap("StatusBarPanelBorderStyle", "WinForms.StatusBarPanelBorderStyle", "None", "Raised", "Sunken"),
    EnumMap("MenuMerge", "MergeAction", "Add=Append", "MergeItems=MatchOnly", "Replace", "Remove"),
    EnumMap("AnchorStyles", "AnchorStyles", "None", "Top", "Bottom", "Left", "Right"),
    EnumMap("WebBrowserEncryptionLevel", "WinForms.WebBrowserEncryptionLevel", "Insecure", "Mixed", "Unknown", "Bit40", "Bit56", "Fortezza", "Bit128"),
    EnumMap("WebBrowserReadyState", "WinForms.WebBrowserReadyState", "Uninitialized", "Loading", "Loaded", "Interactive", "Complete"),
    EnumMap("HtmlElementInsertionOrientation", "WinForms.HtmlElementInsertionOrientation", "BeforeBegin", "AfterBegin", "BeforeEnd", "AfterEnd"),
    EnumMap("WebBrowserRefreshOption", "WinForms.WebBrowserRefreshOption", "Normal", "IfExpired", "Continue", "Completely"),
    EnumMap("Appearance", "Appearance", "Normal", "Button"),
    EnumMap("AutoCompleteMode", "AutoCompleteMode", "None", "Suggest", "Append", "SuggestAppend"),
    // Browser history, the shell's recently-used list and URLs are Windows shell sources with no
    // cross-platform counterpart; all system sources keep their file-system part.
    EnumMap("AutoCompleteSource", "AutoCompleteSource", "FileSystem", "HistoryList=None", "RecentlyUsedList=None", "AllUrl=None", "AllSystemSources=FileSystem", "FileSystemDirectories", "CustomSource", "None", "ListItems"),
    EnumMap("AutoScaleMode", "AutoScaleMode", "None", "Font", "Dpi", "Inherit"),
    EnumMap("AutoSizeMode", "AutoSizeMode", "GrowAndShrink", "GrowOnly"),
    EnumMap("AutoValidate", "AutoValidate", "Disable", "EnablePreventFocusChange", "EnableAllowFocusChange", "Inherit"),
    EnumMap("System.Windows.Forms.Automation.AutomationLiveSetting", "AutomationLiveSetting", "Off", "Polite", "Assertive"),
    EnumMap("Border3DStyle", "Border3DStyle", "Adjust", "Bump", "Etched", "Flat", "Raised", "RaisedInner", "RaisedOuter", "Sunken", "SunkenInner", "SunkenOuter"),
    EnumMap("BindingCompleteContext", "BindingCompleteContext", "ControlUpdate", "DataSourceUpdate"),
    EnumMap("BindingCompleteState", "BindingCompleteState", "Success", "DataError", "Exception"),
    EnumMap("BorderStyle", "BorderStyle", "None", "FixedSingle", "Fixed3D"),
    EnumMap("CharacterCasing", "CharacterCasing", "Normal", "Upper", "Lower"),
    EnumMap("ControlUpdateMode", "ControlUpdateMode", "OnPropertyChanged", "Never"),
    EnumMap("ColumnHeaderStyle", "ColumnHeaderStyle", "None", "Nonclickable", "Clickable"),
    EnumMap("CheckState", "CheckState", "Unchecked", "Checked", "Indeterminate"),
    EnumMap("ColorDepth", "ColorDepth", "Depth4Bit", "Depth8Bit", "Depth16Bit", "Depth24Bit", "Depth32Bit"),
    EnumMap("ComboBoxStyle", "ComboBoxStyle", "Simple", "DropDown", "DropDownList"),
    EnumMap("System.Drawing.ContentAlignment", "Drawing.ContentAlignment", "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight"),
    EnumMap("DataSourceUpdateMode", "DataSourceUpdateMode", "OnValidation", "OnPropertyChanged", "Never"),
    EnumMap("DataGridViewAutoSizeRowsMode", "DataGridViewAutoSizeRowsMode", "None", "AllHeaders=AllCells", "AllCellsExceptHeaders=AllCells", "AllCells", "DisplayedHeaders=AllCells", "DisplayedCellsExceptHeaders=AllCells", "DisplayedCells=AllCells"),
    EnumMap("DataGridViewCellBorderStyle", "DataGridViewCellBorderStyle", "Custom", "Single", "Raised", "Sunken", "None", "SingleVertical", "RaisedVertical", "SunkenVertical", "SingleHorizontal", "RaisedHorizontal", "SunkenHorizontal"),
    EnumMap("DataGridViewColumnHeadersHeightSizeMode", "DataGridViewColumnHeadersHeightSizeMode", "EnableResizing", "DisableResizing", "AutoSize"),
    EnumMap("DataGridViewContentAlignment", "Drawing.ContentAlignment", "NotSet=", "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight"),
    EnumMap("DataGridViewHeaderBorderStyle", "DataGridViewHeaderBorderStyle", "Custom", "Single", "Raised", "Sunken", "None"),
    EnumMap("DataGridViewRowHeadersWidthSizeMode", "DataGridViewRowHeadersWidthSizeMode", "EnableResizing", "DisableResizing", "AutoSizeToAllHeaders", "AutoSizeToDisplayedHeaders", "AutoSizeToFirstHeader"),
    EnumMap("DataGridViewSelectionMode", "DataGridViewSelectionMode", "CellSelect", "FullRowSelect", "FullColumnSelect", "RowHeaderSelect", "ColumnHeaderSelect"),
    EnumMap("DataGridViewTriState", "DataGridViewTriState", "NotSet", "True", "False"),
    EnumMap("DataGridViewAutoSizeColumnsMode", "DataGridViewAutoSizeColumnMode", "None", "ColumnHeader=AllCells", "AllCellsExceptHeader=AllCells", "AllCells", "DisplayedCellsExceptHeader=AllCells", "DisplayedCells=AllCells", "Fill"),
    EnumMap("DataGridViewAutoSizeColumnMode", "DataGridViewAutoSizeColumnMode", "NotSet=None", "None", "ColumnHeader=AllCells", "AllCellsExceptHeader=AllCells", "AllCells", "DisplayedCellsExceptHeader=AllCells", "DisplayedCells=AllCells", "Fill"),
    EnumMap("DataGridViewColumnSortMode", "DataGridViewColumnSortMode", "NotSortable", "Automatic", "Programmatic=NotSortable"),
    EnumMap("DataGridViewComboBoxDisplayStyle", "DataGridViewComboBoxDisplayStyle", "ComboBox", "DropDownButton", "Nothing"),
    EnumMap("DataGridViewImageCellLayout", "DataGridViewImageCellLayout", "NotSet", "Normal", "Stretch", "Zoom"),
    EnumMap("DataGridViewClipboardCopyMode", "DataGridViewClipboardCopyMode", "Disable", "EnableWithAutoHeaderText", "EnableWithoutHeaderText", "EnableAlwaysIncludeHeaderText"),
    EnumMap("DataGridViewEditMode", "DataGridViewEditMode", "EditOnEnter", "EditOnKeystroke=EditOnKeystrokeOrF2", "EditOnKeystrokeOrF2", "EditOnF2=EditOnKeystrokeOrF2", "EditProgrammatically"),
    // The removed DataGrid's line and parent-row styles are the compatibility package's (#762).
    EnumMap("DataGridLineStyle", "WinForms.DataGridLineStyle", "None", "Solid"),
    EnumMap("DataGridParentRowsLabelStyle", "WinForms.DataGridParentRowsLabelStyle", "None", "TableName", "ColumnName", "Both"),
    EnumMap("DateTimePickerFormat", "DateTimePickerFormat", "Long", "Short", "Time", "Custom"),
    EnumMap("Day", "System.DayOfWeek", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday", "Default="),
    EnumMap("DialogResult", "DialogResult", "None", "OK", "Cancel", "Abort", "Retry", "Ignore", "Yes", "No", "TryAgain", "Continue"),
    EnumMap("DockStyle", "DockStyle", "None", "Top", "Bottom", "Left", "Right", "Fill"),
    EnumMap("DrawItemState", "DrawItemState", "None", "Selected", "Grayed", "Disabled", "Checked", "Focus", "Default", "HotLight", "Inactive", "NoAccelerator", "NoFocusRect", "ComboBoxEdit"),
    EnumMap("DrawMode", "DrawMode", "Normal", "OwnerDrawFixed", "OwnerDrawVariable"),
    EnumMap("ErrorBlinkStyle", "ErrorBlinkStyle", "BlinkIfDifferentError", "AlwaysBlink", "NeverBlink"),
    EnumMap("ErrorIconAlignment", "ErrorIconAlignment", "TopLeft", "TopRight", "MiddleLeft", "MiddleRight", "BottomLeft", "BottomRight"),
    EnumMap("FixedPanel", "FixedPanel", "None", "Panel1", "Panel2"),
    EnumMap("FlatStyle", "FlatStyle", "Flat", "Popup", "Standard", "System"),
    EnumMap("FlowDirection", "FlowDirection", "LeftToRight", "TopDown", "RightToLeft", "BottomUp"),
    EnumMap("FormCornerPreference", "FormCornerPreference", "Default", "DoNotRound", "Round", "RoundSmall"),
    EnumMap("FormBorderStyle", "FormBorderStyle", "None", "FixedSingle", "Fixed3D=FixedSingle", "FixedDialog", "Sizable", "FixedToolWindow", "SizableToolWindow=Sizable"),
    EnumMap("FormStartPosition", "FormStartPosition", "Manual", "CenterScreen", "WindowsDefaultLocation", "WindowsDefaultBounds", "CenterParent"),
    EnumMap("FormWindowState", "FormWindowState", "Normal", "Minimized", "Maximized"),
    EnumMap("HelpNavigator", "HelpNavigator", "Topic", "TableOfContents", "Index", "Find", "AssociateIndex", "KeywordIndex", "TopicId"),
    EnumMap("ItemActivation", "ItemActivation", "Standard", "OneClick", "TwoClick"),
    EnumMap("ListViewAlignment", "ListViewAlignment", "Default", "Left", "Top", "SnapToGrid"),
    EnumMap("HorizontalAlignment", "Drawing.ContentAlignment", "Left=MiddleLeft", "Right=MiddleRight", "Center=MiddleCenter"),
    EnumMap("ImageLayout", "ImageLayout", "None", "Tile", "Center", "Stretch", "Zoom"),
    EnumMap("InsertKeyMode", "InsertKeyMode", "Default", "Insert", "Overwrite"),
    EnumMap("LeftRightAlignment", "LeftRightAlignment", "Left", "Right"),
    EnumMap("Keys", "Keys", "KeyCode", "Modifiers", "None", "LButton", "RButton", "Cancel", "MButton", "XButton1", "XButton2", "Back", "Tab", "LineFeed", "Clear", "Return", "Enter", "ShiftKey", "ControlKey", "Menu", "Pause", "Capital", "CapsLock", "KanaMode", "HanguelMode", "HangulMode", "JunjaMode", "FinalMode", "HanjaMode", "KanjiMode", "Escape", "IMEConvert", "IMENonconvert", "IMEAccept", "IMEAceept", "IMEModeChange", "Space", "Prior=PageUp", "PageUp", "Next=PageDown", "PageDown", "End", "Home", "Left", "Up", "Right", "Down", "Select", "Print", "Execute", "Snapshot", "PrintScreen", "Insert", "Delete", "Help", "D0", "D1", "D2", "D3", "D4", "D5", "D6", "D7", "D8", "D9", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "LWin", "RWin", "Apps", "Sleep", "NumPad0", "NumPad1", "NumPad2", "NumPad3", "NumPad4", "NumPad5", "NumPad6", "NumPad7", "NumPad8", "NumPad9", "Multiply", "Add", "Separator", "Subtract", "Decimal", "Divide", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "F13", "F14", "F15", "F16", "F17", "F18", "F19", "F20", "F21", "F22", "F23", "F24", "NumLock", "Scroll", "LShiftKey=ShiftKey", "RShiftKey=ShiftKey", "LControlKey=ControlKey", "RControlKey=ControlKey", "LMenu=Menu", "RMenu=Menu", "BrowserBack", "BrowserForward", "BrowserRefresh", "BrowserStop", "BrowserSearch", "BrowserFavorites", "BrowserHome", "VolumeMute", "VolumeDown", "VolumeUp", "MediaNextTrack", "MediaPreviousTrack", "MediaStop", "MediaPlayPause", "LaunchMail", "SelectMedia", "LaunchApplication1", "LaunchApplication2", "OemSemicolon", "Oem1", "Oemplus", "Oemcomma", "OemMinus", "OemPeriod", "OemQuestion", "Oem2", "Oem3", "Oemtilde", "OemOpenBrackets", "Oem4", "OemPipe", "Oem5", "OemCloseBrackets", "Oem6", "Oem7", "OemQuotes", "Oem8", "Oem102", "OemBackslash", "ProcessKey", "Packet", "Attn", "Crsel", "Exsel", "EraseEof", "Play", "Zoom", "NoName", "Pa1", "OemClear", "Shift", "Control", "Alt"),
    EnumMap("LinkBehavior", "LinkBehavior", "SystemDefault", "AlwaysUnderline", "HoverUnderline", "NeverUnderline"),
    EnumMap("MaskFormat", "MaskFormat", "ExcludePromptAndLiterals", "IncludePrompt", "IncludeLiterals", "IncludePromptAndLiterals"),
    EnumMap("MergeAction", "MergeAction", "Append", "Insert", "Replace", "Remove", "MatchOnly"),
    EnumMap("Orientation", "Orientation", "Horizontal", "Vertical"),
    EnumMap("PictureBoxSizeMode", "PictureBoxSizeMode", "Normal", "StretchImage", "AutoSize", "CenterImage", "Zoom"),
    EnumMap("ProgressBarStyle", "ProgressBarStyle", "Blocks", "Continuous=Blocks", "Marquee"),
    EnumMap("PropertySort", "PropertySort", "NoSort", "Alphabetical", "Categorized", "CategorizedAlphabetical"),
    EnumMap("RichTextBoxScrollBars", "RichTextBoxScrollBars", "None", "Horizontal", "Vertical", "Both", "ForcedHorizontal", "ForcedVertical", "ForcedBoth"),
    EnumMap("RightToLeft", "RightToLeft", "No", "Yes", "Inherit"),
    EnumMap("ScrollBars", "ScrollBars", "None", "Horizontal", "Vertical", "Both"),
    EnumMap("SelectionMode", "SelectionMode", "None", "One", "MultiSimple", "MultiExtended"),
    EnumMap("ScreenCaptureMode", "ScreenCaptureMode", "Allow", "HideContent", "HideWindow"),
    EnumMap("SizeGripStyle", "SizeGripStyle", "Auto", "Show", "Hide"),
    EnumMap("SizeType", "SizeType", "AutoSize", "Absolute", "Percent"),
    EnumMap("SortOrder", "SortOrder", "None", "Ascending", "Descending"),
    EnumMap("TabAlignment", "TabAlignment", "Top", "Bottom", "Left", "Right"),
    EnumMap("TabAppearance", "TabAppearance", "Normal", "Buttons", "FlatButtons"),
    EnumMap("TabDrawMode", "TabDrawMode", "Normal", "OwnerDrawFixed"),
    EnumMap("TaskDialogExpanderPosition", "TaskDialogExpanderPosition", "AfterText", "AfterFootnote"),
    EnumMap("TaskDialogProgressBarState", "TaskDialogProgressBarState", "Normal", "Paused", "Error", "Marquee", "MarqueePaused", "None"),
    EnumMap("TaskDialogStartupLocation", "TaskDialogStartupLocation", "CenterScreen", "CenterOwner"),
    EnumMap("TabSizeMode", "TabSizeMode", "Normal", "FillToRight", "Fixed"),
    EnumMap("TableLayoutPanelGrowStyle", "TableLayoutPanelGrowStyle", "FixedSize", "AddRows", "AddColumns"),
    EnumMap("TableLayoutPanelCellBorderStyle", "TableLayoutPanelCellBorderStyle", "None", "Single", "Inset=Single", "InsetDouble=Single", "Outset=Single", "OutsetDouble=Single", "OutsetPartial=Single"),
    EnumMap("TextImageRelation", "Drawing.TextImageRelation", "Overlay", "ImageAboveText", "TextAboveImage", "ImageBeforeText", "TextBeforeImage"),
    EnumMap("TickStyle", "TickStyle", "None", "TopLeft", "BottomRight", "Both"),
    EnumMap("ToolStripGripStyle", "ToolStripGripStyle", "Hidden", "Visible"),
    EnumMap("ToolStripItemAlignment", "ToolStripItemAlignment", "Left", "Right"),
    EnumMap("ToolStripItemDisplayStyle", "ToolStripItemDisplayStyle", "None", "Text", "Image", "ImageAndText"),
    EnumMap("ToolStripItemImageScaling", "ToolStripItemImageScaling", "None", "SizeToFit"),
    EnumMap("ToolStripItemOverflow", "ToolStripItemOverflow", "Never", "Always", "AsNeeded"),
    EnumMap("ToolStripLayoutStyle", "ToolStripLayoutStyle", "StackWithOverflow", "HorizontalStackWithOverflow", "VerticalStackWithOverflow", "Flow", "Table"),
    EnumMap("ToolStripRenderMode", "ToolStripRenderMode", "Custom=ManagerRenderMode", "System", "Professional", "ManagerRenderMode"),
    EnumMap("ToolStripManagerRenderMode", "ToolStripRenderMode", "Custom", "System", "Professional"),
    EnumMap("ToolStripTextDirection", "ToolStripTextDirection", "Inherit", "Horizontal", "Vertical90", "Vertical270"),
    EnumMap("ToolStripDropDownDirection", "ToolStripDropDownDirection", "AboveLeft", "AboveRight", "BelowLeft", "BelowRight", "Left", "Right", "Default"),
    EnumMap("ToolStripStatusLabelBorderSides", "ToolStripStatusLabelBorderSides", "None", "Left", "Top", "Right", "Bottom", "All"),
    EnumMap("ToolTipIcon", "ToolTipIcon", "None", "Info", "Warning", "Error"),
    EnumMap("TreeViewDrawMode", "TreeViewDrawMode", "Normal", "OwnerDrawText", "OwnerDrawAll"),
    EnumMap("UnhandledExceptionMode", "UnhandledExceptionMode", "Automatic", "ThrowException", "CatchException"),
    EnumMap("View", "ListViewView", "LargeIcon", "Details", "SmallIcon", "List", "Tile"),
    EnumMap(Charting + "SeriesChartType", "Charting.ChartType", "Point=Scatter", "FastPoint=Scatter", "Bubble", "Line", "Spline", "StepLine=Step", "FastLine=Line", "Bar", "StackedBar", "StackedBar100", "Column", "StackedColumn", "StackedColumn100", "Area", "SplineArea=Area", "StackedArea", "StackedArea100", "Pie", "Doughnut=Donut", "Stock=OHLC", "Candlestick", "Range=RangeArea", "SplineRange=RangeArea", "RangeBar=", "RangeColumn=", "Radar", "Polar=", "ErrorBar=", "BoxPlot", "Renko", "ThreeLineBreak=", "Kagi", "PointAndFigure=PointFigure", "Funnel", "Pyramid"),
    EnumMap(Charting + "ChartImageFormat", "Charting.ChartImageFormat", "Jpeg", "Png", "Bmp", "Tiff", "Gif", "Emf=", "EmfDual=", "EmfPlus="),
    EnumMap(Charting + "IntervalType", "Charting.ChartIntervalType", "Number", "Years", "Months", "Weeks", "Days", "Hours", "Minutes", "Seconds", "Milliseconds"),
    EnumMap(Charting + "PointSortOrder", "Charting.ChartPointSortOrder", "Ascending", "Descending"),
    EnumMap(Charting + "DateRangeType", "Charting.ChartDateRange", "Year", "Month", "DayOfWeek", "DayOfMonth", "Hour", "Minute"),
    EnumMap(Charting + "CompareMethod", "Charting.ChartCompareMethod", "MoreThan", "LessThan", "EqualTo", "MoreThanOrEqualTo", "LessThanOrEqualTo", "NotEqualTo"),
    EnumMap(Charting + "SerializationContents", "Charting.ChartSerializationContents", "Default", "Data", "Appearance", "All"),
    EnumMap(Charting + "MarkerStyle", "Charting.ChartMarkerStyle", "None", "Square", "Circle", "Diamond", "Triangle", "Cross", "Star4=Star", "Star5=Star", "Star6=Star", "Star10=Star"),
    EnumMap(Charting + "GradientStyle", "Charting.ChartGradientStyle", "None", "LeftRight", "TopBottom", "Center", "DiagonalLeft", "DiagonalRight", "HorizontalCenter", "VerticalCenter"),
    EnumMap(Charting + "ChartHatchStyle", "Charting.ChartHatchStyle", "None", "Horizontal", "Vertical", "ForwardDiagonal", "BackwardDiagonal", "Cross", "DiagonalCross", "Percent05", "Percent10", "Percent20", "Percent25", "Percent30", "Percent40", "Percent50", "Percent60", "Percent70", "Percent75", "Percent80", "Percent90", "LightDownwardDiagonal", "LightUpwardDiagonal", "DarkDownwardDiagonal", "DarkUpwardDiagonal", "WideDownwardDiagonal", "WideUpwardDiagonal", "LightVertical", "LightHorizontal", "NarrowVertical", "NarrowHorizontal", "DarkVertical", "DarkHorizontal", "DashedDownwardDiagonal", "DashedUpwardDiagonal", "DashedHorizontal", "DashedVertical", "SmallConfetti", "LargeConfetti", "ZigZag", "Wave", "DiagonalBrick", "HorizontalBrick", "Weave", "Plaid", "Divot", "DottedGrid", "DottedDiamond", "Shingle", "Trellis", "Sphere", "SmallGrid", "SmallCheckerBoard", "LargeCheckerBoard", "OutlinedDiamond", "SolidDiamond"),
    EnumMap(Charting + "BorderSkinStyle", "Charting.ChartBorderSkinStyle", "None", "Emboss", "Raised", "Sunken", "FrameThin1", "FrameThin2", "FrameThin3", "FrameThin4", "FrameThin5", "FrameThin6",
      "FrameTitle1", "FrameTitle2", "FrameTitle3", "FrameTitle4", "FrameTitle5", "FrameTitle6", "FrameTitle7", "FrameTitle8"),
    EnumMap(Charting + "DateTimeIntervalType", "Charting.ChartIntervalType", "Auto", "Number", "Years", "Months", "Weeks", "Days", "Hours", "Minutes", "Seconds", "Milliseconds", "NotSet"),
    EnumMap(Charting + "ChartValueType", "Charting.ChartValueType", "Auto", "Double", "Single", "Int32", "Int64", "UInt32", "UInt64", "String", "DateTime", "Date", "Time", "DateTimeOffset"),
    EnumMap(Charting + "AxisEnabled", "Charting.ChartAxisEnabled", "Auto", "True", "False"),
    EnumMap(Charting + "TickMarkStyle", "Charting.ChartTickMarkStyle", "None", "OutsideArea", "InsideArea", "AcrossAxis"),
    EnumMap(Charting + "LegendStyle", "Charting.LegendStyle", "Table", "Column", "Row"),
    // DataVisualization turns the items round at SameAsSeriesOrder and leaves them alone at ReversedSeriesOrder.
    EnumMap(Charting + "LegendItemOrder", "Charting.LegendItemOrder", "Auto", "SameAsSeriesOrder=ReversedSeriesOrder", "ReversedSeriesOrder=SameAsSeriesOrder"),
    EnumMap(Charting + "LegendTableStyle", "Charting.LegendTableStyle", "Auto", "Wide", "Tall"),
    EnumMap(Charting + "LegendImageStyle", "Charting.LegendSymbolType", "Rectangle", "Line", "Marker"),
    EnumMap(Charting + "LabelAlignmentStyles", "Charting.ChartLabelAlignmentStyles", "Top", "Bottom", "Right", "Left", "TopLeft", "TopRight", "BottomLeft", "BottomRight", "Center"),
    EnumMap(Charting + "LabelCalloutStyle", "Charting.ChartLabelCalloutStyle", "None", "Underlined", "Box"),
    EnumMap(Charting + "LabelOutsidePlotAreaStyle", "Charting.ChartLabelOutsidePlotAreaStyle", "Yes", "No", "Partial"),
    EnumMap(Charting + "ChartImageWrapMode", "Charting.ChartImageWrapMode", "Tile", "TileFlipX", "TileFlipY", "TileFlipXY", "Scaled", "Unscaled"),
    EnumMap(Charting + "ChartImageAlignmentStyle", "Charting.ChartImageAlignmentStyle", "TopLeft", "Top", "TopRight", "Right", "BottomRight", "Bottom", "BottomLeft", "Left", "Center"),
    EnumMap(Charting + "LegendCellType", "Charting.LegendCellType", "Text", "SeriesSymbol", "Image"),
    EnumMap(Charting + "LegendCellColumnType", "Charting.LegendCellColumnType", "Text", "SeriesSymbol"),
    EnumMap(Charting + "LegendSeparatorStyle", "Charting.LegendSeparatorStyle", "None", "Line", "ThickLine", "DoubleLine", "DashLine", "DotLine", "GradientLine", "ThickGradientLine"),
    EnumMap(Charting + "TextOrientation", "Charting.ChartTextOrientation", "Auto", "Horizontal", "Rotated90", "Rotated270", "Stacked"),
    EnumMap(Charting + "AxisName", "Charting.ChartAxisName", "X", "Y", "X2", "Y2"),
    EnumMap(Charting + "ScrollType", "Charting.ChartScrollType", "SmallDecrement", "SmallIncrement", "LargeDecrement", "LargeIncrement", "First", "Last"),
    EnumMap(Charting + "ScrollBarButtonStyles", "Charting.ChartScrollBarButtons", "None", "SmallScroll", "ResetZoom", "All"),
    EnumMap(Charting + "ScrollBarButtonType", "Charting.ChartScrollBarPart", "ThumbTracker", "SmallDecrement", "SmallIncrement", "LargeDecrement", "LargeIncrement", "ZoomReset"),
    EnumMap(Charting + "LabelMarkStyle", "Charting.ChartLabelMarkStyle", "None", "SideMark", "Box", "LineSideMark"),
    EnumMap(Charting + "GridTickTypes", "Charting.ChartGridTickTypes", "None", "TickMark", "Gridline", "All"),
    EnumMap(Charting + "ChartDashStyle", "Charting.ChartLineStyle", "NotSet=Solid", "Dash", "DashDot", "DashDotDot", "Dot", "Solid"),
    EnumMap(Charting + "LabelAutoFitStyles", "Charting.ChartLabelAutoFitStyles", "None", "IncreaseFont", "DecreaseFont", "StaggeredLabels", "LabelsAngleStep30", "LabelsAngleStep45", "LabelsAngleStep90", "WordWrap"),
    EnumMap(Charting + "ArrowStyle", "Charting.ChartArrowAnnotationStyle", "Simple", "DoubleArrow", "Tailed"),
    EnumMap(Charting + "CalloutStyle", "Charting.ChartCalloutStyle", "SimpleLine", "Borderline", "Cloud", "Rectangle", "RoundedRectangle", "Ellipse", "Perspective"),
    EnumMap(Charting + "LineAnchorCapStyle", "Charting.ChartLineCapStyle", "None", "Arrow", "Diamond", "Square", "Round"),
    EnumMap(Charting + "TextStyle", "Charting.ChartTextStyle", "Default", "Shadow", "Emboss", "Embed", "Frame"),
    EnumMap(Charting + "AxisArrowStyle", "Charting.ChartAxisArrowStyle", "None", "Triangle", "SharpTriangle", "Lines"),
    EnumMap(Charting + "IntervalAutoMode", "Charting.ChartIntervalAutoMode", "FixedCount", "VariableCount"),
    EnumMap(Charting + "BreakLineStyle", "Charting.ChartBreakLineStyle", "None", "Straight", "Wave", "Ragged"),
    EnumMap(Charting + "StartFromZero", "Charting.ChartStartFromZero", "Auto", "Yes", "No"),
    EnumMap(Charting + "AreaAlignmentOrientations", "Charting.ChartAreaAlignmentOrientations", "None", "Vertical", "Horizontal", "All"),
    EnumMap(Charting + "AreaAlignmentStyles", "Charting.ChartAreaAlignmentStyles", "None", "Position", "PlotPosition", "AxesView", "Cursor", "All"),
    EnumMap(Charting + "LightStyle", "Charting.ChartLightStyle", "None", "Simplistic", "Realistic"),
    EnumMap(Charting + "Docking", "Charting.ChartDocking", "Top", "Right", "Bottom", "Left"),
    EnumMap(Charting + "AxisType", "Charting.ChartAxisType", "Primary", "Secondary"),
    EnumMap(Charting + "ChartColorPalette", "Charting.ChartColorPalette", "None=Custom", "Bright", "Grayscale", "Excel", "Light", "Pastel", "EarthTones", "SemiTransparent", "Berry", "Chocolate", "Fire", "SeaGreen", "BrightPastel"),
    EnumMap(Charting + "ChartElementType", "Charting.ChartHitTestElement", "Nothing=None", "Title", "PlottingArea=PlotArea", "Axis", "TickMarks", "Gridlines", "StripLines", "AxisLabelImage=Axis", "AxisLabels=AxisLabel", "AxisTitle", "ScrollBarThumbTracker", "ScrollBarSmallDecrement", "ScrollBarSmallIncrement", "ScrollBarLargeDecrement", "ScrollBarLargeIncrement", "ScrollBarZoomReset", "DataPoint", "DataPointLabel", "LegendArea=Legend", "LegendTitle", "LegendHeader", "LegendItem", "Annotation"),
  ];

  /// <summary>
  /// The ScrollableControl members of a control that never scrolls itself: WinForms hides AutoScroll and
  /// its sizes from the designer on it (Browsable(false)), so it never shows bars and Scroll never fires.
  /// </summary>
  private static IEnumerable<WinFormsMemberMap> NoScrolling(string control) => [
    Drop("AutoScroll", $"WinForms hides it on {control}, which does not scroll its own content.", "false"),
    Drop("AutoScrollMargin", $"Only counts while AutoScroll is on, which WinForms hides on {control}: it does not scroll its own content."),
    Drop("AutoScrollMinSize", $"Only counts while AutoScroll is on, which WinForms hides on {control}: it does not scroll its own content."),
    Drop("AutoScrollPosition", $"{char.ToUpperInvariant(control[0])}{control[1..]} does not scroll its own content, so it stays at the origin; assigning it moves nothing.", "global::System.Drawing.Point.Empty"),
    Drop("HorizontalScroll", $"{char.ToUpperInvariant(control[0])}{control[1..]} does not scroll its own content, so it has no scroll bars of its own."),
    Drop("VerticalScroll", $"{char.ToUpperInvariant(control[0])}{control[1..]} does not scroll its own content, so it has no scroll bars of its own."),
    Drop("DockPadding", $"WinForms hides DockPadding on {control}, which docks no children of its own; set Padding instead."),
    Drop("Scroll", $"{char.ToUpperInvariant(control[0])}{control[1..]} never scrolls its own content, so the event never fires."),
  ];

  /// <summary>
  /// The ContainerControl members of a control WinForms derives from it only for its own parts (an up-down control's
  /// edit box, a property grid's views): it has no active control, Tab walk, scaling or validation of its own.
  /// </summary>
  /// <summary>Why a tool strip container or panel keeps no active control of its own.</summary>
  private const string StripPanelsNoContainer = "WinForms makes the tool strip container and its panels ContainerControls; NativeForms makes them panels, so the form or user control around them keeps the active control, validates and scales.";

  private static IEnumerable<WinFormsMemberMap> NoContainer(string control, bool events = false, bool methods = false, string? reason = null) {
    reason ??= $"WinForms makes {control} a ContainerControl only for its own parts; NativeForms draws them itself, so it has no active control, Tab walk or scaling of its own.";
    string[] names = methods || events ? [] : ["ActiveControl", "CurrentAutoScaleDimensions"];
    return [.. names.Select(n => Drop(n, reason)), .. NoValidation(control, events, methods)];
  }

  /// <summary>The validation members of a ContainerControl that leaves validating to the form or user control around it.</summary>
  private static IEnumerable<WinFormsMemberMap> NoValidation(string control, bool events = false, bool methods = false) {
    var reason = $"Validation of the controls in {control} belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).";
    string[] names = methods ? ["Validate", "ValidateChildren"] : events ? ["AutoValidateChanged"] : ["AutoValidate"];
    return names.Select(n => Drop(n, reason));
  }

  /// <summary>The ScrollableControl methods of a control that never scrolls itself: they have nothing to scroll.</summary>
  private static IEnumerable<WinFormsMemberMap> NoScrollingMethods(string control) => [
    Drop("ScrollControlIntoView", $"{char.ToUpperInvariant(control[0])}{control[1..]} does not scroll its own content, so every control in it is in view as far as it goes."),
    Drop("SetAutoScrollMargin", $"Only counts while AutoScroll is on, which WinForms hides on {control}: it does not scroll its own content."),
  ];

  /// <summary>The mouse arguments WinForms passes a tray icon's handlers: the button and clicks, at 0, 0.</summary>
  private static string TrayMouse(int clicks)
    => $"new {Toolkit}MouseEventArgs({Toolkit}MouseButtons.Left, 0, 0, 0, {Toolkit}KeyModifiers.None, {clicks})";

  /// <summary>The control events WinForms' ToolStripControlHost declares, which the toolkit's host forwards
  /// from its hosted control (the progress bar item hosts none).</summary>
  private static IEnumerable<WinFormsMemberMap> HostedControlEvents() => Same("Enter", "KeyDown", "KeyPress", "KeyUp", "Leave", "Validated", "Validating");

  private static string Full(string name) => name.Contains('.', StringComparison.Ordinal) ? name : Forms + name;

  private static WinFormsTypeMap Map(string source, string? @base, string? target)
    => new(Full(source), @base is null ? null : Full(@base), target);

  private static WinFormsTypeMap Base(string source, string? @base, string? target)
    => Map(source, @base, target) with { IsBase = true };

  private static WinFormsTypeMap Missing(string source, string @base, WinFormsFallback fallback, string note)
    => Map(source, @base, null) with { Fallback = fallback, Note = note };

  private static IEnumerable<WinFormsMemberMap> Same(params string[] names)
    => names.Select(static n => new WinFormsMemberMap(n, WinFormsMemberKind.Same, n));

  /// <summary>A member under the same name whose use differs a little; the note says how.</summary>
  private static WinFormsMemberMap SameWith(string name, string note) => new(name, WinFormsMemberKind.Same, name, Note: note);

  private const string NoAnnotationEditing = "The user cannot type into an annotation; its Text can be set by code.";

  /// <summary>One member under the same name, for a mapping that needs more (<see cref="WinFormsMemberMap.DefaultDiffers"/>).</summary>
  private static WinFormsMemberMap Plain(string name) => new(name, WinFormsMemberKind.Same, name);

  private static WinFormsMemberMap Rename(string source, string target, string? note = null) => new(source, WinFormsMemberKind.Rename, target, Note: note);

  private static WinFormsMemberMap Enum(string name) => new(name, WinFormsMemberKind.Convert, name, WinFormsConversion.Enum);

  private static WinFormsMemberMap RenameEnum(string source, string target) => new(source, WinFormsMemberKind.Rename, target, WinFormsConversion.Enum);

  private static WinFormsMemberMap Convert(string name, WinFormsConversion conversion, string? note = null)
    => new(name, WinFormsMemberKind.Convert, name, conversion, note);

  private static WinFormsMemberMap Handler(string name, string args, string note)
    => new(name, WinFormsMemberKind.Convert, name, WinFormsConversion.EventArgs, note, Args: args);

  /// <summary>A member a rule rewrites into toolkit code; the note says what differs.</summary>
  private static WinFormsMemberMap Translate(string name, WinFormsTranslation rule, string? note = null)
    => new(name, WinFormsMemberKind.Translate, Note: note, Translation: rule);

  /// <summary>A member the compatibility package serves under the same name; the note says what differs.</summary>
  private static WinFormsMemberMap Compat(string name, string? note = null) => new(name, WinFormsMemberKind.Compat, name, Note: note);
  /// <summary>Members the compatibility package serves under the same names.</summary>
  private static IEnumerable<WinFormsMemberMap> Compats(params string[] names) => names.Select(static n => Compat(n));

  private static WinFormsMemberMap RenameHandler(string source, string target, string args, string note)
    => new(source, WinFormsMemberKind.Rename, target, WinFormsConversion.EventArgs, note, Args: args);

  private static WinFormsMemberMap Drop(string name, string reason, string? readsAs = null) => new(name, WinFormsMemberKind.Drop, Note: reason) { ReadsAs = readsAs };

  /// <summary>A member the legacy-control conversion (#468) rewrites from the whole form; <paramref name="how"/> says what it does.</summary>
  private static WinFormsMemberMap Restructure(string name, string how) => Translate(name, new() { Structure = how });

  /// <summary>Members of a grid that navigates to related rows, whose use keeps it.</summary>
  private static IEnumerable<WinFormsMemberMap> Navigating(params string[] names) => names.Select(static n => Restructure(n, Navigates));

  /// <summary>Change events of settings the conversion folds away, which nothing raises any more.</summary>
  private static IEnumerable<WinFormsMemberMap> NoChangeEvents(string reason, params string[] names)
    => names.Select(n => Unsupported(n, WinFormsFallback.ConditionalCode, reason));

  /// <summary>A DataGrid's or table style's alternating row colour: the grid's alternating rows in that colour.</summary>
  private static WinFormsMemberMap AlternatingBackColor() => Translate("AlternatingBackColor", new() {
    Set = "{target}.AlternatingRows = true; {target}.AlternatingRowColor = {value};",
    Get = "{target}.AlternatingRowColor",
  });

  /// <summary>A DataGrid's or table style's header setting: the column and row headers' cell styles (#762).</summary>
  private static WinFormsMemberMap HeaderStyle(string name, string member) => Translate(name, new() {
    Set = $"{{target}}.ColumnHeaderDefaultCellStyle = {{target}}.ColumnHeaderDefaultCellStyle with {{ {member} = {{value}} }}; {{target}}.RowHeaderDefaultCellStyle = {{target}}.RowHeaderDefaultCellStyle with {{ {member} = {{value}} }};",
    Get = member == "Font" ? "({target}.ColumnHeaderDefaultCellStyle.Font ?? {target}.Font)" : $"{{target}}.ColumnHeaderDefaultCellStyle.{member}",
  }, "The column and row headers' cell styles; unset, the theme's (the grid's font).");

  /// <summary>A DataGrid's or table style's header reset: the theme's again (#762).</summary>
  private static WinFormsMemberMap HeaderReset(string name, string member) => Translate(name, new() {
    Call = $"{{target}}.ColumnHeaderDefaultCellStyle = {{target}}.ColumnHeaderDefaultCellStyle with {{ {member} }}; {{target}}.RowHeaderDefaultCellStyle = {{target}}.RowHeaderDefaultCellStyle with {{ {member} }};",
  }, "The theme's again.");

  /// <summary>A DataGrid's or table style's row setting: the cells' default style (#762).</summary>
  private static WinFormsMemberMap RowStyle(string name, string member) => Translate(name, new() {
    Set = $"{{target}}.DefaultCellStyle = {{target}}.DefaultCellStyle with {{ {member} = {{value}} }};",
    Get = $"{{target}}.DefaultCellStyle.{member}",
  }, "The cells' default style; unset, the theme's.");

  /// <summary>Change events of settings the import drops or folds away, whose subscriptions go with them (#762).</summary>
  private static IEnumerable<WinFormsMemberMap> DroppedChangeEvents(string reason, params string[] names) => names.Select(n => Drop(n, reason));

  /// <summary>Change events the grid reports under one event of its own (#762).</summary>
  private static IEnumerable<WinFormsMemberMap> RenameEvents(string target, string note, params string[] names) => names.Select(n => Rename(n, target, note));

  private static WinFormsMemberMap Unsupported(string name, WinFormsFallback fallback, string reason)
    => new(name, WinFormsMemberKind.Unsupported, Note: reason, Fallback: fallback);

  /// <summary>An enum map; a member is <c>Name</c> (same name), <c>Name=Other</c>, or <c>Name=</c> (no equivalent).</summary>
  /// <summary>The compatibility package's StatusBarPanel enums, the translated AutoSize and BorderStyle are read as (#762).</summary>
  private const string StatusSize = "global::Hawkynt.NativeForms.WinForms.StatusBarPanelAutoSize";
  private const string StatusStyle = "global::Hawkynt.NativeForms.WinForms.StatusBarPanelStyle";
  private const string StatusBorder = "global::Hawkynt.NativeForms.WinForms.StatusBarPanelBorderStyle";
  private const string BarStyle = "global::Hawkynt.NativeForms.WinForms.ToolBarButtonStyle";

  private static WinFormsEnumMap EnumMap(string source, string target, params string[] members)
    => new(source.Contains('.', StringComparison.Ordinal) ? source : Forms + source,
      target.StartsWith("System.", StringComparison.Ordinal) ? target : "Hawkynt.NativeForms." + target,
      [.. members.Select(static m => m.IndexOf('=', StringComparison.Ordinal) is var i and >= 0
        ? new KeyValuePair<string, string?>(m[..i], i == m.Length - 1 ? null : m[(i + 1)..])
        : new KeyValuePair<string, string?>(m, m))]);
}
