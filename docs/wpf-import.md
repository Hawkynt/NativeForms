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
| elements | 31 | 59 | 73 | 258 |
| markup extensions | 0 | 0 | 0 | 17 |
| value converters | 0 | 0 | 0 | 7 |
| members | 206 | 58 | 345 | 1730 |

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
| 27 | `TranslateTransform` | 26 | 61 | #488 |
| 28 | `EllipseGeometry` | 23 | 89 | #488 |
| 29 | `Frame` | 22 | 109 | #490 |
| 30 | `GeometryGroup` | 21 | 43 | #488 |
| 31 | `TransformGroup` | 18 | 30 | #488 |
| 32 | `XmlDataProvider` | 18 | 19 | #484 |
| 33 | `PathGeometry` | 16 | 48 | #488 |
| 34 | `Pen` | 15 | 38 | #488 |
| 35 | `ColorAnimation` | 15 | 26 | #487 |
| 36 | `Condition` | 13 | 45 | #487 |
| 37 | `VisualBrush` | 12 | 21 | #488 |
| 38 | `StopStoryboard` | 12 | 13 | #487 |
| 39 | `DataTrigger` | 11 | 46 | #487 |
| 40 | `Line` | 10 | 37 | #488 |
| 41 | `DoubleAnimationUsingKeyFrames` | 10 | 23 | #487 |
| 42 | `ParallelTimeline` | 10 | 17 | #487 |
| 43 | `SkewTransform` | 10 | 16 | #488 |
| 44 | `PathFigure` | 9 | 28 | #488 |
| 45 | `LineGeometry` | 9 | 26 | #488 |
| 46 | `SplineDoubleKeyFrame` | 9 | 19 | #487 |
| 47 | `MultiBinding` | 9 | 14 | #484 |
| 48 | `Polyline` | 8 | 49 | #488 |
| 49 | `Polygon` | 8 | 23 | #488 |
| 50 | `DrawingImage` | 8 | 13 | #488 |
| 51 | `Thumb` | 8 | 13 | #486 |
| 52 | `LinearDoubleKeyFrame` | 7 | 30 | #487 |
| 53 | `MultiTrigger` | 7 | 12 | #487 |
| 54 | `ContentControl` | 7 | 9 | #482 |
| 55 | `MediaElement` | 7 | 8 | #482 |
| 56 | `DiscreteDoubleKeyFrame` | 6 | 18 | #487 |
| 57 | `HierarchicalDataTemplate` | 6 | 10 | #486 |
| 58 | `MultiDataTrigger` | 6 | 10 | #487 |
| 59 | `PointAnimation` | 6 | 10 | #487 |
| 60 | `StaticResource` | 6 | 7 | #483 |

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

