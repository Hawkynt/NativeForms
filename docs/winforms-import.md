# Importing WinForms: the mapping

<!-- Generated from WinFormsMapping (NativeForms.Design/Import) by WinFormsMappingTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing the table. -->

How System.Windows.Forms maps to NativeForms (#235): the table every step of the WinForms importer (#178)
reads. Mapping version 1; the WinForms side is checked against
`Microsoft.WindowsDesktop.App.Ref` 10.0.14, the NativeForms side against the toolkit catalog
and assembly. The catalog lists what the designer can set: a member WinForms only reads
(`DataGridView.SelectedRows`) maps onto a toolkit getter, and one WinForms sets needs a toolkit setter.

A type's own members are the properties and events it declares that the WinForms designer offers (plus
any the table lists, such as `Name`); inherited ones are counted where they are declared.

- **mapped**: every own member carries over, or is dropped without a visible difference;
- **partial**: some own members have no counterpart yet (listed under the type);
- **unsupported**: NativeForms has no such type, and the fallback applies.

Every member ends in one tier, in this order of preference (#434, principle 7):

- **native**: the toolkit has it, under the same name, renamed, or with a converted value (listed as
  *mapped*);
- **translate**: a rule rewrites it into toolkit code, in `InitializeComponent` and in code-behind: other
  members, several statements, or an event subscription through an adapter that hands the original
  handler the arguments it expects (listed as *translated*, with the rule);
- **compat**: it keeps its WinForms shape and the `Hawkynt.NativeForms.WinForms` package serves it on top
  of the toolkit; a converted project references the package only when it uses such a member;
- **drop**: left out, with the reason nothing visible or behavioural is lost.

*Unsupported* members and those *not mapped yet* are temporary; a test keeps the counts from getting worse
(`WinFormsCoverage.baseline`).

Fallbacks (owner decision on #177): a control becomes a **placeholder** panel that names the original
type, so the layout survives; other code is kept under **`#if WINFORMS_ORIGINAL`**; a **shim** stands in
only where its behaviour is clear.

## Summary

| Status | Types |
| --- | ---: |
| mapped | 170 |
| partial | 1 |
| unsupported | 3 |

| Tier | Members |
| --- | ---: |
| native | 1998 |
| translate | 80 |
| compat | 140 |
| drop | 149 |
| unsupported | 0 |
| not mapped yet | 6 |

| WinForms | NativeForms | Status | Properties | Events |
| --- | --- | --- | ---: | ---: |
| `AnnotationGroup` | `Hawkynt.NativeForms.Charting.ChartAnnotationGroup` | mapped | 1/1 | – |
| `AnnotationPathPoint` | `Hawkynt.NativeForms.Charting.AnnotationPathPoint` | mapped | 2/2 | – |
| `AnnotationPositionChangingEventArgs` | `Hawkynt.NativeForms.Charting.ChartAnnotationPositionChangingEventArgs` | mapped | 9/9 | – |
| `ArrowAnnotation` | `Hawkynt.NativeForms.Charting.ArrowAnnotation` | mapped | 2/2 | – |
| `Axis` | `Hawkynt.NativeForms.Charting.ChartAxis` | mapped | 43/43 | – |
| `AxisScaleBreakStyle` | `Hawkynt.NativeForms.Charting.ChartScaleBreakStyle` | mapped | 9/9 | – |
| `AxisScaleView` | `Hawkynt.NativeForms.Charting.ChartScaleView` | mapped | 13/13 | – |
| `AxisScrollBar` | `Hawkynt.NativeForms.Charting.ChartScrollBar` | mapped | 10/10 | – |
| `BindingNavigator` | `BindingNavigator` | mapped | 10/10 | 1/1 |
| `BindingSource` | `BindingSource` | mapped | 5/5 | 9/9 |
| `Border3DAnnotation` | `Hawkynt.NativeForms.Charting.Border3DAnnotation` | mapped | 1/1 | – |
| `BorderSkin` | `Hawkynt.NativeForms.Charting.ChartBorderSkin` | mapped | 13/13 | – |
| `Button` | `Button` | mapped | 2/2 | – |
| `CalloutAnnotation` | `Hawkynt.NativeForms.Charting.CalloutAnnotation` | mapped | 2/2 | – |
| `Chart` | `Hawkynt.NativeForms.Charting.Chart` | mapped | 24/24 | 15/15 |
| `ChartArea` | `Hawkynt.NativeForms.Charting.ChartArea` | mapped | 28/28 | – |
| `ChartArea3DStyle` | `Hawkynt.NativeForms.Charting.ChartArea3DStyle` | mapped | 10/10 | – |
| `ChartGraphics` | `Hawkynt.NativeForms.Charting.ChartGraphics` | mapped | 1/1 | – |
| `ChartPaintEventArgs` | `Hawkynt.NativeForms.Charting.ChartPaintEventArgs` | mapped | 4/4 | – |
| `ChartSerializer` | `Hawkynt.NativeForms.Charting.ChartSerializer` | mapped | 7/7 | – |
| `CheckBox` | `CheckBox` | mapped | 6/6 | 3/3 |
| `CheckedListBox` | `CheckedListBox` | mapped | 3/3 | 1/1 |
| `ColorDialog` | `ColorDialog` | mapped | 6/6 | – |
| `ColumnHeader` | `ColumnHeader` | mapped | 7/7 | – |
| `ComboBox` | `ComboBox` | mapped | 14/14 | 8/8 |
| `ContextMenu` | `ContextMenuStrip` | mapped | 1/1 | 2/2 |
| `ContextMenuStrip` | `ContextMenuStrip` | mapped | – | – |
| `Cursor` | `Hawkynt.NativeForms.Charting.ChartCursor` | mapped | 15/15 | – |
| `CursorEventArgs` | `Hawkynt.NativeForms.Charting.ChartCursorEventArgs` | mapped | 5/5 | – |
| `CustomLabel` | `Hawkynt.NativeForms.Charting.ChartCustomLabel` | mapped | 9/9 | – |
| `DataGrid` | `DataGridView` | mapped | 38/38 | 14/14 |
| `DataGridBoolColumn` | `DataGridViewColumn` | mapped | 4/4 | 3/3 |
| `DataGridTableStyle` | `DataGridView` | mapped | 22/22 | 20/20 |
| `DataGridTextBox` | – | unsupported | 0/1 | – |
| `DataGridTextBoxColumn` | `DataGridViewColumn` | mapped | 3/3 | – |
| `DataGridView` | `DataGridView` | mapped | 50/50 | 117/117 |
| `DataGridViewButtonColumn` | `DataGridViewColumn` | mapped | 3/3 | – |
| `DataGridViewCell` | `DataGridViewCell` | mapped | 14/14 | – |
| `DataGridViewCellCollection` | `DataGridViewCellCollection` | mapped | 1/1 | 1/1 |
| `DataGridViewCellStyle` | `DataGridViewCellStyle` | mapped | 13/13 | – |
| `DataGridViewCheckBoxColumn` | `DataGridViewColumn` | mapped | 5/5 | – |
| `DataGridViewColumn` | `DataGridViewColumn` | mapped | 21/21 | – |
| `DataGridViewColumnCollection` | `DataGridViewColumnCollection` | mapped | 1/1 | 1/1 |
| `DataGridViewColumnHeaderCell` | `DataGridViewColumnHeaderCell` | mapped | 5/5 | – |
| `DataGridViewComboBoxColumn` | `DataGridViewColumn` | mapped | 11/11 | – |
| `DataGridViewComboBoxEditingControl` | `DataGridViewComboBoxEditingControl` | mapped | 4/4 | – |
| `DataGridViewImageColumn` | `DataGridViewColumn` | mapped | 5/5 | – |
| `DataGridViewLinkColumn` | `DataGridViewColumn` | mapped | 7/7 | – |
| `DataGridViewRow` | `DataGridViewRow` | mapped | 13/13 | – |
| `DataGridViewRowCollection` | `DataGridViewRowCollection` | mapped | 1/1 | 1/1 |
| `DataGridViewRowHeaderCell` | `DataGridViewRowHeaderCell` | mapped | 5/5 | – |
| `DataGridViewSelectedCellCollection` | `DataGridViewSelectedCellCollection` | mapped | 1/1 | – |
| `DataGridViewSelectedColumnCollection` | `DataGridViewSelectedColumnCollection` | mapped | 1/1 | – |
| `DataGridViewSelectedRowCollection` | `DataGridViewSelectedRowCollection` | mapped | 1/1 | – |
| `DataGridViewTextBoxColumn` | `DataGridViewColumn` | mapped | 2/2 | – |
| `DataGridViewTextBoxEditingControl` | `DataGridViewTextBoxEditingControl` | mapped | 4/4 | – |
| `DataManipulator` | `Hawkynt.NativeForms.Charting.ChartDataManipulator` | mapped | 4/4 | – |
| `DataPoint` | `Hawkynt.NativeForms.Charting.ChartPoint` | mapped | 40/40 | – |
| `DataPointComparer` | `Hawkynt.NativeForms.Charting.ChartPointComparer` | mapped | – | – |
| `DateTimePicker` | `DateTimePicker` | mapped | 16/16 | 5/5 |
| `DomainUpDown` | `DomainUpDown` | mapped | 3/3 | 1/1 |
| `ElementPosition` | `Hawkynt.NativeForms.Charting.ChartElementPosition` | mapped | 8/8 | – |
| `EllipseAnnotation` | `Hawkynt.NativeForms.Charting.EllipseAnnotation` | mapped | – | – |
| `ErrorProvider` | `ErrorProvider` | mapped | 9/9 | 1/1 |
| `FlatButtonAppearance` | `Hawkynt.NativeForms.WinForms.FlatButtonAppearance` | mapped | 5/5 | – |
| `FlowLayoutPanel` | `FlowLayoutPanel` | mapped | 2/2 | – |
| `FolderBrowserDialog` | `FolderBrowserDialog` | mapped | 12/12 | – |
| `FontDialog` | `FontDialog` | mapped | 15/15 | 1/1 |
| `Form` | `Form` | mapped | 38/38 | 27/27 |
| `Grid` | `Hawkynt.NativeForms.Charting.ChartGrid` | mapped | 8/8 | – |
| `GroupBox` | `GroupBox` | mapped | 5/5 | 1/1 |
| `HScrollBar` | `HScrollBar` | mapped | – | – |
| `HelpProvider` | `HelpProvider` | mapped | 2/2 | – |
| `HitTestResult` | `Hawkynt.NativeForms.Charting.ChartHitTestResult` | mapped | 6/6 | – |
| `HorizontalLineAnnotation` | `Hawkynt.NativeForms.Charting.HorizontalLineAnnotation` | mapped | – | – |
| `HtmlDocument` | `Hawkynt.NativeForms.WinForms.HtmlDocument` | mapped | 20/20 | 10/10 |
| `HtmlElement` | `Hawkynt.NativeForms.WinForms.HtmlElement` | mapped | 23/23 | 19/19 |
| `HtmlElementCollection` | `Hawkynt.NativeForms.WinForms.HtmlElementCollection` | mapped | 1/1 | – |
| `HtmlElementErrorEventArgs` | `Hawkynt.NativeForms.WinForms.HtmlElementErrorEventArgs` | mapped | 4/4 | – |
| `HtmlElementEventArgs` | `Hawkynt.NativeForms.WinForms.HtmlElementEventArgs` | mapped | 13/13 | – |
| `HtmlHistory` | `Hawkynt.NativeForms.WinForms.HtmlHistory` | mapped | 1/1 | – |
| `HtmlWindow` | `Hawkynt.NativeForms.WinForms.HtmlWindow` | mapped | 12/12 | 7/7 |
| `HtmlWindowCollection` | `Hawkynt.NativeForms.WinForms.HtmlWindowCollection` | mapped | 1/1 | – |
| `IDataPointFilter` | `Hawkynt.NativeForms.Charting.IChartPointFilter` | mapped | – | – |
| `IWin32Window` | `IWin32Window` | mapped | 1/1 | – |
| `ImageAnnotation` | `Hawkynt.NativeForms.Charting.ImageAnnotation` | mapped | 3/3 | – |
| `ImageList` | `ImageList` | mapped | 5/5 | – |
| `Label` | `Label` | mapped | 13/13 | 2/2 |
| `LabelStyle` | `Hawkynt.NativeForms.Charting.ChartLabelStyle` | mapped | 11/11 | – |
| `Legend` | `Hawkynt.NativeForms.Charting.ChartLegend` | mapped | 43/43 | – |
| `LegendCell` | `Hawkynt.NativeForms.Charting.LegendCell` | mapped | 13/13 | – |
| `LegendCellColumn` | `Hawkynt.NativeForms.Charting.LegendCellColumn` | mapped | 16/16 | – |
| `LegendItem` | `Hawkynt.NativeForms.Charting.LegendItem` | mapped | 20/20 | – |
| `LineAnnotation` | `Hawkynt.NativeForms.Charting.LineAnnotation` | mapped | 3/3 | – |
| `LinkLabel` | `LinkLabel` | mapped | 7/7 | 1/1 |
| `ListBox` | `ListBox` | mapped | 13/13 | 3/3 |
| `ListView` | `ListView` | mapped | 34/34 | 23/23 |
| `MainMenu` | `MenuStrip` | mapped | 1/1 | 1/1 |
| `Margins` | `Hawkynt.NativeForms.Charting.LegendMargins` | mapped | 4/4 | – |
| `MaskedTextBox` | `MaskedTextBox` | mapped | 18/18 | 5/5 |
| `MdiClient` | `MdiClient` | mapped | – | – |
| `MenuItem` | `ToolStripMenuItem` | mapped | 17/17 | 5/5 |
| `MenuStrip` | `MenuStrip` | mapped | 3/3 | 2/2 |
| `MonthCalendar` | `MonthCalendar` | mapped | 18/18 | 3/3 |
| `NamedImage` | `Hawkynt.NativeForms.Charting.NamedImage` | mapped | 1/1 | – |
| `NotifyIcon` | `NotifyIcon` | mapped | 8/8 | 10/10 |
| `NumericUpDown` | `NumericUpDown` | mapped | 7/7 | 1/1 |
| `OpenFileDialog` | `OpenFileDialog` | mapped | 5/5 | – |
| `PageSetupDialog` | `PageSetupDialog` | mapped | 9/9 | – |
| `Panel` | `Panel` | mapped | 3/3 | 1/1 |
| `PictureBox` | `PictureBox` | mapped | 7/7 | 3/3 |
| `Point3D` | `Hawkynt.NativeForms.Charting.ChartPoint3D` | mapped | 4/4 | – |
| `PolygonAnnotation` | `Hawkynt.NativeForms.Charting.PolygonAnnotation` | mapped | – | – |
| `PolylineAnnotation` | `Hawkynt.NativeForms.Charting.PolylineAnnotation` | mapped | 6/6 | – |
| `PrintDialog` | `PrintDialog` | mapped | 9/9 | – |
| `PrintDocument` | `Printing.PrintDocument` | mapped | 2/2 | 4/4 |
| `PrintPreviewControl` | `PrintPreviewControl` | mapped | 7/7 | 1/1 |
| `PrintPreviewDialog` | `PrintPreviewDialog` | mapped | 2/2 | – |
| `PrintingManager` | `Hawkynt.NativeForms.Charting.ChartPrinting` | mapped | 1/1 | – |
| `ProgressBar` | `ProgressBar` | mapped | 7/7 | 1/1 |
| `PropertyGrid` | `PropertyGrid` | mapped | 36/36 | 7/7 |
| `RadioButton` | `RadioButton` | mapped | 4/4 | 2/2 |
| `RectangleAnnotation` | `Hawkynt.NativeForms.Charting.RectangleAnnotation` | mapped | – | – |
| `RichTextBox` | `RichTextBox` | mapped | 8/8 | 7/7 |
| `SaveFileDialog` | `SaveFileDialog` | mapped | 4/4 | – |
| `ScrollBarEventArgs` | `Hawkynt.NativeForms.Charting.ChartScrollBarEventArgs` | mapped | 6/6 | – |
| `Series` | `Hawkynt.NativeForms.Charting.ChartSeries` | mapped | 51/51 | – |
| `SmartLabelStyle` | `Hawkynt.NativeForms.Charting.ChartSmartLabelStyle` | mapped | 13/13 | – |
| `SplitContainer` | `SplitContainer` | mapped | 20/20 | 3/3 |
| `Splitter` | `Splitter` | mapped | 3/3 | 2/2 |
| `SplitterPanel` | `Panel` | mapped | – | – |
| `StatisticFormula` | `Hawkynt.NativeForms.Charting.ChartStatisticFormula` | mapped | – | – |
| `StatusBar` | `StatusStrip` | mapped | 3/3 | 2/2 |
| `StatusBarPanel` | `ToolStripStatusLabel` | mapped | 12/12 | – |
| `StatusStrip` | `StatusStrip` | mapped | 4/4 | – |
| `StripLine` | `Hawkynt.NativeForms.Charting.ChartStripLine` | mapped | 24/24 | – |
| `TabControl` | `TabControl` | mapped | 11/11 | 7/7 |
| `TabPage` | `TabPage` | mapped | 4/4 | – |
| `TableLayoutPanel` | `TableLayoutPanel` | mapped | 4/4 | 1/1 |
| `TextAnnotation` | `Hawkynt.NativeForms.Charting.TextAnnotation` | mapped | 2/2 | – |
| `TextBox` | `TextBox` | mapped | 11/11 | 1/1 |
| `ThreadExceptionDialog` | `ThreadExceptionDialog` | mapped | – | – |
| `TickMark` | `Hawkynt.NativeForms.Charting.ChartTickMark` | mapped | 2/2 | – |
| `Timer` | `Timer` | mapped | 3/3 | 1/1 |
| `Title` | `Hawkynt.NativeForms.Charting.ChartTitle` | mapped | 25/25 | – |
| `ToolBar` | `ToolStrip` | mapped | 12/12 | 3/3 |
| `ToolBarButton` | `ToolStripButton` | mapped | 14/14 | – |
| `ToolStrip` | `ToolStrip` | partial | 24/25 | 11/11 |
| `ToolStripButton` | `ToolStripButton` | mapped | 3/3 | 2/2 |
| `ToolStripComboBox` | `ToolStripComboBox` | mapped | 12/12 | 6/6 |
| `ToolStripContainer` | `ToolStripContainer` | mapped | 12/12 | 1/1 |
| `ToolStripContentPanel` | `ToolStripContentPanel` | mapped | 2/2 | 2/2 |
| `ToolStripDropDownButton` | `ToolStripDropDownButton` | mapped | 1/1 | – |
| `ToolStripItemCollection` | `ToolStripItemCollection` | mapped | 1/1 | – |
| `ToolStripLabel` | `ToolStripLabel` | mapped | 6/6 | – |
| `ToolStripMenuItem` | `ToolStripMenuItem` | mapped | 6/6 | 2/2 |
| `ToolStripOverflow` | – | unsupported | – | – |
| `ToolStripOverflowButton` | – | unsupported | – | – |
| `ToolStripPanel` | `ToolStripPanel` | mapped | 10/10 | 3/3 |
| `ToolStripPanelRow` | `ToolStripPanelRow` | mapped | 7/7 | – |
| `ToolStripProgressBar` | `ToolStripProgressBarItem` | mapped | 8/8 | 8/8 |
| `ToolStripSeparator` | `ToolStripSeparator` | mapped | – | – |
| `ToolStripSplitButton` | `ToolStripSplitButton` | mapped | 1/1 | 3/3 |
| `ToolStripStatusLabel` | `ToolStripStatusLabel` | mapped | 4/4 | – |
| `ToolStripTextBox` | `ToolStripTextBox` | mapped | 14/14 | 8/8 |
| `ToolTip` | `ToolTip` | mapped | 16/16 | 2/2 |
| `ToolTipEventArgs` | `Hawkynt.NativeForms.Charting.ChartToolTipEventArgs` | mapped | 4/4 | – |
| `TrackBar` | `TrackBar` | mapped | 10/10 | 4/4 |
| `TreeView` | `TreeView` | mapped | 24/24 | 16/16 |
| `UserControl` | `UserControl` | mapped | 4/4 | 3/3 |
| `VScrollBar` | `VScrollBar` | mapped | – | – |
| `VerticalLineAnnotation` | `Hawkynt.NativeForms.Charting.VerticalLineAnnotation` | mapped | – | – |
| `ViewEventArgs` | `Hawkynt.NativeForms.Charting.ChartViewEventArgs` | mapped | 5/5 | – |
| `WebBrowser` | `WebView` | mapped | 18/18 | 10/10 |

## Missing in NativeForms

| WinForms | Fallback | Why |
| --- | --- | --- |
| `DataGridTextBox` | placeholder | Removed from .NET along with DataGrid. Code naming it keeps the compatibility package's DataGrid, which has it. |
| `ToolStripOverflow` | `#if WINFORMS_ORIGINAL` | Created by the tool strip itself, never designed. |
| `ToolStripOverflowButton` | `#if WINFORMS_ORIGINAL` | Created by the tool strip itself, never designed. |

## Defaults written out

The WinForms designer leaves out every value that equals WinForms' default. Where NativeForms starts
with another value, the importer writes WinForms' default into `InitializeComponent` for each control
that does not set the member, so the form keeps its behaviour and the designer shows the value as set.
A row with a condition applies only to a control that sets one of those members.

| WinForms | Member | WinForms default, written out | NativeForms default | Only when set |
| --- | --- | --- | --- | --- |
| `ButtonBase` | `TextImageRelation` | `TextImageRelation.Overlay` | – | `Image`, `ImageIndex`, `ImageKey` |
| `Form` | `StartPosition` | `FormStartPosition.WindowsDefaultLocation` | `FormStartPosition.Manual` | – |
| `GroupBox` | `Padding` | `new Padding(3)` | `Padding { Left = 0, Top = 0, Right = 0, Bottom = 0, All = 0, Horizontal = 0, Vertical = 0, Size = {Width=0, Height=0} }` | – |
| `TabControl` | `Padding` → `ItemPadding` | `new System.Drawing.Point(6, 3)` | `(10, 3)` | – |
| `TextBox` | `MaxLength` | `32767` | `0` | – |
| `ComboBox` | `AutoCompleteSource` | `AutoCompleteSource.None` | `AutoCompleteSource.ListItems` | `AutoCompleteMode` |
| `ComboBox` | `DropDownStyle` | `ComboBoxStyle.DropDown` | `ComboBoxStyle.DropDownList` | – |
| `TrackBar` | `AutoSize` | `true` | `false` | – |
| `ListView` | `FullRowSelect` | `false` | `true` | – |
| `ListView` | `HideSelection` | `false` | `true` | – |
| `ListView` | `View` | `View.LargeIcon` | `ListViewView.Details` | – |
| `TreeView` | `FullRowSelect` | `false` | `true` | – |
| `DataGridView` | `MultiSelect` | `true` | `false` | – |
| `PropertyGrid` | `PropertySort` | `PropertySort.CategorizedAlphabetical` | `PropertySort.Categorized` | – |
| `PropertyGrid` | `ToolbarVisible` | `true` | `false` | – |
| `ToolStrip` | `GripStyle` | `ToolStripGripStyle.Visible` | `ToolStripGripStyle.Hidden` | – |
| `ToolStrip` | `Dock` | `DockStyle.Top` | `DockStyle.None` | – |
| `ToolStrip` | `Padding` | `new Padding(0, 0, 1, 0)` | `Padding { Left = 0, Top = 0, Right = 0, Bottom = 0, All = 0, Horizontal = 0, Vertical = 0, Size = {Width=0, Height=0} }` | – |
| `MenuStrip` | `Padding` | `new Padding(6, 2, 0, 2)` | `Padding { Left = 0, Top = 0, Right = 0, Bottom = 0, All = 0, Horizontal = 0, Vertical = 0, Size = {Width=0, Height=0} }` | – |
| `StatusStrip` | `Dock` | `DockStyle.Bottom` | `DockStyle.None` | – |
| `StatusStrip` | `Padding` | `new Padding(1, 0, 14, 0)` | `Padding { Left = 0, Top = 0, Right = 0, Bottom = 0, All = 0, Horizontal = 0, Vertical = 0, Size = {Width=0, Height=0} }` | – |

## Controls and components

### `AnnotationGroup` → `Hawkynt.NativeForms.Charting.ChartAnnotationGroup` (mapped)

Derives from `Annotation`. The group draws nothing itself; its look is that of its annotations.

- Properties:
  - mapped: `Annotations`

- Methods:
  - mapped: `Annotations.Add`

### `AnnotationPathPoint` → `Hawkynt.NativeForms.Charting.AnnotationPathPoint` (mapped)

- Properties:
  - mapped: `X`, `Y`

### `AnnotationPositionChangingEventArgs` → `Hawkynt.NativeForms.Charting.ChartAnnotationPositionChangingEventArgs` (mapped)

- Properties:
  - mapped: `Annotation`, `NewAnchorLocation`, `NewAnchorLocationX`, `NewAnchorLocationY`, `NewLocationX`, `NewLocationY`, `NewPosition`, `NewSizeHeight`, `NewSizeWidth`

### `ArrowAnnotation` → `Hawkynt.NativeForms.Charting.ArrowAnnotation` (mapped)

Derives from `Annotation`.

- Properties:
  - mapped: `ArrowSize`, `ArrowStyle`

### `Axis` → `Hawkynt.NativeForms.Charting.ChartAxis` (mapped)

Derives from `ChartNamedElement`; its members do not carry over.

- Properties:
  - mapped: `ArrowStyle`, `AxisName`, `Crossing`, `CustomLabels`, `Enabled`, `InterlacedColor`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsInterlaced`, `IsLabelAutoFit`, `IsMarginVisible`, `IsMarksNextToAxis`, `IsReversed` (→ `Inverted`), `IsStartedFromZero`, `LabelAutoFitMaxFontSize`, `LabelAutoFitMinFontSize`, `LabelAutoFitStyle`, `LabelStyle`, `LineColor`, `LineDashStyle`, `LineWidth`, `LogarithmBase`, `MajorGrid`, `MajorTickMark`, `Maximum`, `Minimum`, `MinorGrid`, `MinorTickMark`, `Name`, `ScaleBreakStyle`, `ScaleView`, `ScrollBar`, `StripLines`, `Tag`, `Title`, `TitleAlignment`, `TitleFont` (font), `TitleForeColor` (→ `TitleColor`), `ToolTip`
  - mapped with a difference:
    - `IntervalAutoMode`: Left alone, a value axis takes as many steps as it has room for (VariableCount).
  - translated:
    - `IsLogarithmic` (set: `{target}.ScaleType = {value} is true ? Charting.ChartScaleType.Logarithmic : Charting.ChartScaleType.Linear;`; read: `({target}.ScaleType == Charting.ChartScaleType.Logarithmic)`)

- Methods:
  - mapped: `StripLines.Add`, `CustomLabels.Add`, `ValueToPixelPosition`, `PixelPositionToValue`, `ValueToPosition`, `PositionToValue`, `GetPosition` (→ `ValueToPosition`)
  - dropped:
    - `RoundAxisValues`: A category axis with numbers or dates always starts and ends at a whole step.

### `AxisScaleBreakStyle` → `Hawkynt.NativeForms.Charting.ChartScaleBreakStyle` (mapped)

- Properties:
  - mapped: `BreakLineStyle`, `CollapsibleSpaceThreshold`, `Enabled`, `LineColor`, `LineDashStyle`, `LineWidth`, `MaxNumberOfBreaks`, `Spacing`, `StartFromZero`

### `AxisScaleView` → `Hawkynt.NativeForms.Charting.ChartScaleView` (mapped)

- Properties:
  - mapped: `IsZoomed`, `MinSize`, `MinSizeType`, `Position`, `Size`, `SizeType`, `SmallScrollMinSize`, `SmallScrollMinSizeType`, `SmallScrollSize`, `SmallScrollSizeType`, `ViewMaximum`, `ViewMinimum`, `Zoomable`

- Methods:
  - mapped: `Zoom`, `ZoomReset`, `Scroll`

### `AxisScrollBar` → `Hawkynt.NativeForms.Charting.ChartScrollBar` (mapped)

- Properties:
  - mapped: `Axis`, `BackColor`, `ButtonColor`, `ButtonStyle`, `ChartArea`, `Enabled`, `IsPositionedInside`, `IsVisible`, `LineColor`, `Size`

### `BindingNavigator` → `BindingNavigator` (mapped)

Derives from `ToolStrip`.

- Properties:
  - mapped: `AddNewItem`, `BindingSource`, `CountItem`, `CountItemFormat`, `DeleteItem`, `MoveFirstItem`, `MoveLastItem`, `MoveNextItem`, `MovePreviousItem`, `PositionItem`

- Events:
  - mapped: `RefreshItems`

- Methods:
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `BindingSource` → `BindingSource` (mapped)

- Properties:
  - mapped: `AllowNew`
  - mapped with a difference:
    - `DataMember`: Resolved through the data source's [Bindable] lookup, or a DataSet's table and a DataTable's relation by the data set's own typed descriptors; the importer marks the project's classes it binds through a member [Bindable] (and partial).
    - `DataSource`: A type (the designer's typeof) is an empty list of that type; the importer adds a NewItemFactory for a type with a parameterless constructor, as NativeForms does not create items by reflection.
    - `Filter`: The DataView row-filter language, evaluated by the source over the items' [Bindable] members; Windows Forms hands it to a self-filtering list such as a DataView, and ignores it for any other list.
    - `Sort`: Members resolve through the items' [Bindable] lookup; the importer marks the project's item classes [Bindable] (and partial).

- Events:
  - mapped: `AddingNew`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `DataMemberChanged`, `DataSourceChanged`, `PositionChanged`
  - mapped with a difference:
    - `BindingComplete`: Raised for the Binding objects of Control.DataBindings that bind through the source, with FormattingEnabled set, as in Windows Forms.
  - translated:
    - `ListChanged` (on `ListChanged`, handler gets `new global::System.ComponentModel.ListChangedEventArgs({e}.ChangeType switch { ComponentModel.ListChangeType.Added => global::System.ComponentModel.ListChangedType.ItemAdded, ComponentModel.ListChangeType.Removed => global::System.ComponentModel.ListChangedType.ItemDeleted, ComponentModel.ListChangeType.Replaced => global::System.ComponentModel.ListChangedType.ItemChanged, ComponentModel.ListChangeType.Moved => global::System.ComponentModel.ListChangedType.ItemMoved, _ => global::System.ComponentModel.ListChangedType.Reset }, {e}.Index, {e}.OldIndex)`): The source reports NativeForms' ListChangedEventArgs; the handler receives the System.ComponentModel arguments made from them (schema changes are never reported).

- Methods:
  - dropped:
    - `ISupportInitialize.BeginInit`: A NativeForms binding source binds as each property is set, so there is nothing to defer.
    - `ISupportInitialize.EndInit`: A NativeForms binding source binds as each property is set, so there is nothing to defer.

### `Border3DAnnotation` → `Hawkynt.NativeForms.Charting.Border3DAnnotation` (mapped)

Derives from `RectangleAnnotation`.

- Properties:
  - mapped: `BorderSkin`

### `BorderSkin` → `Hawkynt.NativeForms.Charting.ChartBorderSkin` (mapped)

Derives from `ChartElement`.

- Properties:
  - mapped: `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderWidth`, `PageColor`, `SkinStyle`
  - dropped:
    - `BorderDashStyle`: The line around a skin is solid; its BorderWidth shows it.

### `Button` → `Button` (mapped)

Derives from `ButtonBase`.

- Properties:
  - mapped: `AutoSizeMode` (enum), `DialogResult` (enum)

### `CalloutAnnotation` → `Hawkynt.NativeForms.Charting.CalloutAnnotation` (mapped)

Derives from `TextAnnotation`.

- Properties:
  - mapped: `CalloutAnchorCap`, `CalloutStyle`

### `Chart` → `Hawkynt.NativeForms.Charting.Chart` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor` (→ `BorderlineColor`), `BorderDashStyle` (→ `BorderlineDashStyle`), `BorderSkin`, `BorderWidth` (→ `BorderlineWidth`), `BorderlineColor`, `BorderlineDashStyle`, `BorderlineWidth`, `DataManipulator`, `Images`, `Palette` (→ `ColorPalette`), `PaletteCustomColors` (→ `CustomColors`), `Printing`, `Serializer`
  - dropped:
    - `AntiAliasing`: NativeForms always draws lines, shapes and text antialiased.
    - `IsSoftShadows`: NativeForms always draws shadows with soft edges.
    - `SuppressExceptions`: The NativeForms chart does not throw while it lays out or paints.
    - `TextAntiAliasingQuality`: Text is drawn by the platform's text engine at its quality.

- Events:
  - mapped: `AnnotationPlaced`, `AnnotationPositionChanged`, `AnnotationPositionChanging`, `AnnotationSelectionChanged`, `AxisScrollBarClicked`, `AxisViewChanged`, `AxisViewChanging`, `CursorPositionChanged`, `CursorPositionChanging`, `Customize`, `GetToolTipText`, `PostPaint`, `PrePaint`, `SelectionRangeChanged`, `SelectionRangeChanging`

- Methods:
  - mapped: `ChartAreas.Add`, `Series.Add`, `Legends.Add`, `Titles.Add`, `Annotations.Add`, `Images.Add`, `ResetAutoValues`, `SaveImage`, `LoadTemplate`
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `ChartArea` → `Hawkynt.NativeForms.Charting.ChartArea` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `AlignWithChartArea`, `AlignmentOrientation`, `AlignmentStyle`, `Area3DStyle`, `Axes`, `AxisX` (→ `XAxis`), `AxisX2` (→ `X2Axis`), `AxisY` (→ `YAxis`), `AxisY2` (→ `Y2Axis`), `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `CursorX`, `CursorY`, `IsSameFontSizeForAllAxes`, `ShadowColor`, `ShadowOffset`, `Visible`
  - mapped with a difference:
    - `InnerPlotPosition`: In percent of the area, as in Windows Forms.
    - `Position`: In percent of the chart, as in Windows Forms.

- Methods:
  - mapped: `RecalculateAxesScale`, `GetSeriesDepth`, `GetSeriesZPosition`, `TransformPoints`

### `ChartArea3DStyle` → `Hawkynt.NativeForms.Charting.ChartArea3DStyle` (mapped)

- Properties:
  - mapped: `Enable3D`, `Inclination`, `IsClustered`, `IsRightAngleAxes`, `LightStyle`, `Perspective`, `PointDepth`, `PointGapDepth`, `Rotation`, `WallWidth`

### `ChartGraphics` → `Hawkynt.NativeForms.Charting.ChartGraphics` (mapped)

GDI+ drawing on its Graphics goes through the compatibility package.

- Properties:
  - mapped: `Graphics`

- Methods:
  - mapped: `GetRelativePoint`, `GetRelativeSize`, `GetRelativeRectangle`, `GetAbsolutePoint`, `GetAbsoluteSize`, `GetAbsoluteRectangle`, `GetPositionFromAxis`

### `ChartPaintEventArgs` → `Hawkynt.NativeForms.Charting.ChartPaintEventArgs` (mapped)

- Properties:
  - mapped: `Chart`, `ChartElement`, `ChartGraphics`, `Position`

### `ChartSerializer` → `Hawkynt.NativeForms.Charting.ChartSerializer` (mapped)

Reads and writes the XML files and templates of Windows Forms.

- Properties:
  - mapped: `Content`, `IsResetWhenLoading`, `IsTemplateMode`, `IsUnknownAttributeIgnored`, `NonSerializableContent`, `SerializableContent`
  - dropped:
    - `Format`: A chart is always saved as XML.

- Methods:
  - mapped: `Save`, `Load`, `Reset`

### `CheckBox` → `CheckBox` (mapped)

Derives from `ButtonBase`.

- Properties:
  - mapped: `Appearance` (enum), `AutoCheck`, `CheckAlign` (enum), `CheckState` (enum), `Checked`, `ThreeState`

- Events:
  - mapped: `AppearanceChanged`, `CheckStateChanged`, `CheckedChanged`

### `CheckedListBox` → `CheckedListBox` (mapped)

Derives from `ListBox`.

- Properties:
  - mapped: `CheckOnClick`, `ThreeDCheckBoxes`
  - dropped:
    - `UseCompatibleTextRendering`: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

- Events:
  - mapped: `ItemCheck`

### `ColorDialog` → `ColorDialog` (mapped)

Derives from `CommonDialog`.

- Properties:
  - mapped: `AllowFullOpen`, `AnyColor`, `Color`, `FullOpen`, `ShowHelp`, `SolidColorOnly`

### `ColumnHeader` → `ColumnHeader` (mapped)

- Properties:
  - mapped: `DisplayIndex`, `ImageIndex`, `ImageKey`, `Tag`, `Text`, `TextAlign` (enum), `Width`

### `ComboBox` → `ComboBox` (mapped)

Derives from `ListControl`.

- Properties:
  - mapped: `AutoCompleteCustomSource` (through `AutoCompleteCustomSource.Add`), `AutoCompleteMode` (enum), `AutoCompleteSource` (enum; WinForms default `System.Windows.Forms.AutoCompleteSource.None` written out), `DrawMode` (enum), `DropDownHeight`, `DropDownStyle` (enum; WinForms default `System.Windows.Forms.ComboBoxStyle.DropDown` written out), `DropDownWidth`, `FlatStyle` (enum), `IntegralHeight`, `ItemHeight`, `Items` (through `Items.Add`), `MaxDropDownItems`, `MaxLength`, `Sorted`

- Events:
  - mapped: `DrawItem`, `DropDown`, `DropDownClosed`, `DropDownStyleChanged`, `MeasureItem`, `SelectedIndexChanged`, `SelectionChangeCommitted`, `TextUpdate`

- Methods:
  - mapped: `AutoCompleteCustomSource.Add`, `AutoCompleteCustomSource.AddRange`, `Items.Add`, `Items.AddRange`

### `ContextMenu` → `ContextMenuStrip` (mapped)

Derives from `Menu`. Control.ContextMenu becomes Control.ContextMenuStrip.

- Properties:
  - mapped: `RightToLeft` (enum)

- Events:
  - mapped with a difference:
    - `Collapse` (→ `Closed`): The handler also gets the close reason.
    - `Popup` (→ `Opening`): The handler can also cancel the menu through e.Cancel.

- Methods:
  - mapped: `MenuItems.Add` (→ `Items.Add`), `MenuItems.AddRange` (→ `Items.AddRange`), `Show`

### `ContextMenuStrip` → `ContextMenuStrip` (mapped)

Derives from `ToolStripDropDownMenu`. NativeForms' ContextMenuStrip is a component, not a control: the ToolStripDropDown members carry over, the ones it inherits from a control do not beyond its colours, font, size and renderer.

### `Cursor` → `Hawkynt.NativeForms.Charting.ChartCursor` (mapped)

- Properties:
  - mapped: `AutoScroll`, `AxisType`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsUserEnabled`, `IsUserSelectionEnabled`, `LineColor`, `LineDashStyle`, `LineWidth`, `Position`, `SelectionColor`, `SelectionEnd`, `SelectionStart`

- Methods:
  - mapped: `SetCursorPosition`, `SetSelectionPosition`, `SetCursorPixelPosition`, `SetSelectionPixelPosition`

### `CursorEventArgs` → `Hawkynt.NativeForms.Charting.ChartCursorEventArgs` (mapped)

- Properties:
  - mapped: `Axis`, `ChartArea`, `NewPosition`, `NewSelectionEnd`, `NewSelectionStart`

### `CustomLabel` → `Hawkynt.NativeForms.Charting.ChartCustomLabel` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `ForeColor`, `FromPosition`, `GridTicks`, `LabelMark`, `MarkColor`, `RowIndex`, `Text`, `ToPosition`, `ToolTip`

### `DataGrid` → `DataGridView` (mapped)

Derives from `Control`. One table: the table style for DataMember gives typed columns bound by name. Code that uses what only a DataGrid has (the caption, AllowSorting, ListManager, the scroll bars, several table styles, a column style of its own) or navigates to related rows keeps it as the compatibility package's DataGrid.

- Properties:
  - mapped: `BackgroundColor`, `BorderStyle` (enum), `ColumnHeadersVisible` (→ `ShowColumnHeaders`), `GridLineColor` (→ `GridColor`), `PreferredRowHeight` (→ `RowHeight`), `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible` (→ `ShowRowHeaders`)
  - mapped with a difference:
    - `DataSource`: A DataTable shows its rows, a DataSet the table DataMember names. A DataSet without a DataMember keeps the grid a DataGrid, which lists the tables as links.
  - translated:
    - `AllowSorting` (Each column's SortMode is Automatic, or NotSortable when it is false.)
    - `AlternatingBackColor` (set: `{target}.AlternatingRows = true; {target}.AlternatingRowColor = {value};`; read: `{target}.AlternatingRowColor`)
    - `CaptionBackColor` (The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.)
    - `CaptionFont` (The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.)
    - `CaptionForeColor` (The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.)
    - `CaptionText` (The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.)
    - `CaptionVisible` (The caption is a Label of its own above the grid, named after the grid with Caption appended, in the WinForms caption colours and bold font; CaptionVisible = false leaves it out.)
    - `CurrentCell` (set: `{target}.SelectedRowIndex = ({value}).RowNumber; {target}.CurrentColumnIndex = ({value}).ColumnNumber;`; read: `new WinForms.DataGridCell({target}.SelectedRowIndex, {target}.CurrentColumnIndex)`): The selected row and the current column, as a DataGridCell of the compatibility package.
    - `CurrentRowIndex` (set: `{target}.SelectedRowIndex = {value};`; read: `{target}.SelectedRowIndex`)
    - `DataMember` (Picks the table of a DataSet DataSource, and the table style of that name.)
    - `FirstVisibleColumn` (read: `{target}.FirstDisplayedScrollingColumnIndex`)
    - `HeaderBackColor` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { BackColor = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { BackColor = {value} };`; read: `{target}.ColumnHeaderDefaultCellStyle.BackColor`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `HeaderFont` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { Font = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { Font = {value} };`; read: `({target}.ColumnHeaderDefaultCellStyle.Font ?? {target}.Font)`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `HeaderForeColor` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { ForeColor = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { ForeColor = {value} };`; read: `{target}.ColumnHeaderDefaultCellStyle.ForeColor`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `PreferredColumnWidth` (The width of the columns that set none.)
    - `SelectionBackColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = {value} };`; read: `{target}.DefaultCellStyle.SelectionBackColor`): The cells' default style; unset, the theme's.
    - `SelectionForeColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = {value} };`; read: `{target}.DefaultCellStyle.SelectionForeColor`): The cells' default style; unset, the theme's.
    - `TableStyles` (The table style for DataMember, or the only one, gives the columns and its settings apply to the grid; a grid with table styles for several tables keeps them (see DataGrid). In code, TableStyles[i] is the grid itself.)
    - `VisibleColumnCount` (read: `{target}.DisplayedColumnCount(true)`): The columns on screen, the last one perhaps in part.
    - `VisibleRowCount` (read: `{target}.DisplayedRowCount(true)`): The rows on screen, the last one perhaps in part.
  - compat:
    - `GridLineStyle` (from `Hawkynt.NativeForms.WinForms`): ShowGridLines: None hides the grid lines, Solid shows them.
  - dropped:
    - `AllowNavigation`: DataGridView shows one table and offers no links to related rows, which is what AllowNavigation = false asks for. While it is not false and the project's code relates tables or reads the schema of a DataSet, the grid stays a DataGrid, which has the links.
    - `FlatMode`: The grid is drawn flat, in the theme.
    - `LinkColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `LinkHoverColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `ParentRowsBackColor`: Parent rows only show after navigating to related rows, which DataGridView does not do; a grid whose code navigates stays a DataGrid and has it.
    - `ParentRowsForeColor`: Parent rows only show after navigating to related rows, which DataGridView does not do; a grid whose code navigates stays a DataGrid and has it.
    - `ParentRowsLabelStyle`: Parent rows only show after navigating to related rows, which DataGridView does not do; a grid whose code navigates stays a DataGrid and has it.
    - `ParentRowsVisible`: Parent rows only show after navigating to related rows, which DataGridView does not do; a grid whose code navigates stays a DataGrid and has it.

- Events:
  - mapped: `BackgroundColorChanged`, `BorderStyleChanged`, `DataSourceChanged`, `ReadOnlyChanged`
  - mapped with a difference:
    - `CurrentCellChanged` (→ `SelectionChanged`): Raised when the selected row changes; moving to another column of the same row does not raise it.
  - translated:
    - `BackButtonClick` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `CaptionVisibleChanged` (The caption Label's VisibleChanged.)
    - `Navigate` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `Scroll` (on `Scroll`): DataGridView's Scroll passes ScrollEventArgs, an EventArgs, so the handler method takes it; a handler held in an EventHandler variable does not convert.
    - `ShowParentDetailsButtonClick` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
  - dropped:
    - `AllowNavigationChanged`: The setting is dropped, so it never changes.
    - `FlatModeChanged`: The setting is dropped, so it never changes.
    - `ParentRowsLabelStyleChanged`: The setting is dropped, so it never changes.
    - `ParentRowsVisibleChanged`: The setting is dropped, so it never changes.

- Methods:
  - mapped: `ResetAlternatingBackColor` (→ `ResetAlternatingRowColor`)
  - translated:
    - `SetDataBinding` (Sets DataSource and DataMember.)
    - `TableStyles.Add` (See TableStyles.)
    - `TableStyles.AddRange` (See TableStyles.)
    - `Select` (call: `{target}.SelectedRowIndex = {0};`)
    - `ResetGridLineColor` (call: `{target}.GridColor = default;`): The theme's colour.
    - `ResetHeaderBackColor` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { BackColor = default }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { BackColor = default };`): The theme's again.
    - `ResetHeaderForeColor` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { ForeColor = default }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { ForeColor = default };`): The theme's again.
    - `ResetHeaderFont` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { Font = null }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { Font = null };`): The theme's again.
    - `ResetSelectionBackColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = default };`): The theme's colour.
    - `ResetSelectionForeColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = default };`): The theme's colour.
    - `Expand` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `Collapse` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `IsExpanded` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `NavigateTo` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
    - `NavigateBack` (Code that uses it keeps the grid as the compatibility package's DataGrid, which navigates to related rows.)
  - compat:
    - `BeginEdit` (from `Hawkynt.NativeForms.WinForms`): Edits the cell of the column in the row.
    - `EndEdit` (from `Hawkynt.NativeForms.WinForms`): Cancels the edit when it should abort, else commits it.
    - `GetCellBounds` (from `Hawkynt.NativeForms.WinForms`): Also of a DataGridCell.
    - `GetCurrentCellBounds` (from `Hawkynt.NativeForms.WinForms`): The bounds of the selected row's cell in the current column.
    - `HitTest` (from `Hawkynt.NativeForms.WinForms`): Also at a Point.
    - `IsSelected` (from `Hawkynt.NativeForms.WinForms`): Whether the row is selected.
    - `UnSelect` (from `Hawkynt.NativeForms.WinForms`): Takes the row out of the selection.
  - dropped:
    - `ResetLinkColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `ResetLinkHoverColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `SubObjectsSiteChange`: Sites the table and column styles in the Visual Studio designer's container; the import folds them into the grid.
    - `BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `DataGridBoolColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridColumnStyle`. A check column.

- Properties:
  - translated:
    - `FalseValue` (Unchecking a cell writes it.)
    - `NullValue` (A cell equal to it shows unchecked.)
    - `TrueValue` (A cell equal to it is checked; checking a cell writes it.)
  - dropped:
    - `AllowNull`: A check column has two states, which is what AllowNull = false asks for; a DBNull cell shows unchecked.

- Events:
  - dropped:
    - `AllowNullChanged`: The setting is folded into the column's selectors at import, so it never changes.
    - `FalseValueChanged`: The setting is folded into the column's selectors at import, so it never changes.
    - `TrueValueChanged`: The setting is folded into the column's selectors at import, so it never changes.

### `DataGridTableStyle` → `DataGridView` (mapped)

The table style that applies is folded into the grid and its columns at import; code reaching the style reaches the grid.

- Properties:
  - mapped: `ColumnHeadersVisible` (→ `ShowColumnHeaders`), `GridLineColor` (→ `GridColor`), `PreferredRowHeight` (→ `RowHeight`), `ReadOnly`, `RowHeaderWidth`, `RowHeadersVisible` (→ `ShowRowHeaders`)
  - translated:
    - `AllowSorting` (Each column's SortMode is Automatic, or NotSortable when it is false.)
    - `AlternatingBackColor` (set: `{target}.AlternatingRows = true; {target}.AlternatingRowColor = {value};`; read: `{target}.AlternatingRowColor`)
    - `BackColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { BackColor = {value} };`; read: `{target}.DefaultCellStyle.BackColor`): The cells' default style; unset, the theme's.
    - `DataGrid` (The grid the settings go to.)
    - `ForeColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { ForeColor = {value} };`; read: `{target}.DefaultCellStyle.ForeColor`): The cells' default style; unset, the theme's.
    - `GridColumnStyles` (read: `{target}.Columns`): The grid's columns, in order; the designer's AddRange adds them.
    - `HeaderBackColor` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { BackColor = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { BackColor = {value} };`; read: `{target}.ColumnHeaderDefaultCellStyle.BackColor`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `HeaderFont` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { Font = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { Font = {value} };`; read: `({target}.ColumnHeaderDefaultCellStyle.Font ?? {target}.Font)`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `HeaderForeColor` (set: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { ForeColor = {value} }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { ForeColor = {value} };`; read: `{target}.ColumnHeaderDefaultCellStyle.ForeColor`): The column and row headers' cell styles; unset, the theme's (the grid's font).
    - `MappingName` (Picks the table style for the grid's DataMember.)
    - `PreferredColumnWidth` (The width of the columns that set none.)
    - `SelectionBackColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = {value} };`; read: `{target}.DefaultCellStyle.SelectionBackColor`): The cells' default style; unset, the theme's.
    - `SelectionForeColor` (set: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = {value} };`; read: `{target}.DefaultCellStyle.SelectionForeColor`): The cells' default style; unset, the theme's.
  - compat:
    - `GridLineStyle` (from `Hawkynt.NativeForms.WinForms`): ShowGridLines: None hides the grid lines, Solid shows them.
  - dropped:
    - `LinkColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `LinkHoverColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.

- Events:
  - mapped: `GridLineColorChanged` (→ `GridColorChanged`), `ReadOnlyChanged`, `RowHeaderWidthChanged`
  - mapped with a difference:
    - `BackColorChanged` (→ `DefaultCellStyleChanged`): Raised when the cells' default style changes, any of its settings.
    - `ForeColorChanged` (→ `DefaultCellStyleChanged`): Raised when the cells' default style changes, any of its settings.
    - `HeaderBackColorChanged` (→ `ColumnHeaderDefaultCellStyleChanged`): Raised when the header style changes, any of its settings.
    - `HeaderFontChanged` (→ `ColumnHeaderDefaultCellStyleChanged`): Raised when the header style changes, any of its settings.
    - `HeaderForeColorChanged` (→ `ColumnHeaderDefaultCellStyleChanged`): Raised when the header style changes, any of its settings.
    - `PreferredRowHeightChanged` (→ `RowHeightChanged`): Raised when a row's height changes, the grid's RowHeight among them.
    - `SelectionBackColorChanged` (→ `DefaultCellStyleChanged`): Raised when the cells' default style changes, any of its settings.
    - `SelectionForeColorChanged` (→ `DefaultCellStyleChanged`): Raised when the cells' default style changes, any of its settings.
  - dropped:
    - `AllowSortingChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `AlternatingBackColorChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `ColumnHeadersVisibleChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `GridLineStyleChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `LinkColorChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `LinkHoverColorChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `MappingNameChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `PreferredColumnWidthChanged`: The table style is folded into the grid at import, which raises no event for this setting.
    - `RowHeadersVisibleChanged`: The table style is folded into the grid at import, which raises no event for this setting.

- Methods:
  - mapped: `ResetAlternatingBackColor` (→ `ResetAlternatingRowColor`)
  - translated:
    - `GridColumnStyles.Add` (See GridColumnStyles.)
    - `GridColumnStyles.AddRange` (See GridColumnStyles.)
    - `ResetBackColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { BackColor = default };`): The theme's colour.
    - `ResetForeColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { ForeColor = default };`): The theme's colour.
    - `ResetGridLineColor` (call: `{target}.GridColor = default;`): The theme's colour.
    - `ResetHeaderBackColor` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { BackColor = default }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { BackColor = default };`): The theme's again.
    - `ResetHeaderForeColor` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { ForeColor = default }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { ForeColor = default };`): The theme's again.
    - `ResetHeaderFont` (call: `{target}.ColumnHeaderDefaultCellStyle = {target}.ColumnHeaderDefaultCellStyle with { Font = null }; {target}.RowHeaderDefaultCellStyle = {target}.RowHeaderDefaultCellStyle with { Font = null };`): The theme's again.
    - `ResetSelectionBackColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionBackColor = default };`): The theme's colour.
    - `ResetSelectionForeColor` (call: `{target}.DefaultCellStyle = {target}.DefaultCellStyle with { SelectionForeColor = default };`): The theme's colour.
  - compat:
    - `BeginEdit` (from `Hawkynt.NativeForms.WinForms`): Edits the cell of the column in the row.
    - `EndEdit` (from `Hawkynt.NativeForms.WinForms`): Cancels the edit when it should abort, else commits it.
  - dropped:
    - `ResetLinkColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.
    - `ResetLinkHoverColor`: DataGridView shows no links to related rows; a grid whose code navigates stays a DataGrid and has it.

### `DataGridTextBoxColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridColumnStyle`. A text column.

- Properties:
  - translated:
    - `Format` (The cell shows an IFormattable value formatted with it.)
    - `FormatInfo` (Values are formatted with the current culture.)
  - dropped:
    - `PropertyDescriptor`: Set by the grid at run time from MappingName; the column reads the field by name.

### `DataGridView` → `DataGridView` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AllowUserToDeleteRows`, `AllowUserToOrderColumns`, `AllowUserToResizeColumns`, `AllowUserToResizeRows`, `AlternatingRowsDefaultCellStyle`, `AutoSize`, `BackgroundColor`, `BorderStyle` (enum), `CellBorderStyle` (enum), `ColumnHeadersBorderStyle` (→ `ColumnHeaderBorderStyle`), `ColumnHeadersDefaultCellStyle` (→ `ColumnHeaderDefaultCellStyle`), `ColumnHeadersHeight` (→ `ColumnHeaderHeight`), `ColumnHeadersHeightSizeMode` (→ `ColumnHeaderHeightSizeMode`), `ColumnHeadersVisible` (→ `ShowColumnHeaders`), `CurrentRow`, `DataSource`, `DefaultCellStyle`, `EditMode` (enum), `EnableHeadersVisualStyles`, `GridColor`, `MultiSelect` (WinForms default `true` written out), `ReadOnly`, `RowCount`, `RowHeadersBorderStyle` (→ `RowHeaderBorderStyle`), `RowHeadersDefaultCellStyle` (→ `RowHeaderDefaultCellStyle`), `RowHeadersVisible` (→ `ShowRowHeaders`), `RowHeadersWidth` (→ `RowHeaderWidth`), `RowHeadersWidthSizeMode` (→ `RowHeaderWidthSizeMode`), `RowTemplate`, `RowsDefaultCellStyle`, `SelectionMode` (enum), `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `StandardTab`, `VirtualMode`
  - mapped with a difference:
    - `AllowUserToAddRows`: Typing into the new row adds the item NewItemFactory makes, or an object?[] row in an unbound grid; a bound grid shows the new row for a binding list that allows new items or with a NewItemFactory.
    - `AutoGenerateColumns`: Columns come from the items' [Bindable] member list (no reflection) or a DataTable's columns, with WinForms' rules; the importer marks a known item class [Bindable] and writes GenerateColumnsFor<T>, and reports an item type it cannot follow.
    - `AutoSizeColumnsMode` (enum): Applies to the columns whose own AutoSizeMode is None; the header and displayed-cells modes measure the header and the rows, as AllCells does.
    - `AutoSizeRowsMode` (enum): A row header shows one line, so the header and displayed modes size the rows as AllCells does.
    - `ClipboardCopyMode` (enum): Rows carry no header value, so a copied row header cell is empty.
    - `Columns.AddRange` (→ `Columns.Add`): The columns are added one by one.
    - `CurrentCell`: Setting a cell makes its row the selected row and its column the current column.
    - `DataMember`: Resolved as BindingSource.DataMember resolves it, through the data source's [Bindable] lookup or a DataSet's tables; the rows are read when DataSource or DataMember is set.
    - `Rows`: Index views over Items, the new row counted as in WinForms; indexes follow Items, not the sorted order.
    - `ScrollBars` (enum): A bar left out never shows; the wheel and the keyboard still scroll that way.
    - `SelectedCells`: Read only, as in WinForms: newest selection first, whole rows and columns before single cells.
    - `SelectedColumns`: Read only, as in WinForms: newest selection first; empty in the row modes.
    - `SelectedRows`: Read only, as in WinForms: newest selection first; empty in the cell and column modes.

- Events:
  - mapped: `AllowUserToAddRowsChanged`, `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRowsChanged`, `AlternatingRowsDefaultCellStyleChanged`, `AutoSizeColumnModeChanged`, `BackgroundColorChanged`, `BorderStyleChanged`, `CellBeginEdit`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellContentDoubleClick`, `CellContextMenuStripChanged`, `CellDoubleClick`, `CellEndEdit`, `CellEnter`, `CellErrorTextChanged`, `CellErrorTextNeeded`, `CellLeave`, `CellMouseClick`, `CellMouseDoubleClick`, `CellMouseDown`, `CellMouseEnter`, `CellMouseLeave`, `CellMouseMove`, `CellMouseUp`, `CellStyleChanged`, `CellToolTipTextChanged`, `CellValidated`, `CellValidating`, `CellValueChanged`, `ColumnAdded`, `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnDisplayIndexChanged`, `ColumnHeaderMouseClick`, `ColumnHeaderMouseDoubleClick`, `ColumnHeadersBorderStyleChanged` (→ `ColumnHeaderBorderStyleChanged`), `ColumnHeadersDefaultCellStyleChanged` (→ `ColumnHeaderDefaultCellStyleChanged`), `ColumnHeadersHeightChanged` (→ `ColumnHeaderHeightChanged`), `ColumnMinimumWidthChanged`, `ColumnNameChanged`, `ColumnRemoved`, `ColumnSortModeChanged`, `ColumnToolTipTextChanged`, `ColumnWidthChanged`, `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `DataBindingComplete`, `DataMemberChanged`, `DataSourceChanged`, `DefaultCellStyleChanged`, `EditModeChanged`, `GridColorChanged`, `MultiSelectChanged`, `ReadOnlyChanged`, `RowContextMenuStripChanged`, `RowEnter`, `RowErrorTextNeeded`, `RowHeaderMouseClick`, `RowHeaderMouseDoubleClick`, `RowHeadersBorderStyleChanged` (→ `RowHeaderBorderStyleChanged`), `RowHeadersDefaultCellStyleChanged` (→ `RowHeaderDefaultCellStyleChanged`), `RowHeadersWidthChanged` (→ `RowHeaderWidthChanged`), `RowLeave`, `RowValidated`, `RowValidating`, `RowsAdded`, `RowsDefaultCellStyleChanged`, `RowsRemoved`, `Scroll`, `SelectionChanged`, `Sorted`
  - mapped with a difference:
    - `AutoSizeColumnsModeChanged` (→ `AutoSizeColumnsModeChanged`): The previous modes are not passed; read AutoSizeColumnsMode.
    - `AutoSizeRowsModeChanged` (→ `AutoSizeRowsModeChanged`): The previous mode is not passed; read AutoSizeRowsMode.
    - `CancelRowEdit`: Raised in every mode, when cancelling the first edit of a row the new row added removes that row again.
    - `CellContextMenuStripNeeded`: Raised for every right-clicked cell, bound or not; the menu falls back to the row's, the column's and the grid's.
    - `CellFormatting`: e.DesiredType is not passed. The text a handler formats is kept until the row changes; the style it sets applies at every paint.
    - `CellPainting`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.CellBounds, e.CellStyle, e.Value, e.FormattedValue, e.State, e.Handled and PaintBackground/PaintContent/Paint carry over. A header cell paints whole for any part.
    - `CellParsing`: A value the handler parsed (ParsingApplied), or the text converted to the column's ValueType, is stored through its ValueSetter; otherwise the text goes to its TextSetter.
    - `CellStateChanged`: Raised when a cell's own ReadOnly changes, and for each cell selected or deselected on its own rather than through its row or column.
    - `CellToolTipTextNeeded`: Raised for every cell whose tip is needed, bound or not, not only in VirtualMode or with a DataSource.
    - `CellValueNeeded`: Raised in VirtualMode while no RetrieveVirtualRow handler serves row items; the virtual rows are RowCount's.
    - `CellValuePushed`: Raised in VirtualMode while no RetrieveVirtualRow handler serves row items.
    - `ColumnDividerDoubleClick`: e.ColumnIndex, e.Button, e.Modifiers and e.Handled are passed; the pointer position is not.
    - `ColumnHeaderCellChanged`: Raised when a header cell is assigned whole to a column's HeaderCell, which takes its settings.
    - `ColumnHeadersHeightSizeModeChanged` (→ `ColumnHeaderHeightSizeModeChanged`): Whether the previous mode sized automatically is not passed; read the mode.
    - `ColumnStateChanged`: Raised when a column's Frozen, ReadOnly, Resizable, Visible or Selected changes; a selection change reports what it deselected, then what it selected, before SelectionChanged.
    - `DataError`: Raised when a column's setter throws while an edit is stored. Without a handler the exception propagates where WinForms shows a message box.
    - `DefaultValuesNeeded`: e.Item is the new row item, made by NewItemFactory; there is no e.Row.
    - `EditingControlShowing`: e.CellStyle is a struct returned by reference; the font, colours and alignment it ends with reach the editor.
    - `NewRowNeeded`: e.RowIndex stands for e.Row; the new row of a virtual grid shows while this is handled, and RowCount grows by one after it.
    - `RowContextMenuStripNeeded`: Raised for every right-clicked row whose cell has no menu, bound or not.
    - `RowDefaultCellStyleChanged`: e.RowIndex and e.Item stand for e.Row.
    - `RowDirtyStateNeeded`: Raised in VirtualMode when IsCurrentRowDirty is read; Response starts as what the grid knows.
    - `RowDividerDoubleClick`: e.RowIndex, e.Button, e.Modifiers and e.Handled are passed; the pointer position is not.
    - `RowErrorTextChanged`: e.RowIndex and e.Item stand for e.Row.
    - `RowHeaderCellChanged`: e.RowIndex and e.Item stand for e.Row. Raised when a header cell is assigned whole to a row's HeaderCell, which takes its settings.
    - `RowHeadersWidthSizeModeChanged` (→ `RowHeaderWidthSizeModeChanged`): Whether the previous mode sized automatically is not passed; read the mode.
    - `RowHeightChanged`: e.RowIndex and e.Item stand for e.Row. Raised when the height is set, dragged or sized to the contents.
    - `RowHeightInfoNeeded`: Raised in VirtualMode or with a DataSource while AutoSizeRowsMode is None, whenever the row is laid out; one argument instance serves every row.
    - `RowHeightInfoPushed`: Raised in VirtualMode or with a DataSource when a row's Height or MinimumHeight is set or dragged; a handled push leaves nothing with the grid.
    - `RowMinimumHeightChanged`: e.RowIndex and e.Item stand for e.Row.
    - `RowPostPaint`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.RowBounds and the Paint… methods carry over.
    - `RowPrePaint`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.RowBounds, e.PaintParts, e.Handled and the Paint… methods carry over.
    - `RowStateChanged`: Raised when a row's Frozen, ReadOnly, Resizable, Visible or Selected changes, for every row that freezing or thawing one changes; a selection change reports what it deselected, then what it selected.
    - `SortCompare`: Raised in every grid that is not virtual, bound or not; a column's SortComparison decides without asking.
    - `UserAddedRow`: e.RowIndex and e.Item stand for e.Row.
    - `UserDeletedRow`: e.RowIndex and e.Item stand for e.Row.
    - `UserDeletingRow`: e.Row is the row view; e.RowIndex and e.Item are passed too.
  - dropped:
    - `CellStyleContentChanged`: A DataGridViewCellStyle is a value, so no style changes in place; a changed one is assigned whole and raises that level's style-changed event.
    - `ColumnDividerWidthChanged`: Columns have no divider of their own, so it never changes.
    - `RowDividerHeightChanged`: Rows have no divider of their own, so it never changes.
    - `RowUnshared`: The grid keeps no row objects, so no row is shared or ever unshared.

- Methods:
  - mapped: `Columns.Add`, `Rows.Add`, `Rows.Insert`, `Rows.Remove`, `Rows.RemoveAt`, `Rows.Clear`, `ClearSelection`, `SelectAll`, `AutoResizeColumn`, `AutoResizeRow`
  - mapped with a difference:
    - `Columns.AddRange` (→ `Columns.Add`): The columns are added one by one.
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `DataGridViewButtonColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind Button: the cell paints a push button captioned with its value; a press raises CellContentClick.

