# Import corpus: mapping coverage

<!-- Generated from tests/import-corpus/baselines and WinFormsMapping by WinFormsMappingTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a baseline or the table. -->

Which rows of the [WinForms mapping](winforms-import.md) the pinned
[import corpus](designer.md#repeating-the-sample-conversions) exercises (#478). A type counts as
tested when the original designer code of a corpus form creates it; a member counts when a converted
corpus form sets or subscribes it. Each member is counted for the type that declares it, so `Font` set on
a `Label` counts for `Control`. Members set only in code-behind are not counted.

57 samples, 443 converted forms and user controls; 67 of
171 mapped designable types are used, 104 are untested.

## Types

| WinForms type | NativeForms type | Corpus forms | Mapped own members used |
|---|---|---:|---|
| `System.Drawing.Printing.PrintDocument` | `Printing.PrintDocument` | 1 | 2 of 6 |
| `System.Windows.Forms.BindingNavigator` | `BindingNavigator` | 0 | 0 of 11 |
| `System.Windows.Forms.BindingSource` | `BindingSource` | 1 | 1 of 14 |
| `System.Windows.Forms.Button` | `Button` | 42 | 2 of 2 |
| `System.Windows.Forms.ButtonBase` (base) | `ButtonBase` | 0 | 6 of 18 |
| `System.Windows.Forms.CheckBox` | `CheckBox` | 10 | 7 of 9 |
| `System.Windows.Forms.CheckedListBox` | `CheckedListBox` | 2 | 1 of 3 |
| `System.Windows.Forms.ColorDialog` | `ColorDialog` | 0 | 1 of 6 |
| `System.Windows.Forms.ColumnHeader` | `ColumnHeader` | 1 | 2 of 7 |
| `System.Windows.Forms.ComboBox` | `ComboBox` | 13 | 8 of 20 |
| `System.Windows.Forms.CommonDialog` (base) | `CommonDialog` | 0 | 0 of 2 |
| `System.Windows.Forms.ContextMenu` | `ContextMenuStrip` | 0 | 0 of 3 |
| `System.Windows.Forms.ContextMenuStrip` | `ContextMenuStrip` | 6 | – |
| `System.Windows.Forms.Control` (base) | `Control` | 0 | 48 of 92 |
| `System.Windows.Forms.DataGrid` | `DataGridView` | 0 | 0 of 40 |
| `System.Windows.Forms.DataGridBoolColumn` | `DataGridViewColumn` | 0 | 0 of 3 |
| `System.Windows.Forms.DataGridColumnStyle` (base) | `DataGridViewColumn` | 0 | 0 of 11 |
| `System.Windows.Forms.DataGridTableStyle` | `DataGridView` | 0 | 0 of 31 |
| `System.Windows.Forms.DataGridTextBoxColumn` | `DataGridViewColumn` | 0 | 0 of 2 |
| `System.Windows.Forms.DataGridView` | `DataGridView` | 11 | 18 of 162 |
| `System.Windows.Forms.DataGridViewButtonColumn` | `DataGridViewColumn` | 1 | 0 of 2 |
| `System.Windows.Forms.DataGridViewCell` | `DataGridViewCell` | 0 | 0 of 14 |
| `System.Windows.Forms.DataGridViewCellCollection` | `DataGridViewCellCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.DataGridViewCellStyle` | `DataGridViewCellStyle` | 0 | 0 of 13 |
| `System.Windows.Forms.DataGridViewCheckBoxColumn` | `DataGridViewColumn` | 2 | 0 of 4 |
| `System.Windows.Forms.DataGridViewColumn` | `DataGridViewColumn` | 0 | 9 of 19 |
| `System.Windows.Forms.DataGridViewColumnCollection` | `DataGridViewColumnCollection` | 0 | 0 of 2 |
| `System.Windows.Forms.DataGridViewColumnHeaderCell` | `DataGridViewColumnHeaderCell` | 0 | 0 of 4 |
| `System.Windows.Forms.DataGridViewComboBoxColumn` | `DataGridViewColumn` | 3 | 0 of 10 |
| `System.Windows.Forms.DataGridViewComboBoxEditingControl` | `DataGridViewComboBoxEditingControl` | 0 | 0 of 4 |
| `System.Windows.Forms.DataGridViewImageColumn` | `DataGridViewColumn` | 3 | 0 of 4 |
| `System.Windows.Forms.DataGridViewLinkColumn` | `DataGridViewColumn` | 0 | 0 of 2 |
| `System.Windows.Forms.DataGridViewRow` | `DataGridViewRow` | 0 | 0 of 12 |
| `System.Windows.Forms.DataGridViewRowCollection` | `DataGridViewRowCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.DataGridViewRowHeaderCell` | `DataGridViewRowHeaderCell` | 0 | 0 of 5 |
| `System.Windows.Forms.DataGridViewSelectedCellCollection` | `DataGridViewSelectedCellCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.DataGridViewSelectedColumnCollection` | `DataGridViewSelectedColumnCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.DataGridViewSelectedRowCollection` | `DataGridViewSelectedRowCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.DataGridViewTextBoxColumn` | `DataGridViewColumn` | 4 | 0 of 2 |
| `System.Windows.Forms.DataGridViewTextBoxEditingControl` | `DataGridViewTextBoxEditingControl` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.Annotation` (base) | `Hawkynt.NativeForms.Charting.ChartAnnotation` | 0 | 0 of 39 |
| `System.Windows.Forms.DataVisualization.Charting.AnnotationGroup` | `Hawkynt.NativeForms.Charting.ChartAnnotationGroup` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.AnnotationPathPoint` | `Hawkynt.NativeForms.Charting.AnnotationPathPoint` | 0 | 0 of 2 |
| `System.Windows.Forms.DataVisualization.Charting.AnnotationPositionChangingEventArgs` | `Hawkynt.NativeForms.Charting.ChartAnnotationPositionChangingEventArgs` | 0 | 0 of 9 |
| `System.Windows.Forms.DataVisualization.Charting.ArrowAnnotation` | `Hawkynt.NativeForms.Charting.ArrowAnnotation` | 0 | 0 of 2 |
| `System.Windows.Forms.DataVisualization.Charting.Axis` | `Hawkynt.NativeForms.Charting.ChartAxis` | 0 | 0 of 43 |
| `System.Windows.Forms.DataVisualization.Charting.AxisScaleBreakStyle` | `Hawkynt.NativeForms.Charting.ChartScaleBreakStyle` | 0 | 0 of 9 |
| `System.Windows.Forms.DataVisualization.Charting.AxisScaleView` | `Hawkynt.NativeForms.Charting.ChartScaleView` | 0 | 0 of 13 |
| `System.Windows.Forms.DataVisualization.Charting.AxisScrollBar` | `Hawkynt.NativeForms.Charting.ChartScrollBar` | 0 | 0 of 10 |
| `System.Windows.Forms.DataVisualization.Charting.Border3DAnnotation` | `Hawkynt.NativeForms.Charting.Border3DAnnotation` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.BorderSkin` | `Hawkynt.NativeForms.Charting.ChartBorderSkin` | 0 | 0 of 12 |
| `System.Windows.Forms.DataVisualization.Charting.CalloutAnnotation` | `Hawkynt.NativeForms.Charting.CalloutAnnotation` | 0 | 0 of 2 |
| `System.Windows.Forms.DataVisualization.Charting.Chart` | `Hawkynt.NativeForms.Charting.Chart` | 1 | 16 of 35 |
| `System.Windows.Forms.DataVisualization.Charting.ChartArea` | `Hawkynt.NativeForms.Charting.ChartArea` | 0 | 0 of 28 |
| `System.Windows.Forms.DataVisualization.Charting.ChartArea3DStyle` | `Hawkynt.NativeForms.Charting.ChartArea3DStyle` | 0 | 0 of 10 |
| `System.Windows.Forms.DataVisualization.Charting.ChartElement` (base) | `Hawkynt.NativeForms.Charting.ChartElement` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.ChartGraphics` | `Hawkynt.NativeForms.Charting.ChartGraphics` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.ChartNamedElement` (base) | `Hawkynt.NativeForms.Charting.ChartNamedElement` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.ChartPaintEventArgs` | `Hawkynt.NativeForms.Charting.ChartPaintEventArgs` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.ChartSerializer` | `Hawkynt.NativeForms.Charting.ChartSerializer` | 0 | 0 of 6 |
| `System.Windows.Forms.DataVisualization.Charting.Cursor` | `Hawkynt.NativeForms.Charting.ChartCursor` | 0 | 0 of 15 |
| `System.Windows.Forms.DataVisualization.Charting.CursorEventArgs` | `Hawkynt.NativeForms.Charting.ChartCursorEventArgs` | 0 | 0 of 5 |
| `System.Windows.Forms.DataVisualization.Charting.CustomLabel` | `Hawkynt.NativeForms.Charting.ChartCustomLabel` | 0 | 0 of 9 |
| `System.Windows.Forms.DataVisualization.Charting.DataManipulator` | `Hawkynt.NativeForms.Charting.ChartDataManipulator` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.DataPoint` | `Hawkynt.NativeForms.Charting.ChartPoint` | 0 | 0 of 39 |
| `System.Windows.Forms.DataVisualization.Charting.DataPointComparer` | `Hawkynt.NativeForms.Charting.ChartPointComparer` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.ElementPosition` | `Hawkynt.NativeForms.Charting.ChartElementPosition` | 0 | 0 of 8 |
| `System.Windows.Forms.DataVisualization.Charting.EllipseAnnotation` | `Hawkynt.NativeForms.Charting.EllipseAnnotation` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.Grid` | `Hawkynt.NativeForms.Charting.ChartGrid` | 0 | 0 of 8 |
| `System.Windows.Forms.DataVisualization.Charting.HitTestResult` | `Hawkynt.NativeForms.Charting.ChartHitTestResult` | 0 | 0 of 6 |
| `System.Windows.Forms.DataVisualization.Charting.HorizontalLineAnnotation` | `Hawkynt.NativeForms.Charting.HorizontalLineAnnotation` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.IDataPointFilter` | `Hawkynt.NativeForms.Charting.IChartPointFilter` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.ImageAnnotation` | `Hawkynt.NativeForms.Charting.ImageAnnotation` | 0 | 0 of 3 |
| `System.Windows.Forms.DataVisualization.Charting.LabelStyle` | `Hawkynt.NativeForms.Charting.ChartLabelStyle` | 0 | 0 of 11 |
| `System.Windows.Forms.DataVisualization.Charting.Legend` | `Hawkynt.NativeForms.Charting.ChartLegend` | 0 | 0 of 43 |
| `System.Windows.Forms.DataVisualization.Charting.LegendCell` | `Hawkynt.NativeForms.Charting.LegendCell` | 0 | 0 of 13 |
| `System.Windows.Forms.DataVisualization.Charting.LegendCellColumn` | `Hawkynt.NativeForms.Charting.LegendCellColumn` | 0 | 0 of 16 |
| `System.Windows.Forms.DataVisualization.Charting.LegendItem` | `Hawkynt.NativeForms.Charting.LegendItem` | 0 | 0 of 20 |
| `System.Windows.Forms.DataVisualization.Charting.LineAnnotation` | `Hawkynt.NativeForms.Charting.LineAnnotation` | 0 | 0 of 3 |
| `System.Windows.Forms.DataVisualization.Charting.Margins` | `Hawkynt.NativeForms.Charting.LegendMargins` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.NamedImage` | `Hawkynt.NativeForms.Charting.NamedImage` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.Point3D` | `Hawkynt.NativeForms.Charting.ChartPoint3D` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.PolygonAnnotation` | `Hawkynt.NativeForms.Charting.PolygonAnnotation` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.PolylineAnnotation` | `Hawkynt.NativeForms.Charting.PolylineAnnotation` | 0 | 0 of 6 |
| `System.Windows.Forms.DataVisualization.Charting.PrintingManager` | `Hawkynt.NativeForms.Charting.ChartPrinting` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.RectangleAnnotation` | `Hawkynt.NativeForms.Charting.RectangleAnnotation` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.ScrollBarEventArgs` | `Hawkynt.NativeForms.Charting.ChartScrollBarEventArgs` | 0 | 0 of 6 |
| `System.Windows.Forms.DataVisualization.Charting.Series` | `Hawkynt.NativeForms.Charting.ChartSeries` | 0 | 0 of 51 |
| `System.Windows.Forms.DataVisualization.Charting.SmartLabelStyle` | `Hawkynt.NativeForms.Charting.ChartSmartLabelStyle` | 0 | 0 of 13 |
| `System.Windows.Forms.DataVisualization.Charting.StatisticFormula` | `Hawkynt.NativeForms.Charting.ChartStatisticFormula` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.StripLine` | `Hawkynt.NativeForms.Charting.ChartStripLine` | 0 | 0 of 24 |
| `System.Windows.Forms.DataVisualization.Charting.TextAnnotation` | `Hawkynt.NativeForms.Charting.TextAnnotation` | 0 | 0 of 1 |
| `System.Windows.Forms.DataVisualization.Charting.TickMark` | `Hawkynt.NativeForms.Charting.ChartTickMark` | 0 | 0 of 2 |
| `System.Windows.Forms.DataVisualization.Charting.Title` | `Hawkynt.NativeForms.Charting.ChartTitle` | 0 | 0 of 25 |
| `System.Windows.Forms.DataVisualization.Charting.ToolTipEventArgs` | `Hawkynt.NativeForms.Charting.ChartToolTipEventArgs` | 0 | 0 of 4 |
| `System.Windows.Forms.DataVisualization.Charting.VerticalLineAnnotation` | `Hawkynt.NativeForms.Charting.VerticalLineAnnotation` | 0 | – |
| `System.Windows.Forms.DataVisualization.Charting.ViewEventArgs` | `Hawkynt.NativeForms.Charting.ChartViewEventArgs` | 0 | 0 of 5 |
| `System.Windows.Forms.DateTimePicker` | `DateTimePicker` | 2 | 3 of 21 |
| `System.Windows.Forms.DomainUpDown` | `DomainUpDown` | 2 | 0 of 3 |
| `System.Windows.Forms.ErrorProvider` | `ErrorProvider` | 1 | 0 of 9 |
| `System.Windows.Forms.FileDialog` (base) | `FileDialog` | 0 | 6 of 20 |
| `System.Windows.Forms.FlatButtonAppearance` | `Hawkynt.NativeForms.WinForms.FlatButtonAppearance` | 0 | 0 of 5 |
| `System.Windows.Forms.FlowLayoutPanel` | `FlowLayoutPanel` | 5 | 1 of 2 |
| `System.Windows.Forms.FolderBrowserDialog` | `FolderBrowserDialog` | 1 | 4 of 12 |
| `System.Windows.Forms.FontDialog` | `FontDialog` | 0 | 1 of 16 |
| `System.Windows.Forms.Form` | `Form` | 237 | 26 of 62 |
| `System.Windows.Forms.GroupBox` | `GroupBox` | 5 | 1 of 5 |
| `System.Windows.Forms.HScrollBar` | `HScrollBar` | 3 | – |
| `System.Windows.Forms.HelpProvider` | `HelpProvider` | 0 | 0 of 2 |
| `System.Windows.Forms.HtmlDocument` | `Hawkynt.NativeForms.WinForms.HtmlDocument` | 0 | 0 of 30 |
| `System.Windows.Forms.HtmlElement` | `Hawkynt.NativeForms.WinForms.HtmlElement` | 0 | 0 of 42 |
| `System.Windows.Forms.HtmlElementCollection` | `Hawkynt.NativeForms.WinForms.HtmlElementCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.HtmlElementErrorEventArgs` | `Hawkynt.NativeForms.WinForms.HtmlElementErrorEventArgs` | 0 | 0 of 4 |
| `System.Windows.Forms.HtmlElementEventArgs` | `Hawkynt.NativeForms.WinForms.HtmlElementEventArgs` | 0 | 0 of 13 |
| `System.Windows.Forms.HtmlHistory` | `Hawkynt.NativeForms.WinForms.HtmlHistory` | 0 | 0 of 1 |
| `System.Windows.Forms.HtmlWindow` | `Hawkynt.NativeForms.WinForms.HtmlWindow` | 0 | 0 of 19 |
| `System.Windows.Forms.HtmlWindowCollection` | `Hawkynt.NativeForms.WinForms.HtmlWindowCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.IWin32Window` | `IWin32Window` | 0 | 0 of 1 |
| `System.Windows.Forms.ImageList` | `ImageList` | 11 | 3 of 5 |
| `System.Windows.Forms.Label` | `Label` | 95 | 8 of 14 |
| `System.Windows.Forms.LinkLabel` | `LinkLabel` | 3 | 5 of 8 |
| `System.Windows.Forms.ListBox` | `ListBox` | 2 | 9 of 15 |
| `System.Windows.Forms.ListControl` (base) | `ListControl` | 0 | 2 of 16 |
| `System.Windows.Forms.ListView` | `ListView` | 3 | 12 of 53 |
| `System.Windows.Forms.MainMenu` | `MenuStrip` | 0 | 0 of 2 |
| `System.Windows.Forms.MaskedTextBox` | `MaskedTextBox` | 3 | 3 of 23 |
| `System.Windows.Forms.MdiClient` | `MdiClient` | 0 | – |
| `System.Windows.Forms.MenuItem` | `ToolStripMenuItem` | 0 | 0 of 22 |
| `System.Windows.Forms.MenuStrip` | `MenuStrip` | 11 | 3 of 5 |
| `System.Windows.Forms.MonthCalendar` | `MonthCalendar` | 1 | 0 of 21 |
| `System.Windows.Forms.NotifyIcon` | `NotifyIcon` | 0 | 0 of 18 |
| `System.Windows.Forms.NumericUpDown` | `NumericUpDown` | 6 | 5 of 8 |
| `System.Windows.Forms.OpenFileDialog` | `OpenFileDialog` | 8 | 1 of 5 |
| `System.Windows.Forms.PageSetupDialog` | `PageSetupDialog` | 0 | 0 of 9 |
| `System.Windows.Forms.Panel` | `Panel` | 14 | 2 of 4 |
| `System.Windows.Forms.PictureBox` | `PictureBox` | 6 | 6 of 10 |
| `System.Windows.Forms.PrintDialog` | `PrintDialog` | 2 | 1 of 9 |
| `System.Windows.Forms.PrintPreviewControl` | `PrintPreviewControl` | 0 | 0 of 7 |
| `System.Windows.Forms.PrintPreviewDialog` | `PrintPreviewDialog` | 1 | 1 of 1 |
| `System.Windows.Forms.ProgressBar` | `ProgressBar` | 2 | 0 of 8 |
| `System.Windows.Forms.PropertyGrid` | `PropertyGrid` | 6 | 5 of 29 |
| `System.Windows.Forms.RadioButton` | `RadioButton` | 4 | 3 of 6 |
| `System.Windows.Forms.RichTextBox` | `RichTextBox` | 5 | 1 of 14 |
| `System.Windows.Forms.SaveFileDialog` | `SaveFileDialog` | 5 | 0 of 4 |
| `System.Windows.Forms.ScrollBar` (base) | `ScrollBar` | 0 | 4 of 7 |
| `System.Windows.Forms.SplitContainer` | `SplitContainer` | 4 | 3 of 13 |
| `System.Windows.Forms.Splitter` | `Splitter` | 6 | 4 of 5 |
| `System.Windows.Forms.SplitterPanel` | `Panel` | 0 | – |
| `System.Windows.Forms.StatusBar` | `StatusStrip` | 0 | 0 of 5 |
| `System.Windows.Forms.StatusBarPanel` | `ToolStripStatusLabel` | 0 | 0 of 11 |
| `System.Windows.Forms.StatusStrip` | `StatusStrip` | 5 | 3 of 4 |
| `System.Windows.Forms.TabControl` | `TabControl` | 3 | 6 of 18 |
| `System.Windows.Forms.TabPage` | `TabPage` | 4 | 1 of 3 |
| `System.Windows.Forms.TableLayoutPanel` | `TableLayoutPanel` | 5 | 4 of 5 |
| `System.Windows.Forms.TextBox` | `TextBox` | 30 | 7 of 11 |
| `System.Windows.Forms.TextBoxBase` (base) | `TextBox` | 0 | 5 of 15 |
| `System.Windows.Forms.ThreadExceptionDialog` | `ThreadExceptionDialog` | 0 | – |
| `System.Windows.Forms.Timer` | `Timer` | 7 | 3 of 4 |
| `System.Windows.Forms.ToolBar` | `ToolStrip` | 0 | 0 of 12 |
| `System.Windows.Forms.ToolBarButton` | `ToolStripButton` | 0 | 0 of 13 |
| `System.Windows.Forms.ToolStrip` | `ToolStrip` | 7 | 14 of 25 |
| `System.Windows.Forms.ToolStripButton` | `ToolStripButton` | 8 | 4 of 5 |
| `System.Windows.Forms.ToolStripComboBox` | `ToolStripComboBox` | 1 | 3 of 16 |
| `System.Windows.Forms.ToolStripContainer` | `ToolStripContainer` | 0 | 0 of 9 |
| `System.Windows.Forms.ToolStripContentPanel` | `ToolStripContentPanel` | 0 | 0 of 4 |
| `System.Windows.Forms.ToolStripControlHost` (base) | `ToolStripControlHost` | 0 | 2 of 8 |
| `System.Windows.Forms.ToolStripDropDown` (base) | `ToolStripDropDown` | 0 | 2 of 15 |
| `System.Windows.Forms.ToolStripDropDownButton` | `ToolStripDropDownButton` | 5 | 0 of 1 |
| `System.Windows.Forms.ToolStripDropDownItem` (base) | `ToolStripDropDownItem` | 0 | 2 of 5 |
| `System.Windows.Forms.ToolStripDropDownMenu` (base) | `ToolStripDropDownMenu` | 0 | 0 of 2 |
| `System.Windows.Forms.ToolStripItem` (base) | `ToolStripItem` | 0 | 22 of 60 |
| `System.Windows.Forms.ToolStripItemCollection` | `ToolStripItemCollection` | 0 | 0 of 1 |
| `System.Windows.Forms.ToolStripLabel` | `ToolStripLabel` | 3 | 1 of 6 |
| `System.Windows.Forms.ToolStripMenuItem` | `ToolStripMenuItem` | 17 | 5 of 8 |
| `System.Windows.Forms.ToolStripPanel` | `ToolStripPanel` | 0 | 0 of 9 |
| `System.Windows.Forms.ToolStripPanelRow` | `ToolStripPanelRow` | 0 | 0 of 7 |
| `System.Windows.Forms.ToolStripProgressBar` | `ToolStripProgressBarItem` | 1 | 0 of 8 |
| `System.Windows.Forms.ToolStripSeparator` | `ToolStripSeparator` | 10 | – |
| `System.Windows.Forms.ToolStripSplitButton` | `ToolStripSplitButton` | 3 | 0 of 4 |
| `System.Windows.Forms.ToolStripStatusLabel` | `ToolStripStatusLabel` | 5 | 1 of 4 |
| `System.Windows.Forms.ToolStripTextBox` | `ToolStripTextBox` | 3 | 1 of 21 |
| `System.Windows.Forms.ToolTip` | `ToolTip` | 4 | 7 of 17 |
| `System.Windows.Forms.TrackBar` | `TrackBar` | 1 | 4 of 14 |
| `System.Windows.Forms.TreeView` | `TreeView` | 3 | 17 of 39 |
| `System.Windows.Forms.UpDownBase` (base) | `UpDownBase` | 0 | 1 of 7 |
| `System.Windows.Forms.UserControl` | `UserControl` | 148 | 2 of 7 |
| `System.Windows.Forms.VScrollBar` | `VScrollBar` | 3 | – |
| `System.Windows.Forms.WebBrowser` | `WebView` | 1 | 0 of 28 |

## Untested types

Mapped designable types no corpus form creates.

- `System.Windows.Forms.BindingNavigator`
- `System.Windows.Forms.ColorDialog`
- `System.Windows.Forms.ContextMenu`
- `System.Windows.Forms.DataGrid`
- `System.Windows.Forms.DataGridBoolColumn`
- `System.Windows.Forms.DataGridTableStyle`
- `System.Windows.Forms.DataGridTextBoxColumn`
- `System.Windows.Forms.DataGridViewCell`
- `System.Windows.Forms.DataGridViewCellCollection`
- `System.Windows.Forms.DataGridViewCellStyle`
- `System.Windows.Forms.DataGridViewColumn`
- `System.Windows.Forms.DataGridViewColumnCollection`
- `System.Windows.Forms.DataGridViewColumnHeaderCell`
- `System.Windows.Forms.DataGridViewComboBoxEditingControl`
- `System.Windows.Forms.DataGridViewLinkColumn`
- `System.Windows.Forms.DataGridViewRow`
- `System.Windows.Forms.DataGridViewRowCollection`
- `System.Windows.Forms.DataGridViewRowHeaderCell`
- `System.Windows.Forms.DataGridViewSelectedCellCollection`
- `System.Windows.Forms.DataGridViewSelectedColumnCollection`
- `System.Windows.Forms.DataGridViewSelectedRowCollection`
- `System.Windows.Forms.DataGridViewTextBoxEditingControl`
- `System.Windows.Forms.DataVisualization.Charting.AnnotationGroup`
- `System.Windows.Forms.DataVisualization.Charting.AnnotationPathPoint`
- `System.Windows.Forms.DataVisualization.Charting.AnnotationPositionChangingEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.ArrowAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.Axis`
- `System.Windows.Forms.DataVisualization.Charting.AxisScaleBreakStyle`
- `System.Windows.Forms.DataVisualization.Charting.AxisScaleView`
- `System.Windows.Forms.DataVisualization.Charting.AxisScrollBar`
- `System.Windows.Forms.DataVisualization.Charting.Border3DAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.BorderSkin`
- `System.Windows.Forms.DataVisualization.Charting.CalloutAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.ChartArea`
- `System.Windows.Forms.DataVisualization.Charting.ChartArea3DStyle`
- `System.Windows.Forms.DataVisualization.Charting.ChartGraphics`
- `System.Windows.Forms.DataVisualization.Charting.ChartPaintEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.ChartSerializer`
- `System.Windows.Forms.DataVisualization.Charting.Cursor`
- `System.Windows.Forms.DataVisualization.Charting.CursorEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.CustomLabel`
- `System.Windows.Forms.DataVisualization.Charting.DataManipulator`
- `System.Windows.Forms.DataVisualization.Charting.DataPoint`
- `System.Windows.Forms.DataVisualization.Charting.DataPointComparer`
- `System.Windows.Forms.DataVisualization.Charting.ElementPosition`
- `System.Windows.Forms.DataVisualization.Charting.EllipseAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.Grid`
- `System.Windows.Forms.DataVisualization.Charting.HitTestResult`
- `System.Windows.Forms.DataVisualization.Charting.HorizontalLineAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.IDataPointFilter`
- `System.Windows.Forms.DataVisualization.Charting.ImageAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.LabelStyle`
- `System.Windows.Forms.DataVisualization.Charting.Legend`
- `System.Windows.Forms.DataVisualization.Charting.LegendCell`
- `System.Windows.Forms.DataVisualization.Charting.LegendCellColumn`
- `System.Windows.Forms.DataVisualization.Charting.LegendItem`
- `System.Windows.Forms.DataVisualization.Charting.LineAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.Margins`
- `System.Windows.Forms.DataVisualization.Charting.NamedImage`
- `System.Windows.Forms.DataVisualization.Charting.Point3D`
- `System.Windows.Forms.DataVisualization.Charting.PolygonAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.PolylineAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.PrintingManager`
- `System.Windows.Forms.DataVisualization.Charting.RectangleAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.ScrollBarEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.Series`
- `System.Windows.Forms.DataVisualization.Charting.SmartLabelStyle`
- `System.Windows.Forms.DataVisualization.Charting.StatisticFormula`
- `System.Windows.Forms.DataVisualization.Charting.StripLine`
- `System.Windows.Forms.DataVisualization.Charting.TextAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.TickMark`
- `System.Windows.Forms.DataVisualization.Charting.Title`
- `System.Windows.Forms.DataVisualization.Charting.ToolTipEventArgs`
- `System.Windows.Forms.DataVisualization.Charting.VerticalLineAnnotation`
- `System.Windows.Forms.DataVisualization.Charting.ViewEventArgs`
- `System.Windows.Forms.FlatButtonAppearance`
- `System.Windows.Forms.FontDialog`
- `System.Windows.Forms.HelpProvider`
- `System.Windows.Forms.HtmlDocument`
- `System.Windows.Forms.HtmlElement`
- `System.Windows.Forms.HtmlElementCollection`
- `System.Windows.Forms.HtmlElementErrorEventArgs`
- `System.Windows.Forms.HtmlElementEventArgs`
- `System.Windows.Forms.HtmlHistory`
- `System.Windows.Forms.HtmlWindow`
- `System.Windows.Forms.HtmlWindowCollection`
- `System.Windows.Forms.IWin32Window`
- `System.Windows.Forms.MainMenu`
- `System.Windows.Forms.MdiClient`
- `System.Windows.Forms.MenuItem`
- `System.Windows.Forms.NotifyIcon`
- `System.Windows.Forms.PageSetupDialog`
- `System.Windows.Forms.PrintPreviewControl`
- `System.Windows.Forms.SplitterPanel`
- `System.Windows.Forms.StatusBar`
- `System.Windows.Forms.StatusBarPanel`
- `System.Windows.Forms.ThreadExceptionDialog`
- `System.Windows.Forms.ToolBar`
- `System.Windows.Forms.ToolBarButton`
- `System.Windows.Forms.ToolStripContainer`
- `System.Windows.Forms.ToolStripContentPanel`
- `System.Windows.Forms.ToolStripItemCollection`
- `System.Windows.Forms.ToolStripPanel`
- `System.Windows.Forms.ToolStripPanelRow`

## Untested members

Mapped own members no converted corpus form sets or subscribes, by declaring type.

- `PrintDocument`: `BeginPrint`, `DocumentName`, `OriginAtMargins`, `QueryPageSettings`
- `BindingNavigator`: `AddNewItem`, `BindingSource`, `CountItem`, `CountItemFormat`, `DeleteItem`, `MoveFirstItem`, `MoveLastItem`, `MoveNextItem`, `MovePreviousItem`, `PositionItem`, `RefreshItems`
- `BindingSource`: `AddingNew`, `AllowNew`, `CurrentChanged`, `CurrentItemChanged`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DataSourceChanged`, `Filter`, `ListChanged`, `PositionChanged`, `Sort`
- `ButtonBase`: `AutoSizeChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `FlatAppearance`, `Image`, `ImageIndex`, `ImageKey`, `ImageList`, `UseMnemonic`
- `CheckBox`: `AppearanceChanged`, `AutoCheck`
- `CheckedListBox`: `CheckOnClick`, `ThreeDCheckBoxes`
- `ColorDialog`: `AllowFullOpen`, `AnyColor`, `Color`, `FullOpen`, `ShowHelp`
- `ColumnHeader`: `DisplayIndex`, `ImageIndex`, `ImageKey`, `Tag`, `TextAlign`
- `ComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DrawMode`, `DropDown`, `DropDownClosed`, `DropDownStyleChanged`, `DropDownWidth`, `MaxDropDownItems`, `MaxLength`, `MeasureItem`, `Sorted`, `TextUpdate`
- `CommonDialog`: `HelpRequest`, `Tag`
- `ContextMenu`: `Collapse`, `Popup`, `RightToLeft`
- `Control`: `BackgroundImageChanged`, `BackgroundImageLayoutChanged`, `BindingContextChanged`, `CausesValidationChanged`, `ChangeUICues`, `ContextMenu`, `ContextMenuChanged`, `ContextMenuStripChanged`, `ControlAdded`, `ControlRemoved`, `Cursor`, `CursorChanged`, `DataContextChanged`, `DockChanged`, `DpiChangedAfterParent`, `DpiChangedBeforeParent`, `DragLeave`, `EnabledChanged`, `FontChanged`, `ForeColorChanged`, `GiveFeedback`, `HelpRequested`, `Layout`, `LocationChanged`, `MarginChanged`, `MouseCaptureChanged`, `MouseClick`, `MouseEnter`, `MouseHover`, `MouseLeave`, `Move`, `PaddingChanged`, `ParentChanged`, `PreviewKeyDown`, `QueryAccessibilityHelp`, `QueryContinueDrag`, `Region`, `RightToLeftChanged`, `SystemColorsChanged`, `TabIndexChanged`, `TabStopChanged`, `UseWaitCursor`, `Validated`, `Validating`
- `DataGrid`: `AllowSorting`, `AlternatingBackColor`, `BackButtonClick`, `BackgroundColor`, `BackgroundColorChanged`, `BorderStyle`, `BorderStyleChanged`, `CaptionBackColor`, `CaptionFont`, `CaptionForeColor`, `CaptionText`, `CaptionVisible`, `CaptionVisibleChanged`, `ColumnHeadersVisible`, `CurrentCell`, `CurrentCellChanged`, `CurrentRowIndex`, `DataMember`, `DataSource`, `DataSourceChanged`, `FirstVisibleColumn`, `GridLineColor`, `GridLineStyle`, `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`, `Navigate`, `PreferredColumnWidth`, `PreferredRowHeight`, `ReadOnly`, `ReadOnlyChanged`, `RowHeaderWidth`, `RowHeadersVisible`, `Scroll`, `SelectionBackColor`, `SelectionForeColor`, `ShowParentDetailsButtonClick`, `TableStyles`, `VisibleColumnCount`, `VisibleRowCount`
- `DataGridBoolColumn`: `FalseValue`, `NullValue`, `TrueValue`
- `DataGridColumnStyle`: `Alignment`, `AlignmentChanged`, `DataGridTableStyle`, `HeaderText`, `HeaderTextChanged`, `MappingName`, `NullText`, `ReadOnly`, `ReadOnlyChanged`, `Width`, `WidthChanged`
- `DataGridTableStyle`: `AllowSorting`, `AlternatingBackColor`, `BackColor`, `BackColorChanged`, `ColumnHeadersVisible`, `DataGrid`, `ForeColor`, `ForeColorChanged`, `GridColumnStyles`, `GridLineColor`, `GridLineColorChanged`, `GridLineStyle`, `HeaderBackColor`, `HeaderBackColorChanged`, `HeaderFont`, `HeaderFontChanged`, `HeaderForeColor`, `HeaderForeColorChanged`, `MappingName`, `PreferredColumnWidth`, `PreferredRowHeight`, `PreferredRowHeightChanged`, `ReadOnly`, `ReadOnlyChanged`, `RowHeaderWidth`, `RowHeaderWidthChanged`, `RowHeadersVisible`, `SelectionBackColor`, `SelectionBackColorChanged`, `SelectionForeColor`, `SelectionForeColorChanged`
- `DataGridTextBoxColumn`: `Format`, `FormatInfo`
- `DataGridView`: `AllowUserToAddRowsChanged`, `AllowUserToDeleteRowsChanged`, `AllowUserToOrderColumnsChanged`, `AllowUserToResizeColumnsChanged`, `AllowUserToResizeRowsChanged`, `AlternatingRowsDefaultCellStyle`, `AlternatingRowsDefaultCellStyleChanged`, `AutoGenerateColumns`, `AutoSize`, `AutoSizeColumnModeChanged`, `AutoSizeColumnsMode`, `AutoSizeColumnsModeChanged`, `AutoSizeRowsModeChanged`, `BackgroundColorChanged`, `BorderStyleChanged`, `CancelRowEdit`, `CellBeginEdit`, `CellBorderStyle`, `CellBorderStyleChanged`, `CellClick`, `CellContentClick`, `CellContentDoubleClick`, `CellContextMenuStripChanged`, `CellContextMenuStripNeeded`, `CellDoubleClick`, `CellEndEdit`, `CellEnter`, `CellErrorTextChanged`, `CellErrorTextNeeded`, `CellFormatting`, `CellLeave`, `CellMouseDoubleClick`, `CellMouseDown`, `CellMouseEnter`, `CellMouseLeave`, `CellMouseMove`, `CellMouseUp`, `CellPainting`, `CellParsing`, `CellStateChanged`, `CellStyleChanged`, `CellToolTipTextChanged`, `CellToolTipTextNeeded`, `CellValidated`, `CellValidating`, `CellValueChanged`, `CellValuePushed`, `ClipboardCopyMode`, `ColumnAdded`, `ColumnContextMenuStripChanged`, `ColumnDataPropertyNameChanged`, `ColumnDefaultCellStyleChanged`, `ColumnDisplayIndexChanged`, `ColumnDividerDoubleClick`, `ColumnHeaderCellChanged`, `ColumnHeaderMouseClick`, `ColumnHeaderMouseDoubleClick`, `ColumnHeadersBorderStyle`, `ColumnHeadersBorderStyleChanged`, `ColumnHeadersDefaultCellStyle`, `ColumnHeadersDefaultCellStyleChanged`, `ColumnHeadersHeight`, `ColumnHeadersHeightChanged`, `ColumnHeadersHeightSizeMode`, `ColumnHeadersHeightSizeModeChanged`, `ColumnHeadersVisible`, `ColumnMinimumWidthChanged`, `ColumnNameChanged`, `ColumnRemoved`, `ColumnSortModeChanged`, `ColumnStateChanged`, `ColumnToolTipTextChanged`, `ColumnWidthChanged`, `CurrentCell`, `CurrentCellChanged`, `CurrentCellDirtyStateChanged`, `CurrentRow`, `DataBindingComplete`, `DataError`, `DataMember`, `DataMemberChanged`, `DataSource`, `DataSourceChanged`, `DefaultCellStyleChanged`, `DefaultValuesNeeded`, `EditMode`, `EditModeChanged`, `EditingControlShowing`, `EnableHeadersVisualStyles`, `GridColorChanged`, `MultiSelectChanged`, `NewRowNeeded`, `ReadOnlyChanged`, `RowContextMenuStripChanged`, `RowContextMenuStripNeeded`, `RowCount`, `RowDefaultCellStyleChanged`, `RowDirtyStateNeeded`, `RowDividerDoubleClick`, `RowEnter`, `RowErrorTextChanged`, `RowErrorTextNeeded`, `RowHeaderCellChanged`, `RowHeaderMouseClick`, `RowHeaderMouseDoubleClick`, `RowHeadersBorderStyle`, `RowHeadersBorderStyleChanged`, `RowHeadersDefaultCellStyle`, `RowHeadersDefaultCellStyleChanged`, `RowHeadersVisible`, `RowHeadersWidth`, `RowHeadersWidthChanged`, `RowHeadersWidthSizeMode`, `RowHeadersWidthSizeModeChanged`, `RowHeightChanged`, `RowHeightInfoNeeded`, `RowHeightInfoPushed`, `RowLeave`, `RowMinimumHeightChanged`, `RowPostPaint`, `RowPrePaint`, `RowStateChanged`, `RowTemplate`, `RowValidated`, `RowValidating`, `Rows`, `RowsDefaultCellStyle`, `RowsDefaultCellStyleChanged`, `RowsRemoved`, `Scroll`, `SelectedCells`, `SelectedColumns`, `SelectedRows`, `SelectionChanged`, `ShowCellErrors`, `ShowCellToolTips`, `ShowEditingIcon`, `ShowRowErrors`, `SortCompare`, `Sorted`, `StandardTab`, `UserAddedRow`, `UserDeletedRow`, `UserDeletingRow`
- `DataGridViewButtonColumn`: `Text`, `UseColumnTextForButtonValue`
- `DataGridViewCell`: `ColumnIndex`, `ContextMenuStrip`, `DataGridView`, `ErrorText`, `FormattedValue`, `InheritedStyle`, `OwningColumn`, `OwningRow`, `ReadOnly`, `RowIndex`, `Style`, `Tag`, `ToolTipText`, `Value`
- `DataGridViewCellCollection`: `Count`
- `DataGridViewCellStyle`: `Alignment`, `BackColor`, `DataSourceNullValue`, `Font`, `ForeColor`, `Format`, `FormatProvider`, `NullValue`, `Padding`, `SelectionBackColor`, `SelectionForeColor`, `Tag`, `WrapMode`
- `DataGridViewCheckBoxColumn`: `FalseValue`, `IndeterminateValue`, `ThreeState`, `TrueValue`
- `DataGridViewColumn`: `ContextMenuStrip`, `DefaultCellStyle`, `DisplayIndex`, `FillWeight`, `Frozen`, `HeaderCell`, `SortMode`, `Tag`, `ToolTipText`, `ValueType`
- `DataGridViewColumnCollection`: `CollectionChanged`, `Count`
- `DataGridViewColumnHeaderCell`: `InheritedStyle`, `SortGlyphDirection`, `Style`, `Value`
- `DataGridViewComboBoxColumn`: `AutoComplete`, `DataSource`, `DisplayMember`, `DisplayStyle`, `DisplayStyleForCurrentCellOnly`, `DropDownWidth`, `Items`, `MaxDropDownItems`, `Sorted`, `ValueMember`
- `DataGridViewComboBoxEditingControl`: `EditingControlDataGridView`, `EditingControlFormattedValue`, `EditingControlRowIndex`, `EditingControlValueChanged`
- `DataGridViewImageColumn`: `Description`, `Icon`, `Image`, `ImageLayout`
- `DataGridViewLinkColumn`: `Text`, `UseColumnTextForLinkValue`
- `DataGridViewRow`: `Cells`, `DataBoundItem`, `DataGridView`, `DefaultCellStyle`, `ErrorText`, `HeaderCell`, `Height`, `Index`, `InheritedStyle`, `IsNewRow`, `MinimumHeight`, `Selected`
- `DataGridViewRowCollection`: `Count`
- `DataGridViewRowHeaderCell`: `ErrorText`, `InheritedStyle`, `Style`, `ToolTipText`, `Value`
- `DataGridViewSelectedCellCollection`: `Count`
- `DataGridViewSelectedColumnCollection`: `Count`
- `DataGridViewSelectedRowCollection`: `Count`
- `DataGridViewTextBoxColumn`: `MaxInputLength`, `SortMode`
- `DataGridViewTextBoxEditingControl`: `EditingControlDataGridView`, `EditingControlFormattedValue`, `EditingControlRowIndex`, `EditingControlValueChanged`
- `Annotation`: `Alignment`, `AllowAnchorMoving`, `AllowMoving`, `AllowResizing`, `AllowSelecting`, `AnchorAlignment`, `AnchorDataPoint`, `AnchorDataPointName`, `AnchorOffsetX`, `AnchorOffsetY`, `AnchorX`, `AnchorY`, `AnnotationGroup`, `AxisX`, `AxisXName`, `AxisY`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackSecondaryColor`, `ClipToChartArea`, `Font`, `ForeColor`, `Height`, `IsSelected`, `IsSizeAlwaysRelative`, `LineColor`, `LineDashStyle`, `LineWidth`, `ShadowColor`, `ShadowOffset`, `SmartLabelStyle`, `TextStyle`, `ToolTip`, `Visible`, `Width`, `X`, `Y`, `YAxisName`
- `AnnotationGroup`: `Annotations`
- `AnnotationPathPoint`: `X`, `Y`
- `AnnotationPositionChangingEventArgs`: `Annotation`, `NewAnchorLocation`, `NewAnchorLocationX`, `NewAnchorLocationY`, `NewLocationX`, `NewLocationY`, `NewPosition`, `NewSizeHeight`, `NewSizeWidth`
- `ArrowAnnotation`: `ArrowSize`, `ArrowStyle`
- `Axis`: `ArrowStyle`, `AxisName`, `Crossing`, `CustomLabels`, `Enabled`, `InterlacedColor`, `Interval`, `IntervalAutoMode`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsInterlaced`, `IsLabelAutoFit`, `IsLogarithmic`, `IsMarginVisible`, `IsMarksNextToAxis`, `IsReversed`, `IsStartedFromZero`, `LabelAutoFitMaxFontSize`, `LabelAutoFitMinFontSize`, `LabelAutoFitStyle`, `LabelStyle`, `LineColor`, `LineDashStyle`, `LineWidth`, `LogarithmBase`, `MajorGrid`, `MajorTickMark`, `Maximum`, `Minimum`, `MinorGrid`, `MinorTickMark`, `Name`, `ScaleBreakStyle`, `ScaleView`, `ScrollBar`, `StripLines`, `Tag`, `Title`, `TitleAlignment`, `TitleFont`, `TitleForeColor`, `ToolTip`
- `AxisScaleBreakStyle`: `BreakLineStyle`, `CollapsibleSpaceThreshold`, `Enabled`, `LineColor`, `LineDashStyle`, `LineWidth`, `MaxNumberOfBreaks`, `Spacing`, `StartFromZero`
- `AxisScaleView`: `IsZoomed`, `MinSize`, `MinSizeType`, `Position`, `Size`, `SizeType`, `SmallScrollMinSize`, `SmallScrollMinSizeType`, `SmallScrollSize`, `SmallScrollSizeType`, `ViewMaximum`, `ViewMinimum`, `Zoomable`
- `AxisScrollBar`: `Axis`, `BackColor`, `ButtonColor`, `ButtonStyle`, `ChartArea`, `Enabled`, `IsPositionedInside`, `IsVisible`, `LineColor`, `Size`
- `Border3DAnnotation`: `BorderSkin`
- `BorderSkin`: `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderWidth`, `PageColor`, `SkinStyle`
- `CalloutAnnotation`: `CalloutAnchorCap`, `CalloutStyle`
- `Chart`: `AxisViewChanging`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BorderColor`, `BorderDashStyle`, `BorderSkin`, `BorderWidth`, `Customize`, `DataManipulator`, `Images`, `Palette`, `PaletteCustomColors`, `Printing`, `SelectionRangeChanged`, `SelectionRangeChanging`, `Serializer`
- `ChartArea`: `AlignWithChartArea`, `AlignmentOrientation`, `AlignmentStyle`, `Area3DStyle`, `Axes`, `AxisX`, `AxisX2`, `AxisY`, `AxisY2`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `CursorX`, `CursorY`, `InnerPlotPosition`, `IsSameFontSizeForAllAxes`, `Position`, `ShadowColor`, `ShadowOffset`, `Visible`
- `ChartArea3DStyle`: `Enable3D`, `Inclination`, `IsClustered`, `IsRightAngleAxes`, `LightStyle`, `Perspective`, `PointDepth`, `PointGapDepth`, `Rotation`, `WallWidth`
- `ChartElement`: `Tag`
- `ChartGraphics`: `Graphics`
- `ChartNamedElement`: `Name`
- `ChartPaintEventArgs`: `Chart`, `ChartElement`, `ChartGraphics`, `Position`
- `ChartSerializer`: `Content`, `IsResetWhenLoading`, `IsTemplateMode`, `IsUnknownAttributeIgnored`, `NonSerializableContent`, `SerializableContent`
- `Cursor`: `AutoScroll`, `AxisType`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsUserEnabled`, `IsUserSelectionEnabled`, `LineColor`, `LineDashStyle`, `LineWidth`, `Position`, `SelectionColor`, `SelectionEnd`, `SelectionStart`
- `CursorEventArgs`: `Axis`, `ChartArea`, `NewPosition`, `NewSelectionEnd`, `NewSelectionStart`
- `CustomLabel`: `ForeColor`, `FromPosition`, `GridTicks`, `LabelMark`, `MarkColor`, `RowIndex`, `Text`, `ToPosition`, `ToolTip`
- `DataManipulator`: `FilterMatchedPoints`, `FilterSetEmptyPoints`, `IsEmptyPointIgnored`, `Statistics`
- `DataPoint`: `AxisLabel`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Color`, `CustomProperties`, `Font`, `IsEmpty`, `IsValueShownAsLabel`, `IsVisibleInLegend`, `Label`, `LabelAngle`, `LabelBackColor`, `LabelBorderColor`, `LabelBorderDashStyle`, `LabelBorderWidth`, `LabelForeColor`, `LabelFormat`, `LabelToolTip`, `LegendText`, `LegendToolTip`, `MarkerBorderColor`, `MarkerBorderWidth`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStyle`, `Tag`, `ToolTip`, `XValue`, `YValues`
- `ElementPosition`: `Auto`, `Bottom`, `Height`, `Right`, `Size`, `Width`, `X`, `Y`
- `Grid`: `Enabled`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `LineColor`, `LineDashStyle`, `LineWidth`
- `HitTestResult`: `Axis`, `ChartArea`, `ChartElementType`, `Object`, `PointIndex`, `Series`
- `ImageAnnotation`: `Image`, `ImageTransparentColor`, `ImageWrapMode`
- `LabelStyle`: `Angle`, `Enabled`, `Font`, `ForeColor`, `Format`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `IsEndLabelVisible`, `IsStaggered`
- `Legend`: `Alignment`, `AutoFitMinFontSize`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `CellColumns`, `CustomItems`, `DockedToChartArea`, `Docking`, `Enabled`, `Font`, `ForeColor`, `HeaderSeparator`, `HeaderSeparatorColor`, `InsideChartArea`, `InterlacedRows`, `InterlacedRowsColor`, `IsDockedInsideChartArea`, `IsEquallySpacedItems`, `IsTextAutoFit`, `ItemColumnSeparator`, `ItemColumnSeparatorColor`, `LegendItemOrder`, `LegendStyle`, `Position`, `ShadowColor`, `ShadowOffset`, `TableStyle`, `Title`, `TitleAlignment`, `TitleBackColor`, `TitleFont`, `TitleForeColor`, `TitleSeparator`, `TitleSeparatorColor`
- `LegendCell`: `Alignment`, `BackColor`, `CellSpan`, `CellType`, `Font`, `ForeColor`, `Image`, `ImageSize`, `ImageTransparentColor`, `Margins`, `SeriesSymbolSize`, `Text`, `ToolTip`
- `LegendCellColumn`: `Alignment`, `BackColor`, `ColumnType`, `Font`, `ForeColor`, `HeaderAlignment`, `HeaderBackColor`, `HeaderFont`, `HeaderForeColor`, `HeaderText`, `Margins`, `MaximumWidth`, `MinimumWidth`, `SeriesSymbolSize`, `Text`, `ToolTip`
- `LegendItem`: `BackImageTransparentColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Cells`, `Color`, `Enabled`, `Image`, `ImageStyle`, `MarkerBorderColor`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStyle`, `Name`, `ShadowColor`, `ShadowOffset`, `Tag`, `ToolTip`
- `LineAnnotation`: `EndCap`, `IsInfinitive`, `StartCap`
- `Margins`: `Bottom`, `Left`, `Right`, `Top`
- `NamedImage`: `Image`
- `Point3D`: `PointF`, `X`, `Y`, `Z`
- `PolylineAnnotation`: `AllowPathEditing`, `EndCap`, `GraphicsPath`, `GraphicsPathPoints`, `IsFreeDrawPlacement`, `StartCap`
- `PrintingManager`: `PrintDocument`
- `ScrollBarEventArgs`: `Axis`, `ButtonType`, `ChartArea`, `IsHandled`, `MousePositionX`, `MousePositionY`
- `Series`: `AxisLabel`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `ChartArea`, `ChartType`, `Color`, `CustomProperties`, `EmptyPointStyle`, `Enabled`, `Font`, `IsValueShownAsLabel`, `IsVisibleInLegend`, `IsXValueIndexed`, `Label`, `LabelAngle`, `LabelBackColor`, `LabelBorderColor`, `LabelBorderDashStyle`, `LabelBorderWidth`, `LabelForeColor`, `LabelFormat`, `LabelToolTip`, `Legend`, `LegendText`, `LegendToolTip`, `MarkerBorderColor`, `MarkerBorderWidth`, `MarkerColor`, `MarkerImage`, `MarkerImageTransparentColor`, `MarkerSize`, `MarkerStep`, `MarkerStyle`, `Palette`, `ShadowColor`, `ShadowOffset`, `SmartLabelStyle`, `ToolTip`, `XAxisType`, `XValueType`, `YAxisType`, `YValueType`, `YValuesPerPoint`
- `SmartLabelStyle`: `AllowOutsidePlotArea`, `CalloutBackColor`, `CalloutLineAnchorCapStyle`, `CalloutLineColor`, `CalloutLineDashStyle`, `CalloutLineWidth`, `CalloutStyle`, `Enabled`, `IsMarkerOverlappingAllowed`, `IsOverlappedHidden`, `MaxMovingDistance`, `MinMovingDistance`, `MovingDirection`
- `StripLine`: `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `Font`, `ForeColor`, `Interval`, `IntervalOffset`, `IntervalOffsetType`, `IntervalType`, `StripWidth`, `StripWidthType`, `Tag`, `Text`, `TextAlignment`, `TextLineAlignment`, `TextOrientation`
- `TextAnnotation`: `Text`
- `TickMark`: `Size`, `TickMarkStyle`
- `Title`: `Alignment`, `BackColor`, `BackGradientStyle`, `BackHatchStyle`, `BackImage`, `BackImageAlignment`, `BackImageTransparentColor`, `BackImageWrapMode`, `BackSecondaryColor`, `BorderColor`, `BorderDashStyle`, `BorderWidth`, `DockedToChartArea`, `Docking`, `DockingOffset`, `Font`, `ForeColor`, `IsDockedInsideChartArea`, `Position`, `ShadowColor`, `ShadowOffset`, `Text`, `TextOrientation`, `ToolTip`, `Visible`
- `ToolTipEventArgs`: `HitTestResult`, `Text`, `X`, `Y`
- `ViewEventArgs`: `Axis`, `ChartArea`, `NewPosition`, `NewSize`, `NewSizeType`
- `DateTimePicker`: `CalendarFont`, `CalendarForeColor`, `CalendarMonthBackground`, `CalendarTitleBackColor`, `CalendarTitleForeColor`, `CalendarTrailingForeColor`, `Checked`, `CloseUp`, `CustomFormat`, `DropDown`, `DropDownAlign`, `FormatChanged`, `MaxDate`, `MinDate`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Value`, `ValueChanged`
- `DomainUpDown`: `SelectedItemChanged`, `Sorted`, `Wrap`
- `ErrorProvider`: `BlinkRate`, `BlinkStyle`, `ContainerControl`, `DataMember`, `DataSource`, `Icon`, `RightToLeft`, `RightToLeftChanged`, `Tag`
- `FileDialog`: `AddExtension`, `AddToRecent`, `AutoUpgradeEnabled`, `CheckFileExists`, `CheckPathExists`, `DereferenceLinks`, `FilterIndex`, `InitialDirectory`, `OkRequiresInteraction`, `RestoreDirectory`, `ShowHelp`, `ShowHiddenFiles`, `ShowPinnedPlaces`, `ValidateNames`
- `FlatButtonAppearance`: `BorderColor`, `BorderSize`, `CheckedBackColor`, `MouseDownBackColor`, `MouseOverBackColor`
- `FlowLayoutPanel`: `WrapContents`
- `FolderBrowserDialog`: `AddToRecent`, `AutoUpgradeEnabled`, `Multiselect`, `OkRequiresInteraction`, `RootFolder`, `SelectedPath`, `ShowHiddenFiles`, `ShowPinnedPlaces`
- `FontDialog`: `AllowScriptChange`, `AllowSimulations`, `AllowVectorFonts`, `AllowVerticalFonts`, `Apply`, `FixedPitchOnly`, `Font`, `FontMustExist`, `MaxSize`, `MinSize`, `ScriptsOnly`, `ShowApply`, `ShowColor`, `ShowEffects`, `ShowHelp`
- `Form`: `Activated`, `AutoScale`, `AutoScaleBaseSize`, `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `AutoValidate`, `AutoValidateChanged`, `Closed`, `Closing`, `Deactivate`, `FormBorderColor`, `FormBorderColorChanged`, `FormCaptionBackColor`, `FormCaptionBackColorChanged`, `FormCaptionTextColor`, `FormCaptionTextColorChanged`, `FormClosed`, `FormCornerPreference`, `FormCornerPreferenceChanged`, `FormScreenCaptureMode`, `HelpButtonClicked`, `Icon`, `InputLanguageChanged`, `InputLanguageChanging`, `MaximizedBoundsChanged`, `MaximumSizeChanged`, `MdiChildActivate`, `MdiChildrenMinimizedAnchorBottom`, `Menu`, `MinimumSizeChanged`, `ResizeBegin`, `ResizeEnd`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `TransparencyKey`
- `GroupBox`: `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `FlatStyle`
- `HelpProvider`: `HelpNamespace`, `Tag`
- `HtmlDocument`: `ActiveElement`, `ActiveLinkColor`, `All`, `BackColor`, `Body`, `Click`, `ContextMenuShowing`, `Cookie`, `DefaultEncoding`, `Domain`, `Encoding`, `Focused`, `Focusing`, `ForeColor`, `Forms`, `Images`, `LinkColor`, `Links`, `LosingFocus`, `MouseDown`, `MouseLeave`, `MouseMove`, `MouseOver`, `MouseUp`, `RightToLeft`, `Stop`, `Title`, `Url`, `VisitedLinkColor`, `Window`
- `HtmlElement`: `All`, `CanHaveChildren`, `Children`, `Click`, `ClientRectangle`, `Document`, `DoubleClick`, `Drag`, `DragEnd`, `DragLeave`, `DragOver`, `Enabled`, `FirstChild`, `Focusing`, `GotFocus`, `Id`, `InnerHtml`, `InnerText`, `KeyDown`, `KeyPress`, `KeyUp`, `LosingFocus`, `LostFocus`, `MouseDown`, `MouseEnter`, `MouseLeave`, `MouseMove`, `MouseOver`, `MouseUp`, `Name`, `NextSibling`, `OffsetParent`, `OffsetRectangle`, `OuterHtml`, `OuterText`, `Parent`, `ScrollLeft`, `ScrollRectangle`, `ScrollTop`, `Style`, `TabIndex`, `TagName`
- `HtmlElementCollection`: `Count`
- `HtmlElementErrorEventArgs`: `Description`, `Handled`, `LineNumber`, `Url`
- `HtmlElementEventArgs`: `AltKeyPressed`, `BubbleEvent`, `ClientMousePosition`, `CtrlKeyPressed`, `EventType`, `FromElement`, `KeyPressedCode`, `MouseButtonsPressed`, `MousePosition`, `OffsetMousePosition`, `ReturnValue`, `ShiftKeyPressed`, `ToElement`
- `HtmlHistory`: `Length`
- `HtmlWindow`: `Document`, `Error`, `Frames`, `GotFocus`, `History`, `IsClosed`, `Load`, `LostFocus`, `Name`, `Opener`, `Parent`, `Position`, `Resize`, `Scroll`, `Size`, `StatusBarText`, `Unload`, `Url`, `WindowFrameElement`
- `HtmlWindowCollection`: `Count`
- `IWin32Window`: `Handle`
- `ImageList`: `ImageStream`, `Tag`
- `Label`: `AutoEllipsis`, `AutoSizeChanged`, `Image`, `ImageKey`, `LiveSetting`, `TextAlignChanged`
- `LinkLabel`: `DisabledLinkColor`, `LinkVisited`, `VisitedLinkColor`
- `ListBox`: `BorderStyle`, `ColumnWidth`, `HorizontalExtent`, `ScrollAlwaysVisible`, `Sorted`, `UseTabStops`
- `ListControl`: `DataSource`, `DataSourceChanged`, `DisplayMemberChanged`, `Format`, `FormatInfo`, `FormatInfoChanged`, `FormatString`, `FormatStringChanged`, `FormattingEnabledChanged`, `SelectedIndex`, `SelectedValue`, `SelectedValueChanged`, `ValueMember`, `ValueMemberChanged`
- `ListView`: `Activation`, `AfterLabelEdit`, `Alignment`, `BackgroundImageTiled`, `BeforeLabelEdit`, `BorderStyle`, `CacheVirtualItems`, `CheckBoxes`, `ColumnClick`, `ColumnReordered`, `ColumnWidthChanged`, `ColumnWidthChanging`, `DrawColumnHeader`, `DrawItem`, `DrawSubItem`, `GroupCollapsedStateChanged`, `GroupImageList`, `GroupTaskLinkClick`, `HotTracking`, `HoverSelection`, `ItemCheck`, `ItemChecked`, `ItemDrag`, `ItemMouseHover`, `ItemSelectionChanged`, `LabelEdit`, `LabelWrap`, `OwnerDraw`, `RetrieveVirtualItem`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SearchForVirtualItem`, `ShowGroups`, `ShowItemToolTips`, `Sorting`, `StateImageList`, `TileSize`, `VirtualItemsSelectionRangeChanged`, `VirtualListSize`, `VirtualMode`
- `MainMenu`: `Collapse`, `RightToLeft`
- `MaskedTextBox`: `AllowPromptAsInput`, `AsciiOnly`, `BeepOnError`, `Culture`, `CutCopyMaskFormat`, `HidePromptOnLeave`, `InsertKeyMode`, `IsOverwriteModeChanged`, `MaskChanged`, `MaskInputRejected`, `PromptChar`, `RejectInputOnFirstFailure`, `ResetOnPrompt`, `ResetOnSpace`, `SelectedText`, `SkipLiterals`, `TextAlign`, `TextAlignChanged`, `TextMaskFormat`, `TypeValidationCompleted`
- `MenuItem`: `BarBreak`, `Break`, `Checked`, `Click`, `DefaultItem`, `DrawItem`, `Enabled`, `Index`, `MdiList`, `MeasureItem`, `MergeOrder`, `MergeType`, `Mnemonic`, `OwnerDraw`, `Parent`, `Popup`, `RadioCheck`, `Select`, `Shortcut`, `ShowShortcut`, `Text`, `Visible`
- `MenuStrip`: `MenuActivate`, `MenuDeactivate`
- `MonthCalendar`: `AnnuallyBoldedDates`, `BoldedDates`, `CalendarDimensions`, `DateChanged`, `DateSelected`, `FirstDayOfWeek`, `MaxDate`, `MaxSelectionCount`, `MinDate`, `MonthlyBoldedDates`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `ScrollChange`, `SelectionRange`, `ShowToday`, `ShowTodayCircle`, `ShowWeekNumbers`, `TitleBackColor`, `TitleForeColor`, `TodayDate`, `TrailingForeColor`
- `NotifyIcon`: `BalloonTipClicked`, `BalloonTipClosed`, `BalloonTipIcon`, `BalloonTipShown`, `BalloonTipText`, `BalloonTipTitle`, `Click`, `ContextMenuStrip`, `DoubleClick`, `Icon`, `MouseClick`, `MouseDoubleClick`, `MouseDown`, `MouseMove`, `MouseUp`, `Tag`, `Text`, `Visible`
- `NumericUpDown`: `DecimalPlaces`, `Hexadecimal`, `ThousandsSeparator`
- `OpenFileDialog`: `ReadOnlyChecked`, `SelectReadOnly`, `ShowPreview`, `ShowReadOnly`
- `PageSetupDialog`: `AllowMargins`, `AllowOrientation`, `AllowPaper`, `AllowPrinter`, `Document`, `EnableMetric`, `MinMargins`, `ShowHelp`, `ShowNetwork`
- `Panel`: `AutoSizeChanged`, `AutoSizeMode`
- `PictureBox`: `Image`, `ImageLocation`, `SizeModeChanged`, `WaitOnLoad`
- `PrintDialog`: `AllowCurrentPage`, `AllowPrintToFile`, `AllowSelection`, `AllowSomePages`, `Document`, `PrintToFile`, `ShowHelp`, `ShowNetwork`
- `PrintPreviewControl`: `AutoZoom`, `Columns`, `Document`, `Rows`, `StartPage`, `StartPageChanged`, `Zoom`
- `ProgressBar`: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `Value`
- `PropertyGrid`: `CanShowVisualStyleGlyphs`, `CategoryForeColor`, `CategorySplitterColor`, `CommandsActiveLinkColor`, `CommandsBackColor`, `CommandsDisabledLinkColor`, `CommandsForeColor`, `CommandsLinkColor`, `CommandsVisibleIfAvailable`, `DisabledItemForeColor`, `HelpBackColor`, `HelpBorderColor`, `HelpForeColor`, `HelpVisible`, `LargeButtons`, `PropertySortChanged`, `PropertyValueChanged`, `SelectedGridItemChanged`, `SelectedItemWithFocusBackColor`, `SelectedItemWithFocusForeColor`, `SelectedObject`, `ViewBackColor`, `ViewBorderColor`, `ViewForeColor`
- `RadioButton`: `Appearance`, `AppearanceChanged`, `AutoCheck`
- `RichTextBox`: `AutoWordSelection`, `BulletIndent`, `ContentsResized`, `DetectUrls`, `EnableAutoDragDrop`, `HScroll`, `Protected`, `RightMargin`, `ScrollBars`, `SelectionChanged`, `ShowSelectionMargin`, `VScroll`, `ZoomFactor`
- `SaveFileDialog`: `CheckWriteAccess`, `CreatePrompt`, `ExpandedMode`, `OverwritePrompt`
- `ScrollBar`: `Minimum`, `SmallChange`, `Value`
- `SplitContainer`: `FixedPanel`, `IsSplitterFixed`, `Orientation`, `Panel1Collapsed`, `Panel1MinSize`, `Panel2Collapsed`, `Panel2MinSize`, `SplitterIncrement`, `SplitterMoved`, `SplitterMoving`
- `Splitter`: `MinExtra`
- `StatusBar`: `DrawItem`, `PanelClick`, `Panels`, `ShowPanels`, `SizingGrip`
- `StatusBarPanel`: `Alignment`, `AutoSize`, `BorderStyle`, `Icon`, `MinWidth`, `Parent`, `Style`, `Tag`, `Text`, `ToolTipText`, `Width`
- `StatusStrip`: `GripStyle`
- `TabControl`: `Appearance`, `Deselected`, `Deselecting`, `DrawItem`, `HotTrack`, `ImageList`, `Padding`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Selected`, `SelectedIndexChanged`, `Selecting`
- `TabPage`: `ImageIndex`, `ImageKey`
- `TableLayoutPanel`: `CellPaint`
- `TextBox`: `AutoCompleteMode`, `AutoCompleteSource`, `CharacterCasing`, `TextAlignChanged`
- `TextBoxBase`: `AcceptsTabChanged`, `BorderStyleChanged`, `HideSelection`, `HideSelectionChanged`, `Lines`, `MaxLength`, `ModifiedChanged`, `MultilineChanged`, `ReadOnlyChanged`, `ShortcutsEnabled`
- `Timer`: `Tag`
- `ToolBar`: `Appearance`, `AutoSizeChanged`, `BorderStyle`, `ButtonClick`, `ButtonDropDown`, `ButtonSize`, `Buttons`, `DropDownArrows`, `ImageList`, `ImageSize`, `ShowToolTips`, `TextAlign`
- `ToolBarButton`: `DropDownMenu`, `Enabled`, `ImageIndex`, `ImageKey`, `Parent`, `PartialPush`, `Pushed`, `Rectangle`, `Style`, `Tag`, `Text`, `ToolTipText`, `Visible`
- `ToolStrip`: `AllowMerge`, `AutoSizeChanged`, `BeginDrag`, `EndDrag`, `ItemAdded`, `ItemRemoved`, `LayoutCompleted`, `LayoutStyleChanged`, `PaintGrip`, `RendererChanged`, `TextDirection`
- `ToolStripButton`: `CheckStateChanged`
- `ToolStripComboBox`: `AutoCompleteMode`, `AutoCompleteSource`, `DropDown`, `DropDownClosed`, `DropDownHeight`, `DropDownStyleChanged`, `DropDownWidth`, `FlatStyle`, `IntegralHeight`, `MaxLength`, `Sorted`, `TextChanged`, `TextUpdate`
- `ToolStripContainer`: `BottomToolStripPanel`, `BottomToolStripPanelVisible`, `ContentPanel`, `LeftToolStripPanel`, `LeftToolStripPanelVisible`, `RightToolStripPanel`, `RightToolStripPanelVisible`, `TopToolStripPanel`, `TopToolStripPanelVisible`
- `ToolStripContentPanel`: `Load`, `RenderMode`, `Renderer`, `RendererChanged`
- `ToolStripControlHost`: `CausesValidation`, `Enter`, `KeyUp`, `Leave`, `Validated`, `Validating`
- `ToolStripDropDown`: `AllowMerge`, `AutoClose`, `AutoSize`, `BackColor`, `Closing`, `DefaultDropDownDirection`, `DropShadowEnabled`, `Font`, `ForeColor`, `MinimumSize`, `Opened`, `RenderMode`, `RightToLeft`
- `ToolStripDropDownButton`: `ShowDropDownArrow`
- `ToolStripDropDownItem`: `DropDown`, `DropDownClosed`, `DropDownOpened`
- `ToolStripDropDownMenu`: `ShowCheckMargin`, `ShowImageMargin`
- `ToolStripItem`: `AccessibleDescription`, `AccessibleName`, `BackColor`, `BackColorChanged`, `BackgroundImage`, `BackgroundImageLayout`, `BindingContextChanged`, `Command`, `CommandCanExecuteChanged`, `CommandChanged`, `CommandParameter`, `CommandParameterChanged`, `DisplayStyleChanged`, `DoubleClick`, `DoubleClickEnabled`, `EnabledChanged`, `ForeColorChanged`, `Image`, `ImageAlign`, `LocationChanged`, `MouseDown`, `MouseEnter`, `MouseHover`, `MouseLeave`, `MouseMove`, `Overflow`, `OwnerChanged`, `Padding`, `Paint`, `QueryAccessibilityHelp`, `RightToLeft`, `RightToLeftAutoMirrorImage`, `RightToLeftChanged`, `SelectedChanged`, `TextChanged`, `TextDirection`, `TextImageRelation`, `VisibleChanged`
- `ToolStripItemCollection`: `Count`
- `ToolStripLabel`: `ActiveLinkColor`, `LinkBehavior`, `LinkColor`, `LinkVisited`, `VisitedLinkColor`
- `ToolStripMenuItem`: `CheckStateChanged`, `ShortcutKeyDisplayString`, `ShowShortcutKeys`
- `ToolStripPanel`: `AutoSize`, `AutoSizeChanged`, `Locked`, `Orientation`, `RenderMode`, `Renderer`, `RendererChanged`, `RowMargin`, `Rows`
- `ToolStripPanelRow`: `Bounds`, `Controls`, `DisplayRectangle`, `Margin`, `Orientation`, `Padding`, `ToolStripPanel`
- `ToolStripProgressBar`: `MarqueeAnimationSpeed`, `Maximum`, `Minimum`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Step`, `Style`, `Value`
- `ToolStripSplitButton`: `ButtonClick`, `ButtonDoubleClick`, `DefaultItemChanged`, `DropDownButtonWidth`
- `ToolStripStatusLabel`: `BorderSides`, `BorderStyle`, `LiveSetting`
- `ToolStripTextBox`: `AcceptsTab`, `AcceptsTabChanged`, `AutoCompleteMode`, `AutoCompleteSource`, `BorderStyle`, `BorderStyleChanged`, `CharacterCasing`, `HideSelection`, `HideSelectionChanged`, `Lines`, `MaxLength`, `ModifiedChanged`, `Multiline`, `MultilineChanged`, `ReadOnly`, `ReadOnlyChanged`, `ShortcutsEnabled`, `TextBoxTextAlign`, `TextBoxTextAlignChanged`, `TextChanged`
- `ToolTip`: `Active`, `BackColor`, `Draw`, `ForeColor`, `OwnerDraw`, `Popup`, `StripAmpersands`, `Tag`, `ToolTipIcon`, `ToolTipTitle`
- `TrackBar`: `AutoSizeChanged`, `LargeChange`, `Maximum`, `Minimum`, `Orientation`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `SmallChange`, `TickFrequency`, `Value`
- `TreeView`: `AfterLabelEdit`, `BeforeCheck`, `BeforeCollapse`, `BeforeExpand`, `BeforeLabelEdit`, `BeforeSelect`, `DrawMode`, `DrawNode`, `ImageKey`, `ItemDrag`, `ItemHeight`, `LabelEdit`, `LineColor`, `NodeMouseClick`, `NodeMouseDoubleClick`, `NodeMouseHover`, `PathSeparator`, `RightToLeftLayout`, `RightToLeftLayoutChanged`, `Scrollable`, `SelectedImageKey`, `StateImageList`
- `UpDownBase`: `AutoSize`, `AutoSizeChanged`, `BorderStyle`, `InterceptArrowKeys`, `ReadOnly`, `UpDownAlign`
- `UserControl`: `AutoSize`, `AutoSizeChanged`, `AutoSizeMode`, `AutoValidate`, `AutoValidateChanged`
- `WebBrowser`: `AllowNavigation`, `AllowWebBrowserDrop`, `CanGoBackChanged`, `CanGoForwardChanged`, `Document`, `DocumentCompleted`, `DocumentStream`, `DocumentText`, `DocumentType`, `EncryptionLevel`, `EncryptionLevelChanged`, `FileDownload`, `IsBusy`, `IsOffline`, `IsWebBrowserContextMenuEnabled`, `Navigated`, `Navigating`, `NewWindow`, `ObjectForScripting`, `ProgressChanged`, `ReadyState`, `ScriptErrorsSuppressed`, `ScrollBarsEnabled`, `StatusText`, `StatusTextChanged`, `Url`, `Version`, `WebBrowserShortcutsEnabled`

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
| fctb | `FastColoredTextBox_Ruler.Designer.cs` | 0.040 | 0/0 |
| binding-grid | `Form1.Designer.cs` | 0.183 | 0/0 |
| darkui | `Example_Forms_Docking_DockProperties.Designer.cs` | 0.243 | 0/15 |
| darkui | `Example_Forms_Dialogs_DialogAbout.Designer.cs` | 0.244 | 5/6 |
| fctb | `Tester_JokeSample.Designer.cs` | 0.251 | 1/1 |
| fctb | `Tester_MainForm.Designer.cs` | 0.259 | 0/78 |
| fctb | `Tester_CustomTextSourceSample.Designer.cs` | 0.263 | 2/2 |
| darkui | `Example_Forms_Dialogs_DialogControls.Designer.cs` | 0.287 | 0/31 |
| fctb | `Tester_VisibleRangeChangedDelayedSample.Designer.cs` | 0.297 | 2/2 |
| fctb | `Tester_IMEsample.Designer.cs` | 0.301 | 2/2 |
| binding-grid | `Form2.Designer.cs` | 0.315 | 0/0 |
| darkui | `Example_Forms_Docking_DockLayers.Designer.cs` | 0.315 | 0/2 |
| darkui | `Example_Forms_Docking_DockProject.Designer.cs` | 0.318 | 0/1 |
| darkui | `Example_Forms_MainForm.Designer.cs` | 0.319 | 3/5 |
| fctb | `Tester_OpenTypeFontSample.Designer.cs` | 0.336 | 8/8 |
| fctb | `Tester_CustomWordWrapSample.Designer.cs` | 0.360 | 2/2 |
| darkui | `DarkUI_Forms_DarkMessageBox.Designer.cs` | 0.362 | 1/2 |
| docking | `DockSample_DummyPropertyWindow.Designer.cs` | 0.364 | 1/2 |
| darkui | `Example_Forms_Docking_DockHistory.Designer.cs` | 0.369 | 0/1 |
| darkui | `Example_Forms_Docking_DockConsole.Designer.cs` | 0.395 | 0/1 |
| docking | `DockSample_MainForm.Designer.cs` | 0.447 | 4/4 |
| extend | `CustomControl1.Designer.cs` | 0.448 | 0/0 |
| fctb | `Tester_SyntaxHighlightingByXmlDescription.Designer.cs` | 0.473 | 1/1 |
| fctb | `Tester_CustomTextSourceSample2.Designer.cs` | 0.479 | 0/4 |
| material | `MaterialSkinExample_MainForm.Designer.cs` | 0.479 | 6/13 |
| darkui | `DarkUI_Forms_DarkDialog.Designer.cs` | 0.484 | 1/2 |
| fctb | `Tester_Sandbox.Designer.cs` | 0.524 | 0/2 |
| ookii | `src_Ookii.Dialogs.WinForms_InputDialogForm.designer.cs` | 0.539 | 0/5 |
| fctb | `Tester_CustomStyleSample.Designer.cs` | 0.542 | 2/2 |
| fctb | `Tester_LoggerSample.Designer.cs` | 0.559 | 3/3 |
| fctb | `Tester_PredefinedStylesSample.Designer.cs` | 0.572 | 2/2 |
| fctb | `Tester_CustomHint.Designer.cs` | 0.594 | 3/3 |
| docking | `DockSample_SplashScreen.Designer.cs` | 0.595 | 0/0 |
| docking | `DockSample_DummyOutputWindow.Designer.cs` | 0.601 | 2/2 |
| fctb | `Tester_BookmarksSample.Designer.cs` | 0.612 | 3/3 |
| grid | `JustInTimeDataLoading_MainForm.Designer.cs` | 0.641 | 0/2 |
| fctb | `Tester_AutocompleteSample.Designer.cs` | 0.647 | 2/2 |
| fctb | `Tester_CustomFoldingSample.Designer.cs` | 0.656 | 2/2 |
| fctb | `Tester_AutocompleteSample2.Designer.cs` | 0.660 | 2/2 |
| grid | `DataGridViewPaging_MainForm.Designer.cs` | 0.666 | 0/3 |
| fctb | `Tester_HintSample.Designer.cs` | 0.711 | 8/8 |
| fctb | `Tester_MacrosSample.Designer.cs` | 0.721 | 2/2 |
| custom-composite | `AddressBox.Designer.cs` | 0.725 | 5/5 |
| fctb | `Tester_DynamicSyntaxHighlighting.Designer.cs` | 0.740 | 2/2 |
| fctb | `Tester_PowerfulSample.Designer.cs` | 0.742 | 2/2 |
| fctb | `FastColoredTextBox_GoToForm.Designer.cs` | 0.750 | 3/4 |
| fctb | `Tester_RulerSample.Designer.cs` | 0.750 | 2/2 |
| custom-composite | `MainForm.Designer.cs` | 0.758 | 2/2 |
| fctb | `Tester_AutoIndentSample.Designer.cs` | 0.758 | 5/5 |
| fctb | `Tester_SimplestCodeFoldingSample.Designer.cs` | 0.758 | 2/2 |
| fctb | `Tester_SimplestSyntaxHighlightingSample.Designer.cs` | 0.758 | 2/2 |
| usercontrol | `ClearableTextBox.Designer.cs` | 0.759 | 3/3 |
| fctb | `Tester_AutocompleteSample4.Designer.cs` | 0.776 | 2/2 |
| fctb | `Tester_GifImageDrawingSample.Designer.cs` | 0.781 | 1/1 |
| fctb | `Tester_LazyLoadingSample.Designer.cs` | 0.789 | 3/3 |
| fctb | `Tester_MarkerToolSample.Designer.cs` | 0.798 | 1/1 |
| fctb | `Tester_ReadOnlyBlocksSample.Designer.cs` | 0.801 | 2/2 |
| fctb | `Tester_BilingualHighlighterSample.Designer.cs` | 0.803 | 1/1 |
| fctb | `Tester_DocumentMapSample.Designer.cs` | 0.808 | 3/3 |
| fctb | `Tester_SplitSample.Designer.cs` | 0.808 | 5/5 |
| fctb | `Tester_TooltipSample.Designer.cs` | 0.809 | 2/2 |
| binding-source | `Form3.Designer.cs` | 0.813 | 0/0 |
| fctb | `Tester_CustomScrollBarsSample.Designer.cs` | 0.831 | 6/6 |
| fctb | `Tester_HyperlinkSample.Designer.cs` | 0.832 | 1/1 |
| binding-source | `Form2.Designer.cs` | 0.841 | 0/0 |
| fctb | `Tester_AutoIndentCharsSample.Designer.cs` | 0.841 | 2/2 |
| docking | `DockSample_DummySolutionExplorer.Designer.cs` | 0.858 | 1/1 |
| grid | `CustomDataGridViewColumn_MainForm.Designer.cs` | 0.861 | 2/3 |
| matching | `MatchingGame_MainForm.Designer.cs` | 0.863 | 17/17 |
| grid | `EditingControlHosting_MainForm.Designer.cs` | 0.864 | 2/2 |
| fctb | `Tester_DiffMergeSample.Designer.cs` | 0.865 | 14/14 |
| extend | `Form1.Designer.cs` | 0.873 | 1/1 |
| formatting | `Form1.Designer.cs` | 0.881 | 8/12 |
| fctb | `Tester_AutocompleteSample3.Designer.cs` | 0.883 | 2/2 |
| docking | `DockSample_AboutDialog.Designer.cs` | 0.884 | 6/6 |
| fctb | `Tester_PowerfulCSharpEditor.Designer.cs` | 0.891 | 6/6 |
| binding | `Form1.Designer.cs` | 0.912 | 1/3 |
| binding-source | `Form1.Designer.cs` | 0.912 | 1/3 |
| print-preview | `Form1.Designer.cs` | 0.917 | 2/2 |
| darkui | `Example_Forms_Docking_DockDocument.Designer.cs` | 0.919 | 2/2 |
| grid | `MultipleLayeredColumnHeader_MainForm.Designer.cs` | 0.929 | 2/2 |
| print-form | `Form1.Designer.cs` | 0.933 | 1/2 |
| vertical-tabs | `Form1.Designer.cs` | 0.933 | 1/2 |
| docking | `DockSample_DummyDoc.Designer.cs` | 0.935 | 0/1 |
| docking | `DockSample_DummyTaskList.Designer.cs` | 0.935 | 1/1 |
| graphics | `MainForm.Designer.cs` | 0.937 | 9/9 |
| custom-inherit | `EditForm.Designer.cs` | 0.941 | 2/2 |
| framework | `Form1.Designer.cs` | 0.952 | 0/1 |
| usercontrol | `Form1.Designer.cs` | 0.956 | 3/3 |
| print | `Form1.Designer.cs` | 0.958 | 2/2 |
| print-text | `Form1.Designer.cs` | 0.958 | 2/2 |
| docking | `DockSample_DummyToolbox.Designer.cs` | 0.962 | 2/2 |
| settings | `Form1.Designer.cs` | 0.962 | 2/2 |
| invoke | `FormInvokeSync.Designer.cs` | 0.989 | 3/3 |
| invoke | `FormBackgroundWorker.Designer.cs` | 0.993 | 2/2 |
| control | `UserControl1.Designer.cs` | 1.000 | 0/0 |
| custom-inherit | `BaseForm.Designer.cs` | 1.000 | 3/3 |
| docking | `DockSample_ToolWindow.Designer.cs` | 1.000 | 0/0 |
| painting | `Form1.Designer.cs` | 1.000 | 2/2 |
| painting | `UserControl1.Designer.cs` | 1.000 | 0/0 |
| usercontrol-guidelines | `Form1.Designer.cs` | 1.000 | 0/0 |
| usercontrol-guidelines | `UserControl1.Designer.cs` | 1.000 | 0/0 |
