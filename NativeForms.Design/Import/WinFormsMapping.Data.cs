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
  private const string VisualStyles = "NativeForms always draws in the current theme; there is no classic look to opt out of.";
  private const string AutoScaleOnForms = "NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.";
  private const string TextRendering = "NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.";
  private const string Toolkit = "global::Hawkynt.NativeForms.";
  private const string OwnerDrawGraphics = "e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; the DrawBackground, DrawText and DrawDefault members carry over.";

  /// <summary>The mapping NativeForms ships.</summary>
  public static WinFormsMapping Default { get; } = new(CurrentVersion, CreateTypes(), CreateEnums());

  private static IEnumerable<WinFormsTypeMap> CreateTypes() => [
    // Bases.
    Base("System.Object", null, null),
    Base(Component, null, null),
    Base("BindableComponent", Component, null),
    Map("Control", Component, "Control") with {
      IsBase = true,
      Properties = [
        ..Same("AccessibleDescription", "AccessibleName", "AllowDrop", "BackColor", "CausesValidation", "ContextMenuStrip", "Enabled", "ForeColor", "Location", "Margin", "MaximumSize", "Name", "Padding", "Size", "TabIndex", "TabStop", "Tag", "Text", "Visible"),
        Enum("AccessibleRole"),
        Enum("Anchor"),
        Convert("BackgroundImage", WinFormsConversion.Image),
        Enum("BackgroundImageLayout"),
        Convert("Cursor", WinFormsConversion.Cursor),
        Enum("Dock"),
        Convert("Font", WinFormsConversion.Font),
        Enum("RightToLeft"),
        Drop("ImeMode", "The platform's input method handles text entry; NativeForms has no per-control IME mode."),
        Compat("UseWaitCursor"),
        Unsupported("DataBindings", WinFormsFallback.ConditionalCode, "WinForms bindings name members by string and convert by reflection; rebind with Bind (docs/designer.md, Data bindings)."),
      ],
      Events = [
        ..Same("Click", "DoubleClick", "DragDrop", "DragEnter", "DragLeave", "DragOver", "Enter", "HelpRequested", "KeyDown", "KeyPress", "KeyUp", "Leave", "LocationChanged", "MouseDoubleClick", "MouseDown", "MouseEnter", "MouseLeave", "MouseMove", "MouseUp", "Move", "PreviewKeyDown", "Resize", "SizeChanged", "TextChanged"),
        ..Same("BackColorChanged", "CausesValidationChanged", "ClientSizeChanged", "ContextMenuStripChanged", "ControlAdded", "ControlRemoved", "CursorChanged", "DataContextChanged", "DockChanged", "DpiChangedAfterParent", "DpiChangedBeforeParent", "EnabledChanged", "FontChanged", "ForeColorChanged", "Layout", "MarginChanged", "MouseClick", "MouseHover", "PaddingChanged", "Paint", "ParentChanged", "RightToLeftChanged", "SystemColorsChanged", "TabIndexChanged", "TabStopChanged", "VisibleChanged"),
        ..Same("Validated", "Validating"),
        ..Same("BackgroundImageChanged", "BackgroundImageLayoutChanged", "ChangeUICues", "GiveFeedback", "MouseCaptureChanged", "QueryAccessibilityHelp", "QueryContinueDrag"),
        Drop("RegionChanged", "NativeForms controls have no Region, so nothing can change it and the event never fires."),
        Drop("StyleChanged", "NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event."),
      ],
      Methods = [
        ..Same("SuspendLayout", "ResumeLayout", "PerformLayout", "Controls.Add", "Controls.AddRange"),
      ],
    },
    Map("ScrollableControl", "Control", null) with {
      IsBase = true,
      Note = "Scrolling belongs to Panel (and every panel-based container) and Form in NativeForms; controls that do not scroll drop these members.",
      Properties = [
        ..Same("AutoScroll", "AutoScrollMargin", "AutoScrollMinSize"),
      ],
      Events = [
        ..Same("Scroll"),
      ],
    },
    Map("ContainerControl", "ScrollableControl", null) with {
      IsBase = true,
      Properties = [
        Drop("AutoScaleDimensions", AutoScaleOnForms),
        Drop("AutoScaleMode", AutoScaleOnForms),
      ],
    },
    Map("ButtonBase", "Control", "ButtonBase") with {
      IsBase = true,
      Properties = [
        ..Same("AutoEllipsis", "Command", "CommandParameter", "ImageIndex", "ImageKey", "ImageList", "UseMnemonic"),
        Enum("FlatStyle"),
        Convert("Image", WinFormsConversion.Image),
        Enum("ImageAlign"),
        Enum("TextAlign"),
        Enum("TextImageRelation"),
        Compat("FlatAppearance", "The toolkit keeps the colours as FlatBorderColor, FlatBorderSize, FlatMouseDownBackColor, FlatMouseOverBackColor and FlatCheckedBackColor; the package's FlatAppearance writes through to them."),
        Drop("UseVisualStyleBackColor", VisualStyles),
        Drop("UseCompatibleTextRendering", TextRendering),
      ],
      Events = [
        ..Same("CommandCanExecuteChanged", "CommandChanged", "CommandParameterChanged"),
      ],
    },
    Map("TextBoxBase", "Control", null) with {
      IsBase = true,
      Properties = [
        ..Same("AcceptsTab", "HideSelection", "Lines", "MaxLength", "Multiline", "ReadOnly", "ShortcutsEnabled", "WordWrap"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("AcceptsTabChanged", "BorderStyleChanged", "HideSelectionChanged", "ModifiedChanged", "MultilineChanged", "ReadOnlyChanged"),
      ],
    },
    Map("ListControl", "Control", null) with {
      IsBase = true,
      Properties = [
        ..Same("SelectedIndex"),
        Unsupported("DataSource", WinFormsFallback.ConditionalCode, "The designer does not offer DataSource on list controls; bind the items to a view model with Bind, or set DataSource in code."),
      ],
    },
    Map("UpDownBase", "ContainerControl", "UpDownBase") with {
      IsBase = true,
      Properties = [..NoScrolling("an up-down control").Where(static m => m.Source != "Scroll")],
      Events = [..NoScrolling("an up-down control").Where(static m => m.Source == "Scroll")],
    },
    Map("ScrollBar", "Control", "ScrollBar") with {
      IsBase = true,
      Properties = [
        ..Same("LargeChange", "Maximum", "Minimum", "SmallChange", "Value"),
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
        ..Same("Enabled", "Tag", "Text", "ToolTipText", "Visible"),
        Convert("BackgroundImage", WinFormsConversion.Image),
        Enum("BackgroundImageLayout"),
        Convert("Image", WinFormsConversion.Image),
        Drop("Name", "NativeForms tool strip items have no Name; the field identifies the item."),
        ..Same("RightToLeftAutoMirrorImage"),
      ],
      Events = [
        ..Same("Click", "EnabledChanged", "TextChanged", "VisibleChanged"),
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
        ..Same("AutoClose", "DropShadowEnabled"),
        Enum("DefaultDropDownDirection"),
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
    Base("Menu", Component, null),
    Base("DataGridColumnStyle", Component, null),

    // Forms and containers.
    Map("Form", "ContainerControl", "Form") with {
      Properties = [
        ..Same("AutoScaleDimensions"),
        Enum("AutoScaleMode"),
        ..Same("AcceptButton", "CancelButton", "ClientSize", "ControlBox", "HelpButton", "KeyPreview", "MainMenuStrip", "MaximizeBox", "MaximumSize", "MinimizeBox", "MinimumSize", "Opacity", "TopMost"),
        ..Same("FormBorderColor", "FormCaptionBackColor", "FormCaptionTextColor", "TransparencyKey"),
        SameWith("ShowIcon", "Off, only Win32 has a caption icon to hide; other window managers draw none."),
        SameWith("ShowInTaskbar", "An owned form has no taskbar button of its own either way (WinForms gives it one)."),
        Enum("FormBorderStyle"),
        Enum("FormCornerPreference"),
        Enum("FormScreenCaptureMode"),
        Enum("SizeGripStyle"),
        Enum("StartPosition"),
        Enum("WindowState"),
        Convert("Icon", WinFormsConversion.Image, "A resource icon becomes SetIcon with its decoded pixels."),
        Unsupported("IsMdiContainer", WinFormsFallback.ConditionalCode, "NativeForms has no MDI: child forms open as windows of their own, and the assignment is kept under #if WINFORMS_ORIGINAL."),
        Enum("AutoValidate"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("Activated", "AutoValidateChanged", "Deactivate", "DpiChanged", "FormClosed", "FormClosing", "HelpButtonClicked", "InputLanguageChanged", "InputLanguageChanging", "Load"),
        ..Same("FormBorderColorChanged", "FormCaptionBackColorChanged", "FormCaptionTextColorChanged", "FormCornerPreferenceChanged"),
        ..Same("MaximizedBoundsChanged", "MaximumSizeChanged", "MinimumSizeChanged", "ResizeBegin", "ResizeEnd", "Shown"),
        ..Same("RightToLeftLayoutChanged"),
      ],
      Methods = [
        ..Same("Validate", "ValidateChildren"),
      ],
    },
    Map("UserControl", "ContainerControl", "UserControl") with {
      Note = "NativeForms' UserControl is a Panel, so the panel's members carry over.",
      Properties = [
        Enum("AutoValidate"),
        Enum("BorderStyle"),
      ],
      Events = [
        ..Same("AutoValidateChanged"),
      ],
      Methods = [
        ..Same("Validate", "ValidateChildren"),
      ],
    },
    Map("Panel", "ScrollableControl", "Panel") with {
      Properties = [
        Enum("BorderStyle"),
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
        Enum("FlatStyle"),
        Drop("UseCompatibleTextRendering", TextRendering),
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
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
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
        Rename("Padding", "ItemPadding", "WinForms' TabControl.Padding is the space around each tab's caption (a Point), not the control's padding."),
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
        Drop("UseVisualStyleBackColor", VisualStyles),
      ],
    },

    // Common controls.
    Map("Button", "ButtonBase", "Button") with {
      Properties = [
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
        ..Same("AutoSize", "UseMnemonic"),
        Enum("BorderStyle"),
        Convert("Image", WinFormsConversion.Image),
        Enum("ImageAlign"),
        Enum("LiveSetting"),
        Enum("TextAlign"),
        Drop("UseCompatibleTextRendering", TextRendering),
      ],
    },
    Map("LinkLabel", "Label", "LinkLabel") with {
      Note = "NativeForms' LinkLabel is a control of its own, not a Label: the label's layout settings do not carry over.",
      Properties = [
        ..Same("LinkVisited"),
        Unsupported("AutoSize", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no AutoSize; it keeps the designed size."),
        Unsupported("UseMnemonic", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no mnemonic."),
        Unsupported("BorderStyle", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no border."),
        Unsupported("Image", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no image."),
        Unsupported("ImageAlign", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no image."),
        Unsupported("TextAlign", WinFormsFallback.ConditionalCode, "A NativeForms LinkLabel has no TextAlign."),
      ],
      Events = [
        Handler("LinkClicked", "EventArgs", "A NativeForms LinkLabel is one link, so the clicked link is not passed."),
      ],
    },
    Map("TextBox", "TextBoxBase", "TextBox") with {
      Properties = [
        ..Same("AcceptsReturn", "PasswordChar", "PlaceholderText", "UseSystemPasswordChar"),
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
        Drop("UseCompatibleTextRendering", TextRendering),
      ],
      Events = [
        ..Same("ItemCheck"),
      ],
    },
    Map("ComboBox", "ListControl", "ComboBox") with {
      Properties = [
        ..Same("DropDownHeight", "DropDownWidth", "IntegralHeight", "ItemHeight", "MaxDropDownItems", "MaxLength", "Sorted"),
        Enum("AutoCompleteMode"),
        Enum("AutoCompleteSource"),
        Enum("DrawMode"),
        Enum("DropDownStyle"),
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
        ..Same("DecimalPlaces", "Increment", "Maximum", "Minimum", "ThousandsSeparator", "Value"),
      ],
      Events = [
        ..Same("ValueChanged"),
      ],
      Methods = [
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
        ..Same("LargeChange", "Maximum", "Minimum", "SmallChange", "TickFrequency", "Value"),
        Enum("Orientation"),
        Enum("TickStyle"),
        ..Same("RightToLeftLayout"),
      ],
      Events = [
        ..Same("Scroll", "ValueChanged"),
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
        ..Same("AllowColumnReorder", "AutoArrange", "BackgroundImageTiled", "CheckBoxes", "FullRowSelect", "GridLines", "GroupImageList", "HideSelection", "HotTracking", "HoverSelection", "LabelEdit", "LabelWrap", "LargeImageList", "MultiSelect", "OwnerDraw", "Scrollable", "ShowGroups", "ShowItemToolTips", "SmallImageList", "StateImageList", "TileSize", "VirtualListSize", "VirtualMode"),
        Enum("Activation"),
        Enum("Alignment"),
        Enum("BorderStyle"),
        Enum("HeaderStyle"),
        Enum("Sorting"),
        Enum("View"),
        ..Same("RightToLeftLayout"),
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
        ..Same("CheckBoxes", "FullRowSelect", "HideSelection", "HotTracking", "ImageIndex", "ImageKey", "ImageList", "Indent", "ItemHeight", "LabelEdit", "LineColor", "PathSeparator", "Scrollable", "SelectedImageIndex", "SelectedImageKey", "ShowLines", "ShowNodeToolTips", "ShowPlusMinus", "ShowRootLines", "StateImageList"),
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
        ..Same("AllowUserToOrderColumns", "AllowUserToResizeColumns", "DataSource", "MultiSelect", "ReadOnly", "ShowCellToolTips", "VirtualMode"),
        Enum("AutoSizeRowsMode"),
        Enum("EditMode"),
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
        ..Same("CellBeginEdit", "CellClick", "CellContentClick", "CellDoubleClick", "CellEndEdit", "CellValidating", "ColumnHeaderMouseClick", "CurrentCellDirtyStateChanged", "RowValidated", "RowValidating", "SelectionChanged"),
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
        Drop("ISupportInitialize.BeginInit", NoIsupportInitialize),
        Drop("ISupportInitialize.EndInit", NoIsupportInitialize),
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
        Unsupported("DataSourceNullValue", WinFormsFallback.ConditionalCode, "Edits write back through the column's setters, which receive the edited value; map an empty entry to the data source's null there."),
      ],
    },
    Map("PropertyGrid", "ContainerControl", "PropertyGrid") with {
      Properties = [
        ..Same("CanShowVisualStyleGlyphs", "CategoryForeColor", "CategorySplitterColor", "CommandsActiveLinkColor", "CommandsBackColor", "CommandsBorderColor", "CommandsDisabledLinkColor", "CommandsForeColor", "CommandsLinkColor", "CommandsVisibleIfAvailable", "DisabledItemForeColor", "HelpBackColor", "HelpBorderColor", "HelpForeColor", "HelpVisible", "LargeButtons", "LineColor", "SelectedItemWithFocusBackColor", "SelectedItemWithFocusForeColor", "ViewBackColor", "ViewBorderColor", "ViewForeColor"),
        Convert("PropertySort", WinFormsConversion.Enum, "NativeForms groups by category in the order the rows are added unless sorted; WinForms' default sorts by category and name, and its designer writes nothing for it."),
        SameWith("SelectedObject", "The object describes itself through IGridEditable instead of reflection: the importer marks each class of the project assigned to it [GridEditable] (and partial), so the source generator writes its rows, and reports any other object."),
        SameWith("ToolbarVisible", "NativeForms hides the toolbar unless asked; WinForms shows it by default, and its designer writes nothing for it."),
        Drop("UseCompatibleTextRendering", TextRendering),
        ..NoScrolling("a property grid").Where(static m => m.Source != "Scroll"),
      ],
      Events = [
        ..Same("PropertySortChanged", "PropertyValueChanged", "SelectedObjectsChanged"),
        new("SelectedGridItemChanged", WinFormsMemberKind.Rename, "SelectedRowChanged", WinFormsConversion.EventArgs,
          "The handler takes SelectedRowChangedEventArgs: OldSelection and NewSelection are rows, whose Label is Name and whose value is Get().", Args: "SelectedRowChangedEventArgs"),
        Drop("PropertyTabChanged", "A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over."),
        ..NoScrolling("a property grid").Where(static m => m.Source == "Scroll"),
      ],
    },
    Map("WebBrowser", "WebBrowserBase", "WebView") with {
      Note = "WebView hosts the platform's browser engine instead of Internet Explorer.",
      Properties = [
        ..Same("AllowNavigation", "ScrollBarsEnabled"),
        Rename("AllowWebBrowserDrop", "AllowExternalDrop"),
        Translate("DocumentText", new() { Set = "{target}.NavigateToString({value});" },
          "Setting it shows the HTML; the engines hand a document's text out only asynchronously (ExecuteScriptAsync)."),
        Rename("IsWebBrowserContextMenuEnabled", "ContextMenuEnabled"),
        Translate("ScriptErrorsSuppressed", new() { Set = "{target}.ScriptDialogsEnabled = !{value};", Get = "!{target}.ScriptDialogsEnabled" },
          "As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines."),
        Convert("Url", WinFormsConversion.Uri),
        Rename("WebBrowserShortcutsEnabled", "ShortcutsEnabled"),
      ],
      Events = [
        Handler("DocumentCompleted", "WebViewNavigatedEventArgs", "The address is a string; raised for the top-level document only, not for each frame."),
        new("FileDownload", WinFormsMemberKind.Rename, "DownloadStarting", WinFormsConversion.EventArgs,
          "The arguments carry the address and file name, and Cancel refuses the download.", Args: "WebViewDownloadStartingEventArgs"),
        Handler("Navigated", "WebViewNavigatedEventArgs", "The address is a string."),
        Handler("Navigating", "WebViewNavigatingEventArgs", "The address is a string."),
        Handler("NewWindow", "WebViewNewWindowEventArgs", "The arguments also carry the address; a request nobody cancels loads in the same view instead of a new window."),
        Handler("ProgressChanged", "WebViewProgressChangedEventArgs", "Out of 100; WebView2 reports only the start and the end of a load."),
      ],
      Methods = [
        Translate("Refresh", new() { Call = "{target}.Reload();" }, "Reloads the page; the refresh options are not passed."),
      ],
    },

    // Menus and tool strips.
    Map("ToolStrip", "ScrollableControl", "ToolStrip") with {
      Properties = [..NoScrolling("a tool strip").Where(static m => m.Source != "Scroll")],
      Events = [..NoScrolling("a tool strip").Where(static m => m.Source == "Scroll")],
      Methods = [
        ..Same("Items.Add", "Items.AddRange"),
      ],
    },
    Map("MenuStrip", "ToolStrip", "MenuStrip") with {
      Events = [
        ..Same("MenuActivate", "MenuDeactivate"),
      ],
    },
    Map("StatusStrip", "ToolStrip", "StatusStrip") with {
      Properties = [
        ..Same("SizingGrip"),
      ],
    },
    Map("ContextMenuStrip", "ToolStripDropDownMenu", "ContextMenuStrip") with {
      Note = "NativeForms' ContextMenuStrip is a component, not a control: the ToolStripDropDown members carry over, the control ones do not.",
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
        Drop("ShowAlways", "Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default."),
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
        Drop("ContainerControl", "Each icon goes into the parent of the control it marks; there is no container to name."),
        Drop("Site", "The design-time site the WinForms designer hosts the component in; NativeForms components are not sited, and InitializeComponent never sets it."),
        Unsupported("DataSource", WinFormsFallback.ConditionalCode, "No currency manager; set the messages from the view model's validation with SetError."),
        Unsupported("DataMember", WinFormsFallback.ConditionalCode, "No currency manager; set the messages from the view model's validation with SetError."),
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
        Unsupported("ImageStream", WinFormsFallback.ConditionalCode, "The images are a binary-serialized stream in the .resx; add them to Images instead."),
      ],
      Methods = [
        Unsupported("Images.SetKeyName", WinFormsFallback.ConditionalCode, "Names belong to the images added in place of ImageStream."),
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
    Map("FontDialog", "CommonDialog", "FontDialog") with {
      Properties = [
        ..Same("AllowScriptChange", "AllowSimulations", "AllowVectorFonts", "AllowVerticalFonts", "Color", "FixedPitchOnly", "FontMustExist", "MaxSize", "MinSize", "ScriptsOnly", "ShowApply", "ShowColor", "ShowEffects", "ShowHelp"),
        Convert("Font", WinFormsConversion.Font),
      ],
      Events = [
        ..Same("Apply"),
      ],
    },

    // No NativeForms counterpart (yet).
    Missing("BindingNavigator", "ToolStrip", WinFormsFallback.Placeholder, "No record navigator; NativeForms binds to view models (Bind) instead of currency managers."),
    Missing("BindingSource", Component, WinFormsFallback.ConditionalCode, "No currency manager; bind to a view model member with Bind."),
    Missing("MdiClient", "Control", WinFormsFallback.Placeholder, "NativeForms has no MDI."),
    Missing("PrintPreviewControl", "Control", WinFormsFallback.Placeholder, "No printing support."),
    Missing("PrintPreviewDialog", "Form", WinFormsFallback.ConditionalCode, "No printing support."),
    Missing("PrintDialog", "CommonDialog", WinFormsFallback.ConditionalCode, "No printing support."),
    Missing("PageSetupDialog", "CommonDialog", WinFormsFallback.ConditionalCode, "No printing support."),
    Missing("System.Drawing.Printing.PrintDocument", Component, WinFormsFallback.ConditionalCode, "No printing support."),
    Missing("ThreadExceptionDialog", "Form", WinFormsFallback.ConditionalCode, "Created in code, not designed; NativeForms has no stock exception dialog."),
    Missing("ToolStripOverflowButton", "ToolStripDropDownButton", WinFormsFallback.ConditionalCode, "Created by the tool strip itself, never designed."),
    Missing("ToolStripOverflow", "ToolStripDropDown", WinFormsFallback.ConditionalCode, "Created by the tool strip itself, never designed."),
    Missing("ToolStripContainer", "ContainerControl", WinFormsFallback.Placeholder, "No tool strip container (docking tool strips at the form's edges) yet."),
    Missing("ToolStripContentPanel", "Panel", WinFormsFallback.Placeholder, "Part of ToolStripContainer."),
    Missing("ToolStripPanel", "ContainerControl", WinFormsFallback.Placeholder, "Part of ToolStripContainer."),
    Missing("ToolStripPanelRow", Component, WinFormsFallback.ConditionalCode, "Part of ToolStripContainer."),
    Missing("DataGridViewComboBoxEditingControl", "ComboBox", WinFormsFallback.ConditionalCode, "Created by DataGridView while a cell is edited, never designed."),
    Missing("DataGridViewTextBoxEditingControl", "TextBox", WinFormsFallback.ConditionalCode, "Created by DataGridView while a cell is edited, never designed."),
    Missing("DataGrid", "Control", WinFormsFallback.Placeholder, "Removed from .NET; use DataGridView."),
    Missing("DataGridTextBox", "TextBox", WinFormsFallback.Placeholder, "Removed from .NET along with DataGrid."),
    Missing("DataGridTableStyle", Component, WinFormsFallback.ConditionalCode, "Removed from .NET along with DataGrid."),
    Missing("DataGridBoolColumn", "DataGridColumnStyle", WinFormsFallback.ConditionalCode, "Removed from .NET along with DataGrid."),
    Missing("DataGridTextBoxColumn", "DataGridColumnStyle", WinFormsFallback.ConditionalCode, "Removed from .NET along with DataGrid."),
    Missing("MainMenu", "Menu", WinFormsFallback.ConditionalCode, "Removed from .NET; use MenuStrip."),
    Missing("ContextMenu", "Menu", WinFormsFallback.ConditionalCode, "Removed from .NET; use ContextMenuStrip."),
    Missing("MenuItem", "Menu", WinFormsFallback.ConditionalCode, "Removed from .NET; use ToolStripMenuItem."),
    Missing("StatusBar", "Control", WinFormsFallback.Placeholder, "Removed from .NET; use StatusStrip."),
    Missing("StatusBarPanel", Component, WinFormsFallback.ConditionalCode, "Removed from .NET; use ToolStripStatusLabel."),
    Missing("ToolBar", "Control", WinFormsFallback.Placeholder, "Removed from .NET; use ToolStrip."),
    Missing("ToolBarButton", Component, WinFormsFallback.ConditionalCode, "Removed from .NET; use ToolStripButton."),
    Missing("System.Windows.Forms.DataVisualization.Charting.Chart", "Control", WinFormsFallback.Placeholder, "No chart control; the WinForms chart is a separate package (System.Windows.Forms.DataVisualization) for .NET Framework."),
  ];

  private static IEnumerable<WinFormsEnumMap> CreateEnums() => [
    EnumMap("AccessibleRole", "AccessibleRole", "Default", "None=", "TitleBar=", "MenuBar", "ScrollBar", "Grip=", "Sound=", "Cursor=", "Caret=", "Alert=", "Window", "Client=", "MenuPopup=", "MenuItem", "ToolTip=", "Application=", "Document=", "Pane", "Chart=", "Dialog=", "Border=", "Grouping", "Separator=", "ToolBar", "StatusBar=", "Table", "ColumnHeader=", "RowHeader=", "Column=", "Row=", "Cell=", "Link", "HelpBalloon=", "Character=", "List", "ListItem", "Outline=Tree", "OutlineItem=", "PageTab", "PropertyPage=", "Indicator=", "Graphic", "StaticText", "Text", "PushButton", "CheckButton", "RadioButton", "ComboBox", "DropList=ComboBox", "ProgressBar", "Dial=", "HotkeyField=", "Slider", "SpinButton=", "Diagram=", "Animation=", "Equation=", "ButtonDropDown=PushButton", "ButtonMenu=PushButton", "ButtonDropDownGrid=PushButton", "WhiteSpace=", "PageTabList", "Clock=", "SplitButton=PushButton", "IpAddress=", "OutlineButton="),
    EnumMap("AnchorStyles", "AnchorStyles", "None", "Top", "Bottom", "Left", "Right"),
    EnumMap("Appearance", "Appearance", "Normal", "Button"),
    EnumMap("AutoCompleteMode", "AutoCompleteMode", "None", "Suggest", "Append", "SuggestAppend"),
    // Browser history, the shell's recently-used list and URLs are Windows shell sources with no
    // cross-platform counterpart; all system sources keep their file-system part.
    EnumMap("AutoCompleteSource", "AutoCompleteSource", "FileSystem", "HistoryList=None", "RecentlyUsedList=None", "AllUrl=None", "AllSystemSources=FileSystem", "FileSystemDirectories", "CustomSource", "None", "ListItems"),
    EnumMap("AutoScaleMode", "AutoScaleMode", "None", "Font", "Dpi", "Inherit"),
    EnumMap("AutoValidate", "AutoValidate", "Disable", "EnablePreventFocusChange", "EnableAllowFocusChange", "Inherit"),
    EnumMap("System.Windows.Forms.Automation.AutomationLiveSetting", "AutomationLiveSetting", "Off", "Polite", "Assertive"),
    EnumMap("Border3DStyle", "Border3DStyle", "Adjust", "Bump", "Etched", "Flat", "Raised", "RaisedInner", "RaisedOuter", "Sunken", "SunkenInner", "SunkenOuter"),
    EnumMap("BorderStyle", "BorderStyle", "None", "FixedSingle", "Fixed3D"),
    EnumMap("CharacterCasing", "CharacterCasing", "Normal", "Upper", "Lower"),
    EnumMap("ColumnHeaderStyle", "ColumnHeaderStyle", "None", "Nonclickable", "Clickable"),
    EnumMap("CheckState", "CheckState", "Unchecked", "Checked", "Indeterminate"),
    EnumMap("ColorDepth", "ColorDepth", "Depth4Bit", "Depth8Bit", "Depth16Bit", "Depth24Bit", "Depth32Bit"),
    EnumMap("ComboBoxStyle", "ComboBoxStyle", "Simple", "DropDown", "DropDownList"),
    EnumMap("System.Drawing.ContentAlignment", "Drawing.ContentAlignment", "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight"),
    EnumMap("DataGridViewAutoSizeRowsMode", "DataGridViewAutoSizeRowsMode", "None", "AllHeaders=", "AllCellsExceptHeaders=AllCells", "AllCells", "DisplayedHeaders=", "DisplayedCellsExceptHeaders=AllCells", "DisplayedCells=AllCells"),
    EnumMap("DataGridViewCellBorderStyle", "DataGridViewCellBorderStyle", "Custom", "Single", "Raised", "Sunken", "None", "SingleVertical", "RaisedVertical", "SunkenVertical", "SingleHorizontal", "RaisedHorizontal", "SunkenHorizontal"),
    EnumMap("DataGridViewColumnHeadersHeightSizeMode", "DataGridViewColumnHeadersHeightSizeMode", "EnableResizing", "DisableResizing", "AutoSize"),
    EnumMap("DataGridViewContentAlignment", "Drawing.ContentAlignment", "NotSet=", "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight"),
    EnumMap("DataGridViewHeaderBorderStyle", "DataGridViewHeaderBorderStyle", "Custom", "Single", "Raised", "Sunken", "None"),
    EnumMap("DataGridViewRowHeadersWidthSizeMode", "DataGridViewRowHeadersWidthSizeMode", "EnableResizing", "DisableResizing", "AutoSizeToAllHeaders", "AutoSizeToDisplayedHeaders", "AutoSizeToFirstHeader"),
    EnumMap("DataGridViewTriState", "DataGridViewTriState", "NotSet", "True", "False"),
    EnumMap("DataGridViewEditMode", "DataGridViewEditMode", "EditOnEnter", "EditOnKeystroke=EditOnKeystrokeOrF2", "EditOnKeystrokeOrF2", "EditOnF2=EditOnKeystrokeOrF2", "EditProgrammatically"),
    EnumMap("DateTimePickerFormat", "DateTimePickerFormat", "Long", "Short", "Time", "Custom"),
    EnumMap("Day", "System.DayOfWeek", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday", "Default="),
    EnumMap("DialogResult", "DialogResult", "None", "OK", "Cancel", "Abort", "Retry", "Ignore", "Yes", "No", "TryAgain=Retry", "Continue="),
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
    EnumMap("FormStartPosition", "FormStartPosition", "Manual", "CenterScreen", "WindowsDefaultLocation=", "WindowsDefaultBounds=", "CenterParent"),
    EnumMap("FormWindowState", "FormWindowState", "Normal", "Minimized", "Maximized"),
    EnumMap("HelpNavigator", "HelpNavigator", "Topic", "TableOfContents", "Index", "Find", "AssociateIndex", "KeywordIndex", "TopicId"),
    EnumMap("ItemActivation", "ItemActivation", "Standard", "OneClick", "TwoClick"),
    EnumMap("ListViewAlignment", "ListViewAlignment", "Default", "Left", "Top", "SnapToGrid"),
    EnumMap("HorizontalAlignment", "Drawing.ContentAlignment", "Left=MiddleLeft", "Right=MiddleRight", "Center=MiddleCenter"),
    EnumMap("ImageLayout", "ImageLayout", "None", "Tile", "Center", "Stretch", "Zoom"),
    EnumMap("InsertKeyMode", "InsertKeyMode", "Default", "Insert", "Overwrite"),
    EnumMap("LeftRightAlignment", "LeftRightAlignment", "Left", "Right"),
    EnumMap("Keys", "Keys", "KeyCode", "Modifiers", "None", "LButton=", "RButton=", "Cancel=", "MButton=", "XButton1=", "XButton2=", "Back", "Tab", "LineFeed=", "Clear=", "Return", "Enter", "ShiftKey", "ControlKey", "Menu", "Pause=", "Capital=", "CapsLock=", "KanaMode=", "HanguelMode=", "HangulMode=", "JunjaMode=", "FinalMode=", "HanjaMode=", "KanjiMode=", "Escape", "IMEConvert=", "IMENonconvert=", "IMEAccept=", "IMEAceept=", "IMEModeChange=", "Space", "Prior=PageUp", "PageUp", "Next=PageDown", "PageDown", "End", "Home", "Left", "Up", "Right", "Down", "Select=", "Print=", "Execute=", "Snapshot=", "PrintScreen=", "Insert", "Delete", "Help=", "D0", "D1", "D2", "D3", "D4", "D5", "D6", "D7", "D8", "D9", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "LWin=", "RWin=", "Apps", "Sleep=", "NumPad0", "NumPad1", "NumPad2", "NumPad3", "NumPad4", "NumPad5", "NumPad6", "NumPad7", "NumPad8", "NumPad9", "Multiply", "Add", "Separator=", "Subtract", "Decimal", "Divide", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12", "F13=", "F14=", "F15=", "F16=", "F17=", "F18=", "F19=", "F20=", "F21=", "F22=", "F23=", "F24=", "NumLock=", "Scroll=", "LShiftKey=ShiftKey", "RShiftKey=ShiftKey", "LControlKey=ControlKey", "RControlKey=ControlKey", "LMenu=Menu", "RMenu=Menu", "BrowserBack=", "BrowserForward=", "BrowserRefresh=", "BrowserStop=", "BrowserSearch=", "BrowserFavorites=", "BrowserHome=", "VolumeMute=", "VolumeDown=", "VolumeUp=", "MediaNextTrack=", "MediaPreviousTrack=", "MediaStop=", "MediaPlayPause=", "LaunchMail=", "SelectMedia=", "LaunchApplication1=", "LaunchApplication2=", "OemSemicolon", "Oem1", "Oemplus", "Oemcomma", "OemMinus", "OemPeriod", "OemQuestion", "Oem2", "Oem3", "Oemtilde", "OemOpenBrackets", "Oem4", "OemPipe", "Oem5", "OemCloseBrackets", "Oem6", "Oem7", "OemQuotes", "Oem8", "Oem102", "OemBackslash", "ProcessKey=", "Packet=", "Attn=", "Crsel=", "Exsel=", "EraseEof=", "Play=", "Zoom=", "NoName=", "Pa1=", "OemClear=", "Shift", "Control", "Alt"),
    EnumMap("LinkBehavior", "LinkBehavior", "SystemDefault", "AlwaysUnderline", "HoverUnderline", "NeverUnderline"),
    EnumMap("MaskFormat", "MaskFormat", "ExcludePromptAndLiterals", "IncludePrompt", "IncludeLiterals", "IncludePromptAndLiterals"),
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
    EnumMap("TabSizeMode", "TabSizeMode", "Normal", "FillToRight", "Fixed"),
    EnumMap("TableLayoutPanelGrowStyle", "TableLayoutPanelGrowStyle", "FixedSize", "AddRows", "AddColumns"),
    EnumMap("TableLayoutPanelCellBorderStyle", "TableLayoutPanelCellBorderStyle", "None", "Single", "Inset=Single", "InsetDouble=Single", "Outset=Single", "OutsetDouble=Single", "OutsetPartial=Single"),
    EnumMap("TextImageRelation", "Drawing.TextImageRelation", "Overlay", "ImageAboveText", "TextAboveImage", "ImageBeforeText", "TextBeforeImage"),
    EnumMap("TickStyle", "TickStyle", "None", "TopLeft", "BottomRight", "Both"),
    EnumMap("ToolStripDropDownDirection", "ToolStripDropDownDirection", "AboveLeft", "AboveRight", "BelowLeft", "BelowRight", "Left", "Right", "Default"),
    EnumMap("ToolStripStatusLabelBorderSides", "ToolStripStatusLabelBorderSides", "None", "Left", "Top", "Right", "Bottom", "All"),
    EnumMap("ToolTipIcon", "ToolTipIcon", "None", "Info", "Warning", "Error"),
    EnumMap("TreeViewDrawMode", "TreeViewDrawMode", "Normal", "OwnerDrawText", "OwnerDrawAll"),
    EnumMap("View", "ListViewView", "LargeIcon", "Details", "SmallIcon", "List", "Tile"),
  ];

  /// <summary>
  /// The ScrollableControl members of a control that never scrolls itself: WinForms hides AutoScroll and
  /// its sizes from the designer on it (Browsable(false)), so it never shows bars and Scroll never fires.
  /// </summary>
  private static IEnumerable<WinFormsMemberMap> NoScrolling(string control) => [
    Drop("AutoScroll", $"WinForms hides it on {control}, which does not scroll its own content."),
    Drop("AutoScrollMargin", $"Only counts while AutoScroll is on, which WinForms hides on {control}: it does not scroll its own content."),
    Drop("AutoScrollMinSize", $"Only counts while AutoScroll is on, which WinForms hides on {control}: it does not scroll its own content."),
    Drop("Scroll", $"{char.ToUpperInvariant(control[0])}{control[1..]} never scrolls its own content, so the event never fires."),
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
  private static WinFormsMemberMap RenameHandler(string source, string target, string args, string note)
    => new(source, WinFormsMemberKind.Rename, target, WinFormsConversion.EventArgs, note, Args: args);

  private static WinFormsMemberMap Drop(string name, string reason) => new(name, WinFormsMemberKind.Drop, Note: reason);

  private static WinFormsMemberMap Unsupported(string name, WinFormsFallback fallback, string reason)
    => new(name, WinFormsMemberKind.Unsupported, Note: reason, Fallback: fallback);

  /// <summary>An enum map; a member is <c>Name</c> (same name), <c>Name=Other</c>, or <c>Name=</c> (no equivalent).</summary>
  private static WinFormsEnumMap EnumMap(string source, string target, params string[] members)
    => new(source.Contains('.', StringComparison.Ordinal) ? source : Forms + source,
      target.StartsWith("System.", StringComparison.Ordinal) ? target : "Hawkynt.NativeForms." + target,
      [.. members.Select(static m => m.IndexOf('=', StringComparison.Ordinal) is var i and >= 0
        ? new KeyValuePair<string, string?>(m[..i], i == m.Length - 1 ? null : m[(i + 1)..])
        : new KeyValuePair<string, string?>(m, m))]);
}