- Properties:
  - mapped: `Text`, `UseColumnTextForButtonValue` (→ `UseColumnTextForValue`)
  - dropped:
    - `FlatStyle`: The button is painted in the platform's own theme.

### `DataGridViewCell` → `DataGridViewCell` (mapped)

Derives from `DataGridViewElement`.

- Properties:
  - mapped: `ColumnIndex`, `DataGridView`, `FormattedValue`, `OwningColumn`, `OwningRow`, `RowIndex`
  - mapped with a difference:
    - `ContextMenuStrip`: Kept with the row item and the column; it starts the grid's CellContextMenuStripNeeded.
    - `ErrorText`: Kept with the row item and the column; it comes before the column's ErrorTextSelector.
    - `InheritedStyle`: The cell's style, the row's, on an alternating row AlternatingRowsDefaultCellStyle, RowsDefaultCellStyle, the column's and the grid's DefaultCellStyle; a member none of them sets is empty, as the theme supplies it.
    - `ReadOnly`: Setting it sets the cell's own; reading it also reads true in a read-only grid, column or row, as in WinForms.
    - `Style`: A value kept with the row item and the column, at the top of the style chain over the column's CellStyleSelector; assign a whole style to change it.
    - `Tag`: Kept with the row item and the column, so it follows the item through sorting.
    - `ToolTipText`: Kept with the row item and the column; it comes before the column's TooltipSelector.
    - `Value`: Stored through the column's ValueSetter, else its TextSetter, else into an unbound object[] row; a column with none of them throws NotSupportedException.

