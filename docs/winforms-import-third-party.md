# Importing WinForms: third-party suites

<!-- Generated from the mapping files in NativeForms.Design/Import/Mappings by WinFormsThirdPartyCoverageTests; do not edit.
     Regenerate with NATIVEFORMS_REGENERATE_DOCS=1 after changing a file. -->

The mapping files the designer ships for third-party control suites (#473), and what each maps. The format,
where files are read from and how to write one are in [the mapping-file reference](winforms-import-mapping-files.md);
the WinForms controls themselves are in [the mapping](winforms-import.md).

A type's members are the ones its file lists, including those it inherits from the suite's base entries
(the WinForms members it inherits are in the mapping). Each member ends in a tier: **native** (the same,
renamed or converted), **translate**, **compat**, **drop** or **unsupported**; a type without a target
becomes a **placeholder** panel or is kept under **`#if WINFORMS_ORIGINAL`**.

| Suite | File | Version | Namespaces | Types |
| --- | --- | ---: | --- | ---: |
| DockPanelSuite | `dockpanelsuite.json` | 1 | `WeifenLuo.WinFormsUI.Docking` | 12 |
| FarsiLibrary TabStrip | `farsilibrary.json` | 1 | `FarsiLibrary.Win` | 5 |
| FastColoredTextBox | `fastcoloredtextbox.json` | 1 | `FastColoredTextBoxNS` | 2 |
| Krypton | `krypton.json` | 1 | `Krypton.Toolkit` | 15 |
| Krypton (ComponentFactory) | `krypton-componentfactory.json` | 1 | `ComponentFactory.Krypton.Toolkit` | 15 |
| MetroFramework | `metroframework.json` | 1 | `MetroFramework.Controls`, `MetroFramework.Components` | 17 |
| ObjectListView | `objectlistview.json` | 1 | `BrightIdeasSoftware` | 5 |
| ScintillaNET | `scintillanet.json` | 1 | `ScintillaNET` | 2 |

## DockPanelSuite

Packages a converted project drops: `DockPanelSuite`, `DockPanelSuite.ThemeVS2003`, `DockPanelSuite.ThemeVS2005`, `DockPanelSuite.ThemeVS2005Multithreading`, `DockPanelSuite.ThemeVS2012`, `DockPanelSuite.ThemeVS2013`, `DockPanelSuite.ThemeVS2015`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `DockPanel` | `DockPanel` | 5 | 1 | – | 6 | 13 |
| `DockContent` | `DockContent` | 10 | 4 | – | 3 | 11 |
| `DockContentEventArgs` | `DockContentEventArgs` | – | – | – | – | – |
| `VS2015BlueTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2015LightTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2015DarkTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2013BlueTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2013LightTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2013DarkTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2012LightTheme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2005Theme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `VS2003Theme` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |

- `DockPanel`
  - `AllowEndUserDocking`: Set AllowFloat and AllowAutoHide on each DockContent.
  - `AllowEndUserNestedDocking`: Contents can always dock beside each other.
  - `DockLeftPortion`: Edge sizes follow the user's dragging and SaveLayout; there is no portion to set.
  - `DockRightPortion`: Edge sizes follow the user's dragging and SaveLayout; there is no portion to set.
  - `DockTopPortion`: Edge sizes follow the user's dragging and SaveLayout; there is no portion to set.
  - `DockBottomPortion`: Edge sizes follow the user's dragging and SaveLayout; there is no portion to set.
  - `ShowAutoHideContentOnHover`: An auto-hidden content slides out on a click on its tab.
  - `DefaultFloatWindowSize`: A floating window takes the content's size.
  - `ActiveDocument`: Read ActiveContent and check its DockState for Document.
  - `Documents`: Filter Contents by DockState.Document.
  - `ContentAdded`: Contents are added by code; act where Add is called.
  - `ActivePaneChanged`: Panes are not exposed; handle ActiveContentChanged.
  - `LoadFromXml`: Call LoadLayout with the text SaveLayout wrote and a function from PersistId to content.

- `DockContent`
  - `DockAreas`: Set AllowFloat and AllowAutoHide; every edge stays allowed.
  - `HideOnClose`: Handle CloseRequested, cancel it and set DockState to Hidden.
  - `AllowEndUserDocking`: Set AllowFloat and AllowAutoHide.
  - `Icon`: Put the image in the DockPanel's ImageList and set ImageIndex or ImageKey.
  - `TabPageContextMenuStrip`: Handle MouseUp on the DockPanel and look the tab up with TabAt.
  - `ToolTipText`: No tab tooltip.
  - `DockHandler`: The DockContent itself has the members the handler had.
  - `Pane`: Panes are not exposed; use DockBeside and DockAsTab.
  - `FormClosing`: Handle CloseRequested, which can be cancelled.
  - `FormClosed`: Handle the DockPanel's ContentClosed.
  - `FloatAt`: Call Float; the floating window opens where the content last floated.

- `VS2015BlueTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2015LightTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2015DarkTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2013BlueTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2013LightTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2013DarkTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2012LightTheme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2005Theme`: Themes have no counterpart; the panel draws the platform theme.

- `VS2003Theme`: Themes have no counterpart; the panel draws the platform theme.

## FarsiLibrary TabStrip

Packages a converted project drops: `TabStrip`, `FarsiLibrary.Win`, `FarsiLibrary.Win.FATabStrip`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `FATabStrip` | `TabControl` | 3 | 5 | – | 8 | 3 |
| `FATabStripItem` | `TabPage` | 2 | 2 | – | – | 4 |
| `FATabStripItemCollection` | `TabPageCollection` | – | – | – | – | – |
| `TabStripItemClosingEventArgs` | `TabPageCancelEventArgs` | 2 | 1 | – | – | – |
| `TabStripItemChangedEventArgs` | `TabControlEventArgs` | 1 | – | – | – | 1 |

- `FATabStrip`
  - `ShowMenu`: TabControl has no menu of its pages; show a ContextMenuStrip with an item for each of TabPages.
  - `HitTest`: Compare the point with GetTabRect of each page.
  - `GetTabItemByPoint`: Compare the point with GetTabRect of each page.

- `FATabStripItem`
  - `CanClose`: Cancel TabClosing for a page that must stay.
  - `Image`: Put the image into the tab control's ImageList and set ImageIndex or ImageKey.
  - `IsDrawn`: Whether the tab has room in the strip; TabControl scrolls its tabs.
  - `Changed`: Handle TextChanged for the caption.

- `TabStripItemChangedEventArgs`
  - `ChangeType`: The event comes for a selected page only.

## FastColoredTextBox

Packages a converted project drops: `FCTB`, `FastColoredTextBox`, `FastColoredTextBox.Net5`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `FastColoredTextBox` | `CodeTextBox` | 26 | 6 | – | 13 | 31 |
| `TextChangedEventArgs` | `System.EventArgs` | – | – | – | – | – |

- `FastColoredTextBox`
  - `Language`: Set Tokenizer or StatefulTokenizer to a tokenizer for the language.
  - `DescriptionFile`: XML syntax descriptions have no counterpart; set Tokenizer to a tokenizer for the language.
  - `CommentPrefix`: No comment command; the tokenizer knows the language's comments.
  - `LeftBracket`: Set BracketPairs, which lists every pair.
  - `RightBracket`: Set BracketPairs, which lists every pair.
  - `LeftBracket2`: Set BracketPairs, which lists every pair.
  - `RightBracket2`: Set BracketPairs, which lists every pair.
  - `BracketsHighlightStrategy`: Set MatchBrackets to highlight the bracket that matches the caret's.
  - `Hotkeys`: CodeTextBox's keys are fixed; handle KeyDown for more.
  - `WordWrapMode`: CodeTextBox wraps at word boundaries, at WordWrapColumn when that is set.
  - `VirtualSpace`: The caret stays inside the text.
  - `LineNumberColor`: CodeTextBox draws the gutter in the theme's colours.
  - `IndentBackColor`: CodeTextBox draws the gutter in the theme's colours.
  - `ServiceLinesColor`: CodeTextBox draws the gutter in the theme's colours.
  - `FoldingIndicatorColor`: CodeTextBox draws folding in the theme's colours.
  - `SelectionColor`: CodeTextBox draws the selection in the theme's colour.
  - `CaretColor`: CodeTextBox draws the caret in the theme's colour.
  - `DisabledColor`: CodeTextBox draws a disabled box in the theme's colours.
  - `LeftPadding`: The gutter sizes itself.
  - `SelectionChangedDelayed`: No selection event; read SelectionStart when needed.
  - `SelectionChanged`: No selection event; read SelectionStart when needed.
  - `ToolTipNeeded`: Set HoverSource, which CodeTextBox asks for the text under the pointer.
  - `AutoIndentNeeded`: Set IndentationStrategy.
  - `VisualMarkerClick`: A click on a gutter marker raises GutterMarkerClick.
  - `PaintLine`: Lines cannot be painted over; add a TextMarker to underline or colour a range.
  - `LineInserted`: Handle TextChanged.
  - `LineRemoved`: Handle TextChanged.
  - `CustomAction`: Handle KeyDown.
  - `ShowGoToDialog`: No go-to dialog; ask for the line and call Select with GetFirstCharIndexFromLine.
  - `IncreaseIndent`: Tab indents the selected lines.
  - `DecreaseIndent`: Shift+Tab outdents the selected lines.

## Krypton

Packages a converted project drops: `Krypton.Toolkit`, `Krypton.Standard.Toolkit`, `Krypton.Toolkit.Canary`, `Krypton.Toolkit.Nightly`, `Krypton.Toolkit.Lite`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `KryptonButton` | `Button` | 5 | – | – | 18 | 4 |
| `KryptonLabel` | `Label` | 2 | – | – | 18 | 5 |
| `KryptonTextBox` | `TextBox` | 10 | – | – | 19 | 4 |
| `KryptonRichTextBox` | `RichTextBox` | 4 | – | – | 18 | 3 |
| `KryptonPanel` | `Panel` | – | – | – | 18 | 2 |
| `KryptonCheckBox` | `CheckBox` | 7 | – | – | 18 | 4 |
| `KryptonRadioButton` | `RadioButton` | 4 | – | – | 18 | 4 |
| `KryptonComboBox` | `ComboBox` | 10 | – | – | 19 | 3 |
| `KryptonListBox` | `ListBox` | 7 | – | – | 20 | 2 |
| `KryptonNumericUpDown` | `NumericUpDown` | 7 | – | – | 19 | 4 |
| `KryptonGroupBox` | `GroupBox` | 7 | – | – | 25 | 5 |
| `KryptonForm` | `Form` | – | – | – | 17 | 1 |
| `KryptonManager` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `KryptonPalette` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `KryptonCustomPaletteBase` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |

- `KryptonButton`
  - `Values.ExtraText`: A button shows one text.
  - `Orientation`: Buttons are horizontal.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonLabel`
  - `Values.ExtraText`: A label shows one text.
  - `Values.Image`: Put a PictureBox beside the label.
  - `Orientation`: Labels are horizontal.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonTextBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart; put a Button beside it.
  - `ScrollBars`: A multi-line box shows its scroll bars when the text needs them.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonRichTextBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonPanel`
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonCheckBox`
  - `Values.ExtraText`: A check box shows one text.
  - `CheckPosition`: The box sits before the text.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonRadioButton`
  - `Values.ExtraText`: A radio button shows one text.
  - `CheckPosition`: The circle sits before the text.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonComboBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonListBox`
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonNumericUpDown`
  - `Hexadecimal`: The box shows decimal numbers.
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonGroupBox`
  - `Values.Description`: A group box shows one caption.
  - `Values.Image`: A group box shows no image.
  - `Panel`: The group box holds its controls itself; use its members.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonForm`
  - `ButtonSpecs`: Caption buttons have no counterpart; put the commands in a menu or tool strip.

- `KryptonManager`: Krypton's global palette manager has no counterpart; NativeForms draws the platform theme.

- `KryptonPalette`: Krypton palettes have no counterpart; NativeForms draws the platform theme.

- `KryptonCustomPaletteBase`: Krypton palettes have no counterpart; NativeForms draws the platform theme.

## Krypton (ComponentFactory)

Packages a converted project drops: `ComponentFactory.Krypton.Toolkit`, `KryptonToolkitSuite5470`, `KryptonToolkitSuite5450`, `KryptonToolkitSuite5400`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `KryptonButton` | `Button` | 5 | – | – | 18 | 4 |
| `KryptonLabel` | `Label` | 2 | – | – | 18 | 5 |
| `KryptonTextBox` | `TextBox` | 10 | – | – | 19 | 4 |
| `KryptonRichTextBox` | `RichTextBox` | 4 | – | – | 18 | 3 |
| `KryptonPanel` | `Panel` | – | – | – | 18 | 2 |
| `KryptonCheckBox` | `CheckBox` | 7 | – | – | 18 | 4 |
| `KryptonRadioButton` | `RadioButton` | 4 | – | – | 18 | 4 |
| `KryptonComboBox` | `ComboBox` | 10 | – | – | 19 | 3 |
| `KryptonListBox` | `ListBox` | 7 | – | – | 20 | 2 |
| `KryptonNumericUpDown` | `NumericUpDown` | 7 | – | – | 19 | 4 |
| `KryptonGroupBox` | `GroupBox` | 7 | – | – | 25 | 5 |
| `KryptonForm` | `Form` | – | – | – | 17 | 1 |
| `KryptonManager` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `KryptonPalette` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `KryptonCustomPaletteBase` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |

- `KryptonButton`
  - `Values.ExtraText`: A button shows one text.
  - `Orientation`: Buttons are horizontal.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonLabel`
  - `Values.ExtraText`: A label shows one text.
  - `Values.Image`: Put a PictureBox beside the label.
  - `Orientation`: Labels are horizontal.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonTextBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart; put a Button beside it.
  - `ScrollBars`: A multi-line box shows its scroll bars when the text needs them.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonRichTextBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonPanel`
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonCheckBox`
  - `Values.ExtraText`: A check box shows one text.
  - `CheckPosition`: The box sits before the text.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonRadioButton`
  - `Values.ExtraText`: A radio button shows one text.
  - `CheckPosition`: The circle sits before the text.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonComboBox`
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonListBox`
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonNumericUpDown`
  - `Hexadecimal`: The box shows decimal numbers.
  - `ButtonSpecs`: Buttons inside the box have no counterpart.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonGroupBox`
  - `Values.Description`: A group box shows one caption.
  - `Values.Image`: A group box shows no image.
  - `Panel`: The group box holds its controls itself; use its members.
  - `ToolTipValues`: Set a ToolTip component's text for the control.
  - `KryptonContextMenu`: Use a ContextMenuStrip.

- `KryptonForm`
  - `ButtonSpecs`: Caption buttons have no counterpart; put the commands in a menu or tool strip.

- `KryptonManager`: Krypton's global palette manager has no counterpart; NativeForms draws the platform theme.

- `KryptonPalette`: Krypton palettes have no counterpart; NativeForms draws the platform theme.

- `KryptonCustomPaletteBase`: Krypton palettes have no counterpart; NativeForms draws the platform theme.

## MetroFramework

Packages a converted project drops: `MetroModernUI`, `MetroFramework`, `MetroFramework.RunTime`, `MetroFramework.Design`, `MetroFramework.Fonts`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `MetroButton` | `Button` | – | – | – | 10 | – |
| `MetroLabel` | `Label` | – | – | – | 10 | 1 |
| `MetroLink` | `LinkLabel` | 2 | – | – | 12 | 1 |
| `MetroTextBox` | `TextBox` | 14 | – | – | 14 | 5 |
| `MetroCheckBox` | `CheckBox` | – | – | – | 10 | – |
| `MetroRadioButton` | `RadioButton` | – | – | – | 10 | – |
| `MetroComboBox` | `ComboBox` | – | – | – | 9 | 1 |
| `MetroPanel` | `Panel` | – | – | – | 16 | – |
| `MetroTabControl` | `TabControl` | – | – | – | 10 | – |
| `MetroTabPage` | `TabPage` | – | – | – | 15 | – |
| `MetroProgressBar` | `ProgressBar` | – | – | – | 12 | – |
| `MetroTrackBar` | `TrackBar` | 5 | – | – | 8 | – |
| `MetroToggle` | `ToggleSwitch` | 2 | – | – | 16 | 2 |
| `MetroTile` | `Button` | 1 | – | – | 12 | 1 |
| `MetroStyleManager` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `MetroStyleExtender` | `#if WINFORMS_ORIGINAL` | – | – | – | – | – |
| `MetroToolTip` | `ToolTip` | – | – | – | 3 | – |

- `MetroLabel`
  - `WrapToLine`: Set AutoSize false and give the label a width; it wraps at words.

- `MetroLink`
  - `Image`: A link label shows no image.

- `MetroTextBox`
  - `ShowButton`: Put a Button beside the box.
  - `ShowClearButton`: Put a Button beside the box that clears it.
  - `CustomButton`: Put a Button beside the box.
  - `ScrollBars`: A multi-line box shows its scroll bars when the text needs them.
  - `Lines`: Split Text at line breaks.

- `MetroComboBox`
  - `PromptText`: A combo box shows no placeholder.

- `MetroToggle`
  - `CheckState`: A switch is on or off.
  - `ThreeState`: A switch is on or off.

- `MetroTile`
  - `TileCount`: A button shows no count; put it in the text.

- `MetroStyleManager`: MetroFramework's style manager has no counterpart; NativeForms draws the platform theme.

- `MetroStyleExtender`: MetroFramework's style extender has no counterpart; NativeForms draws the platform theme.

## ObjectListView

Packages a converted project drops: `ObjectListView.Official`, `ObjectListView.Repack.NET6Plus`, `ObjectListView.Repack.Core3`, `ObjectListView`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `ObjectListView` | `ListView` | 12 | – | – | 11 | 32 |
| `FastObjectListView` | `ListView` | 12 | – | – | 11 | 32 |
| `DataListView` | `ListView` | 12 | – | – | 11 | 35 |
| `TreeListView` | placeholder | – | – | – | – | – |
| `OLVColumn` | `ColumnHeader` | – | – | – | 4 | 10 |

- `ObjectListView`
  - `AllColumns`: Columns are the ListView's Columns; there is no list of hidden columns.
  - `EmptyListMsg`: No message for an empty list; show a Label over the list.
  - `EmptyListMsgFont`: No message for an empty list.
  - `CellEditActivation`: Cells are not edited in place; LabelEdit edits the first column.
  - `UseAlternatingBackColors`: Rows draw in the theme's colours.
  - `AlternateRowBackColor`: Rows draw in the theme's colours.
  - `ShowImagesOnSubItems`: Sub-items show no images.
  - `UseFiltering`: Filter the items you add.
  - `ModelFilter`: Filter the items you add.
  - `SelectedObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `SelectedObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `Objects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `FormatRow`: Set the item's colours where it is added.
  - `FormatCell`: Set the sub-item's colours where it is added.
  - `CellEditStarting`: Cells are not edited in place.
  - `CellEditFinishing`: Cells are not edited in place.
  - `CellEditFinished`: Cells are not edited in place.
  - `CellClick`: Handle MouseClick and find the cell with HitTest.
  - `CellRightClick`: Handle MouseClick and find the cell with HitTest.
  - `CellToolTipShowing`: Set ToolTipText on the item.
  - `ModelCanDrop`: Handle DragOver.
  - `ModelDropped`: Handle DragDrop.
  - `SetObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `ClearObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `BuildList`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AutoResizeColumns`: Set each column's Width.

- `FastObjectListView`
  - `AllColumns`: Columns are the ListView's Columns; there is no list of hidden columns.
  - `EmptyListMsg`: No message for an empty list; show a Label over the list.
  - `EmptyListMsgFont`: No message for an empty list.
  - `CellEditActivation`: Cells are not edited in place; LabelEdit edits the first column.
  - `UseAlternatingBackColors`: Rows draw in the theme's colours.
  - `AlternateRowBackColor`: Rows draw in the theme's colours.
  - `ShowImagesOnSubItems`: Sub-items show no images.
  - `UseFiltering`: Filter the items you add.
  - `ModelFilter`: Filter the items you add.
  - `SelectedObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `SelectedObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `Objects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `FormatRow`: Set the item's colours where it is added.
  - `FormatCell`: Set the sub-item's colours where it is added.
  - `CellEditStarting`: Cells are not edited in place.
  - `CellEditFinishing`: Cells are not edited in place.
  - `CellEditFinished`: Cells are not edited in place.
  - `CellClick`: Handle MouseClick and find the cell with HitTest.
  - `CellRightClick`: Handle MouseClick and find the cell with HitTest.
  - `CellToolTipShowing`: Set ToolTipText on the item.
  - `ModelCanDrop`: Handle DragOver.
  - `ModelDropped`: Handle DragDrop.
  - `SetObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `ClearObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `BuildList`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AutoResizeColumns`: Set each column's Width.

- `DataListView`
  - `DataSource`: No data source; add an item per row.
  - `DataMember`: No data source; add an item per row.
  - `AutoGenerateColumns`: Add the columns in the designer.
  - `AllColumns`: Columns are the ListView's Columns; there is no list of hidden columns.
  - `EmptyListMsg`: No message for an empty list; show a Label over the list.
  - `EmptyListMsgFont`: No message for an empty list.
  - `CellEditActivation`: Cells are not edited in place; LabelEdit edits the first column.
  - `UseAlternatingBackColors`: Rows draw in the theme's colours.
  - `AlternateRowBackColor`: Rows draw in the theme's colours.
  - `ShowImagesOnSubItems`: Sub-items show no images.
  - `UseFiltering`: Filter the items you add.
  - `ModelFilter`: Filter the items you add.
  - `SelectedObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `SelectedObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `Objects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `FormatRow`: Set the item's colours where it is added.
  - `FormatCell`: Set the sub-item's colours where it is added.
  - `CellEditStarting`: Cells are not edited in place.
  - `CellEditFinishing`: Cells are not edited in place.
  - `CellEditFinished`: Cells are not edited in place.
  - `CellClick`: Handle MouseClick and find the cell with HitTest.
  - `CellRightClick`: Handle MouseClick and find the cell with HitTest.
  - `CellToolTipShowing`: Set ToolTipText on the item.
  - `ModelCanDrop`: Handle DragOver.
  - `ModelDropped`: Handle DragDrop.
  - `SetObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AddObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RemoveObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObject`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `RefreshObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `ClearObjects`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `BuildList`: ObjectListView binds rows to model objects; the toolkit's ListView shows ListViewItems, so build the items from the objects.
  - `AutoResizeColumns`: Set each column's Width.

- `TreeListView`: The toolkit's TreeListView takes TreeListViewColumns and nodes, not model objects through CanExpandGetter and ChildrenGetter; rebuild the tree on it.

- `OLVColumn`
  - `AspectName`: The cell text comes from the sub-items; set them where the item is added.
  - `AspectToStringFormat`: Format the sub-item's text where the item is added.
  - `ImageAspectName`: Sub-items show no images.
  - `IsEditable`: Cells are not edited in place.
  - `FillsFreeSpace`: Set the column's Width, or -2 to fill to the header's width.
  - `FreeSpaceProportion`: Set the column's Width.
  - `MinimumWidth`: No minimum; the user can make the column narrow.
  - `MaximumWidth`: No maximum; the user can make the column wide.
  - `IsVisible`: Remove the column from Columns to hide it.
  - `CheckBoxes`: Only the first column shows check boxes, through the list's CheckBoxes.

## ScintillaNET

Packages a converted project drops: `jacobslusser.ScintillaNET`, `ScintillaNET`, `Scintilla5.NET`, `unofficial.ScintillaNET`, `fernandreu.ScintillaNET`.

| Type | NativeForms | native | translate | compat | drop | unsupported |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| `Scintilla` | `CodeTextBox` | 16 | 13 | – | 2 | 22 |
| `CharAddedEventArgs` | `KeyPressEventArgs` | – | – | – | – | – |

- `Scintilla`
  - `WrapMode`: Set WordWrap = true for Word, Char or Whitespace; CodeTextBox wraps at word boundaries.
  - `ViewWhitespace`: Set ShowWhitespace = true for any mode but Invisible.
  - `IndentationGuides`: Set IndentGuides = true for any view but None.
  - `Lexer`: Set Tokenizer or StatefulTokenizer to a tokenizer for the language.
  - `LexerLanguage`: Set Tokenizer or StatefulTokenizer to a tokenizer for the language.
  - `Styles`: Token colours come from the tokenizer's token kinds and the theme.
  - `Margins`: Line numbers are ShowLineNumbers; symbol and fold margins have no counterpart.
  - `UseTabs`: CodeTextBox indents by TabWidth with the characters typed; there is no switch between tabs and spaces.
  - `IndentWidth`: CodeTextBox indents by TabWidth.
  - `Lines`: Scintilla's lines are Line objects; CodeTextBox.Lines lists the text of each line.
  - `HScrollBar`: CodeTextBox shows its scroll bars when the text needs them.
  - `VScrollBar`: CodeTextBox shows its scroll bars when the text needs them.
  - `CaretForeColor`: CodeTextBox draws the caret in the theme's colour.
  - `CaretLineBackColor`: CodeTextBox draws the current line in the theme's colour.
  - `UpdateUI`: No counterpart; handle TextChanged, or read CaretLine and CaretColumn when needed.
  - `SavePointReached`: CodeTextBox has no save point; compare TextVersion with the version that was saved.
  - `SavePointLeft`: CodeTextBox has no save point; compare TextVersion with the version that was saved.
  - `MarginClick`: Margins have no counterpart; a click on a gutter marker raises GutterMarkerClick.
  - `Insert`: Handle TextChanged.
  - `Delete`: Handle TextChanged.
  - `StyleNeeded`: Highlighting comes from Tokenizer or StatefulTokenizer, which CodeTextBox calls for each line.
  - `SetSavePoint`: CodeTextBox has no save point; keep the TextVersion that was saved.
