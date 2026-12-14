# NativeForms

[![License](https://img.shields.io/github/license/Hawkynt/NativeForms)](LICENSE)
[![Language](https://img.shields.io/github/languages/top/Hawkynt/NativeForms?color=8957D5)](https://github.com/Hawkynt/NativeForms)

[![CI](https://img.shields.io/github/actions/workflow/status/Hawkynt/NativeForms/ci.yml?branch=main&label=CI)](https://github.com/Hawkynt/NativeForms/actions/workflows/ci.yml)
[![Last Commit](https://img.shields.io/github/last-commit/Hawkynt/NativeForms)](https://github.com/Hawkynt/NativeForms/commits/main)
[![Activity](https://img.shields.io/github/commit-activity/m/Hawkynt/NativeForms)](https://github.com/Hawkynt/NativeForms/pulse)

[![Stars](https://img.shields.io/github/stars/Hawkynt/NativeForms?color=FFD700)](https://github.com/Hawkynt/NativeForms/stargazers)
[![Forks](https://img.shields.io/github/forks/Hawkynt/NativeForms?color=008080)](https://github.com/Hawkynt/NativeForms/network/members)
[![Issues](https://img.shields.io/github/issues/Hawkynt/NativeForms)](https://github.com/Hawkynt/NativeForms/issues)
[![Code Size](https://img.shields.io/github/languages/code-size/Hawkynt/NativeForms)](https://github.com/Hawkynt/NativeForms)
[![Repo Size](https://img.shields.io/github/repo-size/Hawkynt/NativeForms)](https://github.com/Hawkynt/NativeForms)

[![NuGet](https://img.shields.io/nuget/v/Hawkynt.NativeForms?label=NativeForms)](https://www.nuget.org/packages/Hawkynt.NativeForms/)
[![NuGet Windows](https://img.shields.io/nuget/v/Hawkynt.NativeForms.Backends.Windows?label=Backends.Windows)](https://www.nuget.org/packages/Hawkynt.NativeForms.Backends.Windows/)
[![NuGet Gtk](https://img.shields.io/nuget/v/Hawkynt.NativeForms.Backends.Gtk?label=Backends.Gtk)](https://www.nuget.org/packages/Hawkynt.NativeForms.Backends.Gtk/)
[![NuGet MacOS](https://img.shields.io/nuget/v/Hawkynt.NativeForms.Backends.MacOS?label=Backends.MacOS)](https://www.nuget.org/packages/Hawkynt.NativeForms.Backends.MacOS/)

> A fast, tiny, trim/AOT-compatible UI toolkit with a Windows Forms-shaped API. Windows, buttons,
> labels and text boxes are real platform widgets (Win32, GTK, Cocoa) driven via P/Invoke; every other
> control is owner-drawn in the host platform's own visual style.

![The demo gallery: buttons, MVVM bindings and toggles, drawn natively](docs/screenshots/01-basics.png)

## 🧭 Vision

WinForms is a good API trapped on one operating system. NativeForms keeps the API — `Form`, `Button`,
a `Controls` collection, `Click` — and replaces what is underneath: real native widgets where the
platform has one worth using, owner-drawn controls in the host's own visual style where it does not.

The target is that a WinForms program should port by changing its using directives, and then look
like it belongs on whatever it is running on. `docs/PRD.md` tracks the distance still to go,
box by box, rather than leaving the gap to be discovered.

## ✨ Features

- The `System.Windows.Forms` API surface — forms, controls, events, layout containers, docking
- Real native widgets for windows and text-bearing primitives; owner-drawn controls elsewhere, in the host's visual style
- Windows/Win32 and Linux/GTK backends, plus a macOS/Cocoa backend under construction (its gaps are listed in [Backends compared](docs/backends.md))
- A large control inventory: `DataGridView`, ribbon, scheduler, property grid, code editor, web view, pickers, toasts
- An `IGraphics` drawing API with polygons, Bezier curves, dashed strokes and off-screen bitmap surfaces
- A demo gallery with a headless autopilot, which is what generates the screenshots below
- A standalone visual [designer](#-designer) that round-trips `MyForm.Designer.cs`, packaged as a dotnet tool, plus a `dotnet new` item template

## 📦 Installation

```sh
dotnet add package Hawkynt.NativeForms                     # controls, layout, binding, theming
dotnet add package Hawkynt.NativeForms.Backends.Windows    # add the platforms you ship on
dotnet add package Hawkynt.NativeForms.Backends.Gtk
dotnet add package Hawkynt.NativeForms.Backends.MacOS
```

Each backend is its own package, so an app carries only the platforms it targets — and a backend it
references but never registers is dropped again by the trimmer. The core package brings the
`[GridEditable]` source generator with it as a compile-time analyzer; nothing to reference, and no
reflection reaches the running app. The Cocoa backend reaches AppKit, CoreGraphics and CoreText
through the Objective-C runtime; it is still under construction (see [Status](#-status)).

The packages target .NET 5 to 11, .NET Core 3.1, .NET Standard 2.0/2.1 and .NET Framework 4.5 and
4.7 (the macOS backend leaves .NET Framework out), and are AOT-compatible from .NET 7. Which runtime
each backend runs on, and what differs below .NET 5 and .NET 7, is in
[Backends compared](docs/backends.md#runtimes).

The designer tool (`Hawkynt.NativeForms.Designer`) and the item template package
(`Hawkynt.NativeForms.Templates`) are not on NuGet yet; [Designer](#-designer) shows how to pack them
from a checkout.

## 🚀 Quick start

```csharp
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;

BackendRegistry.Register(new Win32Backend());
BackendRegistry.Register(new GtkBackend());

var form = new Form { Text = "Hello", Bounds = new(0, 0, 320, 160) };
var button = new Button { Text = "Click me", Bounds = new(20, 20, 140, 36) };
button.Click += (_, _) => button.Text = "Clicked!";
form.Controls.Add(button);

Application.Run(form);
```

MVVM, MVC and MVP are all first-class: `ObservableObject`, `RelayCommand`/`RelayCommand<T>` and a
reflection-free two-way `PropertyBinding<T>` live in `Hawkynt.NativeForms.ComponentModel`. See
`NativeForms.Demo` for a bound counter.

## 🖼️ Screenshots

The bundled `NativeForms.Demo` is a tabbed gallery of every control. These are captured on Linux/GTK
by the demo's headless autopilot (`--autopilot`), which drives the whole gallery with synthesized
input and photographs it in-process:

| | | |
|:---:|:---:|:---:|
| ![Basics](docs/screenshots/01-basics.png)<br>**Buttons, MVVM, toggles** | ![Input](docs/screenshots/02-input.png)<br>**Text, spinners, dates** | ![Lists & trees](docs/screenshots/03-lists.png)<br>**Lists, trees, combos** |
| ![DataGridView](docs/screenshots/04-grid.png)<br>**DataGridView (15 column kinds)** | ![Layout](docs/screenshots/05-layout.png)<br>**Layout containers** | ![Docking](docs/screenshots/06-docking.png)<br>**Dock / float / auto-hide** |
| ![Pickers](docs/screenshots/07-pickers.png)<br>**File/folder/drive pickers** | ![Ribbon](docs/screenshots/08-ribbon.png)<br>**Office-style ribbon** | ![Calendar](docs/screenshots/09-calendar.png)<br>**Outlook-style scheduler** |
| ![Menus](docs/screenshots/19-menus.png)<br>**Context menus & attach points** | ![Tools](docs/screenshots/20-toolbars.png)<br>**Hosted controls, animation states** | ![Date & Time](docs/screenshots/21-datetime.png)<br>**Day shading, blocked days, pickers** |
| ![Widgets](docs/screenshots/28-widgets.png)<br>**App shell: rail, chips, toasts, zoom** | ![Editors](docs/screenshots/29-editors.png)<br>**PropertyGrid & code editor** | ![Colour mixer](docs/screenshots/25-colorpicker-mixer.png)<br>**ColorPicker mixer & numeric tabs** |

More: [docking drag overlays](docs/screenshots/docking-drag.png) · [the month scheduler](docs/screenshots/calendar-month.png) · [a modal MessageBox](docs/screenshots/messagebox.png) · [a context menu](docs/screenshots/context-menu.png). The full set lives in [`docs/screenshots/`](docs/screenshots/).

## 🎯 What it is

NativeForms lets you write desktop UI with the ergonomics of `System.Windows.Forms` — `Form`,
`Button`, `Label`, a `Controls` collection, `Click` events — on top of two rendering strategies:

- **Real native widgets** for the window and the text-bearing primitives: [`Form`](docs/controls/form.md),
  [`Button`](docs/controls/button.md), [`Label`](docs/controls/label.md),
  [`TextBox`](docs/controls/textbox.md), [`MaskedTextBox`](docs/controls/maskedtextbox.md) and
  [`RichTextBox`](docs/controls/richtextbox.md). These are genuine `HWND`s / `GtkWidget*`s / `NSView`s, so caret,
  IME, selection and accessibility come from the OS. The platform's own
  [`MessageBox` and common dialogs](docs/controls/dialogs.md) are used directly too, and
  [`Timer`](docs/controls/timer.md) (a native timer source) and
  [`NotifyIcon`](docs/controls/notifyicon.md) (Windows tray only) are non-visual native resources.
- **Owner-drawn, native-themed** for everything else — the lists, grids, trees, containers, menus and
  the modern extras. They render through `IGraphics` using an `ITheme` populated from live OS colors,
  fonts and metrics, so they match the desktop without being OS widgets.

That split is deliberate: one owner-drawn implementation behaves identically on every backend, which
is what makes a `DataGridView` or a `CalendarView` possible at all. It is also why the toolkit is not
a drop-in for platform accessibility on the drawn controls yet. Promoting the controls that *do* have
a faithful native counterpart (check boxes, combo boxes, progress bars, …) onto real peers when their
properties stay inside what the platform widget supports is a tracked workstream — see
[PRD §12](docs/PRD.md#12-native-peer-promotion-opt-into-real-widgets-where-the-platform-has-one).

It is built to be **small and quick**: reflection-free, `IsAotCompatible`, buffered peer state,
value-type geometry, and no per-frame allocation — kilobytes of managed overhead, not megabytes.

**WinForms compatibility, honestly.** The API is WinForms-shaped, not WinForms-cloned: porting is
mostly a namespace swap, but reflection-bound surfaces (`DataBindings`, `DisplayMember`) become
delegates, a few defaults differ, and legacy corners like MDI are deliberate non-goals. The
deviations are documented per control — start with the base-class list in
[docs/controls/control.md](docs/controls/control.md#differences-from-systemwindowsformscontrol);
every page whose control diverges carries its own "Differences from WinForms" section.

## 📖 Documentation & supported controls

The full reference lives under **[`docs/`](docs/README.md)** — an [architecture
overview](docs/architecture.md), an [MVVM & data-binding guide](docs/mvvm.md), a [custom-control
authoring guide](docs/custom-controls.md), an [images, animation & custom cursors
guide](docs/imaging.md), and one reference page per control (usage example, API tables, behavior
notes). What ships today:

Families are listed alphabetically, and so are the controls inside each one.

| Family | Controls (each links to its reference page) |
|---|---|
| App shell & notifications | [`InfoBar`](docs/controls/infobar.md) (inline banner) · [`NavigationView`](docs/controls/navigationview.md) (collapsible side rail, overlay pane modes) · [`SegmentedControl`](docs/controls/segmentedcontrol.md) · [`Toast`](docs/controls/infobar.md#toast) (transient corner notification) |
| Buttons & toggles | [`Button`](docs/controls/button.md) · [`CheckBox`](docs/controls/checkbox.md) · [`ColorPicker`](docs/controls/colorpicker.md) (SV/wheel mixer, RGB·HSL·HSV·CMYK tabs, eyedropper) · [`GridPicker`](docs/controls/gridpicker.md) (Office table-size chooser) · [`LinkLabel`](docs/controls/linklabel.md) · [`RadioButton`](docs/controls/radiobutton.md) · [`SplitButton` / `DropDownButton`](docs/controls/splitbutton.md) · [`ToggleSwitch`](docs/controls/toggleswitch.md) |
| Containers & layout | [`Accordion`](docs/controls/accordion.md) · [`Backstage`](docs/controls/backstage.md) (ribbon File button, full-window page) · [`DockPanel`](docs/controls/dockpanel.md) (float, auto-hide, drag back to re-dock) · [`Expander`](docs/controls/expander.md) · [`FlowLayoutPanel`](docs/controls/flowlayoutpanel.md) · [`GroupBox`](docs/controls/groupbox.md) · [`Panel`](docs/controls/panel.md) (AutoScroll) · [`Ribbon`](docs/controls/ribbon.md) · [`SplitContainer`](docs/controls/splitcontainer.md) · [`TabControl`](docs/controls/tabcontrol.md) · [`TableLayoutPanel`](docs/controls/tablelayoutpanel.md) · [`ZoomPanel`](docs/controls/zoompanel.md) (wheel-zoom / drag-pan canvas) |
| Data grid | [`DataGridView`](docs/controls/datagridview.md) — virtualized, 15 column kinds, editing, sorting, frozen columns, reorder, merged rows, clipboard copy/paste |
| Diagrams | [`GraphView`](docs/controls/graphview.md) (nodes, typed ports, edges drawn by drag, groups, zoom/pan, minimap, path highlighting, pluggable layout) |
| Editors & inspectors | [`CodeTextBox`](docs/controls/codetextbox.md) (gutter, tokenizer, completion list with kind glyphs, details and documentation, squiggles and gutter markers, folding, multiple carets and column selection, find and replace, bracket matching and auto-closing, minimap, signature help and quick info, code-action lightbulb, linked editing and snippets, word wrap, whitespace, guides, rulers and zoom) · [`PropertyGrid`](docs/controls/propertygrid.md) (typed rows, attribute-driven via source generator) · [`Ruler`](docs/controls/ruler.md) (units, zoom, guides) |
| Labels & media | [`IconLabel`](docs/controls/iconlabel.md) (image **and** text) · [`ImageList`](docs/controls/imagelist.md) (icons + badges) · [`Label`](docs/controls/label.md) · [`PictureBox`](docs/controls/picturebox.md) · [`WebView`](docs/controls/webview.md) (WebView2 / WebKitGTK / WKWebView, script execution, print, zoom; placeholder without an engine) |
| Lists & trees | [`CheckedListBox`](docs/controls/checkedlistbox.md) · [`ComboBox`](docs/controls/combobox.md) · [`CulturePicker`](docs/controls/culturepicker.md) (languages with flags, search, RTL badge) · [`ListBox`](docs/controls/listbox.md) · [`ListView`](docs/controls/listview.md) (5 views, groups, virtual mode) · [`TreeListView`](docs/controls/treelistview.md) · [`TreeView`](docs/controls/treeview.md) |
| Menus, toolbars, status | [`Breadcrumb`](docs/controls/breadcrumb.md) (Explorer navigation bar) · [`ContextMenuStrip`](docs/controls/contextmenustrip.md) · [`MenuButton`](docs/controls/menubutton.md) (hamburger) · [`MenuStrip`](docs/controls/menustrip.md) · [`NotifyIcon`](docs/controls/notifyicon.md) · [`StatusStrip`](docs/controls/statusstrip.md) · [`ToolStrip`](docs/controls/toolstrip.md) · [`ToolTip`](docs/controls/tooltip.md) |
| Non-visual | [`Application` & backends](docs/controls/application.md) · [`Control` base class](docs/controls/control.md) · [`Timer`](docs/controls/timer.md) |
| Paths | [`FilePicker`](docs/controls/filepicker.md) (open/save, filters, multi-select) · [`FolderPicker`](docs/controls/folderpicker.md) |
| Ranges & dates | [`DateTimePicker`](docs/controls/datetimepicker.md) · [`HScrollBar` / `VScrollBar`](docs/controls/scrollbar.md) · [`MonthCalendar`](docs/controls/monthcalendar.md) · [`ProgressBar`](docs/controls/progressbar.md) (incl. marquee) · [`ProgressTile`](docs/controls/progresstile.md) (Explorer-style drive tile) · [`RangeSlider`](docs/controls/rangeslider.md) (two-thumb) · [`TimePicker`](docs/controls/timepicker.md) (double-click for the analog [`ClockFace`](docs/controls/clockface.md)) · [`TrackBar`](docs/controls/trackbar.md) |
| Scheduling | [`CalendarView`](docs/controls/calendarview.md) — Outlook-style Day/Work Week/Week/Month scheduler, virtualized, side-by-side overlap packing, all-day band, "now" line |
| Text & input | [`DomainUpDown`](docs/controls/domainupdown.md) · [`MaskedTextBox`](docs/controls/maskedtextbox.md) · [`NumericUpDown`](docs/controls/numericupdown.md) · [`RichTextBox`](docs/controls/richtextbox.md) · [`SearchBox`](docs/controls/searchbox.md) · [`TextBox`](docs/controls/textbox.md) · [`TokenBox`](docs/controls/tokenbox.md) (tag/chip input) |
| Windows & dialogs | [`Form`](docs/controls/form.md) (modal, border styles, window state, icon, topmost, opacity) · [`MessageBox` + file/folder/color/font dialogs](docs/controls/dialogs.md) |

`NativeForms.Demo` doubles as a tabbed gallery showing every one of these controls with
representative property settings, plus the MVVM counter wiring.

## 🎨 Designer

The NativeForms Designer is a standalone visual designer built with NativeForms. It edits
`MyForm.Designer.cs` and adds event handlers to `MyForm.cs`. It never compiles or instantiates your
form, so generic forms and forms with private constructors open too.

Neither package is on NuGet yet, so pack them from a checkout first:

```sh
dotnet pack NativeForms.sln -c Release -o dist
dotnet tool install --global Hawkynt.NativeForms.Designer --add-source ./dist
dotnet new install ./dist/Hawkynt.NativeForms.Templates.1.0.0.nupkg   # the item template package
dotnet new nativeforms-form -n MainForm                  # add --generic T or --no-default-ctor
nativeforms-designer MainForm.cs                         # --project App.csproj names the project
```

Its window is built from the toolkit's own shell controls: a ribbon with a backstage (recent forms
with pins, settings) and a contextual tab for the selected control, docking panes whose layout is
saved, and a hamburger menu with every command once the window gets narrow
([the window](docs/designer.md#the-window)). The surface has rulers with guides to pull out, grid
dots, snap lines to edges, text baselines and margins with the distance shown, and zooms from 25% to
400%. F7 shows the code-behind in an editor tab that shares the surface's undo history.
The form previews in any of the project's themes, which a theme editor builds with contrast warnings.
The tab order is set in reading order or by clicking numbered badges, and duplicate access keys are flagged.
A vision simulation shows it as seen with a colour-vision deficiency, blurred vision or reduced contrast.
New and Save As write and rename both halves of a form. A form changed on disk while it has
unsaved edits is merged three ways, and conflicting lines are named before anything is lost. Opened
inside a project, the toolbox also lists that project's own controls, read from source with Roslyn,
and its user controls show their own design on other forms.
Every edit is a named command with a JSON schema, a diff preview and one undo step. The same commands
drive a windowless `DesignSession` for scripts and tool servers, including `form.render` to a PNG
([`docs/designer.md`](docs/designer.md#the-command-layer)). Designer rules check accessibility,
clipping and resource use after every edit. Findings show as badges with one-click fixes, and their
severities come from `.editorconfig` ([`docs/designer-rules.md`](docs/designer-rules.md)). The View
tab switches the designer between the desktop's theme, light and dark at run time, and previews the form
in light or dark on its own ([themes](docs/designer.md#themes)).

![The NativeForms Designer: ribbon, toolbox, design surface with rulers, guides and grid, outline, property grid and Errors pane](docs/screenshots/designer-gtk.png)

Launch it from Visual Studio ("Open With…" or External Tools), VS Code (a task) or Rider (an External
Tool): [`docs/designer.md`](docs/designer.md#launching-it-from-your-ide) has the set-up.

**Roadmap.** The designer is to become the toolkit's control showcase, with a full code editor next to
its ribbon-and-docking shell and themes. The plan is the epic
[#177](https://github.com/Hawkynt/NativeForms/issues/177); its sub-epics include showcased controls #280,
shell and modern UI #281, code editor #282, bindings and dependency graphs #283, UserControls #284,
responsive layouts #285, accessibility #286, low-resource targets #287 and a WinForms project importer #178.

## 📋 Status

**`docs/PRD.md`** is the authoritative checklist of every control and feature — per-control
acceptance criteria (§7), the milestone roadmap (§10), and the tested/demo-ed/documented coverage
matrix (§11). The control inventory above is implemented and tested on **Windows and Linux**; on
**macOS** the Cocoa backend runs the same gallery, which a macOS CI probe realizes and photographs,
but parts of it are not verified yet. The PRD tracks the rest box-by-box: the focus
model, DPI/dark-mode live switching, accessibility, the remaining Cocoa gaps, native-peer promotion
(§12), and the items it explicitly marks later/optional.

## 🏗️ Architecture

```
Hawkynt.NativeForms                     Core: controls, layout, events, data-binding (no native code)
Hawkynt.NativeForms.Backends.Windows    Win32   via [LibraryImport]   — shipping
Hawkynt.NativeForms.Backends.Gtk        GTK 3   via [LibraryImport]   — shipping
Hawkynt.NativeForms.Backends.MacOS      Cocoa   via objc_msgSend      — under construction
Hawkynt.NativeForms.Flags               optional asset package: country/region flag PNGs (16/24/32 px)
Hawkynt.NativeForms.Designer            the designer app, dotnet tool `nativeforms-designer` (Roslyn, tool side)
Hawkynt.NativeForms.Templates           the `dotnet new nativeforms-form` item template
```

Core never calls a native API; it drives platform **peers** through `IPlatformBackend`. An app
registers the backends it ships — both for "one binary, every platform", or just one to shrink a
single-platform build.

**Platform support today: Windows and Linux ship; macOS is under construction.** The Cocoa backend
creates AppKit windows and native peers, runs the application loop, paints owner-drawn controls with
CoreGraphics/CoreText and uses the native dialogs. macOS CI builds and tests it, and a gating probe
realizes and photographs the whole gallery through AppKit. What is missing or unverified on macOS is listed in [Backends compared](docs/backends.md) and tracked
in [PRD §10, milestone M9](docs/PRD.md#10-milestones-the-completion-roadmap).

## 🛠️ Building

```sh
dotnet build NativeForms.sln -c Release
dotnet test  NativeForms.sln -c Release
dotnet run  --project NativeForms.Demo         # needs GTK 3 on Linux; native on Windows
```

## ❤️ Support

If this project saves you time or money, consider supporting its development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub-Sponsor-EA4AAA?logo=githubsponsors)](https://github.com/sponsors/Hawkynt)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-00457C?logo=paypal)](https://www.paypal.me/hawkynt)

## 📜 License

Licensed under LGPL-3.0-or-later — see [LICENSE](LICENSE).