### `DataGridViewCellCollection` → `DataGridViewCellCollection` (mapped)

Derives from `BaseCollection`.

- Properties:
  - mapped: `Count`

- Events:
  - dropped:
    - `CollectionChanged`: A row's cells follow the grid's columns, whose CollectionChanged reports the change.

### `DataGridViewCellStyle` → `DataGridViewCellStyle` (mapped)

Derives from `Object`.

- Properties:
  - mapped: `Alignment` (enum), `BackColor`, `Font` (font), `ForeColor`, `Format`, `FormatProvider`, `NullValue`, `Padding`, `SelectionBackColor`, `SelectionForeColor`, `Tag`, `WrapMode` (enum)
  - mapped with a difference:
    - `DataSourceNullValue`: Stored by an edit parsed to the column's ValueType that leaves the cell showing NullValue; unset, a reference-type member gets null and any other DBNull.

- Methods:
  - translated:
    - `ApplyStyle` (call: `{target} = ({0}).InheritFrom({target});`): The style takes every member the other one sets; the changed value is written back to the property, or to every property a local was read from or given to, as WinForms' shared style would change there. A field or parameter it cannot write back is reported.
    - `Clone` (call: `_ = ({target});`): Reading a value copies it; new DataGridViewCellStyle(other) becomes (other), or (other) with { … } with an initializer.

### `DataGridViewCheckBoxColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind Check: the cell reads CheckedSelector and writes CheckedSetter.

- Properties:
  - mapped: `ThreeState`
  - mapped with a difference:
    - `FalseValue`: Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row.
    - `IndeterminateValue`: Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row.
    - `TrueValue`: Read and stored as the cell's value when the column has no CheckedSelector, as for an unbound row.
  - dropped:
    - `FlatStyle`: The check box is painted in the platform's own theme.

### `DataGridViewColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewBand`. One toolkit class covers every column type; DataGridViewColumnKind picks how the cells render and edit. A designer column becomes an unbound column (new DataGridViewColumn("") with its Kind) that shows its cell of an unbound row until its ValueSelector is set.

- Properties:
  - mapped: `DisplayIndex`, `FillWeight`, `HeaderText`, `MinimumWidth`, `Name`, `ReadOnly`, `SortMode` (enum), `Tag`, `Width`
  - mapped with a difference:
    - `AutoSizeMode` (enum): NotSet and None both follow the grid's AutoSizeColumnsMode; the header and displayed-cell modes measure the visible rows, as AllCells does.
    - `ContextMenuStrip`: Opened by a right-click on the column's cells when no CellContextMenuStripNeeded or RowContextMenuStripNeeded handler gave a menu.
    - `DataPropertyName`: Where the importer knows the grid's item type (a typed BindingSource or list, a DataTable row by column name) it writes the column's compiled ValueSelector, with TextSetter (a string) or ValueSetter and ValueType for edits; otherwise the name resolves through the items' [Bindable] lookup, and the import reports it.
    - `DefaultCellStyle`: A value: the column level of the style chain.
    - `Frozen`: Frozen columns form the leading display run and stay put while the rest scroll.
    - `HeaderCell`: A view over the column: its Value is HeaderText, its ToolTipText the column's; one assigned whole hands its settings over.
    - `Resizable` (enum): NotSet follows the grid's AllowUserToResizeColumns.
    - `ToolTipText`: The header's tip, shown while ShowCellToolTips is on; the column's TooltipSelector gives the cells theirs.
    - `ValueType`: The type a text edit converts to; set by hand, as the toolkit does not read it from the bound member.
    - `Visible`: A hidden column takes no space and the current cell leaves it, as in WinForms.
  - dropped:
    - `CellTemplate`: The grid keeps no cell objects: the column's Kind, which the column type gives, and its selectors stand for the template.
    - `DividerWidth`: Columns have no divider of their own; the grid lines separate them.

### `DataGridViewColumnCollection` → `DataGridViewColumnCollection` (mapped)

Derives from `BaseCollection`.

- Properties:
  - mapped: `Count`

- Events:
  - mapped: `CollectionChanged`

- Methods:
  - mapped: `Add`, `AddRange`, `Insert`, `Remove`, `RemoveAt`, `Clear`, `Contains`, `IndexOf`

### `DataGridViewColumnHeaderCell` → `DataGridViewColumnHeaderCell` (mapped)

Derives from `DataGridViewHeaderCell`.

- Properties:
  - mapped with a difference:
    - `InheritedStyle`: The header's own style, then the grid's ColumnHeaderDefaultCellStyle and DefaultCellStyle.
    - `SortGlyphDirection` (enum): Follows the grid's sort unless code sets it; the next sort clears what code set.
    - `Style`: The header's own, over the grid's ColumnHeaderDefaultCellStyle; a value, so assign a changed copy.
    - `Value`: The column's HeaderText.
  - dropped:
    - `ErrorText`: A column header shows no error glyph.

### `DataGridViewComboBoxColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind ComboBox: the cell offers the choices of Items or DataSource (or ItemsSelector), shown through ItemDisplaySelector, holds the ItemValueSelector member of the pick and writes it through ValueSetter.

- Properties:
  - mapped: `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `MaxDropDownItems`
  - mapped with a difference:
    - `AutoComplete`: Typing while the choice popup is open moves to the first choice whose display text starts with the typed text.
    - `DataSource`: A list is read live, an IListSource (a DataTable) through its list, any other sequence when set.
    - `DisplayMember`: Where the importer knows the choices' item type it writes the column's compiled ItemDisplaySelector and ItemValueSelector instead, either member standing in for the other as in WinForms; otherwise the name resolves through the choices' [Bindable] lookup.
    - `DisplayStyle` (enum): ComboBox draws as DropDownButton does: the text and the drop-down arrow, in the platform's theme.
    - `Items`: The choices while no DataSource is set.
    - `Sorted`: Sorts the Items choices by their display text; a DataSource or ItemsSelector keeps its order.
    - `ValueMember`: Where the importer knows the choices' item type it writes the column's compiled ItemDisplaySelector and ItemValueSelector instead, either member standing in for the other as in WinForms; otherwise the name resolves through the choices' [Bindable] lookup.
  - dropped:
    - `FlatStyle`: The cell is painted in the platform's own theme.

### `DataGridViewComboBoxEditingControl` → `DataGridViewComboBoxEditingControl` (mapped)

Derives from `ComboBox`. The grid's popup list picks; the control is not shown, its Items are the cell's choices and SelectedIndex follows the pick (SelectedIndexChanged comes before the value is stored). DropDownStyle set on it changes nothing.

- Properties:
  - mapped: `EditingControlDataGridView`, `EditingControlFormattedValue`, `EditingControlRowIndex`, `EditingControlValueChanged`

- Methods:
  - mapped: `GetEditingControlFormattedValue`, `PrepareEditingControlForEdit`

### `DataGridViewImageColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind Image: the cell paints its value as an image, else the column's Image, laid out by ImageLayout; a click on it raises CellContentClick.

- Properties:
  - mapped: `Image` (image), `ImageLayout` (enum)
  - mapped with a difference:
    - `Description`: Names the cells' image for assistive technology.
    - `Icon` (image): Icons are images too: the column's Image shows in the cells without a value.
  - dropped:
    - `ValuesAreIcons`: Icons and images are both IImage values, so the cells need not be told which.

### `DataGridViewLinkColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind Link: the cell paints its value as a link; a click raises CellContentClick.

- Properties:
  - mapped: `Text`, `UseColumnTextForLinkValue` (→ `UseColumnTextForValue`)
  - dropped:
    - `ActiveLinkColor`: Links take the theme's link colour.
    - `LinkBehavior`: Links are painted the platform's way.
    - `LinkColor`: Links take the theme's link colour.
    - `TrackVisitedState`: Links keep no visited state.
    - `VisitedLinkColor`: Links take the theme's link colour.

### `DataGridViewRow` → `DataGridViewRow` (mapped)

Derives from `DataGridViewBand`.

- Properties:
  - mapped: `Cells`, `DataBoundItem`, `DataGridView`, `Index`, `IsNewRow`
  - mapped with a difference:
    - `DefaultCellStyle`: A value kept with the row item: the row level of the style chain, over the grid's RowStyleSelector.
    - `ErrorText`: Kept with the row item; it comes before the grid's RowErrorTextSelector.
    - `HeaderCell`: A view over the row: its Value, kept with the row item, paints in the row header; one assigned whole hands its settings over.
    - `Height`: Kept with the row item, at least its MinimumHeight; the row keeps the height the user drags it to.
    - `InheritedStyle`: The row's style, then on an alternating row AlternatingRowsDefaultCellStyle, RowsDefaultCellStyle and the grid's DefaultCellStyle; a member none of them sets is empty, as the theme supplies it.
    - `MinimumHeight`: Kept with the row item; 4 pixels while unset, where WinForms' default is 3.
    - `Selected`: Settable in FullRowSelect and RowHeaderSelect; selecting a row in the other modes throws, as in WinForms.
  - dropped:
    - `DividerHeight`: Rows have no divider of their own; the grid lines separate them.

### `DataGridViewRowCollection` → `DataGridViewRowCollection` (mapped)

Derives from `Object`.

- Properties:
  - mapped: `Count`

- Events:
  - dropped:
    - `CollectionChanged`: RowsAdded and RowsRemoved report the same changes on the grid.

- Methods:
  - mapped: `Add`, `Insert`, `Remove`, `RemoveAt`, `Clear`, `Contains`, `IndexOf`

### `DataGridViewRowHeaderCell` → `DataGridViewRowHeaderCell` (mapped)

Derives from `DataGridViewHeaderCell`.

- Properties:
  - mapped with a difference:
    - `ErrorText`: The row's ErrorText.
    - `InheritedStyle`: The header's own style, then the grid's RowHeaderDefaultCellStyle and DefaultCellStyle.
    - `Style`: The header's own, over the grid's RowHeaderDefaultCellStyle; a value, so assign a changed copy.
    - `ToolTipText`: Shown while ShowCellToolTips is on; the row's error text comes first while ShowRowErrors is on.
    - `Value`: Kept with the row item and painted as text beside the current-row marker.

### `DataGridViewSelectedCellCollection` → `DataGridViewSelectedCellCollection` (mapped)

Derives from `BaseCollection`.

- Properties:
  - mapped: `Count`

### `DataGridViewSelectedColumnCollection` → `DataGridViewSelectedColumnCollection` (mapped)

Derives from `BaseCollection`.

- Properties:
  - mapped: `Count`

### `DataGridViewSelectedRowCollection` → `DataGridViewSelectedRowCollection` (mapped)

Derives from `BaseCollection`.

- Properties:
  - mapped: `Count`

### `DataGridViewTextBoxColumn` → `DataGridViewColumn` (mapped)

Derives from `DataGridViewColumn`. Kind Text: the cell edits in a TextBox through TextSetter, or ValueSetter with ValueType.

- Properties:
  - mapped with a difference:
    - `MaxInputLength`: Caps what the user types into the cell's editor; values code or a selector stores are not cut, as in WinForms.
    - `SortMode` (enum): Columns default to NotSortable in the toolkit (WinForms text columns: Automatic); set it to Automatic to keep header-click sorting.

### `DataGridViewTextBoxEditingControl` → `DataGridViewTextBoxEditingControl` (mapped)

Derives from `TextBox`.

- Properties:
  - mapped: `EditingControlDataGridView`, `EditingControlFormattedValue`, `EditingControlRowIndex`, `EditingControlValueChanged`

- Methods:
  - mapped: `GetEditingControlFormattedValue`, `PrepareEditingControlForEdit`

### `DataManipulator` → `Hawkynt.NativeForms.Charting.ChartDataManipulator` (mapped)

Financial formulas and the export to a DataSet are not available yet.

- Properties:
  - mapped: `FilterMatchedPoints`, `FilterSetEmptyPoints`, `IsEmptyPointIgnored`, `Statistics`

- Methods:
  - mapped: `Sort`, `InsertEmptyPoints`, `Filter`, `FilterTopN`, `Group`, `GroupByAxisLabel`, `CopySeriesValues`

### `DataPoint` → `Hawkynt.NativeForms.Charting.ChartPoint` (mapped)

Derives from `DataPointCustomProperties`; its members do not carry over.

- Properties:
  - mapped: `AxisLabel`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Color`, `CustomProperties`, `Font` (font), `IsEmpty`, `IsValueShownAsLabel`, `IsVisibleInLegend`, `Label`, `LabelAngle`, `LabelBackColor`, `LabelBorderColor`, `LabelBorderDashStyle`, `LabelBorderWidth`, `LabelForeColor`, `LabelFormat`, `LabelToolTip`, `LegendText`, `LegendToolTip`, `MarkerBorderColor`, `MarkerBorderWidth`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStyle`, `Tag`, `ToolTip`, `XValue`, `YValues`
  - dropped:
    - `Name`: A point has no name; EmptyPointStyle is one.

- Methods:
  - mapped: `Clone`, `GetValueByName`, `IsCustomPropertySet`, `GetCustomProperty`, `SetCustomProperty`, `DeleteCustomProperty`

### `DataPointComparer` → `Hawkynt.NativeForms.Charting.ChartPointComparer` (mapped)

### `DateTimePicker` → `DateTimePicker` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `CalendarFont` (font), `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `CustomFormat`, `DropDownAlign` (enum), `Format` (enum), `MaxDate`, `MinDate`, `RightToLeftLayout`, `ShowCheckBox`, `ShowUpDown`, `Value`

- Events:
  - mapped: `CloseUp`, `DropDown`, `FormatChanged`, `RightToLeftLayoutChanged`, `ValueChanged`

### `DomainUpDown` → `DomainUpDown` (mapped)

Derives from `UpDownBase`.

- Properties:
  - mapped: `Items` (through `Items.Add`), `Sorted`, `Wrap`

- Events:
  - mapped: `SelectedItemChanged`

- Methods:
  - mapped: `Items.Add`

### `ElementPosition` → `Hawkynt.NativeForms.Charting.ChartElementPosition` (mapped)

- Properties:
  - mapped: `Auto`, `Bottom`, `Height`, `Right`, `Size`, `Width`, `X`, `Y`

- Methods:
  - mapped: `ToRectangleF`, `FromRectangleF`

### `EllipseAnnotation` → `Hawkynt.NativeForms.Charting.EllipseAnnotation` (mapped)

Derives from `TextAnnotation`.

### `ErrorProvider` → `ErrorProvider` (mapped)

- Properties:
  - mapped: `BlinkRate`, `BlinkStyle` (enum), `Icon` (image), `RightToLeft`, `Tag`
  - mapped with a difference:
    - `ContainerControl`: The control whose BindingContext finds the currency of DataSource; each icon still goes into the parent of the control it marks.
    - `DataMember`: The list in DataSource whose current item's errors show.
    - `DataSource`: The current item's IDataErrorInfo errors show beside the controls bound to it, through ContainerControl's BindingContext.
  - dropped:
    - `Site`: The design-time site the WinForms designer hosts the component in; NativeForms components are not sited, and InitializeComponent never sets it.

- Events:
  - mapped: `RightToLeftChanged`

- Methods:
  - mapped: `SetError`, `SetIconAlignment`, `SetIconPadding`
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `FlatButtonAppearance` → `Hawkynt.NativeForms.WinForms.FlatButtonAppearance` (mapped)

Derives from `Object`.

- Properties:
  - compat:
    - `BorderColor` (from `Hawkynt.NativeForms.WinForms`): Reads and writes the button's FlatBorderColor.
    - `BorderSize` (from `Hawkynt.NativeForms.WinForms`): Reads and writes the button's FlatBorderSize.
    - `CheckedBackColor` (from `Hawkynt.NativeForms.WinForms`): Reads and writes the button's FlatCheckedBackColor.
    - `MouseDownBackColor` (from `Hawkynt.NativeForms.WinForms`): Reads and writes the button's FlatMouseDownBackColor.
    - `MouseOverBackColor` (from `Hawkynt.NativeForms.WinForms`): Reads and writes the button's FlatMouseOverBackColor.

### `FlowLayoutPanel` → `FlowLayoutPanel` (mapped)

Derives from `Panel`.

- Properties:
  - mapped: `FlowDirection` (enum), `WrapContents`

### `FolderBrowserDialog` → `FolderBrowserDialog` (mapped)

Derives from `CommonDialog`.

- Properties:
  - mapped: `AddToRecent`, `AutoUpgradeEnabled`, `Description`, `InitialDirectory`, `Multiselect`, `OkRequiresInteraction`, `RootFolder`, `SelectedPath`, `ShowHiddenFiles`, `ShowNewFolderButton`, `ShowPinnedPlaces`, `UseDescriptionForTitle`

### `FontDialog` → `FontDialog` (mapped)

Derives from `CommonDialog`.

- Properties:
  - mapped: `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Color`, `FixedPitchOnly`, `Font` (font), `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`

- Events:
  - mapped: `Apply`

### `Form` → `Form` (mapped)

Derives from `ContainerControl`.

- Properties:
  - mapped: `AcceptButton`, `AutoScaleDimensions`, `AutoScaleMode` (enum), `AutoSize`, `AutoSizeMode` (enum), `AutoValidate` (enum), `CancelButton`, `ClientSize`, `ControlBox`, `FormBorderColor`, `FormBorderStyle` (enum), `FormCaptionBackColor`, `FormCaptionTextColor`, `FormCornerPreference` (enum), `FormScreenCaptureMode` (enum), `HelpButton`, `IsMdiContainer`, `KeyPreview`, `MainMenuStrip`, `MaximizeBox`, `MaximumSize`, `MdiChildrenMinimizedAnchorBottom`, `MinimizeBox`, `MinimumSize`, `Opacity`, `RightToLeftLayout`, `SizeGripStyle` (enum), `StartPosition` (enum; WinForms default `System.Windows.Forms.FormStartPosition.WindowsDefaultLocation` written out), `TopMost`, `TransparencyKey`, `WindowState` (enum)
  - mapped with a difference:
    - `Icon` (image): A resource icon becomes SetIcon with its decoded pixels.
    - `ShowIcon`: Off, only Win32 has a caption icon to hide; other window managers draw none.
    - `ShowInTaskbar`: An owned form has no taskbar button of its own either way (WinForms gives it one).
  - translated:
    - `AutoScale` (set: `{target}.AutoScaleMode = ({value}) ? AutoScaleMode.Font : AutoScaleMode.None;`; read: `{target}.AutoScaleMode != AutoScaleMode.None`): The .NET 1.x scaling switch: false turns scaling off (AutoScaleMode.None).
    - `AutoScaleBaseSize` (set: `{target}.AutoScaleMode = AutoScaleMode.Font; {target}.AutoScaleDimensions = new global::System.Drawing.SizeF({value.0} * 6F / 5F, {value.1});`; read: `new global::System.Drawing.Size((int)global::System.Math.Round({target}.AutoScaleDimensions.Width * 5F / 6F), (int){target}.AutoScaleDimensions.Height)`): The .NET 1.x font measure becomes AutoScaleDimensions with AutoScaleMode.Font, the width scaled by 6/5 from the pangram measure to the average character width (5 × 13, MS Sans Serif 8.25, becomes 6 × 13); in InitializeComponent the import writes the literal values.
    - `Menu` (set: `{value}.Dock = DockStyle.Top; {target}.Controls.Add({value});`; read: `global::System.Linq.Enumerable.FirstOrDefault(global::System.Linq.Enumerable.OfType<MenuStrip>({target}.Controls))`): The MainMenu becomes a MenuStrip docked at the top of the client area. In InitializeComponent the form grows by the strip's height and its other controls move down, so the layout keeps its place (#468).
  - dropped:
    - `AllowTransparency`: Each backend makes the window translucent when Opacity or TransparencyKey asks for it; there is nothing to allow first.

- Events:
  - mapped: `Activated`, `AutoSizeChanged`, `AutoValidateChanged`, `Deactivate`, `DpiChanged`, `FormBorderColorChanged`, `FormCaptionBackColorChanged`, `FormCaptionTextColorChanged`, `FormClosed`, `FormClosing`, `FormCornerPreferenceChanged`, `HelpButtonClicked`, `InputLanguageChanged`, `InputLanguageChanging`, `Load`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate`, `MinimumSizeChanged`, `ResizeBegin`, `ResizeEnd`, `RightToLeftLayoutChanged`, `Shown`
  - mapped with a difference:
    - `Closed` (→ `FormClosed`): The obsolete Closed event is FormClosed, raised at the same point; its handler binds unchanged.
    - `Closing` (→ `FormClosing`): The obsolete Closing event is FormClosing, raised at the same point; its handler binds unchanged.
  - dropped:
    - `MenuComplete`: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuDeactivate on itself instead, so the handler never runs.
    - `MenuStart`: Raised for the native menu loop of the removed MainMenu; a MenuStrip raises MenuActivate on itself instead, so the handler never runs.

- Methods:
  - mapped: `PerformAutoScale`, `Validate`, `ValidateChildren`, `Show`, `ShowDialog`

### `Grid` → `Hawkynt.NativeForms.Charting.ChartGrid` (mapped)

- Properties:
  - mapped: `Enabled`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `LineColor`, `LineDashStyle`, `LineWidth`

### `GroupBox` → `GroupBox` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AutoSize`, `AutoSizeMode` (enum), `FlatStyle` (enum), `Padding` (WinForms default `new System.Windows.Forms.Padding(3)` written out)
  - dropped:
    - `UseCompatibleTextRendering`: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

- Events:
  - mapped: `AutoSizeChanged`

### `HScrollBar` → `HScrollBar` (mapped)

Derives from `ScrollBar`.

### `HelpProvider` → `HelpProvider` (mapped)

- Properties:
  - mapped: `HelpNamespace`, `Tag`

- Methods:
  - mapped: `SetHelpKeyword`, `SetHelpNavigator`, `SetHelpString`, `SetShowHelp`

### `HitTestResult` → `Hawkynt.NativeForms.Charting.ChartHitTestResult` (mapped)

- Properties:
  - mapped: `Axis`, `ChartArea`, `ChartElementType` (→ `ElementType`), `Object`, `PointIndex`, `Series`

### `HorizontalLineAnnotation` → `Hawkynt.NativeForms.Charting.HorizontalLineAnnotation` (mapped)

Derives from `LineAnnotation`.

### `HtmlDocument` → `Hawkynt.NativeForms.WinForms.HtmlDocument` (mapped)

Derives from `Object`. Reading and changing it runs a script in the page and waits for the answer; its events arrive after the page's own handlers ran, and an object of an earlier document is detached.

- Properties:
  - compat:
    - `ActiveElement` (from `Hawkynt.NativeForms.WinForms`)
    - `ActiveLinkColor` (from `Hawkynt.NativeForms.WinForms`)
    - `All` (from `Hawkynt.NativeForms.WinForms`)
    - `BackColor` (from `Hawkynt.NativeForms.WinForms`)
    - `Body` (from `Hawkynt.NativeForms.WinForms`)
    - `Cookie` (from `Hawkynt.NativeForms.WinForms`)
    - `DefaultEncoding` (from `Hawkynt.NativeForms.WinForms`)
    - `Domain` (from `Hawkynt.NativeForms.WinForms`)
    - `Encoding` (from `Hawkynt.NativeForms.WinForms`)
    - `Focused` (from `Hawkynt.NativeForms.WinForms`)
    - `ForeColor` (from `Hawkynt.NativeForms.WinForms`)
    - `Forms` (from `Hawkynt.NativeForms.WinForms`)
    - `Images` (from `Hawkynt.NativeForms.WinForms`)
    - `LinkColor` (from `Hawkynt.NativeForms.WinForms`)
    - `Links` (from `Hawkynt.NativeForms.WinForms`)
    - `RightToLeft` (from `Hawkynt.NativeForms.WinForms`)
    - `Title` (from `Hawkynt.NativeForms.WinForms`)
    - `Url` (from `Hawkynt.NativeForms.WinForms`)
    - `VisitedLinkColor` (from `Hawkynt.NativeForms.WinForms`)
    - `Window` (from `Hawkynt.NativeForms.WinForms`)

- Events:
  - compat:
    - `Click` (from `Hawkynt.NativeForms.WinForms`)
    - `ContextMenuShowing` (from `Hawkynt.NativeForms.WinForms`)
    - `Focusing` (from `Hawkynt.NativeForms.WinForms`)
    - `LosingFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseDown` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseLeave` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseMove` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseOver` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseUp` (from `Hawkynt.NativeForms.WinForms`)
    - `Stop` (from `Hawkynt.NativeForms.WinForms`): Never raised: Internet Explorer's onstop (the user pressed Stop) has no counterpart in the engines' documents.

### `HtmlElement` → `Hawkynt.NativeForms.WinForms.HtmlElement` (mapped)

Derives from `Object`. Reading and changing it runs a script in the page and waits for the answer; its events arrive after the page's own handlers ran, and an object of an earlier document is detached.

- Properties:
  - compat:
    - `All` (from `Hawkynt.NativeForms.WinForms`)
    - `CanHaveChildren` (from `Hawkynt.NativeForms.WinForms`)
    - `Children` (from `Hawkynt.NativeForms.WinForms`)
    - `ClientRectangle` (from `Hawkynt.NativeForms.WinForms`)
    - `Document` (from `Hawkynt.NativeForms.WinForms`)
    - `Enabled` (from `Hawkynt.NativeForms.WinForms`)
    - `FirstChild` (from `Hawkynt.NativeForms.WinForms`)
    - `Id` (from `Hawkynt.NativeForms.WinForms`)
    - `InnerHtml` (from `Hawkynt.NativeForms.WinForms`)
    - `InnerText` (from `Hawkynt.NativeForms.WinForms`)
    - `Name` (from `Hawkynt.NativeForms.WinForms`)
    - `NextSibling` (from `Hawkynt.NativeForms.WinForms`)
    - `OffsetParent` (from `Hawkynt.NativeForms.WinForms`)
    - `OffsetRectangle` (from `Hawkynt.NativeForms.WinForms`)
    - `OuterHtml` (from `Hawkynt.NativeForms.WinForms`)
    - `OuterText` (from `Hawkynt.NativeForms.WinForms`)
    - `Parent` (from `Hawkynt.NativeForms.WinForms`)
    - `ScrollLeft` (from `Hawkynt.NativeForms.WinForms`)
    - `ScrollRectangle` (from `Hawkynt.NativeForms.WinForms`)
    - `ScrollTop` (from `Hawkynt.NativeForms.WinForms`)
    - `Style` (from `Hawkynt.NativeForms.WinForms`)
    - `TabIndex` (from `Hawkynt.NativeForms.WinForms`)
    - `TagName` (from `Hawkynt.NativeForms.WinForms`)

