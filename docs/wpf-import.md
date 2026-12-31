# Importing WPF: the coverage

<!-- Generated from WpfMapping (NativeForms.Design/Import) by WpfMappingTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing the table. -->

What the XAML import (#434) does with every type a WPF file can name without a prefix, and with every member such a type
declares (#480). The WPF side is read from `Microsoft.WindowsDesktop.App.Ref` (PresentationFramework, PresentationCore,
WindowsBase); the import reads the same table, and a test compares both with what it really converts.

- **mapped**: converted. A type counts as mapped when all members it declares itself are, or stay out.
- **partial**: converted for some elements or values, or a type with open members.
- **out of scope**: left out for good, with a reason, which the import's report repeats.
- **not mapped**: open, with the issue that has it.

Nothing gets lost silently: an element that is not converted becomes a placeholder panel with its children in it, and
each member that is not converted an entry of the report with file and line. The original XAML stays in the project.

## Summary

| | mapped | partial | out of scope | not mapped |
|---|---:|---:|---:|---:|
| elements | 26 | 44 | 73 | 278 |
| markup extensions | 0 | 0 | 0 | 17 |
| value converters | 0 | 0 | 0 | 7 |
| members | 140 | 29 | 340 | 1830 |

Members are properties, attached properties and events, each counted where it is declared.

## What is used most

Counted in the XAML of Microsoft's own samples, ordered by the number of files. The common gaps come first.

| repository | commit | XAML files |
|---|---|---:|
| `microsoft/WPF-Samples` | 0cf356469b | 745 |
| `microsoft/WinUI-Gallery` | 4b8855ba14 | 198 |
| `microsoft/Windows-universal-samples` | 4eb2fcb499 | 1255 |
| `dotnet/maui-samples` | a04fa61c71 | 2413 |
| `xamarin/xamarin-forms-samples` | 97d6825e2b | 1320 |

### WPF elements that are not mapped

| | element | files | uses | issue |
|---:|---|---:|---:|---|
| 1 | `Setter` | 168 | 1843 | #483 |
| 2 | `Style` | 167 | 521 | #483 |
| 3 | `Rectangle` | 117 | 626 | #488 |
| 4 | `Storyboard` | 103 | 183 | #487 |
| 5 | `BeginStoryboard` | 98 | 210 | #487 |
| 6 | `EventTrigger` | 96 | 197 | #487 |
| 7 | `GradientStop` | 89 | 669 | #488 |
| 8 | `DoubleAnimation` | 80 | 272 | #487 |
| 9 | `LinearGradientBrush` | 79 | 202 | #488 |
| 10 | `ControlTemplate` | 48 | 113 | #486 |
| 11 | `DataTemplate` | 48 | 63 | #486 |
| 12 | `GeometryDrawing` | 43 | 257 | #488 |
| 13 | `Trigger` | 41 | 135 | #487 |
| 14 | `DrawingGroup` | 41 | 75 | #488 |
| 15 | `RectangleGeometry` | 39 | 105 | #488 |
| 16 | `Binding` | 39 | 89 | #484 |
| 17 | `DrawingBrush` | 38 | 85 | #488 |
| 18 | `Path` | 37 | 132 | #488 |
| 19 | `ResourceDictionary` | 33 | 53 | #483 |
| 20 | `RotateTransform` | 32 | 89 | #488 |
| 21 | `SolidColorBrush` | 30 | 82 | #488 |
| 22 | `RadialGradientBrush` | 30 | 64 | #488 |
| 23 | `ImageBrush` | 29 | 127 | #488 |
| 24 | `ScaleTransform` | 28 | 44 | #488 |
| 25 | `ContentPresenter` | 28 | 43 | #486 |
| 26 | `Ellipse` | 27 | 51 | #488 |
| 27 | `FlowDocument` | 27 | 28 | #489 |
| 28 | `Paragraph` | 26 | 369 | #489 |
| 29 | `TranslateTransform` | 26 | 61 | #488 |
| 30 | `EllipseGeometry` | 23 | 89 | #488 |
| 31 | `Frame` | 22 | 109 | #490 |
| 32 | `GeometryGroup` | 21 | 43 | #488 |
| 33 | `TransformGroup` | 18 | 30 | #488 |
| 34 | `XmlDataProvider` | 18 | 19 | #484 |
| 35 | `PathGeometry` | 16 | 48 | #488 |
| 36 | `Pen` | 15 | 38 | #488 |
| 37 | `ColorAnimation` | 15 | 26 | #487 |
| 38 | `Condition` | 13 | 45 | #487 |
| 39 | `VisualBrush` | 12 | 21 | #488 |
| 40 | `StopStoryboard` | 12 | 13 | #487 |
| 41 | `DataTrigger` | 11 | 46 | #487 |
| 42 | `BitmapImage` | 11 | 23 | #492 |
| 43 | `Line` | 10 | 37 | #488 |
| 44 | `DoubleAnimationUsingKeyFrames` | 10 | 23 | #487 |
| 45 | `ParallelTimeline` | 10 | 17 | #487 |
| 46 | `SkewTransform` | 10 | 16 | #488 |
| 47 | `FlowDocumentPageViewer` | 10 | 10 | #489 |
| 48 | `PathFigure` | 9 | 28 | #488 |
| 49 | `LineGeometry` | 9 | 26 | #488 |
| 50 | `SplineDoubleKeyFrame` | 9 | 19 | #487 |
| 51 | `MultiBinding` | 9 | 14 | #484 |
| 52 | `Polyline` | 8 | 49 | #488 |
| 53 | `Polygon` | 8 | 23 | #488 |
| 54 | `DrawingImage` | 8 | 13 | #488 |
| 55 | `Thumb` | 8 | 13 | #486 |
| 56 | `GridSplitter` | 8 | 11 | #481 |
| 57 | `LinearDoubleKeyFrame` | 7 | 30 | #487 |
| 58 | `CommandBinding` | 7 | 13 | #485 |
| 59 | `MultiTrigger` | 7 | 12 | #487 |
| 60 | `ContentControl` | 7 | 9 | #482 |

### WPF markup extensions that are not mapped

| | extension | files | uses | issue |
|---:|---|---:|---:|---|
| 1 | `StaticResource` | 288 | 2252 | #483 |
| 2 | `Binding` | 177 | 898 | #484 |
| 3 | `x:Type` | 139 | 484 | #483 |
| 4 | `DynamicResource` | 96 | 597 | #483 |
| 5 | `TemplateBinding` | 32 | 213 | #486 |
| 6 | `RelativeSource` | 28 | 120 | #484 |
| 7 | `x:Static` | 26 | 157 | #483 |
| 8 | `x:Null` | 7 | 32 | #483 |
| 9 | `ComponentResourceKey` | 1 | 1 | #483 |

### WPF members that are not mapped, or only partly

An attribute with a binding or resource counts for the member; that one is converted for a literal value only.

| | member | files | uses | issue |
|---:|---|---:|---:|---|
| 1 | `Setter.Property` | 168 | 1843 | #483 |
| 2 | `Setter.Value` | 168 | 1843 | #483 |
| 3 | `Style.TargetType` | 158 | 460 | #483 |
| 4 | `Border.Background` (partly) | 143 | 319 | #488 |
| 5 | `Panel.Background` (partly) | 139 | 193 | #488 |
| 6 | `Shape.Fill` | 138 | 677 | #488 |
| 7 | `Border.BorderBrush` | 134 | 300 | #488 |
| 8 | `Storyboard.TargetProperty` | 102 | 381 | #487 |
| 9 | `Timeline.Duration` | 102 | 356 | #487 |
| 10 | `Shape.Stroke` | 99 | 413 | #488 |
| 11 | `FrameworkElement.Loaded` (partly) | 99 | 99 | #482 |
| 12 | `EventTrigger.RoutedEvent` | 96 | 197 | #487 |
| 13 | `Storyboard.TargetName` | 92 | 355 | #487 |
| 14 | `Shape.StrokeThickness` | 91 | 375 | #488 |
| 15 | `GradientStop.Color` | 89 | 669 | #488 |
| 16 | `GradientStop.Offset` | 89 | 664 | #488 |
| 17 | `Control.Background` (partly) | 88 | 248 | #488 |
| 18 | `ScrollViewer.HorizontalScrollBarVisibility` (partly) | 82 | 131 | #481 |
| 19 | `TextBlock.Foreground` (partly) | 80 | 177 | #488 |
| 20 | `FrameworkElement.Triggers` | 79 | 102 | #487 |
| 21 | `TextBlock.FontWeight` (partly) | 78 | 161 | #492 |
| 22 | `DoubleAnimation.To` | 77 | 243 | #487 |
| 23 | `GradientBrush.GradientStops` | 75 | 205 | #488 |
| 24 | `LinearGradientBrush.EndPoint` | 72 | 167 | #488 |
| 25 | `LinearGradientBrush.StartPoint` | 71 | 166 | #488 |
| 26 | `ItemsControl.ItemsSource` | 71 | 96 | #484 |
| 27 | `Page.WindowTitle` | 67 | 67 | #490 |
| 28 | `TextBlock.TextWrapping` | 66 | 170 | #489 |
| 29 | `DoubleAnimation.From` | 65 | 183 | #487 |
| 30 | `Image.Source` | 62 | 115 | #492 |
| 31 | `Page.Foreground` (partly) | 62 | 62 | #488 |
| 32 | `Timeline.RepeatBehavior` | 51 | 128 | #487 |
| 33 | `ItemsControl.ItemTemplate` | 45 | 51 | #486 |
| 34 | `TileBrush.TileMode` | 44 | 109 | #488 |
| 35 | `GeometryDrawing.Geometry` | 43 | 257 | #488 |
| 36 | `UIElement.RenderTransform` | 43 | 111 | #488 |
| 37 | `TileBrush.Viewport` | 43 | 109 | #488 |
| 38 | `Page.Background` (partly) | 43 | 43 | #488 |
| 39 | `GeometryDrawing.Brush` | 41 | 243 | #488 |
| 40 | `Trigger.Property` | 41 | 135 | #487 |
| 41 | `Trigger.Value` | 41 | 135 | #487 |
| 42 | `TextBlock.FontFamily` | 41 | 78 | #492 |
| 43 | `Timeline.AutoReverse` | 40 | 109 | #487 |
| 44 | `ScrollViewer.VerticalScrollBarVisibility` (partly) | 40 | 45 | #481 |
| 45 | `RectangleGeometry.Rect` | 39 | 104 | #488 |
| 46 | `Window.SizeToContent` | 39 | 39 | #490 |
| 47 | `ControlTemplate.TargetType` | 38 | 87 | #486 |
| 48 | `DrawingBrush.Drawing` | 38 | 85 | #488 |
| 49 | `TileBrush.ViewportUnits` | 38 | 85 | #488 |
| 50 | `UIElement.Focusable` | 38 | 76 | #482 |
| 51 | `HeaderedItemsControl.Header` (partly) | 36 | 256 | #482 |
| 52 | `Path.Data` | 36 | 130 | #488 |
| 53 | `UIElement.Opacity` | 34 | 67 | #488 |
| 54 | `DrawingGroup.Children` | 34 | 62 | #488 |
| 55 | `Style.Triggers` | 32 | 70 | #487 |
| 56 | `RotateTransform.Angle` | 30 | 80 | #488 |
| 57 | `ImageBrush.ImageSource` | 29 | 127 | #488 |
| 58 | `Brush.Opacity` | 29 | 99 | #488 |
| 59 | `Border.CornerRadius` | 29 | 82 | #488 |
| 60 | `Rectangle.RadiusX` | 29 | 63 | #488 |
| 61 | `Rectangle.RadiusY` | 29 | 63 | #488 |
| 62 | `BeginStoryboard.Name` | 29 | 36 | #487 |
| 63 | `Binding.Path` | 28 | 74 | #484 |
| 64 | `SolidColorBrush.Color` | 28 | 73 | #488 |
| 65 | `ControlTemplate.Triggers` | 28 | 54 | #487 |
| 66 | `Setter.TargetName` | 26 | 194 | #483 |
| 67 | `TranslateTransform.Y` | 26 | 57 | #488 |
| 68 | `Control.BorderBrush` | 25 | 30 | #488 |
| 69 | `EllipseGeometry.Center` | 23 | 89 | #488 |
| 70 | `EllipseGeometry.RadiusX` | 23 | 89 | #488 |
| 71 | `EllipseGeometry.RadiusY` | 23 | 89 | #488 |
| 72 | `Control.Foreground` (partly) | 23 | 62 | #488 |
| 73 | `Timeline.FillBehavior` | 23 | 49 | #487 |
| 74 | `UIElement.ClipToBounds` | 23 | 32 | #481 |
| 75 | `TranslateTransform.X` | 22 | 54 | #488 |
| 76 | `FrameworkElement.DataContext` | 22 | 32 | #484 |
| 77 | `EventTrigger.Actions` | 21 | 50 | #487 |
| 78 | `ScaleTransform.ScaleX` | 21 | 34 | #488 |
| 79 | `RotateTransform.CenterX` | 20 | 66 | #488 |
| 80 | `RotateTransform.CenterY` | 20 | 66 | #488 |
| 81 | `ButtonBase.Command` | 20 | 55 | #485 |
| 82 | `Style.BasedOn` | 20 | 48 | #483 |
| 83 | `ScaleTransform.ScaleY` | 20 | 33 | #488 |
| 84 | `Control.BorderThickness` | 20 | 24 | #481 |
| 85 | `ToggleButton.Checked` | 19 | 132 | #482 |
| 86 | `XmlDataProvider.XPath` | 18 | 19 | #484 |
| 87 | `Frame.Source` | 17 | 103 | #490 |
| 88 | `ItemsControl.ItemContainerStyle` | 17 | 23 | #483 |
| 89 | `TextElement.Foreground` | 16 | 38 | #488 |
| 90 | `ControllableStoryboardAction.BeginStoryboardName` | 16 | 31 | #487 |
| 91 | `UIElement.RenderTransformOrigin` | 16 | 25 | #488 |
| 92 | `EventTrigger.SourceName` | 15 | 53 | #487 |
| 93 | `GeometryDrawing.Pen` | 15 | 38 | #488 |
| 94 | `Pen.Brush` | 15 | 38 | #488 |
| 95 | `Pen.Thickness` | 15 | 38 | #488 |
| 96 | `Selector.SelectedIndex` (partly) | 15 | 30 | #482 |
| 97 | `Image.Stretch` | 15 | 23 | #492 |
| 98 | `Binding.Source` | 15 | 18 | #484 |
| 99 | `ItemsControl.ItemsPanel` | 15 | 17 | #486 |
| 100 | `Timeline.BeginTime` | 14 | 42 | #487 |

### WinUI and UWP elements that are not mapped

| | element | files | uses |
|---:|---|---:|---:|
| 1 | `Setter` | 241 | 2489 |
| 2 | `VisualState` | 240 | 1131 |
| 3 | `VisualStateGroup` | 240 | 420 |
| 4 | `DataTemplate` | 178 | 248 |
| 5 | `Style` | 177 | 551 |
| 6 | `RichTextBlock` | 86 | 150 |
| 7 | `Paragraph` | 85 | 405 |
| 8 | `ResourceDictionary` | 74 | 146 |
| 9 | `Rectangle` | 72 | 236 |
| 10 | `AdaptiveTrigger` | 61 | 125 |
| 11 | `SymbolIcon` | 57 | 125 |
| 12 | `FontIcon` | 56 | 129 |
| 13 | `RelativePanel` | 54 | 78 |
| 14 | `MediaElement` | 42 | 47 |
| 15 | `ControlTemplate` | 40 | 75 |
| 16 | `Storyboard` | 38 | 367 |
| 17 | `ContentPresenter` | 38 | 61 |
| 18 | `Application` | 37 | 37 |
| 19 | `SolidColorBrush` | 35 | 108 |
| 20 | `DiscreteObjectKeyFrame` | 33 | 555 |
| 21 | `ObjectAnimationUsingKeyFrames` | 33 | 553 |
| 22 | `AppBarButton` | 33 | 211 |
| 23 | `ItemsPanelTemplate` | 28 | 35 |
| 24 | `DoubleAnimation` | 26 | 125 |
| 25 | `MediaPlayerElement` | 26 | 34 |
| 26 | `CommandBar` | 26 | 32 |
| 27 | `Ellipse` | 25 | 37 |
| 28 | `RadioButtons` | 24 | 31 |
| 29 | `VariableSizedWrapGrid` | 23 | 28 |
| 30 | `SplitView` | 23 | 23 |
| 31 | `TransitionCollection` | 21 | 28 |
| 32 | `CaptureElement` | 19 | 19 |
| 33 | `CollectionViewSource` | 19 | 19 |
| 34 | `InkCanvas` | 17 | 20 |
| 35 | `WebView` | 17 | 19 |
| 36 | `ProgressRing` | 17 | 18 |
| 37 | `MenuFlyoutItem` | 16 | 132 |
| 38 | `NumberBox` | 16 | 47 |
| 39 | `MenuFlyout` | 15 | 31 |
| 40 | `InfoBar` | 15 | 23 |

### MAUI and Xamarin.Forms elements that are not mapped

| | element | files | uses |
|---:|---|---:|---:|
| 1 | `ResourceDictionary` | 824 | 1274 |
| 2 | `Setter` | 637 | 40053 |
| 3 | `Style` | 571 | 9134 |
| 4 | `DataTemplate` | 537 | 764 |
| 5 | `Application` | 347 | 347 |
| 6 | `VisualState` | 315 | 7173 |
| 7 | `VisualStateGroup` | 315 | 3267 |
| 8 | `VisualStateGroupList` | 289 | 3232 |
| 9 | `Color` | 286 | 7469 |
| 10 | `OnPlatform` | 166 | 271 |
| 11 | `On` | 164 | 354 |
| 12 | `SolidColorBrush` | 125 | 1487 |
| 13 | `ShellContent` | 111 | 207 |
| 14 | `Shell` | 111 | 111 |
| 15 | `CarouselView` | 109 | 109 |
| 16 | `TapGestureRecognizer` | 101 | 127 |
| 17 | `Trigger` | 96 | 116 |
| 18 | `GradientStop` | 87 | 342 |
| 19 | `LinearGradientBrush` | 83 | 115 |
| 20 | `Ellipse` | 76 | 172 |
| 21 | `TextCell` | 73 | 646 |
| 22 | `ViewCell` | 70 | 78 |
| 23 | `TableSection` | 67 | 155 |
| 24 | `TableView` | 67 | 67 |
| 25 | `TableRoot` | 64 | 64 |
| 26 | `Path` | 56 | 329 |
| 27 | `FontImageSource` | 55 | 112 |
| 28 | `DataTrigger` | 50 | 113 |
| 29 | `LinearItemsLayout` | 48 | 52 |
| 30 | `ToolbarItem` | 47 | 61 |
| 31 | `RoundRectangle` | 42 | 103 |
| 32 | `ControlTemplate` | 42 | 47 |
| 33 | `Shadow` | 36 | 51 |
| 34 | `SwipeItems` | 35 | 61 |
| 35 | `SwipeView` | 35 | 58 |
| 36 | `GraphicsView` | 32 | 95 |
| 37 | `SwipeItem` | 32 | 85 |
| 38 | `ActivityIndicator` | 32 | 38 |
| 39 | `Stepper` | 30 | 37 |
| 40 | `Binding` | 29 | 251 |

## Converted types

| WPF | becomes | | what differs |
|---|---|---|---|
| `Bold` | the text of the caption | mapped |  |
| `Border` | `Panel` | partial | Without its rounded corners. |
| `Button` | `Button` | mapped |  |
| `Calendar` | `MonthCalendar` | partial |  |
| `Canvas` | `Panel` | mapped |  |
| `CheckBox` | `CheckBox` | mapped |  |
| `ColumnDefinition` | ColumnStyle | mapped |  |
| `ComboBox` | `ComboBox` | partial |  |
| `ComboBoxItem` | an item of the list, its text | mapped |  |
| `ContextMenu` | ContextMenuStrip | partial |  |
| `DataGrid` | `DataGridView` | partial |  |
| `DataGridCheckBoxColumn` | DataGridViewColumn | partial | Of the kind Check. |
| `DataGridComboBoxColumn` | DataGridViewColumn | partial | Of the kind ComboBox. |
| `DataGridHyperlinkColumn` | DataGridViewColumn | partial | Of the kind Link. |
| `DataGridTemplateColumn` | DataGridViewColumn | partial | Of the kind Text, without its template (#486). |
| `DataGridTextColumn` | DataGridViewColumn | partial |  |
| `DatePicker` | `DateTimePicker` | partial |  |
| `DockPanel` | `TableLayoutPanel` | mapped |  |
| `Expander` | `Expander` | partial | Without an access key. |
| `Grid` | `TableLayoutPanel` | mapped |  |
| `GridView` | the view Details | partial |  |
| `GridViewColumn` | ColumnHeader | partial |  |
| `GroupBox` | `GroupBox` | mapped |  |
| `Hyperlink` | the text of the caption | partial |  |
| `Image` | `PictureBox` | partial | Without the picture (#492). |
| `Italic` | the text of the caption | mapped |  |
| `ItemsControl` | `TableLayoutPanel` | partial | One below the other, as in a StackPanel; without its templates (#486). |
| `Label` | `Label` | partial |  |
| `LineBreak` | a line break in the caption | mapped |  |
| `ListBox` | `ListBox` | mapped |  |
| `ListBoxItem` | an item of the list, its text | partial |  |
| `ListView` | `ListView` | mapped | A ListBox when its view is no GridView. |
| `ListViewItem` | an item of the list, its text | mapped |  |
| `Menu` | `MenuStrip` | partial |  |
| `MenuItem` | ToolStripMenuItem | partial |  |
| `NavigationWindow` | `Form` | partial | Buttons open the pages; there is no history (#490). |
| `Page` | `Form` | partial |  |
| `PasswordBox` | `TextBox` | partial |  |
| `Popup` | Popup | partial |  |
| `ProgressBar` | `ProgressBar` | mapped |  |
| `RadioButton` | `RadioButton` | partial |  |
| `RepeatButton` | `Button` | mapped |  |
| `RichTextBox` | `RichTextBox` | partial | Without its document (#489). |
| `RowDefinition` | RowStyle | mapped |  |
| `Run` | the text of the caption | mapped |  |
| `ScrollBar` | `VScrollBar` | partial | An HScrollBar when it is horizontal. |
| `ScrollViewer` | `Panel` | partial | Its bars show when needed. |
| `Separator` | `Label` | mapped | A line; in a menu or bar a ToolStripSeparator. |
| `Slider` | `TrackBar` | partial | Counts in whole numbers. |
| `Span` | the text of the caption | mapped |  |
| `StackPanel` | `TableLayoutPanel` | partial | Scrolls when its children do not fit. |
| `StatusBar` | `StatusStrip` | partial |  |
| `StatusBarItem` | ToolStripStatusLabel | mapped | Or the item for the one control in it. |
| `TabControl` | `TabControl` | partial |  |
| `TabItem` | TabPage | mapped | Without an access key. |
| `TextBlock` | `Label` | partial |  |
| `TextBox` | `TextBox` | partial |  |
| `ToggleButton` | `CheckBox` | partial | Looks like a button. |
| `ToolBar` | `ToolStrip` | partial |  |
| `ToolBarTray` | `FlowLayoutPanel` | partial |  |
| `TreeView` | `TreeView` | partial |  |
| `TreeViewItem` | TreeNode | partial |  |
| `Underline` | the text of the caption | mapped |  |
| `UniformGrid` | `TableLayoutPanel` | mapped |  |
| `UserControl` | `UserControl` | mapped |  |
| `Viewbox` | `Viewbox` | mapped |  |
| `VirtualizingStackPanel` | `TableLayoutPanel` | partial | Has all its children, also those out of view. |
| `WebBrowser` | `WebView` | partial |  |
| `Window` | `Form` | partial |  |
| `WrapPanel` | `FlowLayoutPanel` | partial | Scrolls when its children do not fit. |

## Converted members

The last column has the elements where it is not every converted one.

| WPF | sets | | on | what differs |
|---|---|---|---|---|
| `AutomationProperties.HelpText` | AccessibleDescription | mapped |  |  |
| `AutomationProperties.Name` | AccessibleName | mapped |  |  |
| `Border.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Border.BorderThickness` | BorderStyle | mapped |  | With a BorderBrush one pixel is drawn in the colour of the theme; the rest is padding. |
| `Border.Padding` | Padding | mapped |  |  |
| `Button.IsCancel` | CancelButton | mapped |  |  |
| `Button.IsDefault` | AcceptButton | mapped |  |  |
| `ButtonBase.Click` | Click | mapped | Button, RepeatButton, CheckBox, RadioButton, ToggleButton |  |
| `Calendar.SelectedDate` | SelectionStart | mapped |  |  |
| `Calendar.SelectedDatesChanged` | DateChanged | mapped |  |  |
| `Canvas.Bottom` | Anchor | mapped |  |  |
| `Canvas.Left` | Location | mapped |  |  |
| `Canvas.Right` | Anchor | mapped |  |  |
| `Canvas.Top` | Location | mapped |  |  |
| `ColumnDefinition.MaxWidth` | MaximumSize | mapped |  |  |
| `ColumnDefinition.MinWidth` | MinimumSize | mapped |  |  |
| `ColumnDefinition.Width` | ColumnStyles | mapped |  |  |
| `ComboBox.IsEditable` | DropDownStyle | mapped |  |  |
| `ContentControl.Content` | Text, or the controls in it | mapped | Window, NavigationWindow, UserControl, ScrollViewer, Button, RepeatButton, GroupBox, Expander, TabItem, StatusBarItem, Label, CheckBox, RadioButton, ToggleButton, ComboBoxItem, ListBoxItem, ListViewItem |  |
| `Control.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Control.FontSize` | Font | mapped |  | In points instead of 1/96 inch. |
| `Control.FontWeight` | Font | partial |  | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `Control.Foreground` | ForeColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Control.IsTabStop` | TabStop | mapped |  |  |
| `Control.Padding` | Padding | mapped |  |  |
| `Control.TabIndex` | TabIndex | mapped |  |  |
| `DataGrid.AutoGenerateColumns` | AutoGenerateColumns | mapped |  |  |
| `DataGrid.CanUserAddRows` | AllowUserToAddRows | mapped |  |  |
| `DataGrid.CanUserDeleteRows` | AllowUserToDeleteRows | mapped |  |  |
| `DataGrid.CanUserReorderColumns` | AllowUserToOrderColumns | mapped |  |  |
| `DataGrid.CanUserResizeColumns` | AllowUserToResizeColumns | mapped |  |  |
| `DataGrid.CanUserResizeRows` | AllowUserToResizeRows | mapped |  |  |
| `DataGrid.Columns` | Columns | mapped |  |  |
| `DataGrid.HeadersVisibility` | ShowColumnHeaders, ShowRowHeaders | mapped |  |  |
| `DataGrid.IsReadOnly` | ReadOnly | mapped |  |  |
| `DataGrid.SelectionMode` | MultiSelect | mapped |  |  |
| `DataGridBoundColumn.Binding` | DataPropertyName | partial | DataGridTextColumn, DataGridCheckBoxColumn, DataGridHyperlinkColumn | A path of one name. |
| `DataGridColumn.CanUserResize` | Resizable | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.CanUserSort` | SortMode | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.Header` | HeaderText | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.IsReadOnly` | ReadOnly | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.MinWidth` | MinimumWidth | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.Visibility` | Visible | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn |  |
| `DataGridColumn.Width` | Width, AutoSizeMode, FillWeight | mapped | DataGridTextColumn, DataGridCheckBoxColumn, DataGridComboBoxColumn, DataGridHyperlinkColumn, DataGridTemplateColumn | Auto measures the cells, stars share what is left. |
| `DataGridComboBoxColumn.SelectedItemBinding` | DataPropertyName | partial |  | A path of one name. |
| `DatePicker.SelectedDate` | Value | mapped |  |  |
| `DatePicker.SelectedDateChanged` | ValueChanged | mapped |  |  |
| `Decorator.Child` | the controls in it | mapped | Border, Viewbox |  |
| `DefinitionBase.SharedSizeGroup` | SharedSizeGroup | mapped | ColumnDefinition, RowDefinition |  |
| `DockPanel.Dock` | the cell | mapped |  |  |
| `DockPanel.LastChildFill` | the cells | mapped |  |  |
| `Expander.IsExpanded` | Expanded | mapped |  |  |
| `FrameworkContentElement.Resources` | the values that refer to them | mapped | RowDefinition, ColumnDefinition |  |
| `FrameworkContentElement.Style` | what its setters set | mapped | RowDefinition, ColumnDefinition | As plain values on each element. |
| `FrameworkElement.ContextMenu` | ContextMenuStrip | mapped |  |  |
| `FrameworkElement.Height` | Height | mapped |  |  |
| `FrameworkElement.HorizontalAlignment` | Anchor | mapped |  | Of a text, also its TextAlign. |
| `FrameworkElement.Loaded` | Load | partial | Window, Page, NavigationWindow, UserControl |  |
| `FrameworkElement.Margin` | Margin | mapped |  |  |
| `FrameworkElement.MaxHeight` | MaximumSize | mapped |  |  |
| `FrameworkElement.MaxWidth` | MaximumSize | mapped |  |  |
| `FrameworkElement.MinHeight` | MinimumSize | mapped |  |  |
| `FrameworkElement.MinWidth` | MinimumSize | mapped |  |  |
| `FrameworkElement.Name` | Name | mapped |  |  |
| `FrameworkElement.Name` | Name | mapped | ContextMenu, MenuItem, Popup, TabItem, TreeViewItem, StatusBarItem |  |
| `FrameworkElement.Resources` | the values that refer to them | mapped |  | Styles, colours, solid brushes, numbers and texts; others are reported. |
| `FrameworkElement.Resources` | the values that refer to them | mapped | ComboBoxItem, ListBoxItem, ListViewItem, ContextMenu, MenuItem, Popup, TabItem, TreeViewItem, StatusBarItem |  |
| `FrameworkElement.Style` | what its setters set | mapped |  | As plain values on each element. Triggers are reported, and setters of members that are not converted. |
| `FrameworkElement.Style` | what its setters set | mapped | ComboBoxItem, ListBoxItem, ListViewItem, ContextMenu, MenuItem, Popup, TabItem, TreeViewItem, StatusBarItem | As plain values on each element. |
| `FrameworkElement.ToolTip` | ToolTip.SetToolTip | mapped |  | Its text. |
| `FrameworkElement.ToolTip` | ToolTipText | mapped | MenuItem, StatusBarItem | Its text. |
| `FrameworkElement.VerticalAlignment` | Anchor | mapped |  | Of a text, also its TextAlign. |
| `FrameworkElement.Width` | Width | mapped |  |  |
| `Grid.Column` | the cell | mapped |  |  |
| `Grid.ColumnDefinitions` | ColumnStyles | mapped |  |  |
| `Grid.ColumnSpan` | SetColumnSpan | mapped |  |  |
| `Grid.IsSharedSizeScope` | IsSharedSizeScope | mapped |  |  |
| `Grid.Row` | the cell | mapped |  |  |
| `Grid.RowDefinitions` | RowStyles | mapped |  |  |
| `Grid.RowSpan` | SetRowSpan | mapped |  |  |
| `Grid.ShowGridLines` | CellBorderStyle | mapped |  |  |
| `GridView.Columns` | Columns | mapped |  |  |
| `GridViewColumn.Header` | Text | mapped |  |  |
| `GridViewColumn.Width` | Width | mapped |  |  |
| `HeaderedContentControl.Header` | Text | mapped | GroupBox, Expander, TabItem |  |
| `HeaderedItemsControl.Header` | Text | partial | MenuItem, TreeViewItem |  |
| `ItemsControl.Items` | Items | partial | ComboBox, ListBox, ListView, ItemsControl, Menu, MenuItem, ContextMenu, ToolBar, StatusBar, TabControl, TreeView, TreeViewItem |  |
| `ListBox.SelectionMode` | SelectionMode | mapped |  |  |
| `ListView.View` | View and Columns | mapped |  |  |
| `MenuItem.Click` | Click | mapped |  |  |
| `MenuItem.InputGestureText` | ShortcutKeys | mapped |  | The keys work here; WPF binds them elsewhere. ShortcutKeyDisplayString when they cannot be a shortcut. |
| `MenuItem.IsCheckable` | CheckOnClick | mapped |  |  |
| `MenuItem.IsChecked` | Checked | mapped |  |  |
| `Page.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Page.Content` | the controls in it | mapped |  |  |
| `Page.Foreground` | ForeColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Page.Title` | Text | mapped |  |  |
| `Panel.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Panel.Children` | Controls | mapped |  |  |
| `Panel.ZIndex` | the order in Controls | mapped |  | In a Canvas; the cells of a table do not overlap. |
| `Popup.Child` | Child | mapped |  |  |
| `Popup.Closed` | Closed | mapped |  |  |
| `Popup.HorizontalOffset` | HorizontalOffset | mapped |  |  |
| `Popup.IsOpen` | IsOpen | mapped |  |  |
| `Popup.Opened` | Opened | mapped |  |  |
| `Popup.Placement` | Placement | partial |  | Custom is reported. |
| `Popup.PlacementTarget` | PlacementTarget | partial |  | By ElementName or x:Reference. |
| `Popup.StaysOpen` | StaysOpen | mapped |  |  |
| `Popup.VerticalOffset` | VerticalOffset | mapped |  |  |
| `ProgressBar.IsIndeterminate` | Style | mapped |  |  |
| `ProgressBar.Orientation` | Orientation | mapped |  |  |
| `RangeBase.LargeChange` | LargeChange | partial | Slider, ScrollBar |  |
| `RangeBase.Maximum` | Maximum | mapped | Slider, ScrollBar, ProgressBar |  |
| `RangeBase.Minimum` | Minimum | mapped | Slider, ScrollBar, ProgressBar |  |
| `RangeBase.SmallChange` | SmallChange | partial | Slider, ScrollBar |  |
| `RangeBase.Value` | Value | mapped | Slider, ScrollBar, ProgressBar |  |
| `RangeBase.ValueChanged` | ValueChanged | partial | Slider, ScrollBar |  |
| `RepeatButton.Delay` | RepeatDelay | mapped |  |  |
| `RepeatButton.Interval` | RepeatInterval | mapped |  |  |
| `RowDefinition.Height` | RowStyles | mapped |  |  |
| `RowDefinition.MaxHeight` | MaximumSize | mapped |  |  |
| `RowDefinition.MinHeight` | MinimumSize | mapped |  |  |
| `Run.Text` | Text | mapped |  |  |
| `ScrollBar.Orientation` | the control | mapped |  |  |
| `ScrollViewer.HorizontalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `ScrollViewer.VerticalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `Selector.SelectedIndex` | SelectedIndex | partial | ComboBox, ListBox, ListView, TabControl |  |
| `Selector.SelectionChanged` | SelectionChanged | mapped | DataGrid |  |
| `Selector.SelectionChanged` | SelectedIndexChanged | mapped | ComboBox, ListBox, ListView, TabControl |  |
| `Slider.Orientation` | Orientation | mapped |  |  |
| `Slider.TickFrequency` | TickFrequency | mapped |  |  |
| `Slider.TickPlacement` | TickStyle | mapped |  |  |
| `Span.Inlines` | Text | mapped |  | Without its formatting. |
| `StackPanel.Orientation` | the cells | mapped |  |  |
| `TabControl.TabStripPlacement` | Alignment | mapped |  |  |
| `TabItem.IsSelected` | SelectedIndex | mapped |  |  |
| `TextBlock.Background` | BackColor | partial | TextBlock | One colour without transparency. A colour of the system follows the theme. |
| `TextBlock.FontSize` | Font | mapped | TextBlock | In points instead of 1/96 inch. |
| `TextBlock.FontWeight` | Font | partial | TextBlock | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `TextBlock.Foreground` | ForeColor | partial | TextBlock | One colour without transparency. A colour of the system follows the theme. |
| `TextBlock.Inlines` | Text | mapped |  | Without its formatting. |
| `TextBlock.Padding` | Padding | mapped |  |  |
| `TextBlock.Text` | Text | mapped |  |  |
| `TextBlock.TextAlignment` | TextAlign | mapped | TextBlock | Justify becomes left, which the report says. |
| `TextBox.MaxLength` | MaxLength | mapped |  |  |
| `TextBox.Text` | Text | mapped |  |  |
| `TextBoxBase.AcceptsReturn` | Multiline | mapped | TextBox, RichTextBox |  |
| `TextBoxBase.IsReadOnly` | ReadOnly | mapped | TextBox, RichTextBox |  |
| `TextBoxBase.TextChanged` | TextChanged | mapped | TextBox, RichTextBox |  |
| `ToggleButton.IsChecked` | Checked | mapped |  |  |
| `ToggleButton.IsThreeState` | ThreeState | partial | CheckBox, ToggleButton |  |
| `ToolBarTray.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `ToolBarTray.Orientation` | FlowDirection | mapped |  |  |
| `ToolBarTray.ToolBars` | Controls | mapped |  |  |
| `TreeView.SelectedItemChanged` | AfterSelect | mapped |  |  |
| `TreeViewItem.IsExpanded` | Expand() | mapped |  |  |
| `TreeViewItem.IsSelected` | SelectedNode | mapped |  |  |
| `UIElement.IsEnabled` | Enabled | mapped |  |  |
| `UIElement.IsEnabled` | Enabled | mapped | MenuItem, TabItem, StatusBarItem |  |
| `UIElement.Visibility` | Visible | mapped |  | Hidden keeps its place in a panel that has room for what is in it. |
| `UIElement.Visibility` | Visible | mapped | MenuItem, StatusBarItem |  |
| `UniformGrid.Columns` | ColumnCount | mapped |  |  |
| `UniformGrid.FirstColumn` | the cells | mapped |  |  |
| `UniformGrid.Rows` | RowCount | mapped |  |  |
| `Viewbox.Stretch` | Stretch | mapped |  |  |
| `Viewbox.StretchDirection` | StretchDirection | mapped |  |  |
| `VirtualizingStackPanel.Orientation` | the cells | mapped |  |  |
| `WebBrowser.Source` | Url | mapped |  |  |
| `Window.Title` | Text | mapped |  |  |
| `WrapPanel.Orientation` | FlowDirection | mapped |  |  |

## Open, by issue

A type appears once, its own members under the issue that has them.

### Layout (#481)

Types (3): `Decorator`, `GridSplitter`, `InkPresenter`

| members (59) of | |
|---|---|
| `AnchoredBlock` | BorderThickness, Margin, Padding |
| `Block` | BorderThickness, FlowDirection, Margin, Padding |
| `Control` | BorderThickness, HorizontalContentAlignment, VerticalContentAlignment |
| `DataGrid` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `DataGridColumn` | MaxWidth |
| `Floater` | HorizontalAlignment |
| `FlowDocument` | FlowDirection |
| `FlowDocumentScrollViewer` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `FrameworkElement` | FlowDirection, FlowDirection, LayoutTransform |
| `GridSplitter` | DragIncrement, KeyboardIncrement, ResizeBehavior, ResizeDirection, ShowsPreview |
| `InkPresenter` | Strokes |
| `Inline` | FlowDirection |
| `ListItem` | BorderThickness, FlowDirection, Margin, Padding |
| `Panel` | IsItemsHost |
| `ScrollViewer` | CanContentScroll, CanContentScroll, IsDeferredScrollingEnabled, IsDeferredScrollingEnabled, PanningDeceleration, PanningDeceleration, PanningMode, PanningMode, PanningRatio, PanningRatio, ScrollChanged |
| `StackPanel` | CanHorizontallyScroll, CanVerticallyScroll, ScrollOwner |
| `TableCell` | BorderThickness, FlowDirection, Padding |
| `TextBoxBase` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `UIElement` | ClipToBounds |
| `VirtualizingPanel` | ScrollUnit |
| `VirtualizingStackPanel` | CanHorizontallyScroll, CanVerticallyScroll, CleanUpVirtualizedItem, ScrollOwner |
| `WrapPanel` | ItemHeight, ItemWidth |

### The control set (#482)

Types (15): `ColorConvertedBitmapExtension`, `ContentControl`, `ContentElement`, `Control`, `DependencyObject`, `FrameworkContentElement`, `FrameworkElement`, `GestureRecognizer`, `HeaderedContentControl`, `HeaderedItemsControl`, `InkCanvas`, `MediaElement`, `MediaPlayer`, `ToolTip`, `UIElement`

| members (569) of | |
|---|---|
| `AutomationProperties` | AcceleratorKey, AccessKey, AutomationId, HeadingLevel, IsColumnHeader, IsDialog, IsOffscreenBehavior, IsRequiredForForm, IsRowHeader, ItemStatus, ItemType, LabeledBy, LiveSetting, PositionInSet, SizeOfSet |
| `BindingOperations` | SourceUpdatingBindingGroups, SourceUpdatingBindings |
| `ButtonBase` | ClickMode |
| `Calendar` | BlackoutDates, DisplayDate, DisplayDateChanged, DisplayDateEnd, DisplayDateStart, DisplayMode, DisplayModeChanged, FirstDayOfWeek, IsTodayHighlighted, SelectedDates, SelectionMode, SelectionModeChanged |
| `ComboBox` | DropDownClosed, DropDownOpened, IsDropDownOpen, IsReadOnly, MaxDropDownHeight, ShouldPreserveUserEnteredPrefix, StaysOpenOnEdit, Text |
| `ContentElement` | AllowDrop, DragEnter, DragLeave, DragOver, Drop, Focusable, FocusableChanged, GiveFeedback, GotFocus, GotKeyboardFocus, GotMouseCapture, GotStylusCapture, GotTouchCapture, IsEnabled, IsEnabledChanged, IsKeyboardFocusWithinChanged, IsKeyboardFocusedChanged, IsMouseCaptureWithinChanged, IsMouseCapturedChanged, IsMouseDirectlyOverChanged, IsStylusCaptureWithinChanged, IsStylusCapturedChanged, IsStylusDirectlyOverChanged, KeyDown, KeyUp, LostFocus, LostKeyboardFocus, LostMouseCapture, LostStylusCapture, LostTouchCapture, MouseDown, MouseEnter, MouseLeave, MouseLeftButtonDown, MouseLeftButtonUp, MouseMove, MouseRightButtonDown, MouseRightButtonUp, MouseUp, MouseWheel, PreviewDragEnter, PreviewDragLeave, PreviewDragOver, PreviewDrop, PreviewGiveFeedback, PreviewGotKeyboardFocus, PreviewKeyDown, PreviewKeyUp, PreviewLostKeyboardFocus, PreviewMouseDown, PreviewMouseLeftButtonDown, PreviewMouseLeftButtonUp, PreviewMouseMove, PreviewMouseRightButtonDown, PreviewMouseRightButtonUp, PreviewMouseUp, PreviewMouseWheel, PreviewQueryContinueDrag, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, PreviewTextInput, PreviewTouchDown, PreviewTouchMove, PreviewTouchUp, QueryContinueDrag, QueryCursor, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp, TextInput, TouchDown, TouchEnter, TouchLeave, TouchMove, TouchUp |
| `ContextMenu` | Closed, CustomPopupPlacementCallback, HasDropShadow, HorizontalOffset, IsOpen, Opened, Placement, PlacementRectangle, PlacementTarget, StaysOpen, VerticalOffset |
| `ContextMenuService` | ContextMenu, ContextMenuClosing, ContextMenuOpening, HasDropShadow, HorizontalOffset, IsEnabled, Placement, PlacementRectangle, PlacementTarget, ShowOnDisabled, VerticalOffset |
| `Control` | MouseDoubleClick, PreviewMouseDoubleClick |
| `DataGrid` | AddingNewItem, AreRowDetailsFrozen, AutoGeneratedColumns, AutoGeneratingColumn, BeginningEdit, CanUserSortColumns, CellEditEnding, ClipboardCopyMode, ColumnDisplayIndexChanged, ColumnHeaderDragCompleted, ColumnHeaderDragDelta, ColumnHeaderDragStarted, ColumnHeaderHeight, ColumnReordered, ColumnReordering, ColumnWidth, CopyingRowClipboardContent, CurrentCell, CurrentCellChanged, CurrentColumn, CurrentItem, FrozenColumnCount, GridLinesVisibility, InitializingNewItem, LoadingRow, LoadingRowDetails, MaxColumnWidth, MinColumnWidth, MinRowHeight, PreparingCellForEdit, RowDetailsVisibilityChanged, RowDetailsVisibilityMode, RowEditEnding, RowHeaderWidth, RowHeight, RowValidationRules, SelectedCellsChanged, SelectionUnit, Sorting, UnloadingRow, UnloadingRowDetails |
| `DataGridCheckBoxColumn` | IsThreeState |
| `DataGridColumn` | CanUserReorder, ClipboardContentBinding, CopyingCellClipboardContent, DisplayIndex, PastingCellClipboardContent, SortDirection, SortMemberPath |
| `DataGridComboBoxColumn` | SelectedValueBinding, TextBinding |
| `DataGridHyperlinkColumn` | ContentBinding, TargetName |
| `DataGridTextColumn` | FontSize |
| `DatePicker` | BlackoutDates, CalendarClosed, CalendarOpened, DateValidationError, DisplayDate, DisplayDateEnd, DisplayDateStart, FirstDayOfWeek, IsDropDownOpen, IsTodayHighlighted, SelectedDateFormat, Text |
| `EventManager` | RoutedEventsForOwner |
| `Expander` | Collapsed, ExpandDirection, Expanded |
| `FocusManager` | FocusedElement, GotFocus, IsFocusScope, LostFocus |
| `FrameworkContentElement` | ContextMenu, ContextMenuClosing, ContextMenuOpening, Cursor, ForceCursor, Initialized, InputScope, Loaded, Name, Tag, ToolTip, ToolTipClosing, ToolTipOpening, Unloaded |
| `FrameworkElement` | ContextMenuClosing, ContextMenuOpening, Cursor, ForceCursor, Initialized, InputScope, RequestBringIntoView, SizeChanged, Tag, ToolTipClosing, ToolTipOpening, Unloaded |
| `Freezable` | Changed |
| `GridView` | AllowsColumnReorder, ColumnCollection, ColumnHeaderContextMenu, ColumnHeaderStringFormat, ColumnHeaderToolTip |
| `GridViewColumn` | DisplayMemberBinding |
| `InkCanvas` | ActiveEditingModeChanged, Bottom, Children, DefaultDrawingAttributes, DefaultDrawingAttributesReplaced, DefaultStylusPointDescription, EditingMode, EditingModeChanged, EditingModeInverted, EditingModeInvertedChanged, EraserShape, Gesture, Left, MoveEnabled, PreferredPasteFormats, ResizeEnabled, Right, SelectionChanged, SelectionChanging, SelectionMoved, SelectionMoving, SelectionResized, SelectionResizing, StrokeCollected, StrokeErased, StrokeErasing, Strokes, StrokesReplaced, Top, UseCustomCursor |
| `InputMethod` | HandwritingState, ImeConversionMode, ImeSentenceMode, ImeState, InputScope, IsInputMethodEnabled, IsInputMethodSuspended, MicrophoneState, PreferredImeConversionMode, PreferredImeSentenceMode, PreferredImeState, SpeechMode, StateChanged |
| `ItemsControl` | AlternationCount, IsTextSearchCaseSensitive, IsTextSearchEnabled |
| `KeyboardNavigation` | AcceptsReturn, ControlTabNavigation, DirectionalNavigation, IsTabStop, TabIndex, TabNavigation |
| `Label` | Target |
| `ListBoxItem` | IsSelected, Selected, Unselected |
| `MediaElement` | Balance, BufferingEnded, BufferingStarted, Clock, IsMuted, LoadedBehavior, MediaEnded, MediaFailed, MediaOpened, Position, ScriptCommand, ScrubbingEnabled, Source, SpeedRatio, Stretch, StretchDirection, UnloadedBehavior, Volume |
| `MediaPlayer` | Balance, BufferingEnded, BufferingStarted, Clock, IsMuted, MediaEnded, MediaFailed, MediaOpened, Position, ScriptCommand, ScrubbingEnabled, SpeedRatio, Volume |
| `Menu` | IsMainMenu |
| `MenuItem` | Checked, IsSubmenuOpen, StaysOpenOnClick, SubmenuClosed, SubmenuOpened, Unchecked |
| `PasswordBox` | IsInactiveSelectionHighlightEnabled, MaxLength, Password, PasswordChanged, PasswordChar |
| `Popup` | AllowsTransparency, CustomPopupPlacementCallback, PlacementRectangle, PopupAnimation |
| `RadioButton` | GroupName |
| `ScrollBar` | Scroll, ViewportSize |
| `Selector` | IsSelected, Selected, Unselected |
| `Slider` | AutoToolTipPlacement, AutoToolTipPrecision, Delay, Interval, IsDirectionReversed, IsMoveToPointEnabled, IsSelectionRangeEnabled, IsSnapToTickEnabled, SelectionEnd, SelectionStart, Ticks |
| `Stylus` | GotStylusCapture, IsFlicksEnabled, IsPressAndHoldEnabled, IsTapFeedbackEnabled, IsTouchFeedbackEnabled, LostStylusCapture, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp |
| `TextBox` | CaretIndex, CharacterCasing, MaxLines, MinLines, SelectedText, SelectionLength, SelectionStart, TextAlignment |
| `TextBoxBase` | AcceptsTab, AutoWordSelection, IsInactiveSelectionHighlightEnabled, IsReadOnlyCaretVisible, IsUndoEnabled, SelectionChanged, UndoLimit |
| `TextSearch` | Text, TextPath |
| `ToggleButton` | Checked, Indeterminate, Unchecked |
| `ToolBar` | Band, BandIndex, IsOverflowOpen, OverflowMode |
| `ToolBarTray` | IsLocked, IsLocked |
| `ToolTip` | Closed, CustomPopupPlacementCallback, HasDropShadow, HorizontalOffset, IsOpen, Opened, Placement, PlacementRectangle, PlacementTarget, ShowsToolTipOnKeyboardFocus, StaysOpen, VerticalOffset |
| `ToolTipService` | BetweenShowDelay, HasDropShadow, HorizontalOffset, InitialShowDelay, IsEnabled, Placement, PlacementRectangle, PlacementTarget, ShowDuration, ShowOnDisabled, ShowsToolTipOnKeyboardFocus, ToolTip, ToolTipClosing, ToolTipOpening, VerticalOffset |
| `TreeViewItem` | Collapsed, Expanded, Selected, Unselected |
| `UIElement` | AllowDrop, DragEnter, DragLeave, DragOver, Drop, Focusable, FocusableChanged, GiveFeedback, GotFocus, GotKeyboardFocus, GotMouseCapture, GotStylusCapture, GotTouchCapture, IsEnabledChanged, IsHitTestVisible, IsHitTestVisibleChanged, IsKeyboardFocusWithinChanged, IsKeyboardFocusedChanged, IsManipulationEnabled, IsMouseCaptureWithinChanged, IsMouseCapturedChanged, IsMouseDirectlyOverChanged, IsStylusCaptureWithinChanged, IsStylusCapturedChanged, IsStylusDirectlyOverChanged, IsVisibleChanged, KeyDown, KeyUp, LayoutUpdated, LostFocus, LostKeyboardFocus, LostMouseCapture, LostStylusCapture, LostTouchCapture, ManipulationBoundaryFeedback, ManipulationCompleted, ManipulationDelta, ManipulationInertiaStarting, ManipulationStarted, ManipulationStarting, MouseDown, MouseEnter, MouseLeave, MouseLeftButtonDown, MouseLeftButtonUp, MouseMove, MouseRightButtonDown, MouseRightButtonUp, MouseUp, MouseWheel, PreviewDragEnter, PreviewDragLeave, PreviewDragOver, PreviewDrop, PreviewGiveFeedback, PreviewGotKeyboardFocus, PreviewKeyDown, PreviewKeyUp, PreviewLostKeyboardFocus, PreviewMouseDown, PreviewMouseLeftButtonDown, PreviewMouseLeftButtonUp, PreviewMouseMove, PreviewMouseRightButtonDown, PreviewMouseRightButtonUp, PreviewMouseUp, PreviewMouseWheel, PreviewQueryContinueDrag, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, PreviewTextInput, PreviewTouchDown, PreviewTouchMove, PreviewTouchUp, QueryContinueDrag, QueryCursor, RenderSize, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp, TextInput, TouchDown, TouchEnter, TouchLeave, TouchMove, TouchUp |
| `VisualTreeHelper` | XSnappingGuidelines, YSnappingGuidelines |
| `WebBrowser` | LoadCompleted, Navigated, Navigating, ObjectForScripting |

### Styles and resources (#483)

Types (14): `ComponentResourceKey`, `DynamicResource`, `EventSetter`, `ResourceDictionary`, `Setter`, `StaticResource`, `Style`, `StyleSelector`, `ThemeDictionary`, `x:Array`, `x:Null`, `x:Reference`, `x:Static`, `x:Type`

| members (53) of | |
|---|---|
| `Calendar` | CalendarButtonStyle, CalendarDayButtonStyle, CalendarItemStyle |
| `ComponentResourceKey` | ResourceId, TypeInTargetAssembly |
| `DataGrid` | CellStyle, ColumnHeaderStyle, DragIndicatorStyle, DropLocationIndicatorStyle, RowHeaderStyle, RowStyle, RowStyleSelector |
| `DataGridBoundColumn` | EditingElementStyle, ElementStyle |
| `DataGridColumn` | CellStyle, DragIndicatorStyle, HeaderStyle |
| `DataGridComboBoxColumn` | EditingElementStyle, ElementStyle |
| `DataGridRow` | HeaderStyle |
| `DatePicker` | CalendarStyle |
| `DynamicResource` | ResourceKey |
| `EventSetter` | Event, HandledEventsToo, Handler |
| `FrameworkContentElement` | FocusVisualStyle, OverridesDefaultStyle |
| `FrameworkElement` | FocusVisualStyle, OverridesDefaultStyle |
| `FrameworkTemplate` | Resources |
| `GridSplitter` | PreviewStyle |
| `GridView` | ColumnHeaderContainerStyle |
| `GridViewColumn` | HeaderContainerStyle |
| `GridViewHeaderRowPresenter` | ColumnHeaderContainerStyle |
| `GroupStyle` | ContainerStyle, ContainerStyleSelector |
| `HierarchicalDataTemplate` | ItemContainerStyle, ItemContainerStyleSelector |
| `ItemsControl` | ItemContainerStyle, ItemContainerStyleSelector |
| `ResourceDictionary` | DeferrableContent, InvalidatesImplicitDataTemplateResources, MergedDictionaries, Source |
| `Setter` | Property, TargetName, Value |
| `StaticResource` | ResourceKey |
| `Style` | BasedOn, Resources, Setters, TargetType |
| `ThemeDictionary` | AssemblyName |

### Data bindings (#484)

Types (16): `AlternationConverter`, `Binding`, `BindingGroup`, `BooleanToVisibilityConverter`, `CollectionContainer`, `CollectionViewSource`, `DataErrorValidationRule`, `ExceptionValidationRule`, `MultiBinding`, `NotifyDataErrorValidationRule`, `ObjectDataProvider`, `PriorityBinding`, `PropertyGroupDescription`, `RelativeSource`, `XmlDataProvider`, `XmlNamespaceMapping`

| members (122) of | |
|---|---|
| `Binding` | AsyncState, BindsDirectlyToSource, Converter, ConverterCulture, ConverterParameter, ElementName, IsAsync, Mode, NotifyOnSourceUpdated, NotifyOnTargetUpdated, NotifyOnValidationError, Path, RelativeSource, Source, SourceUpdated, TargetUpdated, UpdateSourceExceptionFilter, UpdateSourceTrigger, ValidatesOnDataErrors, ValidatesOnExceptions, ValidatesOnNotifyDataErrors, ValidationRules, XPath, XmlNamespaceManager |
| `BindingBase` | BindingGroupName, Delay, FallbackValue, StringFormat, TargetNullValue |
| `BindingGroup` | BindingExpressions, Name, NotifyOnValidationError, SharesProposedValues, ValidatesOnNotifyDataError, ValidationErrors, ValidationRules |
| `CollectionContainer` | Collection |
| `CollectionViewSource` | CollectionViewType, Culture, Filter, GroupDescriptions, IsLiveFilteringRequested, IsLiveGroupingRequested, IsLiveSortingRequested, LiveFilteringProperties, LiveGroupingProperties, LiveSortingProperties, SortDescriptions, Source |
| `ContentControl` | ContentStringFormat |
| `ContentPresenter` | ContentStringFormat |
| `DataGridColumn` | HeaderStringFormat |
| `DataGridComboBoxColumn` | DisplayMemberPath, ItemsSource, SelectedValuePath |
| `DataSourceProvider` | DataChanged, IsInitialLoadEnabled |
| `FrameworkContentElement` | BindingGroup, DataContext, DataContextChanged, SourceUpdated, TargetUpdated |
| `FrameworkElement` | BindingGroup, DataContext, DataContextChanged, SourceUpdated, TargetUpdated |
| `GridViewColumn` | HeaderStringFormat |
| `GroupStyle` | HeaderStringFormat |
| `HeaderedContentControl` | HeaderStringFormat |
| `HeaderedItemsControl` | HeaderStringFormat |
| `HierarchicalDataTemplate` | ItemBindingGroup, ItemStringFormat, ItemsSource |
| `ItemsControl` | DisplayMemberPath, ItemBindingGroup, ItemStringFormat, ItemsSource |
| `MultiBinding` | Bindings, Converter, ConverterCulture, ConverterParameter, Mode, NotifyOnSourceUpdated, NotifyOnTargetUpdated, NotifyOnValidationError, UpdateSourceExceptionFilter, UpdateSourceTrigger, ValidatesOnDataErrors, ValidatesOnExceptions, ValidatesOnNotifyDataErrors, ValidationRules |
| `ObjectDataProvider` | IsAsynchronous, MethodName, ObjectInstance, ObjectType |
| `PriorityBinding` | Bindings |
| `PropertyGroupDescription` | Converter, PropertyName, StringComparison |
| `RelativeSource` | AncestorLevel, AncestorType, Mode |
| `Selector` | IsSynchronizedWithCurrentItem, SelectedItem, SelectedValue, SelectedValuePath |
| `TabControl` | ContentStringFormat |
| `TreeView` | SelectedValuePath |
| `Validation` | Error, Errors, ValidationAdornerSite, ValidationAdornerSiteFor |
| `ValidationRule` | ValidatesOnTargetUpdated, ValidationStep |
| `XmlDataProvider` | Document, IsAsynchronous, Source, XPath, XmlNamespaceManager |
| `XmlNamespaceMapping` | Prefix, Uri |

### Commands (#485)

Types (5): `CommandBinding`, `KeyBinding`, `MouseBinding`, `RoutedCommand`, `RoutedUICommand`

| members (31) of | |
|---|---|
| `ButtonBase` | Command, CommandParameter, CommandTarget |
| `CommandBinding` | CanExecute, Command, Executed, PreviewCanExecute, PreviewExecuted |
| `ContentElement` | CommandBindings, InputBindings |
| `Hyperlink` | Command, CommandParameter, CommandTarget |
| `InputBinding` | Command, CommandParameter, CommandTarget, Gesture |
| `KeyBinding` | Key, Modifiers |
| `MenuItem` | Command, CommandParameter, CommandTarget |
| `MouseBinding` | MouseAction |
| `RoutedCommand` | CanExecuteChanged, InputGestures |
| `RoutedUICommand` | Text |
| `ThumbButtonInfo` | Command, CommandParameter, CommandTarget |
| `UIElement` | CommandBindings, InputBindings |

### Templates (#486)

Types (43): `AdornedElementPlaceholder`, `AdornerDecorator`, `BorderGapMaskConverter`, `BulletDecorator`, `CalendarButton`, `CalendarDayButton`, `CalendarItem`, `ContentPresenter`, `ControlTemplate`, `DataGridCell`, `DataGridCellsPanel`, `DataGridCellsPresenter`, `DataGridColumnHeader`, `DataGridColumnHeadersPresenter`, `DataGridDetailsPresenter`, `DataGridRow`, `DataGridRowHeader`, `DataGridRowsPresenter`, `DataTemplate`, `DataTemplateKey`, `DataTemplateSelector`, `DatePickerTextBox`, `GridViewColumnHeader`, `GridViewHeaderRowPresenter`, `GridViewRowPresenter`, `GroupItem`, `GroupStyle`, `HierarchicalDataTemplate`, `ItemContainerTemplate`, `ItemContainerTemplateKey`, `ItemsPanelTemplate`, `ItemsPresenter`, `MenuScrollingVisibilityConverter`, `ResizeGrip`, `ScrollContentPresenter`, `SelectiveScrollingGrid`, `TabPanel`, `TemplateBinding`, `Thumb`, `TickBar`, `ToolBarOverflowPanel`, `ToolBarPanel`, `Track`

| members (119) of | |
|---|---|
| `AdornedElementPlaceholder` | Child |
| `BulletDecorator` | Bullet |
| `ContentControl` | ContentTemplate, ContentTemplateSelector |
| `ContentPresenter` | Content, ContentSource, ContentTemplate, ContentTemplateSelector, RecognizesAccessKey |
| `Control` | Template |
| `ControlTemplate` | TargetType |
| `DataGrid` | RowDetailsTemplate, RowDetailsTemplateSelector, RowHeaderTemplate, RowHeaderTemplateSelector, RowValidationErrorTemplate |
| `DataGridCell` | IsEditing, IsSelected, Selected, Unselected |
| `DataGridColumn` | HeaderTemplate, HeaderTemplateSelector |
| `DataGridColumnHeader` | SeparatorBrush, SeparatorVisibility |
| `DataGridRow` | DetailsTemplate, DetailsTemplateSelector, DetailsVisibility, Header, HeaderTemplate, HeaderTemplateSelector, IsSelected, Item, ItemsPanel, Selected, Unselected, ValidationErrorTemplate |
| `DataGridRowHeader` | SeparatorBrush, SeparatorVisibility |
| `DataGridTemplateColumn` | CellEditingTemplate, CellEditingTemplateSelector, CellTemplate, CellTemplateSelector |
| `DataTemplate` | DataType |
| `FrameworkTemplate` | Template, VisualTree |
| `GridView` | ColumnHeaderTemplate, ColumnHeaderTemplateSelector |
| `GridViewColumn` | CellTemplate, CellTemplateSelector, HeaderTemplate, HeaderTemplateSelector |
| `GridViewHeaderRowPresenter` | AllowsColumnReorder, ColumnHeaderContextMenu, ColumnHeaderStringFormat, ColumnHeaderTemplate, ColumnHeaderTemplateSelector, ColumnHeaderToolTip |
| `GridViewRowPresenter` | Content |
| `GridViewRowPresenterBase` | Columns |
| `GroupStyle` | AlternationCount, HeaderTemplate, HeaderTemplateSelector, HidesIfEmpty, Panel |
| `HeaderedContentControl` | HeaderTemplate, HeaderTemplateSelector |
| `HeaderedItemsControl` | HeaderTemplate, HeaderTemplateSelector |
| `HierarchicalDataTemplate` | AlternationCount, ItemTemplate, ItemTemplateSelector |
| `ItemsControl` | GroupStyle, GroupStyleSelector, ItemTemplate, ItemTemplateSelector, ItemsPanel |
| `MenuBase` | ItemContainerTemplateSelector, UsesItemContainerTemplate |
| `MenuItem` | ItemContainerTemplateSelector, UsesItemContainerTemplate |
| `Page` | Template |
| `ScrollContentPresenter` | CanContentScroll, CanHorizontallyScroll, CanVerticallyScroll, ScrollOwner |
| `SelectiveScrollingGrid` | SelectiveScrollingOrientation |
| `StatusBar` | ItemContainerTemplateSelector, UsesItemContainerTemplate |
| `TabControl` | ContentTemplate, ContentTemplateSelector |
| `TemplateBinding` | Converter, ConverterParameter, Property |
| `TemplateKey` | DataType |
| `Thumb` | DragCompleted, DragDelta, DragStarted |
| `TickBar` | Fill, IsDirectionReversed, IsSelectionRangeEnabled, Maximum, Minimum, Placement, ReservedSpace, SelectionEnd, SelectionStart, TickFrequency, Ticks |
| `ToolBarOverflowPanel` | WrapWidth |
| `Track` | DecreaseRepeatButton, IncreaseRepeatButton, IsDirectionReversed, Maximum, Minimum, Orientation, Thumb, Value, ViewportSize |
| `Validation` | ErrorTemplate |

### Triggers, visual states and animations (#487)

Types (125): `BackEase`, `BeginStoryboard`, `BooleanAnimationUsingKeyFrames`, `BounceEase`, `ByteAnimation`, `ByteAnimationUsingKeyFrames`, `CharAnimationUsingKeyFrames`, `CircleEase`, `ColorAnimation`, `ColorAnimationUsingKeyFrames`, `Condition`, `CubicEase`, `DataTrigger`, `DecimalAnimation`, `DecimalAnimationUsingKeyFrames`, `DiscreteBooleanKeyFrame`, `DiscreteByteKeyFrame`, `DiscreteCharKeyFrame`, `DiscreteColorKeyFrame`, `DiscreteDecimalKeyFrame`, `DiscreteDoubleKeyFrame`, `DiscreteInt16KeyFrame`, `DiscreteInt32KeyFrame`, `DiscreteInt64KeyFrame`, `DiscreteMatrixKeyFrame`, `DiscreteObjectKeyFrame`, `DiscretePointKeyFrame`, `DiscreteRectKeyFrame`, `DiscreteSingleKeyFrame`, `DiscreteSizeKeyFrame`, `DiscreteStringKeyFrame`, `DiscreteThicknessKeyFrame`, `DiscreteVectorKeyFrame`, `DoubleAnimation`, `DoubleAnimationUsingKeyFrames`, `DoubleAnimationUsingPath`, `EasingByteKeyFrame`, `EasingColorKeyFrame`, `EasingDecimalKeyFrame`, `EasingDoubleKeyFrame`, `EasingInt16KeyFrame`, `EasingInt32KeyFrame`, `EasingInt64KeyFrame`, `EasingPointKeyFrame`, `EasingRectKeyFrame`, `EasingSingleKeyFrame`, `EasingSizeKeyFrame`, `EasingThicknessKeyFrame`, `EasingVectorKeyFrame`, `ElasticEase`, `EventTrigger`, `ExponentialEase`, `Int16Animation`, `Int16AnimationUsingKeyFrames`, `Int32Animation`, `Int32AnimationUsingKeyFrames`, `Int64Animation`, `Int64AnimationUsingKeyFrames`, `KeySpline`, `LinearByteKeyFrame`, `LinearColorKeyFrame`, `LinearDecimalKeyFrame`, `LinearDoubleKeyFrame`, `LinearInt16KeyFrame`, `LinearInt32KeyFrame`, `LinearInt64KeyFrame`, `LinearPointKeyFrame`, `LinearRectKeyFrame`, `LinearSingleKeyFrame`, `LinearSizeKeyFrame`, `LinearThicknessKeyFrame`, `LinearVectorKeyFrame`, `MatrixAnimationUsingKeyFrames`, `MatrixAnimationUsingPath`, `MediaTimeline`, `MultiDataTrigger`, `MultiTrigger`, `ObjectAnimationUsingKeyFrames`, `ParallelTimeline`, `PauseStoryboard`, `PointAnimation`, `PointAnimationUsingKeyFrames`, `PointAnimationUsingPath`, `PowerEase`, `QuadraticEase`, `QuarticEase`, `QuinticEase`, `RectAnimation`, `RectAnimationUsingKeyFrames`, `RemoveStoryboard`, `ResumeStoryboard`, `SeekStoryboard`, `SetStoryboardSpeedRatio`, `SineEase`, `SingleAnimation`, `SingleAnimationUsingKeyFrames`, `SizeAnimation`, `SizeAnimationUsingKeyFrames`, `SkipStoryboardToFill`, `SoundPlayerAction`, `SplineByteKeyFrame`, `SplineColorKeyFrame`, `SplineDecimalKeyFrame`, `SplineDoubleKeyFrame`, `SplineInt16KeyFrame`, `SplineInt32KeyFrame`, `SplineInt64KeyFrame`, `SplinePointKeyFrame`, `SplineRectKeyFrame`, `SplineSingleKeyFrame`, `SplineSizeKeyFrame`, `SplineThicknessKeyFrame`, `SplineVectorKeyFrame`, `StopStoryboard`, `Storyboard`, `StringAnimationUsingKeyFrames`, `ThicknessAnimation`, `ThicknessAnimationUsingKeyFrames`, `Trigger`, `VectorAnimation`, `VectorAnimationUsingKeyFrames`, `VisualState`, `VisualStateGroup`, `VisualStateManager`, `VisualTransition`

| members (271) of | |
|---|---|
| `BackEase` | Amplitude |
| `BeginStoryboard` | HandoffBehavior, Name, Storyboard |
| `BooleanAnimationUsingKeyFrames` | KeyFrames |
| `BooleanKeyFrame` | KeyTime, Value |
| `BounceEase` | Bounces, Bounciness |
| `ByteAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `ByteAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `ByteKeyFrame` | KeyTime, Value |
| `CharAnimationUsingKeyFrames` | KeyFrames |
| `CharKeyFrame` | KeyTime, Value |
| `ColorAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `ColorAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `ColorKeyFrame` | KeyTime, Value |
| `Condition` | Binding, Property, SourceName, Value |
| `ControlTemplate` | Triggers |
| `ControllableStoryboardAction` | BeginStoryboardName |
| `DataTemplate` | Triggers |
| `DataTrigger` | Binding, Setters, Value |
| `DecimalAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `DecimalAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `DecimalKeyFrame` | KeyTime, Value |
| `DoubleAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `DoubleAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `DoubleAnimationUsingPath` | IsAdditive, IsCumulative, PathGeometry, Source |
| `DoubleKeyFrame` | KeyTime, Value |
| `EasingByteKeyFrame` | EasingFunction |
| `EasingColorKeyFrame` | EasingFunction |
| `EasingDecimalKeyFrame` | EasingFunction |
| `EasingDoubleKeyFrame` | EasingFunction |
| `EasingFunctionBase` | EasingMode |
| `EasingInt16KeyFrame` | EasingFunction |
| `EasingInt32KeyFrame` | EasingFunction |
| `EasingInt64KeyFrame` | EasingFunction |
| `EasingPointKeyFrame` | EasingFunction |
| `EasingRectKeyFrame` | EasingFunction |
| `EasingSingleKeyFrame` | EasingFunction |
| `EasingSizeKeyFrame` | EasingFunction |
| `EasingThicknessKeyFrame` | EasingFunction |
| `EasingVectorKeyFrame` | EasingFunction |
| `ElasticEase` | Oscillations, Springiness |
| `EventTrigger` | Actions, RoutedEvent, SourceName |
| `ExponentialEase` | Exponent |
| `FrameworkElement` | Triggers |
| `Int16Animation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `Int16AnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `Int16KeyFrame` | KeyTime, Value |
| `Int32Animation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `Int32AnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `Int32KeyFrame` | KeyTime, Value |
| `Int64Animation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `Int64AnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `Int64KeyFrame` | KeyTime, Value |
| `KeySpline` | ControlPoint1, ControlPoint2 |
| `MatrixAnimationUsingKeyFrames` | KeyFrames |
| `MatrixAnimationUsingPath` | DoesRotateWithTangent, IsAdditive, IsAngleCumulative, IsOffsetCumulative, PathGeometry |
| `MatrixKeyFrame` | KeyTime, Value |
| `MediaTimeline` | Source |
| `MultiDataTrigger` | Conditions, Setters |
| `MultiTrigger` | Conditions, Setters |
| `ObjectAnimationUsingKeyFrames` | KeyFrames |
| `ObjectKeyFrame` | KeyTime, Value |
| `ParallelTimeline` | SlipBehavior |
| `PointAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `PointAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `PointAnimationUsingPath` | IsAdditive, IsCumulative, PathGeometry |
| `PointKeyFrame` | KeyTime, Value |
| `PowerEase` | Power |
| `RectAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `RectAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `RectKeyFrame` | KeyTime, Value |
| `SeekStoryboard` | Offset, Origin |
| `SetStoryboardSpeedRatio` | SpeedRatio |
| `SingleAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `SingleAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `SingleKeyFrame` | KeyTime, Value |
| `SizeAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `SizeAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `SizeKeyFrame` | KeyTime, Value |
| `SoundPlayerAction` | Source |
| `SplineByteKeyFrame` | KeySpline |
| `SplineColorKeyFrame` | KeySpline |
| `SplineDecimalKeyFrame` | KeySpline |
| `SplineDoubleKeyFrame` | KeySpline |
| `SplineInt16KeyFrame` | KeySpline |
| `SplineInt32KeyFrame` | KeySpline |
| `SplineInt64KeyFrame` | KeySpline |
| `SplinePointKeyFrame` | KeySpline |
| `SplineRectKeyFrame` | KeySpline |
| `SplineSingleKeyFrame` | KeySpline |
| `SplineSizeKeyFrame` | KeySpline |
| `SplineThicknessKeyFrame` | KeySpline |
| `SplineVectorKeyFrame` | KeySpline |
| `Storyboard` | Target, TargetName, TargetProperty |
| `StringAnimationUsingKeyFrames` | KeyFrames |
| `StringKeyFrame` | KeyTime, Value |
| `Style` | Triggers |
| `ThicknessAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `ThicknessAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `ThicknessKeyFrame` | KeyTime, Value |
| `Timeline` | AccelerationRatio, AutoReverse, BeginTime, Completed, CurrentGlobalSpeedInvalidated, CurrentStateInvalidated, CurrentTimeInvalidated, DecelerationRatio, DesiredFrameRate, Duration, FillBehavior, Name, RemoveRequested, RepeatBehavior, SpeedRatio |
| `TimelineGroup` | Children |
| `Trigger` | Property, Setters, SourceName, Value |
| `TriggerBase` | EnterActions, ExitActions |
| `VectorAnimation` | By, EasingFunction, From, IsAdditive, IsCumulative, To |
| `VectorAnimationUsingKeyFrames` | IsAdditive, IsCumulative, KeyFrames |
| `VectorKeyFrame` | KeyTime, Value |
| `VisualState` | Name, Storyboard |
| `VisualStateGroup` | CurrentStateChanged, CurrentStateChanging, Name |
| `VisualStateManager` | CustomVisualStateManager, VisualStateGroups |
| `VisualTransition` | From, GeneratedDuration, GeneratedEasingFunction, Storyboard, To |

### Shapes, brushes, transforms and effects (#488)

Types (46): `ArcSegment`, `BezierSegment`, `BitmapCacheBrush`, `BlurEffect`, `CombinedGeometry`, `DashStyle`, `DrawingBrush`, `DrawingGroup`, `DrawingImage`, `DropShadowEffect`, `Ellipse`, `EllipseGeometry`, `GeneralTransformGroup`, `GeometryDrawing`, `GeometryGroup`, `GradientStop`, `ImageBrush`, `ImageDrawing`, `Line`, `LineGeometry`, `LineSegment`, `LinearGradientBrush`, `MatrixTransform`, `Path`, `PathFigure`, `PathGeometry`, `Pen`, `PixelShader`, `PolyBezierSegment`, `PolyLineSegment`, `PolyQuadraticBezierSegment`, `Polygon`, `Polyline`, `QuadraticBezierSegment`, `RadialGradientBrush`, `Rectangle`, `RectangleGeometry`, `RotateTransform`, `ScaleTransform`, `SkewTransform`, `SolidColorBrush`, `StreamGeometry`, `TransformGroup`, `TranslateTransform`, `VideoDrawing`, `VisualBrush`

| members (188) of | |
|---|---|
| `AccessText` | Background, Foreground |
| `AnchoredBlock` | BorderBrush |
| `ArcSegment` | IsLargeArc, Point, RotationAngle, Size, SweepDirection |
| `BezierSegment` | Point1, Point2, Point3 |
| `BitmapCacheBrush` | AutoLayoutContent, BitmapCache, Target |
| `Block` | BorderBrush |
| `BlurEffect` | KernelType, Radius, RenderingBias |
| `Border` | BorderBrush, CornerRadius |
| `Brush` | Opacity, RelativeTransform, Transform |
| `BulletDecorator` | Background |
| `CombinedGeometry` | Geometry1, Geometry2, GeometryCombineMode |
| `Control` | BorderBrush |
| `DashStyle` | Dashes, Offset |
| `DataGrid` | AlternatingRowBackground, HorizontalGridLinesBrush, RowBackground, VerticalGridLinesBrush |
| `DataGridTextColumn` | Foreground |
| `DrawingBrush` | Drawing |
| `DrawingGroup` | BitmapEffect, BitmapEffectInput, Children, ClipGeometry, GuidelineSet, Opacity, OpacityMask, Transform |
| `DrawingImage` | Drawing |
| `DropShadowEffect` | BlurRadius, Color, Direction, Opacity, RenderingBias, ShadowDepth |
| `EllipseGeometry` | Center, RadiusX, RadiusY |
| `FlowDocument` | Background, Foreground |
| `FlowDocumentPageViewer` | SelectionBrush, SelectionOpacity |
| `FlowDocumentReader` | SelectionBrush, SelectionOpacity |
| `FlowDocumentScrollViewer` | SelectionBrush, SelectionOpacity |
| `GeneralTransformGroup` | Children |
| `Geometry` | Transform |
| `GeometryDrawing` | Brush, Geometry, Pen |
| `GeometryGroup` | Children, FillRule |
| `GradientBrush` | ColorInterpolationMode, GradientStops, MappingMode, SpreadMethod |
| `GradientStop` | Color, Offset |
| `ImageBrush` | ImageSource |
| `ImageDrawing` | ImageSource, Rect |
| `InkCanvas` | Background |
| `Line` | X1, X2, Y1, Y2 |
| `LineGeometry` | EndPoint, StartPoint |
| `LineSegment` | Point |
| `LinearGradientBrush` | EndPoint, StartPoint |
| `ListItem` | BorderBrush |
| `MatrixTransform` | Matrix |
| `PasswordBox` | CaretBrush, SelectionBrush, SelectionOpacity, SelectionTextBrush |
| `Path` | Data |
| `PathFigure` | IsClosed, IsFilled, Segments, StartPoint |
| `PathGeometry` | Figures, FillRule |
| `PathSegment` | IsSmoothJoin, IsStroked |
| `Pen` | Brush, DashCap, DashStyle, EndLineCap, LineJoin, MiterLimit, StartLineCap, Thickness |
| `PixelShader` | ShaderRenderMode, UriSource |
| `PolyBezierSegment` | Points |
| `PolyLineSegment` | Points |
| `PolyQuadraticBezierSegment` | Points |
| `Polygon` | FillRule, Points |
| `Polyline` | FillRule, Points |
| `QuadraticBezierSegment` | Point1, Point2 |
| `RadialGradientBrush` | Center, GradientOrigin, RadiusX, RadiusY |
| `Rectangle` | RadiusX, RadiusY |
| `RectangleGeometry` | RadiusX, RadiusY, Rect |
| `RotateTransform` | Angle, CenterX, CenterY |
| `ScaleTransform` | CenterX, CenterY, ScaleX, ScaleY |
| `Shape` | Fill, Stretch, Stroke, StrokeDashArray, StrokeDashCap, StrokeDashOffset, StrokeEndLineCap, StrokeLineJoin, StrokeMiterLimit, StrokeStartLineCap, StrokeThickness |
| `SkewTransform` | AngleX, AngleY, CenterX, CenterY |
| `SolidColorBrush` | Color |
| `StreamGeometry` | FillRule |
| `TableCell` | BorderBrush |
| `TableColumn` | Background |
| `TextBoxBase` | CaretBrush, SelectionBrush, SelectionOpacity, SelectionTextBrush |
| `TextEffect` | Clip, Foreground |
| `TextElement` | Background, Foreground, Foreground |
| `TileBrush` | AlignmentX, AlignmentY, Stretch, TileMode, Viewbox, ViewboxUnits, Viewport, ViewportUnits |
| `TransformGroup` | Children |
| `TranslateTransform` | X, Y |
| `UIElement` | Clip, Effect, Opacity, OpacityMask, RenderTransform, RenderTransformOrigin |
| `VideoDrawing` | Player, Rect |
| `VisualBrush` | AutoLayoutContent, Visual |
| `WindowChrome` | CornerRadius |

### Text (#489)

Types (23): `AccessText`, `BlockUIContainer`, `DocumentPageView`, `DocumentViewer`, `Figure`, `Floater`, `FlowDocument`, `FlowDocumentPageViewer`, `FlowDocumentReader`, `FlowDocumentScrollViewer`, `InlineUIContainer`, `List`, `ListItem`, `Paragraph`, `Section`, `Table`, `TableCell`, `TableColumn`, `TableRow`, `TableRowGroup`, `TextDecoration`, `TextEffect`, `ZoomPercentageConverter`

| members (260) of | |
|---|---|
| `AccessText` | BaselineOffset, FontSize, LineHeight, LineStackingStrategy, Text, TextAlignment, TextDecorations, TextEffects, TextTrimming, TextWrapping |
| `AnchoredBlock` | Blocks, LineHeight, LineStackingStrategy, TextAlignment |
| `Block` | BreakColumnBefore, BreakPageBefore, ClearFloaters, IsHyphenationEnabled, IsHyphenationEnabled, LineHeight, LineHeight, LineStackingStrategy, LineStackingStrategy, SiblingBlocks, TextAlignment, TextAlignment |
| `BlockUIContainer` | Child |
| `DocumentPageView` | DocumentPaginator, PageConnected, PageDisconnected, PageNumber, Stretch, StretchDirection |
| `DocumentViewer` | HorizontalOffset, HorizontalPageSpacing, MaxPagesAcross, ShowPageBorders, VerticalOffset, VerticalPageSpacing, Zoom |
| `DocumentViewerBase` | Document, IsMasterPage, PageViews, PageViewsChanged |
| `Figure` | CanDelayPlacement, Height, HorizontalAnchor, HorizontalOffset, VerticalAnchor, VerticalOffset, Width, WrapDirection |
| `Floater` | Width |
| `FlowDocument` | Blocks, ColumnGap, ColumnRuleBrush, ColumnRuleWidth, ColumnWidth, FontSize, IsColumnWidthFlexible, IsHyphenationEnabled, IsOptimalParagraphEnabled, LineHeight, LineStackingStrategy, MaxPageHeight, MaxPageWidth, MinPageHeight, MinPageWidth, PageHeight, PagePadding, PageWidth, TextAlignment, TextEffects |
| `FlowDocumentPageViewer` | IsInactiveSelectionHighlightEnabled, MaxZoom, MinZoom, Zoom, ZoomIncrement |
| `FlowDocumentReader` | Document, IsFindEnabled, IsInactiveSelectionHighlightEnabled, IsPageViewEnabled, IsPrintEnabled, IsScrollViewEnabled, IsTwoPageViewEnabled, MaxZoom, MinZoom, ViewingMode, Zoom, ZoomIncrement |
| `FlowDocumentScrollViewer` | Document, IsInactiveSelectionHighlightEnabled, IsSelectionEnabled, IsToolBarVisible, MaxZoom, MinZoom, Zoom, ZoomIncrement |
| `Hyperlink` | Click, NavigateUri, RequestNavigate, TargetName |
| `Inline` | BaselineAlignment, SiblingInlines, TextDecorations |
| `InlineUIContainer` | Child |
| `List` | ListItems, MarkerOffset, MarkerStyle, StartIndex |
| `ListItem` | Blocks, LineHeight, LineStackingStrategy, SiblingListItems, TextAlignment |
| `NumberSubstitution` | CultureOverride, CultureOverride, CultureSource, CultureSource, Substitution, Substitution |
| `Paragraph` | Inlines, KeepTogether, KeepWithNext, MinOrphanLines, MinWidowLines, TextDecorations, TextIndent |
| `RichTextBox` | CaretPosition, Document, IsDocumentEnabled |
| `Section` | Blocks, HasTrailingParagraphBreakOnPaste |
| `SpellCheck` | CustomDictionaries, IsEnabled, IsEnabled, SpellingReform, SpellingReform |
| `Table` | CellSpacing, Columns, RowGroups |
| `TableCell` | Blocks, ColumnSpan, LineHeight, LineStackingStrategy, RowSpan, TextAlignment |
| `TableColumn` | Width |
| `TableRow` | Cells |
| `TableRowGroup` | Rows |
| `TextBlock` | BaselineOffset, BaselineOffset, IsHyphenationEnabled, LineHeight, LineHeight, LineStackingStrategy, LineStackingStrategy, TextDecorations, TextEffects, TextTrimming, TextWrapping |
| `TextBox` | TextDecorations, TextWrapping |
| `TextDecoration` | Location, Pen, PenOffset, PenOffsetUnit, PenThicknessUnit |
| `TextEffect` | PositionCount, PositionStart, Transform |
| `TextElement` | FontSize, FontSize, TextEffects |
| `Typography` | AnnotationAlternates, AnnotationAlternates, CapitalSpacing, CapitalSpacing, Capitals, Capitals, CaseSensitiveForms, CaseSensitiveForms, ContextualAlternates, ContextualAlternates, ContextualLigatures, ContextualLigatures, ContextualSwashes, ContextualSwashes, DiscretionaryLigatures, DiscretionaryLigatures, EastAsianExpertForms, EastAsianExpertForms, EastAsianLanguage, EastAsianLanguage, EastAsianWidths, EastAsianWidths, Fraction, Fraction, HistoricalForms, HistoricalForms, HistoricalLigatures, HistoricalLigatures, Kerning, Kerning, MathematicalGreek, MathematicalGreek, NumeralAlignment, NumeralAlignment, NumeralStyle, NumeralStyle, SlashedZero, SlashedZero, StandardLigatures, StandardLigatures, StandardSwashes, StandardSwashes, StylisticAlternates, StylisticAlternates, StylisticSet1, StylisticSet1, StylisticSet10, StylisticSet10, StylisticSet11, StylisticSet11, StylisticSet12, StylisticSet12, StylisticSet13, StylisticSet13, StylisticSet14, StylisticSet14, StylisticSet15, StylisticSet15, StylisticSet16, StylisticSet16, StylisticSet17, StylisticSet17, StylisticSet18, StylisticSet18, StylisticSet19, StylisticSet19, StylisticSet2, StylisticSet2, StylisticSet20, StylisticSet20, StylisticSet3, StylisticSet3, StylisticSet4, StylisticSet4, StylisticSet5, StylisticSet5, StylisticSet6, StylisticSet6, StylisticSet7, StylisticSet7, StylisticSet8, StylisticSet8, StylisticSet9, StylisticSet9, Variants, Variants |

### Windows, pages and navigation (#490)

Types (7): `Frame`, `JournalEntryListConverter`, `JournalEntryUnifiedViewConverter`, `JumpList`, `TaskbarItemInfo`, `ThumbButtonInfo`, `WindowChrome`

| members (85) of | |
|---|---|
| `Frame` | ContentRendered, FragmentNavigation, JournalOwnership, LoadCompleted, Navigated, Navigating, NavigationFailed, NavigationProgress, NavigationStopped, NavigationUIVisibility, SandboxExternalContent, Source |
| `JournalEntry` | KeepAlive, Name, Name, Source |
| `JournalEntryUnifiedViewConverter` | JournalEntryPosition |
| `JumpList` | JumpItems, JumpItemsRejected, JumpItemsRemovedByUser, ShowFrequentCategory, ShowRecentCategory |
| `NameScope` | NameScope |
| `NavigationWindow` | FragmentNavigation, LoadCompleted, Navigated, Navigating, NavigationFailed, NavigationProgress, NavigationStopped, SandboxExternalContent, ShowsNavigationUI, Source |
| `Page` | FontSize, KeepAlive, ShowsNavigationUI, WindowHeight, WindowTitle, WindowWidth |
| `TaskbarItemInfo` | Description, Overlay, ProgressState, ProgressValue, ThumbButtonInfos, ThumbnailClipMargin |
| `ThumbButtonInfo` | Click, Description, DismissWhenClicked, ImageSource, IsBackgroundVisible, IsEnabled, IsInteractive, Visibility |
| `Window` | Activated, AllowsTransparency, Closed, Closing, ContentRendered, Deactivated, DialogResult, DpiChanged, Left, LocationChanged, Owner, ResizeMode, ShowActivated, ShowInTaskbar, SizeToContent, SourceInitialized, StateChanged, TaskbarItemInfo, ThemeMode, Top, Topmost, WindowStartupLocation, WindowState, WindowStyle |
| `WindowChrome` | CaptionHeight, GlassFrameThickness, IsHitTestVisibleInChrome, NonClientFrameEdges, ResizeBorderThickness, ResizeGripDirection, UseAeroCaptionButtons, WindowChrome |

### Images, fonts and localization (#492)

Types (5): `BitmapImage`, `ColorConvertedBitmap`, `CroppedBitmap`, `FormatConvertedBitmap`, `TransformedBitmap`

| members (73) of | |
|---|---|
| `AccessText` | FontFamily, FontStretch, FontStyle, FontWeight |
| `BitmapImage` | BaseUri, CacheOption, CreateOptions, DecodePixelHeight, DecodePixelWidth, Rotation, SourceRect, StreamSource, UriCachePolicy, UriSource |
| `BitmapSource` | DecodeFailed, DownloadCompleted, DownloadFailed, DownloadProgress |
| `ColorConvertedBitmap` | DestinationColorContext, DestinationFormat, Source, SourceColorContext |
| `Control` | FontFamily, FontStretch, FontStyle |
| `CroppedBitmap` | Source, SourceRect |
| `DataGridTextColumn` | FontFamily, FontStyle, FontWeight |
| `FlowDocument` | FontFamily, FontStretch, FontStyle, FontWeight |
| `FormatConvertedBitmap` | AlphaThreshold, DestinationFormat, DestinationPalette, Source |
| `FrameworkContentElement` | Language |
| `FrameworkElement` | Language |
| `Image` | DpiChanged, ImageFailed, Source, Stretch, StretchDirection |
| `InputLanguageManager` | CurrentInputLanguage, InputLanguage, InputLanguageChanged, InputLanguageChanging, RestoreInputLanguage |
| `Localization` | Attributes, Comments |
| `MenuItem` | Icon |
| `Page` | FontFamily |
| `RenderOptions` | BitmapScalingMode |
| `TextBlock` | FontFamily, FontFamily, FontStretch, FontStretch, FontStyle, FontStyle |
| `TextElement` | FontFamily, FontFamily, FontStretch, FontStretch, FontStyle, FontStyle, FontWeight, FontWeight |
| `TransformedBitmap` | Source, Transform |
| `UIElement` | Uid |
| `Window` | Icon |

## Out of scope

| reason | types and members |
|---|---|
| A 3-D scene; the toolkit draws in two dimensions. | `Visual3D` and what derives from it, `Model3D` and what derives from it, `Camera` and what derives from it, `Material` and what derives from it, `Geometry3D` and what derives from it, `GeneralTransform3D` and what derives from it, `Rotation3D` and what derives from it, `Viewport3D` and what derives from it, `Viewport3DVisual` and what derives from it, `Point3DAnimationBase` and what derives from it, `QuaternionAnimationBase` and what derives from it, `Rotation3DAnimationBase` and what derives from it, `Vector3DAnimationBase` and what derives from it, `Point3DKeyFrame` and what derives from it, `QuaternionKeyFrame` and what derives from it, `Rotation3DKeyFrame` and what derives from it, `Vector3DKeyFrame` and what derives from it |
| A page of an XPS document, written by a program for a viewer or printer, not a user interface. | `FixedDocument`, `FixedDocumentSequence`, `FixedPage`, `PageContent`, `DocumentReference`, `Glyphs`, `GlyphRun`, `GlyphRunDrawing`, `GlyphTypeface` |
| Obsolete: WPF has ignored it since .NET 4. | `BitmapEffect` and what derives from it, `BitmapEffectInput`, `UIElement.BitmapEffect`, `UIElement.BitmapEffectInput` |
| Made and drawn by code, not in XAML. | `ContainerVisual`, `DrawingVisual`, `HostVisual` |
| A debugging aid. | `PresentationTraceSources` |
| The toolkit places and draws on whole pixels. | `UIElement.SnapsToDevicePixels`, `FrameworkElement.UseLayoutRounding`, `GuidelineSet` |
| A hint on how WPF renders or measures, without another look. | `CacheMode` and what derives from it, `UIElement.CacheMode`, `TextOptions`, `RenderOptions.CacheInvalidationThresholdMaximum`, `RenderOptions.CacheInvalidationThresholdMinimum`, `RenderOptions.CachingHint`, `RenderOptions.ClearTypeHint`, `RenderOptions.EdgeMode`, `VirtualizingPanel.CacheLength`, `VirtualizingPanel.CacheLengthUnit`, `VirtualizingPanel.IsContainerVirtualizable`, `VirtualizingPanel.IsVirtualizing`, `VirtualizingPanel.IsVirtualizingWhenGrouping`, `VirtualizingPanel.VirtualizationMode`, `DataGrid.EnableColumnVirtualization`, `DataGrid.EnableRowVirtualization` |
