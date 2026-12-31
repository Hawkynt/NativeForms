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
| elements | 14 | 29 | 73 | 305 |
| markup extensions | 0 | 0 | 0 | 17 |
| value converters | 0 | 0 | 0 | 7 |
| members | 59 | 11 | 340 | 1929 |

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
| 10 | `TabItem` | 67 | 710 | #482 |
| 11 | `TabControl` | 67 | 174 | #482 |
| 12 | `ControlTemplate` | 48 | 113 | #486 |
| 13 | `DataTemplate` | 48 | 63 | #486 |
| 14 | `GeometryDrawing` | 43 | 257 | #488 |
| 15 | `Trigger` | 41 | 135 | #487 |
| 16 | `DrawingGroup` | 41 | 75 | #488 |
| 17 | `RectangleGeometry` | 39 | 105 | #488 |
| 18 | `Binding` | 39 | 89 | #484 |
| 19 | `DrawingBrush` | 38 | 85 | #488 |
| 20 | `Path` | 37 | 132 | #488 |
| 21 | `MenuItem` | 34 | 239 | #482 |
| 22 | `ResourceDictionary` | 33 | 53 | #483 |
| 23 | `RotateTransform` | 32 | 89 | #488 |
| 24 | `SolidColorBrush` | 30 | 82 | #488 |
| 25 | `RadialGradientBrush` | 30 | 64 | #488 |
| 26 | `ImageBrush` | 29 | 127 | #488 |
| 27 | `ScaleTransform` | 28 | 44 | #488 |
| 28 | `ContentPresenter` | 28 | 43 | #486 |
| 29 | `Ellipse` | 27 | 51 | #488 |
| 30 | `Menu` | 27 | 32 | #482 |
| 31 | `FlowDocument` | 27 | 28 | #489 |
| 32 | `Paragraph` | 26 | 369 | #489 |
| 33 | `TranslateTransform` | 26 | 61 | #488 |
| 34 | `EllipseGeometry` | 23 | 89 | #488 |
| 35 | `Frame` | 22 | 109 | #490 |
| 36 | `GeometryGroup` | 21 | 43 | #488 |
| 37 | `ItemsControl` | 19 | 20 | #482 |
| 38 | `TransformGroup` | 18 | 30 | #488 |
| 39 | `XmlDataProvider` | 18 | 19 | #484 |
| 40 | `Separator` | 17 | 43 | #482 |
| 41 | `PathGeometry` | 16 | 48 | #488 |
| 42 | `Pen` | 15 | 38 | #488 |
| 43 | `ColorAnimation` | 15 | 26 | #487 |
| 44 | `Viewbox` | 15 | 18 | #481 |
| 45 | `Condition` | 13 | 45 | #487 |
| 46 | `VisualBrush` | 12 | 21 | #488 |
| 47 | `StopStoryboard` | 12 | 13 | #487 |
| 48 | `DataTrigger` | 11 | 46 | #487 |
| 49 | `BitmapImage` | 11 | 23 | #492 |
| 50 | `Line` | 10 | 37 | #488 |
| 51 | `DoubleAnimationUsingKeyFrames` | 10 | 23 | #487 |
| 52 | `ContextMenu` | 10 | 19 | #482 |
| 53 | `ParallelTimeline` | 10 | 17 | #487 |
| 54 | `SkewTransform` | 10 | 16 | #488 |
| 55 | `FlowDocumentPageViewer` | 10 | 10 | #489 |
| 56 | `PathFigure` | 9 | 28 | #488 |
| 57 | `LineGeometry` | 9 | 26 | #488 |
| 58 | `SplineDoubleKeyFrame` | 9 | 19 | #487 |
| 59 | `Expander` | 9 | 14 | #482 |
| 60 | `MultiBinding` | 9 | 14 | #484 |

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
| 3 | `FrameworkElement.Style` | 168 | 1484 | #483 |
| 4 | `FrameworkElement.Resources` | 165 | 185 | #483 |
| 5 | `Style.TargetType` | 158 | 460 | #483 |
| 6 | `Border.Background` | 143 | 319 | #488 |
| 7 | `Panel.Background` | 139 | 193 | #488 |
| 8 | `Shape.Fill` | 138 | 677 | #488 |
| 9 | `Border.BorderBrush` | 134 | 300 | #488 |
| 10 | `ButtonBase.Click` (partly) | 119 | 546 | #482 |
| 11 | `Storyboard.TargetProperty` | 102 | 381 | #487 |
| 12 | `Timeline.Duration` | 102 | 356 | #487 |
| 13 | `Shape.Stroke` | 99 | 413 | #488 |
| 14 | `FrameworkElement.Loaded` | 99 | 99 | #482 |
| 15 | `EventTrigger.RoutedEvent` | 96 | 197 | #487 |
| 16 | `Storyboard.TargetName` | 92 | 355 | #487 |
| 17 | `Shape.StrokeThickness` | 91 | 375 | #488 |
| 18 | `GradientStop.Color` | 89 | 669 | #488 |
| 19 | `GradientStop.Offset` | 89 | 664 | #488 |
| 20 | `Control.Background` | 88 | 248 | #488 |
| 21 | `ScrollViewer.HorizontalScrollBarVisibility` (partly) | 82 | 131 | #481 |
| 22 | `TextBlock.Foreground` | 80 | 177 | #488 |
| 23 | `FrameworkElement.Triggers` | 79 | 102 | #487 |
| 24 | `TextBlock.FontWeight` (partly) | 78 | 161 | #492 |
| 25 | `DoubleAnimation.To` | 77 | 243 | #487 |
| 26 | `GradientBrush.GradientStops` | 75 | 205 | #488 |
| 27 | `LinearGradientBrush.EndPoint` | 72 | 167 | #488 |
| 28 | `LinearGradientBrush.StartPoint` | 71 | 166 | #488 |
| 29 | `ItemsControl.ItemsSource` | 71 | 96 | #484 |
| 30 | `Page.WindowTitle` | 67 | 67 | #490 |
| 31 | `TextBlock.TextWrapping` | 66 | 170 | #489 |
| 32 | `DoubleAnimation.From` | 65 | 183 | #487 |
| 33 | `AutomationProperties.Name` | 63 | 164 | #482 |
| 34 | `Image.Source` | 62 | 115 | #492 |
| 35 | `Page.Foreground` | 62 | 62 | #488 |
| 36 | `Timeline.RepeatBehavior` | 51 | 128 | #487 |
| 37 | `TabItem.IsSelected` | 49 | 52 | #482 |
| 38 | `TabControl.TabStripPlacement` | 48 | 97 | #482 |
| 39 | `ItemsControl.ItemTemplate` | 45 | 51 | #486 |
| 40 | `TileBrush.TileMode` | 44 | 109 | #488 |
| 41 | `GeometryDrawing.Geometry` | 43 | 257 | #488 |
| 42 | `UIElement.RenderTransform` | 43 | 111 | #488 |
| 43 | `TileBrush.Viewport` | 43 | 109 | #488 |
| 44 | `Page.Background` | 43 | 43 | #488 |
| 45 | `GeometryDrawing.Brush` | 41 | 243 | #488 |
| 46 | `Trigger.Property` | 41 | 135 | #487 |
| 47 | `Trigger.Value` | 41 | 135 | #487 |
| 48 | `TextBlock.FontFamily` | 41 | 78 | #492 |
| 49 | `Timeline.AutoReverse` | 40 | 109 | #487 |
| 50 | `ScrollViewer.VerticalScrollBarVisibility` (partly) | 40 | 45 | #481 |
| 51 | `RectangleGeometry.Rect` | 39 | 104 | #488 |
| 52 | `Window.SizeToContent` | 39 | 39 | #490 |
| 53 | `ControlTemplate.TargetType` | 38 | 87 | #486 |
| 54 | `DrawingBrush.Drawing` | 38 | 85 | #488 |
| 55 | `TileBrush.ViewportUnits` | 38 | 85 | #488 |
| 56 | `UIElement.Focusable` | 38 | 76 | #482 |
| 57 | `HeaderedItemsControl.Header` | 36 | 256 | #482 |
| 58 | `Path.Data` | 36 | 130 | #488 |
| 59 | `UIElement.Opacity` | 34 | 67 | #488 |
| 60 | `DrawingGroup.Children` | 34 | 62 | #488 |
| 61 | `Style.Triggers` | 32 | 70 | #487 |
| 62 | `RotateTransform.Angle` | 30 | 80 | #488 |
| 63 | `ImageBrush.ImageSource` | 29 | 127 | #488 |
| 64 | `Brush.Opacity` | 29 | 99 | #488 |
| 65 | `Border.CornerRadius` | 29 | 82 | #488 |
| 66 | `Rectangle.RadiusX` | 29 | 63 | #488 |
| 67 | `Rectangle.RadiusY` | 29 | 63 | #488 |
| 68 | `BeginStoryboard.Name` | 29 | 36 | #487 |
| 69 | `Binding.Path` | 28 | 74 | #484 |
| 70 | `SolidColorBrush.Color` | 28 | 73 | #488 |
| 71 | `ControlTemplate.Triggers` | 28 | 54 | #487 |
| 72 | `Setter.TargetName` | 26 | 194 | #483 |
| 73 | `TranslateTransform.Y` | 26 | 57 | #488 |
| 74 | `Control.BorderBrush` | 25 | 30 | #488 |
| 75 | `Selector.SelectionChanged` (partly) | 24 | 39 | #482 |
| 76 | `EllipseGeometry.Center` | 23 | 89 | #488 |
| 77 | `EllipseGeometry.RadiusX` | 23 | 89 | #488 |
| 78 | `EllipseGeometry.RadiusY` | 23 | 89 | #488 |
| 79 | `Control.Foreground` | 23 | 62 | #488 |
| 80 | `Timeline.FillBehavior` | 23 | 49 | #487 |
| 81 | `UIElement.ClipToBounds` | 23 | 32 | #481 |
| 82 | `TranslateTransform.X` | 22 | 54 | #488 |
| 83 | `FrameworkElement.DataContext` | 22 | 32 | #484 |
| 84 | `EventTrigger.Actions` | 21 | 50 | #487 |
| 85 | `ScaleTransform.ScaleX` | 21 | 34 | #488 |
| 86 | `RotateTransform.CenterX` | 20 | 66 | #488 |
| 87 | `RotateTransform.CenterY` | 20 | 66 | #488 |
| 88 | `ButtonBase.Command` | 20 | 55 | #485 |
| 89 | `Style.BasedOn` | 20 | 48 | #483 |
| 90 | `ScaleTransform.ScaleY` | 20 | 33 | #488 |
| 91 | `Control.BorderThickness` | 20 | 24 | #481 |
| 92 | `ToggleButton.Checked` | 19 | 132 | #482 |
| 93 | `RangeBase.Value` | 19 | 44 | #482 |
| 94 | `XmlDataProvider.XPath` | 18 | 19 | #484 |
| 95 | `Frame.Source` | 17 | 103 | #490 |
| 96 | `FrameworkElement.ToolTip` | 17 | 68 | #482 |
| 97 | `RangeBase.Maximum` | 17 | 39 | #482 |
| 98 | `ItemsControl.ItemContainerStyle` | 17 | 23 | #483 |
| 99 | `TextElement.Foreground` | 16 | 38 | #488 |
| 100 | `ControllableStoryboardAction.BeginStoryboardName` | 16 | 31 | #487 |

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
| 34 | `Viewbox` | 18 | 26 |
| 35 | `InkCanvas` | 17 | 20 |
| 36 | `WebView` | 17 | 19 |
| 37 | `ProgressRing` | 17 | 18 |
| 38 | `MenuFlyoutItem` | 16 | 132 |
| 39 | `NumberBox` | 16 | 47 |
| 40 | `MenuFlyout` | 15 | 31 |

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
| `Border` | `Panel` | partial | Without its background and rounded corners. |
| `Button` | `Button` | partial |  |
| `Calendar` | `MonthCalendar` | partial |  |
| `Canvas` | `Panel` | mapped |  |
| `CheckBox` | `CheckBox` | mapped |  |
| `ColumnDefinition` | ColumnStyle | partial |  |
| `ComboBox` | `ComboBox` | partial |  |
| `ComboBoxItem` | an item of the list, its text | mapped |  |
| `DataGrid` | `DataGridView` | partial | Without columns and rows. |
| `DatePicker` | `DateTimePicker` | partial |  |
| `DockPanel` | `TableLayoutPanel` | mapped |  |
| `Grid` | `TableLayoutPanel` | partial |  |
| `GroupBox` | `GroupBox` | mapped |  |
| `Hyperlink` | the text of the caption | partial |  |
| `Image` | `PictureBox` | partial | Without the picture (#492). |
| `Italic` | the text of the caption | mapped |  |
| `Label` | `Label` | partial |  |
| `LineBreak` | a line break in the caption | mapped |  |
| `ListBox` | `ListBox` | partial |  |
| `ListBoxItem` | an item of the list, its text | partial |  |
| `ListView` | `ListBox` | partial | Without the columns of a GridView. |
| `ListViewItem` | an item of the list, its text | mapped |  |
| `NavigationWindow` | `Form` | partial | Buttons open the pages; there is no history (#490). |
| `Page` | `Form` | partial |  |
| `PasswordBox` | `TextBox` | partial |  |
| `ProgressBar` | `ProgressBar` | partial |  |
| `RadioButton` | `RadioButton` | partial |  |
| `RowDefinition` | RowStyle | partial |  |
| `Run` | the text of the caption | mapped |  |
| `ScrollViewer` | `Panel` | partial | Its bars show when needed. |
| `Slider` | `TrackBar` | partial |  |
| `Span` | the text of the caption | mapped |  |
| `StackPanel` | `TableLayoutPanel` | partial | Scrolls when its children do not fit. |
| `TextBlock` | `Label` | partial |  |
| `TextBox` | `TextBox` | partial |  |
| `ToggleButton` | `CheckBox` | partial | Looks like a check box. |
| `Underline` | the text of the caption | mapped |  |
| `UniformGrid` | `TableLayoutPanel` | mapped |  |
| `UserControl` | `UserControl` | mapped |  |
| `VirtualizingStackPanel` | `TableLayoutPanel` | partial | Has all its children, also those out of view. |
| `Window` | `Form` | partial |  |
| `WrapPanel` | `FlowLayoutPanel` | partial | Scrolls when its children do not fit. |

## Converted members

The last column has the elements where it is not every converted one.

| WPF | sets | | on | what differs |
|---|---|---|---|---|
| `Border.BorderThickness` | BorderStyle | mapped |  | With a BorderBrush one pixel is drawn in the colour of the theme; the rest is padding. |
| `Border.Padding` | Padding | mapped |  |  |
| `ButtonBase.Click` | Click | partial | Button |  |
| `Canvas.Bottom` | Anchor | mapped |  |  |
| `Canvas.Left` | Location | mapped |  |  |
| `Canvas.Right` | Anchor | mapped |  |  |
| `Canvas.Top` | Location | mapped |  |  |
| `ColumnDefinition.Width` | ColumnStyles | mapped |  |  |
| `ContentControl.Content` | Text, or the controls in it | mapped | Window, NavigationWindow, UserControl, ScrollViewer, Button, GroupBox, Label, CheckBox, RadioButton, ToggleButton, ComboBoxItem, ListBoxItem, ListViewItem |  |
| `Control.FontSize` | Font | mapped |  | In points instead of 1/96 inch. |
| `Control.FontWeight` | Font | partial |  | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `Control.Padding` | Padding | mapped |  |  |
| `Decorator.Child` | the controls in it | mapped | Border |  |
| `DockPanel.Dock` | the cell | mapped |  |  |
| `DockPanel.LastChildFill` | the cells | mapped |  |  |
| `FrameworkElement.Height` | Height | mapped |  |  |
| `FrameworkElement.HorizontalAlignment` | Anchor | mapped |  | Of a text, also its TextAlign. |
| `FrameworkElement.Margin` | Margin | mapped |  |  |
| `FrameworkElement.MaxHeight` | MaximumSize | mapped |  |  |
| `FrameworkElement.MaxWidth` | MaximumSize | mapped |  |  |
| `FrameworkElement.MinHeight` | MinimumSize | mapped |  |  |
| `FrameworkElement.MinWidth` | MinimumSize | mapped |  |  |
| `FrameworkElement.Name` | Name | mapped |  |  |
| `FrameworkElement.VerticalAlignment` | Anchor | mapped |  | Of a text, also its TextAlign. |
| `FrameworkElement.Width` | Width | mapped |  |  |
| `Grid.Column` | the cell | mapped |  |  |
| `Grid.ColumnDefinitions` | ColumnStyles | mapped |  |  |
| `Grid.ColumnSpan` | SetColumnSpan | mapped |  |  |
| `Grid.Row` | the cell | mapped |  |  |
| `Grid.RowDefinitions` | RowStyles | mapped |  |  |
| `Grid.RowSpan` | SetRowSpan | mapped |  |  |
| `Grid.ShowGridLines` | CellBorderStyle | mapped |  |  |
| `HeaderedContentControl.Header` | Text | mapped | GroupBox |  |
| `ItemsControl.Items` | Items | partial | ComboBox, ListBox, ListView |  |
| `Page.Content` | the controls in it | mapped |  |  |
| `Page.Title` | Text | mapped |  |  |
| `Panel.Children` | Controls | mapped |  |  |
| `Panel.ZIndex` | the order in Controls | mapped |  | In a Canvas; the cells of a table do not overlap. |
| `RowDefinition.Height` | RowStyles | mapped |  |  |
| `Run.Text` | Text | mapped |  |  |
| `ScrollViewer.HorizontalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `ScrollViewer.VerticalScrollBarVisibility` | AutoScroll | partial | ScrollViewer | A hidden bar is shown, which the report says. |
| `Selector.SelectedIndex` | SelectedIndex | partial | ComboBox, ListBox, ListView |  |
| `Selector.SelectionChanged` | SelectedIndexChanged | partial | ComboBox, ListBox, ListView |  |
| `Span.Inlines` | Text | mapped |  | Without its formatting. |
| `StackPanel.Orientation` | the cells | mapped |  |  |
| `TextBlock.FontSize` | Font | mapped | TextBlock | In points instead of 1/96 inch. |
| `TextBlock.FontWeight` | Font | partial | TextBlock | Bold and heavier are bold, normal is regular; the report has any other weight. |
| `TextBlock.Inlines` | Text | mapped |  | Without its formatting. |
| `TextBlock.Padding` | Padding | mapped |  |  |
| `TextBlock.Text` | Text | mapped |  |  |
| `TextBlock.TextAlignment` | TextAlign | mapped | TextBlock | Justify becomes left, which the report says. |
| `TextBox.Text` | Text | mapped |  |  |
| `TextBoxBase.AcceptsReturn` | Multiline | mapped | TextBox |  |
| `TextBoxBase.IsReadOnly` | ReadOnly | mapped | TextBox |  |
| `TextBoxBase.TextChanged` | TextChanged | mapped | TextBox |  |
| `ToggleButton.IsChecked` | Checked | mapped |  |  |
| `UIElement.IsEnabled` | Enabled | mapped |  |  |
| `UIElement.Visibility` | Visible | mapped |  | Hidden keeps its place in a panel that has room for what is in it. |
| `UniformGrid.Columns` | ColumnCount | mapped |  |  |
| `UniformGrid.FirstColumn` | the cells | mapped |  |  |
| `UniformGrid.Rows` | RowCount | mapped |  |  |
| `VirtualizingStackPanel.Orientation` | the cells | mapped |  |  |
| `Window.Title` | Text | mapped |  |  |
| `WrapPanel.Orientation` | FlowDirection | mapped |  |  |

## Open, by issue

A type appears once, its own members under the issue that has them.

### Layout (#481)

Types (4): `Decorator`, `GridSplitter`, `InkPresenter`, `Viewbox`

| members (68) of | |
|---|---|
| `AnchoredBlock` | BorderThickness, Margin, Padding |
| `Block` | BorderThickness, FlowDirection, Margin, Padding |
| `ColumnDefinition` | MaxWidth, MinWidth |
| `Control` | BorderThickness, HorizontalContentAlignment, VerticalContentAlignment |
| `DataGrid` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `DataGridColumn` | MaxWidth, MinWidth |
| `DefinitionBase` | SharedSizeGroup |
| `Floater` | HorizontalAlignment |
| `FlowDocument` | FlowDirection |
| `FlowDocumentScrollViewer` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `FrameworkElement` | FlowDirection, FlowDirection, LayoutTransform |
| `Grid` | IsSharedSizeScope |
| `GridSplitter` | DragIncrement, KeyboardIncrement, ResizeBehavior, ResizeDirection, ShowsPreview |
| `InkPresenter` | Strokes |
| `Inline` | FlowDirection |
| `ListItem` | BorderThickness, FlowDirection, Margin, Padding |
| `Panel` | IsItemsHost |
| `RowDefinition` | MaxHeight, MinHeight |
| `ScrollViewer` | CanContentScroll, CanContentScroll, IsDeferredScrollingEnabled, IsDeferredScrollingEnabled, PanningDeceleration, PanningDeceleration, PanningMode, PanningMode, PanningRatio, PanningRatio, ScrollChanged |
| `StackPanel` | CanHorizontallyScroll, CanVerticallyScroll, ScrollOwner |
| `TableCell` | BorderThickness, FlowDirection, Padding |
| `TextBoxBase` | HorizontalScrollBarVisibility, VerticalScrollBarVisibility |
| `UIElement` | ClipToBounds |
| `Viewbox` | Stretch, StretchDirection |
| `VirtualizingPanel` | ScrollUnit |
| `VirtualizingStackPanel` | CanHorizontallyScroll, CanVerticallyScroll, CleanUpVirtualizedItem, ScrollOwner |
| `WrapPanel` | ItemHeight, ItemWidth |

### The control set (#482)

Types (40): `ColorConvertedBitmapExtension`, `ContentControl`, `ContentElement`, `ContextMenu`, `Control`, `DataGridCheckBoxColumn`, `DataGridComboBoxColumn`, `DataGridHyperlinkColumn`, `DataGridTemplateColumn`, `DataGridTextColumn`, `DependencyObject`, `Expander`, `FrameworkContentElement`, `FrameworkElement`, `GestureRecognizer`, `GridView`, `GridViewColumn`, `HeaderedContentControl`, `HeaderedItemsControl`, `InkCanvas`, `ItemsControl`, `MediaElement`, `MediaPlayer`, `Menu`, `MenuItem`, `Popup`, `RepeatButton`, `ScrollBar`, `Separator`, `StatusBar`, `StatusBarItem`, `TabControl`, `TabItem`, `ToolBar`, `ToolBarTray`, `ToolTip`, `TreeView`, `TreeViewItem`, `UIElement`, `WebBrowser`

| members (644) of | |
|---|---|
| `AutomationProperties` | AcceleratorKey, AccessKey, AutomationId, HeadingLevel, HelpText, IsColumnHeader, IsDialog, IsOffscreenBehavior, IsRequiredForForm, IsRowHeader, ItemStatus, ItemType, LabeledBy, LiveSetting, Name, PositionInSet, SizeOfSet |
| `BindingOperations` | SourceUpdatingBindingGroups, SourceUpdatingBindings |
| `Button` | IsCancel, IsDefault |
| `ButtonBase` | ClickMode |
| `Calendar` | BlackoutDates, DisplayDate, DisplayDateChanged, DisplayDateEnd, DisplayDateStart, DisplayMode, DisplayModeChanged, FirstDayOfWeek, IsTodayHighlighted, SelectedDate, SelectedDates, SelectedDatesChanged, SelectionMode, SelectionModeChanged |
| `ComboBox` | DropDownClosed, DropDownOpened, IsDropDownOpen, IsEditable, IsReadOnly, MaxDropDownHeight, ShouldPreserveUserEnteredPrefix, StaysOpenOnEdit, Text |
| `ContentElement` | AllowDrop, DragEnter, DragLeave, DragOver, Drop, Focusable, FocusableChanged, GiveFeedback, GotFocus, GotKeyboardFocus, GotMouseCapture, GotStylusCapture, GotTouchCapture, IsEnabled, IsEnabledChanged, IsKeyboardFocusWithinChanged, IsKeyboardFocusedChanged, IsMouseCaptureWithinChanged, IsMouseCapturedChanged, IsMouseDirectlyOverChanged, IsStylusCaptureWithinChanged, IsStylusCapturedChanged, IsStylusDirectlyOverChanged, KeyDown, KeyUp, LostFocus, LostKeyboardFocus, LostMouseCapture, LostStylusCapture, LostTouchCapture, MouseDown, MouseEnter, MouseLeave, MouseLeftButtonDown, MouseLeftButtonUp, MouseMove, MouseRightButtonDown, MouseRightButtonUp, MouseUp, MouseWheel, PreviewDragEnter, PreviewDragLeave, PreviewDragOver, PreviewDrop, PreviewGiveFeedback, PreviewGotKeyboardFocus, PreviewKeyDown, PreviewKeyUp, PreviewLostKeyboardFocus, PreviewMouseDown, PreviewMouseLeftButtonDown, PreviewMouseLeftButtonUp, PreviewMouseMove, PreviewMouseRightButtonDown, PreviewMouseRightButtonUp, PreviewMouseUp, PreviewMouseWheel, PreviewQueryContinueDrag, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, PreviewTextInput, PreviewTouchDown, PreviewTouchMove, PreviewTouchUp, QueryContinueDrag, QueryCursor, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp, TextInput, TouchDown, TouchEnter, TouchLeave, TouchMove, TouchUp |
| `ContextMenu` | Closed, CustomPopupPlacementCallback, HasDropShadow, HorizontalOffset, IsOpen, Opened, Placement, PlacementRectangle, PlacementTarget, StaysOpen, VerticalOffset |
| `ContextMenuService` | ContextMenu, ContextMenuClosing, ContextMenuOpening, HasDropShadow, HorizontalOffset, IsEnabled, Placement, PlacementRectangle, PlacementTarget, ShowOnDisabled, VerticalOffset |
| `Control` | IsTabStop, MouseDoubleClick, PreviewMouseDoubleClick, TabIndex |
| `DataGrid` | AddingNewItem, AreRowDetailsFrozen, AutoGenerateColumns, AutoGeneratedColumns, AutoGeneratingColumn, BeginningEdit, CanUserAddRows, CanUserDeleteRows, CanUserReorderColumns, CanUserResizeColumns, CanUserResizeRows, CanUserSortColumns, CellEditEnding, ClipboardCopyMode, ColumnDisplayIndexChanged, ColumnHeaderDragCompleted, ColumnHeaderDragDelta, ColumnHeaderDragStarted, ColumnHeaderHeight, ColumnReordered, ColumnReordering, ColumnWidth, Columns, CopyingRowClipboardContent, CurrentCell, CurrentCellChanged, CurrentColumn, CurrentItem, FrozenColumnCount, GridLinesVisibility, HeadersVisibility, InitializingNewItem, IsReadOnly, LoadingRow, LoadingRowDetails, MaxColumnWidth, MinColumnWidth, MinRowHeight, PreparingCellForEdit, RowDetailsVisibilityChanged, RowDetailsVisibilityMode, RowEditEnding, RowHeaderWidth, RowHeight, RowValidationRules, SelectedCellsChanged, SelectionMode, SelectionUnit, Sorting, UnloadingRow, UnloadingRowDetails |
| `DataGridBoundColumn` | Binding |
| `DataGridCheckBoxColumn` | IsThreeState |
| `DataGridColumn` | CanUserReorder, CanUserResize, CanUserSort, ClipboardContentBinding, CopyingCellClipboardContent, DisplayIndex, Header, IsReadOnly, PastingCellClipboardContent, SortDirection, SortMemberPath, Visibility, Width |
| `DataGridComboBoxColumn` | SelectedItemBinding, SelectedValueBinding, TextBinding |
| `DataGridHyperlinkColumn` | ContentBinding, TargetName |
| `DataGridTextColumn` | FontSize |
| `DatePicker` | BlackoutDates, CalendarClosed, CalendarOpened, DateValidationError, DisplayDate, DisplayDateEnd, DisplayDateStart, FirstDayOfWeek, IsDropDownOpen, IsTodayHighlighted, SelectedDate, SelectedDateChanged, SelectedDateFormat, Text |
| `EventManager` | RoutedEventsForOwner |
| `Expander` | Collapsed, ExpandDirection, Expanded, IsExpanded |
| `FocusManager` | FocusedElement, GotFocus, IsFocusScope, LostFocus |
| `FrameworkContentElement` | ContextMenu, ContextMenuClosing, ContextMenuOpening, Cursor, ForceCursor, Initialized, InputScope, Loaded, Name, Tag, ToolTip, ToolTipClosing, ToolTipOpening, Unloaded |
| `FrameworkElement` | ContextMenu, ContextMenuClosing, ContextMenuOpening, Cursor, ForceCursor, Initialized, InputScope, Loaded, RequestBringIntoView, SizeChanged, Tag, ToolTip, ToolTipClosing, ToolTipOpening, Unloaded |
| `Freezable` | Changed |
| `GridView` | AllowsColumnReorder, ColumnCollection, ColumnHeaderContextMenu, ColumnHeaderStringFormat, ColumnHeaderToolTip, Columns |
| `GridViewColumn` | DisplayMemberBinding, Header, Width |
| `HeaderedItemsControl` | Header |
| `InkCanvas` | ActiveEditingModeChanged, Bottom, Children, DefaultDrawingAttributes, DefaultDrawingAttributesReplaced, DefaultStylusPointDescription, EditingMode, EditingModeChanged, EditingModeInverted, EditingModeInvertedChanged, EraserShape, Gesture, Left, MoveEnabled, PreferredPasteFormats, ResizeEnabled, Right, SelectionChanged, SelectionChanging, SelectionMoved, SelectionMoving, SelectionResized, SelectionResizing, StrokeCollected, StrokeErased, StrokeErasing, Strokes, StrokesReplaced, Top, UseCustomCursor |
| `InputMethod` | HandwritingState, ImeConversionMode, ImeSentenceMode, ImeState, InputScope, IsInputMethodEnabled, IsInputMethodSuspended, MicrophoneState, PreferredImeConversionMode, PreferredImeSentenceMode, PreferredImeState, SpeechMode, StateChanged |
| `ItemsControl` | AlternationCount, IsTextSearchCaseSensitive, IsTextSearchEnabled |
| `KeyboardNavigation` | AcceptsReturn, ControlTabNavigation, DirectionalNavigation, IsTabStop, TabIndex, TabNavigation |
| `Label` | Target |
| `ListBox` | SelectionMode |
| `ListBoxItem` | IsSelected, Selected, Unselected |
| `ListView` | View |
| `MediaElement` | Balance, BufferingEnded, BufferingStarted, Clock, IsMuted, LoadedBehavior, MediaEnded, MediaFailed, MediaOpened, Position, ScriptCommand, ScrubbingEnabled, Source, SpeedRatio, Stretch, StretchDirection, UnloadedBehavior, Volume |
| `MediaPlayer` | Balance, BufferingEnded, BufferingStarted, Clock, IsMuted, MediaEnded, MediaFailed, MediaOpened, Position, ScriptCommand, ScrubbingEnabled, SpeedRatio, Volume |
| `Menu` | IsMainMenu |
| `MenuItem` | Checked, Click, IsCheckable, IsChecked, IsSubmenuOpen, StaysOpenOnClick, SubmenuClosed, SubmenuOpened, Unchecked |
| `PasswordBox` | IsInactiveSelectionHighlightEnabled, MaxLength, Password, PasswordChanged, PasswordChar |
| `Popup` | AllowsTransparency, Child, Closed, CustomPopupPlacementCallback, HorizontalOffset, IsOpen, Opened, Placement, PlacementRectangle, PlacementTarget, PopupAnimation, StaysOpen, VerticalOffset |
| `ProgressBar` | IsIndeterminate, Orientation |
| `RadioButton` | GroupName |
| `RangeBase` | LargeChange, Maximum, Minimum, SmallChange, Value, ValueChanged |
| `RepeatButton` | Delay, Interval |
| `ScrollBar` | Orientation, Scroll, ViewportSize |
| `Selector` | IsSelected, Selected, Unselected |
| `Slider` | AutoToolTipPlacement, AutoToolTipPrecision, Delay, Interval, IsDirectionReversed, IsMoveToPointEnabled, IsSelectionRangeEnabled, IsSnapToTickEnabled, Orientation, SelectionEnd, SelectionStart, TickFrequency, TickPlacement, Ticks |
| `Stylus` | GotStylusCapture, IsFlicksEnabled, IsPressAndHoldEnabled, IsTapFeedbackEnabled, IsTouchFeedbackEnabled, LostStylusCapture, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp |
| `TabControl` | TabStripPlacement |
| `TabItem` | IsSelected |
| `TextBox` | CaretIndex, CharacterCasing, MaxLength, MaxLines, MinLines, SelectedText, SelectionLength, SelectionStart, TextAlignment |
| `TextBoxBase` | AcceptsTab, AutoWordSelection, IsInactiveSelectionHighlightEnabled, IsReadOnlyCaretVisible, IsUndoEnabled, SelectionChanged, UndoLimit |
| `TextSearch` | Text, TextPath |
| `ToggleButton` | Checked, Indeterminate, IsThreeState, Unchecked |
| `ToolBar` | Band, BandIndex, IsOverflowOpen, OverflowMode |
| `ToolBarTray` | IsLocked, IsLocked, Orientation, ToolBars |
| `ToolTip` | Closed, CustomPopupPlacementCallback, HasDropShadow, HorizontalOffset, IsOpen, Opened, Placement, PlacementRectangle, PlacementTarget, ShowsToolTipOnKeyboardFocus, StaysOpen, VerticalOffset |
| `ToolTipService` | BetweenShowDelay, HasDropShadow, HorizontalOffset, InitialShowDelay, IsEnabled, Placement, PlacementRectangle, PlacementTarget, ShowDuration, ShowOnDisabled, ShowsToolTipOnKeyboardFocus, ToolTip, ToolTipClosing, ToolTipOpening, VerticalOffset |
| `TreeView` | SelectedItemChanged |
| `TreeViewItem` | Collapsed, Expanded, IsExpanded, IsSelected, Selected, Unselected |
| `UIElement` | AllowDrop, DragEnter, DragLeave, DragOver, Drop, Focusable, FocusableChanged, GiveFeedback, GotFocus, GotKeyboardFocus, GotMouseCapture, GotStylusCapture, GotTouchCapture, IsEnabledChanged, IsHitTestVisible, IsHitTestVisibleChanged, IsKeyboardFocusWithinChanged, IsKeyboardFocusedChanged, IsManipulationEnabled, IsMouseCaptureWithinChanged, IsMouseCapturedChanged, IsMouseDirectlyOverChanged, IsStylusCaptureWithinChanged, IsStylusCapturedChanged, IsStylusDirectlyOverChanged, IsVisibleChanged, KeyDown, KeyUp, LayoutUpdated, LostFocus, LostKeyboardFocus, LostMouseCapture, LostStylusCapture, LostTouchCapture, ManipulationBoundaryFeedback, ManipulationCompleted, ManipulationDelta, ManipulationInertiaStarting, ManipulationStarted, ManipulationStarting, MouseDown, MouseEnter, MouseLeave, MouseLeftButtonDown, MouseLeftButtonUp, MouseMove, MouseRightButtonDown, MouseRightButtonUp, MouseUp, MouseWheel, PreviewDragEnter, PreviewDragLeave, PreviewDragOver, PreviewDrop, PreviewGiveFeedback, PreviewGotKeyboardFocus, PreviewKeyDown, PreviewKeyUp, PreviewLostKeyboardFocus, PreviewMouseDown, PreviewMouseLeftButtonDown, PreviewMouseLeftButtonUp, PreviewMouseMove, PreviewMouseRightButtonDown, PreviewMouseRightButtonUp, PreviewMouseUp, PreviewMouseWheel, PreviewQueryContinueDrag, PreviewStylusButtonDown, PreviewStylusButtonUp, PreviewStylusDown, PreviewStylusInAirMove, PreviewStylusInRange, PreviewStylusMove, PreviewStylusOutOfRange, PreviewStylusSystemGesture, PreviewStylusUp, PreviewTextInput, PreviewTouchDown, PreviewTouchMove, PreviewTouchUp, QueryContinueDrag, QueryCursor, RenderSize, StylusButtonDown, StylusButtonUp, StylusDown, StylusEnter, StylusInAirMove, StylusInRange, StylusLeave, StylusMove, StylusOutOfRange, StylusSystemGesture, StylusUp, TextInput, TouchDown, TouchEnter, TouchLeave, TouchMove, TouchUp |
| `VisualTreeHelper` | XSnappingGuidelines, YSnappingGuidelines |
| `WebBrowser` | LoadCompleted, Navigated, Navigating, ObjectForScripting, Source |

### Styles and resources (#483)

Types (14): `ComponentResourceKey`, `DynamicResource`, `EventSetter`, `ResourceDictionary`, `Setter`, `StaticResource`, `Style`, `StyleSelector`, `ThemeDictionary`, `x:Array`, `x:Null`, `x:Reference`, `x:Static`, `x:Type`

| members (57) of | |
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
| `FrameworkContentElement` | FocusVisualStyle, OverridesDefaultStyle, Resources, Style |
| `FrameworkElement` | FocusVisualStyle, OverridesDefaultStyle, Resources, Style |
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

| members (32) of | |
|---|---|
| `ButtonBase` | Command, CommandParameter, CommandTarget |
| `CommandBinding` | CanExecute, Command, Executed, PreviewCanExecute, PreviewExecuted |
| `ContentElement` | CommandBindings, InputBindings |
| `Hyperlink` | Command, CommandParameter, CommandTarget |
| `InputBinding` | Command, CommandParameter, CommandTarget, Gesture |
| `KeyBinding` | Key, Modifiers |
| `MenuItem` | Command, CommandParameter, CommandTarget, InputGestureText |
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

| members (198) of | |
|---|---|
| `AccessText` | Background, Foreground |
| `AnchoredBlock` | BorderBrush |
| `ArcSegment` | IsLargeArc, Point, RotationAngle, Size, SweepDirection |
| `BezierSegment` | Point1, Point2, Point3 |
| `BitmapCacheBrush` | AutoLayoutContent, BitmapCache, Target |
| `Block` | BorderBrush |
| `BlurEffect` | KernelType, Radius, RenderingBias |
| `Border` | Background, BorderBrush, CornerRadius |
| `Brush` | Opacity, RelativeTransform, Transform |
| `BulletDecorator` | Background |
| `CombinedGeometry` | Geometry1, Geometry2, GeometryCombineMode |
| `Control` | Background, BorderBrush, Foreground |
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
| `Page` | Background, Foreground |
| `Panel` | Background |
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
| `TextBlock` | Background, Foreground, Foreground |
| `TextBoxBase` | CaretBrush, SelectionBrush, SelectionOpacity, SelectionTextBrush |
| `TextEffect` | Clip, Foreground |
| `TextElement` | Background, Foreground, Foreground |
| `TileBrush` | AlignmentX, AlignmentY, Stretch, TileMode, Viewbox, ViewboxUnits, Viewport, ViewportUnits |
| `ToolBarTray` | Background |
| `TransformGroup` | Children |
| `TranslateTransform` | X, Y |
| `UIElement` | Clip, Effect, Opacity, OpacityMask, RenderTransform, RenderTransformOrigin |
| `VideoDrawing` | Player, Rect |
| `VisualBrush` | AutoLayoutContent, Visual |
| `WindowChrome` | CornerRadius |

### Text (#489)

Types (24): `AccessText`, `BlockUIContainer`, `DocumentPageView`, `DocumentViewer`, `Figure`, `Floater`, `FlowDocument`, `FlowDocumentPageViewer`, `FlowDocumentReader`, `FlowDocumentScrollViewer`, `InlineUIContainer`, `List`, `ListItem`, `Paragraph`, `RichTextBox`, `Section`, `Table`, `TableCell`, `TableColumn`, `TableRow`, `TableRowGroup`, `TextDecoration`, `TextEffect`, `ZoomPercentageConverter`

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