- Events:
  - compat:
    - `Click` (from `Hawkynt.NativeForms.WinForms`)
    - `DoubleClick` (from `Hawkynt.NativeForms.WinForms`)
    - `Drag` (from `Hawkynt.NativeForms.WinForms`)
    - `DragEnd` (from `Hawkynt.NativeForms.WinForms`)
    - `DragLeave` (from `Hawkynt.NativeForms.WinForms`)
    - `DragOver` (from `Hawkynt.NativeForms.WinForms`)
    - `Focusing` (from `Hawkynt.NativeForms.WinForms`)
    - `GotFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `KeyDown` (from `Hawkynt.NativeForms.WinForms`)
    - `KeyPress` (from `Hawkynt.NativeForms.WinForms`)
    - `KeyUp` (from `Hawkynt.NativeForms.WinForms`)
    - `LosingFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `LostFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseDown` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseEnter` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseLeave` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseMove` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseOver` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseUp` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlElementCollection` → `Hawkynt.NativeForms.WinForms.HtmlElementCollection` (mapped)

Derives from `Object`. A snapshot of the elements, taken when it was asked for.

- Properties:
  - compat:
    - `Count` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlElementErrorEventArgs` → `Hawkynt.NativeForms.WinForms.HtmlElementErrorEventArgs` (mapped)

Derives from `EventArgs`. The error has already reached the page's console, so Handled does not suppress it.

- Properties:
  - compat:
    - `Description` (from `Hawkynt.NativeForms.WinForms`)
    - `Handled` (from `Hawkynt.NativeForms.WinForms`)
    - `LineNumber` (from `Hawkynt.NativeForms.WinForms`)
    - `Url` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlElementEventArgs` → `Hawkynt.NativeForms.WinForms.HtmlElementEventArgs` (mapped)

Derives from `EventArgs`. The page's handlers already ran, so ReturnValue and BubbleEvent neither cancel nor stop the event.

- Properties:
  - compat:
    - `AltKeyPressed` (from `Hawkynt.NativeForms.WinForms`)
    - `BubbleEvent` (from `Hawkynt.NativeForms.WinForms`)
    - `ClientMousePosition` (from `Hawkynt.NativeForms.WinForms`)
    - `CtrlKeyPressed` (from `Hawkynt.NativeForms.WinForms`)
    - `EventType` (from `Hawkynt.NativeForms.WinForms`)
    - `FromElement` (from `Hawkynt.NativeForms.WinForms`)
    - `KeyPressedCode` (from `Hawkynt.NativeForms.WinForms`)
    - `MouseButtonsPressed` (from `Hawkynt.NativeForms.WinForms`)
    - `MousePosition` (from `Hawkynt.NativeForms.WinForms`)
    - `OffsetMousePosition` (from `Hawkynt.NativeForms.WinForms`)
    - `ReturnValue` (from `Hawkynt.NativeForms.WinForms`)
    - `ShiftKeyPressed` (from `Hawkynt.NativeForms.WinForms`)
    - `ToElement` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlHistory` → `Hawkynt.NativeForms.WinForms.HtmlHistory` (mapped)

Derives from `Object`.

- Properties:
  - compat:
    - `Length` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlWindow` → `Hawkynt.NativeForms.WinForms.HtmlWindow` (mapped)

Derives from `Object`. Reading and changing it runs a script in the page and waits for the answer; its events arrive after the page's own handlers ran, and an object of an earlier document is detached.

- Properties:
  - compat:
    - `Document` (from `Hawkynt.NativeForms.WinForms`)
    - `Frames` (from `Hawkynt.NativeForms.WinForms`)
    - `History` (from `Hawkynt.NativeForms.WinForms`)
    - `IsClosed` (from `Hawkynt.NativeForms.WinForms`)
    - `Name` (from `Hawkynt.NativeForms.WinForms`)
    - `Opener` (from `Hawkynt.NativeForms.WinForms`)
    - `Parent` (from `Hawkynt.NativeForms.WinForms`)
    - `Position` (from `Hawkynt.NativeForms.WinForms`)
    - `Size` (from `Hawkynt.NativeForms.WinForms`)
    - `StatusBarText` (from `Hawkynt.NativeForms.WinForms`)
    - `Url` (from `Hawkynt.NativeForms.WinForms`)
    - `WindowFrameElement` (from `Hawkynt.NativeForms.WinForms`)

- Events:
  - compat:
    - `Error` (from `Hawkynt.NativeForms.WinForms`)
    - `GotFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `Load` (from `Hawkynt.NativeForms.WinForms`)
    - `LostFocus` (from `Hawkynt.NativeForms.WinForms`)
    - `Resize` (from `Hawkynt.NativeForms.WinForms`)
    - `Scroll` (from `Hawkynt.NativeForms.WinForms`)
    - `Unload` (from `Hawkynt.NativeForms.WinForms`)

### `HtmlWindowCollection` → `Hawkynt.NativeForms.WinForms.HtmlWindowCollection` (mapped)

Derives from `Object`. A snapshot of the frames, taken when it was asked for.

- Properties:
  - compat:
    - `Count` (from `Hawkynt.NativeForms.WinForms`)

### `IDataPointFilter` → `Hawkynt.NativeForms.Charting.IChartPointFilter` (mapped)

### `IWin32Window` → `IWin32Window` (mapped)

- Properties:
  - mapped: `Handle`

### `ImageAnnotation` → `Hawkynt.NativeForms.Charting.ImageAnnotation` (mapped)

Derives from `Annotation`.

- Properties:
  - mapped: `Image`, `ImageTransparentColor`, `ImageWrapMode`

### `ImageList` → `ImageList` (mapped)

- Properties:
  - mapped: `ColorDepth` (enum), `ImageSize`, `Tag`, `TransparentColor`
  - translated:
    - `ImageStream` (set: `{target}.Clear(); {target}.AddRange({value});`; read: `{target}`): A stream from the .resx becomes one AddPng per image, keyed by Images.SetKeyName; in code the stream is the list itself, and assigning one copies its images.

- Methods:
  - mapped: `Images.SetKeyName` (→ `SetKeyName`)

### `Label` → `Label` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AutoEllipsis`, `AutoSize`, `BorderStyle` (enum), `FlatStyle` (enum), `Image` (image), `ImageAlign` (enum), `ImageIndex`, `ImageKey`, `ImageList`, `LiveSetting` (enum), `TextAlign` (enum), `UseMnemonic`
  - dropped:
    - `UseCompatibleTextRendering`: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.

- Events:
  - mapped: `AutoSizeChanged`, `TextAlignChanged`

### `LabelStyle` → `Hawkynt.NativeForms.Charting.ChartLabelStyle` (mapped)

- Properties:
  - mapped: `Angle`, `Enabled`, `Font` (font), `ForeColor`, `Format`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsEndLabelVisible`, `IsStaggered`

### `Legend` → `Hawkynt.NativeForms.Charting.ChartLegend` (mapped)

Derives from `ChartNamedElement`. Docking is the legend's Position here, so its place in percent is ElementPosition.

- Properties:
  - mapped: `Alignment`, `AutoFitMinFontSize`, `BackColor` (→ `BackgroundColor`), `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `CellColumns`, `CustomItems`, `DockedToChartArea`, `Docking` (→ `Position`), `Enabled` (→ `Visible`), `Font` (font), `ForeColor` (→ `TextColor`), `HeaderSeparator`, `HeaderSeparatorColor`, `InsideChartArea` (→ `DockedToChartArea`), `InterlacedRows`, `InterlacedRowsColor`, `IsDockedInsideChartArea`, `IsEquallySpacedItems`, `IsTextAutoFit`, `ItemColumnSeparator`, `ItemColumnSeparatorColor`, `LegendItemOrder`, `LegendStyle`, `Position` (→ `ElementPosition`), `ShadowColor`, `ShadowOffset`, `TableStyle`, `Title`, `TitleAlignment`, `TitleBackColor`, `TitleFont` (font), `TitleForeColor`, `TitleSeparator`, `TitleSeparatorColor`

- Methods:
  - mapped: `CustomItems.Add`, `CellColumns.Add`

### `LegendCell` → `Hawkynt.NativeForms.Charting.LegendCell` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `Alignment`, `BackColor`, `CellSpan`, `CellType`, `Font` (font), `ForeColor`, `Image`, `ImageSize`, `ImageTransparentColor`, `Margins`, `SeriesSymbolSize`, `Text`, `ToolTip`

### `LegendCellColumn` → `Hawkynt.NativeForms.Charting.LegendCellColumn` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `Alignment`, `BackColor`, `ColumnType`, `Font` (font), `ForeColor`, `HeaderAlignment`, `HeaderBackColor`, `HeaderFont` (font), `HeaderForeColor`, `HeaderText`, `Margins`, `MaximumWidth`, `MinimumWidth`, `SeriesSymbolSize`, `Text`, `ToolTip`

### `LegendItem` → `Hawkynt.NativeForms.Charting.LegendItem` (mapped)

- Properties:
  - mapped: `BackImageTransparentColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Cells`, `Color`, `Enabled`, `Image`, `ImageStyle` (→ `SymbolType`), `MarkerBorderColor`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStyle`, `Name` (→ `Text`), `ShadowColor`, `ShadowOffset`, `Tag`, `ToolTip`

- Methods:
  - mapped: `Cells.Add`

### `LineAnnotation` → `Hawkynt.NativeForms.Charting.LineAnnotation` (mapped)

Derives from `Annotation`.

- Properties:
  - mapped: `EndCap`, `IsInfinitive` (→ `IsInfinite`), `StartCap`

### `LinkLabel` → `LinkLabel` (mapped)

Derives from `Label`.

- Properties:
  - mapped: `ActiveLinkColor`, `DisabledLinkColor`, `LinkArea`, `LinkBehavior` (enum), `LinkColor`, `LinkVisited`, `VisitedLinkColor`

- Events:
  - mapped: `LinkClicked`

- Methods:
  - mapped: `Links.Add`, `Links.Clear`, `Links.Remove`, `Links.RemoveAt`

### `ListBox` → `ListBox` (mapped)

Derives from `ListControl`.

- Properties:
  - mapped: `BorderStyle` (enum), `ColumnWidth`, `DrawMode` (enum), `HorizontalExtent`, `HorizontalScrollbar`, `IntegralHeight`, `ItemHeight`, `Items` (through `Items.Add`), `MultiColumn`, `ScrollAlwaysVisible`, `SelectionMode` (enum), `Sorted`, `UseTabStops`

- Events:
  - mapped: `DrawItem`, `MeasureItem`, `SelectedIndexChanged`

- Methods:
  - mapped: `Items.Add`, `Items.AddRange`

### `ListView` → `ListView` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `Activation` (enum), `Alignment` (enum), `AllowColumnReorder`, `AutoArrange`, `BackgroundImageTiled`, `BorderStyle` (enum), `CheckBoxes`, `Columns` (through `Columns.Add`), `FullRowSelect` (WinForms default `false` written out), `GridLines`, `GroupImageList`, `Groups` (through `Groups.Add`), `HeaderStyle` (enum), `HideSelection` (WinForms default `false` written out), `HotTracking`, `HoverSelection`, `Items` (through `Items.Add`), `LabelEdit`, `LabelWrap`, `LargeImageList`, `MultiSelect`, `OwnerDraw`, `RightToLeftLayout`, `Scrollable`, `ShowGroups`, `ShowItemToolTips`, `SmallImageList`, `Sorting` (enum), `StateImageList`, `TileSize`, `View` (enum; WinForms default `System.Windows.Forms.View.LargeIcon` written out), `VirtualListSize`, `VirtualMode`
  - dropped:
    - `UseCompatibleStateImageBehavior`: NativeForms has one state image behaviour, WinForms' with this off (what its designer writes): StateImageList images sit before the icon, and with CheckBoxes on images 0 and 1 stand for the check box.

- Events:
  - mapped: `AfterLabelEdit`, `BeforeLabelEdit`, `CacheVirtualItems`, `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `GroupCollapsedStateChanged`, `GroupTaskLinkClick`, `ItemActivate`, `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `RetrieveVirtualItem`, `RightToLeftLayoutChanged`, `SearchForVirtualItem`, `SelectedIndexChanged`, `VirtualItemsSelectionRangeChanged`
  - mapped with a difference:
    - `DrawColumnHeader`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; the DrawBackground, DrawText and DrawDefault members carry over.
    - `DrawItem`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; the DrawBackground, DrawText and DrawDefault members carry over.
    - `DrawSubItem`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; the DrawBackground, DrawText and DrawDefault members carry over. The cell's text is e.Text (WinForms: e.SubItem.Text).

- Methods:
  - mapped: `Columns.Add`, `Columns.AddRange`, `Groups.Add`, `Groups.AddRange`, `Items.Add`, `Items.AddRange`

### `MainMenu` → `MenuStrip` (mapped)

Derives from `Menu`. Form.Menu docks it at the top of the form (see Form.Menu).

- Properties:
  - mapped: `RightToLeft` (enum)

- Events:
  - mapped: `Collapse` (→ `MenuDeactivate`)

- Methods:
  - mapped: `MenuItems.Add` (→ `Items.Add`), `MenuItems.AddRange` (→ `Items.AddRange`)
  - mapped with a difference:
    - `GetForm` (→ `FindForm`): The form the strip is on, which is the form whose Menu it was.
  - compat:
    - `CloneMenu` (from `Hawkynt.NativeForms.WinForms`): A copy with copies of the items; clicking a copied item clicks the original, so its Click handlers run with the original as sender.

### `Margins` → `Hawkynt.NativeForms.Charting.LegendMargins` (mapped)

- Properties:
  - mapped: `Bottom`, `Left`, `Right`, `Top`

### `MaskedTextBox` → `MaskedTextBox` (mapped)

Derives from `TextBoxBase`.

- Properties:
  - mapped: `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `Culture`, `CutCopyMaskFormat` (enum), `HidePromptOnLeave`, `InsertKeyMode` (enum), `Mask`, `PasswordChar`, `PromptChar`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `SelectedText`, `SkipLiterals`, `TextAlign` (enum), `TextMaskFormat` (enum), `UseSystemPasswordChar`

- Events:
  - mapped: `IsOverwriteModeChanged`, `MaskChanged`, `MaskInputRejected`, `TextAlignChanged`, `TypeValidationCompleted`

### `MdiClient` → `MdiClient` (mapped)

Derives from `Control`. The client area of an MDI container; IsMdiContainer creates it, so a designer never writes one.

### `MenuItem` → `ToolStripMenuItem` (mapped)

Derives from `Menu`. An item whose Text is "-" becomes a ToolStripSeparator; new MenuItem(text, onClick[, shortcut]) and new MenuItem(text, items) become the ToolStripMenuItem constructors, and the one with merge settings and handlers an item the compatibility package sets up.

- Properties:
  - mapped: `BarBreak`, `Break`, `Checked`, `Enabled`, `MergeType` (→ `MergeAction`), `OwnerDraw`, `Shortcut` (shortcut), `ShowShortcut` (→ `ShowShortcutKeys`), `Text`, `Visible`
  - mapped with a difference:
    - `MergeOrder` (→ `MergeIndex`): The order is the index the item is merged at, which keeps the order of items whose orders count up from 0.
  - translated:
    - `Index` (Left out: the order of MenuItems.AddRange gives the position.)
    - `Parent` (read: `((object){target}.OwnerItem ?? {target}.Owner)`): The item's owner item, or the strip it is on; read as object, as the successors share no base.
    - `RadioCheck` (set: `{target}.CheckedGroup = {value} ? "RadioCheck" : null;`; read: `({target}.CheckedGroup != null)`): The item shows a bullet in a CheckedGroup. In InitializeComponent each run of radio items between separators is a group of its own; checking one unchecks the others, which WinForms left to the handler.
  - compat:
    - `DefaultItem` (from `Hawkynt.NativeForms.WinForms`): Shown in the bold menu font (ToolStripItem.Font); Windows also runs the default item on a double click of its parent, which the toolkit does not.
    - `MdiList` (from `Hawkynt.NativeForms.WinForms`): The item is its menu strip's MdiWindowListItem; in InitializeComponent the menu strip's MdiWindowListItem is set to it.
    - `Mnemonic` (from `Hawkynt.NativeForms.WinForms`): The uppercase letter after the & in Text, or '\0'.

- Events:
  - mapped: `Click`, `DrawItem`, `MeasureItem`, `Popup` (→ `DropDownOpening`), `Select` (→ `Highlighted`)

- Methods:
  - mapped: `MenuItems.Add` (→ `DropDownItems.Add`), `MenuItems.AddRange` (→ `DropDownItems.AddRange`), `PerformClick`, `PerformSelect` (→ `PerformHighlight`)
  - compat:
    - `CloneMenu` (from `Hawkynt.NativeForms.WinForms`): A copy with copies of the items; clicking a copied item clicks the original, so its Click handlers run with the original as sender.

### `MenuStrip` → `MenuStrip` (mapped)

Derives from `ToolStrip`.

- Properties:
  - mapped: `GripStyle` (enum), `MdiWindowListItem`, `Padding` (WinForms default `new System.Windows.Forms.Padding(6, 2, 0, 2)` written out)

- Events:
  - mapped: `MenuActivate`, `MenuDeactivate`

### `MonthCalendar` → `MonthCalendar` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AnnuallyBoldedDates`, `BoldedDates`, `CalendarDimensions`, `FirstDayOfWeek` (enum), `MaxDate`, `MaxSelectionCount`, `MinDate`, `MonthlyBoldedDates`, `RightToLeftLayout`, `ScrollChange`, `SelectionRange`, `ShowToday`, `ShowTodayCircle`, `ShowWeekNumbers`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`

- Events:
  - mapped: `DateChanged`, `DateSelected`, `RightToLeftLayoutChanged`

- Methods:
  - mapped: `AddAnnuallyBoldedDate`, `AddBoldedDate`, `AddMonthlyBoldedDate`, `RemoveAllAnnuallyBoldedDates`, `RemoveAllBoldedDates`, `RemoveAllMonthlyBoldedDates`, `RemoveAnnuallyBoldedDate`, `RemoveBoldedDate`, `RemoveMonthlyBoldedDate`, `UpdateBoldedDates`
  - translated:
    - `SetDate` (call: `{target}.SetSelectionRange({0}, {0});`)

### `NamedImage` → `Hawkynt.NativeForms.Charting.NamedImage` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `Image`

### `NotifyIcon` → `NotifyIcon` (mapped)

- Properties:
  - mapped: `BalloonTipIcon` (enum), `BalloonTipText`, `BalloonTipTitle`, `ContextMenuStrip`, `Icon` (image), `Tag`, `Text`, `Visible`

- Events:
  - mapped: `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipShown`, `Click`, `DoubleClick`
  - mapped with a difference:
    - `MouseDown`: The position is the pointer's on the screen; WinForms passes 0, 0.
    - `MouseMove`: The position is the pointer's on the screen; WinForms passes 0, 0. The macOS menu bar reports no movement.
    - `MouseUp`: The position is the pointer's on the screen; WinForms passes 0, 0.
  - translated:
    - `MouseClick` (on `Click`, handler gets `new MouseEventArgs(MouseButtons.Left, 0, 0, 0, KeyModifiers.None, 1)`): Raised for the primary button only; the position is 0, 0, as in WinForms.
    - `MouseDoubleClick` (on `DoubleClick`, handler gets `new MouseEventArgs(MouseButtons.Left, 0, 0, 0, KeyModifiers.None, 2)`): Raised for the primary button only; the position is 0, 0, as in WinForms.

### `NumericUpDown` → `NumericUpDown` (mapped)

Derives from `UpDownBase`.

- Properties:
  - mapped: `DecimalPlaces`, `Hexadecimal`, `Increment`, `Maximum`, `Minimum`, `ThousandsSeparator`, `Value`

- Events:
  - mapped: `ValueChanged`

- Methods:
  - mapped: `Accelerations.Add`, `Accelerations.AddRange`
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `OpenFileDialog` → `OpenFileDialog` (mapped)

Derives from `FileDialog`.

- Properties:
  - mapped: `Multiselect`, `ReadOnlyChecked`, `SelectReadOnly`, `ShowPreview`, `ShowReadOnly`

### `PageSetupDialog` → `PageSetupDialog` (mapped)

Derives from `CommonDialog`.

- Properties:
  - mapped: `AllowMargins`, `AllowOrientation`, `AllowPaper`, `AllowPrinter`, `Document`, `EnableMetric`, `MinMargins`, `ShowHelp`, `ShowNetwork`

### `Panel` → `Panel` (mapped)

Derives from `ScrollableControl`.

- Properties:
  - mapped: `AutoSize`, `AutoSizeMode` (enum), `BorderStyle` (enum)

- Events:
  - mapped: `AutoSizeChanged`

### `PictureBox` → `PictureBox` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `BorderStyle` (enum), `ErrorImage` (image), `Image` (image), `ImageLocation`, `InitialImage` (image), `SizeMode` (enum), `WaitOnLoad`

- Events:
  - mapped: `LoadCompleted`, `LoadProgressChanged`, `SizeModeChanged`

- Methods:
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `Point3D` → `Hawkynt.NativeForms.Charting.ChartPoint3D` (mapped)

- Properties:
  - mapped: `PointF`, `X`, `Y`, `Z`

### `PolygonAnnotation` → `Hawkynt.NativeForms.Charting.PolygonAnnotation` (mapped)

Derives from `PolylineAnnotation`.

### `PolylineAnnotation` → `Hawkynt.NativeForms.Charting.PolylineAnnotation` (mapped)

Derives from `Annotation`.

- Properties:
  - mapped: `AllowPathEditing`, `EndCap`, `GraphicsPathPoints` (→ `PathPoints`), `IsFreeDrawPlacement`, `StartCap`
  - translated:
    - `GraphicsPath` (set: `{target}.SetPath({value}.PathPoints, {value}.PathTypes);`): The points of the path are copied; later changes of the path do not reach the annotation.

- Methods:
  - mapped: `GraphicsPathPoints.Add` (→ `PathPoints.Add`)

### `PrintDialog` → `PrintDialog` (mapped)

Derives from `CommonDialog`.

- Properties:
  - mapped: `AllowCurrentPage`, `AllowPrintToFile`, `AllowSelection`, `AllowSomePages`, `Document`, `PrintToFile`, `ShowHelp`, `ShowNetwork`, `UseEXDialog`

### `PrintDocument` → `Printing.PrintDocument` (mapped)

- Properties:
  - mapped: `DocumentName`, `OriginAtMargins`

