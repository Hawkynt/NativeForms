# Import corpus: mapping coverage

<!-- Generated from tests/import-corpus/baselines and WinFormsMapping by WinFormsMappingTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a baseline or the table. -->

Which rows of the [WinForms mapping](winforms-import.md) the pinned
[import corpus](designer.md#repeating-the-sample-conversions) exercises (#478). A type counts as
tested when the original designer code of a corpus form creates it; a member counts when a converted
corpus form sets or subscribes it. Each member is counted for the type that declares it, so `Font` set on
a `Label` counts for `Control`. Members set only in code-behind are not counted.

40 samples, 129 converted forms and user controls; 46 of
76 mapped designable types are used, 30 are untested.

## Types

| WinForms type | NativeForms type | Corpus forms | Mapped own members used |
|---|---|---:|---|
| `System.Windows.Forms.BindingNavigator` | `BindingNavigator` | 0 | 0 of 11 |
| `System.Windows.Forms.BindingSource` | `BindingSource` | 1 | 0 of 13 |
| `System.Windows.Forms.Button` | `Button` | 18 | 1 of 1 |
| `System.Windows.Forms.ButtonBase` (base) | `ButtonBase` | 0 | 2 of 16 |
| `System.Windows.Forms.CheckBox` | `CheckBox` | 3 | 3 of 9 |
| `System.Windows.Forms.CheckedListBox` | `CheckedListBox` | 0 | 0 of 3 |
| `System.Windows.Forms.ColorDialog` | `ColorDialog` | 0 | 0 of 6 |
| `System.Windows.Forms.ColumnHeader` | `ColumnHeader` | 1 | 2 of 7 |
| `System.Windows.Forms.ComboBox` | `ComboBox` | 6 | 2 of 20 |
| `System.Windows.Forms.CommonDialog` (base) | `CommonDialog` | 0 | 0 of 2 |
| `System.Windows.Forms.ContextMenu` | `ContextMenuStrip` | 0 | 0 of 2 |
| `System.Windows.Forms.ContextMenuStrip` | `ContextMenuStrip` | 4 | – |
| `System.Windows.Forms.Control` (base) | `Control` | 0 | 22 of 88 |
| `System.Windows.Forms.DataGrid` | `DataGridView` | 0 | 0 of 19 |
| `System.Windows.Forms.DataGridBoolColumn` | `DataGridViewColumn` | 0 | 0 of 3 |
| `System.Windows.Forms.DataGridColumnStyle` (base) | `DataGridViewColumn` | 0 | 0 of 6 |
| `System.Windows.Forms.DataGridTableStyle` | `DataGridView` | 0 | 0 of 12 |
| `System.Windows.Forms.DataGridTextBoxColumn` | `DataGridViewColumn` | 0 | 0 of 2 |
| `System.Windows.Forms.DataGridView` | `DataGridView` | 8 | 8 of 54 |
| `System.Windows.Forms.DataGridViewCellStyle` | `DataGridViewCellStyle` | 0 | 0 of 12 |
| `System.Windows.Forms.DateTimePicker` | `DateTimePicker` | 0 | 0 of 21 |
| `System.Windows.Forms.DomainUpDown` | `DomainUpDown` | 0 | 0 of 3 |
| `System.Windows.Forms.ErrorProvider` | `ErrorProvider` | 0 | 0 of 6 |
| `System.Windows.Forms.FileDialog` (base) | `FileDialog` | 0 | 2 of 20 |
| `System.Windows.Forms.FlowLayoutPanel` | `FlowLayoutPanel` | 1 | 0 of 2 |
| `System.Windows.Forms.FolderBrowserDialog` | `FolderBrowserDialog` | 0 | 0 of 12 |
| `System.Windows.Forms.FontDialog` | `FontDialog` | 0 | 0 of 16 |
| `System.Windows.Forms.Form` | `Form` | 91 | 21 of 52 |
| `System.Windows.Forms.GroupBox` | `GroupBox` | 2 | 0 of 1 |
| `System.Windows.Forms.HScrollBar` | `HScrollBar` | 1 | – |
| `System.Windows.Forms.HelpProvider` | `HelpProvider` | 0 | 0 of 2 |
| `System.Windows.Forms.ImageList` | `ImageList` | 6 | 1 of 4 |
| `System.Windows.Forms.Label` | `Label` | 48 | 5 of 7 |
| `System.Windows.Forms.LinkLabel` | `LinkLabel` | 1 | 0 of 2 |
| `System.Windows.Forms.ListBox` | `ListBox` | 0 | 0 of 15 |
| `System.Windows.Forms.ListControl` (base) | `ListControl` | 0 | 0 of 16 |
| `System.Windows.Forms.ListView` | `ListView` | 1 | 6 of 53 |
| `System.Windows.Forms.MainMenu` | `MenuStrip` | 0 | 0 of 2 |
| `System.Windows.Forms.MaskedTextBox` | `MaskedTextBox` | 0 | 0 of 23 |
| `System.Windows.Forms.MenuItem` | `ToolStripMenuItem` | 0 | 0 of 10 |
| `System.Windows.Forms.MenuStrip` | `MenuStrip` | 6 | 0 of 2 |
| `System.Windows.Forms.MonthCalendar` | `MonthCalendar` | 0 | 0 of 21 |
| `System.Windows.Forms.NotifyIcon` | `NotifyIcon` | 0 | 0 of 18 |
| `System.Windows.Forms.NumericUpDown` | `NumericUpDown` | 0 | 0 of 7 |
| `System.Windows.Forms.OpenFileDialog` | `OpenFileDialog` | 3 | 0 of 5 |
| `System.Windows.Forms.Panel` | `Panel` | 8 | 0 of 1 |
| `System.Windows.Forms.PictureBox` | `PictureBox` | 4 | 1 of 10 |
| `System.Windows.Forms.ProgressBar` | `ProgressBar` | 1 | 0 of 8 |
| `System.Windows.Forms.PropertyGrid` | `PropertyGrid` | 1 | 1 of 29 |
| `System.Windows.Forms.RadioButton` | `RadioButton` | 2 | 2 of 6 |
| `System.Windows.Forms.RichTextBox` | `RichTextBox` | 1 | 0 of 14 |
| `System.Windows.Forms.SaveFileDialog` | `SaveFileDialog` | 2 | 0 of 4 |
| `System.Windows.Forms.ScrollBar` (base) | `ScrollBar` | 0 | 1 of 7 |
| `System.Windows.Forms.SplitContainer` | `SplitContainer` | 1 | 1 of 13 |
| `System.Windows.Forms.Splitter` | `Splitter` | 3 | 2 of 5 |
| `System.Windows.Forms.SplitterPanel` | `Panel` | 0 | – |
| `System.Windows.Forms.StatusBar` | `StatusStrip` | 0 | 0 of 3 |
| `System.Windows.Forms.StatusBarPanel` | `ToolStripStatusLabel` | 0 | 0 of 6 |
| `System.Windows.Forms.StatusStrip` | `StatusStrip` | 3 | 0 of 1 |
| `System.Windows.Forms.TabControl` | `TabControl` | 1 | 5 of 18 |
| `System.Windows.Forms.TabPage` | `TabPage` | 2 | 0 of 3 |
| `System.Windows.Forms.TableLayoutPanel` | `TableLayoutPanel` | 3 | 3 of 5 |
| `System.Windows.Forms.TextBox` | `TextBox` | 14 | 1 of 10 |
| `System.Windows.Forms.Timer` | `Timer` | 4 | 3 of 4 |
| `System.Windows.Forms.ToolBar` | `ToolStrip` | 0 | 0 of 5 |
| `System.Windows.Forms.ToolBarButton` | `ToolStripButton` | 0 | 0 of 11 |
| `System.Windows.Forms.ToolStrip` | `ToolStrip` | 4 | 0 of 1 |
| `System.Windows.Forms.ToolStripButton` | `ToolStripButton` | 5 | 3 of 5 |
| `System.Windows.Forms.ToolStripComboBox` | `ToolStripComboBox` | 0 | 0 of 16 |
| `System.Windows.Forms.ToolStripControlHost` (base) | `ToolStripControlHost` | 0 | 1 of 8 |
| `System.Windows.Forms.ToolStripDropDown` (base) | `ToolStripDropDown` | 0 | 0 of 7 |
| `System.Windows.Forms.ToolStripDropDownButton` | `ToolStripDropDownButton` | 2 | 0 of 1 |
| `System.Windows.Forms.ToolStripDropDownItem` (base) | `ToolStripDropDownItem` | 0 | 1 of 5 |
| `System.Windows.Forms.ToolStripDropDownMenu` (base) | `ToolStripDropDownMenu` | 0 | 0 of 2 |
| `System.Windows.Forms.ToolStripItem` (base) | `ToolStripItem` | 0 | 5 of 13 |
| `System.Windows.Forms.ToolStripLabel` | `ToolStripLabel` | 1 | 0 of 6 |
| `System.Windows.Forms.ToolStripMenuItem` | `ToolStripMenuItem` | 10 | 4 of 8 |
| `System.Windows.Forms.ToolStripProgressBar` | `ToolStripProgressBarItem` | 0 | 0 of 8 |
| `System.Windows.Forms.ToolStripSeparator` | `ToolStripSeparator` | 6 | – |
| `System.Windows.Forms.ToolStripSplitButton` | `ToolStripSplitButton` | 1 | 0 of 4 |
| `System.Windows.Forms.ToolStripStatusLabel` | `ToolStripStatusLabel` | 3 | 1 of 4 |
| `System.Windows.Forms.ToolStripTextBox` | `ToolStripTextBox` | 1 | 1 of 21 |
| `System.Windows.Forms.ToolTip` | `ToolTip` | 1 | 0 of 17 |
| `System.Windows.Forms.TrackBar` | `TrackBar` | 0 | 0 of 12 |
| `System.Windows.Forms.TreeView` | `TreeView` | 1 | 4 of 39 |
| `System.Windows.Forms.UpDownBase` (base) | `UpDownBase` | 0 | – |
| `System.Windows.Forms.UserControl` | `UserControl` | 4 | 1 of 3 |
| `System.Windows.Forms.VScrollBar` | `VScrollBar` | 1 | – |
| `System.Windows.Forms.WebBrowser` | `WebView` | 1 | 0 of 14 |

## Untested types

Mapped designable types no corpus form creates.

- `System.Windows.Forms.BindingNavigator`
- `System.Windows.Forms.CheckedListBox`
- `System.Windows.Forms.ColorDialog`
- `System.Windows.Forms.ContextMenu`
- `System.Windows.Forms.DataGrid`
- `System.Windows.Forms.DataGridBoolColumn`
- `System.Windows.Forms.DataGridTableStyle`
- `System.Windows.Forms.DataGridTextBoxColumn`
- `System.Windows.Forms.DataGridViewCellStyle`
- `System.Windows.Forms.DateTimePicker`
- `System.Windows.Forms.DomainUpDown`
- `System.Windows.Forms.ErrorProvider`
- `System.Windows.Forms.FolderBrowserDialog`
- `System.Windows.Forms.FontDialog`
- `System.Windows.Forms.HelpProvider`
- `System.Windows.Forms.ListBox`
- `System.Windows.Forms.MainMenu`
- `System.Windows.Forms.MaskedTextBox`
- `System.Windows.Forms.MenuItem`
- `System.Windows.Forms.MonthCalendar`
- `System.Windows.Forms.NotifyIcon`
- `System.Windows.Forms.NumericUpDown`
- `System.Windows.Forms.SplitterPanel`
- `System.Windows.Forms.StatusBar`
- `System.Windows.Forms.StatusBarPanel`
- `System.Windows.Forms.ToolBar`
- `System.Windows.Forms.ToolBarButton`
- `System.Windows.Forms.ToolStripComboBox`
- `System.Windows.Forms.ToolStripProgressBar`
- `System.Windows.Forms.TrackBar`

## Untested members

Mapped own members no converted corpus form sets or subscribes, by declaring type.

- `BindingNavigator`: `AddNewItem`, `BindingSource`, `CountItem`, `CountItemFormat`, `DeleteItem`, `MoveFirstItem`, `MoveLastItem`, `MoveNextItem`, `MovePreviousItem`, `PositionItem`, `RefreshItems`
- `BindingSource`: `AddingNew`, `AllowNew`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DataSourceChanged`, `Filter`, `ListChanged`, `PositionChanged`, `Sort`
- `ButtonBase`: `AutoEllipsis`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance`, `FlatStyle`, `Image`, `ImageAlign`, `ImageIndex`, `ImageKey`, `ImageList`, `UseMnemonic`
- `CheckBox`: `Appearance`, `AppearanceChanged`, `AutoCheck`, `CheckAlign`, `CheckStateChanged`, `ThreeState`
- `CheckedListBox`: `CheckOnClick`, `ItemCheck`, `ThreeDCheckBoxes`
- `ColorDialog`: `AllowFullOpen`, `AnyColor`, `Color`, `FullOpen`, `ShowHelp`, `SolidColorOnly`
- `ColumnHeader`: `DisplayIndex`, `ImageIndex`, `ImageKey`, `Tag`, `TextAlign`
- `ComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DrawItem`, `DrawMode`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyleChanged`, `DropDownWidth`, `FlatStyle`, `IntegralHeight`, `ItemHeight`, `MaxDropDownItems`, `MaxLength`, `MeasureItem`, `SelectionChangeCommitted`, `Sorted`, `TextUpdate`
- `CommonDialog`: `HelpRequest`, `Tag`
- `ContextMenu`: `Collapse`, `Popup`
- `Control`: `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AllowDrop`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageChanged`, `BackgroundImageLayout`, `BackgroundImageLayoutChanged`, `CausesValidation`, `CausesValidationChanged`, `ChangeUICues`, `ClientSizeChanged`, `ContextMenu`, `ContextMenuStripChanged`, `ControlAdded`, `ControlRemoved`, `Cursor`, `CursorChanged`, `DataContextChanged`, `DockChanged`, `DpiChangedAfterParent`, `DpiChangedBeforeParent`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `Enabled`, `EnabledChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `KeyDown`, `KeyUp`, `Layout`, `Leave`, `LocationChanged`, `MarginChanged`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `Move`, `PaddingChanged`, `ParentChanged`, `PreviewKeyDown`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `Resize`, `RightToLeft`, `RightToLeftChanged`, `SystemColorsChanged`, `TabIndexChanged`, `TabStopChanged`, `Tag`, `UseWaitCursor`, `Validated`, `Validating`, `VisibleChanged`
- `DataGrid`: `AllowSorting`, `AlternatingBackColor`, `CaptionBackColor`, `CaptionFont`, `CaptionForeColor`, `CaptionText`, `CaptionVisible`, `ColumnHeadersVisible`, `CurrentCellChanged`, `CurrentRowIndex`, `DataMember`, `DataSource`, `GridLineStyle`, `PreferredColumnWidth`, `PreferredRowHeight`, `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible`, `TableStyles`
- `DataGridBoolColumn`: `FalseValue`, `NullValue`, `TrueValue`
- `DataGridColumnStyle`: `Alignment`, `HeaderText`, `MappingName`, `NullText`, `ReadOnly`, `Width`
- `DataGridTableStyle`: `AllowSorting`, `AlternatingBackColor`, `ColumnHeadersVisible`, `DataGrid`, `GridColumnStyles`, `GridLineStyle`, `MappingName`, `PreferredColumnWidth`, `PreferredRowHeight`, `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible`
- `DataGridTextBoxColumn`: `Format`, `FormatInfo`
- `DataGridView`: `AllowUserToOrderColumns`, `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AutoSizeRowsMode`, `BackgroundColorChanged`, `BorderStyleChanged`, `CellBeginEdit`, `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellDoubleClick`, `CellEndEdit`, `CellValidating`, `ColumnHeaderMouseClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle`, `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight`, `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode`, `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible`, `CurrentCellDirtyStateChanged`, `DataSource`, `DefaultCellStyleChanged`, `EditMode`, `EnableHeadersVisualStyles`, `GridColorChanged`, `RowHeadersBorderStyle`, `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle`, `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible`, `RowHeadersWidth`, `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode`, `RowHeadersWidthSizeModeChanged`, `RowTemplate`, `RowValidated`, `RowValidating`, `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `SelectionChanged`, `ShowCellToolTips`
- `DataGridViewCellStyle`: `Alignment`, `BackColor`, `Font`, `ForeColor`, `Format`, `FormatProvider`, `NullValue`, `Padding`, `SelectionBackColor`, `SelectionForeColor`, `Tag`, `WrapMode`
- `DateTimePicker`: `CalendarFont`, `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `CloseUp`, `CustomFormat`, `DropDown`, `DropDownAlign`, `Format`, `FormatChanged`, `MaxDate`, `MinDate`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ShowCheckBox`, `ShowUpDown`, `Value`, `ValueChanged`
- `DomainUpDown`: `SelectedItemChanged`, `Sorted`, `Wrap`
- `ErrorProvider`: `BlinkRate`, `BlinkStyle`, `Icon`, `RightToLeft`, `RightToLeftChanged`, `Tag`
- `FileDialog`: `AddExtension`, `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists`, `CheckPathExists`, `DereferenceLinks`, `FileName`, `FileOk`, `FilterIndex`, `InitialDirectory`, `OkRequiresInteraction`, `RestoreDirectory`, `ShowHelp`, `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions`, `Title`, `ValidateNames`
- `FlowLayoutPanel`: `FlowDirection`, `WrapContents`
- `FolderBrowserDialog`: `AddToRecent`, `AutoUpgradeEnabled`, `Description`, `InitialDirectory`, `Multiselect`, `OkRequiresInteraction`, `RootFolder`, `SelectedPath`, `ShowHiddenFiles`, `ShowNewFolderButton`, `ShowPinnedPlaces`, `UseDescriptionForTitle`
- `FontDialog`: `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `Color`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`
- `Form`: `Activated`, `AutoValidate`, `AutoValidateChanged`, `Deactivate`, `DpiChanged`, `FormBorderColor`, `FormBorderColorChanged`, `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed`, `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButton`, `HelpButtonClicked`, `Icon`, `InputLanguageChanged`, `InputLanguageChanging`, `KeyPreview`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `Menu`, `MinimumSizeChanged`, `Opacity`, `ResizeBegin`, `ResizeEnd`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `TransparencyKey`
- `GroupBox`: `FlatStyle`
- `HelpProvider`: `HelpNamespace`, `Tag`
- `ImageList`: `ColorDepth`, `ImageSize`, `Tag`
- `Label`: `Image`, `LiveSetting`
- `LinkLabel`: `LinkClicked`, `LinkVisited`
- `ListBox`: `BorderStyle`, `ColumnWidth`, `DrawItem`, `DrawMode`, `HorizontalExtent`, `HorizontalScrollbar`, `IntegralHeight`, `ItemHeight`, `MeasureItem`, `MultiColumn`, `ScrollAlwaysVisible`, `SelectedIndexChanged`, `SelectionMode`, `Sorted`, `UseTabStops`
- `ListControl`: `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabled`, `FormattingEnabledChanged`, `SelectedIndex`, `SelectedValue`, `SelectedValueChanged`, `ValueMember`, `ValueMemberChanged`
- `ListView`: `Activation`, `AfterLabelEdit`, `Alignment`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BorderStyle`, `CacheVirtualItems`, `CheckBoxes`, `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `GridLines`, `GroupCollapsedStateChanged`, `GroupImageList`, `GroupTaskLinkClick`, `HeaderStyle`, `HotTracking`, `HoverSelection`, `ItemActivate`, `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `LabelEdit`, `LabelWrap`, `LargeImageList`, `OwnerDraw`, `RetrieveVirtualItem`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `SelectedIndexChanged`, `ShowGroups`, `ShowItemToolTips`, `SmallImageList`, `Sorting`, `StateImageList`, `TileSize`, `VirtualItemsSelectionRangeChanged`, `VirtualListSize`, `VirtualMode`
- `MainMenu`: `Collapse`, `RightToLeft`
- `MaskedTextBox`: `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `Culture`, `CutCopyMaskFormat`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteModeChanged`, `Mask`, `MaskChanged`, `MaskInputRejected`, `PasswordChar`, `PromptChar`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `SelectedText`, `SkipLiterals`, `TextAlign`, `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`, `UseSystemPasswordChar`
- `MenuItem`: `Checked`, `Click`, `Enabled`, `Index`, `Popup`, `RadioCheck`, `Shortcut`, `ShowShortcut`, `Text`, `Visible`
- `MenuStrip`: `MenuActivate`, `MenuDeactivate`
- `MonthCalendar`: `AnnuallyBoldedDates`, `BoldedDates`, `CalendarDimensions`, `DateChanged`, `DateSelected`, `FirstDayOfWeek`, `MaxDate`, `MaxSelectionCount`, `MinDate`, `MonthlyBoldedDates`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionRange`, `ShowToday`, `ShowTodayCircle`, `ShowWeekNumbers`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`
- `NotifyIcon`: `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip`, `DoubleClick`, `Icon`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `Tag`, `Text`, `Visible`
- `NumericUpDown`: `DecimalPlaces`, `Increment`, `Maximum`, `Minimum`, `ThousandsSeparator`, `Value`, `ValueChanged`
- `OpenFileDialog`: `Multiselect`, `ReadOnlyChecked`, `SelectReadOnly`, `ShowPreview`, `ShowReadOnly`
- `Panel`: `BorderStyle`
- `PictureBox`: `BorderStyle`, `ErrorImage`, `Image`, `ImageLocation`, `InitialImage`, `LoadCompleted`, `LoadProgressChanged`, `SizeModeChanged`, `WaitOnLoad`
- `ProgressBar`: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `Value`
- `PropertyGrid`: `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsBorderColor`, `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisibleIfAvailable`, `DisabledItemForeColor`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `LargeButtons`, `PropertySort`, `PropertySortChanged`, `PropertyValueChanged`, `SelectedGridItemChanged`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `SelectedObject`, `SelectedObjectsChanged`, `ToolbarVisible`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`
- `RadioButton`: `Appearance`, `AppearanceChanged`, `AutoCheck`, `CheckAlign`
- `RichTextBox`: `AutoWordSelection`, `BulletIndent`, `ContentsResized`, `DetectUrls`, `EnableAutoDragDrop`, `HScroll`, `LinkClicked`, `Protected`, `RightMargin`, `ScrollBars`, `SelectionChanged`, `ShowSelectionMargin`, `VScroll`, `ZoomFactor`
- `SaveFileDialog`: `CheckWriteAccess`, `CreatePrompt`, `ExpandedMode`, `OverwritePrompt`
- `ScrollBar`: `LargeChange`, `Maximum`, `Minimum`, `SmallChange`, `Value`, `ValueChanged`
- `SplitContainer`: `BorderStyle`, `FixedPanel`, `IsSplitterFixed`, `Orientation`, `Panel1Collapsed`, `Panel1MinSize`, `Panel2Collapsed`, `Panel2MinSize`, `SplitterIncrement`, `SplitterMoved`, `SplitterMoving`, `SplitterWidth`
- `Splitter`: `MinExtra`, `SplitterMoved`, `SplitterMoving`
- `StatusBar`: `PanelClick`, `ShowPanels`, `SizingGrip`
- `StatusBarPanel`: `AutoSize`, `BorderStyle`, `Icon`, `Tag`, `Text`, `ToolTipText`
- `StatusStrip`: `SizingGrip`
- `TabControl`: `Appearance`, `Deselected`, `Deselecting`, `DrawItem`, `HotTrack`, `ImageList`, `Padding`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Selected`, `SelectedIndexChanged`, `Selecting`, `ShowToolTips`
- `TabPage`: `ImageIndex`, `ImageKey`, `ToolTipText`
- `TableLayoutPanel`: `CellPaint`, `GrowStyle`
- `TextBox`: `AcceptsReturn`, `AutoCompleteMode`, `AutoCompleteSource`, `CharacterCasing`, `PasswordChar`, `PlaceholderText`, `TextAlign`, `TextAlignChanged`, `UseSystemPasswordChar`
- `Timer`: `Tag`
- `ToolBar`: `ButtonClick`, `ButtonDropDown`, `DropDownArrows`, `ImageList`, `ShowToolTips`
- `ToolBarButton`: `DropDownMenu`, `Enabled`, `ImageIndex`, `ImageKey`, `PartialPush`, `Pushed`, `Style`, `Tag`, `Text`, `ToolTipText`, `Visible`
- `ToolStrip`: `ImageList`
- `ToolStripButton`: `CheckStateChanged`, `CheckedChanged`
- `ToolStripComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle`, `DropDownStyleChanged`, `DropDownWidth`, `FlatStyle`, `IntegralHeight`, `MaxDropDownItems`, `MaxLength`, `SelectedIndexChanged`, `Sorted`, `TextChanged`, `TextUpdate`
- `ToolStripControlHost`: `CausesValidation`, `Enter`, `KeyDown`, `KeyUp`, `Leave`, `Validated`, `Validating`
- `ToolStripDropDown`: `AutoClose`, `Closed`, `Closing`, `DefaultDropDownDirection`, `DropShadowEnabled`, `Opened`, `Opening`
- `ToolStripDropDownButton`: `ShowDropDownArrow`
- `ToolStripDropDownItem`: `DropDown`, `DropDownClosed`, `DropDownItemClicked`, `DropDownOpened`
- `ToolStripDropDownMenu`: `ShowCheckMargin`, `ShowImageMargin`
- `ToolStripItem`: `BackgroundImage`, `BackgroundImageLayout`, `EnabledChanged`, `Image`, `RightToLeftAutoMirrorImage`, `TextChanged`, `Visible`, `VisibleChanged`
- `ToolStripLabel`: `ActiveLinkColor`, `IsLink`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`
- `ToolStripMenuItem`: `CheckStateChanged`, `CheckedChanged`, `ShortcutKeyDisplayString`, `ShowShortcutKeys`
- `ToolStripProgressBar`: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `Value`
- `ToolStripSplitButton`: `ButtonClick`, `ButtonDoubleClick`, `DefaultItemChanged`, `DropDownButtonWidth`
- `ToolStripStatusLabel`: `BorderSides`, `BorderStyle`, `LiveSetting`
- `ToolStripTextBox`: `AcceptsTab`, `AcceptsTabChanged`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CharacterCasing`, `HideSelection`, `HideSelectionChanged`, `Lines`, `MaxLength`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `ReadOnly`, `ReadOnlyChanged`, `ShortcutsEnabled`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextChanged`
- `ToolTip`: `Active`, `AutoPopDelay`, `AutomaticDelay`, `BackColor`, `Draw`, `ForeColor`, `InitialDelay`, `IsBalloon`, `OwnerDraw`, `Popup`, `ReshowDelay`, `StripAmpersands`, `Tag`, `ToolTipIcon`, `ToolTipTitle`, `UseAnimation`, `UseFading`
- `TrackBar`: `LargeChange`, `Maximum`, `Minimum`, `Orientation`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scroll`, `SmallChange`, `TickFrequency`, `TickStyle`, `Value`, `ValueChanged`
- `TreeView`: `AfterCheck`, `AfterCollapse`, `AfterExpand`, `AfterLabelEdit`, `AfterSelect`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `BorderStyle`, `CheckBoxes`, `DrawMode`, `DrawNode`, `FullRowSelect`, `HideSelection`, `HotTracking`, `ImageKey`, `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `PathSeparator`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageKey`, `ShowLines`, `ShowNodeToolTips`, `ShowPlusMinus`, `ShowRootLines`, `StateImageList`
- `UserControl`: `AutoValidate`, `AutoValidateChanged`
- `WebBrowser`: `AllowNavigation`, `AllowWebBrowserDrop`, `DocumentCompleted`, `DocumentText`, `FileDownload`, `IsWebBrowserContextMenuEnabled`, `Navigated`, `Navigating`, `NewWindow`, `ProgressChanged`, `ScriptErrorsSuppressed`, `ScrollBarsEnabled`, `Url`, `WebBrowserShortcutsEnabled`
