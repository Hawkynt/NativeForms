# NativeForms documentation

> Reference documentation for the NativeForms toolkit — start here, drill into the pages.

New to the library? Read the [architecture overview](architecture.md) first, then the
[`Control`](controls/control.md) base page; every control page builds on those two.

**WinForms compatibility.** The API is Windows-Forms-shaped, close enough that porting is mostly a
namespace swap — but not a clone: reflection-bound surfaces are replaced by delegates, a few
defaults differ, and some legacy corners are deliberate non-goals. The base-class deviations are
collected in
[Control — Differences from System.Windows.Forms.Control](controls/control.md#differences-from-systemwindowsformscontrol);
each control page carries its own "Differences from WinForms" section where behavior diverges.

## Gallery

The `NativeForms.Demo` app is a tabbed showcase of every control, captured on Linux/GTK by its
headless autopilot. Each page below is one tab of the demo:

| | | |
|:---:|:---:|:---:|
| [![Basics](screenshots/01-basics.png)](screenshots/01-basics.png)<br>Basics | [![Input](screenshots/02-input.png)](screenshots/02-input.png)<br>Input | [![Lists](screenshots/03-lists.png)](screenshots/03-lists.png)<br>Lists & trees |
| [![Grid](screenshots/04-grid.png)](screenshots/04-grid.png)<br>DataGridView | [![Layout](screenshots/05-layout.png)](screenshots/05-layout.png)<br>Layout | [![Docking](screenshots/06-docking.png)](screenshots/06-docking.png)<br>Docking |
| [![Pickers](screenshots/07-pickers.png)](screenshots/07-pickers.png)<br>Pickers | [![Ribbon](screenshots/08-ribbon.png)](screenshots/08-ribbon.png)<br>Ribbon | [![Calendar](screenshots/09-calendar.png)](screenshots/09-calendar.png)<br>Calendar |
| [![Widgets](screenshots/28-widgets.png)](screenshots/28-widgets.png)<br>Widgets (app shell) | [![Editors](screenshots/29-editors.png)](screenshots/29-editors.png)<br>Editors | [![Menus](screenshots/19-menus.png)](screenshots/19-menus.png)<br>Menus |
| [![Native](screenshots/30-native.png)](screenshots/30-native.png)<br>Native peers, side by side | | |

The **Native** page is the one to look at twice: it builds every promotable control from one method with
only the pin flipped, so the left column is the platform's widget and the middle column is our painter with
the same properties. The right column holds the states that leave the gate — an icon beside a caption, a
per-item image, a `CheckedListBox` — which is what the painter is still there for. See
[PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

Interaction states: [docking drag overlays](screenshots/docking-drag.png),
[the month scheduler](screenshots/calendar-month.png), [a modal MessageBox](screenshots/messagebox.png),
[a context menu](screenshots/context-menu.png).

Every picture in [`screenshots/`](screenshots/) is generated: `.github/workflows/generate.yml` runs the
gallery's autopilot and `--shoot`, the designer's documentation scenes
(`nativeforms-designer --shoot <scene> <file.png>`) and the PrintQuote example, and after each landing
on main commits the pictures that changed through the `generated/refresh` pull request. On a pull request
it only previews them: the changed pictures are the `generated` artifact of its run, and the pull request
commits none (they are in `.github/generated-files.txt`). A picture that differs only by the clock (dates,
clock faces) keeps the committed file.

## Guides

| Page | Covers |
|---|---|
| [Architecture](architecture.md) | Core/peer split, backends, realization lifecycle, containers, popups, timers, modal loops, AOT rules |
| [MVVM & data binding](mvvm.md) | `ObservableObject`, `RelayCommand`, `PropertyBinding<T>`, `ObservableList<T>`, command wiring, routed commands |
| [Custom controls](custom-controls.md) | Authoring owner-drawn controls: `OwnerDrawnControl`, `IGraphics`, `ITheme`, shared paint primitives |
| [Backends compared](backends.md) | What differs between GTK, Win32 and Cocoa — capabilities, painting, promotion — with the same gallery pages photographed side by side |
| [Images, animation & cursors](imaging.md) | Supported formats (PNG/BMP/JPEG/PCX/GIF/ICO/CUR/ANI), `AnimatedImage` + the shared clock, custom cursors from a `.cur`/`.ani` |
| [Startup and memory budgets](performance.md) | Cold start, working set and managed heap measured per profile (`desktop`, `low`, `tiny`) and checked against budgets in CI; the `startup` harness, its scenarios and cgroup limits |
| [Designer](designer.md) | The designer app (`nativeforms-designer`), launching it from Visual Studio, VS Code and Rider, the `nativeforms-form` item template and its package, the project's own controls in the toolbox, the `.Designer.cs` file convention, how `NativeForms.Design` reads and writes it, and the generated design-time catalog (custom controls in the designer) |
| [WinForms import mapping](winforms-import.md) | Generated: how each System.Windows.Forms type, property, event and enum maps to NativeForms, mapped, partial or unsupported, and the fallbacks for what is missing |
| [WinForms runtime API coverage](winforms-api-coverage.md) | Generated: every public and protected WinForms and System.Drawing member as mapped, rewritten, out of scope or missing, ranked by its use in the import corpus, with the issue for each missing group |
| [WPF import coverage](wpf-import.md) | Generated: every WPF element, markup extension, value converter and member as mapped, partial, out of scope or not mapped, with the issue that has it, ranked by its use in Microsoft's samples |
| [WinForms import mapping files](winforms-import-mapping-files.md) | The JSON format that maps third-party controls, where files are read from, their precedence and errors |
| [WinForms import: third-party suites](winforms-import-third-party.md) | Generated: what each shipped mapping file (ScintillaNET, FastColoredTextBox, DockPanel Suite, Krypton, ObjectListView, MetroFramework) covers |
| [PRD](PRD.md) | The authoritative feature checklist and roadmap |

## Control reference

| Control | Strategy | Page |
|---|---|---|
| `Accordion` / `AccordionPane` | owner-drawn | [accordion.md](controls/accordion.md) |
| `Application` + `BackendRegistry` | — | [application.md](controls/application.md) |
| `Backstage` / `RibbonApplicationButton` / `ApplicationMenu` | owner-drawn + popup | [backstage.md](controls/backstage.md) |
| `Breadcrumb` | owner-drawn | [breadcrumb.md](controls/breadcrumb.md) |
| `Button` | native | [button.md](controls/button.md) |
| `CalendarView` | owner-drawn | [calendarview.md](controls/calendarview.md) |
| `Chart` (line, area, bar, pie, scatter, bubble, financial; package `Hawkynt.NativeForms.Charting`) | owner-drawn | [chart.md](controls/chart.md) |
| `CheckBox` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [checkbox.md](controls/checkbox.md) |
| `CheckedListBox` | owner-drawn (never promoted — its row check boxes are its own painting) | [checkedlistbox.md](controls/checkedlistbox.md) |
| `ClockFace` | owner-drawn + popup dial | [clockface.md](controls/clockface.md) |
| `CodeTextBox` | owner-drawn + completion popup | [codetextbox.md](controls/codetextbox.md) |
| `ColorPicker` | owner-drawn | [colorpicker.md](controls/colorpicker.md) |
| `ComboBox` | native or owner-drawn + popup — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [combobox.md](controls/combobox.md) |
| `ContextMenuStrip` | owner-drawn (popup engine) | [contextmenustrip.md](controls/contextmenustrip.md) |
| `Control` (base class) | — | [control.md](controls/control.md) |
| `CulturePicker` | owner-drawn + popup | [culturepicker.md](controls/culturepicker.md) |
| `DataGridView` | owner-drawn | [datagridview.md](controls/datagridview.md) |
| `DateTimePicker` | owner-drawn + popup calendar | [datetimepicker.md](controls/datetimepicker.md) |
| `DiagramControl` (Sankey, chord, arc, network, tree, dendrogram, flow chart, UML, entity relationship, data flow, C4, Git graph, requirements, blocks, racks, networks, packets, registers, waveforms; package `Hawkynt.NativeForms.Diagrams`) | owner-drawn | [diagramcontrol.md](controls/diagramcontrol.md) |
| `DockPanel` / `DockContent` | owner-drawn + windows | [dockpanel.md](controls/dockpanel.md) |
| `DomainUpDown` | owner-drawn + hosted editor | [domainupdown.md](controls/domainupdown.md) |
| `ErrorProvider` | owner-drawn icon beside the control + tip | [errorprovider.md](controls/errorprovider.md) |
| `Expander` | owner-drawn | [expander.md](controls/expander.md) |
| `FastColoredTextBox` (port of the WinForms control; package `Hawkynt.NativeForms.FastColoredTextBox`) | owner-drawn | [fastcoloredtextbox.md](controls/fastcoloredtextbox.md) |
| `FilePicker` | owner-drawn + hosted editor | [filepicker.md](controls/filepicker.md) |
| `FlowLayoutPanel` | owner-drawn layout | [flowlayoutpanel.md](controls/flowlayoutpanel.md) |
| `FolderPicker` | owner-drawn + hosted editor | [folderpicker.md](controls/folderpicker.md) |
| `Form` (incl. modal + window management) | native | [form.md](controls/form.md) |
| `GraphView` (node/port/edge diagram) | owner-drawn | [graphview.md](controls/graphview.md) |
| `GridPicker` (Office table-size chooser) | owner-drawn | [gridpicker.md](controls/gridpicker.md) |
| `GroupBox` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [groupbox.md](controls/groupbox.md) |
| `HelpProvider` (+ `Help`) | owner-drawn (popup) + the platform's URI handler | [helpprovider.md](controls/helpprovider.md) |
| `HScrollBar` / `VScrollBar` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [scrollbar.md](controls/scrollbar.md) |
| `IconLabel` | owner-drawn | [iconlabel.md](controls/iconlabel.md) |
| `ImageList` | — | [imagelist.md](controls/imagelist.md) |
| `InfoBar` / `Toast` | owner-drawn | [infobar.md](controls/infobar.md) |
| `Label` | native | [label.md](controls/label.md) |
| `LinkLabel` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [linklabel.md](controls/linklabel.md) |
| `ListBox` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [listbox.md](controls/listbox.md) |
| `ListView` | owner-drawn | [listview.md](controls/listview.md) |
| `MaskedTextBox` | native + core mask engine | [maskedtextbox.md](controls/maskedtextbox.md) |
| `MdiClient` (MDI workspace, child form frames) | owner-drawn | [mdiclient.md](controls/mdiclient.md) |
| `MenuButton` | owner-drawn + popup menu | [menubutton.md](controls/menubutton.md) |
| `MenuStrip` + menu items | owner-drawn (popup engine) | [menustrip.md](controls/menustrip.md) |
| `MessageBox` + common dialogs | native | [dialogs.md](controls/dialogs.md) |
| `MonthCalendar` | owner-drawn | [monthcalendar.md](controls/monthcalendar.md) |
| `NavigationView` | owner-drawn | [navigationview.md](controls/navigationview.md) |
| `NotifyIcon` | native (Windows) | [notifyicon.md](controls/notifyicon.md) |
| `NumericUpDown` | owner-drawn + hosted editor | [numericupdown.md](controls/numericupdown.md) |
| `Panel` (incl. `AutoScroll`) | owner-drawn | [panel.md](controls/panel.md) |
| `PictureBox` | owner-drawn | [picturebox.md](controls/picturebox.md) |
| `Popup` | hosted control on `IPopupPeer` | [popup.md](controls/popup.md) |
| `PrintDocument` / `PrintPreviewControl` / `PrintPreviewDialog` + `PrintDialog` / `PageSetupDialog` | native printing and dialogs, owner-drawn preview | [printing.md](controls/printing.md) |
| `ProgressBar` | native (horizontal) or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [progressbar.md](controls/progressbar.md) |
| `ProgressTile` | owner-drawn | [progresstile.md](controls/progresstile.md) |
| `PropertyGrid` | owner-drawn + hosted editors/pickers | [propertygrid.md](controls/propertygrid.md) |
| `RadioButton` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [radiobutton.md](controls/radiobutton.md) |
| `RangeSlider` | owner-drawn | [rangeslider.md](controls/rangeslider.md) |
| `Ribbon` (tabs, groups, items) | owner-drawn + popup | [ribbon.md](controls/ribbon.md) |
| `RichTextBox` | native | [richtextbox.md](controls/richtextbox.md) |
| `Ruler` | owner-drawn | [ruler.md](controls/ruler.md) |
| `SearchBox` | owner-drawn + hosted editor | [searchbox.md](controls/searchbox.md) |
| `SegmentedControl` | owner-drawn | [segmentedcontrol.md](controls/segmentedcontrol.md) |
| `ShapeBox` | owner-drawn | [shapebox.md](controls/shapebox.md) |
| `SplitButton` / `DropDownButton` | owner-drawn | [splitbutton.md](controls/splitbutton.md) |
| `SplitContainer` | owner-drawn | [splitcontainer.md](controls/splitcontainer.md) |
| `Splitter` | owner-drawn | [splitter.md](controls/splitter.md) |
| `StatusStrip` | owner-drawn | [statusstrip.md](controls/statusstrip.md) |
| `TabControl` / `TabPage` | owner-drawn | [tabcontrol.md](controls/tabcontrol.md) |
| `TableLayoutPanel` | owner-drawn layout | [tablelayoutpanel.md](controls/tablelayoutpanel.md) |
| `TableLayoutSplitter` | owner-drawn | [tablelayoutsplitter.md](controls/tablelayoutsplitter.md) |
| `TextBox` | native | [textbox.md](controls/textbox.md) |
| `TimePicker` | owner-drawn + popup clock | [timepicker.md](controls/timepicker.md) |
| `Timer` | — | [timer.md](controls/timer.md) |
| `ToggleSwitch` | owner-drawn | [toggleswitch.md](controls/toggleswitch.md) |
| `TokenBox` | owner-drawn + hosted editor | [tokenbox.md](controls/tokenbox.md) |
| `ToolStrip` | owner-drawn | [toolstrip.md](controls/toolstrip.md) |
| `ToolStripComboBox` | hosted `ComboBox` | [toolstripcombobox.md](controls/toolstripcombobox.md) |
| `ToolStripTextBox` | hosted native `TextBox` | [toolstriptextbox.md](controls/toolstriptextbox.md) |
| `ToolTip` | owner-drawn (popup) | [tooltip.md](controls/tooltip.md) |
| `TrackBar` | native or owner-drawn — see [PRD §12](PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one) | [trackbar.md](controls/trackbar.md) |
| `TreeListView` | owner-drawn | [treelistview.md](controls/treelistview.md) |
| `TreeView` | owner-drawn | [treeview.md](controls/treeview.md) |
| `UserControl` | owner-drawn (a `Panel`) | [usercontrol.md](controls/usercontrol.md) |
| `Viewbox` | owner-drawn layout | [viewbox.md](controls/viewbox.md) |
| `WebView` | native engine (WebView2 / WebKitGTK / WKWebView) or owner-drawn placeholder | [webview.md](controls/webview.md) |
| `ZoomPanel` | owner-drawn | [zoompanel.md](controls/zoompanel.md) |

Controls not listed here are not shipped yet — the full planned inventory, with per-control
acceptance criteria and milestones, lives in the [PRD](PRD.md) (§7 and §10). A page is added here
in the same change that ships its control; the coverage rule is PRD §11.