- Events:
  - mapped: `BeginPrint`, `EndPrint`, `QueryPageSettings`
  - mapped with a difference:
    - `PrintPage`: The handler draws on PrintPageEventArgs.Graphics, an IGraphics in hundredths of an inch; GDI+ calls in its body are converted (#470).

### `PrintPreviewControl` → `PrintPreviewControl` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AutoZoom`, `Columns`, `Document`, `Rows`, `StartPage`, `Zoom`
  - dropped:
    - `UseAntiAlias`: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.

- Events:
  - mapped: `StartPageChanged`

### `PrintPreviewDialog` → `PrintPreviewDialog` (mapped)

Derives from `Form`.

- Properties:
  - mapped: `Document`
  - dropped:
    - `UseAntiAlias`: The preview always draws pages anti-aliased, as every backend draws text and curves; there is no aliased mode to choose.

### `PrintingManager` → `Hawkynt.NativeForms.Charting.ChartPrinting` (mapped)

- Properties:
  - mapped: `PrintDocument`

- Methods:
  - mapped: `Print`, `PrintPreview`, `PageSetup`, `PrintPaint`

### `ProgressBar` → `ProgressBar` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `Step`, `Style` (enum), `Value`

- Events:
  - mapped: `RightToLeftLayoutChanged`

### `PropertyGrid` → `PropertyGrid` (mapped)

Derives from `ContainerControl`.

- Properties:
  - mapped: `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsBorderColor`, `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisibleIfAvailable`, `DisabledItemForeColor`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `LargeButtons`, `LineColor`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`
  - mapped with a difference:
    - `PropertySort` (enum; WinForms default `System.Windows.Forms.PropertySort.CategorizedAlphabetical` written out): NativeForms groups by category in the order the rows are added unless sorted; WinForms' default sorts by category and name.
    - `SelectedObject`: The object describes itself through IGridEditable instead of reflection: the importer marks each class of the project assigned to it [GridEditable] (and partial), and the class of each of its properties with an ExpandableObjectConverter, so the source generator writes its rows, and reports any other object.
    - `ToolbarVisible` (WinForms default `true` written out): NativeForms hides the toolbar unless asked; WinForms shows it by default, and its designer writes nothing for it.
  - dropped:
    - `ActiveControl`: WinForms makes a property grid a ContainerControl only for its own parts; NativeForms draws them itself, so it has no active control, Tab walk or scaling of its own.
    - `AutoScroll`: WinForms hides it on a property grid, which does not scroll its own content.
    - `AutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a property grid: it does not scroll its own content.
    - `AutoScrollMinSize`: Only counts while AutoScroll is on, which WinForms hides on a property grid: it does not scroll its own content.
    - `AutoScrollPosition`: A property grid does not scroll its own content, so it stays at the origin; assigning it moves nothing.
    - `AutoValidate`: Validation of the controls in a property grid belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `CurrentAutoScaleDimensions`: WinForms makes a property grid a ContainerControl only for its own parts; NativeForms draws them itself, so it has no active control, Tab walk or scaling of its own.
    - `DockPadding`: WinForms hides DockPadding on a property grid, which docks no children of its own; set Padding instead.
    - `HorizontalScroll`: A property grid does not scroll its own content, so it has no scroll bars of its own.
    - `UseCompatibleTextRendering`: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
    - `VerticalScroll`: A property grid does not scroll its own content, so it has no scroll bars of its own.

- Events:
  - mapped: `PropertySortChanged`, `PropertyValueChanged`, `SelectedObjectsChanged`
  - mapped with a difference:
    - `SelectedGridItemChanged` (→ `SelectedRowChanged`): The handler takes SelectedRowChangedEventArgs: OldSelection and NewSelection are rows, whose Label is Name and whose value is Get().
  - dropped:
    - `AutoValidateChanged`: Validation of the controls in a property grid belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `PropertyTabChanged`: A NativeForms grid has the one Properties tab, so no tab change can happen; WinForms adds other tabs only through PropertyTabs, which does not carry over.
    - `Scroll`: A property grid never scrolls its own content, so the event never fires.

- Methods:
  - dropped:
    - `Validate`: Validation of the controls in a property grid belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ValidateChildren`: Validation of the controls in a property grid belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ScrollControlIntoView`: A property grid does not scroll its own content, so every control in it is in view as far as it goes.
    - `SetAutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a property grid: it does not scroll its own content.

### `RadioButton` → `RadioButton` (mapped)

Derives from `ButtonBase`.

- Properties:
  - mapped: `Appearance` (enum), `AutoCheck`, `CheckAlign` (enum), `Checked`

- Events:
  - mapped: `AppearanceChanged`, `CheckedChanged`

### `RectangleAnnotation` → `Hawkynt.NativeForms.Charting.RectangleAnnotation` (mapped)

Derives from `TextAnnotation`.

### `RichTextBox` → `RichTextBox` (mapped)

Derives from `TextBoxBase`.

- Properties:
  - mapped: `AutoWordSelection`, `BulletIndent`, `DetectUrls`, `EnableAutoDragDrop`, `RightMargin`, `ScrollBars` (enum), `ShowSelectionMargin`, `ZoomFactor`

- Events:
  - mapped: `ContentsResized`, `HScroll`, `LinkClicked`, `Protected`, `SelectionChanged`, `VScroll`
  - dropped:
    - `ImeChange`: Raised only by Rich Edit 1.0 for an IME change; the Rich Edit control NativeForms hosts never sends it, so a handler would never run.

### `SaveFileDialog` → `SaveFileDialog` (mapped)

Derives from `FileDialog`.

- Properties:
  - mapped: `CheckWriteAccess`, `CreatePrompt`, `ExpandedMode`, `OverwritePrompt`

### `ScrollBarEventArgs` → `Hawkynt.NativeForms.Charting.ChartScrollBarEventArgs` (mapped)

- Properties:
  - mapped: `Axis`, `ButtonType`, `ChartArea`, `IsHandled`, `MousePositionX`, `MousePositionY`

### `Series` → `Hawkynt.NativeForms.Charting.ChartSeries` (mapped)

Derives from `DataPointCustomProperties`. An imported series keeps the WinForms look: a column series of 1-pixel lines without markers unless it says otherwise.

- Properties:
  - mapped: `AxisLabel`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle` (→ `LineStyle`), `BorderWidth` (→ `LineWidth`), `ChartArea`, `ChartType`, `Color`, `CustomProperties`, `EmptyPointStyle`, `Enabled` (→ `Visible`), `Font` (font), `IsValueShownAsLabel`, `IsVisibleInLegend`, `IsXValueIndexed`, `Label`, `LabelAngle`, `LabelBackColor`, `LabelBorderColor`, `LabelBorderDashStyle`, `LabelBorderWidth`, `LabelForeColor`, `LabelFormat`, `LabelToolTip`, `Legend`, `LegendText`, `LegendToolTip`, `MarkerBorderColor`, `MarkerBorderWidth`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStep`, `MarkerStyle`, `Palette`, `ShadowColor`, `ShadowOffset`, `SmartLabelStyle`, `ToolTip`, `XAxisType`, `XValueType`, `YAxisType`, `YValueType`, `YValuesPerPoint`

- Methods:
  - mapped: `Points.Add`, `Points.AddXY`, `Points.AddY`, `Points.DataBindXY`, `Points.DataBindY`, `Points.Clear`, `Points.FindByValue`, `Points.FindAllByValue`, `Points.FindMaxByValue`, `Points.FindMinByValue`, `IsCustomPropertySet`, `GetCustomProperty`, `SetCustomProperty`, `DeleteCustomProperty`

### `SmartLabelStyle` → `Hawkynt.NativeForms.Charting.ChartSmartLabelStyle` (mapped)

- Properties:
  - mapped: `AllowOutsidePlotArea`, `CalloutBackColor`, `CalloutLineAnchorCapStyle`, `CalloutLineColor`, `CalloutLineDashStyle`, `CalloutLineWidth`, `CalloutStyle`, `Enabled`, `IsMarkerOverlappingAllowed`, `IsOverlappedHidden`, `MaxMovingDistance`, `MinMovingDistance`, `MovingDirection`

### `SplitContainer` → `SplitContainer` (mapped)

Derives from `ContainerControl`.

- Properties:
  - mapped: `BorderStyle` (enum), `FixedPanel` (enum), `IsSplitterFixed`, `Orientation` (enum), `Panel1` (through `Panel1.Controls.Add`), `Panel1Collapsed`, `Panel1MinSize`, `Panel2` (through `Panel2.Controls.Add`), `Panel2Collapsed`, `Panel2MinSize`, `SplitterDistance`, `SplitterIncrement`, `SplitterWidth`
  - dropped:
    - `AutoScroll`: WinForms hides it on a split container, which does not scroll its own content.
    - `AutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.
    - `AutoScrollMinSize`: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.
    - `AutoScrollPosition`: A split container does not scroll its own content, so it stays at the origin; assigning it moves nothing.
    - `DockPadding`: WinForms hides DockPadding on a split container, which docks no children of its own; set Padding instead.
    - `HorizontalScroll`: A split container does not scroll its own content, so it has no scroll bars of its own.
    - `VerticalScroll`: A split container does not scroll its own content, so it has no scroll bars of its own.

- Events:
  - mapped: `SplitterMoved`, `SplitterMoving`
  - dropped:
    - `Scroll`: A split container never scrolls its own content, so the event never fires.

- Methods:
  - mapped: `Panel1.Controls.Add`, `Panel2.Controls.Add`
  - dropped:
    - `ScrollControlIntoView`: A split container does not scroll its own content, so every control in it is in view as far as it goes.
    - `SetAutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a split container: it does not scroll its own content.
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `Splitter` → `Splitter` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `BorderStyle` (enum), `MinExtra`, `MinSize`

- Events:
  - mapped: `SplitterMoved`, `SplitterMoving`

### `SplitterPanel` → `Panel` (mapped)

Derives from `Panel`. SplitContainer.Panel1 and Panel2 are plain panels in NativeForms.

### `StatisticFormula` → `Hawkynt.NativeForms.Charting.ChartStatisticFormula` (mapped)

The hypothesis tests and distributions are not available yet.

- Methods:
  - mapped: `Mean`, `Median`, `Variance`, `Covariance`, `Correlation`

### `StatusBar` → `StatusStrip` (mapped)

Derives from `Control`. Docked at the bottom unless it sets Dock, as a StatusBar is.

- Properties:
  - mapped: `SizingGrip`
  - mapped with a difference:
    - `Panels` (→ `Items`): The panels are the strip's status labels.
  - compat:
    - `ShowPanels` (from `Hawkynt.NativeForms.WinForms`): The bar shows its Text while it is false, as a new StatusBar does, and its panels are hidden; in InitializeComponent the Text goes to a spring ToolStripStatusLabel of its own, named after the bar with Text appended.

- Events:
  - mapped with a difference:
    - `DrawItem` (→ `DrawItem`): e.Panel is the label to draw.
  - translated:
    - `PanelClick` (on `ItemClicked`): In InitializeComponent each panel's Click calls the handler. It gets the panel as e.ClickedItem. The strip raises it for one click of the left button, which is what e.Button and e.Clicks read as. Where the project reads the button, the clicks or the position, the handlers keep StatusBarPanelClickEventArgs and run for every button through StatusBarCompat.AddPanelClick.

- Methods:
  - mapped: `Panels.Add` (→ `Items.Add`), `Panels.AddRange` (→ `Items.AddRange`)

### `StatusBarPanel` → `ToolStripStatusLabel` (mapped)

- Properties:
  - mapped: `Alignment` (→ `TextAlign`), `Icon` (image), `Tag`, `Text`, `ToolTipText`, `Width`
  - translated:
    - `AutoSize` (set: `{target}.Spring = {value} == WinForms.StatusBarPanelAutoSize.Spring; {target}.AutoSize = {value} != WinForms.StatusBarPanelAutoSize.None;`; read: `({target}.Spring ? WinForms.StatusBarPanelAutoSize.Spring : {target}.AutoSize ? WinForms.StatusBarPanelAutoSize.Contents : WinForms.StatusBarPanelAutoSize.None)`): Spring springs, Contents sizes the label to its text and None, the default, keeps its Width (AutoSize off); in InitializeComponent each panel gets these directly.
    - `BorderStyle` (set: `{target}.BorderSides = {value} == WinForms.StatusBarPanelBorderStyle.None ? ToolStripStatusLabelBorderSides.None : ToolStripStatusLabelBorderSides.All; {target}.BorderStyle = {value} == WinForms.StatusBarPanelBorderStyle.Raised ? Border3DStyle.RaisedInner : Border3DStyle.SunkenOuter;`; read: `({target}.BorderSides == ToolStripStatusLabelBorderSides.None ? WinForms.StatusBarPanelBorderStyle.None : {target}.BorderStyle == Border3DStyle.RaisedInner ? WinForms.StatusBarPanelBorderStyle.Raised : WinForms.StatusBarPanelBorderStyle.Sunken)`): Sunken, the default, and Raised become a sunken or raised border on all sides; None has none.
    - `Parent` (read: `({target}.Owner as StatusStrip)`): The status strip the label is on.
    - `Style` (set: `{target}.OwnerDraw = {value} == WinForms.StatusBarPanelStyle.OwnerDraw;`; read: `({target}.OwnerDraw ? WinForms.StatusBarPanelStyle.OwnerDraw : WinForms.StatusBarPanelStyle.Text)`): OwnerDraw makes the label an owner-drawn one, which the strip's DrawItem paints.
  - compat:
    - `MinWidth` (from `Hawkynt.NativeForms.WinForms`): The narrowest a panel of a fixed width gets; in InitializeComponent the panel's Width is raised to it. A spring or Contents panel may still get narrower.
  - dropped:
    - `Name`: NativeForms tool strip items have no Name; the field identifies the item.

- Methods:
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `StatusStrip` → `StatusStrip` (mapped)

Derives from `ToolStrip`.

- Properties:
  - mapped: `Dock` (enum; WinForms default `System.Windows.Forms.DockStyle.Bottom` written out), `GripStyle` (enum), `Padding` (WinForms default `new System.Windows.Forms.Padding(1, 0, 14, 0)` written out), `SizingGrip`

### `StripLine` → `Hawkynt.NativeForms.Charting.ChartStripLine` (mapped)

A line or band without a colour of its own takes one of the theme; in Windows Forms it stays invisible.

- Properties:
  - mapped: `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Font` (font), `ForeColor`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `StripWidth`, `StripWidthType`, `Tag`, `Text`, `TextAlignment` (→ `Alignment`), `TextLineAlignment` (→ `LineAlignment`), `TextOrientation`

### `TabControl` → `TabControl` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `Alignment` (enum), `Appearance` (enum), `DrawMode` (enum), `HotTrack`, `ImageList`, `ItemSize`, `Multiline`, `RightToLeftLayout`, `ShowToolTips`, `SizeMode` (enum)
  - mapped with a difference:
    - `Padding` (→ `ItemPadding`; WinForms default `new System.Drawing.Point(6, 3)` written out): WinForms' TabControl.Padding is the space around each tab's caption (a Point), not the control's padding.

- Events:
  - mapped: `Deselected`, `Deselecting`, `DrawItem`, `RightToLeftLayoutChanged`, `Selected`, `SelectedIndexChanged`, `Selecting`

- Methods:
  - mapped with a difference:
    - `Controls.Add` (→ `TabPages.Add`): A tab page is added as a page of the TabControl.

### `TabPage` → `TabPage` (mapped)

Derives from `Panel`.

- Properties:
  - mapped: `ImageIndex`, `ImageKey`, `ToolTipText`
  - dropped:
    - `UseVisualStyleBackColor`: NativeForms has no such switch: a button without a BackColor of its own has the theme's face, and one with it shows that colour.

### `TableLayoutPanel` → `TableLayoutPanel` (mapped)

Derives from `Panel`.

- Properties:
  - mapped: `CellBorderStyle` (enum), `ColumnCount`, `GrowStyle` (enum), `RowCount`

- Events:
  - mapped with a difference:
    - `CellPaint`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.CellBounds, e.Column, e.Row and e.ClipRectangle carry over.

- Methods:
  - mapped: `ColumnStyles.Add`, `RowStyles.Add`

### `TextAnnotation` → `Hawkynt.NativeForms.Charting.TextAnnotation` (mapped)

Derives from `Annotation`.

- Properties:
  - mapped: `Text`
  - dropped:
    - `IsMultiline`: It only says whether the user can type several lines; the text is drawn with its line breaks.

### `TextBox` → `TextBox` (mapped)

Derives from `TextBoxBase`.

- Properties:
  - mapped: `AcceptsReturn`, `AutoCompleteCustomSource` (through `AutoCompleteCustomSource.Add`), `AutoCompleteMode` (enum), `AutoCompleteSource` (enum), `CharacterCasing` (enum), `MaxLength` (WinForms default `32767` written out), `PasswordChar`, `PlaceholderText`, `ScrollBars` (enum), `TextAlign` (enum), `UseSystemPasswordChar`

- Events:
  - mapped: `TextAlignChanged`

- Methods:
  - mapped: `AutoCompleteCustomSource.Add`, `AutoCompleteCustomSource.AddRange`

### `ThreadExceptionDialog` → `ThreadExceptionDialog` (mapped)

Derives from `Form`. Created in code around the exception, never designed; Application.OnThreadException shows it when nobody handles Application.ThreadException (#609).

### `TickMark` → `Hawkynt.NativeForms.Charting.ChartTickMark` (mapped)

Derives from `Grid`.

- Properties:
  - mapped: `Size`, `TickMarkStyle`

### `Timer` → `Timer` (mapped)

- Properties:
  - mapped: `Enabled`, `Interval`, `Tag`

- Events:
  - mapped: `Tick`

### `Title` → `Hawkynt.NativeForms.Charting.ChartTitle` (mapped)

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `Alignment`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `DockedToChartArea`, `Docking`, `DockingOffset`, `Font` (font), `ForeColor`, `IsDockedInsideChartArea`, `Position`, `ShadowColor`, `ShadowOffset`, `Text`, `TextOrientation`, `ToolTip`, `Visible`

### `ToolBar` → `ToolStrip` (mapped)

Derives from `Control`. Docked at the top unless it sets Dock, as a ToolBar is.

- Properties:
  - mapped: `BorderStyle` (enum)
  - mapped with a difference:
    - `Buttons` (→ `Items`): The buttons are the strip's items.
  - translated:
    - `DropDownArrows` (A drop-down button becomes a ToolStripSplitButton with an arrow of its own, or without arrows a ToolStripDropDownButton that opens on a click.)
    - `ImageList` (Each button gets the list as its ToolStripItem.ImageList.)
    - `ImageSize` (read: `{target}.ImageScalingSize`): The size the strip draws the button images at.
    - `ShowToolTips` (Without it the buttons' ToolTipText is left out, as WinForms shows none.)
  - compat:
    - `Appearance` (from `Hawkynt.NativeForms.WinForms`): Kept for code that reads it; every NativeForms tool strip draws its buttons flat, in the theme, which is what Flat asks for. In InitializeComponent it is left out.
    - `ButtonSize` (from `Hawkynt.NativeForms.WinForms`): Every button but the separators gets that fixed size (AutoSize off); in InitializeComponent each button's Size is set.
    - `TextAlign` (from `Hawkynt.NativeForms.WinForms`): Each button's TextImageRelation: Underneath, the default, puts the text under the image, Right beside it. In InitializeComponent a button with an image and text gets ImageAboveText unless the bar says Right.
  - dropped:
    - `AutoSize`: A NativeForms tool strip is as tall as its items.
    - `Divider`: NativeForms draws no line above a tool strip, which is what Divider = false asks for; the designer does not write the default.
    - `Wrappable`: Items that do not fit go to the overflow button; with Wrappable = false WinForms cuts them off.

- Events:
  - mapped: `AutoSizeChanged`
  - translated:
    - `ButtonClick` (Each button gets a Click handler of its own: its branch of the if or switch on e.Button, or an adapter that calls the original handler with the button as e.ClickedItem.)
    - `ButtonDropDown` (Each drop-down button's DropDownOpening calls the handler with the button as e.ClickedItem.)

- Methods:
  - mapped: `Buttons.Add` (→ `Items.Add`), `Buttons.AddRange` (→ `Items.AddRange`)

### `ToolBarButton` → `ToolStripButton` (mapped)

Style picks the item: PushButton a ToolStripButton, ToggleButton one that checks on click, Separator a ToolStripSeparator, DropDownButton a ToolStripSplitButton or ToolStripDropDownButton (ToolBar.DropDownArrows).

- Properties:
  - mapped: `Enabled`, `ImageIndex`, `ImageKey`, `Pushed` (→ `Checked`), `Tag`, `Text`, `ToolTipText`, `Visible`
  - translated:
    - `DropDownMenu` (The drop-down item's DropDown.)
    - `Parent` (read: `({target}.Owner as ToolStrip)`): The tool strip the item is on.
    - `PartialPush` (set: `{target}.CheckState = {value} ? CheckState.Indeterminate : {target}.CheckState == CheckState.Indeterminate ? CheckState.Unchecked : {target}.CheckState;`; read: `({target}.CheckState == CheckState.Indeterminate)`): Shown as the mixed check state.
    - `Rectangle` (read: `{target}.Bounds`): The button's bounds on the strip.
    - `Style` (set: `if ((object){target} is ToolStripButton) ((ToolStripButton)(object){target}).CheckOnClick = {value} == WinForms.ToolBarButtonStyle.ToggleButton;`; read: `((object){target} is ToolStripSeparator ? WinForms.ToolBarButtonStyle.Separator : (object){target} is ToolStripDropDownItem ? WinForms.ToolBarButtonStyle.DropDownButton : ((object){target} as ToolStripButton)?.CheckOnClick == true ? WinForms.ToolBarButtonStyle.ToggleButton : WinForms.ToolBarButtonStyle.PushButton)`): In InitializeComponent it picks the item type, ToggleButton with CheckOnClick; in code it reads the item's kind back and switches a button between PushButton and ToggleButton, as the item type cannot change.
  - dropped:
    - `Name`: NativeForms tool strip items have no Name; the field identifies the item.

### `ToolStrip` → `ToolStrip` (partial)

Derives from `ScrollableControl`. MenuStrip and StatusStrip derive from ToolStripBase, as ToolStrip does, rather than from ToolStrip; the strip members below carry over to all three.

- Properties:
  - mapped: `AllowItemReorder`, `AllowMerge`, `AutoSize`, `CanOverflow`, `Dock` (enum; WinForms default `System.Windows.Forms.DockStyle.Top` written out), `GripMargin`, `GripStyle` (enum; WinForms default `System.Windows.Forms.ToolStripGripStyle.Visible` written out), `ImageList`, `ImageScalingSize`, `Items` (through `Items.Add`), `LayoutStyle` (enum), `Padding` (WinForms default `new System.Windows.Forms.Padding(0, 0, 1, 0)` written out), `RenderMode` (enum), `ShowItemToolTips`, `Stretch`, `TextDirection` (enum)
  - dropped:
    - `AllowClickThrough`: NativeForms strips always act on the click that activates their window, which is what AllowClickThrough = true asks for; the designer writes it only then.
    - `AutoScroll`: WinForms hides it on a tool strip, which does not scroll its own content.
    - `AutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.
    - `AutoScrollMinSize`: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.
    - `AutoScrollPosition`: A tool strip does not scroll its own content, so it stays at the origin; assigning it moves nothing.
    - `DockPadding`: WinForms hides DockPadding on a tool strip, which docks no children of its own; set Padding instead.
    - `HorizontalScroll`: A tool strip does not scroll its own content, so it has no scroll bars of its own.
    - `VerticalScroll`: A tool strip does not scroll its own content, so it has no scroll bars of its own.
  - not mapped yet: `BindingContext`

- Events:
  - mapped: `AutoSizeChanged`, `BeginDrag`, `EndDrag`, `ItemAdded`, `ItemClicked`, `ItemRemoved`, `LayoutCompleted`, `LayoutStyleChanged`, `PaintGrip`, `RendererChanged`
  - dropped:
    - `Scroll`: A tool strip never scrolls its own content, so the event never fires.

- Methods:
  - mapped: `Items.Add`, `Items.AddRange`
  - dropped:
    - `ScrollControlIntoView`: A tool strip does not scroll its own content, so every control in it is in view as far as it goes.
    - `SetAutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on a tool strip: it does not scroll its own content.

### `ToolStripButton` → `ToolStripButton` (mapped)

Derives from `ToolStripItem`.

- Properties:
  - mapped: `CheckOnClick`, `CheckState` (enum), `Checked`

- Events:
  - mapped: `CheckStateChanged`, `CheckedChanged`

### `ToolStripComboBox` → `ToolStripComboBox` (mapped)

Derives from `ToolStripControlHost`.

- Properties:
  - mapped: `AutoCompleteCustomSource` (through `AutoCompleteCustomSource.Add`), `AutoCompleteMode` (enum), `AutoCompleteSource` (enum), `DropDownHeight`, `DropDownStyle` (enum), `DropDownWidth`, `FlatStyle` (enum), `IntegralHeight`, `Items` (through `Items.Add`), `MaxDropDownItems`, `MaxLength`, `Sorted`

- Events:
  - mapped: `DropDown`, `DropDownClosed`, `DropDownStyleChanged`, `SelectedIndexChanged`, `TextChanged`, `TextUpdate`

- Methods:
  - mapped: `AutoCompleteCustomSource.Add`, `AutoCompleteCustomSource.AddRange`, `Items.Add`, `Items.AddRange`

### `ToolStripContainer` → `ToolStripContainer` (mapped)

Derives from `ContainerControl`. The edge panels and the content panel are made with the container; the designer's ContentPanel.Controls.Add and TopToolStripPanel.Controls.Add go to them.

- Properties:
  - mapped: `BottomToolStripPanel`, `BottomToolStripPanelVisible`, `ContentPanel`, `LeftToolStripPanel`, `LeftToolStripPanelVisible`, `RightToolStripPanel`, `RightToolStripPanelVisible`, `TopToolStripPanel`, `TopToolStripPanelVisible`
  - dropped:
    - `ActiveControl`: WinForms makes the tool strip container and its panels ContainerControls; NativeForms makes them panels, so the form or user control around them keeps the active control, validates and scales.
    - `AutoValidate`: Validation of the controls in a tool strip container belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `CurrentAutoScaleDimensions`: WinForms makes the tool strip container and its panels ContainerControls; NativeForms makes them panels, so the form or user control around them keeps the active control, validates and scales.

- Events:
  - dropped:
    - `AutoValidateChanged`: Validation of the controls in a tool strip container belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).

- Methods:
  - dropped:
    - `Validate`: Validation of the controls in a tool strip container belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ValidateChildren`: Validation of the controls in a tool strip container belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).

### `ToolStripContentPanel` → `ToolStripContentPanel` (mapped)

Derives from `Panel`.

- Properties:
  - mapped: `RenderMode` (enum), `Renderer`

- Events:
  - mapped: `Load`, `RendererChanged`

### `ToolStripDropDownButton` → `ToolStripDropDownButton` (mapped)

Derives from `ToolStripDropDownItem`.

- Properties:
  - mapped: `ShowDropDownArrow`

### `ToolStripItemCollection` → `ToolStripItemCollection` (mapped)

Derives from `ArrangedElementCollection`.

- Properties:
  - mapped: `Count`

- Methods:
  - mapped: `Add`, `AddRange`, `Insert`, `Remove`, `RemoveAt`, `RemoveByKey`, `Clear`, `Contains`, `ContainsKey`, `IndexOf`, `IndexOfKey`, `Find`, `CopyTo`

### `ToolStripLabel` → `ToolStripLabel` (mapped)

Derives from `ToolStripItem`.

- Properties:
  - mapped: `ActiveLinkColor`, `IsLink`, `LinkBehavior` (enum), `LinkColor`, `LinkVisited`, `VisitedLinkColor`

### `ToolStripMenuItem` → `ToolStripMenuItem` (mapped)

Derives from `ToolStripDropDownItem`.

- Properties:
  - mapped: `CheckOnClick`, `CheckState` (enum), `Checked`, `ShortcutKeyDisplayString`, `ShortcutKeys` (enum), `ShowShortcutKeys`

- Events:
  - mapped: `CheckStateChanged`, `CheckedChanged`

### `ToolStripPanel` → `ToolStripPanel` (mapped)

Derives from `ContainerControl`.

- Properties:
  - mapped: `AutoSize`, `Locked`, `Orientation` (enum), `RenderMode` (enum), `Renderer`, `RowMargin`, `Rows`
  - dropped:
    - `ActiveControl`: WinForms makes the tool strip container and its panels ContainerControls; NativeForms makes them panels, so the form or user control around them keeps the active control, validates and scales.
    - `AutoValidate`: Validation of the controls in a tool strip panel belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `CurrentAutoScaleDimensions`: WinForms makes the tool strip container and its panels ContainerControls; NativeForms makes them panels, so the form or user control around them keeps the active control, validates and scales.

- Events:
  - mapped: `AutoSizeChanged`, `RendererChanged`
  - dropped:
    - `AutoValidateChanged`: Validation of the controls in a tool strip panel belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).

- Methods:
  - mapped: `BeginInit`, `EndInit`, `Join`, `PointToRow`
  - dropped:
    - `Validate`: Validation of the controls in a tool strip panel belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ValidateChildren`: Validation of the controls in a tool strip panel belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).

### `ToolStripPanelRow` → `ToolStripPanelRow` (mapped)

- Properties:
  - mapped: `Bounds`, `Controls`, `DisplayRectangle`, `Margin`, `Orientation` (enum), `Padding`, `ToolStripPanel`

- Methods:
  - mapped: `CanMove`

### `ToolStripProgressBar` → `ToolStripProgressBarItem` (mapped)

Derives from `ToolStripControlHost`.

- Properties:
  - mapped: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `Step`, `Style` (enum), `Value`
  - dropped:
    - `CausesValidation`: A progress bar takes no focus and holds no input, so there is nothing to validate.

- Events:
  - mapped: `RightToLeftLayoutChanged`
  - dropped:
    - `Enter`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `KeyDown`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `KeyPress`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `KeyUp`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `Leave`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `Validated`: A progress bar takes no focus or keys; WinForms hides the event too.
    - `Validating`: A progress bar takes no focus or keys; WinForms hides the event too.

### `ToolStripSeparator` → `ToolStripSeparator` (mapped)

Derives from `ToolStripItem`.

### `ToolStripSplitButton` → `ToolStripSplitButton` (mapped)

Derives from `ToolStripDropDownItem`.

- Properties:
  - mapped: `DropDownButtonWidth`

- Events:
  - mapped: `ButtonClick`, `ButtonDoubleClick`, `DefaultItemChanged`

### `ToolStripStatusLabel` → `ToolStripStatusLabel` (mapped)

Derives from `ToolStripLabel`.

- Properties:
  - mapped: `BorderSides` (enum), `BorderStyle` (enum), `LiveSetting` (enum), `Spring`

### `ToolStripTextBox` → `ToolStripTextBox` (mapped)

Derives from `ToolStripControlHost`.

- Properties:
  - mapped: `AcceptsReturn`, `AcceptsTab`, `AutoCompleteCustomSource` (through `AutoCompleteCustomSource.Add`), `AutoCompleteMode` (enum), `AutoCompleteSource` (enum), `BorderStyle` (enum), `CharacterCasing` (enum), `HideSelection`, `MaxLength`, `Multiline`, `ReadOnly`, `ShortcutsEnabled`, `TextBoxTextAlign` (enum)
  - translated:
    - `Lines` (set: `{target}.Text = string.Join(global::System.Environment.NewLine, {value});`; read: `({target}.Text.Length == 0 ? global::System.Array.Empty<string>() : {target}.Text.ReplaceLineEndings("\n").Split('\n'))`): The lines are the text split at its line breaks, and joined with Environment.NewLine, as in WinForms.

- Events:
  - mapped: `AcceptsTabChanged`, `BorderStyleChanged`, `HideSelectionChanged`, `ModifiedChanged`, `MultilineChanged`, `ReadOnlyChanged`, `TextBoxTextAlignChanged`, `TextChanged`

- Methods:
  - mapped: `AutoCompleteCustomSource.Add`, `AutoCompleteCustomSource.AddRange`

### `ToolTip` → `ToolTip` (mapped)

- Properties:
  - mapped: `AutoPopDelay`, `AutomaticDelay`, `BackColor`, `ForeColor`, `InitialDelay`, `IsBalloon`, `OwnerDraw`, `ReshowDelay`, `StripAmpersands`, `Tag`, `ToolTipIcon` (enum), `ToolTipTitle`, `UseAnimation`, `UseFading`
  - mapped with a difference:
    - `Active` (→ `Enabled`): The toolkit's own Active reads whether a tip is up.
  - dropped:
    - `ShowAlways`: Tips always show, over an inactive form too, which is what ShowAlways = true asks for; the designer writes nothing for the default.

- Events:
  - mapped: `Draw`, `Popup`

- Methods:
  - mapped: `SetToolTip`

### `ToolTipEventArgs` → `Hawkynt.NativeForms.Charting.ChartToolTipEventArgs` (mapped)

- Properties:
  - mapped: `HitTestResult`, `Text`, `X`, `Y`

### `TrackBar` → `TrackBar` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `AutoSize` (WinForms default `true` written out), `LargeChange`, `Maximum`, `Minimum`, `Orientation` (enum), `RightToLeftLayout`, `SmallChange`, `TickFrequency`, `TickStyle` (enum), `Value`

- Events:
  - mapped: `AutoSizeChanged`, `RightToLeftLayoutChanged`, `Scroll`, `ValueChanged`

- Methods:
  - dropped:
    - `ISupportInitialize.BeginInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.
    - `ISupportInitialize.EndInit`: NativeForms controls do not implement ISupportInitialize, so there is nothing to bracket.

### `TreeView` → `TreeView` (mapped)

Derives from `Control`.

- Properties:
  - mapped: `BorderStyle` (enum), `CheckBoxes`, `DrawMode` (enum), `FullRowSelect` (WinForms default `false` written out), `HideSelection`, `HotTracking`, `ImageIndex`, `ImageKey`, `ImageList`, `Indent`, `ItemHeight`, `LabelEdit`, `LineColor`, `Nodes` (through `Nodes.Add`), `PathSeparator`, `RightToLeftLayout`, `Scrollable`, `SelectedImageIndex`, `SelectedImageKey`, `ShowLines`, `ShowNodeToolTips`, `ShowPlusMinus`, `ShowRootLines`, `StateImageList`

- Events:
  - mapped: `AfterCheck`, `AfterCollapse`, `AfterExpand`, `AfterLabelEdit`, `AfterSelect`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `ItemDrag`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `RightToLeftLayoutChanged`
  - mapped with a difference:
    - `DrawNode`: e.Graphics is the toolkit's IGraphics, not a GDI+ Graphics; e.Node, e.Bounds, e.State and e.DrawDefault carry over.

- Methods:
  - mapped: `Nodes.Add`, `Nodes.AddRange`

### `UserControl` → `UserControl` (mapped)

Derives from `ContainerControl`. NativeForms' UserControl is a Panel with a designer file, so the panel's members carry over; a project's own user controls derive from it.

- Properties:
  - mapped: `AutoSize`, `AutoSizeMode` (enum), `AutoValidate` (enum), `BorderStyle` (enum)

- Events:
  - mapped: `AutoSizeChanged`, `AutoValidateChanged`, `Load`

- Methods:
  - mapped: `Validate`, `ValidateChildren`

### `VScrollBar` → `VScrollBar` (mapped)

Derives from `ScrollBar`.

### `VerticalLineAnnotation` → `Hawkynt.NativeForms.Charting.VerticalLineAnnotation` (mapped)

Derives from `LineAnnotation`.

### `ViewEventArgs` → `Hawkynt.NativeForms.Charting.ChartViewEventArgs` (mapped)

- Properties:
  - mapped: `Axis`, `ChartArea`, `NewPosition`, `NewSize`, `NewSizeType`

### `WebBrowser` → `WebView` (mapped)

Derives from `WebBrowserBase`. WebView hosts the platform's browser engine instead of Internet Explorer.

- Properties:
  - mapped: `AllowNavigation`, `AllowWebBrowserDrop` (→ `AllowExternalDrop`), `IsBusy`, `IsWebBrowserContextMenuEnabled` (→ `ContextMenuEnabled`), `ScrollBarsEnabled`, `StatusText`, `Url` (uri), `WebBrowserShortcutsEnabled` (→ `ShortcutsEnabled`)
  - mapped with a difference:
    - `ObjectForScripting`: A [ComVisible(true)] class is marked [ScriptObject] and partial, so pages reach its public methods through window.external without COM; each call returns a promise to the page.
  - translated:
    - `ScriptErrorsSuppressed` (set: `{target}.ScriptDialogsEnabled = !{value};`; read: `!{target}.ScriptDialogsEnabled`): As in Windows Forms it silences every dialog the page opens (alert, confirm, prompt); script errors themselves never show a dialog in these engines.
  - compat:
    - `Document` (from `Hawkynt.NativeForms.WinForms`): The page's DOM through scripts the call waits for; its events arrive after the page's own handlers ran.
    - `DocumentStream` (from `Hawkynt.NativeForms.WinForms`): The markup as UTF-8; setting it shows the stream's text.
    - `DocumentText` (from `Hawkynt.NativeForms.WinForms`): Reading it asks the page for its markup and waits; setting it shows the HTML.
    - `DocumentType` (from `Hawkynt.NativeForms.WinForms`): HTML Document for an HTML page, else its media type.
    - `EncryptionLevel` (from `Hawkynt.NativeForms.WinForms`): Bit128 for an https document, Insecure for any other, Unknown without one.
    - `IsOffline` (from `Hawkynt.NativeForms.WinForms`): Always false: the engines have no offline mode.
    - `ReadyState` (from `Hawkynt.NativeForms.WinForms`): Uninitialized, Loading or Complete; the engines do not report Loaded and Interactive.
    - `Version` (from `Hawkynt.NativeForms.WinForms`): The engine's version (WebView2, WebKitGTK or WebKit), not Internet Explorer's.

- Events:
  - mapped: `CanGoBackChanged`, `CanGoForwardChanged`, `StatusTextChanged`
  - mapped with a difference:
    - `DocumentCompleted` (handler takes `WebViewNavigatedEventArgs`): The address is a string; raised for the top-level document only, not for each frame.
    - `EncryptionLevelChanged` (→ `Navigated`): Raised after every top-level navigation, which is when the level can change; read EncryptionLevel.
    - `FileDownload` (→ `DownloadStarting`): The arguments carry the address and file name, and Cancel refuses the download.
    - `Navigated` (handler takes `WebViewNavigatedEventArgs`): The address is a string.
    - `Navigating` (handler takes `WebViewNavigatingEventArgs`): The address is a string.
    - `NewWindow` (handler takes `WebViewNewWindowEventArgs`): The arguments also carry the address; a request nobody cancels loads in the same view instead of a new window.
    - `ProgressChanged` (handler takes `WebViewProgressChangedEventArgs`): Out of 100; WebView2 reports only the start and the end of a load.

- Methods:
  - translated:
    - `Refresh` (call: `{target}.Reload();`): Reloads the page; the refresh options are not passed.
  - compat:
    - `GoHome` (from `Hawkynt.NativeForms.WinForms`): Loads WebBrowserCompat.HomePage: Internet Explorer's start page on Windows unless set, else a blank page.
    - `GoSearch` (from `Hawkynt.NativeForms.WinForms`): Loads WebBrowserCompat.SearchPage: Internet Explorer's search page on Windows unless set, else a blank page.
    - `Navigate` (from `Hawkynt.NativeForms.WinForms`): A new window is a form of its own with a WebView; a frame name the page has no frame of opens one too.
    - `ShowPageSetupDialog` (from `Hawkynt.NativeForms.WinForms`): Opens the engine's print UI, which holds the page settings.
    - `ShowPrintDialog` (from `Hawkynt.NativeForms.WinForms`): Opens the engine's print UI.
    - `ShowPrintPreviewDialog` (from `Hawkynt.NativeForms.WinForms`): Opens the engine's print UI, which previews the pages.
    - `ShowPropertiesDialog` (from `Hawkynt.NativeForms.WinForms`): A message box with the title, address, protocol and connection.
    - `ShowSaveAsDialog` (from `Hawkynt.NativeForms.WinForms`): Saves the markup (or, as a text file, the text) where the user chooses.