An attribute with a binding or resource counts for the member. designer.md says which bindings are converted (#484).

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
| 26 | `ItemsControl.ItemsSource` (partly) | 71 | 96 | #484 |
| 27 | `Page.WindowTitle` | 67 | 67 | #490 |
| 28 | `DoubleAnimation.From` | 65 | 183 | #487 |
| 29 | `Image.Source` (partly) | 62 | 115 | #492 |
| 30 | `Page.Foreground` (partly) | 62 | 62 | #488 |
| 31 | `Timeline.RepeatBehavior` | 51 | 128 | #487 |
| 32 | `ItemsControl.ItemTemplate` | 45 | 51 | #486 |
| 33 | `TileBrush.TileMode` | 44 | 109 | #488 |
| 34 | `GeometryDrawing.Geometry` | 43 | 257 | #488 |
| 35 | `UIElement.RenderTransform` | 43 | 111 | #488 |
| 36 | `TileBrush.Viewport` | 43 | 109 | #488 |
| 37 | `Page.Background` (partly) | 43 | 43 | #488 |
| 38 | `GeometryDrawing.Brush` | 41 | 243 | #488 |
| 39 | `Trigger.Property` | 41 | 135 | #487 |
| 40 | `Trigger.Value` | 41 | 135 | #487 |
| 41 | `TextBlock.FontFamily` | 41 | 78 | #492 |
| 42 | `Timeline.AutoReverse` | 40 | 109 | #487 |
| 43 | `ScrollViewer.VerticalScrollBarVisibility` (partly) | 40 | 45 | #481 |
| 44 | `RectangleGeometry.Rect` | 39 | 104 | #488 |
| 45 | `Window.SizeToContent` | 39 | 39 | #490 |
| 46 | `ControlTemplate.TargetType` | 38 | 87 | #486 |
| 47 | `DrawingBrush.Drawing` | 38 | 85 | #488 |
| 48 | `TileBrush.ViewportUnits` | 38 | 85 | #488 |
| 49 | `UIElement.Focusable` | 38 | 76 | #482 |
| 50 | `HeaderedItemsControl.Header` (partly) | 36 | 256 | #482 |
| 51 | `Path.Data` | 36 | 130 | #488 |
| 52 | `UIElement.Opacity` | 34 | 67 | #488 |
| 53 | `DrawingGroup.Children` | 34 | 62 | #488 |
| 54 | `Style.Triggers` | 32 | 70 | #487 |
| 55 | `RotateTransform.Angle` | 30 | 80 | #488 |
| 56 | `ImageBrush.ImageSource` | 29 | 127 | #488 |
| 57 | `Brush.Opacity` | 29 | 99 | #488 |
| 58 | `Border.CornerRadius` | 29 | 82 | #488 |
| 59 | `Rectangle.RadiusX` | 29 | 63 | #488 |
| 60 | `Rectangle.RadiusY` | 29 | 63 | #488 |
| 61 | `BeginStoryboard.Name` | 29 | 36 | #487 |
| 62 | `Binding.Path` | 28 | 74 | #484 |
| 63 | `SolidColorBrush.Color` | 28 | 73 | #488 |
| 64 | `ControlTemplate.Triggers` | 28 | 54 | #487 |
| 65 | `Setter.TargetName` | 26 | 194 | #483 |
| 66 | `TranslateTransform.Y` | 26 | 57 | #488 |
| 67 | `Control.BorderBrush` | 25 | 30 | #488 |
| 68 | `EllipseGeometry.Center` | 23 | 89 | #488 |
| 69 | `EllipseGeometry.RadiusX` | 23 | 89 | #488 |
| 70 | `EllipseGeometry.RadiusY` | 23 | 89 | #488 |
| 71 | `Control.Foreground` (partly) | 23 | 62 | #488 |
| 72 | `Timeline.FillBehavior` | 23 | 49 | #487 |
| 73 | `UIElement.ClipToBounds` | 23 | 32 | #481 |
| 74 | `TranslateTransform.X` | 22 | 54 | #488 |
| 75 | `EventTrigger.Actions` | 21 | 50 | #487 |
| 76 | `ScaleTransform.ScaleX` | 21 | 34 | #488 |
| 77 | `RotateTransform.CenterX` | 20 | 66 | #488 |
| 78 | `RotateTransform.CenterY` | 20 | 66 | #488 |
| 79 | `Style.BasedOn` | 20 | 48 | #483 |
| 80 | `ScaleTransform.ScaleY` | 20 | 33 | #488 |
| 81 | `Control.BorderThickness` | 20 | 24 | #481 |
| 82 | `ToggleButton.Checked` | 19 | 132 | #482 |
| 83 | `XmlDataProvider.XPath` | 18 | 19 | #484 |
| 84 | `Frame.Source` | 17 | 103 | #490 |
| 85 | `ItemsControl.ItemContainerStyle` | 17 | 23 | #483 |
| 86 | `TextElement.Foreground` (partly) | 16 | 38 | #488 |
| 87 | `ControllableStoryboardAction.BeginStoryboardName` | 16 | 31 | #487 |
| 88 | `UIElement.RenderTransformOrigin` | 16 | 25 | #488 |
| 89 | `EventTrigger.SourceName` | 15 | 53 | #487 |
| 90 | `GeometryDrawing.Pen` | 15 | 38 | #488 |
| 91 | `Pen.Brush` | 15 | 38 | #488 |
| 92 | `Pen.Thickness` | 15 | 38 | #488 |
| 93 | `Selector.SelectedIndex` (partly) | 15 | 30 | #482 |
| 94 | `Image.Stretch` (partly) | 15 | 23 | #492 |
| 95 | `Binding.Source` | 15 | 18 | #484 |
| 96 | `ItemsControl.ItemsPanel` | 15 | 17 | #486 |
| 97 | `Timeline.BeginTime` | 14 | 42 | #487 |
| 98 | `TextBoxBase.VerticalScrollBarVisibility` | 14 | 27 | #481 |
| 99 | `ContentPresenter.Content` | 14 | 15 | #486 |
| 100 | `Control.FontWeight` (partly) | 13 | 71 | #492 |

### WinUI and UWP elements that are not mapped

| | element | files | uses |
|---:|---|---:|---:|
| 1 | `Setter` | 241 | 2489 |
| 2 | `VisualState` | 240 | 1131 |
| 3 | `VisualStateGroup` | 240 | 420 |
| 4 | `DataTemplate` | 178 | 248 |
| 5 | `Style` | 177 | 551 |
| 6 | `RichTextBlock` | 86 | 150 |
| 7 | `ResourceDictionary` | 74 | 146 |
| 8 | `Rectangle` | 72 | 236 |
| 9 | `AdaptiveTrigger` | 61 | 125 |
| 10 | `SymbolIcon` | 57 | 125 |
| 11 | `FontIcon` | 56 | 129 |
| 12 | `RelativePanel` | 54 | 78 |
| 13 | `MediaElement` | 42 | 47 |
| 14 | `ControlTemplate` | 40 | 75 |
| 15 | `Storyboard` | 38 | 367 |
| 16 | `ContentPresenter` | 38 | 61 |
| 17 | `Application` | 37 | 37 |
| 18 | `SolidColorBrush` | 35 | 108 |
| 19 | `DiscreteObjectKeyFrame` | 33 | 555 |
| 20 | `ObjectAnimationUsingKeyFrames` | 33 | 553 |
| 21 | `AppBarButton` | 33 | 211 |
| 22 | `ItemsPanelTemplate` | 28 | 35 |
| 23 | `DoubleAnimation` | 26 | 125 |
| 24 | `MediaPlayerElement` | 26 | 34 |
| 25 | `CommandBar` | 26 | 32 |
| 26 | `Ellipse` | 25 | 37 |
| 27 | `RadioButtons` | 24 | 31 |
| 28 | `VariableSizedWrapGrid` | 23 | 28 |
| 29 | `SplitView` | 23 | 23 |
| 30 | `TransitionCollection` | 21 | 28 |
| 31 | `CaptureElement` | 19 | 19 |
| 32 | `CollectionViewSource` | 19 | 19 |
| 33 | `InkCanvas` | 17 | 20 |
| 34 | `WebView` | 17 | 19 |
| 35 | `ProgressRing` | 17 | 18 |
| 36 | `MenuFlyoutItem` | 16 | 132 |
| 37 | `NumberBox` | 16 | 47 |
| 38 | `MenuFlyout` | 15 | 31 |
| 39 | `InfoBar` | 15 | 23 |
| 40 | `Flyout` | 15 | 19 |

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
| `AccessText` | `Label` | partial |  |
| `BitmapImage` | a picture of AppImages | partial |  |
| `Bold` | bold text | mapped |  |
| `Border` | `Panel` | partial | Without its rounded corners. |
| `Button` | `Button` | mapped |  |
| `Calendar` | `MonthCalendar` | partial |  |
| `Canvas` | `Panel` | mapped |  |
| `CheckBox` | `CheckBox` | mapped |  |
| `ColumnDefinition` | ColumnStyle | mapped |  |
| `ComboBox` | `ComboBox` | partial |  |
| `ComboBoxItem` | an item of the list, its text | mapped |  |
| `CommandBinding` | CommandBinding | partial |  |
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
| `Figure` | its text, after the paragraph | partial |  |
| `Floater` | its text, after the paragraph | partial |  |
| `FlowDocument` | Rtf | partial |  |
| `FlowDocumentPageViewer` | `RichTextBox` | partial | Read-only; it scrolls instead of turning pages. |
| `FlowDocumentReader` | `RichTextBox` | partial | Read-only; it scrolls, without the bar of the reader. |
| `FlowDocumentScrollViewer` | `RichTextBox` | partial | Read-only. |
| `Grid` | `TableLayoutPanel` | mapped |  |
| `GridSplitter` | `TableLayoutSplitter` | mapped |  |
| `GridView` | the view Details | partial |  |
| `GridViewColumn` | ColumnHeader | partial |  |
| `GroupBox` | `GroupBox` | mapped |  |
| `Hyperlink` | LinkLabel.Link | partial | In a document only its look. |
| `Image` | `PictureBox` | partial |  |
| `Italic` | italic text | mapped |  |
| `ItemsControl` | `TableLayoutPanel` | partial | One below the other, as in a StackPanel; without its templates (#486). |
| `KeyBinding` | InputBinding | mapped |  |
| `Label` | `Label` | partial |  |
| `LineBreak` | a line break | mapped |  |
| `List` | paragraphs with bullets or numbers | partial |  |
| `ListBox` | `ListBox` | mapped |  |
| `ListBoxItem` | an item of the list, its text | partial |  |
| `ListItem` | a paragraph with a bullet or number | partial |  |
| `ListView` | `ListView` | mapped | A ListBox when its view is no GridView. |
| `ListViewItem` | an item of the list, its text | mapped |  |
| `Menu` | `MenuStrip` | partial |  |
| `MenuItem` | ToolStripMenuItem | partial |  |
| `MouseBinding` | InputBinding | mapped |  |
| `NavigationWindow` | `Form` | partial | Buttons open the pages; there is no history (#490). |
| `Page` | `Form` | partial |  |
| `Paragraph` | a paragraph | partial |  |
| `PasswordBox` | `TextBox` | partial |  |
| `Popup` | Popup | partial |  |
| `ProgressBar` | `ProgressBar` | mapped |  |
| `RadioButton` | `RadioButton` | partial |  |
| `RepeatButton` | `Button` | mapped |  |
| `RichTextBox` | `RichTextBox` | partial |  |
| `RowDefinition` | RowStyle | mapped |  |
| `Run` | text | mapped |  |
| `ScrollBar` | `VScrollBar` | partial | An HScrollBar when it is horizontal. |
| `ScrollViewer` | `Panel` | partial | Its bars show when needed. |
| `Section` | its paragraphs | partial |  |
| `Separator` | `Label` | mapped | A line; in a menu or bar a ToolStripSeparator. |
| `Slider` | `TrackBar` | partial | Counts in whole numbers. |
| `Span` | text | mapped |  |
| `StackPanel` | `TableLayoutPanel` | partial | Scrolls when its children do not fit. |
| `StatusBar` | `StatusStrip` | partial |  |
| `StatusBarItem` | ToolStripStatusLabel | mapped | Or the item for the one control in it. |
| `TabControl` | `TabControl` | partial |  |
| `TabItem` | TabPage | mapped | Without an access key. |
| `Table` | lines with tab stops | partial | Columns of one width; cells of several paragraphs on one line. |
| `TableCell` | text at a tab stop | partial |  |
| `TableRow` | a line | mapped |  |
| `TableRowGroup` | its lines | mapped |  |
| `TextBlock` | `Label` | partial | A LinkLabel when it has links, a read-only RichTextBox when it has several formats. |
| `TextBox` | `TextBox` | partial |  |
| `ToggleButton` | `CheckBox` | partial | Looks like a button. |
| `ToolBar` | `ToolStrip` | partial |  |
| `ToolBarTray` | `FlowLayoutPanel` | partial |  |
| `TreeView` | `TreeView` | partial |  |
| `TreeViewItem` | TreeNode | partial |  |
| `Underline` | underlined text | mapped |  |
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
| `AccessText.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `AccessText.FontSize` | Font | mapped |  | In points instead of 1/96 inch. |
| `AccessText.FontWeight` | Font | partial |  | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `AccessText.Foreground` | ForeColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `AccessText.Text` | Text | mapped |  |  |
| `AccessText.TextAlignment` | TextAlign | mapped |  | Justify becomes left, which the report says. |
| `AccessText.TextDecorations` | Font | partial |  | Underline and Strikethrough; the report has the others. |
| `AccessText.TextTrimming` | AutoEllipsis | mapped |  | Words are cut between characters too. |
| `AccessText.TextWrapping` | how it is measured | mapped |  | A label breaks a text that does not fit also without it. |
| `AnchoredBlock.Blocks` | Rtf | mapped |  |  |
| `AnchoredBlock.TextAlignment` | Rtf | mapped | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Justify becomes left, which the report says. |
| `AutomationProperties.HelpText` | AccessibleDescription | mapped |  |  |
| `AutomationProperties.Name` | AccessibleName | mapped |  |  |
| `BitmapImage.UriSource` | Image | mapped |  |  |
| `Block.Margin` | Rtf | mapped | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Left and right; above and below an empty line, and only in a viewer. |
| `Block.TextAlignment` | Rtf | mapped | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Justify becomes left, which the report says. |
| `Border.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Border.BorderThickness` | BorderStyle | mapped |  | With a BorderBrush one pixel is drawn in the colour of the theme; the rest is padding. |
| `Border.Padding` | Padding | mapped |  |  |
| `Button.IsCancel` | CancelButton | mapped |  |  |
| `Button.IsDefault` | AcceptButton | mapped |  |  |
| `ButtonBase.Click` | Click | mapped | Button, RepeatButton, CheckBox, RadioButton, ToggleButton |  |
| `ButtonBase.Command` | Command | mapped | Button, RepeatButton, CheckBox, RadioButton, ToggleButton | A binding, a command of WPF's libraries, or one of the project. |
| `ButtonBase.CommandParameter` | CommandParameter | mapped | Button, RepeatButton, CheckBox, RadioButton, ToggleButton |  |
| `ButtonBase.CommandTarget` | CommandTarget | partial | Button, RepeatButton, CheckBox, RadioButton, ToggleButton | By ElementName or x:Reference. |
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
| `CommandBinding.CanExecute` | CanExecute | mapped |  |  |
| `CommandBinding.Command` | Command | partial |  | By name or from a resource. |
| `CommandBinding.Executed` | Executed | mapped |  |  |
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
| `DocumentViewerBase.Document` | Rtf | mapped | FlowDocumentPageViewer |  |
| `Expander.IsExpanded` | Expanded | mapped |  |  |
| `FlowDocument.Background` | Rtf | partial |  | Behind the text. One colour without transparency. A colour of the system follows the theme. |
| `FlowDocument.Blocks` | Rtf | mapped |  |  |
| `FlowDocument.FontFamily` | Rtf | partial |  | A font by its name; one in a file of the project is reported. |
| `FlowDocument.FontSize` | Rtf | mapped |  | In points instead of 1/96 inch. |
| `FlowDocument.FontStyle` | Rtf | mapped |  |  |
| `FlowDocument.FontWeight` | Rtf | partial |  | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `FlowDocument.Foreground` | Rtf | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `FlowDocument.TextAlignment` | Rtf | mapped |  | Justify becomes left, which the report says. |
| `FlowDocumentPageViewer.Zoom` | ZoomFactor | mapped |  |  |
| `FlowDocumentReader.Document` | Rtf | mapped |  |  |
| `FlowDocumentReader.Zoom` | ZoomFactor | mapped |  |  |
| `FlowDocumentScrollViewer.Document` | Rtf | mapped |  |  |
| `FlowDocumentScrollViewer.Zoom` | ZoomFactor | mapped |  |  |
| `FrameworkContentElement.Resources` | the values that refer to them | mapped | RowDefinition, ColumnDefinition |  |
| `FrameworkContentElement.Style` | what its setters set | mapped | RowDefinition, ColumnDefinition | As plain values on each element. |
| `FrameworkElement.ContextMenu` | ContextMenuStrip | mapped |  |  |
| `FrameworkElement.DataContext` | DataContext | mapped |  | An object of the project, a resource, a static member or a binding. |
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
| `GridSplitter.DragIncrement` | DragIncrement | mapped |  |  |
| `GridSplitter.KeyboardIncrement` | KeyboardIncrement | mapped |  |  |
| `GridSplitter.ResizeBehavior` | ResizeBehavior | mapped |  |  |
| `GridSplitter.ResizeDirection` | ResizeDirection | mapped |  |  |
| `GridView.Columns` | Columns | mapped |  |  |
| `GridViewColumn.Header` | Text | mapped |  |  |
| `GridViewColumn.Width` | Width | mapped |  |  |
| `HeaderedContentControl.Header` | Text | mapped | GroupBox, Expander, TabItem |  |
| `HeaderedItemsControl.Header` | Text | partial | MenuItem, TreeViewItem |  |
| `Hyperlink.Click` | LinkClicked | mapped |  | Reported when the links of a label have several handlers. |
| `Hyperlink.NavigateUri` | LinkData | mapped |  | A web address opens in the browser where no handler answers the link; a page is reported. |
| `Hyperlink.RequestNavigate` | LinkClicked | mapped |  | Reported when the links of a label have several handlers. |
| `Image.Source` | Image | partial |  | A file of the project, or ImageLocation for a web address; drawings are reported. |
| `Image.Stretch` | SizeMode | partial |  | UniformToFill shows the whole picture. |
| `Image.StretchDirection` | SizeMode | partial |  | Both. |
| `Inline.TextDecorations` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Underline and Strikethrough; the report has the others. |
| `InputBinding.Command` | Command | mapped | KeyBinding, MouseBinding |  |
| `InputBinding.CommandParameter` | CommandParameter | mapped | KeyBinding, MouseBinding |  |
| `InputBinding.CommandTarget` | CommandTarget | partial | KeyBinding, MouseBinding | By ElementName or x:Reference. |
| `InputBinding.Gesture` | Keys | mapped | KeyBinding, MouseBinding |  |
| `ItemsControl.Items` | Items | partial | ComboBox, ListBox, ListView, ItemsControl, Menu, MenuItem, ContextMenu, ToolBar, StatusBar, TabControl, TreeView, TreeViewItem |  |
| `ItemsControl.ItemsSource` | DataSource | partial | ComboBox, ListBox, ListView | A binding; not of a ListView with a GridView. |
| `KeyBinding.Key` | Keys | mapped |  | Without the Windows key. |
| `KeyBinding.Modifiers` | Keys | mapped |  | Without the Windows key. |
| `Label.Target` | MnemonicTarget | partial |  | By ElementName or x:Reference. |
| `List.ListItems` | Rtf | mapped |  |  |
| `List.MarkerStyle` | Rtf | mapped |  | Every sign is a round bullet. |
| `List.StartIndex` | Rtf | mapped |  |  |
| `ListBox.SelectionMode` | SelectionMode | mapped |  |  |
| `ListItem.Blocks` | Rtf | mapped |  |  |
| `ListItem.Margin` | Rtf | mapped |  | Left and right. |
| `ListItem.TextAlignment` | Rtf | mapped |  | Justify becomes left, which the report says. |
| `ListView.View` | View and Columns | mapped |  |  |
| `MenuItem.Click` | Click | mapped |  |  |
| `MenuItem.Command` | Command | mapped |  | The item has the text and the keys of a routed command when it has none of its own. |
| `MenuItem.CommandParameter` | CommandParameter | mapped |  |  |
| `MenuItem.CommandTarget` | CommandTarget | partial |  | By ElementName or x:Reference, or the PlacementTarget of its context menu. |
| `MenuItem.Icon` | Image | mapped |  | An Image. |
| `MenuItem.InputGestureText` | ShortcutKeyDisplayString | mapped |  | ShortcutKeys, so that the keys work, for an item without a command whose keys the view does not bind. |
| `MenuItem.IsCheckable` | CheckOnClick | mapped |  |  |
| `MenuItem.IsChecked` | Checked | mapped |  |  |
| `MouseBinding.MouseAction` | Button and Clicks | mapped |  | Without the click of the wheel. |
| `Page.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Page.Content` | the controls in it | mapped |  |  |
| `Page.Foreground` | ForeColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Page.Title` | Text | mapped |  |  |
| `Panel.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `Panel.Children` | Controls | mapped |  |  |
| `Panel.ZIndex` | the order in Controls | mapped |  | In a Canvas; the cells of a table do not overlap. |
| `Paragraph.Inlines` | Rtf | mapped |  |  |
| `Paragraph.TextDecorations` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Underline and Strikethrough; the report has the others. |
| `Paragraph.TextIndent` | Rtf | mapped |  |  |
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
| `RichTextBox.Document` | Rtf | mapped |  |  |
| `RowDefinition.Height` | RowStyles | mapped |  |  |
| `RowDefinition.MaxHeight` | MaximumSize | mapped |  |  |
| `RowDefinition.MinHeight` | MinimumSize | mapped |  |  |
| `Run.Text` | Text | mapped |  |  |
| `ScrollBar.Orientation` | the control | mapped |  |  |
| `ScrollViewer.HorizontalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `ScrollViewer.VerticalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `Section.Blocks` | Rtf | mapped |  |  |
| `Selector.SelectedIndex` | SelectedIndex | partial | ComboBox, ListBox, ListView, TabControl |  |
| `Selector.SelectedItem` | SelectedItem | partial | ComboBox, ListBox, ListView | A binding. |
| `Selector.SelectedValue` | SelectedValue | partial | ComboBox, ListBox, ListView | A binding. |
| `Selector.SelectionChanged` | SelectionChanged | mapped | DataGrid |  |
| `Selector.SelectionChanged` | SelectedIndexChanged | mapped | ComboBox, ListBox, ListView, TabControl |  |
| `Slider.Orientation` | Orientation | mapped |  |  |
| `Slider.TickFrequency` | TickFrequency | mapped |  |  |
| `Slider.TickPlacement` | TickStyle | mapped |  |  |
| `Span.Inlines` | Text, Links or Rtf | mapped |  |  |
| `StackPanel.Orientation` | the cells | mapped |  |  |
| `TabControl.TabStripPlacement` | Alignment | mapped |  |  |
| `TabItem.IsSelected` | SelectedIndex | mapped |  |  |
| `Table.RowGroups` | Rtf | mapped |  |  |
| `TableCell.Blocks` | Rtf | mapped |  |  |
| `TableRow.Cells` | Rtf | mapped |  |  |
| `TableRowGroup.Rows` | Rtf | mapped |  |  |
| `TextBlock.Background` | BackColor | partial | TextBlock | One colour without transparency. A colour of the system follows the theme. |
| `TextBlock.FontSize` | Font | mapped | TextBlock | In points instead of 1/96 inch. |
| `TextBlock.FontWeight` | Font | partial | TextBlock | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `TextBlock.Foreground` | ForeColor | partial | TextBlock | One colour without transparency. A colour of the system follows the theme. |
| `TextBlock.Inlines` | Text, Links or Rtf | mapped |  |  |
| `TextBlock.Padding` | Padding | mapped |  |  |
| `TextBlock.Text` | Text | mapped |  |  |
| `TextBlock.TextAlignment` | TextAlign | mapped | TextBlock | Justify becomes left, which the report says. |
| `TextBlock.TextDecorations` | Font | partial | TextBlock | Underline and Strikethrough; the report has the others. |
| `TextBlock.TextTrimming` | AutoEllipsis | mapped | TextBlock | Words are cut between characters too. |
| `TextBlock.TextWrapping` | how it is measured | mapped | TextBlock | A label breaks a text that does not fit also without it. |
| `TextBox.MaxLength` | MaxLength | mapped |  |  |
| `TextBox.Text` | Text | mapped |  |  |
| `TextBox.TextWrapping` | Multiline, WordWrap | mapped |  |  |
| `TextBoxBase.AcceptsReturn` | Multiline | mapped | TextBox, RichTextBox |  |
| `TextBoxBase.IsReadOnly` | ReadOnly | mapped | TextBox, RichTextBox |  |
| `TextBoxBase.TextChanged` | TextChanged | mapped | TextBox, RichTextBox |  |
| `TextElement.Background` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | One colour without transparency. A colour of the system follows the theme. |
| `TextElement.FontFamily` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | A font by its name; one in a file of the project is reported. |
| `TextElement.FontSize` | Rtf | mapped | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | In points instead of 1/96 inch. |
| `TextElement.FontStyle` | Rtf | mapped | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline |  |
| `TextElement.FontWeight` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `TextElement.Foreground` | Rtf | partial | Bold, Figure, Floater, FlowDocument, Hyperlink, Italic, LineBreak, List, ListItem, Paragraph, Run, Section, Span, Table, TableCell, TableRow, TableRowGroup, Underline | One colour without transparency. A colour of the system follows the theme. |
| `ToggleButton.IsChecked` | Checked | mapped |  |  |
| `ToggleButton.IsThreeState` | ThreeState | partial | CheckBox, ToggleButton |  |
| `ToolBarTray.Background` | BackColor | partial |  | One colour without transparency. A colour of the system follows the theme. |
| `ToolBarTray.Orientation` | FlowDirection | mapped |  |  |
| `ToolBarTray.ToolBars` | Controls | mapped |  |  |
| `TreeView.SelectedItemChanged` | AfterSelect | mapped |  |  |
| `TreeViewItem.IsExpanded` | Expand() | mapped |  |  |
| `TreeViewItem.IsSelected` | SelectedNode | mapped |  |  |
| `UIElement.CommandBindings` | GetCommandBindings | mapped |  |  |
| `UIElement.InputBindings` | GetInputBindings | mapped |  |  |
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
| `Window.Icon` | Icon | mapped |  | A file of the project. |
| `Window.Title` | Text | mapped |  |  |
| `WrapPanel.Orientation` | FlowDirection | mapped |  |  |

## Open, by issue

A type appears once, its own members under the issue that has them.

### Layout (#481)

Types (2): `Decorator`, `InkPresenter`

| members (52) of | |
|---|---|
| `AnchoredBlock` | BorderThickness, Margin, Padding |
| `Block` | BorderThickness, FlowDirection, Padding |
| `Control` | BorderThickness, HorizontalContentAlignment, VerticalContentAlignment |
| `DataGrid` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `DataGridColumn` | MaxWidth |
| `Floater` | HorizontalAlignment |
| `FlowDocument` | FlowDirection |
| `FlowDocumentScrollViewer` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `FrameworkElement` | FlowDirection, FlowDirection, LayoutTransform |
| `InkPresenter` | Strokes |
| `Inline` | FlowDirection |
| `ListItem` | BorderThickness, FlowDirection, Padding |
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

| members (568) of | |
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

| members (52) of | |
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

| members (118) of | |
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
| `FrameworkElement` | BindingGroup, DataContextChanged, SourceUpdated, TargetUpdated |
| `GridViewColumn` | HeaderStringFormat |
| `GroupStyle` | HeaderStringFormat |
| `HeaderedContentControl` | HeaderStringFormat |
| `HeaderedItemsControl` | HeaderStringFormat |
| `HierarchicalDataTemplate` | ItemBindingGroup, ItemStringFormat, ItemsSource |
| `ItemsControl` | DisplayMemberPath, ItemBindingGroup, ItemStringFormat |
| `MultiBinding` | Bindings, Converter, ConverterCulture, ConverterParameter, Mode, NotifyOnSourceUpdated, NotifyOnTargetUpdated, NotifyOnValidationError, UpdateSourceExceptionFilter, UpdateSourceTrigger, ValidatesOnDataErrors, ValidatesOnExceptions, ValidatesOnNotifyDataErrors, ValidationRules |
| `ObjectDataProvider` | IsAsynchronous, MethodName, ObjectInstance, ObjectType |
| `PriorityBinding` | Bindings |
| `PropertyGroupDescription` | Converter, PropertyName, StringComparison |
| `RelativeSource` | AncestorLevel, AncestorType, Mode |
| `Selector` | IsSynchronizedWithCurrentItem, SelectedValuePath |
| `TabControl` | ContentStringFormat |
| `TreeView` | SelectedValuePath |
| `Validation` | Error, Errors, ValidationAdornerSite, ValidationAdornerSiteFor |
| `ValidationRule` | ValidatesOnTargetUpdated, ValidationStep |
| `XmlDataProvider` | Document, IsAsynchronous, Source, XPath, XmlNamespaceManager |
| `XmlNamespaceMapping` | Prefix, Uri |

### Commands (#485)

Types (2): `RoutedCommand`, `RoutedUICommand`

| members (13) of | |
|---|---|
| `CommandBinding` | PreviewCanExecute, PreviewExecuted |
| `ContentElement` | CommandBindings, InputBindings |
| `Hyperlink` | Command, CommandParameter, CommandTarget |
| `RoutedCommand` | CanExecuteChanged, InputGestures |
| `RoutedUICommand` | Text |
| `ThumbButtonInfo` | Command, CommandParameter, CommandTarget |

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

| members (181) of | |
|---|---|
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
| `TileBrush` | AlignmentX, AlignmentY, Stretch, TileMode, Viewbox, ViewboxUnits, Viewport, ViewportUnits |
| `TransformGroup` | Children |
| `TranslateTransform` | X, Y |
| `UIElement` | Clip, Effect, Opacity, OpacityMask, RenderTransform, RenderTransformOrigin |
| `VideoDrawing` | Player, Rect |
| `VisualBrush` | AutoLayoutContent, Visual |
| `WindowChrome` | CornerRadius |

### Text (#489)

Types (8): `BlockUIContainer`, `DocumentPageView`, `DocumentViewer`, `InlineUIContainer`, `TableColumn`, `TextDecoration`, `TextEffect`, `ZoomPercentageConverter`

| members (217) of | |
|---|---|
| `AccessText` | BaselineOffset, LineHeight, LineStackingStrategy, TextEffects |
| `AnchoredBlock` | LineHeight, LineStackingStrategy |
| `Block` | BreakColumnBefore, BreakPageBefore, ClearFloaters, IsHyphenationEnabled, IsHyphenationEnabled, LineHeight, LineHeight, LineStackingStrategy, LineStackingStrategy, SiblingBlocks |
| `BlockUIContainer` | Child |
| `DocumentPageView` | DocumentPaginator, PageConnected, PageDisconnected, PageNumber, Stretch, StretchDirection |
| `DocumentViewer` | HorizontalOffset, HorizontalPageSpacing, MaxPagesAcross, ShowPageBorders, VerticalOffset, VerticalPageSpacing, Zoom |
| `DocumentViewerBase` | IsMasterPage, PageViews, PageViewsChanged |
| `Figure` | CanDelayPlacement, Height, HorizontalAnchor, HorizontalOffset, VerticalAnchor, VerticalOffset, Width, WrapDirection |
| `Floater` | Width |
| `FlowDocument` | ColumnGap, ColumnRuleBrush, ColumnRuleWidth, ColumnWidth, IsColumnWidthFlexible, IsHyphenationEnabled, IsOptimalParagraphEnabled, LineHeight, LineStackingStrategy, MaxPageHeight, MaxPageWidth, MinPageHeight, MinPageWidth, PageHeight, PagePadding, PageWidth, TextEffects |
| `FlowDocumentPageViewer` | IsInactiveSelectionHighlightEnabled, MaxZoom, MinZoom, ZoomIncrement |
| `FlowDocumentReader` | IsFindEnabled, IsInactiveSelectionHighlightEnabled, IsPageViewEnabled, IsPrintEnabled, IsScrollViewEnabled, IsTwoPageViewEnabled, MaxZoom, MinZoom, ViewingMode, ZoomIncrement |
| `FlowDocumentScrollViewer` | IsInactiveSelectionHighlightEnabled, IsSelectionEnabled, IsToolBarVisible, MaxZoom, MinZoom, ZoomIncrement |
| `Hyperlink` | TargetName |
| `Inline` | BaselineAlignment, SiblingInlines |
| `InlineUIContainer` | Child |
| `List` | MarkerOffset |
| `ListItem` | LineHeight, LineStackingStrategy, SiblingListItems |
| `NumberSubstitution` | CultureOverride, CultureOverride, CultureSource, CultureSource, Substitution, Substitution |
| `Paragraph` | KeepTogether, KeepWithNext, MinOrphanLines, MinWidowLines |
| `RichTextBox` | CaretPosition, IsDocumentEnabled |
| `Section` | HasTrailingParagraphBreakOnPaste |
| `SpellCheck` | CustomDictionaries, IsEnabled, IsEnabled, SpellingReform, SpellingReform |
| `Table` | CellSpacing, Columns |
| `TableCell` | ColumnSpan, LineHeight, LineStackingStrategy, RowSpan, TextAlignment |
| `TableColumn` | Width |
| `TextBlock` | BaselineOffset, BaselineOffset, IsHyphenationEnabled, LineHeight, LineHeight, LineStackingStrategy, LineStackingStrategy, TextEffects |
| `TextBox` | TextDecorations |
| `TextDecoration` | Location, Pen, PenOffset, PenOffsetUnit, PenThicknessUnit |
| `TextEffect` | PositionCount, PositionStart, Transform |
| `TextElement` | TextEffects |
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

Types (4): `ColorConvertedBitmap`, `CroppedBitmap`, `FormatConvertedBitmap`, `TransformedBitmap`

| members (54) of | |
|---|---|
| `AccessText` | FontFamily, FontStretch, FontStyle |
| `BitmapImage` | BaseUri, DecodePixelHeight, DecodePixelWidth, Rotation, SourceRect, StreamSource |
| `BitmapSource` | DecodeFailed, DownloadCompleted, DownloadFailed, DownloadProgress |
| `ColorConvertedBitmap` | DestinationColorContext, DestinationFormat, Source, SourceColorContext |
| `Control` | FontFamily, FontStretch, FontStyle |
| `CroppedBitmap` | Source, SourceRect |
| `DataGridTextColumn` | FontFamily, FontStyle, FontWeight |
| `FlowDocument` | FontStretch |
| `FormatConvertedBitmap` | AlphaThreshold, DestinationFormat, DestinationPalette, Source |
| `FrameworkContentElement` | Language |
| `FrameworkElement` | Language |
| `Image` | DpiChanged, ImageFailed |
| `InputLanguageManager` | CurrentInputLanguage, InputLanguage, InputLanguageChanged, InputLanguageChanging, RestoreInputLanguage |
| `Localization` | Attributes, Comments |
| `Page` | FontFamily |
| `RenderOptions` | BitmapScalingMode |
| `TextBlock` | FontFamily, FontFamily, FontStretch, FontStretch, FontStyle, FontStyle |
| `TextElement` | FontStretch, FontStretch |
| `TransformedBitmap` | Source, Transform |
| `UIElement` | Uid |

## Out of scope

| reason | types and members |
|---|---|
| A 3-D scene; the toolkit draws in two dimensions. | `Visual3D` and what derives from it, `Model3D` and what derives from it, `Camera` and what derives from it, `Material` and what derives from it, `Geometry3D` and what derives from it, `GeneralTransform3D` and what derives from it, `Rotation3D` and what derives from it, `Viewport3D` and what derives from it, `Viewport3DVisual` and what derives from it, `Point3DAnimationBase` and what derives from it, `QuaternionAnimationBase` and what derives from it, `Rotation3DAnimationBase` and what derives from it, `Vector3DAnimationBase` and what derives from it, `Point3DKeyFrame` and what derives from it, `QuaternionKeyFrame` and what derives from it, `Rotation3DKeyFrame` and what derives from it, `Vector3DKeyFrame` and what derives from it |
| A page of an XPS document, written by a program for a viewer or printer, not a user interface. | `FixedDocument`, `FixedDocumentSequence`, `FixedPage`, `PageContent`, `DocumentReference`, `Glyphs`, `GlyphRun`, `GlyphRunDrawing`, `GlyphTypeface` |
| Obsolete: WPF has ignored it since .NET 4. | `BitmapEffect` and what derives from it, `BitmapEffectInput`, `UIElement.BitmapEffect`, `UIElement.BitmapEffectInput` |
| Made and drawn by code, not in XAML. | `ContainerVisual`, `DrawingVisual`, `HostVisual` |
| A debugging aid. | `PresentationTraceSources` |
| The columns or rows follow the pointer while the splitter is dragged. | `GridSplitter.ShowsPreview`, `GridSplitter.PreviewStyle` |
| The toolkit places and draws on whole pixels. | `UIElement.SnapsToDevicePixels`, `FrameworkElement.UseLayoutRounding`, `GuidelineSet` |
| A hint on how WPF renders or measures, without another look. | `BitmapImage.CacheOption`, `BitmapImage.CreateOptions`, `BitmapImage.UriCachePolicy`, `CacheMode` and what derives from it, `UIElement.CacheMode`, `TextOptions`, `RenderOptions.CacheInvalidationThresholdMaximum`, `RenderOptions.CacheInvalidationThresholdMinimum`, `RenderOptions.CachingHint`, `RenderOptions.ClearTypeHint`, `RenderOptions.EdgeMode`, `VirtualizingPanel.CacheLength`, `VirtualizingPanel.CacheLengthUnit`, `VirtualizingPanel.IsContainerVirtualizable`, `VirtualizingPanel.IsVirtualizing`, `VirtualizingPanel.IsVirtualizingWhenGrouping`, `VirtualizingPanel.VirtualizationMode`, `DataGrid.EnableColumnVirtualization`, `DataGrid.EnableRowVirtualization` |
