# Import corpus: mapping coverage

<!-- Generated from tests/import-corpus/baselines and WinFormsMapping by WinFormsMappingTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a baseline or the table. -->

Which rows of the [WinForms mapping](winforms-import.md) the pinned
[import corpus](designer.md#repeating-the-sample-conversions) exercises (#478). A type counts as
tested when the original designer code of a corpus form creates it; a member counts when a converted
corpus form sets or subscribes it. Each member is counted for the type that declares it, so `Font` set on
a `Label` counts for `Control`. Members set only in code-behind are not counted.

40 samples, 137 converted forms and user controls; 49 of
94 mapped designable types are used, 45 are untested.

## Types

| WinForms type | NativeForms type | Corpus forms | Mapped own members used |
|---|---|---:|---|
| `System.Drawing.Printing.PrintDocument` | `Printing.PrintDocument` | 1 | 1 of 6 |
| `System.Windows.Forms.BindingNavigator` | `BindingNavigator` | 0 | 0 of 11 |
| `System.Windows.Forms.BindingSource` | `BindingSource` | 1 | 1 of 14 |
| `System.Windows.Forms.Button` | `Button` | 18 | 1 of 2 |
| `System.Windows.Forms.ButtonBase` (base) | `ButtonBase` | 0 | 3 of 18 |
| `System.Windows.Forms.CheckBox` | `CheckBox` | 3 | 3 of 9 |
| `System.Windows.Forms.CheckedListBox` | `CheckedListBox` | 0 | 0 of 3 |
| `System.Windows.Forms.ColorDialog` | `ColorDialog` | 0 | 0 of 6 |
| `System.Windows.Forms.ColumnHeader` | `ColumnHeader` | 1 | 2 of 7 |
| `System.Windows.Forms.ComboBox` | `ComboBox` | 6 | 2 of 20 |
| `System.Windows.Forms.CommonDialog` (base) | `CommonDialog` | 0 | 0 of 2 |
| `System.Windows.Forms.ContextMenu` | `ContextMenuStrip` | 0 | 0 of 2 |
| `System.Windows.Forms.ContextMenuStrip` | `ContextMenuStrip` | 4 | – |
| `System.Windows.Forms.Control` (base) | `Control` | 0 | 24 of 90 |
| `System.Windows.Forms.DataGrid` | `DataGridView` | 0 | 0 of 19 |
| `System.Windows.Forms.DataGridBoolColumn` | `DataGridViewColumn` | 0 | 0 of 3 |
| `System.Windows.Forms.DataGridColumnStyle` (base) | `DataGridViewColumn` | 0 | 0 of 6 |
| `System.Windows.Forms.DataGridTableStyle` | `DataGridView` | 0 | 0 of 12 |
| `System.Windows.Forms.DataGridTextBoxColumn` | `DataGridViewColumn` | 0 | 0 of 2 |
| `System.Windows.Forms.DataGridView` | `DataGridView` | 8 | 9 of 69 |
| `System.Windows.Forms.DataGridViewCellStyle` | `DataGridViewCellStyle` | 0 | 0 of 12 |
| `System.Windows.Forms.DataVisualization.Charting.Axis` | `Hawkynt.NativeForms.Charting.ChartAxis` | 0 | 0 of 16 |
| `System.Windows.Forms.DataVisualization.Charting.Chart` | `Hawkynt.NativeForms.Charting.Chart` | 0 | 0 of 8 |
| `System.Windows.Forms.DataVisualization.Charting.ChartArea` | `Hawkynt.NativeForms.Charting.ChartArea` | 0 | 0 of 7 |
| `System.Windows.Forms.DataVisualization.Charting.ChartElement` (base) | `Hawkynt.NativeForms.Charting.ChartElement` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.ChartNamedElement` (base) | `Hawkynt.NativeForms.Charting.ChartNamedElement` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.ChartPaintEventArgs` | `Hawkynt.NativeForms.Charting.ChartPaintEventArgs` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.DataPoint` | `Hawkynt.NativeForms.Charting.ChartPoint` | 0 | 0 of 11 |
| `System.Windows.Forms.DataVisualization.Charting.Grid` | `Hawkynt.NativeForms.Charting.ChartGrid` | 0 | 0 of 5 |
| `System.Windows.Forms.DataVisualization.Charting.HitTestResult` | `Hawkynt.NativeForms.Charting.ChartHitTestResult` | 0 | 0 of 6 |
| `System.Windows.Forms.DataVisualization.Charting.LabelStyle` | `Hawkynt.NativeForms.Charting.ChartLabelStyle` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.Legend` | `Hawkynt.NativeForms.Charting.ChartLegend` | 0 | 0 of 7 |
| `System.Windows.Forms.DataVisualization.Charting.Series` | `Hawkynt.NativeForms.Charting.ChartSeries` | 0 | 0 of 20 |
| `System.Windows.Forms.DataVisualization.Charting.Title` | `Hawkynt.NativeForms.Charting.ChartTitle` | 0 | 0 of 7 |
| `System.Windows.Forms.DateTimePicker` | `DateTimePicker` | 0 | 0 of 21 |
| `System.Windows.Forms.DomainUpDown` | `DomainUpDown` | 0 | 0 of 3 |
| `System.Windows.Forms.ErrorProvider` | `ErrorProvider` | 0 | 0 of 6 |
| `System.Windows.Forms.FileDialog` (base) | `FileDialog` | 0 | 2 of 20 |
| `System.Windows.Forms.FlowLayoutPanel` | `FlowLayoutPanel` | 1 | 0 of 2 |
| `System.Windows.Forms.FolderBrowserDialog` | `FolderBrowserDialog` | 0 | 0 of 12 |
| `System.Windows.Forms.FontDialog` | `FontDialog` | 0 | 1 of 16 |
| `System.Windows.Forms.Form` | `Form` | 98 | 22 of 58 |
| `System.Windows.Forms.GroupBox` | `GroupBox` | 2 | 0 of 4 |
| `System.Windows.Forms.HScrollBar` | `HScrollBar` | 1 | – |
| `System.Windows.Forms.HelpProvider` | `HelpProvider` | 0 | 0 of 2 |
| `System.Windows.Forms.ImageList` | `ImageList` | 6 | 1 of 5 |
| `System.Windows.Forms.Label` | `Label` | 48 | 8 of 14 |
| `System.Windows.Forms.LinkLabel` | `LinkLabel` | 1 | 0 of 8 |
| `System.Windows.Forms.ListBox` | `ListBox` | 0 | 0 of 15 |
| `System.Windows.Forms.ListControl` (base) | `ListControl` | 0 | 1 of 16 |
| `System.Windows.Forms.ListView` | `ListView` | 1 | 6 of 53 |
| `System.Windows.Forms.MainMenu` | `MenuStrip` | 0 | 0 of 2 |
| `System.Windows.Forms.MaskedTextBox` | `MaskedTextBox` | 0 | 0 of 23 |
| `System.Windows.Forms.MdiClient` | `MdiClient` | 0 | – |
| `System.Windows.Forms.MenuItem` | `ToolStripMenuItem` | 0 | 0 of 10 |
| `System.Windows.Forms.MenuStrip` | `MenuStrip` | 6 | 1 of 3 |
| `System.Windows.Forms.MonthCalendar` | `MonthCalendar` | 0 | 0 of 21 |
| `System.Windows.Forms.NotifyIcon` | `NotifyIcon` | 0 | 0 of 18 |
| `System.Windows.Forms.NumericUpDown` | `NumericUpDown` | 0 | 0 of 8 |
| `System.Windows.Forms.OpenFileDialog` | `OpenFileDialog` | 3 | 0 of 5 |
| `System.Windows.Forms.PageSetupDialog` | `PageSetupDialog` | 0 | 0 of 9 |
| `System.Windows.Forms.Panel` | `Panel` | 8 | 1 of 4 |
| `System.Windows.Forms.PictureBox` | `PictureBox` | 4 | 1 of 10 |
| `System.Windows.Forms.PrintDialog` | `PrintDialog` | 1 | 1 of 9 |
| `System.Windows.Forms.PrintPreviewControl` | `PrintPreviewControl` | 0 | 0 of 7 |
| `System.Windows.Forms.PrintPreviewDialog` | `PrintPreviewDialog` | 1 | 1 of 1 |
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
| `System.Windows.Forms.ThreadExceptionDialog` | `ThreadExceptionDialog` | 0 | – |
| `System.Windows.Forms.Timer` | `Timer` | 4 | 3 of 4 |
| `System.Windows.Forms.ToolBar` | `ToolStrip` | 0 | 0 of 5 |
| `System.Windows.Forms.ToolBarButton` | `ToolStripButton` | 0 | 0 of 11 |
| `System.Windows.Forms.ToolStrip` | `ToolStrip` | 4 | 1 of 3 |
| `System.Windows.Forms.ToolStripButton` | `ToolStripButton` | 5 | 3 of 5 |
| `System.Windows.Forms.ToolStripComboBox` | `ToolStripComboBox` | 0 | 0 of 16 |
| `System.Windows.Forms.ToolStripControlHost` (base) | `ToolStripControlHost` | 0 | 1 of 8 |
| `System.Windows.Forms.ToolStripDropDown` (base) | `ToolStripDropDown` | 0 | 0 of 7 |
| `System.Windows.Forms.ToolStripDropDownButton` | `ToolStripDropDownButton` | 2 | 0 of 1 |
| `System.Windows.Forms.ToolStripDropDownItem` (base) | `ToolStripDropDownItem` | 0 | 2 of 5 |
| `System.Windows.Forms.ToolStripDropDownMenu` (base) | `ToolStripDropDownMenu` | 0 | 0 of 2 |
| `System.Windows.Forms.ToolStripItem` (base) | `ToolStripItem` | 0 | 7 of 15 |
| `System.Windows.Forms.ToolStripLabel` | `ToolStripLabel` | 1 | 0 of 6 |
| `System.Windows.Forms.ToolStripMenuItem` | `ToolStripMenuItem` | 10 | 4 of 8 |
| `System.Windows.Forms.ToolStripProgressBar` | `ToolStripProgressBarItem` | 0 | 0 of 8 |
| `System.Windows.Forms.ToolStripSeparator` | `ToolStripSeparator` | 6 | – |
| `System.Windows.Forms.ToolStripSplitButton` | `ToolStripSplitButton` | 1 | 0 of 4 |
| `System.Windows.Forms.ToolStripStatusLabel` | `ToolStripStatusLabel` | 3 | 1 of 4 |
| `System.Windows.Forms.ToolStripTextBox` | `ToolStripTextBox` | 1 | 1 of 21 |
| `System.Windows.Forms.ToolTip` | `ToolTip` | 1 | 0 of 17 |
| `System.Windows.Forms.TrackBar` | `TrackBar` | 0 | 0 of 14 |
| `System.Windows.Forms.TreeView` | `TreeView` | 1 | 4 of 39 |
| `System.Windows.Forms.UpDownBase` (base) | `UpDownBase` | 0 | 0 of 7 |
| `System.Windows.Forms.UserControl` | `UserControl` | 4 | 1 of 6 |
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
- `System.Windows.Forms.DataVisualization.Charting.Axis`
- `System.Windows.Forms.DataVisualization.Charting.Chart`
- `System.Windows.Forms.DataVisualization.Charting.ChartArea`
- `System.Windows.Forms.DataVisualization.Charting.ChartPaintEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.DataPoint`
- `System.Windows.Forms.DataVisualization.Charting.Grid`
- `System.Windows.Forms.DataVisualization.Charting.HitTestResult`
- `System.Windows.Forms.DataVisualization.Charting.LabelStyle`
- `System.Windows.Forms.DataVisualization.Charting.Legend`
- `System.Windows.Forms.DataVisualization.Charting.Series`
- `System.Windows.Forms.DataVisualization.Charting.Title`
- `System.Windows.Forms.DateTimePicker`
- `System.Windows.Forms.DomainUpDown`
- `System.Windows.Forms.ErrorProvider`
- `System.Windows.Forms.FolderBrowserDialog`
- `System.Windows.Forms.FontDialog`
- `System.Windows.Forms.HelpProvider`
- `System.Windows.Forms.ListBox`
- `System.Windows.Forms.MainMenu`
- `System.Windows.Forms.MaskedTextBox`
- `System.Windows.Forms.MdiClient`
- `System.Windows.Forms.MenuItem`
- `System.Windows.Forms.MonthCalendar`
- `System.Windows.Forms.NotifyIcon`
- `System.Windows.Forms.NumericUpDown`
- `System.Windows.Forms.PageSetupDialog`
- `System.Windows.Forms.PrintPreviewControl`
- `System.Windows.Forms.SplitterPanel`
- `System.Windows.Forms.StatusBar`
- `System.Windows.Forms.StatusBarPanel`
- `System.Windows.Forms.ThreadExceptionDialog`
- `System.Windows.Forms.ToolBar`
- `System.Windows.Forms.ToolBarButton`
- `System.Windows.Forms.ToolStripComboBox`
- `System.Windows.Forms.ToolStripProgressBar`
- `System.Windows.Forms.TrackBar`

## Untested members

Mapped own members no converted corpus form sets or subscribes, by declaring type.

- `PrintDocument`: `BeginPrint`, `DocumentName`, `OriginAtMargins`, `PrintPage`, `QueryPageSettings`
- `BindingNavigator`: `AddNewItem`, `BindingSource`, `CountItem`, `CountItemFormat`, `DeleteItem`, `MoveFirstItem`, `MoveLastItem`, `MoveNextItem`, `MovePreviousItem`, `PositionItem`, `RefreshItems`
- `BindingSource`: `AddingNew`, `AllowNew`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DataSourceChanged`, `Filter`, `ListChanged`, `PositionChanged`, `Sort`
- `Button`: `AutoSizeMode`
- `ButtonBase`: `AutoEllipsis`, `AutoSizeChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance`, `FlatStyle`, `Image`, `ImageAlign`, `ImageIndex`, `ImageKey`, `ImageList`, `UseMnemonic`
- `CheckBox`: `Appearance`, `AppearanceChanged`, `AutoCheck`, `CheckAlign`, `CheckStateChanged`, `ThreeState`
- `CheckedListBox`: `CheckOnClick`, `ItemCheck`, `ThreeDCheckBoxes`
- `ColorDialog`: `AllowFullOpen`, `AnyColor`, `Color`, `FullOpen`, `ShowHelp`, `SolidColorOnly`
- `ColumnHeader`: `DisplayIndex`, `ImageIndex`, `ImageKey`, `Tag`, `TextAlign`
- `ComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DrawItem`, `DrawMode`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyleChanged`, `DropDownWidth`, `FlatStyle`, `IntegralHeight`, `ItemHeight`, `MaxDropDownItems`, `MaxLength`, `MeasureItem`, `SelectionChangeCommitted`, `Sorted`, `TextUpdate`
- `CommonDialog`: `HelpRequest`, `Tag`
- `ContextMenu`: `Collapse`, `Popup`
- `Control`: `AccessibleDescription`, `AccessibleName`, `AccessibleRole`, `AllowDrop`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageChanged`, `BackgroundImageLayout`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `CausesValidation`, `CausesValidationChanged`, `ChangeUICues`, `ClientSizeChanged`, `ContextMenu`, `ContextMenuStripChanged`, `ControlAdded`, `ControlRemoved`, `Cursor`, `CursorChanged`, `DataContextChanged`, `DockChanged`, `DpiChangedAfterParent`, `DpiChangedBeforeParent`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `EnabledChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `KeyDown`, `KeyUp`, `Layout`, `Leave`, `LocationChanged`, `MarginChanged`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `Move`, `PaddingChanged`, `ParentChanged`, `PreviewKeyDown`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `Resize`, `RightToLeft`, `RightToLeftChanged`, `SystemColorsChanged`, `TabIndexChanged`, `TabStopChanged`, `Tag`, `UseWaitCursor`, `Validated`, `Validating`, `VisibleChanged`
- `DataGrid`: `AllowSorting`, `AlternatingBackColor`, `CaptionBackColor`, `CaptionFont`, `CaptionForeColor`, `CaptionText`, `CaptionVisible`, `ColumnHeadersVisible`, `CurrentCellChanged`, `CurrentRowIndex`, `DataMember`, `DataSource`, `GridLineStyle`, `PreferredColumnWidth`, `PreferredRowHeight`, `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible`, `TableStyles`
- `DataGridBoolColumn`: `FalseValue`, `NullValue`, `TrueValue`
- `DataGridColumnStyle`: `Alignment`, `HeaderText`, `MappingName`, `NullText`, `ReadOnly`, `Width`
- `DataGridTableStyle`: `AllowSorting`, `AlternatingBackColor`, `ColumnHeadersVisible`, `DataGrid`, `GridColumnStyles`, `GridLineStyle`, `MappingName`, `PreferredColumnWidth`, `PreferredRowHeight`, `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible`
- `DataGridTextBoxColumn`: `Format`, `FormatInfo`
- `DataGridView`: `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AutoSizeRowsMode`, `BackgroundColorChanged`, `BorderStyleChanged`, `CellBeginEdit`, `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellDoubleClick`, `CellEndEdit`, `CellErrorTextNeeded`, `CellFormatting`, `CellParsing`, `CellValidated`, `CellValidating`, `CellValueChanged`, `ColumnHeaderMouseClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle`, `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight`, `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode`, `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible`, `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DefaultCellStyleChanged`, `EditMode`, `EditingControlShowing`, `EnableHeadersVisualStyles`, `GridColorChanged`, `RowErrorTextNeeded`, `RowHeadersBorderStyle`, `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle`, `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible`, `RowHeadersWidth`, `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode`, `RowHeadersWidthSizeModeChanged`, `RowTemplate`, `RowValidated`, `RowValidating`, `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `SelectionChanged`, `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `StandardTab`
- `DataGridViewCellStyle`: `Alignment`, `BackColor`, `Font`, `ForeColor`, `Format`, `FormatProvider`, `NullValue`, `Padding`, `SelectionBackColor`, `SelectionForeColor`, `Tag`, `WrapMode`
- `Axis`: `Interval`, `IsLogarithmic`, `IsMarginVisible`, `IsReversed`, `IsStartedFromZero`, `LabelStyle`, `LineColor`, `LineWidth`, `MajorGrid`, `Maximum`, `Minimum`, `MinorGrid`, `Tag`, `Title`, `TitleFont`, `TitleForeColor`
- `Chart`: `BorderlineColor`, `BorderlineDashStyle`, `BorderlineWidth`, `Customize`, `Palette`, `PaletteCustomColors`, `PostPaint`, `PrePaint`
- `ChartArea`: `AxisX`, `AxisY`, `AxisY2`, `BackColor`, `BorderColor`, `BorderWidth`, `Visible`
- `ChartElement`: `Tag`
- `ChartNamedElement`: `Name`
- `ChartPaintEventArgs`: `Chart`
- `DataPoint`: `AxisLabel`, `Color`, `IsEmpty`, `IsValueShownAsLabel`, `Label`, `LegendText`, `MarkerStyle`, `Tag`, `ToolTip`, `XValue`, `YValues`
- `Grid`: `Enabled`, `Interval`, `LineColor`, `LineDashStyle`, `LineWidth`
- `HitTestResult`: `Axis`, `ChartArea`, `ChartElementType`, `Object`, `PointIndex`, `Series`
- `LabelStyle`: `Enabled`, `Font`, `ForeColor`, `Format`
- `Legend`: `BackColor`, `BorderColor`, `BorderWidth`, `Docking`, `Enabled`, `Font`, `ForeColor`
- `Series`: `BorderColor`, `BorderDashStyle`, `BorderWidth`, `ChartArea`, `ChartType`, `Color`, `Enabled`, `Font`, `IsValueShownAsLabel`, `IsVisibleInLegend`, `IsXValueIndexed`, `LabelForeColor`, `LabelFormat`, `Legend`, `LegendText`, `MarkerColor`, `MarkerSize`, `MarkerStyle`, `ToolTip`, `YAxisType`
- `Title`: `Alignment`, `BackColor`, `Docking`, `Font`, `ForeColor`, `Text`, `Visible`
- `DateTimePicker`: `CalendarFont`, `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `CloseUp`, `CustomFormat`, `DropDown`, `DropDownAlign`, `Format`, `FormatChanged`, `MaxDate`, `MinDate`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ShowCheckBox`, `ShowUpDown`, `Value`, `ValueChanged`
- `DomainUpDown`: `SelectedItemChanged`, `Sorted`, `Wrap`
- `ErrorProvider`: `BlinkRate`, `BlinkStyle`, `Icon`, `RightToLeft`, `RightToLeftChanged`, `Tag`
- `FileDialog`: `AddExtension`, `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists`, `CheckPathExists`, `DereferenceLinks`, `FileName`, `FileOk`, `FilterIndex`, `InitialDirectory`, `OkRequiresInteraction`, `RestoreDirectory`, `ShowHelp`, `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions`, `Title`, `ValidateNames`
- `FlowLayoutPanel`: `FlowDirection`, `WrapContents`
- `FolderBrowserDialog`: `AddToRecent`, `AutoUpgradeEnabled`, `Description`, `InitialDirectory`, `Multiselect`, `OkRequiresInteraction`, `RootFolder`, `SelectedPath`, `ShowHiddenFiles`, `ShowNewFolderButton`, `ShowPinnedPlaces`, `UseDescriptionForTitle`
- `FontDialog`: `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`
- `Form`: `Activated`, `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `AutoValidate`, `AutoValidateChanged`, `Deactivate`, `DpiChanged`, `FormBorderColor`, `FormBorderColorChanged`, `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed`, `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButton`, `HelpButtonClicked`, `Icon`, `InputLanguageChanged`, `InputLanguageChanging`, `KeyPreview`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate`, `MdiChildrenMinimizedAnchorBottom`, `Menu`, `MinimumSizeChanged`, `Opacity`, `ResizeBegin`, `ResizeEnd`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `TransparencyKey`
- `GroupBox`: `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `FlatStyle`
- `HelpProvider`: `HelpNamespace`, `Tag`
- `ImageList`: `ColorDepth`, `ImageSize`, `ImageStream`, `Tag`
- `Label`: `AutoEllipsis`, `AutoSizeChanged`, `Image`, `ImageKey`, `LiveSetting`, `TextAlignChanged`
- `LinkLabel`: `ActiveLinkColor`, `DisabledLinkColor`, `LinkArea`, `LinkBehavior`, `LinkClicked`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`
- `ListBox`: `BorderStyle`, `ColumnWidth`, `DrawItem`, `DrawMode`, `HorizontalExtent`, `HorizontalScrollbar`, `IntegralHeight`, `ItemHeight`, `MeasureItem`, `MultiColumn`, `ScrollAlwaysVisible`, `SelectedIndexChanged`, `SelectionMode`, `Sorted`, `UseTabStops`
- `ListControl`: `DataSource`, `DataSourceChanged`, `DisplayMember`, `DisplayMemberChanged`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabledChanged`, `SelectedIndex`, `SelectedValue`, `SelectedValueChanged`, `ValueMember`, `ValueMemberChanged`
- `ListView`: `Activation`, `AfterLabelEdit`, `Alignment`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BorderStyle`, `CacheVirtualItems`, `CheckBoxes`, `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `GridLines`, `GroupCollapsedStateChanged`, `GroupImageList`, `GroupTaskLinkClick`, `HeaderStyle`, `HotTracking`, `HoverSelection`, `ItemActivate`, `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `LabelEdit`, `LabelWrap`, `LargeImageList`, `OwnerDraw`, `RetrieveVirtualItem`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `SelectedIndexChanged`, `ShowGroups`, `ShowItemToolTips`, `SmallImageList`, `Sorting`, `StateImageList`, `TileSize`, `VirtualItemsSelectionRangeChanged`, `VirtualListSize`, `VirtualMode`
- `MainMenu`: `Collapse`, `RightToLeft`
- `MaskedTextBox`: `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `Culture`, `CutCopyMaskFormat`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteModeChanged`, `Mask`, `MaskChanged`, `MaskInputRejected`, `PasswordChar`, `PromptChar`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `SelectedText`, `SkipLiterals`, `TextAlign`, `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`, `UseSystemPasswordChar`
- `MenuItem`: `Checked`, `Click`, `Enabled`, `Index`, `Popup`, `RadioCheck`, `Shortcut`, `ShowShortcut`, `Text`, `Visible`
- `MenuStrip`: `MenuActivate`, `MenuDeactivate`
- `MonthCalendar`: `AnnuallyBoldedDates`, `BoldedDates`, `CalendarDimensions`, `DateChanged`, `DateSelected`, `FirstDayOfWeek`, `MaxDate`, `MaxSelectionCount`, `MinDate`, `MonthlyBoldedDates`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionRange`, `ShowToday`, `ShowTodayCircle`, `ShowWeekNumbers`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`
- `NotifyIcon`: `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip`, `DoubleClick`, `Icon`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `Tag`, `Text`, `Visible`
- `NumericUpDown`: `DecimalPlaces`, `Hexadecimal`, `Increment`, `Maximum`, `Minimum`, `ThousandsSeparator`, `Value`, `ValueChanged`
- `OpenFileDialog`: `Multiselect`, `ReadOnlyChecked`, `SelectReadOnly`, `ShowPreview`, `ShowReadOnly`
- `PageSetupDialog`: `AllowMargins`, `AllowOrientation`, `AllowPaper`, `AllowPrinter`, `Document`, `EnableMetric`, `MinMargins`, `ShowHelp`, `ShowNetwork`
- `Panel`: `AutoSizeChanged`, `AutoSizeMode`, `BorderStyle`
- `PictureBox`: `BorderStyle`, `ErrorImage`, `Image`, `ImageLocation`, `InitialImage`, `LoadCompleted`, `LoadProgressChanged`, `SizeModeChanged`, `WaitOnLoad`
- `PrintDialog`: `AllowCurrentPage`, `AllowPrintToFile`, `AllowSelection`, `AllowSomePages`, `Document`, `PrintToFile`, `ShowHelp`, `ShowNetwork`
- `PrintPreviewControl`: `AutoZoom`, `Columns`, `Document`, `Rows`, `StartPage`, `StartPageChanged`, `Zoom`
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
- `ToolStrip`: `AutoSize`, `AutoSizeChanged`
- `ToolStripButton`: `CheckStateChanged`, `CheckedChanged`
- `ToolStripComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyle`, `DropDownStyleChanged`, `DropDownWidth`, `FlatStyle`, `IntegralHeight`, `MaxDropDownItems`, `MaxLength`, `SelectedIndexChanged`, `Sorted`, `TextChanged`, `TextUpdate`
- `ToolStripControlHost`: `CausesValidation`, `Enter`, `KeyDown`, `KeyUp`, `Leave`, `Validated`, `Validating`
- `ToolStripDropDown`: `AutoClose`, `Closed`, `Closing`, `DefaultDropDownDirection`, `DropShadowEnabled`, `Opened`, `Opening`
- `ToolStripDropDownButton`: `ShowDropDownArrow`
- `ToolStripDropDownItem`: `DropDown`, `DropDownClosed`, `DropDownOpened`
- `ToolStripDropDownMenu`: `ShowCheckMargin`, `ShowImageMargin`
- `ToolStripItem`: `BackgroundImage`, `BackgroundImageLayout`, `EnabledChanged`, `Image`, `RightToLeftAutoMirrorImage`, `TextChanged`, `Visible`, `VisibleChanged`
- `ToolStripLabel`: `ActiveLinkColor`, `IsLink`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`
- `ToolStripMenuItem`: `CheckStateChanged`, `CheckedChanged`, `ShortcutKeyDisplayString`, `ShowShortcutKeys`
- `ToolStripProgressBar`: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `Value`
- `ToolStripSplitButton`: `ButtonClick`, `ButtonDoubleClick`, `DefaultItemChanged`, `DropDownButtonWidth`
- `ToolStripStatusLabel`: `BorderSides`, `BorderStyle`, `LiveSetting`
- `ToolStripTextBox`: `AcceptsTab`, `AcceptsTabChanged`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CharacterCasing`, `HideSelection`, `HideSelectionChanged`, `Lines`, `MaxLength`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `ReadOnly`, `ReadOnlyChanged`, `ShortcutsEnabled`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextChanged`
- `ToolTip`: `Active`, `AutoPopDelay`, `AutomaticDelay`, `BackColor`, `Draw`, `ForeColor`, `InitialDelay`, `IsBalloon`, `OwnerDraw`, `Popup`, `ReshowDelay`, `StripAmpersands`, `Tag`, `ToolTipIcon`, `ToolTipTitle`, `UseAnimation`, `UseFading`
- `TrackBar`: `AutoSize`, `AutoSizeChanged`, `LargeChange`, `Maximum`, `Minimum`, `Orientation`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scroll`, `SmallChange`, `TickFrequency`, `TickStyle`, `Value`, `ValueChanged`
- `TreeView`: `AfterCheck`, `AfterCollapse`, `AfterExpand`, `AfterLabelEdit`, `AfterSelect`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `BorderStyle`, `CheckBoxes`, `DrawMode`, `DrawNode`, `FullRowSelect`, `HideSelection`, `HotTracking`, `ImageKey`, `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `PathSeparator`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageKey`, `ShowLines`, `ShowNodeToolTips`, `ShowPlusMinus`, `ShowRootLines`, `StateImageList`
- `UpDownBase`: `AutoSize`, `AutoSizeChanged`, `BorderStyle`, `InterceptArrowKeys`, `ReadOnly`, `TextAlign`, `UpDownAlign`
- `UserControl`: `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `AutoValidate`, `AutoValidateChanged`
- `WebBrowser`: `AllowNavigation`, `AllowWebBrowserDrop`, `DocumentCompleted`, `DocumentText`, `FileDownload`, `IsWebBrowserContextMenuEnabled`, `Navigated`, `Navigating`, `NewWindow`, `ProgressChanged`, `ScriptErrorsSuppressed`, `ScrollBarsEnabled`, `Url`, `WebBrowserShortcutsEnabled`

## Original against conversion

Each converted WinForms form, running on the Win32 backend, against the same form of the original
project's build (`import-corpus-wide.yml`, visual job; `designer.md` has the details). The score is
the mean SSIM of the client areas, aligned at their top-left corner, times the share of the larger
area both cover: 1 is identical. Controls in place are those within a pixel of their original
bounds, out of the original's visible controls the conversion has. A form whose conversion does not
build is compared through the designer's render; one whose original does not build or open scores
0. The scores only ever tighten (`tests/import-corpus/visual.txt`).

| Sample | Form | Score | Controls in place |
|---|---|---:|---:|
| fctb | `Tester_ConsoleSample.Designer.cs` | 0.000 | 0/0 |
| flexgrid | `MainForm.Designer.cs` | 0.000 | 0/0 |
| localized | `DownloadUpdateDialog.Designer.cs` | 0.000 | 0/0 |
| localized | `RemindLaterDialog.Designer.cs` | 0.000 | 0/0 |
| localized | `UpdateDialog.Designer.cs` | 0.000 | 0/0 |
| extend | `CustomControl1.Designer.cs` | 0.011 | 0/0 |
| fctb | `FastColoredTextBox_Ruler.Designer.cs` | 0.040 | 0/0 |
| binding-grid | `Form1.Designer.cs` | 0.183 | 0/0 |
| painting | `UserControl1.Designer.cs` | 0.238 | 0/0 |
| darkui | `Example_Forms_Docking_DockProperties.Designer.cs` | 0.243 | 0/15 |
| darkui | `Example_Forms_Dialogs_DialogAbout.Designer.cs` | 0.244 | 5/6 |
| usercontrol-guidelines | `UserControl1.Designer.cs` | 0.250 | 0/0 |
| fctb | `Tester_MainForm.Designer.cs` | 0.256 | 0/78 |
| fctb | `Tester_CustomTextSourceSample.Designer.cs` | 0.263 | 2/2 |
| darkui | `Example_Forms_Dialogs_DialogControls.Designer.cs` | 0.287 | 0/31 |
| fctb | `Tester_VisibleRangeChangedDelayedSample.Designer.cs` | 0.310 | 2/2 |
| binding-grid | `Form2.Designer.cs` | 0.315 | 0/0 |
| darkui | `Example_Forms_Docking_DockLayers.Designer.cs` | 0.315 | 0/2 |
| darkui | `Example_Forms_Docking_DockProject.Designer.cs` | 0.318 | 0/1 |
| darkui | `Example_Forms_MainForm.Designer.cs` | 0.319 | 3/5 |
| fctb | `Tester_IMEsample.Designer.cs` | 0.348 | 2/2 |
| print-preview | `Form1.Designer.cs` | 0.350 | 0/2 |
| darkui | `DarkUI_Forms_DarkMessageBox.Designer.cs` | 0.362 | 1/2 |
| docking | `DockSample_DummyPropertyWindow.Designer.cs` | 0.364 | 1/2 |
| darkui | `Example_Forms_Docking_DockHistory.Designer.cs` | 0.369 | 0/1 |
| print-form | `Form1.Designer.cs` | 0.372 | 0/2 |
| print | `Form1.Designer.cs` | 0.380 | 0/2 |
| print-text | `Form1.Designer.cs` | 0.380 | 0/2 |
| darkui | `Example_Forms_Docking_DockConsole.Designer.cs` | 0.395 | 0/1 |
| docking | `DockSample_MainForm.Designer.cs` | 0.447 | 3/4 |
| fctb | `Tester_CustomTextSourceSample2.Designer.cs` | 0.474 | 0/4 |
| material | `MaterialSkinExample_MainForm.Designer.cs` | 0.479 | 6/13 |
| darkui | `DarkUI_Forms_DarkDialog.Designer.cs` | 0.484 | 1/2 |
| fctb | `Tester_CustomStyleSample.Designer.cs` | 0.520 | 2/2 |
| fctb | `Tester_OpenTypeFontSample.Designer.cs` | 0.520 | 8/8 |
| fctb | `Tester_Sandbox.Designer.cs` | 0.524 | 0/2 |
| ookii | `src_Ookii.Dialogs.WinForms_InputDialogForm.designer.cs` | 0.539 | 0/5 |
| fctb | `Tester_SyntaxHighlightingByXmlDescription.Designer.cs` | 0.549 | 1/1 |
| fctb | `Tester_LoggerSample.Designer.cs` | 0.554 | 3/3 |
| fctb | `Tester_PredefinedStylesSample.Designer.cs` | 0.572 | 2/2 |
| grid | `EditingControlHosting_MainForm.Designer.cs` | 0.573 | 0/2 |
| binding-source | `Form3.Designer.cs` | 0.576 | 0/0 |
| binding-source | `Form2.Designer.cs` | 0.584 | 0/0 |
| grid | `JustInTimeDataLoading_MainForm.Designer.cs` | 0.587 | 0/2 |
| fctb | `Tester_CustomHint.Designer.cs` | 0.594 | 3/3 |
| fctb | `Tester_JokeSample.Designer.cs` | 0.594 | 1/1 |
| docking | `DockSample_SplashScreen.Designer.cs` | 0.595 | 0/0 |
| docking | `DockSample_DummyOutputWindow.Designer.cs` | 0.601 | 2/2 |
| grid | `DataGridViewPaging_MainForm.Designer.cs` | 0.603 | 0/3 |
| fctb | `Tester_CustomWordWrapSample.Designer.cs` | 0.610 | 2/2 |
| fctb | `Tester_AutocompleteSample.Designer.cs` | 0.615 | 2/2 |
| fctb | `Tester_DocumentMapSample.Designer.cs` | 0.631 | 3/3 |
| fctb | `Tester_BookmarksSample.Designer.cs` | 0.635 | 2/3 |
| fctb | `Tester_CustomFoldingSample.Designer.cs` | 0.641 | 2/2 |
| fctb | `Tester_AutocompleteSample2.Designer.cs` | 0.646 | 2/2 |
| fctb | `Tester_TooltipSample.Designer.cs` | 0.663 | 2/2 |
| grid | `CustomDataGridViewColumn_MainForm.Designer.cs` | 0.674 | 0/3 |
| fctb | `Tester_SplitSample.Designer.cs` | 0.695 | 5/5 |
| fctb | `Tester_DynamicSyntaxHighlighting.Designer.cs` | 0.708 | 2/2 |
| fctb | `Tester_PowerfulSample.Designer.cs` | 0.715 | 1/2 |
| usercontrol | `ClearableTextBox.Designer.cs` | 0.719 | 3/3 |
| vertical-tabs | `Form1.Designer.cs` | 0.723 | 0/2 |
| fctb | `Tester_MacrosSample.Designer.cs` | 0.734 | 2/2 |
| fctb | `Tester_SimplestSyntaxHighlightingSample.Designer.cs` | 0.736 | 2/2 |
| fctb | `Tester_AutoIndentSample.Designer.cs` | 0.741 | 5/5 |
| fctb | `Tester_GifImageDrawingSample.Designer.cs` | 0.744 | 1/1 |
| fctb | `Tester_HintSample.Designer.cs` | 0.745 | 8/8 |
| fctb | `Tester_LazyLoadingSample.Designer.cs` | 0.749 | 1/3 |
| fctb | `FastColoredTextBox_GoToForm.Designer.cs` | 0.750 | 3/4 |
| grid | `MultipleLayeredColumnHeader_MainForm.Designer.cs` | 0.753 | 0/2 |
| fctb | `Tester_RulerSample.Designer.cs` | 0.756 | 2/2 |
| formatting | `Form1.Designer.cs` | 0.757 | 0/12 |
| fctb | `Tester_AutocompleteSample4.Designer.cs` | 0.764 | 2/2 |
| matching | `MatchingGame_MainForm.Designer.cs` | 0.764 | 0/17 |
| fctb | `Tester_MarkerToolSample.Designer.cs` | 0.768 | 1/1 |
| fctb | `Tester_SimplestCodeFoldingSample.Designer.cs` | 0.773 | 2/2 |
| fctb | `Tester_BilingualHighlighterSample.Designer.cs` | 0.774 | 1/1 |
| fctb | `Tester_ReadOnlyBlocksSample.Designer.cs` | 0.793 | 2/2 |
| fctb | `Tester_HyperlinkSample.Designer.cs` | 0.818 | 1/1 |
| fctb | `Tester_CustomScrollBarsSample.Designer.cs` | 0.821 | 6/6 |
| fctb | `Tester_AutoIndentCharsSample.Designer.cs` | 0.822 | 2/2 |
| extend | `Form1.Designer.cs` | 0.835 | 1/1 |
| graphics | `MainForm.Designer.cs` | 0.838 | 0/9 |
| fctb | `Tester_DiffMergeSample.Designer.cs` | 0.849 | 14/14 |
| docking | `DockSample_DummySolutionExplorer.Designer.cs` | 0.858 | 1/1 |
| fctb | `Tester_PowerfulCSharpEditor.Designer.cs` | 0.860 | 3/6 |
| usercontrol | `Form1.Designer.cs` | 0.866 | 3/3 |
| binding | `Form1.Designer.cs` | 0.872 | 1/3 |
| binding-source | `Form1.Designer.cs` | 0.872 | 1/3 |
| fctb | `Tester_AutocompleteSample3.Designer.cs` | 0.874 | 2/2 |
| docking | `DockSample_AboutDialog.Designer.cs` | 0.884 | 6/6 |
| darkui | `Example_Forms_Docking_DockDocument.Designer.cs` | 0.919 | 2/2 |
| framework | `Form1.Designer.cs` | 0.921 | 0/1 |
| docking | `DockSample_DummyTaskList.Designer.cs` | 0.935 | 1/1 |
| invoke | `FormInvokeSync.Designer.cs` | 0.938 | 0/3 |
| invoke | `FormBackgroundWorker.Designer.cs` | 0.944 | 0/2 |
| painting | `Form1.Designer.cs` | 0.946 | 0/2 |
| docking | `DockSample_DummyDoc.Designer.cs` | 0.950 | 1/1 |
| usercontrol-guidelines | `Form1.Designer.cs` | 0.954 | 0/0 |
| docking | `DockSample_DummyToolbox.Designer.cs` | 0.962 | 2/2 |
| settings | `Form1.Designer.cs` | 0.962 | 2/2 |
| control | `UserControl1.Designer.cs` | 1.000 | 0/0 |
| docking | `DockSample_ToolWindow.Designer.cs` | 1.000 | 0/0 |