## Base types

Members declared here apply to every type that derives from them.

### `Object`

### `EventArgs`

Derives from `Object`.

### `Component`

### `BindableComponent`

- Properties:
  - not mapped yet: `DataBindings`

- Events:
  - not mapped yet: `BindingContextChanged`

### `Control` → `Control`

- Properties:
  - mapped: `AccessibleDescription`, `AccessibleName`, `AccessibleRole` (enum), `AllowDrop`, `Anchor` (enum), `BackColor`, `BackgroundImage` (image), `BackgroundImageLayout` (enum), `CausesValidation`, `ContextMenuStrip`, `Cursor` (cursor), `Dock` (enum), `Enabled`, `Font` (font), `ForeColor`, `Location`, `Margin`, `MaximumSize`, `MinimumSize`, `Name`, `Padding`, `RightToLeft` (enum), `Size`, `TabIndex`, `TabStop`, `Tag`, `Text`, `Visible`
  - mapped with a difference:
    - `ContextMenu` (→ `ContextMenuStrip`): The .NET Framework ContextMenu becomes a ContextMenuStrip (#468).
    - `DataBindings.Add`: Binding objects as in Windows Forms. Where Roslyn knows the data source's item type the importer gives each binding its compiled members (MemberPath), so nothing is looked up at run time; otherwise the names resolve through the items' [Bindable] lookup, and the importer marks the project's classes it binds [Bindable] (and partial).
  - compat:
    - `Region` (from `Hawkynt.NativeForms.WinForms`): Kept on the control; no backend applies it as a shape yet, so the control stays rectangular.
    - `UseWaitCursor` (from `Hawkynt.NativeForms.WinForms`)
  - dropped:
    - `CheckForIllegalCrossThreadCalls`: NativeForms does not check the calling thread of a control call; marshal to the UI thread with Invoke or BeginInvoke, as WinForms requires anyway.
    - `ImeMode`: The platform's input method handles text entry; NativeForms has no per-control IME mode.
  - not mapped yet: `Site`

- Events:
  - mapped: `BackColorChanged`, `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `CausesValidationChanged`, `ChangeUICues`, `Click`, `ClientSizeChanged`, `ContextMenuStripChanged`, `ControlAdded`, `ControlRemoved`, `CursorChanged`, `DataContextChanged`, `DockChanged`, `DoubleClick`, `DpiChangedAfterParent`, `DpiChangedBeforeParent`, `DragDrop`, `DragEnter`, `DragLeave`, `DragOver`, `EnabledChanged`, `Enter`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `KeyDown`, `KeyPress`, `KeyUp`, `Layout`, `Leave`, `LocationChanged`, `MarginChanged`, `MouseCaptureChanged`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `Move`, `PaddingChanged`, `Paint`, `ParentChanged`, `PreviewKeyDown`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `Resize`, `RightToLeftChanged`, `SizeChanged`, `SystemColorsChanged`, `TabIndexChanged`, `TabStopChanged`, `TextChanged`, `Validated`, `Validating`, `VisibleChanged`
  - mapped with a difference:
    - `ContextMenuChanged` (→ `ContextMenuStripChanged`): The .NET Framework ContextMenu becomes a ContextMenuStrip (#468).
  - dropped:
    - `ImeModeChanged`: NativeForms has no per-control IME mode (the import drops ImeMode), so nothing raises the event.
    - `RegionChanged`: The compatibility package's Region raises no change event, so a handler never runs.
    - `StyleChanged`: NativeForms has no ControlStyles (SetStyle, UpdateStyles), so nothing raises the event.

- Methods:
  - mapped: `SuspendLayout`, `ResumeLayout`, `PerformLayout`, `Controls.Add`, `Controls.AddRange`, `DataBindings.Clear`, `DataBindings.Remove`
  - mapped with a difference:
    - `DataBindings.Add`: Binding objects as in Windows Forms. Where Roslyn knows the data source's item type the importer gives each binding its compiled members (MemberPath), so nothing is looked up at run time; otherwise the names resolve through the items' [Bindable] lookup, and the importer marks the project's classes it binds [Bindable] (and partial).
  - compat:
    - `LogicalToDeviceUnits` (from `Hawkynt.NativeForms.WinForms`): Control.LogicalToDevice, under the WinForms name.
    - `DrawToBitmap` (from `Hawkynt.NativeForms.WinForms`): Paints the owner-drawn controls of the tree into an off-screen bitmap; a native widget has no off-screen rendering and is left out.
  - dropped:
    - `ResetImeMode`: The platform's input method handles text entry; NativeForms has no per-control IME mode to reset.

### `ScrollableControl`

Derives from `Control`. Scrolling belongs to Panel (and every panel-based container) and Form in NativeForms; controls that do not scroll drop these members.

- Properties:
  - mapped: `AutoScroll`, `AutoScrollMargin`, `AutoScrollMinSize`, `AutoScrollPosition`, `DockPadding`, `HorizontalScroll`, `VerticalScroll`

- Events:
  - mapped: `Scroll`

- Methods:
  - mapped: `ScrollControlIntoView`, `SetAutoScrollMargin`

### `ContainerControl`

Derives from `ScrollableControl`. Form, UserControl and SplitContainer keep an active control and validate their controls, as a ContainerControl does; a project's class deriving from ContainerControl derives from UserControl.

- Properties:
  - mapped: `ActiveControl`, `AutoValidate` (enum), `CurrentAutoScaleDimensions`
  - dropped:
    - `AutoScaleDimensions`: NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.
    - `AutoScaleMode`: NativeForms scales at the form: only Form has AutoScaleMode and AutoScaleDimensions.

- Events:
  - mapped: `AutoValidateChanged`

- Methods:
  - mapped: `Validate`, `ValidateChildren`
  - dropped:
    - `PerformAutoScale`: NativeForms scales a whole form at once, so the controls in a user control or split container scale with its form; only Form.PerformAutoScale scales.

### `ButtonBase` → `ButtonBase`

Derives from `Control`.

- Properties:
  - mapped: `AutoEllipsis`, `AutoSize`, `Command`, `CommandParameter`, `FlatStyle` (enum), `Image` (image), `ImageAlign` (enum), `ImageIndex`, `ImageKey`, `ImageList`, `TextAlign` (enum), `TextImageRelation` (enum; WinForms default `System.Windows.Forms.TextImageRelation.Overlay` written out), `UseMnemonic`
  - compat:
    - `FlatAppearance` (from `Hawkynt.NativeForms.WinForms`): The toolkit keeps the colours as FlatBorderColor, FlatBorderSize, FlatMouseDownBackColor, FlatMouseOverBackColor and FlatCheckedBackColor; the package's FlatAppearance writes through to them.
  - dropped:
    - `UseCompatibleTextRendering`: NativeForms has one text renderer; there is no GDI+ compatibility mode to choose.
    - `UseVisualStyleBackColor`: NativeForms has no such switch: a button without a BackColor of its own has the theme's face, and one with it shows that colour.

- Events:
  - mapped: `AutoSizeChanged`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameterChanged`

### `TextBoxBase` → `TextBox`

Derives from `Control`.

- Properties:
  - mapped: `AcceptsTab`, `BorderStyle` (enum), `HideSelection`, `Lines`, `MaxLength`, `Multiline`, `ReadOnly`, `ShortcutsEnabled`, `WordWrap`

- Events:
  - mapped: `AcceptsTabChanged`, `BorderStyleChanged`, `HideSelectionChanged`, `ModifiedChanged`, `MultilineChanged`, `ReadOnlyChanged`

### `ListControl` → `ListControl`

Derives from `Control`.

- Properties:
  - mapped: `DataSource`, `FormatInfo`, `FormatString`, `FormattingEnabled`, `SelectedIndex`, `SelectedValue`
  - mapped with a difference:
    - `DisplayMember`: Where the importer knows the item type it writes the typed SetDisplayMember/SetValueMember instead; otherwise the name resolves through the item's [Bindable] lookup, and an item without one is its own text or value.
    - `ValueMember`: Where the importer knows the item type it writes the typed SetDisplayMember/SetValueMember instead; otherwise the name resolves through the item's [Bindable] lookup, and an item without one is its own text or value.

- Events:
  - mapped: `DataSourceChanged`, `DisplayMemberChanged`, `Format`, `FormatInfoChanged`, `FormatStringChanged`, `FormattingEnabledChanged`, `SelectedValueChanged`, `ValueMemberChanged`

### `UpDownBase` → `UpDownBase`

Derives from `ContainerControl`.

- Properties:
  - mapped: `AutoSize`, `BorderStyle` (enum), `InterceptArrowKeys`, `ReadOnly`, `TextAlign` (enum), `UpDownAlign` (enum)
  - dropped:
    - `ActiveControl`: WinForms makes an up-down control a ContainerControl only for its own parts; NativeForms draws them itself, so it has no active control, Tab walk or scaling of its own.
    - `AutoScroll`: WinForms hides it on an up-down control, which does not scroll its own content.
    - `AutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.
    - `AutoScrollMinSize`: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.
    - `AutoScrollPosition`: An up-down control does not scroll its own content, so it stays at the origin; assigning it moves nothing.
    - `AutoValidate`: Validation of the controls in an up-down control belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `CurrentAutoScaleDimensions`: WinForms makes an up-down control a ContainerControl only for its own parts; NativeForms draws them itself, so it has no active control, Tab walk or scaling of its own.
    - `DockPadding`: WinForms hides DockPadding on an up-down control, which docks no children of its own; set Padding instead.
    - `HorizontalScroll`: An up-down control does not scroll its own content, so it has no scroll bars of its own.
    - `VerticalScroll`: An up-down control does not scroll its own content, so it has no scroll bars of its own.

- Events:
  - mapped: `AutoSizeChanged`
  - dropped:
    - `AutoValidateChanged`: Validation of the controls in an up-down control belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `Scroll`: An up-down control never scrolls its own content, so the event never fires.

- Methods:
  - dropped:
    - `Validate`: Validation of the controls in an up-down control belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ValidateChildren`: Validation of the controls in an up-down control belongs to the form or user control around it: validate there (ValidateChildren, AutoValidate).
    - `ScrollControlIntoView`: An up-down control does not scroll its own content, so every control in it is in view as far as it goes.
    - `SetAutoScrollMargin`: Only counts while AutoScroll is on, which WinForms hides on an up-down control: it does not scroll its own content.

### `ScrollBar` → `ScrollBar`

Derives from `Control`.

- Properties:
  - mapped: `LargeChange`, `Maximum`, `Minimum`, `SmallChange`, `Value`
  - dropped:
    - `ScaleScrollBarForDpiChange`: A NativeForms scroll bar always takes the platform's thickness for the display scale.

- Events:
  - mapped: `Scroll`, `ValueChanged`

### `WebBrowserBase`

Derives from `Control`.

### `CommonDialog` → `CommonDialog`

- Properties:
  - mapped: `Tag`

- Events:
  - mapped: `HelpRequest`

- Methods:
  - mapped: `ShowDialog`

### `FileDialog` → `FileDialog`

Derives from `CommonDialog`.

- Properties:
  - mapped: `AddExtension`, `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists`, `CheckPathExists`, `DefaultExt`, `DereferenceLinks`, `FileName`, `Filter`, `FilterIndex`, `InitialDirectory`, `OkRequiresInteraction`, `RestoreDirectory`, `ShowHelp`, `ShowHiddenFiles`, `ShowPinnedPlaces`, `SupportMultiDottedExtensions`, `Title`, `ValidateNames`

- Events:
  - mapped: `FileOk`

### `ToolStripItem` → `ToolStripItem`

Derives from `BindableComponent`.

- Properties:
  - mapped: `AccessibleDescription`, `AccessibleName`, `AccessibleRole` (enum), `Alignment` (enum), `AutoSize`, `AutoToolTip`, `BackColor`, `BackgroundImage` (image), `BackgroundImageLayout` (enum), `Command`, `CommandParameter`, `DisplayStyle` (enum), `DoubleClickEnabled`, `Enabled`, `Font` (font), `ForeColor`, `Image` (image), `ImageAlign` (enum), `ImageScaling` (enum), `ImageTransparentColor`, `Margin`, `MergeAction` (enum), `MergeIndex`, `Name`, `Overflow` (enum), `Padding`, `RightToLeft` (enum), `RightToLeftAutoMirrorImage`, `Size`, `Tag`, `Text`, `TextAlign` (enum), `TextDirection` (enum), `TextImageRelation` (enum), `ToolTipText`, `Visible`

- Events:
  - mapped: `BackColorChanged`, `BindingContextChanged`, `Click`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameterChanged`, `DisplayStyleChanged`, `DoubleClick`, `EnabledChanged`, `ForeColorChanged`, `LocationChanged`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `MouseUp`, `OwnerChanged`, `Paint`, `QueryAccessibilityHelp`, `RightToLeftChanged`, `SelectedChanged`, `TextChanged`, `VisibleChanged`

- Methods:
  - mapped: `DataBindings.Clear`, `DataBindings.Remove`
  - mapped with a difference:
    - `DataBindings.Add`: Binding objects as in Windows Forms. Where Roslyn knows the data source's item type the importer gives each binding its compiled members (MemberPath), so nothing is looked up at run time; otherwise the names resolve through the items' [Bindable] lookup, and the importer marks the project's classes it binds [Bindable] (and partial).

### `ToolStripDropDownItem` → `ToolStripDropDownItem`

Derives from `ToolStripItem`.

- Properties:
  - mapped: `DropDown`, `DropDownItems` (through `DropDownItems.Add`)

- Events:
  - mapped: `DropDownClosed`, `DropDownItemClicked`, `DropDownOpened`, `DropDownOpening`

- Methods:
  - mapped: `DropDownItems.Add`, `DropDownItems.AddRange`

### `ToolStripControlHost` → `ToolStripControlHost`

Derives from `ToolStripItem`.

- Properties:
  - mapped: `CausesValidation`
  - not mapped yet: `Site`

- Events:
  - mapped: `Enter`, `KeyDown`, `KeyPress`, `KeyUp`, `Leave`, `Validated`, `Validating`

### `ToolStripDropDown` → `ToolStripDropDown`

Derives from `ToolStrip`; its members do not carry over. A drop-down is a window of its own in WinForms; NativeForms' ToolStripDropDown is a component, so only the members listed here carry over.

- Properties:
  - mapped: `AllowMerge`, `AutoClose`, `AutoSize`, `BackColor`, `DefaultDropDownDirection` (enum), `DropShadowEnabled`, `Font` (font), `ForeColor`, `MinimumSize`, `RenderMode` (enum), `RightToLeft` (enum)

- Events:
  - mapped: `Closed`, `Closing`, `Opened`, `Opening`

- Methods:
  - mapped: `Items.Add`, `Items.AddRange`

### `ToolStripDropDownMenu` → `ToolStripDropDownMenu`

Derives from `ToolStripDropDown`.

- Properties:
  - mapped: `ShowCheckMargin`, `ShowImageMargin`

### `Menu`

MainMenu, ContextMenu and MenuItem become MenuStrip, ContextMenuStrip and ToolStripMenuItem (#468); a variable typed Menu becomes object, as the three share no base.

- Properties:
  - mapped: `Tag`
  - compat:
    - `IsParent` (from `Hawkynt.NativeForms.WinForms`): Whether the menu holds items: Items of a strip, DropDownItems of an item.
    - `MdiListItem` (from `Hawkynt.NativeForms.WinForms`): The menu strip's MdiWindowListItem, where it is this item or one of its drop-down items.
    - `Name` (from `Hawkynt.NativeForms.WinForms`): A context menu strip keeps the name for code that reads it; the menu strip and the item have their own Name.

- Methods:
  - compat:
    - `MergeMenu` (from `Hawkynt.NativeForms.WinForms`): Copies of the other menu's items join these by their MergeAction and MergeIndex (the MergeType and MergeOrder they came from), matching items by Text.
    - `GetContextMenu` (from `Hawkynt.NativeForms.WinForms`): The context menu strip the item is on, through its owner items.
    - `GetMainMenu` (from `Hawkynt.NativeForms.WinForms`): The menu strip the item is on, through its owner items.

### `DataGridColumnStyle` → `DataGridViewColumn`

A column style of the table style that applies becomes a typed DataGridView column, bound by MappingName (#468).

- Properties:
  - mapped: `Alignment` (enum), `HeaderText`, `ReadOnly`, `Width`
  - translated:
    - `DataGridTableStyle` (read: `{target}.DataGridView`): The grid the column is in, which the table style is folded into.
    - `MappingName` (The column reads the field of this name from each DataRow or DataRowView row.)
    - `NullText` (Shown for a DBNull cell; "(null)" unless set, as in WinForms.)
  - dropped:
    - `PropertyDescriptor`: Set by the grid at run time from MappingName; the column reads the field by name.

- Events:
  - translated:
    - `AlignmentChanged` (The grid's ColumnWidthChanged, ColumnStateChanged, ColumnAlignmentChanged or ColumnHeaderTextChanged for this column, with the column as sender; the column is in its grid by then.)
    - `HeaderTextChanged` (The grid's ColumnWidthChanged, ColumnStateChanged, ColumnAlignmentChanged or ColumnHeaderTextChanged for this column, with the column as sender; the column is in its grid by then.)
    - `ReadOnlyChanged` (The grid's ColumnWidthChanged, ColumnStateChanged, ColumnAlignmentChanged or ColumnHeaderTextChanged for this column, with the column as sender; the column is in its grid by then.)
    - `WidthChanged` (The grid's ColumnWidthChanged, ColumnStateChanged, ColumnAlignmentChanged or ColumnHeaderTextChanged for this column, with the column as sender; the column is in its grid by then.)
  - dropped:
    - `FontChanged`: A column style has no font of its own: the grid's font applies to every column.
    - `MappingNameChanged`: The setting is folded into the column's selectors at import, so it never changes.
    - `NullTextChanged`: The setting is folded into the column's selectors at import, so it never changes.
    - `PropertyDescriptorChanged`: The column reads the field by MappingName and is given no property descriptor, so this never changes.

- Methods:
  - translated:
    - `ResetHeaderText` (call: `{target}.HeaderText = "";`)

### `MarshalByRefObject`

Derives from `Object`.

### `BaseCollection`

Derives from `MarshalByRefObject`.

### `DataGridViewElement`

Derives from `Object`.

### `DataGridViewBand`

Derives from `DataGridViewElement`.

- Properties:
  - mapped with a difference:
    - `ContextMenuStrip`: A row's is kept with the row item and starts the grid's RowContextMenuStripNeeded; a column's opens over its cells when no cell or row gives a menu.
    - `Frozen`: A frozen row freezes every row above it; frozen rows are counted in display order.
    - `ReadOnly`: Kept with the row item; a read-only grid reads true for every row, as in WinForms.
    - `Resizable` (enum): Kept with the row item; NotSet follows the grid's AllowUserToResizeRows.
    - `Tag`: Kept with the row item, so it follows the item through sorting.
    - `Visible`: Kept with the row item, so it follows the item through sorting.

### `DataGridViewHeaderCell`

Derives from `DataGridViewCell`.

- Properties:
  - mapped: `ColumnIndex`, `DataGridView`, `FormattedValue`, `OwningColumn`, `OwningRow`, `RowIndex`, `Tag`, `ToolTipText`
  - mapped with a difference:
    - `ContextMenuStrip`: A right-click on the header starts CellContextMenuStripNeeded from it; the column's or row's menu, then the grid's, follow.
    - `ReadOnly`: Always true; setting it throws InvalidOperationException.
  - dropped:
    - `ValueType`: A header holds its caption as is; nothing converts to a value type.

### `ArrangedElementCollection`

Derives from `Object`.

### `ChartElement` → `Hawkynt.NativeForms.Charting.ChartElement`

- Properties:
  - mapped: `Tag`

### `ChartNamedElement` → `Hawkynt.NativeForms.Charting.ChartNamedElement`

Derives from `ChartElement`.

- Properties:
  - mapped: `Name`

### `DataPointCustomProperties`

Derives from `ChartNamedElement`. Series and DataPoint share these in WinForms; NativeForms lists them on ChartSeries and ChartPoint.

### `Annotation` → `Hawkynt.NativeForms.Charting.ChartAnnotation`

Derives from `ChartNamedElement`.

- Properties:
  - mapped: `Alignment`, `AllowAnchorMoving`, `AllowMoving`, `AllowResizing`, `AllowSelecting`, `AnchorAlignment`, `AnchorDataPoint`, `AnchorDataPointName`, `AnchorOffsetX`, `AnchorOffsetY`, `AnchorX`, `AnchorY`, `AnnotationGroup`, `AxisX`, `AxisXName`, `AxisY`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackSecondaryColor`, `ClipToChartArea`, `Font` (font), `ForeColor`, `Height`, `IsSelected`, `IsSizeAlwaysRelative`, `LineColor`, `LineDashStyle`, `LineWidth`, `ShadowColor`, `ShadowOffset`, `SmartLabelStyle`, `TextStyle`, `ToolTip`, `Visible`, `Width`, `X`, `Y`, `YAxisName` (→ `AxisYName`)
  - dropped:
    - `AllowTextEditing`: The user cannot type into an annotation; its Text can be set by code.

- Methods:
  - mapped: `SetAnchor`, `ResizeToContent`, `BringToFront`, `SendToBack`, `BeginPlacement`, `EndPlacement`

## Enums

| WinForms | NativeForms | Mapped to another member | Without equivalent |
| --- | --- | --- | --- |
| `System.Drawing.ContentAlignment` | `Hawkynt.NativeForms.Drawing.ContentAlignment` | – | – |
| `System.Windows.Forms.AccessibleEvents` | `Hawkynt.NativeForms.AccessibleEvent` | – | – |
| `System.Windows.Forms.AccessibleRole` | `Hawkynt.NativeForms.AccessibleRole` | `Outline` → `Tree`, `OutlineItem` → `TreeItem`, `DropList` → `ComboBox`, `ButtonDropDown` → `PushButton`, `ButtonMenu` → `PushButton`, `ButtonDropDownGrid` → `PushButton`, `SplitButton` → `PushButton` | – |
| `System.Windows.Forms.AnchorStyles` | `Hawkynt.NativeForms.AnchorStyles` | – | – |
| `System.Windows.Forms.Appearance` | `Hawkynt.NativeForms.Appearance` | – | – |
| `System.Windows.Forms.AutoCompleteMode` | `Hawkynt.NativeForms.AutoCompleteMode` | – | – |
| `System.Windows.Forms.AutoCompleteSource` | `Hawkynt.NativeForms.AutoCompleteSource` | `HistoryList` → `None`, `RecentlyUsedList` → `None`, `AllUrl` → `None`, `AllSystemSources` → `FileSystem` | – |
| `System.Windows.Forms.AutoScaleMode` | `Hawkynt.NativeForms.AutoScaleMode` | – | – |
| `System.Windows.Forms.AutoSizeMode` | `Hawkynt.NativeForms.AutoSizeMode` | – | – |
| `System.Windows.Forms.AutoValidate` | `Hawkynt.NativeForms.AutoValidate` | – | – |
| `System.Windows.Forms.Automation.AutomationLiveSetting` | `Hawkynt.NativeForms.AutomationLiveSetting` | – | – |
| `System.Windows.Forms.BindingCompleteContext` | `Hawkynt.NativeForms.BindingCompleteContext` | – | – |
| `System.Windows.Forms.BindingCompleteState` | `Hawkynt.NativeForms.BindingCompleteState` | – | – |
| `System.Windows.Forms.Border3DStyle` | `Hawkynt.NativeForms.Border3DStyle` | – | – |
| `System.Windows.Forms.BorderStyle` | `Hawkynt.NativeForms.BorderStyle` | – | – |
| `System.Windows.Forms.CharacterCasing` | `Hawkynt.NativeForms.CharacterCasing` | – | – |
| `System.Windows.Forms.CheckState` | `Hawkynt.NativeForms.CheckState` | – | – |
| `System.Windows.Forms.ColorDepth` | `Hawkynt.NativeForms.ColorDepth` | – | – |
| `System.Windows.Forms.ColumnHeaderStyle` | `Hawkynt.NativeForms.ColumnHeaderStyle` | – | – |
| `System.Windows.Forms.ComboBoxStyle` | `Hawkynt.NativeForms.ComboBoxStyle` | – | – |
| `System.Windows.Forms.ControlUpdateMode` | `Hawkynt.NativeForms.ControlUpdateMode` | – | – |
| `System.Windows.Forms.DataGridLineStyle` | `Hawkynt.NativeForms.WinForms.DataGridLineStyle` | – | – |
| `System.Windows.Forms.DataGridParentRowsLabelStyle` | `Hawkynt.NativeForms.WinForms.DataGridParentRowsLabelStyle` | – | – |
| `System.Windows.Forms.DataGridViewAutoSizeColumnMode` | `Hawkynt.NativeForms.DataGridViewAutoSizeColumnMode` | `NotSet` → `None`, `ColumnHeader` → `AllCells`, `AllCellsExceptHeader` → `AllCells`, `DisplayedCellsExceptHeader` → `AllCells`, `DisplayedCells` → `AllCells` | – |
| `System.Windows.Forms.DataGridViewAutoSizeColumnsMode` | `Hawkynt.NativeForms.DataGridViewAutoSizeColumnMode` | `ColumnHeader` → `AllCells`, `AllCellsExceptHeader` → `AllCells`, `DisplayedCellsExceptHeader` → `AllCells`, `DisplayedCells` → `AllCells` | – |
| `System.Windows.Forms.DataGridViewAutoSizeRowsMode` | `Hawkynt.NativeForms.DataGridViewAutoSizeRowsMode` | `AllHeaders` → `AllCells`, `AllCellsExceptHeaders` → `AllCells`, `DisplayedHeaders` → `AllCells`, `DisplayedCellsExceptHeaders` → `AllCells`, `DisplayedCells` → `AllCells` | – |
| `System.Windows.Forms.DataGridViewCellBorderStyle` | `Hawkynt.NativeForms.DataGridViewCellBorderStyle` | – | – |
| `System.Windows.Forms.DataGridViewClipboardCopyMode` | `Hawkynt.NativeForms.DataGridViewClipboardCopyMode` | – | – |
| `System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode` | `Hawkynt.NativeForms.DataGridViewColumnHeadersHeightSizeMode` | – | – |
| `System.Windows.Forms.DataGridViewColumnSortMode` | `Hawkynt.NativeForms.DataGridViewColumnSortMode` | `Programmatic` → `NotSortable` | – |
| `System.Windows.Forms.DataGridViewComboBoxDisplayStyle` | `Hawkynt.NativeForms.DataGridViewComboBoxDisplayStyle` | – | – |
| `System.Windows.Forms.DataGridViewContentAlignment` | `Hawkynt.NativeForms.Drawing.ContentAlignment` | – | `NotSet` |
| `System.Windows.Forms.DataGridViewEditMode` | `Hawkynt.NativeForms.DataGridViewEditMode` | `EditOnKeystroke` → `EditOnKeystrokeOrF2`, `EditOnF2` → `EditOnKeystrokeOrF2` | – |
| `System.Windows.Forms.DataGridViewHeaderBorderStyle` | `Hawkynt.NativeForms.DataGridViewHeaderBorderStyle` | – | – |
| `System.Windows.Forms.DataGridViewImageCellLayout` | `Hawkynt.NativeForms.DataGridViewImageCellLayout` | – | – |
| `System.Windows.Forms.DataGridViewRowHeadersWidthSizeMode` | `Hawkynt.NativeForms.DataGridViewRowHeadersWidthSizeMode` | – | – |
| `System.Windows.Forms.DataGridViewSelectionMode` | `Hawkynt.NativeForms.DataGridViewSelectionMode` | – | – |
| `System.Windows.Forms.DataGridViewTriState` | `Hawkynt.NativeForms.DataGridViewTriState` | – | – |
| `System.Windows.Forms.DataSourceUpdateMode` | `Hawkynt.NativeForms.DataSourceUpdateMode` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AreaAlignmentOrientations` | `Hawkynt.NativeForms.Charting.ChartAreaAlignmentOrientations` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AreaAlignmentStyles` | `Hawkynt.NativeForms.Charting.ChartAreaAlignmentStyles` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ArrowStyle` | `Hawkynt.NativeForms.Charting.ChartArrowAnnotationStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AxisArrowStyle` | `Hawkynt.NativeForms.Charting.ChartAxisArrowStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AxisEnabled` | `Hawkynt.NativeForms.Charting.ChartAxisEnabled` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AxisName` | `Hawkynt.NativeForms.Charting.ChartAxisName` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.AxisType` | `Hawkynt.NativeForms.Charting.ChartAxisType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.BorderSkinStyle` | `Hawkynt.NativeForms.Charting.ChartBorderSkinStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.BreakLineStyle` | `Hawkynt.NativeForms.Charting.ChartBreakLineStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.CalloutStyle` | `Hawkynt.NativeForms.Charting.ChartCalloutStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartColorPalette` | `Hawkynt.NativeForms.Charting.ChartColorPalette` | `None` → `Custom` | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartDashStyle` | `Hawkynt.NativeForms.Charting.ChartLineStyle` | `NotSet` → `Solid` | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartElementType` | `Hawkynt.NativeForms.Charting.ChartHitTestElement` | `Nothing` → `None`, `PlottingArea` → `PlotArea`, `AxisLabelImage` → `Axis`, `AxisLabels` → `AxisLabel`, `LegendArea` → `Legend` | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartHatchStyle` | `Hawkynt.NativeForms.Charting.ChartHatchStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartImageAlignmentStyle` | `Hawkynt.NativeForms.Charting.ChartImageAlignmentStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartImageFormat` | `Hawkynt.NativeForms.Charting.ChartImageFormat` | `EmfDual` → `Emf`, `EmfPlus` → `Emf` | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartImageWrapMode` | `Hawkynt.NativeForms.Charting.ChartImageWrapMode` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ChartValueType` | `Hawkynt.NativeForms.Charting.ChartValueType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.CompareMethod` | `Hawkynt.NativeForms.Charting.ChartCompareMethod` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.DateRangeType` | `Hawkynt.NativeForms.Charting.ChartDateRange` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.DateTimeIntervalType` | `Hawkynt.NativeForms.Charting.ChartIntervalType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.Docking` | `Hawkynt.NativeForms.Charting.ChartDocking` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.GradientStyle` | `Hawkynt.NativeForms.Charting.ChartGradientStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.GridTickTypes` | `Hawkynt.NativeForms.Charting.ChartGridTickTypes` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.IntervalAutoMode` | `Hawkynt.NativeForms.Charting.ChartIntervalAutoMode` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.IntervalType` | `Hawkynt.NativeForms.Charting.ChartIntervalType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LabelAlignmentStyles` | `Hawkynt.NativeForms.Charting.ChartLabelAlignmentStyles` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LabelAutoFitStyles` | `Hawkynt.NativeForms.Charting.ChartLabelAutoFitStyles` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LabelCalloutStyle` | `Hawkynt.NativeForms.Charting.ChartLabelCalloutStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LabelMarkStyle` | `Hawkynt.NativeForms.Charting.ChartLabelMarkStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LabelOutsidePlotAreaStyle` | `Hawkynt.NativeForms.Charting.ChartLabelOutsidePlotAreaStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendCellColumnType` | `Hawkynt.NativeForms.Charting.LegendCellColumnType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendCellType` | `Hawkynt.NativeForms.Charting.LegendCellType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendImageStyle` | `Hawkynt.NativeForms.Charting.LegendSymbolType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendItemOrder` | `Hawkynt.NativeForms.Charting.LegendItemOrder` | `SameAsSeriesOrder` → `ReversedSeriesOrder`, `ReversedSeriesOrder` → `SameAsSeriesOrder` | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendSeparatorStyle` | `Hawkynt.NativeForms.Charting.LegendSeparatorStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendStyle` | `Hawkynt.NativeForms.Charting.LegendStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LegendTableStyle` | `Hawkynt.NativeForms.Charting.LegendTableStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LightStyle` | `Hawkynt.NativeForms.Charting.ChartLightStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.LineAnchorCapStyle` | `Hawkynt.NativeForms.Charting.ChartLineCapStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.MarkerStyle` | `Hawkynt.NativeForms.Charting.ChartMarkerStyle` | `Star4` → `Star`, `Star5` → `Star`, `Star6` → `Star`, `Star10` → `Star` | – |
| `System.Windows.Forms.DataVisualization.Charting.PointSortOrder` | `Hawkynt.NativeForms.Charting.ChartPointSortOrder` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ScrollBarButtonStyles` | `Hawkynt.NativeForms.Charting.ChartScrollBarButtons` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ScrollBarButtonType` | `Hawkynt.NativeForms.Charting.ChartScrollBarPart` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.ScrollType` | `Hawkynt.NativeForms.Charting.ChartScrollType` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.SerializationContents` | `Hawkynt.NativeForms.Charting.ChartSerializationContents` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.SeriesChartType` | `Hawkynt.NativeForms.Charting.ChartType` | `Point` → `Scatter`, `FastPoint` → `Scatter`, `StepLine` → `Step`, `FastLine` → `Line`, `Doughnut` → `Donut`, `Stock` → `OHLC`, `Range` → `RangeArea`, `PointAndFigure` → `PointFigure` | – |
| `System.Windows.Forms.DataVisualization.Charting.StartFromZero` | `Hawkynt.NativeForms.Charting.ChartStartFromZero` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.TextOrientation` | `Hawkynt.NativeForms.Charting.ChartTextOrientation` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.TextStyle` | `Hawkynt.NativeForms.Charting.ChartTextStyle` | – | – |
| `System.Windows.Forms.DataVisualization.Charting.TickMarkStyle` | `Hawkynt.NativeForms.Charting.ChartTickMarkStyle` | – | – |
| `System.Windows.Forms.DateTimePickerFormat` | `Hawkynt.NativeForms.DateTimePickerFormat` | – | – |
| `System.Windows.Forms.Day` | `System.DayOfWeek` | – | `Default` |
| `System.Windows.Forms.DialogResult` | `Hawkynt.NativeForms.DialogResult` | – | – |
| `System.Windows.Forms.DockStyle` | `Hawkynt.NativeForms.DockStyle` | – | – |
| `System.Windows.Forms.DrawItemState` | `Hawkynt.NativeForms.DrawItemState` | – | – |
| `System.Windows.Forms.DrawMode` | `Hawkynt.NativeForms.DrawMode` | – | – |
| `System.Windows.Forms.ErrorBlinkStyle` | `Hawkynt.NativeForms.ErrorBlinkStyle` | – | – |
| `System.Windows.Forms.ErrorIconAlignment` | `Hawkynt.NativeForms.ErrorIconAlignment` | – | – |
| `System.Windows.Forms.FixedPanel` | `Hawkynt.NativeForms.FixedPanel` | – | – |
| `System.Windows.Forms.FlatStyle` | `Hawkynt.NativeForms.FlatStyle` | – | – |
| `System.Windows.Forms.FlowDirection` | `Hawkynt.NativeForms.FlowDirection` | – | – |
| `System.Windows.Forms.FormBorderStyle` | `Hawkynt.NativeForms.FormBorderStyle` | `Fixed3D` → `FixedSingle`, `SizableToolWindow` → `Sizable` | – |
| `System.Windows.Forms.FormCornerPreference` | `Hawkynt.NativeForms.FormCornerPreference` | – | – |
| `System.Windows.Forms.FormStartPosition` | `Hawkynt.NativeForms.FormStartPosition` | – | – |
| `System.Windows.Forms.FormWindowState` | `Hawkynt.NativeForms.FormWindowState` | – | – |
| `System.Windows.Forms.HelpNavigator` | `Hawkynt.NativeForms.HelpNavigator` | – | – |
| `System.Windows.Forms.HorizontalAlignment` | `Hawkynt.NativeForms.Drawing.ContentAlignment` | `Left` → `MiddleLeft`, `Right` → `MiddleRight`, `Center` → `MiddleCenter` | – |
| `System.Windows.Forms.HtmlElementInsertionOrientation` | `Hawkynt.NativeForms.WinForms.HtmlElementInsertionOrientation` | – | – |
| `System.Windows.Forms.ImageLayout` | `Hawkynt.NativeForms.ImageLayout` | – | – |
| `System.Windows.Forms.InsertKeyMode` | `Hawkynt.NativeForms.InsertKeyMode` | – | – |
| `System.Windows.Forms.ItemActivation` | `Hawkynt.NativeForms.ItemActivation` | – | – |
| `System.Windows.Forms.Keys` | `Hawkynt.NativeForms.Keys` | `Prior` → `PageUp`, `Next` → `PageDown`, `LShiftKey` → `ShiftKey`, `RShiftKey` → `ShiftKey`, `LControlKey` → `ControlKey`, `RControlKey` → `ControlKey`, `LMenu` → `Menu`, `RMenu` → `Menu` | – |
| `System.Windows.Forms.LeftRightAlignment` | `Hawkynt.NativeForms.LeftRightAlignment` | – | – |
| `System.Windows.Forms.LinkBehavior` | `Hawkynt.NativeForms.LinkBehavior` | – | – |
| `System.Windows.Forms.ListViewAlignment` | `Hawkynt.NativeForms.ListViewAlignment` | – | – |
| `System.Windows.Forms.MaskFormat` | `Hawkynt.NativeForms.MaskFormat` | – | – |
| `System.Windows.Forms.MenuMerge` | `Hawkynt.NativeForms.MergeAction` | `Add` → `Append`, `MergeItems` → `MatchOnly` | – |
| `System.Windows.Forms.MergeAction` | `Hawkynt.NativeForms.MergeAction` | – | – |
| `System.Windows.Forms.Orientation` | `Hawkynt.NativeForms.Orientation` | – | – |
| `System.Windows.Forms.PictureBoxSizeMode` | `Hawkynt.NativeForms.PictureBoxSizeMode` | – | – |
| `System.Windows.Forms.ProgressBarStyle` | `Hawkynt.NativeForms.ProgressBarStyle` | `Continuous` → `Blocks` | – |
| `System.Windows.Forms.PropertySort` | `Hawkynt.NativeForms.PropertySort` | – | – |
| `System.Windows.Forms.RichTextBoxScrollBars` | `Hawkynt.NativeForms.RichTextBoxScrollBars` | – | – |
| `System.Windows.Forms.RightToLeft` | `Hawkynt.NativeForms.RightToLeft` | – | – |
| `System.Windows.Forms.ScreenCaptureMode` | `Hawkynt.NativeForms.ScreenCaptureMode` | – | – |
| `System.Windows.Forms.ScrollBars` | `Hawkynt.NativeForms.ScrollBars` | – | – |
| `System.Windows.Forms.SelectionMode` | `Hawkynt.NativeForms.SelectionMode` | – | – |
| `System.Windows.Forms.SizeGripStyle` | `Hawkynt.NativeForms.SizeGripStyle` | – | – |
| `System.Windows.Forms.SizeType` | `Hawkynt.NativeForms.SizeType` | – | – |
| `System.Windows.Forms.SortOrder` | `Hawkynt.NativeForms.SortOrder` | – | – |
| `System.Windows.Forms.StatusBarPanelAutoSize` | `Hawkynt.NativeForms.WinForms.StatusBarPanelAutoSize` | – | – |
| `System.Windows.Forms.StatusBarPanelBorderStyle` | `Hawkynt.NativeForms.WinForms.StatusBarPanelBorderStyle` | – | – |
| `System.Windows.Forms.StatusBarPanelStyle` | `Hawkynt.NativeForms.WinForms.StatusBarPanelStyle` | – | – |
| `System.Windows.Forms.TabAlignment` | `Hawkynt.NativeForms.TabAlignment` | – | – |
| `System.Windows.Forms.TabAppearance` | `Hawkynt.NativeForms.TabAppearance` | – | – |
| `System.Windows.Forms.TabDrawMode` | `Hawkynt.NativeForms.TabDrawMode` | – | – |
| `System.Windows.Forms.TabSizeMode` | `Hawkynt.NativeForms.TabSizeMode` | – | – |
| `System.Windows.Forms.TableLayoutPanelCellBorderStyle` | `Hawkynt.NativeForms.TableLayoutPanelCellBorderStyle` | `Inset` → `Single`, `InsetDouble` → `Single`, `Outset` → `Single`, `OutsetDouble` → `Single`, `OutsetPartial` → `Single` | – |
| `System.Windows.Forms.TableLayoutPanelGrowStyle` | `Hawkynt.NativeForms.TableLayoutPanelGrowStyle` | – | – |
| `System.Windows.Forms.TaskDialogExpanderPosition` | `Hawkynt.NativeForms.TaskDialogExpanderPosition` | – | – |
| `System.Windows.Forms.TaskDialogProgressBarState` | `Hawkynt.NativeForms.TaskDialogProgressBarState` | – | – |
| `System.Windows.Forms.TaskDialogStartupLocation` | `Hawkynt.NativeForms.TaskDialogStartupLocation` | – | – |
| `System.Windows.Forms.TextImageRelation` | `Hawkynt.NativeForms.Drawing.TextImageRelation` | – | – |
| `System.Windows.Forms.TickStyle` | `Hawkynt.NativeForms.TickStyle` | – | – |
| `System.Windows.Forms.ToolBarAppearance` | `Hawkynt.NativeForms.WinForms.ToolBarAppearance` | – | – |
| `System.Windows.Forms.ToolBarButtonStyle` | `Hawkynt.NativeForms.WinForms.ToolBarButtonStyle` | – | – |
| `System.Windows.Forms.ToolBarTextAlign` | `Hawkynt.NativeForms.WinForms.ToolBarTextAlign` | – | – |
| `System.Windows.Forms.ToolStripDropDownDirection` | `Hawkynt.NativeForms.ToolStripDropDownDirection` | – | – |
| `System.Windows.Forms.ToolStripGripStyle` | `Hawkynt.NativeForms.ToolStripGripStyle` | – | – |
| `System.Windows.Forms.ToolStripItemAlignment` | `Hawkynt.NativeForms.ToolStripItemAlignment` | – | – |
| `System.Windows.Forms.ToolStripItemDisplayStyle` | `Hawkynt.NativeForms.ToolStripItemDisplayStyle` | – | – |
| `System.Windows.Forms.ToolStripItemImageScaling` | `Hawkynt.NativeForms.ToolStripItemImageScaling` | – | – |
| `System.Windows.Forms.ToolStripItemOverflow` | `Hawkynt.NativeForms.ToolStripItemOverflow` | – | – |
| `System.Windows.Forms.ToolStripLayoutStyle` | `Hawkynt.NativeForms.ToolStripLayoutStyle` | – | – |
| `System.Windows.Forms.ToolStripManagerRenderMode` | `Hawkynt.NativeForms.ToolStripRenderMode` | – | – |
| `System.Windows.Forms.ToolStripRenderMode` | `Hawkynt.NativeForms.ToolStripRenderMode` | `Custom` → `ManagerRenderMode` | – |
| `System.Windows.Forms.ToolStripStatusLabelBorderSides` | `Hawkynt.NativeForms.ToolStripStatusLabelBorderSides` | – | – |
| `System.Windows.Forms.ToolStripTextDirection` | `Hawkynt.NativeForms.ToolStripTextDirection` | – | – |
| `System.Windows.Forms.ToolTipIcon` | `Hawkynt.NativeForms.ToolTipIcon` | – | – |
| `System.Windows.Forms.TreeViewDrawMode` | `Hawkynt.NativeForms.TreeViewDrawMode` | – | – |
| `System.Windows.Forms.UnhandledExceptionMode` | `Hawkynt.NativeForms.UnhandledExceptionMode` | – | – |
| `System.Windows.Forms.View` | `Hawkynt.NativeForms.ListViewView` | – | – |
| `System.Windows.Forms.WebBrowserEncryptionLevel` | `Hawkynt.NativeForms.WinForms.WebBrowserEncryptionLevel` | – | – |
| `System.Windows.Forms.WebBrowserReadyState` | `Hawkynt.NativeForms.WinForms.WebBrowserReadyState` | – | – |
| `System.Windows.Forms.WebBrowserRefreshOption` | `Hawkynt.NativeForms.WinForms.WebBrowserRefreshOption` | – | – |

## GDI+ drawing

Painting code in code-behind (#470): a method, constructor, property or field that names a GDI+ type
(`System.Drawing`, `System.Drawing.Drawing2D`, `System.Drawing.Text`, `TextRenderer`, `ControlPaint`,
`System.Windows.Forms.VisualStyles`) or
reads a `System.Drawing.Graphics` has every such name written as the shim type in
`Hawkynt.NativeForms.WinForms.Drawing` (package `Hawkynt.NativeForms.WinForms`), which draws through the
toolkit's `IGraphics`. A handler's `e.Graphics` becomes one `Graphics` around the toolkit's surface for the
whole call (`using var __graphics = new Graphics(e.Graphics);`), so transforms, clips and saved states last
as long as they do in WinForms; an expression-bodied member wraps the surface where it reads it.
`Color`, `Point`, `Size`, `Rectangle` and their `F` variants stay `System.Drawing`'s; `SystemColors`,
`SystemBrushes` and `SystemPens` read the NativeForms theme in drawing code, while designer files keep
`System.Drawing.SystemColors`.

Pens, brushes, string formats, paths, matrices and regions hold no native resource: `using` blocks and
`Dispose` calls stay as they are and cost nothing, and a pen or brush that is never disposed leaks nothing.
The shared ones (`Pens.Red`, `SystemBrushes.Control`) cannot be changed, as in GDI+.

A member that uses a type or member listed as unsupported below, or one the table does not list, is kept
under `#if WINFORMS_ORIGINAL` and reported with its file and line, naming what it uses. A converted method
whose drawing then fails on a toolkit member (a `DataGridView` method NativeForms lacks) is kept whole the
same way, and the project references the package only when converted drawing is compiled.

| Area | Types | Mapped members | Unsupported members | Unsupported types |
| --- | ---: | ---: | ---: | --- |
| shapes | 17 | 47 | 6 | – |
| text | 20 | 47 | 8 | `StringDigitSubstitute`, `StringUnit` |
| images | 62 | 75 | 14 | `Metafile`, `MetafileHeader`, `MetaHeader`, `WmfPlaceableFileHeader`, `EmfType`, `EmfPlusRecordType`, `MetafileFrameUnit`, `PlayRecordCallback`, `CachedBitmap`, `EnumerateMetafileProc`, `MetafileType`, `ToolboxBitmapAttribute`, `BitmapSuffixInSameAssemblyAttribute`, `BitmapSuffixInSatelliteAssemblyAttribute` |
| transforms | 4 | 53 | 0 | – |
| clipping | 3 | 29 | 3 | – |
| paths | 6 | 41 | 0 | – |
| gradients | 6 | 20 | 0 | – |
| hatches | 3 | 7 | 0 | – |
| compositing | 7 | 8 | 0 | – |
| pens and brushes | 16 | 23 | 0 | – |
| state | 6 | 19 | 10 | `CopyPixelOperation`, `IDeviceContext` |
| visual styles | 59 | 29 | 1 | – |

### Shapes

- `System.Drawing.Graphics` → `Hawkynt.NativeForms.WinForms.Drawing.Graphics`: Wraps the handler's IGraphics once per call (`using var g = new Graphics(e.Graphics)`). Coordinates are rounded to device pixels; an outline covers Width + 1 by Height + 1 pixels as in GDI+. The clip is a rectangle less the rectangles ExcludeClip cuts out of it; MeasureCharacterRanges measures ranges on the lines DrawString lays out; FromImage draws on a bitmap from Bitmaps.Create.
  - mapped: `Clear`, `DrawArc`, `DrawBezier`, `DrawBeziers`, `DrawClosedCurve`, `DrawCurve`, `DrawEllipse`, `DrawLine`, `DrawLines`, `DrawPie`, `DrawPolygon`, `DrawRectangle`, `DrawRectangles`, `DrawRoundedRectangle`, `FillClosedCurve`, `FillEllipse`, `FillPie`, `FillPolygon`, `FillRectangle`, `FillRectangles`, `FillRoundedRectangle`, `FillRegion`
  - mapped (text): `DrawString`, `MeasureString`, `MeasureCharacterRanges`
  - mapped (images): `DrawIcon`, `DrawIconUnstretched`, `DrawImage`, `DrawImageUnscaled`, `DrawImageUnscaledAndClipped`
  - mapped (paths): `DrawPath`, `FillPath`
  - mapped (transforms): `Transform`, `TranslateTransform`, `ScaleTransform`, `RotateTransform`, `MultiplyTransform`, `ResetTransform`, `PageUnit`, `PageScale`, `TransformElements`, `TransformPoints`
  - mapped (clipping): `Clip`, `ClipBounds`, `VisibleClipBounds`, `IsClipEmpty`, `IsVisibleClipEmpty`, `SetClip`, `ResetClip`, `IntersectClip`, `TranslateClip`, `IsVisible`, `ExcludeClip`
  - mapped (compositing): `SmoothingMode`, `TextRenderingHint`, `InterpolationMode`, `CompositingQuality`, `CompositingMode`, `PixelOffsetMode`, `TextContrast`, `RenderingOrigin`
  - mapped (state): `Save`, `Restore`, `BeginContainer`, `EndContainer`, `Flush`, `Dispose`, `DpiX`, `DpiY`, `GetNearestColor`, `FromHwnd`, `FromImage`
  - unsupported (images):
    - `EnumerateMetafileProc`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.
    - `DrawCachedBitmap`: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.
  - unsupported (state):
    - `FromHdc`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `GetHdc`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `ReleaseHdc`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `GetHalftonePalette`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `CopyFromScreen`: Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.
    - `EnumerateMetafile`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.
    - `AddMetafileComment`: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.
    - `GetContextInfo`: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.

- `System.Drawing.Color` → `System.Drawing.Color`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.Point` → `System.Drawing.Point`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.PointF` → `System.Drawing.PointF`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.Size` → `System.Drawing.Size`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.SizeF` → `System.Drawing.SizeF`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.Rectangle` → `System.Drawing.Rectangle`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.RectangleF` → `System.Drawing.RectangleF`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.KnownColor` → `System.Drawing.KnownColor`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Drawing.ColorTranslator` → `System.Drawing.ColorTranslator`: The same System.Drawing.Primitives type.
  - mapped: every member

- `System.Windows.Forms.ControlPaint` → `Hawkynt.NativeForms.WinForms.Drawing.ControlPaint`: Shades follow WinForms' HLS rules; button, check box, radio button, combo and scroll arrow faces come from the platform's theme parts where the surface has them; caption and menu glyphs and the designer adornments are drawn in lines as WinForms draws them.
  - mapped: `Light`, `LightLight`, `Dark`, `DarkDark`, `DrawBorder`, `DrawBorder3D`, `DrawButton`, `DrawCheckBox`, `DrawRadioButton`, `DrawFocusRectangle`, `DrawStringDisabled`, `DrawSizeGrip`, `ContrastControlDark`, `DrawCaptionButton`, `DrawComboButton`, `DrawContainerGrabHandle`, `DrawGrabHandle`, `DrawGrid`, `DrawImageDisabled`, `DrawLockedFrame`, `DrawMenuGlyph`, `DrawMixedCheckBox`, `DrawScrollButton`, `DrawSelectionFrame`, `DrawVisualStyleBorder`
  - unsupported:
    - `CreateHBitmap16Bit`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `CreateHBitmapColorMask`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `CreateHBitmapTransparencyMask`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `DrawReversibleFrame`: Reversible (XOR) drawing straight onto the screen, outside any window: Wayland and macOS give no client the screen to draw on, so a rubber band is drawn on the control's own canvas and repainted away.
    - `DrawReversibleLine`: Reversible (XOR) drawing straight onto the screen, outside any window: Wayland and macOS give no client the screen to draw on, so a rubber band is drawn on the control's own canvas and repainted away.
    - `FillReversibleRectangle`: Reversible (XOR) drawing straight onto the screen, outside any window: Wayland and macOS give no client the screen to draw on, so a rubber band is drawn on the control's own canvas and repainted away.

- `System.Windows.Forms.ButtonState` → `Hawkynt.NativeForms.WinForms.Drawing.ButtonState`
  - mapped: every member

- `System.Windows.Forms.ButtonBorderStyle` → `Hawkynt.NativeForms.WinForms.Drawing.ButtonBorderStyle`
  - mapped: every member

- `System.Windows.Forms.Border3DSide` → `Hawkynt.NativeForms.WinForms.Drawing.Border3DSide`
  - mapped: every member

- `System.Windows.Forms.CaptionButton` → `Hawkynt.NativeForms.WinForms.Drawing.CaptionButton`
  - mapped: every member

- `System.Windows.Forms.MenuGlyph` → `Hawkynt.NativeForms.WinForms.Drawing.MenuGlyph`
  - mapped: every member

- `System.Windows.Forms.ScrollButton` → `Hawkynt.NativeForms.WinForms.Drawing.ScrollButton`
  - mapped: every member

### Text

- `System.Drawing.SystemFonts` → `Hawkynt.NativeForms.WinForms.Drawing.SystemFonts`: Every role is the theme's user interface font, the one the controls draw with.
  - mapped: every member

- `System.Drawing.StringFormat` → `Hawkynt.NativeForms.WinForms.Drawing.StringFormat`: Alignment and LineAlignment become the toolkit's ContentAlignment; text wraps between words unless NoWrap is set; the ellipsis trimmings become TextTrimming.Ellipsis. Text with tab stops is drawn a line per hard break. GraphicsPath.AddString lays text out as GDI+ does, with every trimming, flag and stop.
  - mapped: `Alignment`, `LineAlignment`, `FormatFlags`, `Trimming`, `HotkeyPrefix`, `GenericDefault`, `GenericTypographic`, `Clone`, `Dispose`, `SetTabStops`, `GetTabStops`, `SetMeasurableCharacterRanges`
  - unsupported:
    - `DigitSubstitutionLanguage`: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.
    - `DigitSubstitutionMethod`: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.
    - `SetDigitSubstitution`: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.

- `System.Drawing.StringAlignment` → `Hawkynt.NativeForms.WinForms.Drawing.StringAlignment`
  - mapped: every member

- `System.Drawing.StringTrimming` → `Hawkynt.NativeForms.WinForms.Drawing.StringTrimming`
  - mapped: every member

- `System.Drawing.StringFormatFlags` → `Hawkynt.NativeForms.WinForms.Drawing.StringFormatFlags`
  - mapped: every member

- `System.Drawing.Text.HotkeyPrefix` → `Hawkynt.NativeForms.WinForms.Drawing.HotkeyPrefix`: Show and Hide both leave the ampersand out; no underline is drawn.
  - mapped: every member

- `System.Drawing.FontFamily` → `Hawkynt.NativeForms.WinForms.Drawing.FontFamily`: A family name, which converts to the name where the toolkit's font takes one (`new Font(family, 9f)`); the generic families are the platform's faces; every style is available, as the backend synthesises it; metrics are the font's own, in its design units; `new FontFamily(name)` takes any name, installed or not, as the platform finds a font for it.
  - mapped: `Name`, `GetName`, `GenericSansSerif`, `GenericSerif`, `GenericMonospace`, `IsStyleAvailable`, `GetEmHeight`, `GetLineSpacing`, `Dispose`, `GetCellAscent`, `GetCellDescent`, `Families`, `GetFamilies`

- `System.Drawing.Text.GenericFontFamilies` → `Hawkynt.NativeForms.WinForms.Drawing.GenericFontFamilies`
  - mapped: every member

- `System.Drawing.Text.PrivateFontCollection` → `Hawkynt.NativeForms.WinForms.Drawing.PrivateFontCollection`: The platform lends the fonts of the file or the memory to the process until it ends, so they are also found by name; a variable font is there under its own name, without its named instances.
  - mapped: every member

- `System.Drawing.Text.InstalledFontCollection` → `Hawkynt.NativeForms.WinForms.Drawing.InstalledFontCollection`: The outline families the platform lists (GDI, fontconfig, Core Text).
  - mapped: every member

- `System.Drawing.Text.FontCollection` → `Hawkynt.NativeForms.WinForms.Drawing.FontCollection`: The families, sorted by name.
  - mapped: every member

- `System.Drawing.FontConverter` → `Hawkynt.NativeForms.WinForms.Drawing.FontConverter`: A font to and from its text and properties; sizes are read as points, whatever their unit. `TypeDescriptor.GetConverter(typeof(Font))` becomes `new FontConverter()`.
  - mapped: every member

- `System.Drawing.FontConverter.FontNameConverter` → `Hawkynt.NativeForms.WinForms.Drawing.FontNameConverter`: The installed families by name.
  - mapped: every member

- `System.Drawing.FontConverter.FontUnitConverter` → `Hawkynt.NativeForms.WinForms.Drawing.FontUnitConverter`: The units a font size may have.
  - mapped: every member

- `System.Drawing.StringDigitSubstitute` → unsupported: Digits are shaped by the platform's text engine for the user's locale; there is no per-string substitution to set.

- `System.Drawing.StringUnit` → unsupported: No public member takes a StringUnit: text is measured and drawn in pixels.

- `System.Drawing.CharacterRange` → `Hawkynt.NativeForms.WinForms.Drawing.CharacterRange`
  - mapped: every member

- `System.Drawing.Font` → `Hawkynt.NativeForms.Drawing.Font`: The toolkit's font through the WinForms mapping's font conversion; the package reads it in GDI+'s shape (Name, Size, Bold, Height as the line the backend measures in 96-DPI pixels). Clone is the font itself and Dispose does nothing: a NativeForms font is an immutable value.
  - mapped: every member but those below
  - unsupported:
    - `FromHdc`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `FromHfont`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `FromLogFont`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `ToHfont`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `ToLogFont`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

- `System.Drawing.FontStyle` → `Hawkynt.NativeForms.Drawing.FontStyle`
  - mapped: every member

- `System.Drawing.ContentAlignment` → `Hawkynt.NativeForms.Drawing.ContentAlignment`
  - mapped: every member

- `System.Windows.Forms.TextRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.TextRenderer`: TextFormatFlags become the toolkit's alignment, word break and ellipsis; a rectangle without flags centres the text, as in WinForms; hotkey ampersands are not drawn.
  - mapped: `DrawText`, `MeasureText`

- `System.Windows.Forms.TextFormatFlags` → `Hawkynt.NativeForms.Drawing.TextFormatFlags`: Alignment, WordBreak, SingleLine, the ellipses and the prefix flags are honoured; the others are kept.
  - mapped: every member

### Images

- `System.Drawing.ImageAnimator` → `Hawkynt.NativeForms.WinForms.Drawing.ImageAnimator`: One UI-thread timer raises the handlers when an animated image's time-derived frame changes; an image draws the frame its time selects, so UpdateFrames has nothing to do.
  - mapped: every member

- `System.Drawing.SystemIcons` → `Hawkynt.NativeForms.Drawing.SystemIcons`: The platform's own icons as shared IImages at 32 pixels: Win32 LoadIcon, the GTK icon theme, the Cocoa alert and application icons; GetStockIcon gives a new one of the nearest of them at the size asked for.
  - mapped: `Application`, `Asterisk`, `Error`, `Exclamation`, `Hand`, `Information`, `Question`, `Shield`, `Warning`, `WinLogo`, `GetStockIcon`

- `System.Drawing.StockIconId` → `Hawkynt.NativeForms.WinForms.Drawing.StockIconId`: GDI+'s values; the stock icons with a SystemIcons counterpart give the platform's own icon, the rest the application icon.
  - mapped: every member

- `System.Drawing.StockIconOptions` → `Hawkynt.NativeForms.WinForms.Drawing.StockIconOptions`: GDI+'s values; SmallIcon gives 16 pixels, LinkOverlay and Selected are dropped.
  - mapped: every member

- `System.Drawing.Imaging.ImageAttributes` → `Hawkynt.NativeForms.WinForms.Drawing.ImageAttributes`: DrawImage with attributes recolours the image's pixels first, in GDI+'s order: colour key, remap table, colour matrices (SkipGrays, AltGrays), gamma, threshold; per ColorAdjustType, an image taking its Bitmap settings over the default ones. The recoloured copy is kept until the image or a setting changes. The wrap mode is kept; images are drawn clamped to their edges.
  - mapped: `ClearBrushRemapTable`, `ClearColorKey`, `ClearColorMatrix`, `ClearGamma`, `ClearNoOp`, `ClearRemapTable`, `ClearThreshold`, `Clone`, `Dispose`, `SetBrushRemapTable`, `SetColorKey`, `SetColorMatrices`, `SetColorMatrix`, `SetGamma`, `SetNoOp`, `SetRemapTable`, `SetThreshold`, `SetWrapMode`, `GetAdjustedPalette`
  - unsupported:
    - `SetOutputChannel`: CMYK output channels and ICC colour profiles have no counterpart: every backend draws in RGB.
    - `ClearOutputChannel`: CMYK output channels and ICC colour profiles have no counterpart: every backend draws in RGB.
    - `SetOutputChannelColorProfile`: CMYK output channels and ICC colour profiles have no counterpart: every backend draws in RGB.
    - `ClearOutputChannelColorProfile`: CMYK output channels and ICC colour profiles have no counterpart: every backend draws in RGB.

- `System.Drawing.Imaging.ColorMatrix` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMatrix`: Applied in 1/256 steps, as GDI+ does.
  - mapped: every member

- `System.Drawing.Imaging.ColorMap` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMap`
  - mapped: every member

- `System.Drawing.Imaging.ColorMapType` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMapType`
  - mapped: every member

- `System.Drawing.Imaging.ColorMatrixFlag` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMatrixFlag`
  - mapped: every member

- `System.Drawing.Imaging.Effects.Effect` → `Hawkynt.NativeForms.WinForms.Drawing.Effect`: ApplyEffect on an assignable bitmap becomes bitmap = bitmap.WithEffect(effect), as a loaded image never changes; elsewhere it edits an off-screen bitmap in place.
  - mapped: every member

- `System.Drawing.Imaging.Effects.BlurEffect` → `Hawkynt.NativeForms.WinForms.Drawing.BlurEffect`: GDI+'s own pixels, its quirk below a radius of 20 included: only the rows blur, not the columns.
  - mapped: every member

- `System.Drawing.Imaging.Effects.SharpenEffect` → `Hawkynt.NativeForms.WinForms.Drawing.SharpenEffect`: GDI+'s own pixels, on the same blur.
  - mapped: every member

- `System.Drawing.Imaging.Effects.BrightnessContrastEffect` → `Hawkynt.NativeForms.WinForms.Drawing.BrightnessContrastEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ColorBalanceEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ColorBalanceEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ColorLookupTableEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ColorLookupTableEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ColorMatrixEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMatrixEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.GrayScaleEffect` → `Hawkynt.NativeForms.WinForms.Drawing.GrayScaleEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.InvertEffect` → `Hawkynt.NativeForms.WinForms.Drawing.InvertEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.LevelsEffect` → `Hawkynt.NativeForms.WinForms.Drawing.LevelsEffect`: GDI+'s tables; a value may differ by one step at a rounding edge.
  - mapped: every member

- `System.Drawing.Imaging.Effects.SepiaEffect` → `Hawkynt.NativeForms.WinForms.Drawing.SepiaEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.TintEffect` → `Hawkynt.NativeForms.WinForms.Drawing.TintEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.VividEffect` → `Hawkynt.NativeForms.WinForms.Drawing.VividEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ColorCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ColorCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.CurveChannel` → `Hawkynt.NativeForms.WinForms.Drawing.CurveChannel`
  - mapped: every member

- `System.Drawing.Imaging.Effects.BlackSaturationCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.BlackSaturationCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ContrastCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ContrastCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.DensityCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.DensityCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ExposureCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ExposureCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.HighlightCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.HighlightCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.MidtoneCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.MidtoneCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.ShadowCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.ShadowCurveEffect`
  - mapped: every member

- `System.Drawing.Imaging.Effects.WhiteSaturationCurveEffect` → `Hawkynt.NativeForms.WinForms.Drawing.WhiteSaturationCurveEffect`
  - mapped: every member

- `System.Drawing.RotateFlipType` → `Hawkynt.NativeForms.WinForms.Drawing.RotateFlipType`: GDI+'s values; image.RotateFlip(type) becomes image = image.RotateFlipped(type), as a NativeForms image never changes.
  - mapped: every member

- `System.Drawing.Imaging.PixelFormat` → `Hawkynt.NativeForms.WinForms.Drawing.PixelFormat`: GDI+'s values; an image is drawn as 32-bit ARGB and keeps its GDI+ format, palette and indices beside it, and LockBits and ConvertFormat convert to and from every format GDI+ keeps a bitmap in (not the 16-bit grey and CMYK ones).
  - mapped: every member

- `System.Drawing.Imaging.ImageFormat` → `Hawkynt.NativeForms.WinForms.Drawing.ImageFormat`: GDI+'s GUIDs and names; Save encodes PNG, baseline JPEG, BMP, GIF, TIFF and icons in-house, a JPEG, GIF or TIFF as GDI+ writes it; a format without an encoder is refused for a stream and written as PNG to a file, as in GDI+.
  - mapped: every member

- `System.Drawing.Imaging.Encoder` → `Hawkynt.NativeForms.WinForms.Drawing.Encoder`: GDI+'s GUIDs; quality and lossless turn (JPEG), compression, colour depth, CMYK and pages (TIFF) and frames (GIF) are honoured, and what an encoder of GDI+ ignores is ignored.
  - mapped: every member

- `System.Drawing.Imaging.EncoderParameter` → `Hawkynt.NativeForms.WinForms.Drawing.EncoderParameter`: Keeps its values in managed memory, so Dispose releases nothing.
  - mapped: every member

- `System.Drawing.Imaging.EncoderParameters` → `Hawkynt.NativeForms.WinForms.Drawing.EncoderParameters`
  - mapped: every member

- `System.Drawing.Imaging.EncoderParameterValueType` → `Hawkynt.NativeForms.WinForms.Drawing.EncoderParameterValueType`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.EncoderValue` → `Hawkynt.NativeForms.WinForms.Drawing.EncoderValue`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.ImageCodecInfo` → `Hawkynt.NativeForms.WinForms.Drawing.ImageCodecInfo`: GDI+'s built-in codecs with their GUIDs, names, extensions and signatures; the encoders and decoders themselves are the package's own.
  - mapped: every member

- `System.Drawing.Imaging.ImageCodecFlags` → `Hawkynt.NativeForms.WinForms.Drawing.ImageCodecFlags`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.ImageFlags` → `Hawkynt.NativeForms.WinForms.Drawing.ImageFlags`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.FrameDimension` → `Hawkynt.NativeForms.WinForms.Drawing.FrameDimension`: GDI+'s GUIDs; an animated GIF has frames in time, a TIFF pages.
  - mapped: every member

- `System.Drawing.Imaging.PropertyItem` → `Hawkynt.NativeForms.WinForms.Drawing.PropertyItem`: The Exif, TIFF, GIF and PNG properties of a loaded image, copied; its constructor is public.
  - mapped: every member

- `System.Drawing.Imaging.ImageLockMode` → `Hawkynt.NativeForms.WinForms.Drawing.ImageLockMode`
  - mapped: every member

- `System.Drawing.Imaging.BitmapData` → `Hawkynt.NativeForms.WinForms.Drawing.BitmapData`: A copy of the locked pixels in GDI+'s byte order; written pixels go into an off-screen bitmap on UnlockBits, and a loaded image locks for reading only.
  - mapped: every member

- `System.Drawing.Imaging.ColorAdjustType` → `Hawkynt.NativeForms.WinForms.Drawing.ColorAdjustType`
  - mapped: every member

- `System.Drawing.Imaging.ColorChannelFlag` → `Hawkynt.NativeForms.WinForms.Drawing.ColorChannelFlag`: Named only; SetOutputChannel has no counterpart.
  - mapped: every member

- `System.Drawing.Imaging.Metafile` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.MetafileHeader` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.MetaHeader` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.WmfPlaceableFileHeader` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.EmfType` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.EmfPlusRecordType` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.MetafileFrameUnit` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.PlayRecordCallback` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.CachedBitmap` → unsupported: GDI device-context state and device-dependent cached bitmaps have no counterpart: each backend owns its drawing state.

- `System.Drawing.IconConverter` → `Hawkynt.NativeForms.WinForms.Drawing.IconConverter`: An icon to and from the bytes of an icon file; `TypeDescriptor.GetConverter(typeof(Icon))` becomes `new IconConverter()`.
  - mapped: every member

- `System.Drawing.ImageConverter` → `Hawkynt.NativeForms.WinForms.Drawing.ImageConverter`: An image to and from the bytes of its file, also of a picture Access stored; `TypeDescriptor.GetConverter(typeof(Image))` becomes `new ImageConverter()`.
  - mapped: every member

- `System.Drawing.ImageFormatConverter` → `Hawkynt.NativeForms.WinForms.Drawing.ImageFormatConverter`: A format to and from its name.
  - mapped: every member

- `System.Drawing.Graphics.EnumerateMetafileProc` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.MetafileType` → unsupported: Metafiles (EMF, WMF) are recordings of Windows GDI calls; NativeForms draws through each platform's own graphics and plays none back.

- `System.Drawing.Imaging.ColorPalette` → `Hawkynt.NativeForms.WinForms.Drawing.ColorPalette`: The colours of an indexed image: GDI+'s fixed palettes by PaletteType, own colours, and CreateOptimalPalette with GDI+'s median cut.
  - mapped: every member

- `System.Drawing.Imaging.PaletteFlags` → `Hawkynt.NativeForms.WinForms.Drawing.PaletteFlags`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.ColorMode` → `Hawkynt.NativeForms.WinForms.Drawing.ColorMode`: GDI+'s values, which no member takes.
  - mapped: every member

- `System.Drawing.Imaging.PaletteType` → `Hawkynt.NativeForms.WinForms.Drawing.PaletteType`: GDI+'s values.
  - mapped: every member

- `System.Drawing.Imaging.DitherType` → `Hawkynt.NativeForms.WinForms.Drawing.DitherType`: GDI+'s values; every dither gives GDI+'s own pixels.
  - mapped: every member

- `System.Drawing.ToolboxBitmapAttribute` → unsupported: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

- `System.Drawing.BitmapSuffixInSameAssemblyAttribute` → unsupported: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

- `System.Drawing.BitmapSuffixInSatelliteAssemblyAttribute` → unsupported: A Visual Studio designer adornment or toolbox picture; the NativeForms designer draws its own.

- `System.Drawing.Graphics.DrawImageAbort` → `Hawkynt.NativeForms.WinForms.Drawing.DrawImageAbort`: Asked once, before an image is drawn.
  - mapped: every member

- `System.Drawing.Image.GetThumbnailImageAbort` → `Hawkynt.NativeForms.WinForms.Drawing.GetThumbnailImageAbort`: Never called, as in GDI+.
  - mapped: every member

- `System.Drawing.Image` → `Hawkynt.NativeForms.Drawing.IImage`: The toolkit's image through the WinForms mapping's image conversion. The package loads one (FromFile, FromStream: decoded in-house, an animated GIF or ANI as an AnimatedImage) and copies it (Clone), and reads its Size, Tag and resolution (96 DPI); writes it (Save: PNG, JPEG, BMP, GIF, TIFF or an icon, encoded in-house, with an encoder's settings, and SaveAdd for further frames); reads and sets its property items; gives its frames, the selected one being drawn; a member IImage lacks fails the compiler check, and a drawing method using one is kept whole.
  - mapped: every member but those below
  - unsupported:
    - `FromHbitmap`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

- `System.Drawing.Bitmap` → `Hawkynt.NativeForms.Drawing.IImage`: The toolkit's image through the WinForms mapping's image conversion; `new Bitmap(width, height)` in drawing code and `new Bitmap(image[, size])` become the package's opaque off-screen `Bitmaps.Create`, `new Bitmap(file, stream or resource)` the loaded image (`Bitmaps.FromFile`, `FromStream`, `FromResource`), a bitmap over the caller's pixels an off-screen one that takes them up when it is drawn or read (`Bitmaps.Refresh` for a control that shows it). GetPixel reads any image; SetPixel and LockBits for writing work on an off-screen bitmap, as a loaded image never changes; RotateFlip, MakeTransparent, ApplyEffect, ConvertFormat and setting Palette assign the changed copy the package makes. A member IImage lacks fails the compiler check, and a drawing method using one is kept whole.
  - mapped: every member but those below
  - unsupported:
    - `GetHbitmap`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `GetHicon`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `FromHicon`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `FromResource`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

- `System.Drawing.Icon` → `Hawkynt.NativeForms.Drawing.IImage`: The toolkit's image through the WinForms mapping's image conversion; Icon.ExtractAssociatedIcon is IImage.ExtractAssociatedIcon, the platform's file icon; `new Icon(file, stream or icon[, size])` or a resource becomes the package's `Icons`, ToBitmap a copy that keeps the transparency, Save an icon file. A member IImage lacks (ExtractIcon) fails the compiler check, and a drawing method using one is kept whole.
  - mapped: every member but those below
  - unsupported:
    - `ExtractIcon`: Icons inside executables and DLLs are Win32 resources; IImage.ExtractAssociatedIcon gives a file's own icon on every platform.
    - `FromHandle`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `Handle`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

### Transforms

- `System.Drawing.GraphicsUnit` → `Hawkynt.NativeForms.WinForms.Drawing.GraphicsUnit`
  - mapped: every member

- `System.Drawing.Drawing2D.Matrix` → `Hawkynt.NativeForms.WinForms.Drawing.Matrix`: Row-vector convention and MatrixOrder as in GDI+.
  - mapped: `Elements`, `OffsetX`, `OffsetY`, `IsIdentity`, `IsInvertible`, `Reset`, `Translate`, `Scale`, `Rotate`, `RotateAt`, `Shear`, `Multiply`, `Invert`, `TransformPoints`, `TransformVectors`, `Clone`, `Dispose`, `MatrixElements`, `VectorTransformPoints`

- `System.Drawing.Drawing2D.MatrixOrder` → `Hawkynt.NativeForms.WinForms.Drawing.MatrixOrder`
  - mapped: every member

- `System.Drawing.Drawing2D.CoordinateSpace` → `Hawkynt.NativeForms.WinForms.Drawing.CoordinateSpace`: World before the world transform, page and device after it: drawing is in pixels, so page and device are the same.
  - mapped: every member

### Clipping

- `System.Drawing.Drawing2D.CombineMode` → `Hawkynt.NativeForms.WinForms.Drawing.CombineMode`: Union and Xor clip to the box around both; Exclude keeps the current clip.
  - mapped: every member

- `System.Drawing.Region` → `Hawkynt.NativeForms.WinForms.Drawing.Region`: A set of disjoint rectangles, combined exactly; a region from a path is the box around it. Clipping to one clips to its bounds less the gaps between its rectangles; filling it fills each. RegionData is GDI+'s, byte for byte, with the shapes it was made of.
  - mapped: `Intersect`, `Union`, `Translate`, `MakeEmpty`, `MakeInfinite`, `GetBounds`, `IsEmpty`, `IsInfinite`, `IsVisible`, `Clone`, `Dispose`, `Complement`, `Exclude`, `Xor`, `Transform`, `GetRegionScans`, `GetRegionData`, `Equals`
  - unsupported:
    - `FromHrgn`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `GetHrgn`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.
    - `ReleaseHrgn`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

- `System.Drawing.Drawing2D.RegionData` → `Hawkynt.NativeForms.WinForms.Drawing.RegionData`: GDI+'s bytes; damaged ones are refused with its ExternalException.
  - mapped: every member

### Paths

- `System.Drawing.Drawing2D.FillMode` → `Hawkynt.NativeForms.Drawing.FillMode`: The toolkit's own fill rules (IGraphics.FillPath).
  - mapped: every member

- `System.Drawing.Drawing2D.PathPointType` → `Hawkynt.NativeForms.WinForms.Drawing.PathPointType`: GDI+'s values; a path keeps its curves and markers.
  - mapped: every member

- `System.Drawing.Drawing2D.PathData` → `Hawkynt.NativeForms.WinForms.Drawing.PathData`
  - mapped: every member

- `System.Drawing.Drawing2D.GraphicsPath` → `Hawkynt.NativeForms.WinForms.Drawing.GraphicsPath`: Points, types, flattening, outlines and warps as GDI+ makes them; a fill covers every figure as one shape by FillMode, so an inner figure is a hole by default.
  - mapped: `AddArc`, `AddBezier`, `AddBeziers`, `AddClosedCurve`, `AddCurve`, `AddEllipse`, `AddLine`, `AddLines`, `AddPath`, `AddPie`, `AddPolygon`, `AddRectangle`, `AddRectangles`, `AddRoundedRectangle`, `CloseAllFigures`, `CloseFigure`, `StartFigure`, `Reset`, `FillMode`, `Flatten`, `GetBounds`, `GetLastPoint`, `IsVisible`, `PathPoints`, `PointCount`, `Transform`, `Clone`, `Dispose`, `AddString`, `ClearMarkers`, `SetMarkers`, `GetPathPoints`, `GetPathTypes`, `PathTypes`, `PathData`, `IsOutlineVisible`, `Reverse`, `Warp`, `Widen`

- `System.Drawing.Drawing2D.GraphicsPathIterator` → `Hawkynt.NativeForms.WinForms.Drawing.GraphicsPathIterator`
  - mapped: every member

- `System.Drawing.Drawing2D.WarpMode` → `Hawkynt.NativeForms.WinForms.Drawing.WarpMode`
  - mapped: every member

### Gradients

- `System.Drawing.Drawing2D.LinearGradientBrush` → `Hawkynt.NativeForms.WinForms.Drawing.LinearGradientBrush`: A rectangle is filled with IGraphics.FillGradient along the axis nearer the brush's angle; other shapes in the middle colour. Shaped by a blend, made of several colours, transformed or mirrored, the gradient is computed into device pixels at the brush's angle, through its transform, tiled beyond its rectangle, and fills every shape through a PixelPattern.
  - mapped: `LinearColors`, `Rectangle`, `GammaCorrection`, `Clone`, `Blend`, `InterpolationColors`, `SetBlendTriangularShape`, `SetSigmaBellShape`, `WrapMode`
  - mapped (transforms): `Transform`, `MultiplyTransform`, `ResetTransform`, `RotateTransform`, `ScaleTransform`, `TranslateTransform`

- `System.Drawing.Drawing2D.LinearGradientMode` → `Hawkynt.NativeForms.WinForms.Drawing.LinearGradientMode`: The diagonal modes are drawn along the nearer axis.
  - mapped: every member

- `System.Drawing.Drawing2D.PathGradientBrush` → `Hawkynt.NativeForms.WinForms.Drawing.PathGradientBrush`: Computed into pixels over the brush's box for each fill (a fan of triangles from the centre to each boundary edge) and filled through IGraphics.FillPath with a PixelPattern; FocusScales grows the centre by the mean of its two scales.
  - mapped: `CenterColor`, `CenterPoint`, `SurroundColors`, `Rectangle`, `Blend`, `InterpolationColors`, `FocusScales`, `WrapMode`, `SetBlendTriangularShape`, `SetSigmaBellShape`, `Clone`
  - mapped (transforms): `Transform`, `MultiplyTransform`, `ResetTransform`, `RotateTransform`, `ScaleTransform`, `TranslateTransform`

- `System.Drawing.Drawing2D.Blend` → `Hawkynt.NativeForms.WinForms.Drawing.Blend`: Shapes a PathGradientBrush; a LinearGradientBrush still blends two colours linearly.
  - mapped: every member

- `System.Drawing.Drawing2D.ColorBlend` → `Hawkynt.NativeForms.WinForms.Drawing.ColorBlend`: Colours a PathGradientBrush; a LinearGradientBrush still blends two colours linearly.
  - mapped: every member

- `System.Drawing.Drawing2D.WrapMode` → `Hawkynt.NativeForms.WinForms.Drawing.WrapMode`: Honoured by TextureBrush and PathGradientBrush; a LinearGradientBrush is clamped.
  - mapped: every member

### Hatches

- `System.Drawing.Drawing2D.HatchBrush` → `Hawkynt.NativeForms.WinForms.Drawing.HatchBrush`: GDI+'s 8 × 8 patterns (the diagonals anti-aliased), repeated from Graphics.RenderingOrigin in device pixels through IGraphics.FillPath with a PixelPattern.
  - mapped: `HatchStyle`, `ForegroundColor`, `BackgroundColor`, `Clone`

- `System.Drawing.Drawing2D.HatchStyle` → `Hawkynt.NativeForms.WinForms.Drawing.HatchStyle`: All 53 styles, with GDI+'s values.
  - mapped: every member

- `System.Drawing.TextureBrush` → `Hawkynt.NativeForms.WinForms.Drawing.TextureBrush`: The image's pixels (IImage.TryCopyPixels), or a part of them, placed by the brush's transform and the world transform and repeated by its WrapMode through IGraphics.FillPath with a PixelPattern.
  - mapped: `Image`, `WrapMode`, `Clone`
  - mapped (transforms): `Transform`, `MultiplyTransform`, `ResetTransform`, `RotateTransform`, `ScaleTransform`, `TranslateTransform`

### Compositing

- `System.Drawing.Text.TextRenderingHint` → `Hawkynt.NativeForms.WinForms.Drawing.TextRenderingHint`: Kept; every platform has one text renderer.
  - mapped: every member

- `System.Drawing.Drawing2D.SmoothingMode` → `Hawkynt.NativeForms.WinForms.Drawing.SmoothingMode`: Kept; it changes nothing.
  - mapped: every member

- `System.Drawing.Drawing2D.InterpolationMode` → `Hawkynt.NativeForms.WinForms.Drawing.InterpolationMode`: NearestNeighbor draws images crisp; every other value is kept and changes nothing.
  - mapped: every member

- `System.Drawing.Drawing2D.CompositingQuality` → `Hawkynt.NativeForms.WinForms.Drawing.CompositingQuality`: Kept; it changes nothing.
  - mapped: every member

- `System.Drawing.Drawing2D.CompositingMode` → `Hawkynt.NativeForms.WinForms.Drawing.CompositingMode`: Kept; it changes nothing.
  - mapped: every member

- `System.Drawing.Drawing2D.PixelOffsetMode` → `Hawkynt.NativeForms.WinForms.Drawing.PixelOffsetMode`: Kept; it changes nothing.
  - mapped: every member

- `System.Drawing.Drawing2D.QualityMode` → `Hawkynt.NativeForms.WinForms.Drawing.QualityMode`
  - mapped: every member

### Pens and brushes

- `System.Drawing.Pen` → `Hawkynt.NativeForms.WinForms.Drawing.Pen`: Holds no native resource; `using` blocks and Dispose stay and do nothing. A DashPattern (DashStyle.Custom) is cut into solid dashes in multiples of the width, from DashOffset, the phase running on across corners; dashes end flat. A pen transform scales the stroke width by its area; Alignment and MiterLimit are kept, strokes centred; GraphicsPath.Widen honours both. Anchors, custom caps and the lines of a CompoundArray are drawn as filled outlines.
  - mapped: `Color`, `Width`, `Brush`, `DashStyle`, `StartCap`, `EndCap`, `LineJoin`, `SetLineCap`, `Clone`, `Dispose`, `Alignment`, `CompoundArray`, `CustomEndCap`, `CustomStartCap`, `DashPattern`, `DashOffset`, `DashCap`, `MiterLimit`, `PenType`
  - mapped (transforms): `Transform`, `MultiplyTransform`, `ResetTransform`, `RotateTransform`, `ScaleTransform`, `TranslateTransform`

- `System.Drawing.Brush` → `Hawkynt.NativeForms.WinForms.Drawing.Brush`: Holds no native resource.
  - mapped: `Clone`, `Dispose`

- `System.Drawing.SolidBrush` → `Hawkynt.NativeForms.WinForms.Drawing.SolidBrush`
  - mapped: `Color`, `Clone`

- `System.Drawing.Brushes` → `Hawkynt.NativeForms.WinForms.Drawing.Brushes`: One shared, unchangeable instance per named colour.
  - mapped: every member

- `System.Drawing.Pens` → `Hawkynt.NativeForms.WinForms.Drawing.Pens`: One shared, unchangeable instance per named colour.
  - mapped: every member

- `System.Drawing.SystemBrushes` → `Hawkynt.NativeForms.WinForms.Drawing.SystemBrushes`: In the colour the NativeForms theme gives the system colour now.
  - mapped: every member

- `System.Drawing.SystemPens` → `Hawkynt.NativeForms.WinForms.Drawing.SystemPens`: In the colour the NativeForms theme gives the system colour now.
  - mapped: every member

- `System.Drawing.SystemColors` → `Hawkynt.NativeForms.WinForms.Drawing.SystemColors`: In code-behind, read from the NativeForms theme (application theme, else the desktop's); colours the theme has no role for keep System.Drawing's value. `UseAlternativeColorSet` gives .NET's dark set whatever the theme is. Designer files keep System.Drawing.SystemColors.
  - mapped: every member

- `System.Drawing.Drawing2D.LineCap` → `Hawkynt.NativeForms.WinForms.Drawing.LineCap`: The anchors are drawn, and every cap is in the outline GraphicsPath.Widen makes; a plain line ends as the backend draws it.
  - mapped: every member

- `System.Drawing.Drawing2D.LineJoin` → `Hawkynt.NativeForms.WinForms.Drawing.LineJoin`: Every join is in the outline GraphicsPath.Widen makes; a plain line joins as the backend draws it.
  - mapped: every member

- `System.Drawing.Drawing2D.DashStyle` → `Hawkynt.NativeForms.Drawing.DashStyle`: The toolkit's own dash styles; Custom is the package pen's DashPattern, which the package cuts into dashes itself.
  - mapped: every member

- `System.Drawing.Drawing2D.CustomLineCap` → `Hawkynt.NativeForms.WinForms.Drawing.CustomLineCap`: The figure is drawn and widened as GDI+ does: a cap with both figures shows the stroked one, and the line under a cap ends flat.
  - mapped: every member

- `System.Drawing.Drawing2D.AdjustableArrowCap` → `Hawkynt.NativeForms.WinForms.Drawing.AdjustableArrowCap`
  - mapped: every member

- `System.Drawing.Drawing2D.PenAlignment` → `Hawkynt.NativeForms.WinForms.Drawing.PenAlignment`: GDI+'s values; drawn strokes are centred, GraphicsPath.Widen honours Inset.
  - mapped: every member

- `System.Drawing.Drawing2D.PenType` → `Hawkynt.NativeForms.WinForms.Drawing.PenType`: GDI+'s values; the kind of brush the pen was made from.
  - mapped: every member

- `System.Drawing.Drawing2D.DashCap` → `Hawkynt.NativeForms.WinForms.Drawing.DashCap`: In the outline GraphicsPath.Widen makes; drawn dashes end flat.
  - mapped: every member

### State

- `System.Drawing.Drawing2D.GraphicsState` → `Hawkynt.NativeForms.WinForms.Drawing.GraphicsState`
  - mapped: every member

- `System.Drawing.Drawing2D.GraphicsContainer` → `Hawkynt.NativeForms.WinForms.Drawing.GraphicsContainer`
  - mapped: every member

- `System.Drawing.Drawing2D.FlushIntention` → `Hawkynt.NativeForms.WinForms.Drawing.FlushIntention`: Every call is drawn at once, so there is nothing to flush.
  - mapped: every member

- `System.Drawing.BufferedGraphics` → `Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphics`: An off-screen bitmap of the allocated rectangle, drawn in the target's coordinates and rendered onto the target; every NativeForms surface is double-buffered already.
  - mapped: `Graphics`, `Render`, `Dispose`

- `System.Drawing.BufferedGraphicsContext` → `Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphicsContext`: Allocates a buffer per call; MaximumBuffer is kept and Invalidate does nothing, as no buffer is shared.
  - mapped: `Allocate`, `MaximumBuffer`, `Invalidate`, `Dispose`

- `System.Drawing.BufferedGraphicsManager` → `Hawkynt.NativeForms.WinForms.Drawing.BufferedGraphicsManager`
  - mapped: `Current`

- `System.Drawing.CopyPixelOperation` → unsupported: Drawing on or capturing the screen outside the application's windows has no counterpart: Wayland and macOS let an application draw only in its own windows.

- `System.Drawing.IDeviceContext` → unsupported: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

### Visual styles

- `System.Windows.Forms.VisualStyles.VisualStyleElement` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleElement`: WinForms' element catalogue with its uxtheme class names and part and state numbers, every nested class included; CreateElement makes any other.
  - mapped: every member

- `System.Windows.Forms.VisualStyles.VisualStyleRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleRenderer`: The common control classes (button, edit, combo box, scroll bar, spin, header, tree, progress, track bar, tab) draw as the toolkit's theme parts, which the platform's visual style paints where the surface has one; window captions and frames, task-dialog panels, bars and menus are painted from the theme's colours, as are text, fonts, sizes and margins.
  - mapped: `Class`, `DrawBackground`, `DrawEdge`, `DrawImage`, `DrawParentBackground`, `DrawText`, `GetBackgroundContentRectangle`, `GetBackgroundExtent`, `GetBackgroundRegion`, `GetBoolean`, `GetColor`, `GetEnumValue`, `GetFilename`, `GetFont`, `GetInteger`, `GetMargins`, `GetPartSize`, `GetPoint`, `GetString`, `GetTextExtent`, `GetTextMetrics`, `HitTestBackground`, `IsBackgroundPartiallyTransparent`, `IsElementDefined`, `IsSupported`, `LastHResult`, `Part`, `SetParameters`, `State`
  - unsupported:
    - `Handle`: A Win32 GDI handle (HDC, HFONT, LOGFONT, HBITMAP, HICON, HRGN, HBRUSH, HPALETTE) has no counterpart: each backend owns its native objects.

- `System.Windows.Forms.VisualStyles.VisualStyleInformation` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleInformation`: Styles are always supported and on; the colours come from the theme, the descriptive texts of a Windows .msstyles file are empty.
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TextMetrics` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetrics`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.BooleanProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BooleanProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ColorProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ColorProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.EnumProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EnumProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.FilenameProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FilenameProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.FontProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FontProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.IntegerProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.IntegerProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.MarginProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.MarginProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.PointProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.PointProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.StringProperty` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.StringProperty`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.BackgroundType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BackgroundType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.BorderType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.BorderType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ContentAlignment` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ContentAlignment`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.EdgeEffects` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EdgeEffects`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.Edges` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.Edges`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.EdgeStyle` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.EdgeStyle`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.FillType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.FillType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.GlyphFontSizingType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GlyphFontSizingType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.GlyphType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GlyphType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.HitTestCode` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HitTestCode`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.HitTestOptions` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HitTestOptions`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.HorizontalAlign` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.HorizontalAlign`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.IconEffect` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.IconEffect`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ImageOrientation` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ImageOrientation`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ImageSelectType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ImageSelectType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.OffsetType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.OffsetType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.SizingType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.SizingType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TextShadowType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextShadowType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ThemeSizeType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ThemeSizeType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TrueSizeScalingType` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TrueSizeScalingType`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.VerticalAlignment` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VerticalAlignment`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TextMetricsCharacterSet` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetricsCharacterSet`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TextMetricsPitchAndFamilyValues` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextMetricsPitchAndFamilyValues`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ToolBarState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ToolBarState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.VisualStyleState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.VisualStyleState`
  - mapped: every member

- `System.Windows.Forms.ButtonRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.ButtonRenderer`
  - mapped: every member

- `System.Windows.Forms.CheckBoxRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.CheckBoxRenderer`
  - mapped: every member

- `System.Windows.Forms.RadioButtonRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.RadioButtonRenderer`
  - mapped: every member

- `System.Windows.Forms.GroupBoxRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.GroupBoxRenderer`
  - mapped: every member

- `System.Windows.Forms.TextBoxRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.TextBoxRenderer`
  - mapped: every member

- `System.Windows.Forms.ComboBoxRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.ComboBoxRenderer`
  - mapped: every member

- `System.Windows.Forms.ProgressBarRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.ProgressBarRenderer`
  - mapped: every member

- `System.Windows.Forms.ScrollBarRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.ScrollBarRenderer`
  - mapped: every member

- `System.Windows.Forms.TabRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.TabRenderer`
  - mapped: every member

- `System.Windows.Forms.TrackBarRenderer` → `Hawkynt.NativeForms.WinForms.Drawing.TrackBarRenderer`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.PushButtonState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.PushButtonState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.CheckBoxState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.CheckBoxState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.RadioButtonState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.RadioButtonState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.GroupBoxState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.GroupBoxState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TextBoxState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TextBoxState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ComboBoxState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ComboBoxState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ScrollBarArrowButtonState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarArrowButtonState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ScrollBarState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.ScrollBarSizeBoxState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.ScrollBarSizeBoxState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TabItemState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TabItemState`
  - mapped: every member

- `System.Windows.Forms.VisualStyles.TrackBarThumbState` → `Hawkynt.NativeForms.WinForms.Drawing.VisualStyles.TrackBarThumbState`
  - mapped: every member
